// Each job owns one Worker. It can be terminated even during a synchronous codec call.
// Keep the functions self-contained so double-clicking index.html works offline.
function initEngine(Canon, WindowsPreview, Reader, Writer, initDecode, initEncode) {
  'use strict';
  const clip = v => Math.max(0, Math.min(1023, Math.round(v)));

  function settings(options, peak) {
    if (options.manual) return {type: options.type, peak: options.type > 0 ? options.peak : null};
    return Canon.select(options.camera, peak);
  }
  const mapper = ({type, peak}) => type > 0 ? Canon.create(type, peak) :
    WindowsPreview.create(type === -1 ? "explorer" : "photos");

  function curve(set) {
    const line = Uint16Array.from({length: 1024}, (_, i) => i);
    const mid = new Uint16Array(512).fill(512);
    const rgb = new Uint16Array(3072);
    mapper(set)(line, mid, mid, rgb);
    return line.map((_, i) => Math.round((rgb[3*i] + rgb[3*i+1] + rgb[3*i+2])/3));
  }

  function orient(width, height, value) {
    // Destination index = start + source x * dx + source y * dy.
    const w = value > 4 ? height : width, h = value > 4 ? width : height;
    const [start, dx, dy] = [
      [0,1,w], [w-1,-1,w], [w*h-1,-1,-w], [w*(h-1),1,-w],
      [0,w,1], [w-1,w,-1], [w*h-1,-w,-1], [w*(h-1),-w,1]
    ][value-1];
    return {w,h,start,dx,dy};
  }

  function analysis(width, height) {
    const scale = Math.max(1, Math.ceil(Math.max(width,height)/2400));
    const w = Math.ceil(width/scale), h = Math.ceil(height/scale);
    const sums = new Uint32Array(w*h*6);
    const bins = new Uint32Array(6*256);
    // The PQ preview is a visualization of the source code values, not an HDR monitor.
    function add(pos, y, u, v, r, g, b) {
      const R = clip(y + 1.4746*v), G = clip(y - .164553*u - .571353*v), B = clip(y + 1.8814*u);
      ++bins[R>>2]; ++bins[256+(G>>2)]; ++bins[512+(B>>2)];
      ++bins[768+(r>>2)]; ++bins[1024+(g>>2)]; ++bins[1280+(b>>2)];
      const i = 6*(Math.floor(pos/width/scale)*w + Math.floor((pos%width)/scale));
      sums[i]+=R; sums[i+1]+=G; sums[i+2]+=B;
      sums[i+3]+=r; sums[i+4]+=g; sums[i+5]+=b;
    }
    function finish() {
      const images = [new Uint8ClampedArray(w*h*4), new Uint8ClampedArray(w*h*4)];
      for (let y=0; y<h; ++y) {
        const rows = Math.min(height-y*scale,scale);
        for (let x=0; x<w; ++x) {
          const p = y*w+x, k = 255/(1023*rows*Math.min(width-x*scale,scale));
          for (let c=0; c<2; ++c) {
            const dst = images[c], i = p*6+c*3, j = p*4;
            dst[j]=sums[i]*k; dst[j+1]=sums[i+1]*k; dst[j+2]=sums[i+2]*k; dst[j+3]=255;
          }
        }
      }
      return {w,h,images,bins};
    }
    return {add,finish};
  }

  function decodeTile(m, image, index, consume) {
    const {tileWidth: w, tileHeight: h, chroma} = image;
    const bytes = image.tile(index);
    const cw = chroma===444 ? w : (w+1)>>1, ch = chroma===420 ? (h+1)>>1 : h;
    const pixels = w*h + 2*cw*ch;
    const src = m._malloc(bytes.length), out = m._malloc(pixels*2);
    try {
      if (!out || !src) throw Error("解码内存不足");
      m.HEAPU8.set(bytes,src);
      const status = m._decode(src,bytes.length,w,h,chroma===420?1:chroma===422?2:3,out);
      if (status) throw Error("HEVC 解码失败，图块 "+(index+1)+" ("+status+")");
      const data = m.HEAPU16.subarray(out/2,out/2+pixels);
      if (!image.fullRange) {
        for (let i=0; i<w*h; ++i) data[i]=clip((data[i]-64)*1023/876);
        for (let i=w*h; i<pixels; ++i) data[i]=clip((data[i]-512)*1023/896+512);
      }
      consume(data,cw,ch);
    } finally {
      m._free(src); m._free(out);
    }
  }

  async function render(file, options, preview, progress) {
    if (file.size > 512*1024*1024) throw Error("单张照片超过 512 MB");
    const image = Reader.read(new Uint8Array(await file.arrayBuffer()));
    const {width,height,tileWidth:tw,tileHeight:th,columns,rows,orientation,chroma} = image;
    if (width*height>100e6 || tw*th>100e6 || rows*columns>4096 || width>32768 || height>32768)
      throw Error("超出支持的图像尺寸或图块数量");
    const {w,h,start,dx,dy}=orient(width,height,orientation);
    const set = settings(options,image.peak);
    const info = {width:w,height:h,model:image.model,sourcePeak:image.peak,chroma,...set};
    progress("解码与转换",0,info);
    const transform = mapper(set);
    const dec = await initDecode();
    const rgb = new Uint16Array(w*h*3);
    const stats = preview && analysis(w,h);
    const line = new Uint16Array(tw*3);
    const shift = chroma===444 ? 0 : 1;
    for (let i=0; i<rows*columns; ++i) {
      const x0=i%columns*tw, y0=Math.floor(i/columns)*th;
      const cols=Math.min(tw,width-x0), lines=Math.min(th,height-y0);
      decodeTile(dec,image,i,(data,cw,ch) => {
        for (let row=0; row<lines; ++row) {
          const j = tw*th + (row >> (chroma===420?1:0))*cw;
          const y=data.subarray(row*tw,row*tw+cols);
          const u=data.subarray(j,j+cw), v=data.subarray(j+cw*ch,j+cw*ch+cw);
          transform(y,u,v,line,shift);
          let p=start+dx*x0+dy*(y0+row);
          if (dx===1) rgb.set(line.subarray(0,3*cols),p*3);
          if (stats || dx!==1) {
            for (let x=0,k=0; x<cols; ++x,k+=3,p+=dx) {
              const r=line[k],g=line[k+1],b=line[k+2];
              if (dx!==1) {rgb[3*p]=r; rgb[3*p+1]=g; rgb[3*p+2]=b;}
              if (stats) stats.add(p,y[x],u[x>>shift]-512,v[x>>shift]-512,r,g,b);
            }
          }
        }
      });
      progress("解码与转换",(i+1)/(rows*columns));
    }
    return {rgb,info,preview:stats ? stats.finish() : null};
  }

  // Convert the final, oriented sRGB codes to BT.709 full-range Y'CbCr. Padding is
  // edge replication, cropped by the HEIF grid. The HQ path never subsamples.
  function pack(dst,rgb,w,h,x0,y0,tw,th,master) {
    const n=tw*th, uv=master ? n : n/2;
    let k=0, ci=n, prevU=0, prevV=0;
    for (let y=0; y<th; ++y) {
      const base=Math.min(h-1,y+y0)*w;
      for (let x=0; x<tw; ++x) {
        const idx=(base+Math.min(w-1,x+x0))*3;
        const r=rgb[idx],g=rgb[idx+1],b=rgb[idx+2];
        const l=.2126*r+.7152*g+.0722*b;
        const u=(b-l)/1.8556+512, v=(r-l)/1.5748+512;
        dst[k++]=clip(l);
        if (master || (x&1)) {
          dst[ci]=clip(master ? u : (prevU+u)/2);
          dst[ci+uv]=clip(master ? v : (prevV+v)/2);
          ++ci;
        } else {prevU=u; prevV=v;}
      }
    }
  }

  async function encode(frame, master, progress) {
    const {rgb,info:{width:w,height:h}}=frame;
    const columns=Math.ceil(w/1024), rows=Math.ceil(h/1024);
    const tw=Math.ceil(w/columns/64)*64, th=Math.ceil(h/rows/64)*64;
    const writer=Writer.create({width:w,height:h,tileWidth:tw,tileHeight:th,chroma:master?444:422});
    const m=await initEncode();
    const cap=tw*th*8+65536;
    const src=m._malloc(tw*th*6), dst=m._malloc(cap);
    try {
      if (!src || !dst) throw Error("编码内存不足");
      for (let i=0; i<columns*rows; ++i) {
        pack(m.HEAPU16.subarray(src/2,src/2+3*tw*th),rgb,w,h,(i%columns)*tw,Math.floor(i/columns)*th,tw,th,master);
        const size=m._encode(src,tw,th,master?3:2,master?-1:12,dst,cap);
        if (size<=0) throw Error("HEVC 编码失败 ("+size+")");
        writer.add(m.HEAPU8.subarray(dst,dst+size));
        progress("编码 HEIF",(i+1)/(columns*rows));
      }
      return writer.finish();
    } finally {
      m._free(src); m._free(dst);
    }
  }
  return {settings,curve,render,encode};
}

