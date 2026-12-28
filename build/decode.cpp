// Small adapter for libde265. All planes stay 10-bit, in native sampling.
#include <libde265/de265.h>
#include <cstring>

extern "C" int decode(const uint8_t *data, int length, int w, int h, int chroma, uint16_t *out) {
    auto *ctx = de265_new_decoder();
    if (!ctx) return -1;
    int status = -2;
    if (de265_isOK(de265_push_data(ctx, data, length, 0, nullptr)) &&
        de265_isOK(de265_flush_data(ctx))) {
        int more = 1;
        for (int steps = 0; steps < 4096 && more; ++steps) {
            auto e = de265_decode(ctx, &more);
            if (!de265_isOK(e)) { status = -1000 - e; break; }
            auto *p = de265_peek_next_picture(ctx);
            if (!p) continue;
            status = -3;
            if (de265_get_chroma_format(p) != chroma) break;
            for (int c = 0; c < 3; ++c) {
                int cols = c && chroma != 3 ? (w+1)/2 : w;
                int rows = c && chroma == 1 ? (h+1)/2 : h;
                int stride = 0;
                const auto *plane = de265_get_image_plane(p, c, &stride);
                if (!plane || de265_get_bits_per_pixel(p, c) != 10 ||
                    cols != de265_get_image_width(p,c) || rows != de265_get_image_height(p,c) ||
                    stride < cols*2) { status = -4; break; }
                for (int j = 0; j < rows; j++) {
                    std::memcpy(out, plane + j*stride, cols*2);
                    out += cols;
                }
                status = 0;
            }
            de265_release_next_picture(ctx);
            break;
        }
    }
    de265_free_decoder(ctx);
    return status;
}
