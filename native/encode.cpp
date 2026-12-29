// Only Media Foundation transforms installed for the current user are used.
// Callers must enter the COM MTA, start MF, and call PQEncClose before MFShutdown.
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <mfapi.h>
#include <mftransform.h>
#include <mferror.h>
#include <mfidl.h>
#include <strmif.h>
#include <codecapi.h>
#include <wrl/client.h>
#include <algorithm>
#include <memory>
#include <mutex>
#include <string>
#include <vector>

#pragma comment(lib, "mfplat.lib")
#pragma comment(lib, "mfuuid.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "oleaut32.lib")

namespace {
using Microsoft::WRL::ComPtr;
using Bytes = std::vector<BYTE>;
void check(HRESULT code) { if (FAILED(code)) throw code; }
void require(bool ok) { if (!ok) throw MF_E_INVALIDMEDIATYPE; }

// The AMD MFT labels every Main 10 stream as PQ even with sRGB on both
// media types. Keep the coded samples unchanged and signal the same color
// space as the HEIF nclx in the SPS. Reject unsupported depth or sampling.
struct Bits {
    Bytes b;
    size_t p = 0;
    unsigned get(unsigned n=1) {
        require(n<=32 && p+n<=b.size());
        unsigned v=0;
        while(n--) v=v*2+b[p++];
        return v;
    }
    void skip(unsigned n) { p+=n; require(p<=b.size()); }
    unsigned ue() {
        unsigned zeros=0;
        while(!get()) require(++zeros<=24);
        return (1u<<zeros)-1+get(zeros);
    }
    void skipScalingLists() {
        for(int size=0;size<4;++size) for(int i=0;i<6;i+=size==3?3:1) {
            if(!get()) ue();
            else for(int j=0;j<(size==0?16:size==1?64:65);++j) ue();
        }
    }
    void skipReferences(unsigned pocBits) {
        const unsigned count=ue();
        require(count<=64);
        unsigned previous=0;
        for(unsigned i=0;i<count;++i) {
            if(i && get()) {
                get(); ue();
                unsigned delta=0;
                for(unsigned j=0;j<=previous;++j) if(get() || get()) ++delta;
                previous=delta;
            } else {
                previous=ue()+ue();
                require(previous<=64);
                for(unsigned j=0;j<previous;++j) {ue(); get();}
            }
        }
        if(get()) {
            unsigned refs=ue(); require(refs<=32);
            skip(refs*(pocBits+1));
        }
    }
    void fixSps(const BYTE* data, size_t len, int width, int height, int chroma, unsigned bits, Bytes& out) {
        require(len<=65535);
        for(size_t i=2;i<len;++i) {
            if(data[i]==3 && !data[i-1] && !data[i-2]) continue;
            for(int bit=7;bit>=0;--bit) b.push_back((data[i]>>bit)&1);
        }
        skip(4);
        unsigned layers=get(3);
        skip(1+96);
        if(layers) {
            unsigned n=0;
            for(unsigned i=0;i<layers;++i) {n+=get()*88;n+=get()*8;}
            skip(16-2*layers+n);
        }
        ue();
        unsigned format=ue();
        require(format==(chroma==444?3u:chroma==422?2u:1u));
        if(format==3) require(!get());
        int w=int(ue()),h=int(ue());
        if(get()) {
            w-=int(ue()+ue())*(format==3?1:2);
            h-=int(ue()+ue())*(format==1?2:1);
        }
        require(w==width && h==height && ue()+8==bits && ue()+8==bits);
        unsigned pocBits=ue()+4;
        require(pocBits<=16);
        for(unsigned i=get()?0:layers;i<=layers;++i) {ue();ue();ue();}
        for(int i=0;i<6;++i) ue();
        if(get() && get()) skipScalingLists();
        skip(2);
        if(get()) {skip(8);ue();ue();get();}
        skipReferences(pocBits);
        skip(2);

        // Keep existing aspect, overscan, timing, restriction and extension fields.
        const bool hasVui=get()!=0;
        if(hasVui) {
            if(get() && get(8)==255) skip(32);
            if(get()) get();
        }
        size_t begin=p;
        if(hasVui && get()) {skip(4); if(get()) skip(24);}
        Bytes signal;
        if(!hasVui) {b[begin-1]=1; signal={0,0};}
        signal.insert(signal.end(),{1,1,0,1,1,1}); // signal present, unspecified format, full, description
        for(int value : {1,13,1}) for(int bit=7;bit>=0;--bit) signal.push_back((value>>bit)&1);
        if(!hasVui) signal.insert(signal.end(),7,0);
        b.erase(b.begin()+begin,b.begin()+p);
        b.insert(b.begin()+begin,signal.begin(),signal.end());
        while(!b.empty() && !b.back()) b.pop_back();
        b.resize((b.size()+7)/8*8);
        out.insert(out.end(),data,data+2);
        unsigned zeros=0;
        for(size_t i=0;i<b.size();i+=8) {
            BYTE x=0;
            for(int j=0;j<8;++j) x=x*2+b[i+j];
            if(zeros==2 && x<4) {out.push_back(3);zeros=0;}
            out.push_back(x);
            zeros=x==0?zeros+1:0;
        }
    }
};

struct Encoder {
    ComPtr<IMFActivate> activate;
    ComPtr<IMFTransform> mft;
    ComPtr<IMFMediaEventGenerator> events;
    MFT_OUTPUT_STREAM_INFO stream{};
    int width, height, chroma, bits, quality;
    std::wstring provider;
    GUID layout{};
    LONGLONG timestamp=0;
    Bytes headers;
    unsigned pending=0;
    HANDLE idle=nullptr;

