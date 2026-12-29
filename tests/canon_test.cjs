// Node-only checks. The optional binary pipe accepts independent numerical probes.
const assert = require('node:assert/strict');
const {createHash} = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, '../web/canon.js'), 'utf8');
const scope = vm.createContext({});
vm.runInContext(source, scope);
const API = scope.Canon;
const worker = vm.runInNewContext('(' + scope.initCanon.toString() + ')()');
const pairs = [1, 2, 3].flatMap(t => API.peaks(t).map(p => [t, p]));

function verify() {
    const digest = createHash('sha256');
    assert.equal(pairs.length, 20);
    assert.equal(API.models[0].name, 'EOS R5 Mark II');
    assert.equal(new Set(API.models.map(m => m.name)).size, API.models.length);
    for (const model of API.models) {
        assert.equal(API.select('Canon ' + model.name).type, model.type);
        assert.equal(API.select(model.name, 633).peak, 633);
        assert.equal(API.select(model.name, 65535).peak, model.peak);
        assert.equal(API.select(model.name, 769).type, 1);
    }
    assert.equal(API.select('Canon EOS R5 C').type, 1);
    assert.equal(API.select('Canon EOS R5 Mark II').type, 3);
    assert.throws(() => API.create(3, 769), /Unsupported/);
    assert.throws(() => API.create(1, 520), /Unsupported/);
    assert.throws(() => API.create(1, 721, 8), /Unsupported/);
    const y = Uint16Array.from({length: 1024}, (_, i) => i);
    const c = Uint16Array.from({length: 512}, (_, i) => i * 37 & 1023);
    const d = Uint16Array.from({length: 512}, (_, i) => (469 - i * 83) & 1023);
    const full = a => Uint16Array.from(y, x => a[x >> 1]);
    const a = new Uint16Array(3 * y.length), b = new Uint16Array(a.length);
    for (const [type, peak] of pairs) {
        const run = API.create(type, peak);
        run(y, c, d, a);
        digest.update(a);
        worker.create(type, peak)(y, full(c), full(d), b, 0);
        assert.deepEqual(a, b);
        assert.ok(a.every(v => v <= 1023));
        const run12 = API.create(type, peak, 12);
        run12(y, c, d, b);
        assert.deepEqual(a, b.map(x => Math.round(x * 1023 / 4095)));
        assert.throws(() => run(y, c, d, a, 0), /Invalid/);
        assert.throws(() => run(y, c, d, a.subarray(1)), /Invalid/);
        const neutral = new Uint16Array(512).fill(512);
        run(y, neutral, neutral, a);
        digest.update(a);
        assert.deepEqual(Array.from(a.slice(0, 3)), [0, 0, 0]);
        const [decode, curve, [scale]] = API.parameters(type, peak);
        assert.ok(curve.every((v,i)=>i<=256 || v-curve[i-1]<=4));
        API.create(type, peak, 10, true)(y, neutral, neutral, b);
        const gray = rgb => Array.from(y, i => Math.round((rgb[i*3]+rgb[i*3+1]+rgb[i*3+2])/3));
        const exact = gray(a), optimized = gray(b);
        assert.equal(optimized[0], 0);
        assert.ok(optimized.every((v,i)=>!i || v>=optimized[i-1]));
        assert.ok(new Set(optimized.slice(0,129)).size > new Set(exact.slice(0,129)).size);
        assert.deepEqual(b.slice(512*3), a.slice(512*3));
        if (type===3) {
            // A smooth ramp alone misses raised blacks. Bound both the step
            // height and the average departure from the calibrated shadows.
            const mean = line => line.slice(0,129).reduce((sum,v)=>sum+v,0)/129;
            assert.ok(Math.abs(mean(optimized)-mean(exact))<1.1);
            assert.ok(new Set(optimized.slice(0,129)).size>=80);
        }
        for (let i=0; i<128; ++i) {
            assert.ok(optimized[i+1]-optimized[i]<=4);
        }
        if (type===3 && peak===721) {
            assert.deepEqual(exact.slice(52,54), [0,84]);
            assert.deepEqual(optimized.slice(52,54), [33,35]);
            assert.deepEqual(optimized.slice(70,73), [82,84,85]);
            // Shared near-black gain preserves color ratios. Saturated red
            // and blue outside the first two linear indices stay unchanged.
            const rgb = new Uint16Array(12);
            API.create(3,721,10,true)([52,52,42,52],[510,514,560,512],[514,510,512,548],rgb,0);
            assert.deepEqual(Array.from(rgb), [36,32,30,29,33,35,28,41,182,170,0,74]);
        }
        // At PQ 32 all Type 1/2 curves interpolate inside their first interval.
        if (type!==3) {
            API.create(type, peak, 12, true)(y, neutral, neutral, b);
            const x = decode[Math.round(32*scale*4)];
            assert.ok(x>0 && x<1);
            assert.equal(b[32*3],Math.round(x*curve[1]));
        }
    }
    // Independently measured CES 2.3.0.2 output for these ramps after 12→10 quantization.
    // Near black the Type 3 color matrix can decrease an individual channel by 1–2 codes.
    assert.equal(digest.digest('hex'), '4f1eb6b073956b023718a3bed75ca2cf392980e4da6d72fb3baa33ecd2c71e7b');
    console.log('Canon JS checks passed for both algorithms × ' + pairs.length + ' combinations');
}

function writeArray(a) {
    const buf = Buffer.from(a.buffer, a.byteOffset, a.byteLength);
    for (let i = 0; i < buf.length;) i += fs.writeSync(1, buf, i, buf.length - i);
}

function tables() {
    writeArray(API.parameters(...pairs[0])[0]);
    for (const pair of pairs) writeArray(API.parameters(...pair)[1]);
}

function render(width, height, selected) {
    const data = fs.readFileSync(0);
    const count = width * height;
    assert.equal(data.length, count * 4);
    const input = new Uint16Array(data.buffer, data.byteOffset, count * 2);
    const output = new Uint16Array(count * 3);
    for (const pair of (selected.length ? [selected] : pairs)) {
        const row = worker.create(...pair, 12);
        for (let i = 0; i < count; i += width) {
            const u = count + i / 2, v = u + count / 2;
            row(input.subarray(i, i + width), input.subarray(u, u + width / 2),
                input.subarray(v, v + width / 2), output.subarray(3 * i, 3 * (i + width)));
        }
        writeArray(output);
    }
}

if (process.argv[2] === '--tables') tables();
else if (process.argv[2] === '--render') render(+process.argv[3], +process.argv[4], process.argv.slice(5).map(Number));
else verify();
