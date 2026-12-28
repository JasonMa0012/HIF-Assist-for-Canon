// Decorative landscape, generated locally once. No external sample photo.
function landscape(canvas) {
  const w=1500,h=1200;
  canvas.width=w; canvas.height=h;
  const ctx=canvas.getContext("2d");
  let seed=721;
  const random=()=>((seed=(Math.imul(1664525,seed)+1013904223)>>>0)/4294967296);
  const sky=ctx.createLinearGradient(0,0,0,h);
  for (const [p,c] of [[0,"#15191f"],[.37,"#1c272e"],[.58,"#2d4149"],[.72,"#617d79"],[.83,"#7f8c74"],[1,"#171f23"]]) sky.addColorStop(p,c);
  ctx.fillStyle=sky; ctx.fillRect(0,0,w,h);
  function haze(x,y,r,color) {
    const glow=ctx.createRadialGradient(x,y,0,x,y,r);
    glow.addColorStop(0,color);glow.addColorStop(1,"transparent");
    ctx.fillStyle=glow;ctx.fillRect(0,0,w,h);
  }
  haze(420,942,420,"#e2bf8eb0");
  haze(820,490,580,"#11171dd5");
  for (let i=0;i<610;i++) {
    const x=random()*w,y=random()*h*.58;
    ctx.fillStyle="rgba(223,242,255,"+random()**3*.56+")";
    ctx.beginPath();ctx.arc(x,y,.4+random()**3*1.5,0,Math.PI*2);ctx.fill();
  }
  function ridge(color, floor, shape, amount) {
    const pts=shape.map(x=>x*h);
    let noise=0;
    const fill=ctx.createLinearGradient(0,h*.7,0,h);
    fill.addColorStop(0,color);fill.addColorStop(1,floor);
    ctx.fillStyle=fill;ctx.beginPath();ctx.moveTo(0,h);
    for (let x=0;x<=w;++x) {
      const f=(pts.length-1)*x/w,i=Math.floor(f);
      noise=noise*.965+(random()-.5)*amount;
      const y=pts[i]+((pts[i+1]??pts[i])-pts[i])*(f-i);
      ctx.lineTo(x,y+noise+5*Math.sin(x/17)+3*Math.cos(x/6));
    }
    ctx.lineTo(w,h);ctx.fill();
  }
  ridge("#5a6b69","#232f34",[.64,.70,.72,.78,.74,.71,.755,.69,.73,.67,.59,.64,.68],6);
  ridge("#35484d","#56676a",[.55,.66,.71,.77,.80,.83,.79,.77,.72,.705,.62,.67],6);
  ridge("#24333c","#46595b",[.75,.71,.74,.82,.835,.86,.82,.77,.76,.73,.64,.59,.53],5);
  ridge("#19232c","#29383b",[.62,.68,.73,.74,.79,.84,.87,.92,.89,.855,.82,.78,.79,.69],4);
  ridge("#172127","#10171b",[.79,.82,.85,.91,.90,.95,.94,.885,.82,.79,.71,.705,.66],5);
  haze(425,845,530,"#e4c4903e");
  const img=ctx.getImageData(0,0,w,h), data=img.data;
  for (let i=0;i<data.length;i+=4) {
    const d=(random()-.5)*8;
    data[i]+=d;data[i+1]+=d;data[i+2]+=d;
  }
  ctx.putImageData(img,0,0);
}

function plot(canvas, values, chart) {
  const w=canvas.clientWidth,h=canvas.clientHeight;
  if (!w || !h) return;
  const dpr=Math.min(devicePixelRatio,3);
  canvas.width=Math.round(w*dpr);canvas.height=Math.round(h*dpr);
  const ctx=canvas.getContext("2d");
  ctx.scale(dpr,dpr);
  const left=chart?29:0, top=chart?6:1, right=w-1, bottom=h-(chart?19:1);
  const x=t=>left+t*(right-left), y=t=>bottom-t*(bottom-top);
  ctx.lineWidth=1;ctx.strokeStyle="#2d3135";ctx.beginPath();
  for(let i=0;i<=4;i++) {
    const a=Math.round(x(i/4))+.5,b=Math.round(y(i/4))+.5;
    ctx.moveTo(a,top);ctx.lineTo(a,bottom);
    ctx.moveTo(left,b);ctx.lineTo(right,b);
  }
  ctx.stroke();
  if (chart) {
    ctx.fillStyle="#949ba1";ctx.font="10px Consolas, monospace";
    for (const n of [0,512,1023]) {
      ctx.textAlign="right";ctx.fillText(n,left-5,y(n/1023)+3);
      ctx.textAlign=n===0?"left":n===512?"center":"right";
      ctx.fillText(n,x(n/1023),h-2);
    }
    ctx.strokeStyle="#545c61";ctx.setLineDash([4,4]);ctx.beginPath();
    ctx.moveTo(left,bottom);ctx.lineTo(right,top);ctx.stroke();ctx.setLineDash([]);
    ctx.strokeStyle="#c5f47b";ctx.lineWidth=1.8;ctx.beginPath();
    for(let j=0;j<1024;++j) ctx.lineTo(x(j/1023),y(values[j]/1023));
    ctx.stroke();return;
  }
  if (!values) return;
  const limit=Math.max(1,[...values].sort((a,b)=>b-a)[6]);
  ctx.globalCompositeOperation="screen";
  for (let c=0;c<3;c++) {
    const color=["#f45155","#49d87b","#4f88ff"][c];
    ctx.fillStyle=color+"80";ctx.strokeStyle=color+"e0";ctx.beginPath();ctx.moveTo(left,bottom);
    for (let j=0;j<256;++j) ctx.lineTo(x(j/255),y(Math.min(1,Math.sqrt(values[c*256+j]/limit))));
    ctx.lineTo(right,bottom);ctx.fill();ctx.stroke();
  }
}
