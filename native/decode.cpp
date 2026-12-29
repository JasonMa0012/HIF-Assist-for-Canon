// Windows system codecs only. The host initializes COM (MTA) and Media Foundation.
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <roapi.h>
#include <winrt/Windows.ApplicationModel.h>
#include <winrt/Windows.Management.Deployment.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <wrl/client.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <wincodec.h>
#include <d3d11.h>
#include <d2d1_3.h>
#include <d2d1effects_2.h>
#include <shlwapi.h>
#include <thumbcache.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <vector>

namespace {
using Microsoft::WRL::ComPtr;
using U16 = unsigned short;
#define CHECK(call) do { const HRESULT result_ = (call); if (FAILED(result_)) return result_; } while (0)

// Query the current user's actual package status. A failed query, a license
// problem or an unusable installation never enables the codec. Check the
// full package name too, so a second installation cannot authorize the first.
using Packages = std::vector<winrt::hstring>;
Packages availablePackages() noexcept {
    HRESULT hr = RoInitialize(RO_INIT_MULTITHREADED);
    if (hr == RPC_E_CHANGED_MODE) hr = RoInitialize(RO_INIT_SINGLETHREADED);
    if (FAILED(hr)) return {};
    struct Apartment { ~Apartment() { RoUninitialize(); } } apartment;
    try {
        Packages names;
        const winrt::Windows::Management::Deployment::PackageManager manager;
        for (auto family : {L"Microsoft.HEVCVideoExtension_8wekyb3d8bbwe",
                            L"Microsoft.HEVCVideoExtensions_8wekyb3d8bbwe"}) {
            for (const auto& package : manager.FindPackagesForUser(L"", family)) {
                const auto status = package.Status();
                if (!status.LicenseIssue() && status.VerifyIsOK()) names.push_back(package.Id().FullName());
            }
        }
        return names;
    } catch (...) {
        return {};
    }
}

bool microsoftExtension(IMFActivate* activation, const Packages& packages) {
    // Packaged MFTs advertise their full name in the activation attributes.
    UINT32 count = 0;
    activation->GetCount(&count);
    for (UINT32 i = 0; i < count; ++i) {
        GUID key;
        PROPVARIANT value{};
        if (FAILED(activation->GetItemByIndex(i, &key, &value))) continue;
        const bool registeredHere = value.vt == VT_LPWSTR && value.pwszVal &&
            std::any_of(packages.begin(), packages.end(), [&](const auto& name) {
                return !wcscmp(name.c_str(), value.pwszVal);
            });
        PropVariantClear(&value);
        if (registeredHere) return true;
    }
    return false;
}

HRESULT decoder(ComPtr<IMFTransform>& transform) {
    const auto packages = availablePackages();
    if (packages.empty()) return MF_E_TOPO_CODEC_NOT_FOUND;
    MFT_REGISTER_TYPE_INFO type{MFMediaType_Video, MFVideoFormat_HEVC};
    IMFActivate** entries = nullptr;
    UINT32 count = 0;
    CHECK(MFTEnumEx(MFT_CATEGORY_VIDEO_DECODER, MFT_ENUM_FLAG_SYNCMFT |
                    MFT_ENUM_FLAG_LOCALMFT | MFT_ENUM_FLAG_SORTANDFILTER, &type, nullptr, &entries, &count));
    HRESULT hr = MF_E_TOPO_CODEC_NOT_FOUND;
    for (UINT32 i = 0; i < count; ++i) {
        if (!transform && microsoftExtension(entries[i], packages)) {
            hr = entries[i]->ActivateObject(IID_PPV_ARGS(&transform));
            if (SUCCEEDED(hr)) entries[i]->DetachObject();
        }
        entries[i]->Release();
    }
    CoTaskMemFree(entries);
    return hr;
}

HRESULT selectOutput(IMFTransform* transform, int w, int h, int chroma) {
    const GUID subtype = chroma == 422 ? MFVideoFormat_Y210 :
                         chroma == 444 ? MFVideoFormat_Y410 : MFVideoFormat_P010;
    for (DWORD i = 0;; ++i) {
        ComPtr<IMFMediaType> type;
        const HRESULT hr = transform->GetOutputAvailableType(0, i, &type);
        if (hr == MF_E_NO_MORE_TYPES) return MF_E_INVALIDMEDIATYPE;
        CHECK(hr);
        GUID format;
        CHECK(type->GetGUID(MF_MT_SUBTYPE, &format));
        if (format != subtype) continue;
        UINT32 width, height;
        CHECK(MFGetAttributeSize(type.Get(), MF_MT_FRAME_SIZE, &width, &height));
        if (width != UINT(w) || height != UINT(h)) continue;
        CHECK(transform->SetOutputType(0, type.Get(), 0));
        return S_OK;
    }
}

// Preserve the file's original 10-bit samples and range for the Canon mapper.
HRESULT unpack(IMFSample* sample, int w, int h, int chroma, U16* output) {
    ComPtr<IMFMediaBuffer> data;
    CHECK(sample->ConvertToContiguousBuffer(&data));
    const DWORD n = w * h;
    BYTE* bytes;
    DWORD size;
    CHECK(data->Lock(&bytes, nullptr, &size));
    if (size != n * (chroma == 420 ? 3 : 4)) {
        data->Unlock();
        return MF_E_INVALIDMEDIATYPE;
    }
    const auto words = reinterpret_cast<const U16*>(bytes);
    auto u = output + n;
    if (chroma == 422) {
        auto v = u + n/2;
        for (DWORD i = 0; i < n/2; ++i) {
            output[2*i]   = words[4*i]   >> 6;
            u[i]          = words[4*i+1] >> 6;
            output[2*i+1] = words[4*i+2] >> 6;
            v[i]          = words[4*i+3] >> 6;
        }
    } else if (chroma == 420) {
        auto v = u + n/4;
        for (DWORD i = 0; i < n; ++i) output[i] = words[i] >> 6;
        for (DWORD i = 0; i < n/4; ++i) {
            u[i] = words[n+2*i]   >> 6;
            v[i] = words[n+2*i+1] >> 6;
        }
    } else {
        auto v = u + n;
        const auto pixels = reinterpret_cast<const DWORD*>(bytes);
        for (DWORD i = 0; i < n; ++i) {
            u[i]      =  pixels[i]        & 1023;
            output[i] = (pixels[i] >> 10) & 1023;
            v[i]      = (pixels[i] >> 20) & 1023;
        }
    }
    return data->Unlock();
}

HRESULT tile(IMFTransform* transform, const BYTE* bytes, DWORD size, int w, int h, int chroma, U16* output) {
    ComPtr<IMFMediaType> input;
    CHECK(MFCreateMediaType(&input));
    CHECK(input->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video));
    CHECK(input->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_HEVC));
    CHECK(MFSetAttributeSize(input.Get(), MF_MT_FRAME_SIZE, w, h));
    CHECK(MFSetAttributeRatio(input.Get(), MF_MT_FRAME_RATE, 30, 1));
    CHECK(input->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive));
    CHECK(transform->SetInputType(0, input.Get(), 0));
    CHECK(selectOutput(transform, w, h, chroma));

    ComPtr<IMFSample> source;
    ComPtr<IMFMediaBuffer> data;
    CHECK(MFCreateSample(&source));
    CHECK(MFCreateMemoryBuffer(size, &data));
    BYTE* dest;
    CHECK(data->Lock(&dest, nullptr, nullptr));
    memcpy(dest, bytes, size);
    CHECK(data->Unlock());
    CHECK(data->SetCurrentLength(size));
    CHECK(source->AddBuffer(data.Get()));
    CHECK(source->SetSampleTime(0));
    CHECK(source->SetSampleDuration(333333));
    CHECK(source->SetUINT32(MFSampleExtension_CleanPoint, TRUE));
    CHECK(transform->ProcessMessage(MFT_MESSAGE_NOTIFY_BEGIN_STREAMING, 0));
    CHECK(transform->ProcessMessage(MFT_MESSAGE_NOTIFY_START_OF_STREAM, 0));
    CHECK(transform->ProcessInput(0, source.Get(), 0));
    CHECK(transform->ProcessMessage(MFT_MESSAGE_NOTIFY_END_OF_STREAM, 0));
    CHECK(transform->ProcessMessage(MFT_MESSAGE_COMMAND_DRAIN, 0));

    // The SPS can trigger a second negotiation after the first access unit.
    for (int attempt = 0; attempt < 2; ++attempt) {
        MFT_OUTPUT_STREAM_INFO info{};
        CHECK(transform->GetOutputStreamInfo(0, &info));
        if (!info.cbSize || info.cbSize > 4u*w*h) return MF_E_INVALIDMEDIATYPE;
        ComPtr<IMFSample> result;
        ComPtr<IMFMediaBuffer> storage;
        CHECK(MFCreateSample(&result));
        CHECK(MFCreateMemoryBuffer(info.cbSize, &storage));
        CHECK(result->AddBuffer(storage.Get()));
        MFT_OUTPUT_DATA_BUFFER buffer{};
        buffer.pSample = result.Get();
        DWORD status;
        const HRESULT hr = transform->ProcessOutput(0, 1, &buffer, &status);
        if (buffer.pEvents) buffer.pEvents->Release();
        if (hr != MF_E_TRANSFORM_STREAM_CHANGE) {
            CHECK(hr);
            return unpack(result.Get(), w, h, chroma, output);
        }
        CHECK(selectOutput(transform, w, h, chroma));
    }
    return MF_E_TRANSFORM_STREAM_CHANGE;
}

