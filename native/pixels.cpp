// All inputs are pinned by the host. One worker owns each tile / output band.
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <immintrin.h>
using Code = uint16_t;
#define API extern "C" __declspec(dllexport)

struct Tables {
    float linear[4096];
    Code curve[16384];
    float yuv[5], gamut[9], appearance[9];
};
static_assert(sizeof(Tables) == 49244);
static int nearest(float x, int hi) {
    return std::clamp(_mm_cvtss_si32(_mm_set_ss(x)), 0, hi);
}
static Code code(double x) { return Code(std::clamp(int(x + .5), 0, 1023)); }
static Code to10(int x) { return Code((x * 1023 + 2047) / 4095); }

// Match web/canon.js. Keep negative out-of-gamut components at black. From
// index 256 on, even the steepest table steps by at most four RGB12 codes.
static int channel(const Tables& t, float x, double shadowPower) {
    if (shadowPower == 0 || x >= 256) return t.curve[nearest(x,16383)];
    if (x <= 0) return 0;
    if (shadowPower != 1) return int(4095 * std::pow(x / 1638.3, shadowPower) + .5);
    const int i = int(x);
    return int(t.curve[i] + (double(x) - i) * (t.curve[i+1] - t.curve[i]) + .5);
}

// Preserve Type 3's deep blacks without repeating the 0 -> 1 LUT jump.
// Work in linear table units. Share the gain to avoid accentuating chroma
// noise, and fade it out by index 2 even for saturated, low-luma colors.
static float shadowGain(float r, float g, float b) {
    const float peak = std::max({r,g,b});
    if (peak >= 2) return 1;
    const double luma = .2126*std::max(0.f,r) + .7152*std::max(0.f,g) + .0722*std::max(0.f,b);
    const double t = std::min(1., std::max(luma, .5*peak));
    return float(t*t*(3-2*t));
}

// Keep the binary32 evaluation order from the calibrated reference in web/canon.js.
// In particular, no contraction of the matrix multiply-adds is allowed.
static void canon(const Tables& t, int type, int y, int u, int v, Code* dst, double shadowPower) {
    const float* c = t.yuv;
    const float l = y*c[0];
    const float r = t.linear[nearest((l + v*c[1])*4,4095)];
    const float g = t.linear[nearest(((l + u*c[2]) + v*c[3])*4,4095)];
    const float b = t.linear[nearest((l + u*c[4])*4,4095)];
    const float* m = t.gamut;
    const float lr = (r*m[0] + g*m[1]) + b*m[2];
    const float lg = (g*m[4] + r*m[3]) + b*m[5];
    const float lb = b*m[8] + (r*m[6] + g*m[7]);
    const int R = channel(t, lr, shadowPower);
    const int G = channel(t, lg, shadowPower);
    const int B = channel(t, lb, shadowPower);
    if (type == 3) {
        const float gain = shadowPower == 0 ? 1.f : shadowGain(lr,lg,lb);
        m = t.appearance;
        dst[0] = to10(nearest(((R*m[0] + G*m[1]) + B*m[2])*gain,4095));
        dst[1] = to10(nearest(((G*m[4] + R*m[3]) + B*m[5])*gain,4095));
        dst[2] = to10(nearest((B*m[8] + (R*m[6] + G*m[7]))*gain,4095));
    } else {
        dst[0] = to10(R); dst[1] = to10(G); dst[2] = to10(B);
    }
}

// Map a coordinate in the unrotated HEIF grid into the upright RGB frame.
// Use the same map going into preview as when reading the frame for export.
struct Step { int start, x, y; };
static Step upright(int orientation, int w, int h) {
    const int n=w*h;
    const Step map[] = {
        {0,1,w}, {w-1,-1,w}, {n-1,-1,-w}, {n-w,1,-w},
        {0,w,1}, {w-1,w,-1}, {n-1,-w,-1}, {n-w,-w,1}
    };
    return map[std::clamp(orientation,1,8)-1];
}

