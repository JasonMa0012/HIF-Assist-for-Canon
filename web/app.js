(() => {
  'use strict';
  const $=id=>document.getElementById(id);
  const engine=initEngine(Canon,WindowsPreview,HeifReader,HeifWriter,initDecode,initEncode);
  const url=workerSource();
  const mb=blob=>(blob.size/1e6).toFixed(1)+" MB";
  const label=({type,peak})=>type>0 ? "Type "+type+" · "+peak : type===0 ? "Windows 照片" : "Windows 缩略图";
  let manual=false, files=[],rows=[],folder=null,worker=null,token=0,paused=false;
  let importing=0, writing=false, batchConfig="";
  let ready=false,preview=null,info=null,view="after",curve,toast;
  const multi=()=>files.length>1;
  const config=()=>{
    const base={manual,master:$("quality").value==="444"};
    return manual ? {...base,type:+$("type").value,peak:+$("peak").value} :
      {...base,camera:$("camera").value};
  };

  function notify(text) {
    clearTimeout(toast);
    $("message").textContent=text;
    $("message").hidden=false;
    toast=setTimeout(()=>$("message").hidden=true,4800);
  }
  function runButton(text,enabled) {
    $("action").textContent=text;
    $("run").disabled=!enabled;
  }
  function controls(locked) {
    for (const id of ["quality","camera","type","peak","manual","auto","resetAll","location"])
      $(id).disabled=locked;
  }
  function lockWrite(locked) {
    writing=locked;
    for (const b of document.querySelectorAll("[data-pick],[data-folder],#clear,#pause,#photos,#directory"))
      b.disabled=locked;
  }
  function setPeaks(value) {
    const type=+$("type").value;
    $("peakLabel").hidden=type<=0;
    const peaks=Canon.peaks(type);
    $("peak").replaceChildren(...peaks.map(v=>new Option(String(v),v)));
    $("peak").value=peaks.includes(value)?value:721;
  }
  function updatePlot() {
    $("autoControls").hidden=manual;
    $("manualControls").hidden=!manual;
    $("auto").setAttribute("aria-pressed",!manual);
    $("manual").setAttribute("aria-pressed",manual);
    const set=engine.settings(config(),info?.sourcePeak);
    $("mapping").textContent=multi()?"Type "+Canon.select(config().camera).type+" · 逐张读取":label(set);
    $("hint").textContent=set.type<=0 ?
      (set.type===0?"模拟 Windows 照片在 SDR 屏幕上的预览":"模拟 Windows 资源管理器的 SDR 缩略图") :
      manual ? "所有照片使用所选曲线和峰值码值" :
      multi() ? "自动读取每张照片的峰值码值" :
      !info ? "从照片读取峰值码值，默认使用 721" :
      !Canon.peaks(set.type).includes(info.sourcePeak) ? "未读到支持的峰值码值，使用 721" :
      set.peak===769 && Canon.select(config().camera).type===3 ? "峰值 769，已切换至 Type 1" :
      "已读取原片峰值码值 "+info.sourcePeak;
    curve=engine.curve(set);
    plot($("curve"),curve,true);
  }
  function layout() {
    if (!multi()) plot($("curve"),curve,true);
    if (!$("workspace").hidden && !multi()) {
      const box=$("viewer");
      if (preview) {
        const pad=document.fullscreenElement?0:30;
        const ratio=Math.min((box.clientWidth-pad)/preview.w,(box.clientHeight-pad)/preview.h);
        $("frame").style.width=preview.w*ratio+"px";
        $("frame").style.height=preview.h*ratio+"px";
      }
      for(let i=0;i<2;++i) plot($("hist"+i),preview?.bins.subarray(i*768,(i+1)*768));
    }
  }
  function setView(mode) {
    view=mode;
    $("frame").style.setProperty("--cut",(mode==="split"?$("split").value:mode==="before"?100:0)+"%");
    $("split").hidden=$("divider").hidden=mode!=="split";
    for(const b of $("tabs").children) b.setAttribute("aria-pressed",b.dataset.view===mode);
  }
  function showPreview(data) {
    preview=data;
    for(const [i,id] of ["before","after"].entries()) {
      const canvas=$(id);
      canvas.width=data.w;canvas.height=data.h;
      canvas.getContext("2d").putImageData(new ImageData(data.images[i],data.w,data.h),0,0);
    }
    $("frame").hidden=false;
    $("zoom").hidden=!document.fullscreenEnabled;
    $("wait").hidden=true;
    $("progressText").textContent=label(info);
    setView(view);
    layout();
  }
  function dispose() {
    ++token;
    worker?.terminate();
    worker=null;
    ready=false;
    controls(false);
  }
  function processJob(action,file,report,complete,fail) {
    const generation=token;
    const failed=message=>{
      if (generation!==token) return;
      worker?.terminate();
      worker=null;
      ready=false;
      fail(message);
    };
    try {
      if (!worker) worker=new Worker(url);
      worker.onerror=e=>failed(e.message || "浏览器未能启动处理线程，请使用新版浏览器");
      worker.onmessage=({data})=>{
        if (generation!==token) return;
        if (data.event==="error") return failed(data.message);
        if (data.event==="progress") return report(data);
        if (data.event==="result" && action==="batch") {
          worker.terminate();
          worker=null;
        }
        complete(data);
      };
      worker.postMessage({action,file,options:config()});
    } catch (e) {failed(e.message);}
  }

  function singleError(message) {
    controls(false);
    $("wait").hidden=false;
    $("wait").classList.remove("busy");
    $("wait").textContent=message;
    $("frame").hidden=$("zoom").hidden=true;
    $("progressText").textContent="处理失败";
    runButton("重新读取",true);
  }
  function singlePreview() {
    runButton("正在生成预览",false);
    $("frame").hidden=$("zoom").hidden=true;
    $("wait").hidden=false;
    $("wait").classList.add("busy");
    $("wait").textContent="正在读取照片…";
    $("progressText").textContent="";
    layout();
    processJob("preview",files[0],data=>{
      if (data.info) {
        info=data.info;
        $("resolution").textContent=info.width+" × "+info.height;
        $("name").title=files[0].name+" · "+(info.model||"未知机型");
        updatePlot();
      }
      $("wait").textContent=data.stage+"  "+Math.round(data.fraction*100)+"%";
    },data=>{
      ready=true;
      showPreview(data.preview);
      runButton("导出 HEIF",true);
    },singleError);
  }
  function singleSave() {
    if (!ready) return restart();
    const job=token;
    controls(true);
    runButton("正在编码…",false);
    processJob("save",null,data=>{
      runButton("编码 HEIF  "+Math.round(data.fraction*100)+"%",false);
    },async ({blob})=>{
      const name=uniqueName(files[0],new Set());
      let saved=name;
      lockWrite(true);
      try {
        if (folder) saved=await writePhoto(folder,name,blob);
        else download(blob,name);
        if (job===token) $("notice").textContent="已导出 "+saved+" · "+mb(blob);
      } catch (e) {
        if (job===token) {
          download(blob,name);
          notify("文件夹写入失败，已改为下载文件");
        }
      }
      lockWrite(false);
      if (job===token) {
        controls(false);
        runButton("已导出 · 再次导出",true);
      }
    },singleError);
  }

  function status(row,text,kind="") {
    row.state.className=kind;
    row.state.textContent=text;
    row.state.title=text;
  }
  function updateBatch(fraction=0) {
    const total=rows.length;
    const done=rows.filter(r=>r.done).length;
    const ok=rows.filter(r=>r.ok).length;
    const count=rows.filter(r=>r.blob).length;
    const dirty=batchConfig!==JSON.stringify(config());
    $("meter").value=(done+fraction)/total;
    $("summary").textContent=(done===total?"已完成":paused?"已暂停":"转换中")+"  "+done+" / "+total+
      (done>ok?"　"+(done-ok)+" 失败":"");
    $("previous").hidden=!count || (!dirty && !paused);
    $("pause").hidden=done===total || dirty;
    $("pause").textContent=paused?"继续":"暂停";
    if (dirty) {
      $("summary").textContent="设置已修改 · 已完成 "+ok+" 张";
      runButton("按新设置重新转换",true);
      $("notice").textContent="将重新处理全部 "+total+" 张，已写入的文件保留";
      return;
    }
    if (done!==total) {
      controls(!paused);
      runButton(paused?"继续转换":"正在批量转换",paused);
      $("notice").textContent=folder?"自动写入 "+folder.name:"转换完成后可下载 ZIP";
      return;
    }
    controls(false);
    runButton(count?"下载 ZIP · "+count+" 张":"重新转换",true);
    $("notice").textContent=ok+" 张成功"+(done>ok?"，"+(done-ok)+" 张未转换":"")+
      (folder?" · "+(count?"有文件未写入，请下载":"已保存至 "+folder.name):"");
  }
  function batchNext() {
    const row=rows.find(r=>!r.done);
    updateBatch();
    if (!row || paused) return;
    const job=token;
    status(row,"正在读取…");
    processJob("batch",row.file,({info,stage,fraction})=>{
      if (info) row.curve.textContent=label(info);
      const p=stage==="编码 HEIF" ? .28+fraction*.72 : fraction*.28;
      status(row,stage+" "+Math.floor(100*p)+"%");
      updateBatch(p);
    },async ({blob,crc})=>{
      let saved=false;
      if (folder) {
        status(row,"正在写入");
        lockWrite(true);
        try {row.name=await writePhoto(folder,row.name,blob);saved=true;}
        catch (error) {if(job===token) notify("写入失败，保留下载副本");}
        lockWrite(false);
        if(job!==token) return;
      }
      row.done=row.ok=true;
      status(row,saved?"已保存 · "+mb(blob):"", "done");
      if (!saved) {
        row.blob=blob; row.crc=crc;
        const link=document.createElement("a");
        link.href=URL.createObjectURL(blob);link.download=row.name;
        link.textContent="下载 "+mb(blob)+" ↓";
        row.link=link;
        row.state.append(link);
      }
      batchNext();
    },message=>{
      row.done=true;
      status(row,message,"fail");
      batchNext();
    });
  }
  function startBatch() {
    batchConfig=JSON.stringify(config());
    const used=new Set();
    rows=files.map(file=>{
      const item=document.createElement("div");
      item.className="row";
      const [title,curve,state]=[0,1,2].map(()=>document.createElement("span"));
      title.className="fileName";title.textContent=title.title=file.name;
      curve.textContent="—"; state.textContent="等待";
      item.append(title,curve,state);
      $("list").append(item);
      return {file,item,curve,state,name:uniqueName(file,used)};
    });
    batchNext();
  }
  function pauseResume() {
    if ($("pause").disabled) return;
    if (paused) {paused=false; batchNext();}
    else {
      dispose();
      paused=true;
      const row=rows.find(r=>!r.done);
      if (row) status(row,"已暂停");
      updateBatch();
    }
  }
  function saveBatch() {
    if (batchConfig!==JSON.stringify(config())) return restart();
    if (paused) return pauseResume();
    downloadBatch();
  }
  function downloadBatch() {
    const parts=archives(rows);
    if (!parts.length) return restart();
    if (parts.length===1) return download(parts[0],"PQ-Studio-SDR10.zip");
    $("archives").replaceChildren();
    $("archives").hidden=false;
    parts.forEach((blob,i)=>{
      const button=document.createElement("button");
      button.textContent="下载第 "+(i+1)+" 包 · "+mb(blob);
      button.onclick=()=>download(blob,"PQ-Studio-"+(i+1)+".zip");
      $("archives").append(button);
    });
    $("notice").textContent="请分别下载各包";
  }

  function restart() {
    if (writing) return;
    dispose();
    for(const r of rows) if (r.link) URL.revokeObjectURL(r.link.href);
    rows=[]; info=preview=null; paused=false;
    for (const id of ["before","after","hist0","hist1"]) $(id).width=0;
    $("previous").hidden=true;
    $("list").replaceChildren();
    $("pause").disabled=false;
    $("archives").replaceChildren();
    $("archives").hidden=true;
    $("empty").hidden=!!files.length;
    $("workspace").hidden=!files.length;
    $("single").hidden=multi();
    $("plot").hidden=multi();
    $("batch").hidden=!multi();
    $("name").textContent=$("name").title=multi()?"批量转换 · "+files.length+" 张":files[0]?.name||"";
    $("kindIcon").setAttribute("href",multi()?"#files":"#photo");
    $("resolution").textContent="";
    $("notice").textContent="保留原始尺寸，原片不会被修改";
    updatePlot();
    if (multi()) startBatch();
    else if (files.length) singlePreview();
    else runButton("导出 HEIF",false);
  }
  function changed() {
    if (!multi()) return restart();
    updatePlot();
    updateBatch();
  }
  function load(input) {
    if (writing) return notify("正在写入文件，请稍后导入");
    const ok=input.filter(f=>/\.(hif|heif|heic)$/i.test(f.name));
    if (!ok.length) return notify("请选择 HDR PQ 格式的 HIF、HEIF 或 HEIC 照片");
    if (input.length!==ok.length) notify("已忽略 "+(input.length-ok.length)+" 个其他格式文件");
    files=ok;
    restart();
  }
  for(const model of Canon.models) $("camera").add(new Option(model.name,model.name));
  function defaults() {
    manual=false;
    $("camera").selectedIndex=0;
    $("type").value="3";
    $("quality").value="444";
    setPeaks(721);
  }
  $("resetAll").onclick=()=>{defaults();changed();};
  $("auto").onclick=()=>{if (manual) {manual=false;changed();}};
  $("manual").onclick=()=>{
    if (manual) return;
    const set=engine.settings(config(),info?.sourcePeak);
    manual=true;
    $("type").value=set.type;
    setPeaks(set.peak);
    changed();
  };
  $("type").onchange=()=>{setPeaks(+$("peak").value);changed();};
  $("camera").onchange=$("peak").onchange=changed;
  $("quality").onchange=()=>{if (multi()) changed();};
  $("location").hidden=!window.showDirectoryPicker;
  $("location").onclick=async ()=>{
    try {
      if (folder) folder=null;
      else folder=await window.showDirectoryPicker({mode:"readwrite"});
      $("dest").textContent=folder?"保存至 "+folder.name+" · 取消":"选择输出文件夹";
    } catch(e) {if(e.name!=="AbortError") notify("无法打开目录，仍可直接下载");}
  };
  $("dest").textContent="选择输出文件夹";
  $("help").onclick=()=>$("guide").showModal();
  $("guide").querySelector("button").onclick=()=>$("guide").close();
  $("clear").onclick=()=>{++importing;files=[];restart();};
  $("pause").onclick=pauseResume;
  $("previous").onclick=downloadBatch;
  $("run").onclick=()=>multi()?saveBatch():singleSave();
  $("zoom").onclick=async ()=>{
    try {if(document.fullscreenElement) await document.exitFullscreen(); else await $("viewer").requestFullscreen();}
    catch(e) {notify("当前浏览器未启用全屏");}
  };
  $("split").oninput=()=>setView("split");
  for(const b of $("tabs").children) b.onclick=()=>setView(b.dataset.view);
  for (const [selector,target] of [["[data-pick]","photos"],["[data-folder]","directory"]]) {
    for(const button of document.querySelectorAll(selector)) button.onclick=()=>$(target).click();
    $(target).onchange=event=>{
      ++importing;
      const input=event.target;
      if (input.files.length) load(Array.from(input.files));
      input.value="";
    };
  }
  window.addEventListener("dragover",event=>{
    event.preventDefault();
    if (event.dataTransfer.types.includes("Files")) $("drop").hidden=false;
  });
  window.addEventListener("dragleave",event=>{if (!event.relatedTarget) $("drop").hidden=true;});
  window.addEventListener("drop",async event=>{
    event.preventDefault(); $("drop").hidden=true;
    if (writing) return notify("正在写入文件，请稍后导入");
    const id=++importing;
    try {
      const input=await droppedFiles(event.dataTransfer);
      if (id===importing) load(input);
    } catch(e) {if(id===importing) notify("无法读取拖入的文件或文件夹");}
  });
  defaults();
  landscape($("landscape"));
  restart();
  const observer=new ResizeObserver(layout);
  for (const id of ["viewer","curve","hist0"]) observer.observe($(id));
})();