    Encoder(int w,int h,int c,int b,int q=1) : width(w),height(h),chroma(c),bits(b),quality(q) {}
    ~Encoder() {
        if(idle) CloseHandle(idle);
        if(mft) {
            mft->ProcessMessage(MFT_MESSAGE_COMMAND_FLUSH,0);
            mft->ProcessMessage(MFT_MESSAGE_NOTIFY_END_STREAMING,0);
        }
        if(activate) activate->ShutdownObject();
    }
    void open(IMFActivate* item) {
        activate=item;
        check(item->ActivateObject(IID_PPV_ARGS(&mft)));
        ComPtr<IMFAttributes> attr;
        if(SUCCEEDED(mft->GetAttributes(&attr)) && MFGetAttributeUINT32(attr.Get(),MF_TRANSFORM_ASYNC,0)) {
            check(attr->SetUINT32(MF_TRANSFORM_ASYNC_UNLOCK,TRUE));
            check(mft.As(&events));
        }
        ComPtr<ICodecAPI> api;
        if(SUCCEEDED(mft.As(&api))) {
            auto set=[&](GUID id,UINT val,VARTYPE type=VT_UI4) {
                VARIANT v{};
                v.vt=type;
                v.ullVal=val;
                api->SetValue(&id,&v); // optional properties depend on the installed provider
            };
            set(CODECAPI_AVEncCommonRateControlMode,eAVEncCommonRateControlMode_Quality);
            // Fixed QP preferred, with a quality hint for transforms that
            // accept quality-based rate control but do not expose a QP.
            constexpr unsigned hints[]={80,94,100}, qp[]={18,12,6};
            set(CODECAPI_AVEncCommonQuality,hints[quality]);
            set(CODECAPI_AVEncVideoEncodeQP,qp[quality],VT_UI8);
            set(CODECAPI_AVEncMPVGOPSize,1);
            set(CODECAPI_AVEncMPVDefaultBPictureCount,0);
            set(CODECAPI_AVLowLatencyMode,0xffff,VT_BOOL);
        }
    }
    void configure(unsigned profile) {
        auto format=[&](GUID subtype) {
            ComPtr<IMFMediaType> mt;
            check(MFCreateMediaType(&mt));
            check(mt->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video));
            check(mt->SetGUID(MF_MT_SUBTYPE,subtype));
            check(mt->SetUINT32(MF_MT_INTERLACE_MODE,MFVideoInterlace_Progressive));
            check(mt->SetUINT32(MF_MT_VIDEO_NOMINAL_RANGE,MFNominalRange_0_255));
            check(mt->SetUINT32(MF_MT_VIDEO_PRIMARIES,MFVideoPrimaries_BT709));
            check(mt->SetUINT32(MF_MT_TRANSFER_FUNCTION,MFVideoTransFunc_sRGB));
            check(mt->SetUINT32(MF_MT_YUV_MATRIX,MFVideoTransferMatrix_BT709));
            check(MFSetAttributeSize(mt.Get(),MF_MT_FRAME_SIZE,width,height));
            check(MFSetAttributeRatio(mt.Get(),MF_MT_FRAME_RATE,30,1));
            check(MFSetAttributeRatio(mt.Get(),MF_MT_PIXEL_ASPECT_RATIO,1,1));
            return mt;
        };
        auto output=format(MFVideoFormat_HEVC);
        check(output->SetUINT32(MF_MT_MPEG2_PROFILE,profile));
        check(output->SetUINT32(MF_MT_AVG_BITRATE,50000000));
        check(mft->SetOutputType(0,output.Get(),0));
        struct Format {int bits,chroma,stride; GUID id;};
        const Format formats[]={
            {10,420,2,MFVideoFormat_P010},{10,422,2,MFVideoFormat_P210},
            {10,422,4,MFVideoFormat_Y210},{10,444,4,MFVideoFormat_Y410},
            {8,420,1,MFVideoFormat_NV12},{8,422,2,MFVideoFormat_YUY2},{8,444,4,MFVideoFormat_AYUV}
        };
        for(const auto& f : formats) {
            if(f.chroma!=chroma || f.bits!=bits) continue;
            auto input=format(f.id);
            check(input->SetUINT32(MF_MT_DEFAULT_STRIDE,width*f.stride));
            if(SUCCEEDED(mft->SetInputType(0,input.Get(),0))) {layout=f.id;break;}
        }
        require(layout!=GUID_NULL);
        check(mft->ProcessMessage(MFT_MESSAGE_NOTIFY_BEGIN_STREAMING,0));
        check(mft->ProcessMessage(MFT_MESSAGE_NOTIFY_START_OF_STREAM,0));
        check(mft->GetOutputStreamInfo(0,&stream));
        if(events) idle=CreateWaitableTimerExW(nullptr,nullptr,CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,
                                              TIMER_MODIFY_STATE|SYNCHRONIZE);
    }
    ComPtr<IMFSample> sample(DWORD size) {
        ComPtr<IMFSample> result;
        ComPtr<IMFMediaBuffer> memory;
        check(MFCreateSample(&result));
        check(MFCreateMemoryBuffer(size,&memory));
        check(result->AddBuffer(memory.Get()));
        return result;
    }
    void send(const unsigned short* y) {
        const int n=width*height, count=n/(chroma==420?4:chroma==422?2:1);
        const auto u=y+n,v=u+count;
        DWORD size=bits==8 ? (chroma==420?n*3/2:chroma==422?n*2:n*4) : n*(chroma==420?3:4);
        auto frame=sample(size);
        ComPtr<IMFMediaBuffer> buf;
        check(frame->GetBufferByIndex(0,&buf));
        BYTE* ptr;
        check(buf->Lock(&ptr,nullptr,nullptr));
        auto d=reinterpret_cast<unsigned short*>(ptr);
        // PQPack works in full-range 10-bit. Round to the destination range
        // only when submitting a frame to an actual 8-bit transform.
        auto to8=[](unsigned x) {return BYTE((x*255+511)/1023);};
        if(layout==MFVideoFormat_NV12) {
            for(int i=0;i<n;++i) ptr[i]=to8(y[i]);
            for(int i=0;i<count;++i) {ptr[n+2*i]=to8(u[i]); ptr[n+2*i+1]=to8(v[i]);}
        } else if(layout==MFVideoFormat_YUY2) {
            for(int i=0;i<count;++i) {
                ptr[4*i]=to8(y[2*i]);ptr[4*i+1]=to8(u[i]);
                ptr[4*i+2]=to8(y[2*i+1]);ptr[4*i+3]=to8(v[i]);
            }
        } else if(layout==MFVideoFormat_AYUV) {
            for(int i=0;i<n;++i) {
                ptr[4*i]=to8(v[i]);ptr[4*i+1]=to8(u[i]);ptr[4*i+2]=to8(y[i]);ptr[4*i+3]=255;
            }
        } else if(layout==MFVideoFormat_Y410) {
            auto p=reinterpret_cast<DWORD*>(ptr);
            for(int i=0;i<n;++i) p[i]=0xc0000000u|(DWORD(v[i])<<20)|(DWORD(y[i])<<10)|u[i];
        } else if(layout==MFVideoFormat_Y210) {
            for(int i=0;i<count;++i) {
                d[4*i]=y[2*i]<<6;d[4*i+1]=u[i]<<6;
                d[4*i+2]=y[2*i+1]<<6;d[4*i+3]=v[i]<<6;
            }
        } else {
            for(int i=0;i<n;++i) d[i]=y[i]<<6;
            for(int i=0;i<count;++i) {d[n+2*i]=u[i]<<6; d[n+2*i+1]=v[i]<<6;}
        }
        check(buf->Unlock());
        check(buf->SetCurrentLength(size));
        check(frame->SetSampleTime(timestamp));
        check(frame->SetSampleDuration(333333));
        check(mft->ProcessInput(0,frame.Get(),0));
        timestamp+=333333;
    }
    Bytes receive() {
        ComPtr<IMFSample> frame;
        if(!(stream.dwFlags & (MFT_OUTPUT_STREAM_PROVIDES_SAMPLES|MFT_OUTPUT_STREAM_CAN_PROVIDE_SAMPLES)))
            frame=sample(std::max<DWORD>(stream.cbSize,width*height*8+65536));
        MFT_OUTPUT_DATA_BUFFER data{};
        data.pSample=frame.Get();
        DWORD flags=0;
        HRESULT hr=mft->ProcessOutput(0,1,&data,&flags);
        if(data.pEvents) data.pEvents->Release();
        if(!frame) frame.Attach(data.pSample);
        check(hr);
        require(frame!=nullptr);
        ComPtr<IMFMediaBuffer> buf;
        check(frame->ConvertToContiguousBuffer(&buf));
        DWORD len=0;
        check(buf->GetCurrentLength(&len));
        require(len>0 && len<=unsigned(width*height*8+65536));
        Bytes bytes(len);
        BYTE* ptr;
        check(buf->Lock(&ptr,nullptr,nullptr));
        memcpy(bytes.data(),ptr,len);
        check(buf->Unlock());
        return normalize(bytes);
    }
    Bytes normalize(const Bytes& data) {
        Bytes sets,out;
        unsigned flags=0,frames=0;
        auto next=[&](size_t pos) {
            while(pos+2<data.size()) {
                if(!data[pos] && !data[pos+1] && data[pos+2]==1) return pos;
                ++pos;
            }
            return data.size();
        };
        for(size_t start=next(0);start<data.size();) {
            const size_t first=start+3;
            start=next(first);
            size_t end=start;
            while(end>first && !data[end-1]) --end;
            require(end>=first+3);
            unsigned type=(data[first]>>1)&63;
            if(type>=32 && type<=34) {
                flags|=1u<<(type-32);
                sets.insert(sets.end(),{0,0,0,1});
                if(type==33) Bits().fixSps(&data[first],end-first,width,height,chroma,bits,sets);
                else sets.insert(sets.end(),data.begin()+first,data.begin()+end);
            } else if(type<32) {
                require(type==19 || type==20);
                if(data[first+2]&128) ++frames;
                out.insert(out.end(),{0,0,0,1});
                out.insert(out.end(),data.begin()+first,data.begin()+end);
            }
        }
        require(frames==1);
        if(flags) {require(flags==7); headers=std::move(sets);}
        require(!headers.empty());
        out.insert(out.begin(),headers.begin(),headers.end());
        return out;
    }
    Bytes tile(const unsigned short* src) {
        if(!events) {
            send(src);
            check(mft->ProcessMessage(MFT_MESSAGE_NOTIFY_END_OF_STREAM,0));
            check(mft->ProcessMessage(MFT_MESSAGE_COMMAND_DRAIN,0));
            return receive();
        }
        bool sent=false;
        const auto end=GetTickCount64()+3000;
        while(GetTickCount64()<end) {
            if(!sent && pending) {send(src);--pending;sent=true;}
            ComPtr<IMFMediaEvent> event;
            HRESULT hr=events->GetEvent(MF_EVENT_FLAG_NO_WAIT,&event);
            if(hr==MF_E_NO_EVENTS_AVAILABLE) {
                // Keep the host cancellable even if a driver stops responding.
                // A short high-resolution sleep avoids spinning a CPU core.
                LARGE_INTEGER delay;
                delay.QuadPart=-1500;
                if(idle && SetWaitableTimer(idle,&delay,0,nullptr,nullptr,FALSE))
                    WaitForSingleObject(idle,10);
                else Sleep(1);
                continue;
            }
            check(hr);
            MediaEventType what; check(event->GetType(&what));
            HRESULT status; check(event->GetStatus(&status)); check(status);
            if(what==METransformNeedInput) ++pending;
            if(what==METransformHaveOutput) {require(sent);return receive();}
        }
        throw HRESULT_FROM_WIN32(ERROR_TIMEOUT);
    }
};

