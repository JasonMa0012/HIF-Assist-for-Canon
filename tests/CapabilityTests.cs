using System;

// Simulate combinations that cannot all be connected to a single test machine.
internal sealed partial class Studio {
    void CheckAvailability() {
        var device=new Engine();
        string encoderReason(int chroma,int index)=>Availability.Encoder(device,chroma,index,T);
        string chromaReason(int chroma,int index)=>Availability.Chroma(device,chroma,index,T);
        string curveReason(int type)=>Availability.Curve(device,type,T);
        device.enc=63;
        Check(encoderReason(420,0)?.Contains("HEVC")==true && chromaReason(422,1)?.Contains("HEVC")==true &&
            curveReason(0)?.Contains("HEVC")==true && curveReason(-1)?.Contains("HEVC")==true,
            "Missing HEVC license or decoder overrides stale capabilities");
        for(int dec=0;dec<8;dec++) {
            device.dec=dec;
            Check((curveReason(0)==null)==((dec&3)==3) && (curveReason(-1)==null)==((dec&5)==5) &&
                curveReason(1)==null && curveReason(3)==null && curveReason(9)==null,
                "Windows renderer availability mask "+dec);
        }
        int[] samplings={420,422,444};
        bool matrix=true;
        for(int mask=0;mask<64;mask++) {
            device.enc=mask;
            for(int i=0;i<samplings.Length;i++) {
                int c=samplings[i];
                bool cpu=(mask&(1<<i))!=0,gpu=(mask&(8<<i))!=0;
                matrix &= (encoderReason(c,1)==null)==cpu && (encoderReason(c,2)==null)==gpu &&
                    (chromaReason(c,1)==null)==cpu && (chromaReason(c,2)==null)==gpu &&
                    (chromaReason(c,0)==null)==(cpu||gpu) && (encoderReason(c,0)==null)==(mask!=0);
            }
        }
        Check(matrix,"All 64 CPU/GPU format masks for automatic and explicit devices");
        device.enc8=9;device.enc=8;
        Check(Availability.Encoder(device,420,1,T,8)==null && encoderReason(420,1)!=null &&
            Availability.Chroma(device,420,1,T,8)==null && chromaReason(420,1)!=null &&
            Availability.Depth(device,16,T)!=null,"Independent 8/10 bit CPU/GPU capabilities");
        device.enc8=0;
        Check(Availability.Depth(device,8,T)?.Contains("8")==true && Availability.Depth(device,10,T)==null,
            "No 8-bit HEVC encoder leaves 10-bit available");
        device.enc=1;
        Check(encoderReason(422,0)==null && chromaReason(420,0)==null && encoderReason(420,1)==null &&
            encoderReason(420,2)?.Contains("GPU")==true,"Recover from unsupported 422 on CPU-only 420 host");
        device.enc=8;
        Check(encoderReason(420,1)?.Contains("CPU")==true && encoderReason(422,2)?.Contains("4:2:2")==true &&
            chromaReason(444,0)?.Contains("4:4:4")==true,"Missing CPU and unsupported GPU or system formats identified");
        device.enc=1|8|16;
        device.providers.Add(new Engine.Provider{id=2,name="GPU B",flags=16});
        device.providers.Add(new Engine.Provider{id=1,name="GPU A",flags=8});
        Check(encoderReason(422,2)==null && encoderReason(422,3)!=null && encoderReason(422,4)==null &&
            encoderReason(422,5)!=null && chromaReason(422,3)!=null && chromaReason(422,4)==null &&
            chromaReason(422,0)==null,"Individual provider ID filters a format another GPU supports");
        Check(chromaReason(422,1)?.Contains("CPU")==true && encoderReason(420,0)==null &&
            chromaReason(422,0)==null && encoderReason(422,2)==null,"Auto connects disjoint CPU and GPU formats");
    }
}
