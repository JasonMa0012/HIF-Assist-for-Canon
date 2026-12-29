// Legacy WebView2 test. Launch only the archived build with an isolated local
// profile. Real input files are copied, outputs go to a fresh temporary folder.
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const {spawn}=require('node:child_process');
const {chromium}=require(process.env.PLAYWRIGHT_PATH||'playwright-core');
const [one,two,dir]=process.argv.slice(2);
const root=path.resolve(__dirname,'..');
const out=path.resolve(dir);
fs.mkdirSync(out);
const folder=path.join(out,'input');
fs.mkdirSync(folder);
const A=path.join(folder,'A.HIF'),B=path.join(folder,'B.HIF');
fs.copyFileSync(one,A); fs.copyFileSync(two,B);
const pause=ms=>new Promise(resolve=>setTimeout(resolve,ms));

async function main() {
  const profile=path.join(out,"browser");
  const portFile=path.join(profile,"EBWebView","DevToolsActivePort");
  const exe=path.join(root,"dist","legacy-web","HIF Assist for Canon","HIF Assist for Canon.exe");
  const child=spawn(exe,[],{windowsHide:true,env:{...process.env,
    WEBVIEW2_USER_DATA_FOLDER:profile,
    WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:"--remote-debugging-port=0 --disable-background-timer-throttling --disable-renderer-backgrounding"}});
  let browser,page;
  const errors=[];
  try {
    for(let i=0;i<150&&!fs.existsSync(portFile)&&child.exitCode===null;i++)await pause(100);
    if(!fs.existsSync(portFile))throw Error("WebView2 did not start, exit code "+child.exitCode);
    const port=Number(fs.readFileSync(portFile,"utf8").split("\n")[0]);
    browser=await chromium.connectOverCDP("http://127.0.0.1:"+port);
    for(let i=0;i<70&&!page;i++){
      page=browser.contexts()[0].pages().find(p=>p.url().startsWith("https://hif-assist-for-canon.invalid/"));
      if(!page) await pause(100);
    }
    if(!page)throw Error('App page not found');
    page.on("pageerror",err=>errors.push(err.message));
    page.on("console",msg=>{if(msg.type()==="error") errors.push(msg.text().slice(0,200));});
    page.on("request",r=>{if(!r.url().startsWith("https://hif-assist-for-canon.invalid/"))errors.push(r.url());});
    page.setDefaultTimeout(45000);
    await page.evaluate(()=>{
      window.chrome.webview.addEventListener("message",e=>{
        if(e.data.error) console.error("host "+e.data.error);
      });
    });
    const $=id=>page.locator("#"+id);
    // Small setInputFiles payloads may be synthetic Blobs. The production
    // host requires file-backed selections in order to resolve a parent.
    const cdp=await page.context().newCDPSession(page);
    await cdp.send('Emulation.setDeviceMetricsOverride',{width:1440,height:900,deviceScaleFactor:1,mobile:false});
    async function pick(...files) {
      const {root}=await cdp.send("DOM.getDocument");
      const {nodeId}=await cdp.send("DOM.querySelector",{nodeId:root.nodeId,selector:"#photos"});
      await cdp.send("DOM.setFileInputFiles",{nodeId,files});
    }
    async function drop(files) {
      const params={x:320,y:270,data:{items:[],files,dragOperationsMask:1}};
      for(const type of ["dragEnter","dragOver","drop"])
        await cdp.send("Input.dispatchDragEvent",{...params,type});
    }
    const snap=id=>page.screenshot({path:path.join(out,id+".png"),scale:"css"});
    await $("language").selectOption("zh-CN");
    await $("theme").selectOption("dark");
    const idle=()=>page.waitForFunction(()=>!document.querySelector("#quality").disabled);
    await page.waitForFunction(()=>document.querySelector('#systemStatus').textContent.includes('4:2:0') ||
      document.querySelector('#systemStatus').textContent.includes('线程'));
    await idle();
    console.log("status",await $("systemStatus").textContent());
    await snap('home');
    if ((await $("systemStatus").textContent()).includes("自动选择")) {
      assert.equal(await $("quality").inputValue(),"420");
      assert.equal(await $("accel").inputValue(),"gpu");
      await $("accel").selectOption("cpu");
      await idle();
      await $("quality").selectOption("422");
      assert.equal(await $("quality").inputValue(),"422");
      await $("resetAll").click();
      await idle();
      assert.equal(await $("quality").inputValue(),"420");
    } else assert.equal(await $("quality").inputValue(),"422");
    assert.equal(await $("camera").inputValue(),"EOS R5 Mark II");
    await $("target").selectOption("folder");
    if (await $("quality").inputValue()!=="420") await $("quality").selectOption("420");
    console.log("mode",await $("systemStatus").textContent());
    const t=Date.now();
    await pick(A);
    const preview=async()=>{
      await page.waitForFunction(()=>!document.querySelector("#message").hidden ||
        (!document.querySelector("#run").disabled && !document.querySelector("#frame").hidden));
      assert.ok(await $("frame").isVisible(),await $("message").textContent());
    };
    await preview();
    console.log("preview ms",Date.now()-t);
    assert.equal((await $("dest").textContent()).toLowerCase(),folder.toLowerCase());
    assert.equal(await $("example").textContent(),"A_SDR.heif");
    await $("run").click();
    await preview();
    console.log("single incl write ms",Date.now()-t,await $("notice").textContent());
    const file=path.join(folder,"A_SDR.heif");
    assert.ok(fs.statSync(file).size>200);
    await page.locator("[data-view=split]").click();
    assert.equal(await $("leftCurve").inputValue(),"9");
    assert.equal(await $("rightCurve").inputValue(),"current");
    await $("split").fill("38");
    const values=async()=>page.evaluate(()=>["before","after","hist0","hist1"].map(id=>{
      const el=document.getElementById(id);
      const bytes=el.getContext("2d").getImageData(0,0,el.width,el.height).data;
      let v=0;for(let i=0;i<bytes.length;i+=47)v=(v*31+bytes[i])>>>0;return v;
    }));
    const v1=await values();
    await $("leftCurve").selectOption("1-613");
    await preview();
    const v2=await values();
    assert.notEqual(v1[0],v2[0]);assert.equal(v1[1],v2[1]);assert.notEqual(v1[2],v2[2]);
    await $("rightCurve").selectOption("2-721");
    await preview();
    const v3=await values();
    assert.equal(v2[0],v3[0]);assert.notEqual(v2[1],v3[1]);assert.notEqual(v2[3],v3[3]);
    await snap("compare");
    await $("run").click();await preview();
    assert.deepEqual(fs.readFileSync(file),fs.readFileSync(path.join(folder,"A_SDR_2.heif")));
    console.log("accelerator",await $("accel").getAttribute("title"),await $("parallel").evaluate(el=>el.selectedOptions[0].text));
    const selected=await $("accel").getAttribute("title");
    const provider=await $("accel").evaluate((el,label)=>Array.from(el.options).find(o=>o.textContent===label)?.value,selected);
    if(provider) {await $("accel").selectOption(provider);await idle();}
    await $("parallel").selectOption("2");
    await idle();
    assert.match(await $("systemStatus").textContent(),/2 线程/);
    const sizes=[];
    for(const p of ["0","2"]) {
      await $("preset").selectOption(p);
      await idle();
      await $("template").fill("{name}_q"+p);
      await $("run").click();
      await preview();
      sizes.push(fs.statSync(path.join(folder,"A_q"+p+".heif")).size);
    }
    console.log("quality sizes",sizes[0],fs.statSync(file).size,sizes[1]);
    assert.ok(sizes[0]<fs.statSync(file).size && sizes[1]>fs.statSync(file).size);
    await $("resetAll").click();await idle();
    await $("template").fill("{name}_{curve}_{peak}_{camera}_{n}");
    assert.equal(await $("example").textContent(),"A_Type3_721_EOS R5 Mark II_001.heif");
    await $("template").fill("../escape");
    assert.equal(await $("run").isDisabled(),true);
    await $("template").fill("{name}_{curve}_{peak}_{n}");
    await $("clear").click();await idle();
    await $("theme").selectOption("light");
    await $("target").selectOption("source");
    await drop([A,B]);
    await $("batch").waitFor({state:"visible"});
    assert.ok(!await $("viewer").isVisible()&&!await $("hist0").isVisible());
    await page.waitForFunction(()=>document.querySelector("#action").textContent==="导出全部");
    await snap("batch");
    await $("run").click();
    await page.waitForFunction(()=>document.querySelector("#notice").textContent.includes("失败 0"));
    for(const name of ["A_Type3_721_001.heif","B_Type3_721_002.heif"])
      assert.ok(fs.statSync(path.join(folder,name)).size>200);
    await $("clear").click();await idle();
    const other=path.join(out,"other");
    fs.mkdirSync(other);
    const C=path.join(other,"C.HIF");
    fs.copyFileSync(A,C);
    await $("target").selectOption("folder");
    await $("directory").setInputFiles(other);
    await preview();
    assert.equal(await $("name").textContent(),"C.HIF");
    await $("clear").click();await idle();
    await drop([C,A]);
    await $("batch").waitFor({state:"visible"});
    if (await $("pause").isVisible()) {
      await $("pause").click();
      await page.waitForFunction(()=>document.querySelector("#summary").textContent.match(/已暂停|已完成/));
      if(await $("pause").isVisible()) await $("pause").click();
    }
    await page.waitForFunction(()=>document.querySelector("#action").textContent==="导出全部");
    assert.equal((await $("dest").textContent()).toLowerCase(),other.toLowerCase());
    await $("run").click();
    await page.waitForFunction(()=>document.querySelector("#notice").textContent.includes("失败 0"));
    for(const name of ["C_Type3_721_001.heif","A_Type3_721_002.heif"])
      assert.ok(fs.statSync(path.join(other,name)).size>200);
    await $("clear").click();await idle();
    await $("manual").click();
    for(const type of ["0","-1"]) {
      await $("type").selectOption(type);
      await pick(B);
      await preview();
      console.log("Windows",type,await $("resolution").textContent(),await $("hint").textContent());
      await $("run").click(); await preview();
      assert.ok(fs.statSync(path.join(folder,"B_"+(type==="0"?"Direct2D":"Explorer")+"_NA_001.heif")).size>200);
      await $("clear").click();await idle();
    }
    await $("language").selectOption("en");
    await snap("light");
    assert.equal(await $("action").textContent(),"Export HEIF");
    assert.deepEqual(errors,[]);
    console.log("WebView2 checks passed");
  } catch(e) {
    if(page){
      console.error(errors,await page.locator("body").innerText({timeout:2000}).catch(()=>""));
      await page.screenshot({path:path.join(out,"failure.png"),timeout:5000}).catch(()=>{});
    }
    throw e;
  } finally {
    if(browser)await browser.close();
    child.kill();
  }
}
main().catch(error=>{console.error(error);process.exitCode=1;});