// Use the registered HIF thumbnail handler, bypassing the Shell's thumbnail
// cache. The handler returns 8-bit BGRA. Never silently upscale a thumbnail.
HRESULT shellProvider(ComPtr<IThumbnailProvider>& provider) {
    wchar_t text[64];
    DWORD size = ARRAYSIZE(text);
    CHECK(AssocQueryStringW(ASSOCF_NONE, ASSOCSTR_SHELLEXTENSION, L".hif",
                            L"{E357FCCD-A995-4576-B01F-234630154E96}", text, &size));
    CLSID id;
    CHECK(CLSIDFromString(text, &id));
    return CoCreateInstance(id, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&provider));
}

HRESULT thumbnail(const BYTE* bytes, DWORD size, int w, int h, U16* output) {
    ComPtr<IThumbnailProvider> provider;
    CHECK(shellProvider(provider));
    ComPtr<IInitializeWithStream> reader;
    CHECK(provider.As(&reader));
    ComPtr<IStream> stream;
    stream.Attach(SHCreateMemStream(bytes, size));
    if (!stream) return E_OUTOFMEMORY;
    CHECK(reader->Initialize(stream.Get(), STGM_READ));
    struct Image {
        HBITMAP handle = nullptr;
        ~Image() { if (handle) DeleteObject(handle); }
    } image;
    WTS_ALPHATYPE alpha;
    CHECK(provider->GetThumbnail(std::max(w, h), &image.handle, &alpha));
    BITMAP bitmap{};
    if (!GetObjectW(image.handle, sizeof(bitmap), &bitmap) || bitmap.bmWidth != w ||
        bitmap.bmHeight != h || bitmap.bmBitsPixel != 32) return WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT;
    // GetObject can report a positive height even for a top-down DIB. Ask
    // GDI for a top-down transfer explicitly, independent of the provider.
    BITMAPINFO format{};
    format.bmiHeader = {sizeof(BITMAPINFOHEADER), w, -h, 1, 32, BI_RGB};
    std::vector<BYTE> pixels(4*w*h);
    HDC dc = CreateCompatibleDC(nullptr);
    if (!dc) return E_OUTOFMEMORY;
    const int copied = GetDIBits(dc, image.handle, 0, h, pixels.data(), &format, DIB_RGB_COLORS);
    DeleteDC(dc);
    if (copied != h) return E_FAIL;
    for (int y = 0; y < h; ++y) {
        auto pixel = pixels.data() + y*w*4;
        for (int x = 0; x < w; ++x, pixel += 4) {
            for (int c = 2; c >= 0; --c) *output++ = U16((pixel[c] * 1023 + 127) / 255);
        }
    }
    return S_OK;
}

