// No codec or Windows installation required. Test policy, naming and negative paths.
const assert=require("node:assert/strict");
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");
for(const name of ["files","engine"])
  vm.runInThisContext(fs.readFileSync(path.join(__dirname,"../web",name+".js"),"utf8"));
const f={name:"0001.A.HIF"}, curve={type:3,peak:721};
const name=s=>outputName(s,f,curve,"EOS R5 Mark II",8);
assert.equal(name("{name}_SDR"),"0001.A_SDR.heif");
assert.equal(name("{n}_{camera}_{name}_{curve}_{peak}.heif"),"009_EOS R5 Mark II_0001.A_Type3_721.heif");
assert.equal(outputName("{name}_{curve}_{peak}",f,{type:-1},"A",2),"0001.A_Explorer_NA.heif");
for(const s of ["","NUL","CON.txt","../bad","{unknown}","name.","C:\\out","foo/bar","{x}","?"])
  assert.equal(name(s),null,s);
for (const quality of [420,422,444]) for(const mode of [0,1,2]){
  assert.equal(availability({dec:0,enc:63},quality,mode),0);
  assert.equal(availability({dec:1,enc:0},quality,mode),0);
}
for(let enc=0;enc<64;enc++) {
  const caps={dec:7,enc};
  assert.equal(preferGpu420(caps,422,0),!!(enc&8)&&!(enc&18));
  assert.equal(preferGpu420(caps,422,1),false);
  assert.equal(preferGpu420(caps,444,0),false);
  assert.equal(availability(caps,422,1),enc&2?1:0);
  assert.equal(availability(caps,422,2),enc&16?2:0);
}
const read=file=>fs.readFileSync(path.join(__dirname,"../web",file),"utf8");
const keys=new Set();
for(const row of read("i18n.js").split("const rows=")[1].split(String.fromCharCode(96))[1].trim().split(/\r?\n/)){
  const cells=row.split("|");
  assert.equal(cells.length,8,cells[0]);
  const args=s=>(s.match(/\{\d+\}/g)||[]).sort();
  for(const value of cells) {
    assert.ok(value.trim().length>0,cells[0]);
    assert.deepEqual(args(value),args(cells[0]),cells[0]);
  }
  assert.ok(!keys.has(cells[0]),cells[0]); keys.add(cells[0]);
}
for (const m of read("app.js").matchAll(/"([^"\n]*[\u4e00-\u9fff][^"\n]*)"/g))
  assert.ok(keys.has(m[1]),"Translation not found for "+m[1]);
initEngine(null,()=>({})).invoke("caps").then(()=>assert.fail("No host should reject"),e=>{
  assert.equal(e.message,"host");
  console.log("Encoder selection, file naming, 8 languages and missing host passed");
});
