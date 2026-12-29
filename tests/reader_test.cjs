// Synthetic BMFF fixtures. The NALs test framing and order only, not HEVC decoding.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.resolve(__dirname, '../web/reader.js'), 'utf8');
const scope = {Uint8Array};
vm.runInNewContext(source, scope);
const {read} = vm.runInNewContext('(' + scope.initReader.toString() + ')()', {Uint8Array});
const join = (...parts) => Buffer.concat(parts.map(part => Buffer.from(part)));
const u16 = n => [n >> 8, n];
const u32 = n => [n >>> 24, n >>> 16, n >>> 8, n];
const box = (type, ...parts) => {
  const body = join(type, ...parts);
  return join(u32(body.length + 4), body);
};
const ispe = (w, h) => box('ispe', u32(0), u32(w), u32(h));
const colr = (trc, range) => box('colr', 'nclx', u16(9), u16(trc), u16(9), [range]);
const paramSets = [32, 33, 34].map(t => join([0x80 | t], u16(1), u16(3), [2*t, 1, t]));

// Use 32-bit IDs, wide property indices, 64-bit extents, split NALs, a nonzero
// byteOffset, unrelated image properties and a deliberately non-numeric dimg order.
function fixture({single = false, transform = [], range = 128, depth = 10, trc = 16,
                  noColor = false, conflict = false, gridWidth = 127, nalLength = 3} = {}) {
  const root = 77000;
  const ids = single ? [root] : [80004, 80001, 80003, 80002];
  const dimensions = single ? [64, 64] : [127, 119];
  const items = [], props = [], associations = [], offsets = [], chunks = [];
  let pos = 0;
  const addProp = p => props.push(p);
  const add = (id, type, data, indices) => {
    items.push(box('infe', [3, 0, 0, 0], u32(id), u16(0), type, [0]));
    associations.push(join(u32(id), [indices.length], ...indices.map(k => u16(0x8000 | k))));
    offsets.push(join(u32(id), u16(1), u16(0), u16(2),
                      u32(0), u32(pos), u32(0), u32(1),
                      u32(0), u32(pos + 2), u32(0), u32(data.length-1)));
    chunks.push(data.subarray(0, 1), [255], data.subarray(1));
    pos += data.length + 1;
  };
  const meta = [box('pitm', [1, 0, 0, 0], u32(root))];
  const pixi = addProp(box('pixi', u32(0), [3, depth, depth, depth]));
  const space = addProp(ispe(64, 64));
  const hvcc = addProp(box('hvcC', [1], Buffer.alloc(15), [254, 250, 250, 0, 0, 13, 3], ...paramSets));
  const color = addProp(colr(trc, range));
  const other = addProp(colr(16, 0));
  const primary = [pixi, ...transform.map(([type, value]) => addProp(box(type, [value])))];
  if (!noColor) primary.push(color);
  if (!single) {
    add(root, 'grid', join([0, 1, 1, 1], u32(gridWidth), u32(dimensions[1])),
        [...primary, addProp(ispe(...dimensions))]);
  }
  for (const id of [...ids].sort()) {
    const indices = [hvcc, space];
    if (single) indices.push(...primary);
    if (conflict && id === ids[2]) indices.push(other);
    add(id, 'hvc1', join(u16(nalLength), [38, 1, id & 255]), indices);
  }
  // A second independent grid must not affect primary image selection.
  add(90000, 'grid', join([0, 0, 0, 0], u16(64), u16(64)), [space, other]);
  // Little-endian TIFF with just EXIF orientation 6.
  add(90001, 'Exif', join(u32(6), 'Exif\0\0II', [42, 0, 8, 0, 0, 0, 1, 0,
                          18, 1, 3, 0, 1, 0, 0, 0, 6, 0, 0, 0, 0, 0, 0, 0]), []);
  meta.push(box('iref', [1, 0, 0, 0],
                box('dimg', u32(90000), u16(1), u32(ids[0])),
                box('cdsc', u32(90001), u16(1), u32(root)),
                ...(single ? [] : [box('dimg', u32(root), u16(ids.length), ...ids.map(u32))])),
            box('iinf', [1, 0, 0, 0], u32(items.length), ...items),
            box('iprp', box('ipco', ...props), box('ipma', [1, 0, 0, 1], u32(items.length), ...associations)),
            box('iloc', [2, 0, 0, 0, 0x88, 0], u32(items.length), ...offsets),
            box('idat', ...chunks));
  return join([92, 13], box('ftyp', 'heix', u32(0), 'mif1heix'), box('meta', u32(0), ...meta)).subarray(2);
}

// Reuse the exact JS cases as native reader inputs. Zero denotes rejection,
// 1..8 the expected orientation of the primary image after all transforms.
const cases = [];
function sample(bytes, orientation) {
  cases.push({bytes, orientation});
  return bytes;
}
const image = read(sample(fixture(), 6));
assert.deepEqual([image.width, image.height, image.tileWidth, image.tileHeight,
                  image.rows, image.columns], [127, 119, 64, 64, 2, 2]);
assert.equal(image.peak, null);
assert.equal(image.fullRange, true);
assert.equal(image.orientation, 6);
const ids = [80004, 80001, 80003, 80002];
ids.forEach((id, i) => {
  const params = [32, 33, 34].map(t => [0, 0, 0, 1, 2*t, 1, t]);
  assert.deepEqual(Buffer.from(image.tile(i)), join(...params, [0, 0, 0, 1, 38, 1, id]));
});
assert.equal(read(sample(fixture({single: true, range: 0}), 6)).fullRange, false);
for (let i = 0; i < 4; i++) {
  const rotation = ['irot', i];
  const check = (expected, ...transform) =>
    assert.equal(read(sample(fixture({transform}), expected)).orientation, expected);
  check([1, 8, 3, 6][i], rotation);
  check([4, 5, 2, 7][i], rotation, ['imir', 0]);
  check([2, 7, 4, 5][i], rotation, ['imir', 1]);
  check([2, 5, 4, 7][i], ['imir', 1], rotation);
}
for (const options of [{gridWidth: 128}, {range: 127}, {depth: 8}, {noColor: true},
                       {trc: 13}, {conflict: true}, {transform: [['imir', 3]]}]) {
  assert.throws(() => read(sample(fixture(options), 0)), /HEIF/);
}
assert.throws(() => read(sample(fixture({nalLength: 4}), 0)).tile(0), /HEIF/);
assert.throws(() => read(sample(fixture().subarray(0, -1), 0)), /HEIF/);
assert.throws(() => image.tile(-1), /HEIF/);
assert.throws(() => image.tile(4), /HEIF/);
console.log('HEIF reader framing, grid order, transforms, color signaling and invalid inputs passed');
if (process.argv[2] === '--fixtures') {
  const dir = path.resolve(process.argv[3]);
  fs.mkdirSync(dir);
  cases.forEach(({bytes, orientation}, i) =>
    fs.writeFileSync(path.join(dir, orientation + '_' + (i+1) + '.HIF'), bytes, {flag: 'wx'}));
  console.log('Exported %d native reader fixtures', cases.length);
}