struct Provider {
    std::wstring name,key;
    int flags=0;
};
std::mutex providerMutex;
std::vector<Provider> available;

Provider identify(IMFActivate* item) {
    wchar_t name[512]={}, url[512]={}, clsid[40]={};
    item->GetString(MFT_FRIENDLY_NAME_Attribute,name,512,nullptr);
    item->GetString(MFT_ENUM_HARDWARE_URL_Attribute,url,512,nullptr);
    GUID guid{};
    if(FAILED(item->GetGUID(MFT_TRANSFORM_CLSID_Attribute,&guid))) {
        // Packaged MFTs can advertise their class under a package-specific key.
        UINT32 count=0;
        item->GetCount(&count);
        for(UINT32 i=0;i<count;++i) {
            GUID key{};
            PROPVARIANT value{};
            if(FAILED(item->GetItemByIndex(i,&key,&value))) continue;
            if(value.vt==VT_CLSID && value.puuid && *value.puuid!=MFT_CATEGORY_VIDEO_ENCODER)
                guid=*value.puuid;
            PropVariantClear(&value);
            if(guid!=GUID_NULL) break;
        }
    }
    StringFromGUID2(guid,clsid,40);
    std::wstring label=*name?name:clsid;
    auto luid=MFGetAttributeUINT64(item,MFT_ENUM_ADAPTER_LUID,0);
    return {label,label+L"|"+clsid+L"|"+url+L"|"+std::to_wstring(luid)};
}