function crc32(bytes) {
  const table=new Uint32Array(256);
  for (let i=0;i<256;++i) {
    let c=i;
    for(let bit=0;bit<8;++bit) c=(c>>>1)^((c&1)?0xedb88320:0);
    table[i]=c;
  }
  let crc=0xffffffff;
  for(let i=0;i<bytes.length;++i) crc=table[(crc^bytes[i])&255]^(crc>>>8);
  return (crc^0xffffffff)>>>0;
}

function workerMain() {
  const engine=initEngine(initCanon(),initWindows(),initReader(),initWriter(),initDecode,initEncode);
  let current;
  onmessage=async ({data:{file,options,action}}) => {
    try {
      const progress=(stage,fraction,info) => postMessage({event:"progress",stage,fraction,info});
      if (action!=="save") current=await engine.render(file,options,action==="preview",progress);
      const {info,preview}=current;
      if (action==="preview") {
        postMessage({event:"preview",info,preview},preview.images.map(p=>p.buffer));
        current.preview=null;
        return;
      }
      progress("编码 HEIF",0);
      const blob=await engine.encode(current,options.master,progress);
      const crc=action==="batch" ? crc32(new Uint8Array(await blob.arrayBuffer())) : null;
      postMessage({event:"result",blob,info,crc});
    } catch (error) {
      postMessage({event:"error",message:error.message || "无法读取照片"});
    }
  };
}

function workerSource() {
  const functions=[initCanon,initWindows,initReader,initWriter,initDecode,initEncode,initEngine,crc32,workerMain];
  return URL.createObjectURL(new Blob([...functions.map(f=>f.toString()+"\n"),"workerMain();"],
                                     {type:"text/javascript"}));
}