API void PQTransformEx(const Code* raw, int tw, int th, int chroma, int full,
    int width, int height, int orientation, int x0, int y0,
    int type, const Tables* tables, Code* rgb, double shadowPower) {
    const int sx = chroma != 444, sy = chroma == 420;
    const int cw = (tw+sx)>>sx, ch = (th+sy)>>sy;
    const Code* cb = raw + tw*th;
    const Code* cr = cb + cw*ch;
    const auto d = upright(orientation,orientation>4?height:width,orientation>4?width:height);
    const int rows = std::min(th,height-y0), cols = std::min(tw,width-x0);
    for (int j=0; j<rows; ++j) {
        int p = d.start + d.x*x0 + d.y*(y0+j);
        for (int i=0; i<cols; ++i,p+=d.x) {
            const int k=(j>>sy)*cw+(i>>sx);
            int y=raw[j*tw+i], u=cb[k]-512, v=cr[k]-512;
            if (!full) {
                y = code((y-64)*1023./876);
                u = code(u*1023./896+512)-512;
                v = code(v*1023./896+512)-512;
            }
            Code* out = rgb + 3*p;
            if (type) canon(*tables,type,y,u,v,out,shadowPower);
            else {
                out[0]=code(y+1.4746*v);
                out[1]=code(y-.164553*u-.571353*v);
                out[2]=code(y+1.8814*u);
            }
        }
    }
}

// Existing callers receive exactly the calibrated transform.
API void PQTransform(const Code* raw, int tw, int th, int chroma, int full,
    int width, int height, int orientation, int x0, int y0,
    int type, const Tables* tables, Code* rgb) {
    PQTransformEx(raw,tw,th,chroma,full,width,height,orientation,x0,y0,type,tables,rgb,0);
}

API void PQAnalyze(const Code* src, int w, int h, int scale, int y0, int y1,
                   uint8_t* rgba, unsigned* bins) {
    const int stride = (w+scale-1)/scale;
    for (int y=y0; y<y1; ++y) {
        int rows=std::min(scale,h-y*scale);
        for (int x=0; x<stride; ++x) {
            int cols=std::min(scale,w-x*scale), sum[3]={};
            for (int j=0; j<rows; ++j) {
                const Code* p=src+3*((y*scale+j)*w+x*scale);
                for (int i=0; i<cols; ++i,p+=3) {
                    for (int c=0; c<3; ++c) {
                        unsigned v=std::min<unsigned>(1023,p[c]);
                        ++bins[256*c+(v>>2)];
                        sum[c]+=v;
                    }
                }
            }
            uint8_t* dst=rgba+4*(y*stride+x);
            for (int c=0; c<3; ++c) dst[c]=uint8_t(255.*sum[c]/(1023.*cols*rows)+.5);
            dst[3]=255;
        }
    }
}

// Full range BT.709. Average unquantized chroma over the actual 1x1/2x1/2x2
// footprint. Extend the last pixel on padded HEIF grid edges.
API void PQPackOriented(const Code* src, int uprightWidth, int uprightHeight, int x0, int y0,
                        int tw, int th, int chroma, Code* dst, int orientation) {
    const auto d=upright(orientation,uprightWidth,uprightHeight);
    const int w=orientation>4?uprightHeight:uprightWidth;
    const int h=orientation>4?uprightWidth:uprightHeight;
    const int dx=chroma==444?1:2, dy=chroma==420?2:1, samples=dx*dy;
    Code* u=dst+tw*th; Code* v=u+tw*th/samples;
    for (int y=0; y<th; y+=dy) {
        for (int x=0; x<tw; x+=dx) {
            double su=0, sv=0;
            for (int j=0; j<dy; ++j) {
                const int row=d.start+d.y*std::min(h-1,y+y0+j);
                for (int i=0; i<dx; ++i) {
                    auto rgb=src+3*(row+d.x*std::min(w-1,x+x0+i));
                    double l=.2126*rgb[0]+.7152*rgb[1]+.0722*rgb[2];
                    dst[tw*(y+j)+x+i]=code(l);
                    su+=(rgb[2]-l)/1.8556;
                    sv+=(rgb[0]-l)/1.5748;
                }
            }
            *u++=code(su/samples+512);
            *v++=code(sv/samples+512);
        }
    }
}

API void PQPack(const Code* src, int w, int h, int x0, int y0, int tw, int th,
                int chroma, Code* dst) {
    PQPackOriented(src,w,h,x0,y0,tw,th,chroma,dst,1);
}
