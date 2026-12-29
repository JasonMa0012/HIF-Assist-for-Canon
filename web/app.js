(() => {
  'use strict';
  const $=id=>document.getElementById(id);
  const host=location.origin==="https://hif-assist-for-canon.invalid" && window.chrome?.webview || null;
  const engine=initEngine(host,options);
  let plan=null,boot;
  let caps,manual=false,folder="",rows=[],busy=false,pausing=false,paused=false,stage="",fallback=false;
  let view="after",ready=false,error="",message="",timer,progress=0,dirty=false;
  const cache=new Map();
  const multi=()=>rows.length>1;
  const mode=()=>({auto:0,cpu:1,gpu:2})[$("accel").value]??0;
  const quality=()=>+$("quality").value;
  const supported=()=>!!plan;
  function options() {
    return {chroma:quality(),mode:mode(),provider:+$("accel").value||0,
      lanes:+$("parallel").value,preset:+$("preset").value};
  }
  const setFor=image=>manual ?
    {type:+$("type").value,peak:+$("peak").value||null} :
    Canon.select($("camera").value,image?.sourcePeak);
  const active=()=>setFor(rows[0]?.image);
  const label=set=>set.type===9?t("原始 PQ"):set.type>0?"Type "+set.type+" · "+set.peak:
    t(set.type===0?"Windows · Direct2D":"Windows · 资源管理器");
  const key=set=>set.type>0&&set.type!==9?set.type+"-"+set.peak:String(set.type);
  const subsampling=c=>String(c).split("").join(":");
  const size=b=>(b.size/1e6).toFixed(1)+" MB";
  const available=set=>set.type>0 || !!(caps?.dec&(1<<(1-set.type)));
  function notify(text) {
    clearTimeout(timer);
    $("message").textContent=text;
    $("message").hidden=false;
    timer=setTimeout(()=>$("message").hidden=true,5000);
  }
  function failure(e) {
    const [reason,hr]=String(e.message||e).split(":");
    const terms={
      codec:"本机 HEVC 扩展不可用，无法确认授权或调用解码器",host:"请使用 HIF Assist for Canon.exe 打开以访问本机 HEVC",
      source:"无法访问源文件夹",folder:"无法打开目录",write:"写入失败",encoder:"没有可用的编码器",
      encode:"HEVC 编码失败",decode:"HEVC 解码失败",windows:"系统渲染失败",
      name:"文件名模板无效",HEIF:"照片格式或尺寸不受支持",format:"照片格式或尺寸不受支持"
    };
    return t(terms[reason]||"处理失败")+(hr && /^[\da-fA-F-]+$/.test(hr)?" · "+hr:"");
  }
  function filename(row,index) {
    const image=row?.image;
    const camera=manual && image?.model ? image.model.replace(/^Canon /i,"") : $("camera").value;
    return outputName($("template").value,row?.file||{name:"IMG_0001.HIF"},setFor(image),camera,index);
  }
  function system() {
    if(!host) return t("请使用 HIF Assist for Canon.exe 打开以访问本机 HEVC");
    if(!caps) return t("正在检测本机 HEVC…");
    if(!(caps.dec&1)) return t("本机 HEVC 扩展不可用，无法确认授权或调用解码器");
    if(!caps.enc) return t("没有可用的 10 位 HEVC 编码器");
    if(stage==="tune") return t("正在测试编码速度…");
    if(!plan && availability(caps,quality(),mode())) return t("编码器不可用");
    if(fallback) return t("本机不支持 10 位 4:2:2，已自动选择 GPU 4:2:0");
    if(plan) return t("{0} · {1} 线程",providerName(),plan.lanes);
    const options=[422,444,420].map(c=>{
      const m=availability(caps,c,0);
      return m?(m===2?"GPU":"CPU")+" "+subsampling(c):"";
    }).filter(Boolean);
    return t("{0} 不支持 10 位 {1}",mode()?$("accel").value.toUpperCase():"HEVC",subsampling(quality()))+
      (options.length?" · "+t("可手动选择 {0}",options.join(" / ")):"");
  }
  function providerName() {
    if(!plan) return "";
    const name=caps.providers.find(p=>p.id===plan.provider)?.name||"";
    return (plan.mode===2?"GPU":"CPU")+" · "+name;
  }
  function devices() {
    for(const p of caps?.providers||[]) {
      $("accel").add(new Option((p.flags&56?"GPU":"CPU")+" · "+p.name,String(p.id)));
    }
    for(let n=1;n<=caps.threads;n++) $("parallel").add(new Option(n,n));
  }
  function resolveEncoder() {
    fallback=!options().provider && preferGpu420(caps,quality(),mode());
    if(fallback) {
      $("quality").value="420";
      $("accel").value="gpu";
    }
  }
  async function tune() {
    plan=null;
    if(!availability(caps,quality(),mode())) return;
    await work("tune",async()=>{ plan=await engine.invoke("tune",options()); });
  }
  function peaks(value) {
    const type=+$("type").value;
    $("peakLabel").hidden=type<=0;
    const list=Canon.peaks(type);
    $("peak").replaceChildren(...list.map(p=>new Option(p,p)));
    $("peak").value=list.includes(value)?value:721;
  }
  function choices() {
    const all=[{type:9},...([1,2,3].flatMap(type=>Canon.peaks(type).map(peak=>({type,peak})))),
      {type:0},{type:-1}];
    for(const id of ["leftCurve","rightCurve"]) {
      const box=$(id),value=box.value||(id==="leftCurve"?"9":"current");
      box.replaceChildren(new Option(t("当前输出"),"current"));
      for(const set of all) {
        const opt=new Option(label(set),key(set));
        opt.disabled=!available(set);
        box.add(opt);
      }
      box.value=value;
    }
    for (const o of $("type").options) o.disabled=!available({type:+o.value});
  }
  function mapping() {
    $("autoControls").hidden=manual;
    $("manualControls").hidden=!manual;
    $("auto").setAttribute("aria-pressed",!manual);
    $("manual").setAttribute("aria-pressed",manual);
    const set=active(),img=rows[0]?.image;
    $("mapping").textContent=multi()?"Type "+Canon.select($("camera").value).type+" · "+t("逐张读取"):label(set);
    $("hint").textContent=set.type<=0 ? (set.type===0?t("由系统直接渲染，不使用模拟曲线"):
      t("资源管理器返回 8 位颜色，导出为 10 位")+" · "+t("系统未提供灰阶曲线")) :
      manual?t("所有照片使用所选曲线和峰值码值"):multi()?t("自动读取每张照片的峰值码值"):
      !img?t("从照片读取峰值码值，默认使用 721"):
      !Canon.peaks(set.type).includes(img.sourcePeak)?t("未读到支持的峰值码值，使用 721"):
      set.peak===769&&Canon.select($("camera").value).type===3?t("峰值 769，已切换至 Type 1"):
      t("已读取原片峰值码值 {0}",img.sourcePeak);
    $("plot").hidden=multi() || set.type===-1;
    if(!$("plot").hidden) plot($("curve"),grayCurve(set,caps),true);
  }
  function refresh() {
    const example=filename(rows[0],0);
    const hasCodec=!!(caps?.dec&1);
    $("example").textContent=example||t("文件名模板无效");
    $("example").title=$("example").textContent;
    $("template").setAttribute("aria-invalid",!example);
    $("systemStatus").textContent=system();
    $("systemStatus").title=plan ? t("{0} · {1} 线程",providerName(),plan.lanes) : system();
    $("systemStatus").classList.toggle("warning",!supported()||fallback);
    $("parallel").options[0].textContent=plan?t("自动 · {0}",caps.threads+" / "+plan.lanes):t("自动");
    $("accel").options[0].textContent=plan&&$("accel").value==="auto"?t("自动 · {0}",plan.mode===2?"GPU":"CPU"):t("自动");
    $("accel").title=plan ? providerName() : $("accel").selectedOptions[0]?.textContent||"";
    document.body.classList.toggle("unavailable",!host);
    $("location").hidden=$("target").value!=="folder";
    $("dest").textContent=folder||t("随首张照片");
    $("location").title=folder||t("选择输出文件夹");
    for (const id of ["manual","auto","camera","type","peak","quality","resetAll","accel","parallel","preset",
                       "leftCurve","rightCurve","target","template","tokens","location","clear","photos","directory"])
      $(id).disabled=busy;
    $("location").disabled=busy||!hasCodec;
    for(const el of document.querySelectorAll("[data-pick],[data-folder],[data-view]"))
      el.disabled=busy || !hasCodec;
    $("empty").hidden=rows.length>0;
    $("workspace").hidden=!rows.length;
    $("single").hidden=multi();
    $("batch").hidden=!multi();
    $("name").textContent=multi()?t("批量转换 · {0} 张",rows.length):rows[0]?.file.name||"";
    $("name").title=$("name").textContent;
    $("kindIcon").setAttribute("href",multi()?"#files":"#photo");
    const canSave=!!example && hasCodec && supported() && available(active());
    const last=message?t(...message):"";
    let action="导出 HEIF",enabled=false,notice=last||t("保留原始尺寸，原片不会被修改");
    if(multi()) {
      const done=rows.filter(r=>r.blob||r.error).length, count=rows.filter(r=>r.blob).length;
      const errors=done-count;
      $("meter").value=Math.min(1,(done+progress)/rows.length);
      $("pause").hidden=stage!=="batch"&&!paused || dirty;
      $("pause").textContent=paused?t("继续"):t("暂停");
      $("pause").disabled=pausing;
      $("summary").textContent=(dirty?t("设置已修改"):paused?t("已暂停"):stage==="write"?t("正在导出"):
        done===rows.length?t("已完成"):busy?t("转换中"):t("等待"))+"  "+done+" / "+rows.length+
        (errors?" · "+t("{0} 张失败",errors):"");
      action=stage==="batch"?"正在批量转换":stage==="write"?"正在导出":dirty?"按新设置重新转换":
        paused?"继续转换":count?"导出全部":errors?"重新转换":"批量导出";
      enabled=canSave;
      notice=last||(dirty?t("设置已更改，请重新转换"):count?t("{0} 张已就绪",count):notice);
    } else if(rows.length) {
      action=stage==="write"?"正在导出":busy?"正在生成预览":!ready?"重新读取":message?"再次导出":"导出 HEIF";
      enabled=ready?canSave:hasCodec&&available(active());
    }
    $("action").textContent=t(action);
    $("notice").textContent=notice;
    $("run").disabled=busy||!enabled;
  }
  function layout() {
    if(!multi() && !$("plot").hidden) plot($("curve"),grayCurve(active(),caps),true);
    const first=cache.get("9");
    if(!first || multi()) return;
    const box=$("viewer"),pad=document.fullscreenElement?0:28;
    const scale=Math.max(0,Math.min((box.clientWidth-pad)/first.w,(box.clientHeight-pad)/first.h));
    $("frame").style.width=first.w*scale+"px";
    $("frame").style.height=first.h*scale+"px";
    for(const [i,set] of pair().entries()) plot($("hist"+i),cache.get(key(set))?.bins);
  }
  function selected(value) {
    if(value==="current") return active();
    if(value==="-1") return {type:-1};
    const [type,peak]=value.split("-").map(Number);
    return {type,peak};
  }
  function pair() {
    return view==="split" ? ["leftCurve","rightCurve"].map(id=>selected($(id).value)) : [{type:9},active()];
  }
  function setView(mode) {
    view=mode;
    $("frame").style.setProperty("--cut",(mode==="split"?$("split").value:mode==="before"?100:0)+"%");
    $("compareControls").hidden=$("split").hidden=$("divider").hidden=mode!=="split";
    for(const button of $("tabs").children) button.setAttribute("aria-pressed",button.dataset.view===mode);
  }
  function draw() {
    const sets=pair();
    if(!sets.every(set=>cache.has(key(set)))) return;
    for (const [i,set] of sets.entries()) {
      const canvas=$(i?"after":"before"),data=cache.get(key(set));
      canvas.width=data.w; canvas.height=data.h;
      canvas.getContext("2d").putImageData(new ImageData(data.rgba,data.w,data.h),0,0);
      $("histLabel"+i).textContent=view==="split"?label(set):t(i?"转换后":"转换前");
      $("histSpace"+i).textContent=set.type===9?"RGB · PQ":"RGB · sRGB";
    }
    $("frame").hidden=false;
    $("wait").hidden=true;
    $("zoom").hidden=!document.fullscreenEnabled;
    $("progressText").textContent=label(active());
    layout();
  }
  function wait(text) {
    $("progressText").textContent="";
    $("frame").hidden=$("zoom").hidden=true;
    $("wait").hidden=false;
    $("wait").textContent=text;
    $("wait").classList.add("busy");
  }
  async function work(what,fn) {
    if(busy) return;
    busy=true; stage=what; error=""; message=""; refresh();
    try { await fn(); }
    catch(e) {
      error=failure(e);
      if(what==="preview" && rows.length) {
        ready=false;
        wait(error);
        $("wait").classList.remove("busy");
        $("progressText").textContent=t("处理失败");
      } else {
        if(what==="compare") {
          $("leftCurve").value="9"; $("rightCurve").value="current"; draw();
        }
        notify(error);
      }
    } finally { busy=false; stage=""; progress=0; refresh(); }
  }
  async function preview() {
    ready=false;
    const row=rows[0];
    wait(t("正在读取照片…"));
    if(!row.image) {
      row.image=await engine.load(row.file,0,p=>wait(t("解码")+" "+Math.floor(p*100)+"%"));
      $("resolution").textContent=row.image.width+" × "+row.image.height;
    }
    mapping();
    wait(t("颜色转换"));
    if(!cache.has("9")) cache.set("9",await engine.render(row.image,{type:9}));
    cache.set(key(active()),await engine.render(row.image,active(),true));
    ready=true;
    await compare();
  }
  async function compare() {
    const keep=new Set(["9",key(active()),...pair().map(key)]);
    for(const k of cache.keys()) if(!keep.has(k)) cache.delete(k);
    for(const set of pair()) {
      if(cache.has(key(set))) continue;
      wait(t("正在生成预览"));
      cache.set(key(set),await engine.render(rows[0].image,set));
    }
    draw();
  }

  function rowStatus(row,text,kind="") {
    row.status.textContent=row.status.title=text;
    row.status.className=kind;
  }
  function showRows() {
    $("list").replaceChildren();
    for (const row of rows) {
      const item=document.createElement("div");
      item.className="row";
      const [name,curve,status]=Array.from({length:3},()=>document.createElement("span"));
      name.className="fileName"; name.textContent=name.title=row.file.name;
      item.append(name,curve,status); $("list").append(item);
      row.curve=curve; row.status=status;
      curve.textContent=row.image?label(setFor(row.image)):"—";
      rowStatus(row,row.saved?t("已导出")+" · "+row.saved:row.error?failure(row.error):
        (row.blob?t("已完成")+" · "+size(row.blob):t("等待")),row.error?"fail":row.blob?"done":"");
    }
  }
  async function batch() {
    if(dirty) {
      rows=rows.map(r=>({file:r.file}));
      showRows();
    }
    dirty=paused=pausing=false;
    for (const [i,row] of rows.entries()) {
      if(row.blob||row.error) continue;
      const update=(text,p)=>{
        progress=p;
        rowStatus(row,t(text)+" "+Math.round(100*p)+"%");
        $("meter").value=(i+p)/rows.length;
      };
      try {
        update("解码",0);
        row.image=await engine.load(row.file,i,p=>update("解码",p*.3));
        row.curve.textContent=label(setFor(row.image));
        update("颜色转换",.3);
        await engine.render(row.image,setFor(row.image),true,false);
        row.blob=await engine.encode(row.image,p=>update("编码",.5+.5*p));
        rowStatus(row,t("已完成")+" · "+size(row.blob),"done");
      } catch (e) {
        row.error=e;
        rowStatus(row,failure(e),"fail");
      }
      progress=0;
      if(pausing) {
        paused=i<rows.length-1;
        pausing=false;
        break;
      }
      refresh();
    }
  }
  function pause() {
    if(paused) return work("batch",batch);
    if(stage==="batch") {pausing=true; refresh();}
  }
  async function save() {
    if(!multi()) {
      const row=rows[0];
      if(!row.blob) row.blob=await engine.encode(row.image,p=>{
        $("action").textContent=t("编码")+" "+Math.floor(p*100)+"%";
      });
      const name=await engine.write(0,row.blob,filename(row,0),$("target").value==="folder");
      message=["已导出 {0} · {1}",name,size(row.blob)];
      return;
    }
    let ok=0;
    for(const [i,row] of rows.entries()) {
      if(!row.blob) continue;
      rowStatus(row,t("正在写入"));
      try {
        const name=filename(row,i);
        if(!name) throw Error("name");
        row.saved=await engine.write(i,row.blob,name,$("target").value==="folder");
        rowStatus(row,t("已导出")+" · "+row.saved,"done");
        ok++;
      } catch(e) {rowStatus(row,failure(e),"fail");}
    }
    message=["完成 {0} 张，失败 {1} 张",ok,rows.length-ok];
  }
  function changed(color=true) {
    message="";
    if(multi()) {
      dirty=rows.some(r=>r.blob||r.error);
      if(!dirty && supported()) work("batch",batch);
    } else if(rows.length) {
      rows[0].blob=null;
      if(color) work("preview",preview);
    }
    mapping();
    refresh();
  }
  function clear() {
    rows=[]; cache.clear(); ready=paused=pausing=dirty=false;
    $("resolution").textContent="";
    $("list").replaceChildren();
    $("leftCurve").value="9"; $("rightCurve").value="current";
    setView("after");
    for(const id of ["before","after","hist0","hist1"]) $(id).width=0;
    $("frame").hidden=true;
    message=error="";
    mapping();
  }
  async function load(input) {
    // Keep a drop made while the native codec probe is still running.
    await boot;
    if(busy) return notify(t("处理中，请稍候"));
    if(!(caps?.dec&1)) return notify(system());
    const files=input.filter(f=>/\.(hif|heif|heic)$/i.test(f.name));
    if(!files.length) return notify(t("仅支持 HDR PQ 的 HIF、HEIF 或 HEIC 照片"));
    if(input.length!==files.length) notify(t("已忽略 {0} 个其他格式文件",input.length-files.length));
    await work(files.length===1?"preview":"batch",async()=>{
      try { folder=await engine.invoke("bind",{},null,files); }
      catch(e) { clear(); throw e; }
      clear();
      rows=files.map(file=>({file}));
      mapping(); refresh();
      if(!multi()) return preview();
      showRows();
      if(supported()) await batch();
    });
  }
  function defaults() {
    manual=false;
    $("camera").selectedIndex=0;
    $("type").value="3";
    $("quality").value="422";
    $("accel").value="auto";
    $("preset").value="1";
    $("parallel").value="0";
    resolveEncoder();
    $("target").value="source";
    $("template").value="{name}_SDR";
    $("leftCurve").value="9"; $("rightCurve").value="current";
    peaks(721);
  }

  for(const model of Canon.models) $("camera").add(new Option(model.name,model.name));
  $("auto").onclick=()=>{if(manual){manual=false;changed();}};
  $("manual").onclick=()=>{
    if(manual) return;
    const set=active();
    manual=true;
    $("type").value=set.type;
    peaks(set.peak);
    changed();
  };
  $("type").onchange=()=>{peaks(+$("peak").value);changed();};
  $("camera").onchange=$("peak").onchange=()=>changed();
  $("quality").onchange=$("accel").onchange=async()=>{resolveEncoder();await tune();changed(false);};
  $("preset").onchange=$("parallel").onchange=async()=>{await tune();changed(false);};
  $("target").onchange=$("template").oninput=()=>{message="";refresh();};
  $("resetAll").onclick=async()=>{defaults();await tune();changed();};
  $("location").onclick=async()=>{
    try { folder=await engine.invoke("folder"); message=""; refresh(); }
    catch(e){notify(failure(e));}
  };
  $("help").onclick=()=>$("guide").showModal();
  $("guide").querySelector("button").onclick=()=>$("guide").close();
  $("clear").onclick=()=>work("clear",async()=>{clear();folder=await engine.invoke("clear");});
  $("pause").onclick=pause;
  $("run").onclick=()=>{
    if(multi()) {
      if(dirty||paused||!rows.some(r=>r.blob)) {
        if(!paused) dirty=true;
        return work("batch",batch);
      }
    } else if(!ready) return work("preview",preview);
    return work("write",save);
  };
  $("zoom").onclick=async()=>{
    try {if(document.fullscreenElement) await document.exitFullscreen(); else await $("viewer").requestFullscreen();}
    catch {notify(t("当前浏览器未启用全屏"));}
  };
  $("split").oninput=()=>setView("split");
  for(const b of $("tabs").children) b.onclick=()=>{
    if(!ready||busy) return;
    setView(b.dataset.view); draw();
  };
  $("leftCurve").onchange=$("rightCurve").onchange=()=>work("compare",compare);
  for (const [selector,target] of [["[data-pick]","photos"],["[data-folder]","directory"]]) {
    for(const b of document.querySelectorAll(selector)) b.onclick=()=>$(target).click();
    $(target).onchange=event=>{
      const input=event.target;
      if(input.files.length) load(Array.from(input.files));
      input.value="";
    };
  }
  window.addEventListener("dragover",event=>{
    event.preventDefault();
    if(event.dataTransfer.types.includes("Files")) $("drop").hidden=false;
  });
  window.addEventListener("dragleave",event=>{if(!event.relatedTarget) $("drop").hidden=true;});
  window.addEventListener("drop",async event=>{
    event.preventDefault(); $("drop").hidden=true;
    try {await load(await droppedFiles(event.dataTransfer));}
    catch {notify(t("无法读取文件或文件夹"));}
  });
  window.addEventListener("pq-language",()=>{
    choices(); mapping(); refresh();
    if(multi()&&!busy) showRows();
    if(ready&&!busy) draw();
  });
  choices(); defaults(); clear(); refresh();
  landscape($("landscape"));
  const observer=new ResizeObserver(layout);
  for (const id of ["viewer","curve","hist0"]) observer.observe($(id));
  if(host) boot=engine.invoke("caps").then(result=>{caps=result;devices();}).catch(()=>{caps={dec:0,enc:0};})
    .finally(async()=>{resolveEncoder();choices();await tune();mapping();refresh();});
})();