// Use the OS's own SDR tone mapper, white adjustment and scRGB -> sRGB
// color management. Keep their intermediates floating point. The display
// target is SDR even when the Windows desktop itself is in HDR mode.
struct WindowsRenderer {
    ComPtr<ID2D1DeviceContext> dc;
    ComPtr<ID2D1Effect> tone, white, srgb;

    HRESULT create(D3D_DRIVER_TYPE driver) {
        ComPtr<ID3D11Device> gpu;
        CHECK(D3D11CreateDevice(nullptr, driver, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                                nullptr, 0, D3D11_SDK_VERSION, &gpu, nullptr, nullptr));
        ComPtr<IDXGIDevice> dxgi;
        CHECK(gpu.As(&dxgi));
        ComPtr<ID2D1Device> device;
        CHECK(D2D1CreateDevice(dxgi.Get(), nullptr, &device));
        CHECK(device->CreateDeviceContext(D2D1_DEVICE_CONTEXT_OPTIONS_NONE, &dc));
        CHECK(dc->CreateEffect(CLSID_D2D1HdrToneMap, &tone));
        CHECK(tone->SetValue(D2D1_HDRTONEMAP_PROP_DISPLAY_MODE, D2D1_HDRTONEMAP_DISPLAY_MODE_SDR));
        // Retain the system effect's default luminance settings. Use its
        // reported output reference for conversion to display-referred SDR.
        float outputWhite = 0;
        CHECK(tone->GetValue(D2D1_HDRTONEMAP_PROP_OUTPUT_MAX_LUMINANCE, &outputWhite));
        CHECK(dc->CreateEffect(CLSID_D2D1WhiteLevelAdjustment, &white));
        CHECK(white->SetValue(D2D1_WHITELEVELADJUSTMENT_PROP_INPUT_WHITE_LEVEL, D2D1_SCENE_REFERRED_SDR_WHITE_LEVEL));
        CHECK(white->SetValue(D2D1_WHITELEVELADJUSTMENT_PROP_OUTPUT_WHITE_LEVEL, outputWhite));
        white->SetInputEffect(0, tone.Get());
        ComPtr<ID2D1ColorContext> linear, display;
        CHECK(dc->CreateColorContext(D2D1_COLOR_SPACE_SCRGB, nullptr, 0, &linear));
        CHECK(dc->CreateColorContext(D2D1_COLOR_SPACE_SRGB, nullptr, 0, &display));
        CHECK(dc->CreateEffect(CLSID_D2D1ColorManagement, &srgb));
        CHECK(srgb->SetValue(D2D1_COLORMANAGEMENT_PROP_SOURCE_COLOR_CONTEXT, linear.Get()));
        CHECK(srgb->SetValue(D2D1_COLORMANAGEMENT_PROP_DESTINATION_COLOR_CONTEXT, display.Get()));
        CHECK(srgb->SetValue(D2D1_COLORMANAGEMENT_PROP_QUALITY, D2D1_COLORMANAGEMENT_QUALITY_BEST));
        srgb->SetInputEffect(0, white.Get());
        return S_OK;
    }

