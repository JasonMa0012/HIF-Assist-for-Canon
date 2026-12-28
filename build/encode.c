// Single, independent HEVC IDR tile. Caller supplies planar Y'CbCr, full range.
#include "kvazaar.h"
#include <string.h>

int encode(const uint16_t *src, int w, int h, int chroma, int qp, uint8_t *dst, int capacity) {
    const kvz_api *api = kvz_api_get(10);
    if (!api || w%8 || h%8 || w<=0 || h<=0 || (chroma!=2 && chroma!=3)) return -1;
    kvz_config *cfg = api->config_alloc();
    kvz_encoder *enc = NULL;
    kvz_picture *pic = NULL;
    kvz_data_chunk *stream = NULL;
    int result = -2;
    if (!cfg || !api->config_init(cfg)) goto done;
    cfg->enable_logging_output = 0;
    if (!api->config_parse(cfg, "preset", "ultrafast")) goto done;
    cfg->width = w;
    cfg->height = h;
    cfg->input_bitdepth = 10;
    cfg->input_format = chroma == 3 ? KVZ_FORMAT_P444 : KVZ_FORMAT_P422;
    cfg->chroma_format = (enum kvz_chroma_format)chroma;
    cfg->intra_period = 1;
    cfg->gop_len = 0;
    cfg->threads = cfg->owf = cfg->wpp = 0;
    cfg->add_encoder_info = cfg->aud_enable = 0;
    cfg->hash = KVZ_HASH_NONE;
    cfg->vui.fullrange = 1;
    cfg->vui.colorprim = 1;
    cfg->vui.transfer = 13;
    cfg->vui.colormatrix = 1;
    cfg->lossless = qp < 0;
    cfg->qp = qp < 0 ? 8 : qp;
    enc = api->encoder_open(cfg);
    result = -3;
    if (!enc) goto done;
    pic = api->picture_alloc_csp((enum kvz_chroma_format)chroma, w, h);
    if (!pic) goto done;
    for (int c = 0; c < 3; c++) {
        int width = c && chroma == 2 ? w/2 : w;
        int stride = c && chroma == 2 ? pic->stride/2 : pic->stride;
        for (int i = 0; i < h; ++i) {
            memcpy(pic->data[c] + i*stride, src, width*2);
            src += width;
        }
    }
    uint32_t size = 0;
    result = -4;
    if (!api->encoder_encode(enc, pic, &stream, &size, NULL, NULL, NULL)) goto done;
    if (!stream && !api->encoder_encode(enc, NULL, &stream, &size, NULL, NULL, NULL)) goto done;
    if (!stream || !size || size > (uint32_t)capacity) goto done;
    result = 0;
    for (kvz_data_chunk *p = stream; p; p = p->next) {
        if (p->len > size-result) { result = -5; break; }
        memcpy(dst+result, p->data, p->len);
        result += p->len;
    }
done:
    if (pic) api->picture_free(pic);
    if (stream) api->chunk_free(stream);
    if (enc) api->encoder_close(enc);
    if (cfg) api->config_destroy(cfg);
    return result;
}
