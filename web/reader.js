// HEIF still images. Self-contained so the page can also install it in its worker.
function initReader() {
  "use strict";

  function check(ok, reason = "容器数据截断或偏移越界") {
    if (!ok) throw new Error("HEIF: " + reason);
  }

  // Each cursor is confined to its box. No payload copy for single-extent items.
  class Cursor {
    constructor(data) {
      this.data = data;
      this.pos = 0;
    }
    get left() { return this.data.length - this.pos; }
    take(n) {
      check(n >= 0 && n <= this.left);
      this.pos += n;
      return this.data.subarray(this.pos - n, this.pos);
    }
    uint(n) {
      check(n <= 8 && n <= this.left);
      let value = 0;
      while (n--) value = value * 256 + this.data[this.pos++];
      check(Number.isSafeInteger(value));
      return value;
    }
    fourCC() { return String.fromCharCode(...this.take(4)); }
    version(max = 0) {
      const v = this.uint(1);
      check(v <= max, "不支持的容器版本");
      this.flags = this.uint(3);
      return v;
    }
    *boxes() {
      while (this.left) {
        let size = this.uint(4);
        const type = this.fourCC();
        if (size === 1) size = this.uint(8) - 16;
        else size = size === 0 ? this.left : size - 8;
        yield {type, data: this.take(size)};
      }
    }
  }

  function box(boxes, type) {
    const item = boxes.find(b => b.type === type);
    check(item, "缺少 " + type);
    return new Cursor(item.data);
  }

  function join(parts, size) {
    const data = new Uint8Array(size);
    let offset = 0;
    for (const part of parts) {
      data.set(part, offset);
      offset += part.length;
    }
    return data;
  }

  function locations(c, file, idat) {
    const v = c.version(2);
    const a = c.uint(1), b = c.uint(1);
    const offsetSize = a >> 4, lengthSize = a & 15;
    const baseSize = b >> 4, indexSize = v ? b & 15 : 0;
    const result = new Map();
    const idSize = v === 2 ? 4 : 2;
    for (let count = c.uint(idSize); count; count--) {
      const id = c.uint(idSize);
      const method = v ? c.uint(2) : 0;
      const ref = c.uint(2), base = c.uint(baseSize);
      const source = method === 0 ? file : method === 1 ? idat : null;
      const extents = [];
      let size = 0;
      for (let n = c.uint(2); n; n--) {
        c.uint(indexSize);
        const off = base + c.uint(offsetSize), length = c.uint(lengthSize);
        if (source && !ref) {
          const end = length ? off + length : source.length;
          check(off <= end && end <= source.length);
          size += end - off;
          check(size <= source.length);
          extents.push(source.subarray(off, end));
        }
      }
      check(!result.has(id), "重复的 iloc 条目");
      result.set(id, {extents, size});
    }
    return id => {
      const entry = result.get(id);
      check(entry?.size, "图像数据缺失或位于外部文件");
      return entry.extents.length === 1 ? entry.extents[0] : join(entry.extents, entry.size);
    };
  }

  function itemTypes(c) {
    const result = new Map();
    const count = c.uint(c.version(1) ? 4 : 2);
    for (const {type, data} of c.boxes()) {
      if (type !== "infe") continue;
      const e = new Cursor(data);
      const version = e.version(3);
      check(version >= 2, "需要带类型的 HEIF 条目");
      const id = e.uint(version === 2 ? 2 : 4);
      check(!result.has(id) && id, "重复或无效的图像编号");
      const protection = e.uint(2);
      result.set(id, protection ? "protected" : e.fourCC());
    }
    check(count === result.size, "iinf 条目数量不匹配");
    return result;
  }

  function references(meta, primary, types) {
    const tiles = [], exif = [];
    for (const ref of meta.filter(b => b.type === "iref")) {
      const c = new Cursor(ref.data);
      const idSize = c.version(1) ? 4 : 2;
      for (const {type, data} of c.boxes()) {
        if (type !== "dimg" && type !== "cdsc") continue;
        const r = new Cursor(data);
        const from = r.uint(idSize);
        for (let count = r.uint(2); count; count--) {
          const to = r.uint(idSize);
          if (type === "dimg" && from === primary) tiles.push(to);
          if (type === "cdsc" && to === primary && types.get(from) === "Exif") exif.push(from);
        }
      }
    }
    return {tiles, exif: exif[0]};
  }

  function properties(c) {
    const children = [...c.boxes()];
    const props = [...box(children, "ipco").boxes()];
    const result = new Map();
    for (const child of children.filter(b => b.type === "ipma")) {
      const assoc = new Cursor(child.data);
      const idSize = assoc.version(1) ? 4 : 2;
      const wide = assoc.flags & 1;
      for (let count = assoc.uint(4); count; count--) {
        const id = assoc.uint(idSize);
        const list = result.get(id) || [];
        for (let n = assoc.uint(1); n; n--) {
          const index = assoc.uint(wide ? 2 : 1) & (wide ? 0x7fff : 0x7f);
          check(index <= props.length, "属性索引越界");
          if (index) list.push(props[index - 1]);
        }
        result.set(id, list);
      }
    }
    return id => result.get(id) || [];
  }

  function dimensions(props) {
    const c = box(props, "ispe");
    c.version();
    const width = c.uint(4), height = c.uint(4);
    check(width && height && width * height <= 0x7fffffff, "图像尺寸无效");
    return {width, height};
  }

  function grid(data, count, width, height) {
    const c = new Cursor(data);
    check(c.uint(1) === 0, "不支持的网格版本");
    const size = c.uint(1) & 1 ? 4 : 2;
    const rows = c.uint(1) + 1, columns = c.uint(1) + 1;
    check(columns * rows === count && c.uint(size) === width && c.uint(size) === height,
          "主图尺寸或引用数量与网格不一致");
    return {columns, rows};
  }

  // Exif data blocks start with an offset relative to the end of that offset field.
  function metadata(bytes) {
    const result = {model: "", modelId: null, peak: null, orientation: 1};
    if (!bytes) return result;
    const c = new Cursor(bytes);
    c.take(c.uint(4));
    const data = c.take(c.left);
    const view = new DataView(data.buffer, data.byteOffset, data.length);
    const le = data[0] === 73;
    const short = p => view.getUint16(p, le);
    const long = p => view.getUint32(p, le);
    check(data.length >= 8 && short(0) === (le ? 0x4949 : 0x4d4d) && short(2) === 42, "无效的 EXIF");
    function entry(base, tag, type, count) {
      check(base + 2 <= data.length);
      const end = base + 2 + short(base) * 12;
      check(end <= data.length);
      for (let p = base + 2; p < end; p += 12) {
        if (short(p) !== tag || short(p + 2) !== type) continue;
        if (count === undefined || long(p + 4) === count) return p + 8;
      }
      return 0;
    }
    const root = long(4);
    function ascii(tag) {
      const p = entry(root, tag, 2);
      if (!p) return "";
      const n = long(p - 4), off = n > 4 ? long(p) : p;
      check(n <= 1024 && off + n <= data.length);
      return String.fromCharCode(...data.subarray(off, off + n)).split("\0")[0].trim();
    }
    result.model = ascii(0x110);
    const rotate = entry(root, 0x112, 3, 1);
    if (rotate && short(rotate) >= 1 && short(rotate) <= 8) result.orientation = short(rotate);
    if (!/^Canon\b/i.test(ascii(0x10f) || result.model)) return result;
    const exif = entry(root, 0x8769, 4, 1);
    const note = exif && entry(long(exif), 0x927c, 7);
    if (note && long(note - 4) > 4) {
      const base = long(note);
      const model = entry(base, 0x10, 4, 1);
      if (model) result.modelId = long(model);
      const peak = entry(base, 0x404b, 3, 2);
      if (peak && short(peak + 2) === 0 && short(peak) > 0 && short(peak) <= 1023) {
        result.peak = short(peak); // PQ code value, not nits.
      }
    }
    return result;
  }

  // Compose transformative properties in association order. Canon repeats the
  // same rotation in Exif and irot, so Exif is only a fallback.
  function orientation(props, fallback) {
    const ccw = [0, 8, 5, 6, 7, 4, 1, 2, 3];
    const flipY = [0, 4, 3, 2, 1, 8, 7, 6, 5];
    const flipX = [0, 2, 1, 4, 3, 6, 5, 8, 7];
    let value = 1, transformed = false;
    for (const {type, data} of props) {
      if (type !== "irot" && type !== "imir") continue;
      check(data.length === 1 && data[0] < (type === "irot" ? 4 : 2), "方向属性无效");
      transformed = true;
      if (type === "imir") value = (data[0] ? flipX : flipY)[value];
      else for (let n = data[0]; n; n--) value = ccw[value];
    }
    return transformed ? value : fallback;
  }

  function color(props) {
    let fullRange, pixi;
    for (const {type, data} of props) {
      if (type === "colr") {
        const c = new Cursor(data);
        if (c.fourCC() !== "nclx") continue;
        check(c.uint(2) === 9 && c.uint(2) === 16 && c.uint(2) === 9, "需要 BT.2020 PQ 非恒定亮度图像");
        const range = c.uint(1);
        check((range === 0 || range === 128) && (fullRange === undefined || fullRange === !!range),
              "无效的 nclx 范围标记");
        fullRange = !!range;
      } else if (type === "pixi") {
        const c = new Cursor(data);
        c.version();
        pixi = Array.from(c.take(c.uint(1)));
        check(pixi.length === 3 && pixi.every(v => v === 10), "需要每通道 10 位图像");
      }
    }
    return {fullRange, pixi};
  }

  const startCode = new Uint8Array([0, 0, 0, 1]);
  function config(data) {
    const c = new Cursor(data);
    check(c.uint(1) === 1, "无效的 hvcC");
    c.take(15);
    const chroma = [0, 420, 422, 444][c.uint(1) & 3];
    const bitDepth = 8 + (c.uint(1) & 7);
    check(chroma && bitDepth === 10 && (c.uint(1) & 7) === 2, "需要 10 位 HEVC 彩色图像");
    c.take(2);
    const lengthSize = (c.uint(1) & 3) + 1;
    const parts = [], sets = new Set();
    let size = 0;
    for (let n = c.uint(1); n; n--) {
      const type = c.uint(1) & 63;
      for (let k = c.uint(2); k; k--) {
        const nal = c.take(c.uint(2));
        check(nal.length >= 2 && ((nal[0] >> 1) & 63) === type, "hvcC 参数集无效");
        parts.push(startCode, nal);
        size += 4 + nal.length;
        sets.add(type);
      }
    }
    check(sets.has(32) && sets.has(33) && sets.has(34), "hvcC 缺少 VPS、SPS 或 PPS");
    return {chroma, bitDepth, lengthSize, header: join(parts, size)};
  }

  function annexB(data, {header, lengthSize}) {
    const c = new Cursor(data);
    const parts = [header];
    let size = header.length;
    while (c.left) {
      const nal = c.take(c.uint(lengthSize));
      check(nal.length >= 2, "HEVC NAL 长度无效");
      parts.push(startCode, nal);
      size += 4 + nal.length;
    }
    return join(parts, size);
  }

  function read(bytes) {
    check(bytes instanceof Uint8Array, "需要 Uint8Array");
    const top = [...new Cursor(bytes).boxes()];
    box(top, "ftyp");
    const m = box(top, "meta");
    m.version();
    const meta = [...m.boxes()];
    const p = box(meta, "pitm");
    const primary = p.uint(p.version(1) ? 4 : 2);
    const types = itemTypes(box(meta, "iinf"));
    const {tiles, exif} = references(meta, primary, types);
    const get = locations(box(meta, "iloc"), bytes, meta.find(b => b.type === "idat")?.data);
    const props = properties(box(meta, "iprp"));
    const root = props(primary);
    const {width, height} = dimensions(root);
    const isGrid = types.get(primary) === "grid";
    const ids = isGrid ? tiles : [primary];
    const {columns, rows} = isGrid ? grid(get(primary), ids.length, width, height) : {columns: 1, rows: 1};
    const {width: tileWidth, height: tileHeight} = dimensions(props(ids[0]));
    check((columns - 1) * tileWidth < width && width <= columns * tileWidth &&
          (rows - 1) * tileHeight < height && height <= rows * tileHeight, "网格未覆盖整张图像");

    const mainColor = color(root);
    const cache = new Map(), configs = [];
    let {fullRange, pixi} = mainColor;
    for (const id of ids) {
      check(types.get(id) === "hvc1", "需要 HEVC 静态图像");
      const list = props(id);
      const dim = dimensions(list);
      check(dim.width === tileWidth && dim.height === tileHeight, "图块尺寸不一致");
      const tileColor = color(list);
      const range = tileColor.fullRange ?? mainColor.fullRange;
      check(range !== undefined, "缺少 BT.2020 PQ 的 nclx 标记");
      check(fullRange === undefined || range === fullRange, "图块范围标记不一致");
      fullRange = range;
      pixi ??= tileColor.pixi;
      const record = box(list, "hvcC").data;
      if (!cache.has(record)) cache.set(record, config(record));
      const cfg = cache.get(record);
      check(!configs.length || cfg.chroma === configs[0].chroma, "图块色度采样不一致");
      configs.push(cfg);
    }
    const info = metadata(exif ? get(exif) : null);
    const {chroma, bitDepth} = configs[0];
    return {
      ...info, orientation: orientation(root, info.orientation),
      width, height, columns, rows, tileWidth, tileHeight, chroma, bitDepth, fullRange,
      pixi: pixi ?? null,
      nclx: {colorPrimaries: 9, transferCharacteristics: 16, matrixCoefficients: 9, fullRange},
      tile(index) {
        check(Number.isInteger(index) && index >= 0 && index < ids.length, "图块索引越界");
        return annexB(get(ids[index]), configs[index]);
      }
    };
  }
  return {read};
}

globalThis.HeifReader = initReader();