    HRESULT process(UINT w, UINT h, const void* rgba, bool half, U16* output) {
        auto fmt = D2D1::PixelFormat(half ? DXGI_FORMAT_R16G16B16A16_FLOAT : DXGI_FORMAT_R32G32B32A32_FLOAT,
                                     D2D1_ALPHA_MODE_PREMULTIPLIED);
        auto options = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_NONE, fmt);
        D2D1_SIZE_U size{w,h};
        ComPtr<ID2D1Bitmap1> src, target, readable;
        CHECK(dc->CreateBitmap(size, rgba, w*(half ? 8 : 16), &options, &src));
        tone->SetInput(0, src.Get());
        options.pixelFormat.format = DXGI_FORMAT_R32G32B32A32_FLOAT;
        options.bitmapOptions = D2D1_BITMAP_OPTIONS_TARGET;
        CHECK(dc->CreateBitmap(size, nullptr, 0, &options, &target));
        options.bitmapOptions = D2D1_BITMAP_OPTIONS_CANNOT_DRAW | D2D1_BITMAP_OPTIONS_CPU_READ;
        CHECK(dc->CreateBitmap(size, nullptr, 0, &options, &readable));
        dc->SetTarget(target.Get());
        dc->BeginDraw();
        dc->Clear(D2D1::ColorF(0, 0));
        dc->DrawImage(srgb.Get());
        CHECK(dc->EndDraw());
        CHECK(readable->CopyFromBitmap(nullptr, target.Get(), nullptr));
        D2D1_MAPPED_RECT rect;
        CHECK(readable->Map(D2D1_MAP_OPTIONS_READ, &rect));
        for (UINT y = 0; y < h; ++y) {
            auto pixel = reinterpret_cast<const float*>(rect.bits + y*rect.pitch);
            for (UINT x = 0; x < w; ++x, pixel += 4) {
                for (int c = 0; c < 3; ++c)
                    *output++ = U16(std::clamp(pixel[c]*1023.f + 0.5f, 0.f, 1023.f));
            }
        }
        return readable->Unmap();
    }
};

