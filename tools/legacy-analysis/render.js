const {chromium}=require('playwright');const fs=require('fs');
(async()=>{const d=JSON.parse(fs.readFileSync(process.argv[2]));
const b=await chromium.launch();const p=await b.newPage({viewport:{width:1920,height:1080}});
const html=`<svg id=s xmlns="http://www.w3.org/2000/svg" width=1920 height=1080 style="background:#1d6fa5"><g id=g>${d.countries.map(c=>`<path id="c${c.id}" d="${c.svgPath}" fill="hsl(${c.continentId*60},55%,55%)" stroke="#fff" stroke-width="1"/>`).join('')}</g><g id=o></g></svg>`;
await p.setContent(html);
const res=await p.evaluate((d)=>{const g=document.getElementById('g');const bb=g.getBBox();const cx=bb.x+bb.width/2,cy=bb.y+bb.height/2;
const [rx,ry]=d.legacyRenderTransform.mapGroupRelocate;const s=0.9;
const tx=rx+(cx-bb.x)-s*cx, ty=ry+(cy-bb.y)-s*cy;
g.setAttribute('transform',`translate(${tx},${ty}) scale(${s})`);
const o=document.getElementById('o');const ns='http://www.w3.org/2000/svg';const out=[];
for(const r of d.legacySeaRoutes){const l=document.createElementNS(ns,'line');l.setAttribute('x1',r.x1+20);l.setAttribute('y1',r.y1+20);l.setAttribute('x2',r.x2+20);l.setAttribute('y2',r.y2+20);l.setAttribute('stroke','#fff');l.setAttribute('stroke-width',5);o.appendChild(l);}
for(const c of d.countries){const x=c.legacyUnitLabelPosition.x+20,y=c.legacyUnitLabelPosition.y+20;
const el=document.getElementById('c'+c.id);const pt=new DOMPoint((x-tx)/s,(y-ty)/s);const inside=el.isPointInFill(pt);
// which country contains point
let hit=null;for(const k of d.countries){if(document.getElementById('c'+k.id).isPointInFill(pt)){hit=k.id;break;}}
out.push({id:c.id,inside,hit});
const ci=document.createElementNS(ns,'circle');ci.setAttribute('cx',x);ci.setAttribute('cy',y);ci.setAttribute('r',18);ci.setAttribute('fill',inside?'#222':'#e00');ci.setAttribute('stroke','#fff');ci.setAttribute('stroke-width',3);o.appendChild(ci);
const t=document.createElementNS(ns,'text');t.setAttribute('x',x);t.setAttribute('y',y+6);t.setAttribute('text-anchor','middle');t.setAttribute('fill','#fff');t.setAttribute('font-size','16');t.setAttribute('font-family','Arial');t.textContent=c.id;o.appendChild(t);}
return {bb:{x:bb.x,y:bb.y,w:bb.width,h:bb.height},tx,ty,out};},d);
await p.screenshot({path:process.argv[3]});
const bad=res.out.filter(r=>!r.inside);console.log(JSON.stringify(res.bb),res.tx,res.ty,'outside:',JSON.stringify(bad));
await b.close();})();