struct Providers {
    IMFActivate** list=nullptr;
    UINT32 count=0;
    Providers() {
        MFT_REGISTER_TYPE_INFO format{MFMediaType_Video,MFVideoFormat_HEVC};
        check(MFTEnumEx(MFT_CATEGORY_VIDEO_ENCODER,MFT_ENUM_FLAG_ALL|MFT_ENUM_FLAG_SORTANDFILTER,
                        nullptr,&format,&list,&count));
    }
    bool gpu(unsigned i) const {
        return (MFGetAttributeUINT32(list[i],MF_TRANSFORM_FLAGS_Attribute,0)&MFT_ENUM_FLAG_HARDWARE)!=0;
    }
    ~Providers() {
        for(unsigned i=0;i<count;++i) list[i]->Release();
        CoTaskMemFree(list);
    }
};

// A GPU session costs hundreds of milliseconds. Retain one stream across
// adjacent tiles, with a GOP of 1 and independent parameter sets for each IDR.
std::mutex gpuMutex;
std::unique_ptr<Encoder> video;
unsigned profileFor(int chroma,int bits) {
    if(chroma==420) return bits==8 ? eAVEncH265VProfile_Main_420_8 : eAVEncH265VProfile_Main_420_10;
    if(chroma==444) return bits==8 ? eAVEncH265VProfile_Main_444_8 : eAVEncH265VProfile_Main_444_10;
    // The SDK has no separate 8-bit 4:2:2 profile. Check the actual SPS.
    return eAVEncH265VProfile_Main_422_10;
}
Bytes encode(const unsigned short* src,int w,int h,int chroma,int bits,bool gpu,int quality,const std::wstring& key) {
    std::unique_lock<std::mutex> guard(gpuMutex,std::defer_lock);
    if(gpu) {
        guard.lock();
        if(video && video->width==w && video->height==h && video->chroma==chroma && video->bits==bits &&
           video->quality==quality && (key.empty() || video->provider==key)) {
            try {return video->tile(src);}
            catch(HRESULT) {video.reset();}
        }
        video.reset();
    }
    Providers providers;
    unsigned profile=profileFor(chroma,bits);
    // Main Intra profiles have the same SDK constants offset by ten.
    for(unsigned i=0;i<providers.count;++i) {
        if(providers.gpu(i)!=gpu) continue;
        auto item=identify(providers.list[i]);
        if(!key.empty() && item.key!=key) continue;
        for(auto p : {profile,profile+10}) {
            try {
                auto encoder=std::make_unique<Encoder>(w,h,chroma,bits,quality);
                encoder->provider=item.key;
                encoder->open(providers.list[i]);
                encoder->configure(p);
                auto result=encoder->tile(src);
                if(gpu && encoder->events) video=std::move(encoder);
                return result;
            } catch(HRESULT) {}
        }
    }
    throw MF_E_INVALIDMEDIATYPE;
}
} // namespace

