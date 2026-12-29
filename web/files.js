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


function outputName(template,file,set,camera,index) {
  const values={
    name:file.name.replace(/\.[^.]*$/,""),
    camera:camera.replace(/[\\/:*?"<>|\x00-\x1f]/g,"_"),
    curve:set.type>0?"Type"+set.type:set.type===0?"Direct2D":"Explorer",
    peak:set.peak||"NA",n:String(index+1).padStart(3,"0")
  };
  const pattern=template.trim().replace(/\.heif$/i,"");
  const invalid=/[{}\\/:*?"<>|\x00-\x1f]/;
  if(invalid.test(pattern.replace(/\{(name|curve|camera|peak|n)\}/g,""))) return null;
  const stem=pattern.replace(/\{(\w+)\}/g,(_,key)=>values[key]).trim();
  if(!stem || stem.length>230 || /[. ]$/.test(stem) ||
     /^(?:CON|NUL|AUX|PRN|COM\d|LPT\d)(?:\.|$)/i.test(stem)) return null;
  return stem+".heif";
}
