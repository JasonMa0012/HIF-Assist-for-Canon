// Run with Node. No native APIs, photos or installed dependencies are needed.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const page = vm.createContext({});
vm.runInContext(fs.readFileSync(path.join(__dirname, '../web/windows.js'), 'utf8'), page);
const worker = vm.runInNewContext('(' + page.initWindows.toString() + ')()');

// Synthetic full-range Y'CbCr and reference RGB10 for Photos and Explorer.
// The reference uses Direct2D HDR Tone Map on WARP with a 300-nit SDR
// target, then each mode's output transfer. This checks the numerical port
// separately from any application-specific scaling or capture error.
const cases = [
    [0, 512, 512,       1, 1, 1,          0, 0, 0],
    [40, 512, 512,      12, 12, 12,       0, 0, 0],
    [100, 512, 512,     64, 64, 64,       62, 62, 62],
    [350, 512, 512,     316, 316, 316,    314, 314, 314],
    [500, 512, 512,     655, 655, 655,    653, 653, 653],
    [699, 512, 512,     981, 981, 981,    979, 979, 979],
    [1023, 512, 512,    1023, 1023, 1023, 1021, 1021, 1021],
    [340, 610, 512,     241, 257, 761,    239, 255, 759],
    [502, 401, 556,     1001, 605, 0,     999, 603, 0],
    [701, 470, 415,     0, 1023, 680,     0, 1023, 678],
    [428, 560, 654,     1023, 0, 724,     1023, 0, 722],
    [530, 583, 392,     0, 929, 1023,     0, 927, 1023],
    [245, 427, 618,     539, 43, 23,      537, 41, 18],
    [106, 495, 480,     26, 86, 51,       22, 84, 49],
];
const component = i => Uint16Array.from(cases, row => row[i]);
const y = Uint16Array.from({length: 1024}, (_, i) => i);
const c = new Uint16Array(512).fill(512);
const u = Uint16Array.from(c, (_, i) => (i * 37) & 1023);
const v = Uint16Array.from(c, (_, i) => (469 - i * 83) & 1023);
const full = a => Uint16Array.from(y, i => a[i >> 1]);
const a = new Uint16Array(3072), b = new Uint16Array(a.length);
for (const mode of ['photos', 'explorer']) {
    const row = mode === 'photos' ? page.WindowsPreview.create() : page.WindowsPreview.create(mode);
    const convert = worker.create(mode);
    const out = new Uint16Array(3 * cases.length);
    row(component(0), component(1), component(2), out, 0);
    const start = mode === 'photos' ? 3 : 6;
    assert.deepEqual([...out], cases.flatMap(test => test.slice(start, start + 3)));
    row(y, c, c, a);
    for (let i = 0; i < a.length; i += 3) {
        assert.ok(!i || a[i] >= a[i - 3]);
        assert.ok(Math.abs(a[i] - a[i + 1]) <= 1 && Math.abs(a[i] - a[i + 2]) <= 1);
    }
    // Odd row width, a partially used last pair and an untouched spare pixel.
    a.fill(65535);
    b.fill(65535);
    const odd = y.subarray(0, 1023);
    row(odd, u, v, a);
    convert(odd, full(u), full(v), b, 0);
    assert.deepEqual(a, b);
    assert.ok(a.subarray(0, -3).every(value => value <= 1023));
    assert.ok(a.subarray(-3).every(value => value === 65535));
    assert.throws(() => row(y, u, v, a, 0), /Invalid/);
    assert.throws(() => row(y, u, v, a, 2), /Invalid/);
    assert.throws(() => row(y, u, v, a.subarray(1)), /Invalid/);
}
assert.throws(() => worker.create('unknown'), /Unsupported/);
console.log('Windows preview checks passed for Photos and Explorer');
