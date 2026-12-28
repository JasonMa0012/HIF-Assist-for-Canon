// Real browser integration. Supply two original Canon HDR PQ photos and a fresh output directory.
const {chromium} = require(process.env.PLAYWRIGHT_PATH || 'playwright-core');
const fs=require('node:fs'), path=require('node:path'), http=require('node:http');
const assert=require('node:assert/strict');
const {pathToFileURL}=require('node:url');
const root=path.resolve(__dirname,'..');
const [one,two,dir]=process.argv.slice(2);
if(!dir) throw Error("node tests/browser.cjs landscape.HIF portrait.HIF output-folder");
const out=path.resolve(dir);
fs.mkdirSync(out);
const folder=path.join(out,'input');
fs.mkdirSync(folder);
fs.copyFileSync(one,path.join(folder,'A.HIF'));
fs.copyFileSync(two,path.join(folder,'B.HIF'));
fs.writeFileSync(path.join(folder,'unrelated.txt'),'ignore');
const errors=[],requests=[];
const server=http.createServer((req,res)=>{
  const key=new URL(req.url,'http://localhost/').pathname.slice(1);
  const file=path.resolve(root,key);
  requests.push([req.method,req.url]);
  if (req.method!=='GET' || !(key==='index.html' || file.startsWith(root+path.sep+'web'+path.sep)) ||
      !fs.existsSync(file) || !fs.statSync(file).isFile()) return res.writeHead(404).end();
  res.setHeader('Content-Type',({'js':'text/javascript','css':'text/css','svg':'image/svg+xml','html':'text/html'})[key.split('.').pop()]||'application/octet-stream');
  fs.createReadStream(file).pipe(res);
});

