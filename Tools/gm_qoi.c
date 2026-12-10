/* Small independent decoder for the GameMaker FIOQ pixel format.
 * Format reference: https://github.com/brunardo19/GameMaker-QOI-decoder/blob/main/Specification.md
 * No GameMaker runtime or third-party decoder code is included.
 */
#include <stdint.h>
#include <stddef.h>
#include <string.h>
static int signed_bits(int x, int bits) { int mask = 1 << (bits - 1); return (x ^ mask) - mask; }
int decode_fioq(const uint8_t *src, size_t len, uint8_t *dst, size_t pixels) {
    uint8_t index[64][4] = {{0}}, px[4] = {0,0,0,255};
    size_t in = 12, out = 0;
    while (out < pixels) {
        if (in >= len) return -1;
        unsigned op = src[in++], run = 1;
        if (op < 64) memcpy(px, index[op], 4);
        else if (op < 96) run = (op & 31) + 1;
        else if (op < 128) {
            if (in >= len) return -2;
            run = ((op & 31) << 8) + src[in++] + 33;
        } else if (op < 192) {
            px[0] += signed_bits((op >> 4) & 3, 2);
            px[1] += signed_bits((op >> 2) & 3, 2);
            px[2] += signed_bits(op & 3, 2);
        } else if (op < 224) {
            if (in >= len) return -3;
            unsigned v = src[in++];
            px[0] += signed_bits(op & 31, 5);
            px[1] += signed_bits(v >> 4, 4);
            px[2] += signed_bits(v & 15, 4);
        } else if (op < 240) {
            if (in + 2 > len) return -4;
            unsigned v = ((op & 15) << 16) | (src[in] << 8) | src[in+1]; in += 2;
            for (int c = 0; c < 4; c++) px[c] += signed_bits((v >> (15 - 5*c)) & 31, 5);
        } else {
            for (int c = 0; c < 4; c++) if (op & (8 >> c)) {
                if (in >= len) return -5;
                px[c] = src[in++];
            }
        }
        if (out + run > pixels) return -6;
        if (op < 64 || op >= 128) memcpy(index[(px[0]^px[1]^px[2]^px[3]) & 63], px, 4);
        while (run--) { memcpy(dst + out*4, px, 4); out++; }
    }
    return (int)in;
}