HRESULT render(const BYTE* bytes, DWORD size, int w, int h, U16* output, D3D_DRIVER_TYPE driver) {
    WindowsRenderer renderer;
    CHECK(renderer.create(driver));
    if (!bytes) {
        // Plot only. Generate the neutral ST 2084 stimulus in linear scRGB,
        // then pass it to exactly the same installed Direct2D effects.
        float linear[1024 * 4];
        U16 rgb[1024 * 3];
        for (int i = 0; i < 1024; ++i) {
            const double p = std::pow(i / 1023.0, 32.0 / 2523.0);
            const double base = std::max(0.0, p - 3424.0 / 4096) / (2413.0 / 128 - 2392.0 / 128 * p);
            const double nits = 10000.0 * std::pow(base, 16384.0 / 2610);
            for (int c = 0; c < 3; ++c) linear[4*i+c] = float(nits / D2D1_SCENE_REFERRED_SDR_WHITE_LEVEL);
            linear[4*i+3] = 1.f;
        }
        CHECK(renderer.process(1024, 1, linear, false, rgb));
        for (int i = 0; i < 1024; ++i) output[i] = U16((rgb[3*i]+rgb[3*i+1]+rgb[3*i+2]+1)/3);
        return S_OK;
    }

    ComPtr<IStream> stream;
    stream.Attach(SHCreateMemStream(bytes, size));
    if (!stream) return E_OUTOFMEMORY;
    ComPtr<IWICBitmapDecoder> decoder;
    CHECK(CoCreateInstance(CLSID_WICHeifDecoder, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&decoder)));
    CHECK(decoder->Initialize(stream.Get(), WICDecodeMetadataCacheOnDemand));
    ComPtr<IWICBitmapFrameDecode> frame;
    CHECK(decoder->GetFrame(0, &frame));
    UINT width, height;
    CHECK(frame->GetSize(&width, &height));
    if (width != UINT(w) || height != UINT(h)) return WINCODEC_ERR_IMAGESIZEOUTOFRANGE;
    GUID format;
    CHECK(frame->GetPixelFormat(&format));
    if (format != GUID_WICPixelFormat64bppRGBAHalf && format != GUID_WICPixelFormat64bppPRGBAHalf)
        return WINCODEC_ERR_UNSUPPORTEDPIXELFORMAT;
    // Bound GPU allocations independently of the number of pixels in the file.
    const int rows = std::min(h, 2097152 / w);
    std::vector<BYTE> pixels(w * rows * 8);
    for (int top = 0; top < h; top += rows) {
        WICRect region{0, top, w, std::min(rows, h - top)};
        CHECK(frame->CopyPixels(&region, w*8, UINT(pixels.size()), pixels.data()));
        CHECK(renderer.process(w, region.Height, pixels.data(), true, output + top*w*3));
    }
    return S_OK;
}

