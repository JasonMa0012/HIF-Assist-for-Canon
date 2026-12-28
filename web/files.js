// Source files never leave the browser. Collect nested directories including
// browsers that return at most 100 entries per readEntries call.
async function droppedFiles(transfer) {
  const files=Array.from(transfer.files);
  const entries=Array.from(transfer.items || [], x=>x.webkitGetAsEntry?.()).filter(Boolean);
  if (!entries.some(x=>x.isDirectory)) return files;
  const result=[];
  async function collect(entry) {
    if (entry.isFile) {
      result.push(await new Promise((ok,err)=>entry.file(ok,err)));
    } else if (entry.isDirectory) {
      const reader=entry.createReader();
      for (;;) {
        const children=await new Promise((ok,err)=>reader.readEntries(ok,err));
        if (!children.length) break;
        for (const child of children) await collect(child);
      }
    }
  }
  for (const entry of entries) await collect(entry);
  return result;
}

function uniqueName(file, used) {
  const stem = file.name.replace(/\.[^.]*$/, "").replace(/[\\/:*?"<>|\x00-\x1f]/g,"_")+"_SDR10";
  let name=stem+".heic";
  for (let i=2; used.has(name.toLowerCase()); ++i) name=stem+"_"+i+".heic";
  used.add(name.toLowerCase());
  return name;
}

async function writePhoto(folder, name, blob) {
  const stem=name.slice(0,-5);
  for (let n=1; ; ++n) {
    const target=n===1 ? name : stem+"_"+n+".heic";
    try {
      await folder.getFileHandle(target);
      continue;
    } catch (e) {
      if (e.name==="TypeMismatchError") continue;
      if (e.name!=="NotFoundError") throw e;
    }
    const handle=await folder.getFileHandle(target,{create:true});
    const writer=await handle.createWritable();
    try {
      await writer.write(blob);
      await writer.close();
    } catch (error) {
      await writer.abort().catch(()=>{});
      throw error;
    }
    return target;
  }
}

function download(blob,name) {
  const a=document.createElement("a");
  a.href=URL.createObjectURL(blob);
  a.download=name;
  document.body.append(a);
  a.click();
  a.remove();
  setTimeout(()=>URL.revokeObjectURL(a.href),60000);
}

// Uncompressed ZIP entries refer to the original Blobs, with no second copy
// of the complete batch. Split large sets before reaching classic ZIP limits.
function archives(rows) {
  const u16=v=>Uint8Array.of(v,v>>8), u32=v=>Uint8Array.of(v,v>>8,v>>16,v>>24);
  const out=[],data=[],directory=[];
  let offset=0,count=0;
  function flush() {
    if (!count) return;
    const index=new Blob(directory);
    const end=[u32(0x06054b50),u32(0),u16(count),u16(count),u32(index.size),u32(offset),u16(0)];
    out.push(new Blob([...data,index,...end],{type:"application/zip"}));
    data.length=directory.length=offset=count=0;
  }
  for (const {blob,crc,name} of rows) {
    if (!blob) continue;
    if (offset+blob.size>1500000000 || count>=60000) flush();
    const utf8=new TextEncoder().encode(name);
    const common=[u16(20),u16(0x800),u16(0),u16(0),u16(33),u32(crc),
      u32(blob.size),u32(blob.size),u16(utf8.length),u16(0)];
    data.push(u32(0x04034b50),...common,utf8,blob);
    directory.push(u32(0x02014b50),u16(20),...common,u16(0),u16(0),u16(0),u32(0),u32(offset),utf8);
    offset+=30+utf8.length+blob.size;
    ++count;
  }
  flush();
  return out;
}
