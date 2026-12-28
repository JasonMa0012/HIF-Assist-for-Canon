/* SDR preview for full-range BT.2020 NCL / ST 2084.
 * Independent numerical implementation. The color model was checked against
 * Direct2D on Windows 11, Shell thumbnails and SDR captures from Photos.
 * Keep this self-contained for serialization into a file:// worker.
 */
function initWindows() {
    'use strict';

    // Direct2D's SDR mapping with 300 cd/m² output uses a 75% working white
    // and a 4000 cd/m² source peak for these files. The final white adjustment
    // is folded into the normalization of the inverse LMS response.
    const peak = 4000, white = 225;
    const exponent = .58 * Math.log(peak) / (Math.log(318) * (1.25 - 5 / (.184 * peak)));
    function response(nits) {
        const p = (nits / (2 * peak)) ** exponent;
        return .02 + 246 * p / (1 + p);
    }

    // Reference white used to place the knots in intensity space. The
    // Hunt-Pointer-Estevez transform below is also used for the actual pixels.
    function achromatic(nits) {
        const x = .9504285455 * nits, z = 1.08890045 * nits;
        return .4 * response(.4002 * x + .7075 * nits - .0807 * z) +
               .4 * response(-.228 * x + 1.15 * nits + .0612 * z) +
               .2 * response(.9184 * z);
    }
    const toe = achromatic(.1 * white), knee = achromatic(.6 * white) - .05;
    const ceiling = achromatic(peak), target = achromatic(white);
    function tone(i) {
        if (i < toe) {
            const t = i / toe;
            return t * (toe + .05 * t) / (1 - .65 * (1 - t) ** 2);
        }
        if (i <= knee) return i + .05;
        if (i >= ceiling) return target;
        const t = (i - knee) / (ceiling - knee + .00001);
        const a = (1 - t) ** 2 * target / (knee + .05);
        const b = t * (2 - t) * (.4 * peak / white);
        return (a * (knee + .05) + b * target) / (a + b);
    }

    // Use interpolated scalar functions to avoid pow() in the per-pixel loop.
    // Square-root sampling preserves the steep response near black.
    const size = 16384;
    function table(fn) {
        const values = new Float64Array(size + 2);
        for (let i = 0; i <= size; ++i) values[i] = fn(i / size);
        values[size + 1] = values[size];
        return values;
    }
    function sample(values, index) {
        const i = index | 0;
        return values[i] + (values[i + 1] - values[i]) * (index - i);
    }
    let curves;
    function prepare() {
        const pq = table(x => {
            const p = x ** (32 / 2523);
            return 10000 * (Math.max(0, p - 3424 / 4096) / (2413 / 128 - 2392 / 128 * p)) ** (16384 / 2610);
        });
        const compress = table(x => response(10240 * x * x));
        const expand = table(x => {
            const p = 64 * x - .02;
            return 2 * peak / white * (Math.abs(p) / (246 - p)) ** (1 / exponent);
        });
        const intensity = table(x => tone(144 * x));
        const chroma = table(x => x ? Math.min(1, tone(144 * x) / (144 * x)) ** 1.2 : 1);
        return {pq, compress, expand, intensity, chroma};
    }

    function create(mode = 'photos') {
        if (mode !== 'photos' && mode !== 'explorer') {
            throw new RangeError('Unsupported Windows preview mode');
        }
        if (!curves) curves = prepare();
        const {pq, compress, expand, intensity, chroma} = curves;
        // Target mean patch values, without baking the Shell's 8-bit dither
        // into a 10-bit image. The measured thumbnail transfer uses a power
        // curve even in deep shadows and averages half an 8-bit code lower.
        const clip = mode === 'explorer' ? (1 + .5 / (255 * 1.055)) ** 2.4 : 1;
        const transferScale = size / Math.sqrt(clip);
        const transfer = table(x => {
            const linear = x * x * clip;
            const power = 1.055 * linear ** (1 / 2.4) - .055;
            if (mode === 'explorer') return 1023 * Math.max(0, power - .5 / 255);
            return 1023 * (linear <= .0031308 ? 12.92 * linear : power);
        });
        function encode(value) {
            if (value <= 0) return 0;
            if (value >= clip) return 1023;
            return Math.round(sample(transfer, Math.sqrt(value) * transferScale));
        }
        function decode(code) {
            // Measured WIC PQ normalization is code / 1024, including the
            // fractional part of Y'CbCr conversion before the EOTF.
            return sample(pq, Math.min(1024, Math.max(0, code)) * (size / 1024));
        }
        function lms(nits) {
            return sample(compress, Math.sqrt(nits) * (size / Math.sqrt(10240)));
        }
        function inverse(c) {
            return sample(expand, Math.min(64, Math.max(0, c)) * (size / 64));
        }
        return function convertRow(y, cb, cr, out, shift = 1) {
            const width = y.length;
            const samples = shift === 1 ? (width + 1) >>> 1 : width;
            if ((shift !== 1 && shift !== 0) || cb.length < samples || cr.length < samples ||
                out.length < 3 * width) {
                throw new RangeError('Invalid YCbCr row or RGB output buffer');
            }
            for (let x = 0, n = 0; x < width; ++x) {
                const u = cb[x >> shift] - 512, v = cr[x >> shift] - 512;
                const r = decode(y[x] + 1.4746 * v);
                const g = decode(y[x] - .164553126844 * u - .571353126844 * v);
                const b = decode(y[x] + 1.8814 * u);
                // BT.2020 → XYZ D65 → LMS, with the matrices combined.
                const l = lms(.440771010928 * r + .535293854086 * g + .023920636506 * b);
                const m = lms(.156878808800 * r + .748443177044 * g + .094624397135 * b);
                const s = lms(.025781961296 * g + .974408677002 * b);
                // Both opponent channels are scaled by the same factor.
                // Express their contribution as a residual about intensity.
                const i = .4 * (l + m) + .2 * s;
                const index = i * (size / 144);
                const level = sample(intensity, index), sat = sample(chroma, index);
                const L = inverse(level + sat * (l - i));
                const M = inverse(level + sat * (m - i));
                const S = inverse(level + sat * (s - i));
                // LMS → linear sRGB. Clip after the matrix to preserve hue.
                out[n++] = encode(5.432621471842 * L - 4.679097941348 * M + .246257255170 * S);
                out[n++] = encode(-1.105173629585 * L + 2.311198188183 * M - .205877375896 * S);
                out[n++] = encode(.028104138584 * L - .194661436329 * M + 1.166324994592 * S);
            }
        };
    }

    return {create};
}
globalThis.WindowsPreview = initWindows();
