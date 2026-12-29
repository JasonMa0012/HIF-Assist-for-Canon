// Build-only. The Windows program consumes embedded model data, never JavaScript.
const fs = require("node:fs"), path = require("node:path"), zlib = require("node:zlib");
require("../web/canon.js");
const parts=[];
const int = v=>{const b=Buffer.alloc(4);b.writeInt32LE(v);parts.push(b);};
const str = s=>{const b=Buffer.from(s,"utf8");int(b.length);parts.push(b);};
int(Canon.models.length);
for(const m of Canon.models){str(m.name);int(m.type);}
const sets=[1,2,3].flatMap(type=>Canon.peaks(type).map(peak=>({type,peak})));
const arrays=new Map(), refs=[];
for(const {type,peak} of sets) {
  const values=Canon.parameters(type,peak);
  const input=Uint16Array.from({length:1024},(_,i)=>i);
  const mid=new Uint16Array(512).fill(512), rgb=new Uint16Array(3072);
  const lines=[false,true].map(optimized=>{
    Canon.create(type,peak,10,optimized)(input,mid,mid,rgb);
    return input.map((_,i)=>Math.round((rgb[3*i]+rgb[3*i+1]+rgb[3*i+2])/3));
  });
  refs.push([type,peak,...values.concat(lines).map(a=>{
    const b=Buffer.from(a.buffer,a.byteOffset,a.byteLength),k=b.toString("base64");
    if(!arrays.has(k))arrays.set(k,{id:arrays.size,b});
    return arrays.get(k).id;
  })]);
}
int(arrays.size);
for(const {b} of arrays.values()){int(b.length);parts.push(b);}
int(refs.length);
for(const row of refs) {
  row.forEach(int);
  const power=Buffer.alloc(8);
  power.writeDoubleLE(Canon.shadowPower(row[0],row[1]));
  parts.push(power);
}
const rows=fs.readFileSync(path.join(__dirname,"../native/strings.txt"),"utf8").trim().split(/\r?\n/);
const keys=new Set();
for(const row of rows) {
  const cells=row.split("|");
  if(cells.length!==8 || cells.some(x=>!x) || keys.has(cells[0])) throw Error(cells[0]);
  const tokens=c=>JSON.stringify((c.match(/\{\d+\}/g)||[]).sort());
  if(cells.some(c=>tokens(c)!==tokens(cells[0]))) throw Error("Placeholder "+cells[0]);
  keys.add(cells[0]);
}
for (const name of ["Studio.cs","Window.cs","Availability.cs"]) {
  const source=fs.readFileSync(path.join(__dirname,"../native",name),"utf8");
  for (const [,literal] of source.matchAll(/"([^"\r\n]*[\u4e00-\u9fff][^"\r\n]*)"/g))
    if (!keys.has(literal)) throw Error("Missing translation: "+literal);
}
str(rows.join("\n"));
fs.writeFileSync(process.argv[2],zlib.gzipSync(Buffer.concat(parts),{level:9}));
