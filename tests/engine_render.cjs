// Node harness for the same reader, mapper, WebAssembly codecs and writer as the worker.
// node tests/engine_render.cjs photo.HIF tmp/new-folder [--422] [--camera "EOS R5"]
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {createHash} = require('node:crypto');
const sha = bytes => createHash('sha256').update(bytes).digest('hex');
const [input, output, ...flags] = process.argv.slice(2);
const camera = flags.includes('--camera') ? flags[flags.indexOf('--camera')+1] : 'EOS R5 Mark II';
const source = name => fs.readFileSync(path.resolve(__dirname, '../web/', name + '.js'), 'utf8');
const code = ['canon', 'windows', 'reader', 'writer', 'decode', 'encode', 'engine'].map(source).join('\n');
const engine = new Function('require', '__dirname', code + `
  return initEngine(initCanon(), initWindows(), initReader(), initWriter(), initDecode, initEncode);
`)(require, __dirname);

async function run() {
  const bytes = fs.readFileSync(input);
  fs.mkdirSync(output, {recursive: true});
  const save = (name, data) => fs.writeFileSync(path.join(output, name), data, {flag: 'wx'});
  const file = new Blob([bytes], {type: 'image/heic'});
  const progress = () => {};
  const start = Date.now();
  const frame = await engine.render(file, {camera}, true, progress);
  const {width, height} = frame.info;
  const {bins, images, w, h} = frame.preview;
  assert.equal(frame.rgb.length, width * height * 3);
  assert.equal(bins.length, 6 * 256);
  assert.equal(images.length, 2);
  for (const image of images) assert.equal(image.length, w * h * 4);
  const counts = Array.from({length: 6}, (_, i) =>
    bins.subarray(256*i, 256*(i+1)).reduce((a, b) => a+b, 0));
  for (const n of counts) assert.equal(n, width * height);
  const rgb = Buffer.from(frame.rgb.buffer, frame.rgb.byteOffset, frame.rgb.byteLength);
  const result = {
    ...frame.info, source_sha256: sha(bytes), rgb10_sha256: sha(rgb),
    counts, renderMs: Date.now() - start
  };
  console.log(path.basename(input), JSON.stringify(result));
  save('frame.json', JSON.stringify(result));
  save('rgb.u16', rgb);
  for (const master of flags.includes('--422') ? [true, false] : [true]) {
    const begin = Date.now();
    const image = await engine.encode(frame, master, progress);
    assert.equal(image.type, 'image/heic');
    const name = master ? '444.heic' : '422.heic';
    save(name, Buffer.from(await image.arrayBuffer()));
    console.log(path.basename(input), name, image.size, Date.now() - begin, 'ms');
  }
}
run().catch(error => {console.error(error); process.exitCode = 1;});
