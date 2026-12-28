// Assemble independently encoded, upright 10-bit HEVC pictures into one SDR grid.
function initWriter() {
  "use strict";
  function check(ok, message) {
    if (!ok) throw new Error("HEIC: " + message);
  }
  function u16(n) { return [n >>> 8, n & 255]; }
  function u32(n) { return [n >>> 24, (n >>> 16) & 255, (n >>> 8) & 255, n & 255]; }
  function concat(...parts) {
    const out = new Uint8Array(parts.reduce((n, part) => n + part.length, 0));
    let off = 0;
    for (const part of parts) {
      if (typeof part === "string") {
        for (let i = 0; i < part.length; i++) out[off++] = part.charCodeAt(i);
      } else {
        out.set(part, off);
        off += part.length;
      }
    }
    return out;
  }
  function box(type, ...parts) {
    const size = parts.reduce((n, part) => n + part.length, 8);
    return concat(u32(size), type, ...parts);
  }
  function full(type, ...parts) { return box(type, u32(0), ...parts); }

  function* nals(bytes) {
    check(bytes instanceof Uint8Array && bytes.length, "图块码流为空");
    let start = -1;
    for (let i = bytes.indexOf(1, 2); i >= 0; i = bytes.indexOf(1, i + 1)) {
      if (bytes[i - 1] || bytes[i - 2]) continue;
      const end = i - (i >= 3 && bytes[i - 3] === 0 ? 3 : 2);
      if (start >= 0) yield bytes.subarray(start, end);
      else check(bytes.subarray(0, end).every(b => !b), "无效的 Annex B 前缀");
      start = i + 1;
    }
    check(start >= 0, "找不到 HEVC 起始码");
    yield bytes.subarray(start);
  }

  // Parse just enough SPS syntax to copy the actual general_profile_tier_level
  // (including Range Extensions constraints) and verify each coded tile.
  function parseSps(sps, tileWidth, tileHeight, chroma) {
    const rbsp = new Uint8Array(sps.length);
    let size = 0;
    for (let i = 2; i < sps.length; i++) {
      if (sps[i] === 3 && sps[i - 1] === 0 && sps[i - 2] === 0) continue;
      rbsp[size++] = sps[i];
    }
    let pos = 0;
    function bits(n) {
      check(pos + n <= size * 8, "SPS 截断");
      let v = 0;
      while (n--) {
        v = v * 2 + ((rbsp[pos >> 3] >> (7 - (pos & 7))) & 1);
        pos++;
      }
      return v;
    }
    function ue() {
      let k = 0;
      while (!bits(1)) check(++k < 32, "SPS 指数码无效");
      return 2 ** k - 1 + bits(k);
    }
    bits(4);
    const layers = bits(3), nested = bits(1);
    const profile = rbsp.subarray(1, 13);
    pos += 96;
    if (layers) {
      const flags = Array.from({length: layers}, () => bits(2));
      pos += (8 - layers) * 2;
      for (const f of flags) pos += (f & 2 ? 88 : 0) + (f & 1 ? 8 : 0);
    }
    ue(); // sps_seq_parameter_set_id
    const format = ue();
    check([0, 420, 422, 444][format] === chroma, "SPS 与指定的色度采样不符");
    if (format === 3) check(!bits(1), "不支持独立颜色平面");
    let w = ue(), h = ue();
    if (bits(1)) {
      w -= (ue() + ue()) * (format === 3 ? 1 : 2);
      h -= (ue() + ue()) * (format === 1 ? 2 : 1);
    }
    check(w === tileWidth && h === tileHeight, "SPS 的有效尺寸与图块不符");
    check(ue() === 2 && ue() === 2, "SPS 不是 10 位");
    return concat([1], profile, [0xf0, 0, 0xfc, 0xfc | format, 0xfa, 0xfa, 0, 0,
                                ((layers + 1) << 3) | (nested << 2) | 3, 3]);
  }

  function configuration(sets, tileWidth, tileHeight, chroma) {
    check(sets.size === 3, "需要 VPS、SPS 和 PPS");
    const record = parseSps(sets.get(33), tileWidth, tileHeight, chroma);
    const arrays = [32, 33, 34].map(type => {
      const nal = sets.get(type);
      check(nal.length <= 65535, "HEVC 参数集过长");
      return concat([128 | type], u16(1), u16(nal.length), nal);
    });
    return box("hvcC", record, ...arrays);
  }

  function create({width, height, tileWidth, tileHeight, chroma}) {
    check([width, height, tileWidth, tileHeight].every(n =>
      Number.isInteger(n) && n > 0 && n <= 0xffffffff), "无效的网格或图块尺寸");
    check([420, 422, 444].includes(chroma), "未知的 HEVC 色度采样");
    const columns = Math.ceil(width / tileWidth), rows = Math.ceil(height / tileHeight);
    const count = rows * columns;
    check(rows <= 256 && columns <= 256 && count < 65535, "图块数量过多");
    const parts = [];
    let hvcc, total = 0;

    function add(bytes) {
      check(parts.length < count, "图块数量超过网格容量");
      const sets = new Map(), payload = [];
      let idr = false;
      for (const nal of nals(bytes)) {
        check(nal.length > 2 && !(nal[0] & 128) && (nal[1] & 7), "无效的 HEVC NAL");
        const type = nal[0] >> 1;
        if (type >= 32 && type <= 34) {
          check(!sets.has(type), "图块包含重复参数集");
          sets.set(type, nal);
        } else if (type < 32) {
          check(type === 19 || type === 20, "图块不是独立 IDR 图像");
          if (nal[2] & 128) {
            check(!idr, "图块包含多帧");
            idr = true;
          }
          payload.push(u32(nal.length), nal);
        } else if (type === 39 || type === 40) {
          payload.push(u32(nal.length), nal);
        }
      }
      check(idr, "缺少 IDR 图像");
      if (!hvcc || sets.size) {
        const next = configuration(sets, tileWidth, tileHeight, chroma);
        if (hvcc) check(next.length === hvcc.length && next.every((b, i) => b === hvcc[i]),
                         "图块之间的 HEVC 参数集不一致");
        hvcc = next;
      }
      const item = concat(...payload); // Own bytes even if the encoder reuses its WASM memory.
      parts.push(item);
      total += item.length;
    }

    function finish() {
      check(parts.length === count, "图块未集齐");
      const ftyp = box("ftyp", "heix", u32(0), "mif1heixmiaf");
      const handler = full("hdlr", u32(0), "pict", new Uint8Array(13));
      const wide = width > 65535 || height > 65535;
      const dim = wide ? u32 : u16;
      const grid = concat([0, +wide, rows - 1, columns - 1], dim(width), dim(height));
      const ids = parts.map((_, i) => u16(i + 2));
      const primary = u16(1);
      const idat = box("idat", grid);
      const pitm = full("pitm", primary);
      const iinf = full("iinf", u16(count + 1),
        box("infe", [2, 0, 0, 0], primary, u16(0), "grid", [0]),
        ...ids.map(id => box("infe", [2, 0, 0, 1], id, u16(0), "hvc1", [0])));
      const iref = full("iref", box("dimg", primary, u16(count), ...ids));
      const ipco = box("ipco",
        full("ispe", u32(width), u32(height)), hvcc,
        box("colr", "nclx", u16(1), u16(13), u16(1), [128]),
        full("ispe", u32(tileWidth), u32(tileHeight)), full("pixi", [3, 10, 10, 10]));
      const ipma = full("ipma", u32(count + 1), primary, [3, 1, 0x85, 3],
        ...ids.map(id => concat(id, [4, 0x82, 3, 4, 5])));
      const iprp = box("iprp", ipco, ipma);

      // iloc v1 uses method 1 (idat) for the grid and absolute 32-bit file
      // offsets for the HEVC items. A second pass only rebuilds small metadata.
      function metadata(start) {
        let offset = start;
        const iloc = box("iloc", [1, 0, 0, 0, 0x44, 0], u16(count + 1),
          primary, u16(1), u16(0), u16(1), u32(0), u32(grid.length),
          ...ids.map((id, i) => {
            const entry = concat(id, u16(0), u16(0), u16(1), u32(offset), u32(parts[i].length));
            offset += parts[i].length;
            return entry;
          }));
        return full("meta", handler, idat, iloc, iinf, pitm, iprp, iref);
      }
      const start = ftyp.length + metadata(0).length + 8;
      check(start + total <= 0xffffffff, "文件超过 32 位偏移范围");
      return new Blob([ftyp, metadata(start), concat(u32(total + 8), "mdat"), ...parts],
                      {type: "image/heic"});
    }
    return {add, finish};
  }
  return {create};
}

globalThis.HeifWriter = initWriter();
