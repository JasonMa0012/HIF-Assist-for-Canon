using System;

// Matches PQEncCaps/PQProvider. The first three bits describe CPU formats,
// the next three describe GPU formats. Inspecting a menu never probes a device.
internal static class Availability {
    const int Cpu=7, Gpu=56;
    static int Mask(int chroma) {
        int bit=chroma==420?1:chroma==422?2:chroma==444?4:0;
        return bit|(bit<<3);
    }
    static string Format(int chroma)=>chroma==420?"4:2:0":chroma==422?"4:2:2":"4:4:4";

    // Index 0 is Auto, 1/2 are CPU/GPU, 3+ select a particular provider by ID.
    static int Flags(Engine engine,int index) {
        if(index<=0)return engine.enc;
        if(index==1)return engine.enc&Cpu;
        if(index==2)return engine.enc&Gpu;
        foreach(var p in engine.providers)if(p.id==index-2)return engine.enc&p.flags;
        return 0;
    }

    static string Codec(Engine engine,Func<string,object[],string> t)=>
        (engine.dec&1)==0?t("HEVC 授权或解码不可用",Array.Empty<object>()):null;

    static string Device(int index,int flags,Func<string,object[],string> t) {
        if(index<=0)return t("系统",Array.Empty<object>());
        if(index<=2)return index==1?"CPU":"GPU";
        return t("所选 {0} 编码器",new object[]{(flags&Gpu)!=0?"GPU":"CPU"});
    }

    internal static string Encoder(Engine engine,int chroma,int encoderIndex,Func<string,object[],string> t) {
        string reason=Codec(engine,t);
        if(reason!=null)return reason;
        if(engine.enc==0)return t("没有可用的 10 位 HEVC 编码器",Array.Empty<object>());
        // Auto also lets users release a pinned device and switch sampling,
        // including on machines with only a software 4:2:0 encoder at startup.
        if(encoderIndex<=0)return null;
        int flags=Flags(engine,encoderIndex);
        if((flags&Mask(chroma))!=0)return null;
        if(flags==0) {
            if(encoderIndex>2)return t("编码器不可用",Array.Empty<object>());
            return t("没有可用的 10 位 {0} 编码器",new object[]{Device(encoderIndex,flags,t)});
        }
        return t("{0} 不支持 10 位 {1}",new object[]{Device(encoderIndex,flags,t),Format(chroma)});
    }

    internal static string Chroma(Engine engine,int chroma,int encoderIndex,Func<string,object[],string> t) {
        string reason=Codec(engine,t);
        if(reason!=null)return reason;
        if(engine.enc==0)return t("没有可用的 10 位 HEVC 编码器",Array.Empty<object>());
        int mask=Mask(chroma);
        if((engine.enc&mask)==0)
            return t("{0} 不支持 10 位 {1}",new object[]{Device(0,engine.enc,t),Format(chroma)});
        int flags=Flags(engine,encoderIndex);
        if((flags&mask)!=0)return null;
        if(flags==0&&encoderIndex>2)return t("编码器不可用",Array.Empty<object>());
        return t("{0} 不支持，请先选自动",new object[]{Device(encoderIndex,flags,t)});
    }

    internal static string Curve(Engine engine,int type,Func<string,object[],string> t) {
        // PQ and the Canon curve charts are local resources, including on
        // machines that cannot decode photos. Only Windows previews need APIs.
        if(type>0)return null;
        string reason=Codec(engine,t);
        if(reason!=null)return reason;
        if(type==0)return (engine.dec&2)!=0?null:t("系统缺少 HEIF 解码或 HDR 映射",Array.Empty<object>());
        return (engine.dec&4)!=0?null:t("系统不支持 HIF 缩略图",Array.Empty<object>());
    }
}
