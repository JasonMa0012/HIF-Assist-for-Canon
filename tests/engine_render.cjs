// Run after build/windows.ps1 -Test. Use a new test directory.
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
const {execFileSync}=require("node:child_process");
const [input,output,expected]=process.argv.slice(2);
const root=path.resolve(__dirname,"..");
const code=["reader","writer","canon","engine"].map(f=>fs.readFileSync(path.join(root,"web",f+".js"),"utf8"));
vm.runInThisContext(code.join("\n"));
const img=HeifReader.read(new Uint8Array(fs.readFileSync(input)));
const map=Canon.select("EOS R5 Mark II",img.peak);
const {width,height,chroma,tileWidth:tw,tileHeight:th,orientation,fullRange:full}=img;
fs.mkdirSync(output);
const file=name=>path.join(output,name);
fs.writeFileSync(file("request.json"),JSON.stringify({width,height,chroma,tw,th,orientation,full,
  output:true,preview:true,type:map.type,lut:parameters(map.type,map.peak)}));
const parts=[];
for (let i=0;i<img.columns*img.rows;i++) {
  const tile=img.tile(i),size=Buffer.alloc(4);
  size.writeUInt32LE(tile.length);
  parts.push(size,tile);
}
fs.writeFileSync(file("tiles.bin"),Buffer.concat(parts));
execFileSync(path.join(root,"tmp/native/check.exe"),[output,input,...expected?[expected]:[]],{stdio:"inherit"});
async function finish() {
  for (const c of [422,420,444]) {
    const bin=file(c+".bin");
    if(!fs.existsSync(bin)) continue;
    const data=fs.readFileSync(bin);
    const writer=HeifWriter.create({width:orientation>4?height:width,height:orientation>4?width:height,
      tileWidth:data.readUInt32LE(0),tileHeight:data.readUInt32LE(4),chroma:c});
    for(let i=8;i<data.length;) {
      const n=data.readUInt32LE(i);
      writer.add(new Uint8Array(data.subarray(i+4,i+4+n)));i+=4+n;
    }
    fs.writeFileSync(file(c+".heif"),new Uint8Array(await writer.finish().arrayBuffer()));
  }
}
finish().catch(error=>{console.error(error);process.exitCode=1;});