HRESULT windows(const BYTE* bytes, DWORD size, int w, int h, U16* output) {
    HRESULT hr = render(bytes, size, w, h, output, D3D_DRIVER_TYPE_HARDWARE);
    if (FAILED(hr)) hr = render(bytes, size, w, h, output, D3D_DRIVER_TYPE_WARP);
    return hr;
}
} // namespace

extern "C" __declspec(dllexport) int __cdecl PQCheckLicense() {
    ComPtr<IMFTransform> transform;
    return SUCCEEDED(decoder(transform)) && transform ? 1 : 0;
}

extern "C" __declspec(dllexport) int __cdecl PQDecCaps() {
    ComPtr<IMFTransform> transform;
    if (FAILED(decoder(transform))) return 0;
    int caps = 1;
    WindowsRenderer renderer;
    ComPtr<IWICBitmapDecoder> wic;
    if (SUCCEEDED(CoCreateInstance(CLSID_WICHeifDecoder, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&wic))) &&
        (SUCCEEDED(renderer.create(D3D_DRIVER_TYPE_HARDWARE)) || SUCCEEDED(renderer.create(D3D_DRIVER_TYPE_WARP))))
        caps |= 2;
    ComPtr<IThumbnailProvider> provider;
    if (SUCCEEDED(shellProvider(provider))) caps |= 4;
    return caps;
}

// Mode 0: one Annex B tile -> Y, U, V planes of unsigned 10-bit values.
// Modes 1/2: complete HIF -> upright interleaved RGB10, using Direct2D / Shell.
extern "C" __declspec(dllexport) int __cdecl PQDecode(const BYTE* file, int length, int w, int h,
                                                      int chroma, int mode, U16* output) {
    if (!file || !output || length <= 0 || length > 512*1024*1024 || w <= 0 || h <= 0 ||
        w > 32768 || h > 32768 || w*h > 100000000 || mode < 0 || mode > 2) return E_INVALIDARG;
    try {
        ComPtr<IMFTransform> transform;
        CHECK(decoder(transform));
        if (mode == 1) return windows(file, length, w, h, output);
        if (mode == 2) return thumbnail(file, length, w, h, output);
        if ((chroma != 422 && chroma != 420 && chroma != 444) ||
            (chroma != 444 && w%2) || (chroma == 420 && h%2)) return E_INVALIDARG;
        return tile(transform.Get(), file, length, w, h, chroma, output);
    } catch (const std::bad_alloc&) {
        return E_OUTOFMEMORY;
    }
}

extern "C" __declspec(dllexport) int __cdecl PQCurve(int mode, U16* output) {
    if (!output) return E_INVALIDARG;
    // Shell renders whole files. It does not provide a transfer function.
    if (mode != 1) return E_NOTIMPL;
    ComPtr<IMFTransform> transform;
    CHECK(decoder(transform));
    return windows(nullptr, 0, 1024, 1, output);
}