#define PQ_API extern "C" __declspec(dllexport)
PQ_API void __cdecl PQEncClose() {
    std::lock_guard<std::mutex> guard(gpuMutex);
    video.reset();
}

PQ_API int __cdecl PQEncCaps() {
    std::lock_guard<std::mutex> guard(providerMutex);
    available.clear();
    int flags=0;
    try {
        std::vector<unsigned short> src(512*512*3,512);
        for(int i=0;i<512*512;++i) src[i]=i%1024;
        // Registration often lists only NV12 even when Main 10 works. Try
        // real profiles on a single activation until a type is accepted.
        Providers providers;
        for(unsigned i=0;i<providers.count;++i) {
            bool gpu=providers.gpu(i);
            auto item=identify(providers.list[i]);
            if(std::any_of(available.begin(),available.end(),[&](const Provider& p){return p.key==item.key;}))
                continue;
            std::unique_ptr<Encoder> test;
            // Pack one capability mask per byte, 10-bit first then 8-bit.
            for(int bits : {10,8}) for(int chroma : {444,422,420}) {
                int bit=((gpu?8:1)*(chroma==420?1:chroma==422?2:4))<<(bits==8?8:0);
                unsigned profile=profileFor(chroma,bits);
                for(auto p : {profile,profile+10}) {
                    if(!test) {
                        try {
                            test=std::make_unique<Encoder>(512,512,chroma,bits);
                            test->open(providers.list[i]);
                        } catch(HRESULT) {test.reset();break;}
                    }
                    test->chroma=chroma;
                    test->bits=bits;
                    try {test->configure(p);}
                    catch(HRESULT) {
                        ComPtr<IMFMediaType> current;
                        if(SUCCEEDED(test->mft->GetOutputCurrentType(0,&current))) test.reset();
                        continue;
                    }
                    try {
                        test->tile(src.data());
                        if(test->events) test->tile(src.data());
                        item.flags|=bit;
                    } catch(HRESULT) {}
                    test.reset();
                    if(item.flags&bit) break;
                }
            }
            if(!item.flags) continue;
            const auto base=item.name;
            int suffix=1;
            while(std::any_of(available.begin(),available.end(),[&](const Provider& p){return p.name==item.name;}))
                item.name=base+L" #"+std::to_wstring(++suffix);
            available.push_back(item);
            flags|=item.flags;
        }
    } catch(...) {}
    return flags;
}

