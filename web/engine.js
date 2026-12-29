// The only native transport is an embedded, local WebView2. No listening server,
// network requests, plugin discovery, or software codec fallback.
function initEngine(host,options) {
  const pending=new Map();
  let serial=0;
  function receive(message) {
    const job=pending.get(message.id);
    if (!job) return;
    if (message.total) return job.report?.(message.done/message.total);
    pending.delete(message.id);
    if (message.error) job.reject(new Error(message.error));
    else job.resolve(message.value);
  }
  host?.addEventListener("message",event=>receive(event.data));
  host?.addEventListener("sharedbufferreceived",event=>{
    const id=event.additionalData.id;
    const shared=event.getBuffer();
    if (!pending.has(id)) return host.releaseBuffer(shared);
    if (pending.get(id).write) receive({id,value:{shared,buffer:id}});
    else {
      try { receive({id,value:shared.slice(0)}); }
      finally { host.releaseBuffer(shared); }
    }
  });
  function invoke(op,fields={},report,files) {
    if (!host) return Promise.reject(new Error("host"));
    const id=++serial;
    return new Promise((resolve,reject)=>{
      pending.set(id,{resolve,reject,report,write:op==="reserve"});
      try {
        const request={id,op,...fields};
        if (files) host.postMessageWithAdditionalObjects(request,files);
        else host.postMessage(request);
      } catch(error) { pending.delete(id); reject(error); }
    });
  }
  async function upload(bytes) {
    const {shared,buffer}=await invoke("reserve",{size:bytes.byteLength});
    try { new Uint8Array(shared).set(bytes); }
    finally { host.releaseBuffer(shared); }
    return buffer;
  }
  async function load(file,index,report) {
    if(file.size>512*1024*1024) throw Error("format");
    const image=HeifReader.read(new Uint8Array(await file.arrayBuffer()));
    const {width,height,orientation,tileWidth:tw,tileHeight:th,chroma,fullRange:full,columns,rows}=image;
    if(width*height>100e6 || tw*th*columns*rows>150e6 || rows*columns>4096 ||
       width>32768 || height>32768) throw Error("format");
    const parts=[];
    let size=0;
    for (let i=0;i<columns*rows;i++) {
      const tile=image.tile(i);
      size+=4+tile.length;
      if (size>512*1024*1024) throw Error("format");
      parts.push(tile);
    }
    const {shared,buffer}=await invoke("reserve",{size});
    try {
      const view=new DataView(shared), target=new Uint8Array(shared);
      let pos=0;
      for (const bytes of parts) {
        view.setUint32(pos,bytes.length,true);
        target.set(bytes,pos+4); pos+=4+bytes.length;
      }
    } finally { host.releaseBuffer(shared); }
    await invoke("load",{index,width,height,tw,th,orientation,chroma,full,buffer,lanes:options().lanes},report);
    return {index,model:image.model,sourcePeak:image.peak,
            width:orientation>4?height:width,height:orientation>4?width:height};
  }
  async function render(image,set,output=false,preview=true) {
    const {type,peak}=set;
    const lut=type>0 && type!==9 ? parameters(type,peak) : null;
    const bytes=await invoke("render",{index:image.index,type,lut,output,preview,lanes:options().lanes});
    if(!preview) return;
    const scale=Math.ceil(Math.max(image.width,image.height)/2400);
    const w=Math.ceil(image.width/scale), h=Math.ceil(image.height/scale);
    return {w,h,rgba:new Uint8ClampedArray(bytes,0,w*h*4),bins:new Uint32Array(bytes,w*h*4,768)};
  }
  async function encode(image,report) {
    const {index,width,height}=image;
    const config=options(), {chroma}=config;
    const bytes=await invoke("encode",{index,...config},report);
    const view=new DataView(bytes);
    const tileWidth=view.getUint32(0,true), tileHeight=view.getUint32(4,true);
    const writer=HeifWriter.create({width,height,tileWidth,tileHeight,chroma});
    for(let pos=8;pos<bytes.byteLength;) {
      const n=view.getUint32(pos,true);
      writer.add(new Uint8Array(bytes,pos+4,n));
      pos+=4+n;
    }
    return writer.finish();
  }
  async function write(index,blob,name,folder) {
    const buffer=await upload(new Uint8Array(await blob.arrayBuffer()));
    return invoke("write",{index,name,folder,buffer});
  }
  return {invoke,load,render,encode,write};
}

function parameters(type,peak) {
  const parts=Canon.parameters(type,peak);
  const values=parts.map(a=>new Uint8Array(a.buffer,a.byteOffset,a.byteLength));
  let text="";
  for(const a of values) {
    for(let i=0;i<a.length;i+=8192) text+=String.fromCharCode(...a.subarray(i,i+8192));
  }
  return btoa(text);
}

function grayCurve(set,system) {
  if(set.type<=0) return set.type===0?system?.line:null;
  const input=Uint16Array.from({length:1024},(_,i)=>i);
  const mid=new Uint16Array(512).fill(512), rgb=new Uint16Array(3072);
  Canon.create(set.type,set.peak)(input,mid,mid,rgb);
  return input.map((_,i)=>Math.round((rgb[3*i]+rgb[3*i+1]+rgb[3*i+2])/3));
}

// The UI and the native host both require the requested chroma, including in auto.
function availability(caps,chroma,mode) {
  if (!(caps?.dec&1)) return 0;
  const bit={420:1,422:2,444:4}[chroma];
  if (mode!==1 && (caps.enc&(bit<<3))) return 2;
  if (mode!==2 && (caps.enc&bit)) return 1;
  return 0;
}

function preferGpu420(caps,chroma,mode) {
  return chroma===422 && mode!==1 && !availability(caps,422,0) &&
    availability(caps,420,2)===2;
}