async function main() {
  const browser=await chromium.launch({channel:process.env.BROWSER_CHANNEL||'msedge',headless:true});
  try {
    const page=await browser.newPage({viewport:{width:1440,height:900}});
    const $=s=>page.locator(s);
    const snap=name=>page.screenshot({path:path.join(out,name+'.png')});
    page.setDefaultTimeout(120000);
    page.on('pageerror',e=>errors.push(String(e)));
    page.on('request',r=>{if(!/^(file:|data:|blob:|http:\/\/127\.0\.0\.1:)/.test(r.url()))errors.push(r.url());});
    page.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,300));});
    await page.goto(pathToFileURL(path.join(root,'index.html')).href);
    await page.context().setOffline(true);
    assert.equal(await $('#camera').inputValue(),'EOS R5 Mark II');
    assert.match(await $('#mapping').textContent(),/3 · 721/);
    await snap('home');
    // Use a browser FileList and an actual DataTransfer for the drag events.
    async function drop(paths) {
      const input=await page.evaluateHandle(()=>document.body.appendChild(document.createElement('input')));
      await input.evaluate(el=>{el.type='file';el.multiple=true;el.hidden=true;});
      await input.asElement().setInputFiles(paths);
      await input.evaluate(el=>{
        const dataTransfer=new DataTransfer();
        for(const file of el.files)dataTransfer.items.add(file);
        for(const type of ['dragover','drop']) window.dispatchEvent(new DragEvent(type,{dataTransfer}));
        el.remove();
      });
      await input.dispose();
    }
    async function exported(name) {
      const d=page.waitForEvent('download');
      await $('#run').click();
      const file=await d;
      await file.saveAs(path.join(out,name));
      console.log('Downloaded',name,file.suggestedFilename(),fs.statSync(path.join(out,name)).size);
    }
    async function preview() {
      await page.waitForFunction(()=>!document.querySelector('#run').disabled);
      assert.ok(await $('#frame').isVisible(),await $('#wait').innerText());
      for (const selector of ['#hist0','#hist1','#curve']) {
        assert.ok(await $(selector).evaluate(c=>c.width>90 && c.height>40 && c.toDataURL().length>1000));
      }
    }
    await drop(one);
    await preview();
    await $('[data-view=split]').click();
    await $('#split').fill('37');
    assert.equal(await $('#frame').evaluate(e=>e.style.getPropertyValue('--cut')),'37%');
    await snap('split');
    await $('[data-view=after]').click();
    await exported('single.heic');
    await $('#clear').click();
    await $('#camera').selectOption('EOS R5');
    assert.match(await $('#mapping').innerText(),/Type 1/);
    await $('#manual').click();
    for(const [value,n] of [['3',6],['1',7],['2',7],['0',0],['-1',0]]) {
      await $('#type').selectOption(value);
      assert.equal(await $('#peak option').count(),n);
    }
    await $('#resetAll').click();
    await drop([one,two]);
    await $('#batch').waitFor({state:'visible'});
    await $('#pause').click();
    assert.ok((await $('#summary').textContent()).includes('暂停'));
    assert.ok(!await $('#viewer').isVisible() && !await $('#hist0').isVisible());
    await $('#manual').click();
    await $('#type').selectOption('0');
    assert.ok(!await $('#type').isDisabled());
    assert.ok((await $('#action').innerText()).includes('重新转换'));
    await $('#auto').click();
    await $('#pause').click();
    await snap('batch');
    await page.waitForFunction(()=>document.querySelector('#summary').textContent.includes('已完成'));
    assert.equal(await $('#list a').count(),2,await $('#list').innerText());
    await exported('photos.zip');
    await $('#quality').selectOption('422');
    assert.equal(await $('#list a').count(),2);
    assert.ok(await $('#previous').isVisible());
    assert.ok((await $('#action').innerText()).includes('重新转换'));
    console.log('Offline file:// passed');
    await page.context().setOffline(false);
    await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
    await page.goto('http://127.0.0.1:'+server.address().port+'/index.html');
    await $('#manual').click();
    await $('#type').selectOption('-1');
    await $('#quality').selectOption('422');
    await $('#directory').setInputFiles(folder);
    await $('#batch').waitFor({state:'visible'});
    assert.equal(await $('#list .row').count(),2);
    await page.waitForFunction(()=>document.querySelector('#summary').textContent.includes('已完成'));
    assert.equal(await $('#list a').count(),2,await $('#list').innerText());
    await exported('explorer.zip');
    await $('#clear').click();
    await $('#type').selectOption('0');
    await $('#photos').setInputFiles(two);
    await preview();
    await snap('windows');
    await $('#clear').click();
    await $('#photos').setInputFiles({name:'bad.HIF',mimeType:'image/heif',buffer:Buffer.of(1,2,3)});
    await page.waitForFunction(()=>document.querySelector('#progressText').textContent.includes('失败'));
    assert.equal(await $('#frame').isVisible(),false);
    await $('#clear').click();
    // Test writes to a browser-private directory without touching the user's own files.
    await page.evaluate(async()=>{
      window.testDir=await navigator.storage.getDirectory();
      window.showDirectoryPicker=async()=>window.testDir;
      const before=await window.testDir.getFileHandle('A_SDR10.heic',{create:true});
      const writer=await before.createWritable();
      await writer.write('original');await writer.close();
    });
    await $('#location').click();
    await $('#resetAll').click();
    await $('#photos').setInputFiles(path.join(folder,'A.HIF'));
    await preview();
    await $('#run').click();
    await page.waitForFunction(()=>!document.querySelector('#run').disabled);
    const written=await page.evaluate(async()=>{
      const original=await (await window.testDir.getFileHandle('A_SDR10.heic')).getFile();
      const file=await (await window.testDir.getFileHandle('A_SDR10_2.heic')).getFile();
      return [await original.text(),file.size];
    });
    assert.deepEqual(written,['original',fs.statSync(path.join(out,'single.heic')).size]);
    await $('#clear').click();
    for(const [width,height] of [[1440,900],[1366,768],[1280,720],[390,844]]) {
      await page.setViewportSize({width,height});
      assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
      if(width>900) assert.ok(await $('aside').evaluate(a=>a.scrollHeight<=a.clientHeight));
    }
    assert.ok(requests.length && requests.every(([method,uri])=>method==='GET' && !uri.includes('?')));
    assert.deepEqual(errors,[]);
    console.log('HTTP static, folder import and Windows modes passed',requests.length,'local GETs');
  } finally { await browser.close();server.close(); }
}
main().catch(error=>{console.error(error,errors);process.exitCode=1;});