// Indices are one-based and valid until the next capability scan.
PQ_API int __cdecl PQProvider(int index,wchar_t* name,int chars) {
    std::lock_guard<std::mutex> guard(providerMutex);
    if(name && chars>0) name[0]=0;
    if(index<=0 || size_t(index)>available.size()) return 0;
    const auto& item=available[index-1];
    if(name && chars>0) wcsncpy_s(name,chars,item.name.c_str(),_TRUNCATE);
    return item.flags;
}

PQ_API int __cdecl PQEncodeTile(const unsigned short* src,int w,int h,int chroma,int mode,
                               unsigned char* out,int capacity,int quality,int provider,int bits) {
    if(!src || !out || w<64 || h<64 || w>4096 || h>4096 || w%2 || h%2 ||
       (chroma!=420 && chroma!=422 && chroma!=444) || mode<0 || mode>2 || capacity<=0 ||
       quality<0 || quality>2 || provider<0 || (bits!=8 && bits!=10)) return -1;
    try {
        std::wstring key;
        if(provider) {
            std::lock_guard<std::mutex> guard(providerMutex);
            if(size_t(provider)>available.size()) return -3;
            const auto& item=available[provider-1];
            int bit=chroma==420?1:chroma==422?2:4;
            int flags=item.flags>>(bits==8?8:0);
            int selected=flags&7?1:2;
            if((mode && mode!=selected) || !(flags&(selected==2?bit<<3:bit))) return -3;
            mode=selected;
            key=item.key;
        }
        for(bool gpu : {true,false}) {
            if(mode && mode!=(gpu?2:1)) continue;
            try {
                auto result=encode(src,w,h,chroma,bits,gpu,quality,key);
                if(result.size()>size_t(capacity)) return -2;
                memcpy(out,result.data(),result.size());
                return int(result.size());
            } catch(HRESULT) {}
        }
    } catch(...) {return -4;}
    return -3;
}

PQ_API int __cdecl PQEncodeEx(const unsigned short* src,int w,int h,int chroma,int mode,
                             unsigned char* out,int capacity,int quality,int provider) {
    return PQEncodeTile(src,w,h,chroma,mode,out,capacity,quality,provider,10);
}

PQ_API int __cdecl PQEncode(const unsigned short* src,int w,int h,int chroma,int mode,
                            unsigned char* out,int capacity) {
    return PQEncodeEx(src,w,h,chroma,mode,out,capacity,1,0);
}
