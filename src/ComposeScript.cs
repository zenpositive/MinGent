namespace MinGent
{
    static class ComposeScript
    {
        public const string Code = @"async function compose(spec){
  const clamp=(v,a,b)=>Math.max(a,Math.min(b,v)), sum=l=>l.reduce((a,b)=>a+b,0), mean=l=>l.length?sum(l)/l.length:0;
  const load=src=>new Promise((ok,no)=>{ const i=new Image(); i.onload=()=>ok(i); i.onerror=()=>no(new Error('picture')); i.src=src; });
  const lin=v=>v<=.04045?v/12.92:Math.pow((v+.055)/1.055,2.4), gam=v=>v<=.0031308?v*12.92:1.055*Math.pow(v,1/2.4)-.055;
  const lab=(r,g,b)=>{ r=lin(r/255); g=lin(g/255); b=lin(b/255); const l=Math.cbrt(.4122214708*r+.5363325363*g+.0514459929*b), m=Math.cbrt(.2119034982*r+.6806995451*g+.1073969566*b), s=Math.cbrt(.0883024619*r+.2817188376*g+.6299787005*b); return [.2104542553*l+.793617785*m-.0040720468*s,1.9779984951*l-2.428592205*m+.4505937099*s,.0259040371*l+.7827717662*m-.808675766*s]; };
  const unlab=(L,a,b)=>{ const l=(L+.3963377774*a+.2158037573*b)**3, m=(L-.1055613458*a-.0638541728*b)**3, s=(L-.0894841775*a-1.291485548*b)**3; return [4.0767416621*l-3.3077115913*m+.2309699292*s,-1.2684380046*l+2.6097574011*m-.3413193965*s,-.0041960863*l-.7034186147*m+1.707614701*s]; };
  const lch=(L,C,h)=>{ for(;C>=0;C-=.004){ const c=unlab(L,C*Math.cos(h),C*Math.sin(h)); if(C<.004||c.every(v=>v>-.002&&v<1.002)) return c.map(v=>Math.round(255*gam(clamp(v,0,1)))); } return [0,0,0]; };
  const hex=c=>'#'+c.map(v=>Math.round(v).toString(16).padStart(2,'0')).join(''), lum=c=>.2126*lin(c[0]/255)+.7152*lin(c[1]/255)+.0722*lin(c[2]/255), ratio=(a,b)=>(Math.max(a,b)+.05)/(Math.min(a,b)+.05);
  const cv=document.createElement('canvas'), cx=cv.getContext('2d',{willReadFrequently:true});
  const dull=c=>{ const [L,a,b]=lab(...c), C=Math.hypot(a,b), h=((Math.atan2(b,a)*180/Math.PI)%360+360)%360; return L>.85&&C<.06&&C>.004&&(h<115||h>345)||L>.9&&C>.004&&C<.03||L>.15&&L<.62&&C>.011&&h>20&&h<110&&C<(h<35?.1:.12); };
  const plain=!spec.picture, own=(spec.colours||[]).map(x=>/^#?([0-9a-f]{6})$/i.exec(String(x).trim())).filter(Boolean).map(m=>[0,2,4].map(i=>parseInt(m[1].substr(i,2),16))).filter(c=>spec.free||!dull(c));
  if(plain&&!own.length) own.push(...[[[10,21,51],[255,143,69]],[[5,49,66],[80,231,212]],[[68,28,59],[242,115,63]],[[12,63,49],[96,223,180]],[[61,13,19],[244,115,126]],[[18,42,150],[159,230,255]],[[12,12,13],[238,90,44]],[[11,47,79],[255,208,46]],[[12,12,13],[255,196,0]],[[0,56,42],[25,195,125]]][(spec.seed||0)%10]);
  if(plain){ const k=document.createElement('canvas'); k.width=32; k.height=20; const x=k.getContext('2d'); x.fillStyle='#ffffff'; x.fillRect(0,0,32,20); spec.picture={small:k.toDataURL(),w:1600,h:1000}; }
  const img=await load(spec.picture.small), front=spec.front?await load(spec.front.small):null, ar=spec.picture.w/spec.picture.h;
  const GW=ar>=1?192:Math.round(192*ar), GH=ar>=1?Math.round(192/ar):192, N=GW*GH;
  const pixels=i=>{ cv.width=GW; cv.height=GH; cx.imageSmoothingQuality='high'; cx.clearRect(0,0,GW,GH); cx.drawImage(i,0,0,GW,GH); return cx.getImageData(0,0,GW,GH).data; };
  const q=pixels(img), Y=new Float32Array(N), OK=[], Busy=new Float32Array(N), Mask=new Float32Array(N);
  for(let i=0;i<N;i++){ Y[i]=lum([q[i*4],q[i*4+1],q[i*4+2]]); OK.push(lab(q[i*4],q[i*4+1],q[i*4+2])); }
  if(front){ const f=pixels(front); for(let i=0;i<N;i++) Mask[i]=f[i*4+3]/255; }
  { const raw=new Float32Array(N); for(let y=1;y<GH-1;y++) for(let x=1;x<GW-1;x++){ const i=y*GW+x, dx=OK[i+1][0]-OK[i-1][0], dy=OK[i+GW][0]-OK[i-GW][0], da=Math.hypot(OK[i+1][1]-OK[i-1][1],OK[i+1][2]-OK[i-1][2],OK[i+GW][1]-OK[i-GW][1],OK[i+GW][2]-OK[i-GW][2]); raw[i]=Math.min(.5,Math.hypot(dx,dy)+da); }
    const R=2; for(let y=0;y<GH;y++) for(let x=0;x<GW;x++){ let s=0,n=0; for(let v=Math.max(0,y-R);v<=Math.min(GH-1,y+R);v++) for(let u=Math.max(0,x-R);u<=Math.min(GW-1,x+R);u++){ s+=raw[v*GW+u]; n++; } Busy[y*GW+x]=s/n; } }
  const area=new Float64Array(5*(GW+1)*(GH+1)); { const S=(k,x,y)=>k*(GW+1)*(GH+1)+y*(GW+1)+x; for(let y=0;y<GH;y++) for(let x=0;x<GW;x++){ const i=y*GW+x, v=[Y[i],Y[i]*Y[i],Busy[i],Mask[i],OK[i][0]]; for(let k=0;k<5;k++) area[S(k,x+1,y+1)]=v[k]+area[S(k,x,y+1)]+area[S(k,x+1,y)]-area[S(k,x,y)]; } }
  const over=(k,u0,v0,u1,v1)=>{ const a=clamp(Math.round(u0*GW),0,GW), b=clamp(Math.round(v0*GH),0,GH), c=clamp(Math.round(u1*GW),a,GW), d=clamp(Math.round(v1*GH),b,GH), n=(c-a)*(d-b), S=(x,y)=>area[k*(GW+1)*(GH+1)+y*(GW+1)+x]; return n?(S(c,d)-S(a,d)-S(c,b)+S(a,b))/n:0; };
  let sub=null; if(front){ let x0=1,y0=1,x1=0,y1=0,w=0,sx=0; const cols=new Float32Array(GW), rows=new Float32Array(GH); for(let y=0;y<GH;y++) for(let x=0;x<GW;x++){ const m=Mask[y*GW+x]; if(m>.5){ cols[x]++; rows[y]++; w++; sx+=x; } } for(let x=0;x<GW;x++) if(cols[x]>GH*.012){ x0=Math.min(x0,x/GW); x1=Math.max(x1,(x+1)/GW); } for(let y=0;y<GH;y++) if(rows[y]>GW*.008){ y0=Math.min(y0,y/GH); y1=Math.max(y1,(y+1)/GH); } if(w>N*.01&&x1>x0) sub={x0,y0,x1,y1,cx:sx/w/GW,share:w/N,low:y1>.985,left:x0<.012,right:x1>.988,top:y0<.012}; }
  let doubt=0; if(sub){ const B=10, key=o=>Math.min(B-1,Math.floor(o[0]*B))*B*B+clamp(Math.floor((o[1]+.25)*2*B),0,B-1)*B+clamp(Math.floor((o[2]+.25)*2*B),0,B-1), fo=new Map(), ba=new Map(); let nf=0, nb=0; for(let i=0;i<N;i++){ const x=i%GW/GW, y=Math.floor(i/GW)/GH; if(Mask[i]>.9){ fo.set(key(OK[i]),(fo.get(key(OK[i]))||0)+1); nf++; } else if(Mask[i]<.1&&x>sub.x0-.12&&x<sub.x1+.12&&y>sub.y0-.12&&y<sub.y1+.12){ ba.set(key(OK[i]),(ba.get(key(OK[i]))||0)+1); nb++; } } for(const [k,n] of fo) doubt+=n/nf*((ba.get(k)||0)/nb)/((ba.get(k)||0)/nb+n/nf); }
  const kinds=[]; { const K=7, pts=[]; for(let i=0;i<N;i+=3) pts.push(OK[i]); let c=[pts[0]]; while(c.length<K){ let far=-1,best=null; for(const p of pts){ let d=1e9; for(const k of c) d=Math.min(d,(p[0]-k[0])**2+2*((p[1]-k[1])**2+(p[2]-k[2])**2)); if(d>far){ far=d; best=p; } } c.push(best); }
    let own=[]; for(let r=0;r<9;r++){ const s=c.map(()=>[0,0,0,0]); own=pts.map(p=>{ let b=0,d=1e9; c.forEach((k,j)=>{ const e=(p[0]-k[0])**2+2*((p[1]-k[1])**2+(p[2]-k[2])**2); if(e<d){ d=e; b=j; } }); const t=s[b]; t[0]+=p[0]; t[1]+=p[1]; t[2]+=p[2]; t[3]++; return b; }); c=c.map((k,j)=>s[j][3]?[s[j][0]/s[j][3],s[j][1]/s[j][3],s[j][2]/s[j][3]]:k); }
    c.forEach((k,j)=>{ const n=own.filter(o=>o===j).length/own.length; if(n>.004) kinds.push({L:k[0],C:Math.hypot(k[1],k[2]),h:Math.atan2(k[2],k[1]),n}); }); kinds.sort((a,b)=>b.n-a.n); }
  const turn=(a,b)=>{ let d=Math.abs(a-b)%(2*Math.PI); return d>Math.PI?2*Math.PI-d:d; };
  const bright=[...Array(36)].map(()=>[0,0,0,0]), soft=[...Array(36)].map(()=>[0,0,0,0]); let fine=0; { const w=Math.min(480,img.naturalWidth), h=Math.round(w/ar); cv.width=w; cv.height=h; cx.drawImage(img,0,0,w,h); const d=cx.getImageData(0,0,w,h).data; fine=w*h; for(let i=0;i<fine;i++){ const [L,a,b]=lab(d[i*4],d[i*4+1],d[i*4+2]), C=Math.hypot(a,b); if(C<.04||L<.2||L>.95) continue; const k=Math.floor(((Math.atan2(b,a)+2*Math.PI)%(2*Math.PI))/(2*Math.PI)*36)%36, w=C*C*C; for(const t of C<.075||L<.25?[soft[k]]:[soft[k],bright[k]]){ t[0]+=L*w; t[1]+=C*w; t[2]+=w; t[3]++; } } }
  const body=(()=>{ let s=[0,0,0]; for(const k of kinds){ s[0]+=k.n*k.C*Math.cos(k.h); s[1]+=k.n*k.C*Math.sin(k.h); } return Math.atan2(s[1],s[0]); })();
  const deg=h=>((h*180/Math.PI)%360+360)%360, worn=(h,C)=>deg(h)>28&&deg(h)<82&&C<.165;
  const best=(bins,least,ok)=>{ let r=null; for(let k=0;k<36;k++){ const l=[k,(k+1)%36,(k+35)%36].map(j=>bins[j]), n=l.reduce((a,t)=>a+t[3],0)/fine; if(n<least||bins[k][3]<Math.max(l[1][3],l[2][3])) continue; const m=[0,1,2].map(j=>l[0][j]+l[1][j]+l[2][j]), C=m[1]/m[2], L=m[0]/m[2], h=(k+.5)/36*2*Math.PI, s=C*C*Math.pow(Math.min(n,.12),.16)*(.4+.6*Math.min(1,turn(h,body)/1.4)); if(ok(h,C)&&(!r||s>r.s)) r={s,C,L,h,n}; } return r; };
  let pop=best(bright,.0011,()=>true); if(!pop||worn(pop.h,pop.C)){ const other=Math.PI+body, warm=deg(other)>20&&deg(other)<120; pop=best(bright,.0011,(h,C)=>!worn(h,C))||best(soft,.012,(h,C)=>!worn(h,C)&&turn(h,body)>.9)||(warm?{C:.165,L:.8,h:78*Math.PI/180,n:1}:{C:.15,L:.52,h:other,n:1}); }
  const clear=h=>{ const d=deg(h); return d>262&&d<301?256*Math.PI/180:h; };
  const lightest=kinds.filter(k=>k.n>.03).sort((a,b)=>b.L-a.L)[0]||{L:.95,C:.01,h:body}, darkest=kinds.filter(k=>k.n>.02).sort((a,b)=>a.L-b.L)[0]||{L:.2,C:.01,h:body};
  const deep=[darkest,...kinds.filter(k=>k.n>.05).sort((p,q)=>q.C*Math.sqrt(q.n)-p.C*Math.sqrt(p.n))].find(k=>k.C>.045&&k.L<.62), BLACK=[12,12,13], WHITE=[255,255,255];
  let paper=WHITE, white=WHITE, ink=BLACK, night=deep&&!(deg(deep.h)>20&&deg(deep.h)<115)?lch(clamp(deep.L*.75,.2,.27),clamp(deep.C*1.15,.055,.1),spec.free?deep.h:clear(deep.h)):BLACK;
  let given=null;
  if(own.length){ const q=own.map(c=>{ const [L,a,b]=lab(...c); return {c,L,C:Math.hypot(a,b)}; }), loud=q.filter(x=>x.C>=.03).sort((a,b)=>b.C-a.C), dark=q.filter(x=>x.L<.42).sort((a,b)=>a.L-b.L)[0], light=q.filter(x=>x.L>.8).sort((a,b)=>b.L-a.L)[0]; night=dark?dark.c:BLACK; given=(loud.find(x=>x!==dark)||loud[0]||{c:null}).c; if(spec.free&&light&&light.C<.07) paper=light.c; }
  const tone=given?(([L,x,y])=>({L,C:Math.hypot(x,y),h:Math.atan2(y,x)}))(lab(...given)):{L:pop.L,C:clamp(pop.C*(pop.n<.02?1.9:1.4),.17,.25),h:spec.free?pop.h:clear(pop.h)}, glows=deg(tone.h)>40&&deg(tone.h)<118, sun=deg(tone.h)>74;
  let accent=given||(glows?lch(sun?clamp(tone.L+.08,.8,.88):clamp(tone.L,.68,.74),clamp(tone.C,.17,.21),tone.h):lch(clamp(tone.L,.5,.6),tone.C,tone.h)), onAccent=ink;
  if(given&&ratio(lum(accent),lum(BLACK))>=5.2) onAccent=BLACK; else if(!glows&&ratio(lum(accent),lum(white))>=2.9){ let L=lab(...accent)[0]; while(ratio(lum(accent),lum(white))<4.55&&L>.3) accent=lch(L-=.006,tone.C,tone.h); onAccent=white; }
  const faces={ head:spec.head||{family:'sans-serif',weight:700}, text:spec.text||{family:'sans-serif',weight:400} };
  try{ await Promise.all([document.fonts.load(`${faces.head.weight} 100px ""${faces.head.family}""`),document.fonts.load(`${faces.text.weight} 20px ""${faces.text.family}""`)]); }catch(e){}
  const caps=s=>spec.head&&spec.head.caps?s.toUpperCase():s;
  const setHead=s=>{ cx.font=`${faces.head.weight} ${s}px ""${faces.head.family}""`; try{ cx.letterSpacing=(faces.head.track||0)*s+'px'; if(faces.head.stretch) cx.fontStretch=faces.head.stretch; }catch(e){} };
  const memo=new Map();
  const shape=(lines,up1)=>{ const key=(up1?'^':'')+lines.join('\n'), shown=up1?lines.map(l=>l.toLocaleUpperCase()):lines; if(memo.has(key)) return memo.get(key);
    const S=120; setHead(S); const m=shown.map(t=>cx.measureText(t)), w=m.map(x=>x.width/S), up=m.map(x=>x.actualBoundingBoxAscent/S), dn=m.map(x=>x.actualBoundingBoxDescent/S), A=m[0].fontBoundingBoxAscent/S, D=m[0].fontBoundingBoxDescent/S, lsb=Math.min(...m.map(x=>-x.actualBoundingBoxLeft/S));
    let lead=.82; for(let i=1;i<lines.length;i++) lead=Math.max(lead,dn[i-1]+up[i]+.055); lead=Math.round(lead*100)/100;
    const pts=[], letters=[]; shown.forEach((t,li)=>{ const W=Math.ceil(m[li].width)+20, H=Math.ceil((up[li]+dn[li])*S)+8, base=Math.ceil(up[li]*S)+4; cv.width=W; cv.height=H; setHead(S); cx.fillStyle='#000'; cx.fillText(t,10,base); const d=cx.getImageData(0,0,W,H).data; setHead(S); const ends=[...t].map((c,k,l)=>10+cx.measureText(l.slice(0,k+1).join('')).width); const from=letters.length; [...t].forEach(c=>letters.push({c,n:0,line:li})); for(let y=0;y<H;y+=5) for(let x=0;x<W;x+=5) if(d[(y*W+x)*4+3]>128){ let k=ends.findIndex(e=>x<e); if(k<0) k=ends.length-1; letters[from+k].n++; pts.push([(x-10)/S,(y-base)/S+li*lead,from+k,li]); } });
    const r={A,D,lsb,caps:!!up1,text:lines.join(' '),lines,w,wide:Math.max(...w),up:up[0],dn:dn[dn.length-1],lead,pts,letters,high:up[0]+(lines.length-1)*lead+dn[dn.length-1]}; memo.set(key,r); return r; };
  const splits=(text,most,up1)=>{ const w=text.trim().split(/\s+/), out=[], lone=l=>l.length>1&&l.some(x=>x.length<4&&(/^a$/i.test(x)||/^\p{L}+$/u.test(x)&&x!==x.toLocaleUpperCase())); const go=(i,l)=>{ if(i===w.length){ if(w.length<3||!lone(l)) out.push(l); return; } if(l.length>=most) return; for(let j=i+1;j<=w.length;j++) go(j,[...l,w.slice(i,j).join(' ')]); }; if(w.length<=9) go(0,[]); else out.push([text]); const best={}; for(const l of out){ const s=shape(l,up1), k=l.length, rag=s.wide-Math.min(...s.w)*.25+l.filter((x,j)=>l.length>1&&/^(a|an|the|of|in|on|to|for|and|or|at|by|we|i|it|is)$/i.test(x)).length*2+l.filter(x=>/\s(a|an|the|of|in|on|to|for|and|or|at|by)$/i.test(x)).length*.5; if(!best[k]||rag<best[k].rag) best[k]={rag,s}; } return Object.values(best).map(b=>b.s); };
  const place=(v,g)=>{ const T=(g.top||0)*v.h, L=(g.left||0)*v.w, W=v.w-L-(g.right||0)*v.w, H=v.h-T-(g.low||0)*v.h, wide=W/H>=ar, dw=(wide?W:H*ar)*g.z, dh=(wide?W/ar:H)*g.z; return {x:L+(W-dw)*g.ox,y:T+(H-dh)*g.oy,w:dw,h:dh,T,L,W,H}; };
  const cell=(p,x,y)=>{ const u=(x-p.x)/p.w, w=(y-p.y)/p.h; return u<0||w<0||u>=1||w>=1?-1:Math.floor(w*GH)*GW+Math.floor(u*GW); };
  const inside=(p,v)=>{ if(!sub) return 1; const a=Math.max(p.x+sub.x0*p.w,p.L), b=Math.min(p.x+sub.x1*p.w,p.L+p.W), c=Math.max(p.y+sub.y0*p.h,p.T), d=Math.min(p.y+sub.y1*p.h,p.T+p.H); return clamp(b-a,0,1e9)*clamp(d-c,0,1e9)/((sub.x1-sub.x0)*p.w*(sub.y1-sub.y0)*p.h); };
  const sizes={ wide:[{w:1440,h:804},{w:1920,h:984},{w:1180,h:724}], tall:[{w:390,h:692},{w:360,h:568},{w:820,h:1060}] }, full={ wide:[{w:1440,h:900},{w:1920,h:1080},{w:1180,h:820}], tall:[{w:390,h:844},{w:360,h:720},{w:820,h:1180}] };
  return { spec, plain, ar, sub, doubt, kinds, pop, colours:{paper:hex(paper),ink:hex(ink),night:hex(night),white:hex(white),accent:hex(accent),onAccent:hex(onAccent)}, tools:{lab,shape,splits,place,cell,over,inside,Y,Busy,Mask,OK,GW,GH,sizes,full,lum,ratio,hex,lch,paper,ink,night,white,accent,onAccent,lightest,darkest,body,turn,clamp,mean,setHead,cx,faces} };
}
const OPENS=`.scene { --mx: 0; --my: 0; }
h1:has(> .line) { display: grid; }
.line { display: block; overflow: clip; padding: .2em .12em .36em; margin: -.2em -.12em -.36em; }
.line > span { display: inline-block; }
@media (prefers-reduced-motion: no-preference) {
  .scene .picture, .scene .front { animation: settle 1.5s var(--out) both; }
  .scene .front.alone, .scene .shot { animation: climb 1.2s .1s var(--out) both; }
  .scene .line > span { animation: rise 1s calc(.34s + var(--n) * 90ms) var(--out) both; }
  .scene:not(:has(img)) .line > span { animation-delay: calc(.08s + var(--n) * 110ms); }
  .bar, .facts > * { animation: arrive .7s .3s var(--out) both; }
  .scene h1 { translate: calc(var(--mx) * -7px) calc(var(--my) * -5px); }
  .scene .front.alone { translate: calc(var(--mx) * 12px) calc(var(--my) * 4px + 4px); }
  @keyframes settle { from { scale: 1.07; } }
  @keyframes climb { from { translate: 0 16%; } }
  @keyframes rise { from { translate: 0 1.5em; } }
  @keyframes arrive { from { opacity: 0; translate: 0 12px; } }
  @supports (animation-timeline: scroll()) {
    .scene .picture, .scene .front { animation: settle 1.5s var(--out) both, drift linear both; animation-timeline: auto, scroll(root); animation-range: normal, 0 100svh; }
    .scene .front.alone, .scene .shot { animation: climb 1.2s .1s var(--out) both, part linear both; animation-timeline: auto, scroll(root); animation-range: normal, 0 100svh; }
    .scene h1 { animation: sink linear both; animation-timeline: scroll(root); animation-range: 0 100svh; }
    @keyframes drift { to { translate: 0 var(--drift, 9cqh); } }
    @keyframes part { to { transform: translateY(4cqh); } }
    @keyframes sink { to { transform: translateY(var(--sink, 9cqh)); } }
  }
}
`, PLAYS=`  <script>
  {
    const opening = document.currentScript.parentElement, scene = opening.querySelector('.scene'), title = scene.querySelector('h1');
    if (matchMedia('(prefers-reduced-motion: no-preference)').matches) {
      const whole = title.innerHTML, rows = [], texts = document.createTreeWalker(title, NodeFilter.SHOW_TEXT);
      for (let t; (t = texts.nextNode());) for (const word of t.data.matchAll(/\\S+/g)) {
        const at = document.createRange();
        at.setStart(t, word.index);
        at.setEnd(t, word.index + word[0].length);
        const top = at.getBoundingClientRect().top, row = rows.at(-1);
        if (row && Math.abs(row.top - top) < 4) row.text += ' ' + word[0]; else rows.push({ top, text: word[0] });
      }
      title.replaceChildren(...rows.map((row, n) => {
        const line = document.createElement('span'), inner = document.createElement('span');
        line.className = 'line';
        line.style.setProperty('--n', n);
        inner.textContent = row.text;
        line.append(inner);
        return line;
      }));
      const show = opening.getAnimations({ subtree: true }).filter(a => a.timeline === document.timeline), picture = scene.querySelector('img');
      show.forEach(a => a.pause());
      Promise.race([Promise.all([document.fonts.ready, picture?.decode()]), new Promise(on => setTimeout(on, 1500))]).catch(() => {}).then(() => {
        show.forEach(a => a.playState === 'paused' && a.play());
        Promise.all(show.map(a => a.finished)).then(() => { title.innerHTML = whole; }, () => {});
      });
      if (matchMedia('(hover: hover)').matches) {
        let to = [0, 0], at = [0, 0], on = 0;
        const step = () => {
          at = at.map((v, i) => v + (to[i] - v) * .08);
          scene.style.setProperty('--mx', at[0].toFixed(3));
          scene.style.setProperty('--my', at[1].toFixed(3));
          on = Math.hypot(to[0] - at[0], to[1] - at[1]) > .004 ? requestAnimationFrame(step) : 0;
        };
        const aim = p => { to = p; if (!on) on = requestAnimationFrame(step); };
        scene.addEventListener('pointermove', e => aim([e.clientX / innerWidth * 2 - 1, e.clientY / innerHeight * 2 - 1]));
        scene.addEventListener('pointerleave', () => aim([0, 0]));
      }
    }
  }
  </script>
`;
async function openings(spec){
  const c=await compose(spec), t=c.tools, {clamp,ratio,lum,hex}=t, sub=c.sub, ar=c.ar, solid=!!(sub&&spec.front&&c.doubt<.26), list=[];
  const Yw=lum(t.white), Yk=lum(t.ink), inks=[['white',Yw],['ink',Yk]], EDGE={wide:spec.edge||.044,tall:spec.edge||.052}, NAV={wide:84,tall:64}, one=spec.format||null, F=one?(one.w>one.h*1.04?'wide':'tall'):null, crew=one?String(spec.line||'').split(/\s*[;|\n]\s*/).filter(Boolean).slice(0,4):[];
  if(one){ const k=F==='wide'?1440:390, band=one.film?(crew.length?(F==='tall'?.235:.13):0):one.slide?.13:F==='wide'?.16:crew.length>2?.155:.14, v={w:k,h:k*one.h*(1-band)/one.w}; t.sizes.wide=[v]; t.sizes.tall=[v]; const named=(spec.name||'').trim().toLowerCase()!==(spec.headline||'').trim().toLowerCase(); NAV.wide=named?84:46; NAV.tall=one.film?Math.round(k*one.h/one.w*.09):named?56:24; if(!named) spec.name=''; }
  const LOW=one&&one.film&&F==='tall'&&!crew.length?.15:0;
  const both=(f,wide,tall)=>{ if(one){ const r=f(F,F==='wide'?wide():tall()); return [r,r]; } const w=f('wide',wide()); return [w,w&&f('tall',tall())]; };
  const round=(v,n=2)=>+v.toFixed(n), pc=v=>round(v*100,1)+'%', base=(s,L)=>(L+s.A-s.D)/2, bell=(v,mid,w)=>Math.max(-1,1-Math.abs(v-mid)/w);
  let smoothTop=false, topY=lum(t.paper), topTone=t.paper; { const r=[]; for(let y=0;y<Math.max(2,Math.round(t.GH*.05));y++) for(let x=0;x<t.GW;x++) r.push(t.OK[y*t.GW+x]); const m=[0,1,2].map(k=>t.mean(r.map(a=>a[k]))), d=Math.sqrt(t.mean(r.map(a=>(a[0]-m[0])**2+(a[1]-m[1])**2+(a[2]-m[2])**2))); if(d<.045&&t.over(2,0,0,1,.07)<.035){ smoothTop=true; topTone=t.lch(m[0],Math.hypot(m[1],m[2]),Math.atan2(m[2],m[1])); topY=lum(topTone); } }
  const lie=(s,fs,x,y,p,v,Yc,groundY,align,wideBox)=>{ let n=0,cov=0,low=0,busy=0,out=0,light=0,on=0,lowOn=0,a1=0,a2=0; const got=new Float32Array(s.letters.length), all=new Float32Array(s.letters.length);
    for(let k=0;k<s.pts.length;k+=2){ const a=s.pts[k], shift=align==='center'?(wideBox-s.w[a[3]]*fs)/2:align==='right'?wideBox-s.w[a[3]]*fs:0, X=x+shift+a[0]*fs, Y=y+a[1]*fs; n++; all[a[2]]++; if(X<2||X>v.w-2||Y<0||Y>v.h){ out++; continue; }
      const i=p&&X>=p.L&&X<p.L+p.W&&Y>=p.T&&Y<p.T+p.H?t.cell(p,X,Y):-1; if(i<0){ if(ratio(Yc,groundY)<3.4) low++; light+=groundY; continue; }
      if(t.Mask[i]>.5){ cov++; got[a[2]]++; continue; } const bad=ratio(Yc,t.Y[i])<3.4, l=t.OK[i][0]; on++; a1+=l; a2+=l*l; if(bad){ low++; lowOn++; } light+=t.Y[i]; busy+=t.Busy[i]; }
    let hid=0, lost=0; all.forEach((m,k)=>{ if(m<1) return; const q=got[k]/m; if(q>.42) hid+=q>.72?1:.4; lost+=clamp((q-.1)/.5,0,1); }); hid+=.35*Math.max(0,lost-1.2);
    return {cov:cov/n,low:low/n,busy:busy/Math.max(1,n-cov),out:out/n,hid,lost,shade:light/Math.max(1,n-cov),lowOn:lowOn/Math.max(1,on),on:on/n,spread:on>4?Math.sqrt(Math.max(0,a2/on-(a1/on)**2)):0}; };
  const small=(x,y,w,h,p,Yc,groundY)=>{ let n=0,bad=0,cov=0,busy=0; for(let j=0;j<7;j++) for(let k=0;k<14;k++){ const X=x+w*(k+.5)/14, Y=y+h*(j+.5)/7, i=p&&X>=p.L&&X<p.L+p.W&&Y>=p.T&&Y<p.T+p.H?t.cell(p,X,Y):-1; n++; if(i<0){ if(ratio(Yc,groundY)<4.5) bad++; continue; } if(ratio(Yc,t.Y[i])<4.5) bad++; if(t.Mask[i]>.5) cov++; busy+=t.Busy[i]; } return {bad:bad/n,cov:cov/n,busy:busy/n}; };
  const seen=(g,v)=>{ const p=t.place(v,g); return t.inside(p,v)-(!sub.top&&p.y+sub.y0*p.h<p.T-2?.5:0); };
  const seed=spec.seed||0, sans=(()=>{ const x=t.cx, S=200; x.canvas.width=x.canvas.height=300; t.setHead(S); x.fillStyle='#000'; x.fillText('I',60,230); const d=x.getImageData(0,0,300,300).data, row=y=>{ let n=0; for(let i=0;i<300;i++) if(d[(y*300+i)*4+3]>128) n++; return n; }, up=S*.7; return row(Math.round(228))<=row(Math.round(230-up/2))*1.25; })(), loudCaps=sans&&+t.faces.head.weight>=600;
  const texts=(max,kind,caps)=>kind==='word'?t.splits(spec.word,1,caps):t.splits(spec.headline,max,caps);
  const tone=(ink,r)=>ink==='white'&&r.shade<.24?.3:ink==='ink'&&r.shade>.5?.1:0;
  const extra=s=>(s.lines.length>2?-.35*(s.lines.length-2):0)-.5*Math.max(0,.45-Math.min(...s.w)/s.wide);
  const goes=(fmt,tops,zs,least)=>{ const v=t.sizes[fmt][0], l=[]; for(const top of tops) for(const z of zs) for(const ox of [0,.17,.33,.5,.67,.83,1]) for(const oy of [0,.25,.5,.75,1]){ if(top&&!smoothTop) continue; const g={top,z,ox,oy}, p=t.place(v,g); if(p.w<=p.W+1&&ox!==.5) continue; if(p.h<=p.H+1&&oy!==.5) continue; const s=sub?seen(g,v):1; if(s<least) continue; l.push([g,p,s]); } return l; };
  const behind=(fmt,shapes)=>{ const vs=t.sizes[fmt], v=vs[0], e=EDGE[fmt]*v.w, best=[], tall=fmt==='tall', ways=goes(fmt,tall?[0,.1,.18,.26,.34]:[0],[1,1.1,1.22,1.36],tall?.6:.8);
    for(const s of shapes) for(const f of [1,.9,.78,.66]){ const fs=Math.min(f*(v.w-2*e)/s.wide,(tall?.46:.56)*v.h/s.high); if(f<1&&fs*s.wide<f*(v.w-2*e)*.98) continue; for(const align of f===1?['left']:['left','center']) for(const [g,p,vis] of ways) for(let y=NAV[fmt]+s.up*fs+4;y<v.h*(tall?.7:.76);y+=v.h*.024){
      const head=p.y+sub.y0*p.h, last=y+(s.lines.length-1)*s.lead*fs; if(head>last||last>p.y+sub.y1*p.h) continue;
      for(const [ink,Yc] of inks){ const r=lie(s,fs,e,y,p,v,Yc,topY,align,v.w-2*e); if(r.cov<.03||r.cov>.34||r.low>.14||r.out>.01||r.hid>.9||r.busy>.12||r.spread>.15) continue;
        best.push({score:2.1*Math.min(1,s.high*fs/((tall?.28:.4)*v.h))+1.1*Math.min(1,fs*s.wide/(v.w-2*e))+1.2*bell(r.cov,.13,.17)-1.5*r.hid-7*Math.max(0,r.low-.02)-6*Math.max(0,r.busy-.02)-7*Math.max(0,r.spread-.06)+tone(ink,r)+1.8*(vis-.8)-.5*(g.z-1)-.8*(g.top||0)+extra(s),s,fs,g,y,ink,align,r}); } } }
    best.sort((a,b)=>b.score-a.score); let top=null; for(const b of best.slice(0,40)){ const p0=t.place(v,b.g), vp=(b.y-p0.y)/p0.h; let all=b.score; for(const w of vs.slice(1)){ const p=t.place(w,b.g), fs=b.fs*w.w/v.w, y=p.y+vp*p.h, ee=EDGE[fmt]*w.w, r=lie(b.s,fs,ee,y,p,w,b.ink==='white'?Yw:Yk,topY,b.align,w.w-2*ee); all+=.35*(1.2*bell(r.cov,.13,.17)-1.5*r.hid-5*Math.max(0,r.low-.03)-(r.out>.01?2:0)-(y-b.s.up*fs<NAV[fmt]*.8?1.5:0)); } if(!top||all>top.all) top={...b,all,vp}; }
    return top; };
  const calm=(fmt,shapes)=>{ const v=t.sizes[fmt][0], e=EDGE[fmt]*v.w, best=[], tall=fmt==='tall', ways=goes(fmt,tall?[0,.12,.22,.3,.38]:[0],[1,1.12,1.28],tall?.55:.75);
    for(const s of shapes) for(const size of tall?[.2,.17,.145,.125,.108,.094,.08]:[.33,.29,.25,.215,.185,.16,.138,.118]){ const fs=size*v.h, wide=s.wide*fs; if(wide>v.w-2*e) continue; const hh=s.high*fs;
      for(const [g,p,vis] of ways) for(const side of ['left','right']) for(const at of [0,.5,1]){ if(side==='right'&&(tall||wide>.6*v.w)) continue; const x=side==='left'?e:v.w-e-wide, y0=NAV[fmt]+(tall?6:10), room=v.h*(1-LOW)-y0-e*(tall?1.4:.7)-hh; if(room<0) continue; const y=y0+room*at;
        for(const [ink,Yc] of inks){ const r=lie(s,fs,x,y+s.up*fs,p,v,Yc,topY,'left',wide); if(r.cov>.012||r.low>.08||r.busy>.1||r.spread>.14) continue;
          best.push({score:2.3*Math.min(1,s.high*fs/((tall?.26:.4)*v.h))+1.1*Math.min(1,wide/(v.w*(tall?.9:.55)))-7*Math.max(0,r.busy-.015)-8*Math.max(0,r.spread-.05)-8*r.low+tone(ink,r)+1.6*(vis-.8)-.5*(g.z-1)-.8*(g.top||0)+(side==='left'?.12:0)+(at===.5?-.15:0)+extra(s),s,fs,g,side,at,y,x,ink,r,align:'left'}); } } }
    best.sort((a,b)=>b.score-a.score); return best[0]||null; };
  const free=(fmt,shapes)=>{ const v=t.sizes[fmt][0], e=EDGE[fmt]*v.w, best=[], tall=fmt==='tall', sw=(sub.x1-sub.x0)*ar, sh=sub.y1-sub.y0; if(sub.top||(sub.left&&sub.right)) return null;
    for(const hs of tall?[.5,.6,.7,.8]:[.75,.85,.95,1.05]) for(const deep of sub.low?[0]:[.1,.16,.22]) for(const cx of tall?[.5,.58]:[.5,.6,.68,.38]){ const H=hs*v.h, k=H/sh, W=sw*k; if(W>v.w*(tall?1.16:.86)) continue; let left=cx*v.w-W/2; if(sub.right) left=v.w-W; if(sub.left) left=0; if((left<-W*.09||left+W>v.w+W*.09)&&!sub.left&&!sub.right) continue; const y0=v.h-H*(1-deep), p={x:left-sub.x0*ar*k,y:y0-sub.y0*k,w:ar*k,h:k,T:0,L:0,W:v.w,H:v.h}; if(y0<NAV[fmt]*.7) continue;
      for(const s of shapes) for(const f of [1,.88,.74]){ const fs=Math.min(f*(v.w-2*e)/s.wide,(tall?.5:.66)*v.h/s.high); for(const align of f===1?['left']:['left','center']) for(let y=NAV[fmt]+s.up*fs+4;y<v.h*.84;y+=v.h*.03){ const r=lie(s,fs,e,y,p,v,1,0,align,v.w-2*e); if(r.cov<.05||r.cov>.38||r.hid>1.5||r.out>.005) continue; const last=y+(s.lines.length-1)*s.lead*fs; if(y0>last) continue;
        best.push({score:2*Math.min(1,s.high*fs/((tall?.3:.46)*v.h))+1.1*Math.min(1,fs*s.wide/(v.w-2*e))+1.1*bell(r.cov,.17,.2)-1.5*r.hid+.9*hs/(tall?.8:1.05)-.8*deep-(tall?3:1.2)*Math.max(0,(y-s.up*fs-NAV[fmt])/v.h-.06)+extra(s),s,fs,y,align,r,hs,deep,p}); } } }
    best.sort((a,b)=>b.score-a.score); return best[0]||null; };
  const frame=(fmt,shapes)=>{ const v=t.sizes[fmt][0], e=EDGE[fmt]*v.w, best=[], tall=fmt==='tall', out=solid;
    for(const z of tall?[1,1.3,1.6,2,2.4]:[1,1.12,1.25]) for(const ox of [0,.17,.33,.5,.67,.83,1]) for(const vc of [1,.94,.88,.8,.72,.64]) for(const vb of [0,.04,.08,.12,.16,.2,.25,.3,.36,.42]){ if(z===1&&ox!==.5) continue; const w=v.w*z, h=w/ar, x=(v.w-w)*ox, y=v.h-vc*h, edge=y+vb*h; if(edge<v.h*(tall?.3:.3)||edge>v.h*(tall?.6:.62)) continue; let rise=0, vis=1; if(sub){ const head=Math.max(y+sub.y0*h,out?-1e9:edge); rise=out?(edge-head)/v.h:0; if(out&&head<NAV[fmt]*.8) continue; if(!out&&y+sub.y0*h<edge-4) continue; vis=clamp(Math.min(x+sub.x1*w,v.w)-Math.max(x+sub.x0*w,0),0,1e9)/((sub.x1-sub.x0)*w)*clamp(Math.min(y+sub.y1*h,v.h)-head,0,1e9)/((sub.y1-sub.y0)*h); if(vis<(tall?.55:.65)) continue; }
      for(const s of shapes) for(const f of [1,.86,.7]){ const fs=Math.min(f*(v.w-2*e)/s.wide,(edge-NAV[fmt]-8)/(s.high+.1)); if(fs*s.wide<.42*(v.w-2*e)) continue; for(const lift of out&&rise>.02?[0,.35,.7,1]:[0]){ const yb=edge-lift*rise*v.h-(s.dn+.1)*fs-(s.lines.length-1)*s.lead*fs; if(yb-s.up*fs<NAV[fmt]) continue; const r=out&&rise>0?lie(s,fs,e,yb,{x,y,w,h,L:0,T:0,W:v.w,H:v.h},v,1,0,'left',v.w-2*e):{cov:0,hid:0}; if(r.cov>.3||r.hid>1.2) continue;
        const fill=(yb-s.up*fs-NAV[fmt])/v.h; best.push({score:2*Math.min(1,s.high*fs/((tall?.26:.36)*v.h))+Math.min(1,fs*s.wide/(v.w-2*e))+(out?1.2*bell(rise,.13,.12):-.3)-1.5*r.hid+(vis-.8)-1.6*Math.max(0,fill-.06)-.25*lift-.3*(z-1)+extra(s),s,fs,z,ox,vc,vb,edge,yb,rise,r,align:'left',up:(edge-yb-(s.lines.length-1)*s.lead*fs)/fs,rows:h}); } } }
    best.sort((a,b)=>b.score-a.score); return best[0]||null; };
  const beside=shapes=>{ const v=t.sizes.wide[0], e=EDGE.wide*v.w, best=[]; if(ar>1.7) return null;
    for(const L of [.36,.42,.48,.54,.6]) for(const ox of [0,.25,.5,.75,1]) for(const oy of [0,.25,.5,.75,1]){ const g={top:0,left:L,z:1,ox,oy}, p=t.place(v,g); if(p.w<=p.W+1&&ox!==.5) continue; if(p.h<=p.H+1&&oy!==.5) continue; const vis=sub?t.inside(p,v)-(!sub.top&&p.y+sub.y0*p.h<4?.5:0):.9; if(vis<.7) continue;
      for(const s of shapes) for(const size of [.36,.32,.28,.245,.215,.19,.165]){ const fs=size*v.h, wide=s.wide*fs, hh=s.high*fs, room=v.h-NAV.wide-10-e*.7-hh, into=(e+wide-L*v.w)/wide; if(room<0||e+wide>v.w-e||into>.5) continue; if((into<=0&&into>-.03)||(into>0&&into<.15)) continue;
        for(const at of [0,.5,1]) for(const [ink,Yc] of inks){ const y=NAV.wide+10+room*at, ground=ink==='white'?lum(t.night):lum(t.paper), r=lie(s,fs,e,y+s.up*fs,p,v,Yc,ground,'left',wide); if(r.cov>(solid?.26:.004)||r.hid>1.2||(into>0&&(r.busy>.1||r.lowOn>.06||r.spread>.13||(ink==='ink'&&r.on>.02&&r.shade<.2)))) continue;
          best.push({score:2.2*Math.min(1,hh/(.5*v.h))+1.1*Math.min(1,wide/(v.w*.62))+(into>.06?.55:0)+(r.cov>.02?.35:0)-1.5*r.hid-(into>0?7*Math.max(0,r.busy-.02)+7*Math.max(0,r.spread-.05)+5*r.lowOn:0)+1.4*(vis-.8)-(at===.5?.1:0)+extra(s)+(ar<1?.5:0)-(L<.4?.15:0),s,fs,g,L,at,y,ink,r,into,align:'left'}); } } }
    best.sort((a,b)=>b.score-a.score); return best[0]||null; };
  const esc=s=>String(s==null?'':s).replace(/&/g,'&amp;').replace(/</g,'&lt;');
  const breaks=(a,b)=>{ const words=a.text.split(' '), at=s=>{ const r=new Set(); let n=0; s.lines.slice(0,-1).forEach(l=>{ n+=l.split(' ').length; r.add(n); }); return r; }, A=at(a), B=b&&b.text===a.text?at(b):new Set(); return words.map((w,i)=>esc(w)+(i+1<words.length?(A.has(i+1)&&B.has(i+1)?'<br>':A.has(i+1)?' <br class=""wide-only"">':B.has(i+1)?' <br class=""tall"">':' '):'')).join(''); };
  const inkOf=k=>k==='white'?c.colours.white:c.colours.ink, V=t.sizes.wide[0], U=t.sizes.tall[0];
  const size=(s,fs,v,low)=>`font-size: ${low?`min(${round(fs/v.w*100,2)}cqw, ${round(fs/v.h*108,1)}cqh)`:round(fs/v.w*100,2)+'cqw'}; line-height: ${s.lead}; margin-left: ${round(-s.lsb,3)}em;`;
  const across=b=>b.align==='center'?'left: 0; right: 0; margin-left: 0; text-align: center;':'left: var(--edge); right: auto; text-align: left;';
  const glued=(g,s,vp)=>{ const T=(g.top||0)*100, H=100-T; return `top: calc(${round(T+H*g.oy,1)}cqh + max(${round(100/ar*g.z,2)}cqw, ${round(H*g.z,2)}cqh) * ${round(vp-g.oy,4)} - ${round(base(s,s.lead),3)}em);`; };
  const layer=g=>`top: ${round((g.top||0)*100,1)}cqh; height: ${round(100-(g.top||0)*100,1)}cqh; object-position: ${pc(g.ox)} ${pc(g.oy)};${g.z>1?` transform: scale(${g.z}); transform-origin: ${pc(g.ox)} ${pc(g.oy)};`:' transform: none;'}`;
  const links=spec.links||[], run=x=>x.length*9.4, long=(s,px,w)=>{ const x=t.cx, f=t.faces.text; x.save(); x.font=`${w} ${px}px ""${f.family}""`; try{ x.letterSpacing='0px'; if(f.stretch) x.fontStretch=f.stretch; }catch(e){} const n=x.measureText(String(s)).width; x.restore(); return n; };
  const head=(()=>{ const a=long(spec.name||'',16,700), b=links.length?long(links[links.length-1],16,400)+38:0; return (a>318?`  .bar .name { font-size: ${round(318/a,2)}rem; }\n`:'')+(b&&a+b>320?'  .bar nav { display: none; }\n':''); })();
  const bar=(p,v,fmt,groundY,only)=>{ const e=EDGE[fmt]*v.w, wide=fmt==='tall'?run(links[links.length-1]||''):links.reduce((a,l)=>a+run(l)+29,-29), pick=(x,w)=>inks.map(([k,Y])=>({k,...small(x,20,Math.max(30,w),28,p,Y,groundY)})).sort((a,b)=>a.bad-b.bad)[0], ind=fmt==='tall'?'  ':'';
    const N=only==='nav'?null:pick(e,run(spec.name||'')*1.1), M=wide>0?pick(v.w-e-wide,wide):null, boxed=[N,M].some(r=>r&&r.bad>.07);
    const css=(sel,r,side)=>{ const nav=sel.endsWith('nav'), last=x=>nav?`${ind}.bar nav a:last-child { margin-right: ${x}; }\n`:''; return boxed?`${ind}${sel} { padding-inline: ${nav?0:'.9rem'}; margin-${side}: ${nav?0:'-.9rem'}; border-radius: var(--radius); background: var(--ground); color: var(--ink); }\n${last(0)}`:`${ind}${sel} { color: ${inkOf(r.k)};${fmt==='tall'?` margin-${side}: 0; padding-inline: 0; background: none;`:''} }\n${fmt==='tall'?last('-.9rem'):''}`; };
    return (N?css('.bar .name',N,'left'):'')+(M?css('.bar nav',M,'right'):''); };
  const pic=(cls,src,alt)=>`    <img class=""${cls}"" src=""${esc(src)}"" alt=""${esc(alt)}"" width=""${spec.picture.w}"" height=""${spec.picture.h}"">\n`;
  const corner=['.6rem','0','99px','.35rem'][seed%4];
  const plain=x=>/^[\w .-]+$/.test(x)?x:'', face=f=>`""${f.family}"", ${f.kind||'sans-serif'}`;
  const type=(()=>{ const S=100; t.setHead(S); const w=t.cx.measureText('Prices and opening hours in Tampere').width/S/35, m=t.cx.measureText('Hxg'), up=t.cx.measureText('H').actualBoundingBoxAscent/S, dn=t.cx.measureText('g').actualBoundingBoxDescent/S, big=clamp(1.72/w,2.5,5.1); return {w,big,lead:round(clamp(up+dn+.12,.98,1.12)),h3:w<.45?'calc(var(--t) * 2.25)':'var(--l)',h2:w<.45?'calc(var(--t) * 3.375)':w>.62?'calc(var(--t) * 2.25)':'clamp(var(--t) * 2.25, .7rem + 5.16vw, var(--t) * 3.375)'}; })();
  const mid=[.38,.34,.42,.5][seed%4];
  const vars=(g,dark)=>`:root {
  --ground: ${g.ground}; --ink: ${g.ink}; --accent: ${g.accent}; --on-accent: ${g['on-accent']};
  --raised: ${dark?'color-mix(in oklch, var(--ground), #fff 7%)':'color-mix(in oklch, var(--ground), #fff 65%)'}; --soft: color-mix(in oklch, var(--ink) 74%, var(--ground)); --line: color-mix(in oklch, var(--ink) 20%, transparent); --mark: ${g.mark}; --dark: ${c.colours.ink}; --field: var(--raised); --field-ink: var(--ink);
  --radius: ${corner}; --edge: clamp(1.25rem, 4.4vw, 6rem); --gap: clamp(1.5rem, 4vw, 5rem); --rest: clamp(5rem, 11vw, 11rem); --mid: calc((100% - var(--gap)) * ${mid} + var(--gap));
  --columns: minmax(0, ${mid}fr) minmax(0, ${round(1-mid)}fr); --turned: minmax(0, ${round(1-mid)}fr) minmax(0, ${mid}fr);
  --t: clamp(1rem, .875rem + .42vw, 1.125rem); --s: calc(var(--t) / 1.2); --l: calc(var(--t) * 1.5);
  --text: ${t.faces.text.weight} var(--t)/1.6 ${face(t.faces.text)}; --head: ${t.faces.head.weight} 1em/1 ${face(t.faces.head)}; --track: ${t.faces.head.track||0}em; --lead: ${type.lead};
  --h2: ${type.h2}; --h3: ${type.h3}; --h2-end: clamp(var(--h2), ${round(33/(11*type.w),2)}vw, var(--t) * 5.0625);
  --out: cubic-bezier(.22, 1, .36, 1); --move: cubic-bezier(.77, 0, .18, 1);
}`;
  const sheet=(o,css,inner,facts,word,caps)=>{ const g={ground:c.colours.paper,ink:c.colours.ink,accent:c.colours.accent,'on-accent':c.colours.onAccent,...o}, dark=!!o.ground, block=facts==='block', loud=facts==='loud'; g.mark=ratio(lum(t.accent),dark?lum(t.night):lum(t.paper))>=3?'var(--accent)':'var(--ink)'; if(one) return cover({vars:vars(g,dark),dark},css,inner,facts,word,caps); const own=vars(g,dark), day=dark?vars({...g,ground:c.colours.paper,ink:c.colours.ink,mark:ratio(lum(t.accent),lum(t.paper))>=3?'var(--accent)':'var(--ink)'},false):own, night=dark?`.opening { ${own.split('\n')[1].trim().replace(/ --accent:.*$/,'')} ${own.split('\n')[2].trim().replace(/ --dark: [^;]+;/,'')} background: var(--ground); color: var(--ink); }\n`:''; return {vars:day,css:night+`.opening { display: grid; grid-template-rows: 1fr auto; height: 100svh; min-height: 34rem; }
.scene { position: relative; min-height: 0; overflow: clip; container-type: size; }
.scene > * { position: absolute; max-width: none; }
.scene h1 { white-space: nowrap; text-wrap: nowrap;${t.faces.head.stretch?` font-stretch: ${t.faces.head.stretch};`:''}${caps?' text-transform: uppercase;':''} }
.scene > .front { pointer-events: none; }
.bar { inset: 0 0 auto; z-index: 3; display: flex; justify-content: space-between; align-items: center; gap: 1.5rem; padding: .8rem var(--edge); }
.bar a { display: inline-flex; align-items: center; min-height: 2.75rem; color: inherit; text-decoration: none; white-space: nowrap; }
.bar .name { font-weight: 700; }
.bar nav { display: flex; }
.bar nav a { padding-inline: .9rem; }
.bar nav a:last-child { margin-right: -.9rem; }
@media (hover: hover) { .bar nav a:hover { text-decoration: underline; } }
${block?`.facts { display: grid; grid-template-columns: 1fr minmax(18rem, 34%); }
.facts p { align-self: center; max-width: 52ch; padding: 1.4rem 2rem 1.4rem var(--edge); line-height: 1.45; }
.facts .button { justify-content: flex-start; text-align: left; min-height: 6rem; padding: 0 var(--edge) 0 2rem; border-radius: 0; font-size: var(--l); }
`:`.facts { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: .9rem 2rem; padding: 1.4rem var(--edge);${loud?' background: var(--accent); color: var(--on-accent);':''} }
.facts p { max-width: 52ch; line-height: 1.45; }
${loud?'.facts .button { background: var(--on-accent); color: var(--accent); }\n@media (hover: hover) { .facts .button:hover { box-shadow: 0 0 0 .25rem color-mix(in oklch, var(--on-accent) 36%, transparent); } }\n':''}`}.tall { display: none; }
${css}@media (max-aspect-ratio: 4/5) {
  .tall { display: inline; } .wide-only { display: none; }
  .bar nav a:not(:last-child) { display: none; }
${head}${block?`  .facts { grid-template-columns: 1fr; }
  .facts p { padding: 1.1rem var(--edge); }
  .facts .button { min-height: 3.75rem; padding: 0 var(--edge); font-size: var(--l); }
`:`  .facts { padding-block: 1.1rem 1.25rem; }
`}}
${OPENS}`,html:`<header class=""opening"" id=""top"">
  <div class=""scene"">
${inner}    <div class=""bar""><a class=""name"" href=""#top"">${esc(spec.name)}</a><nav>${(spec.links||[]).map(l=>`<a href=""#${slug(l)}"">${esc(l)}</a>`).join('')}</nav></div>
  </div>
${word||spec.line||spec.button?`  <div class=""facts"">${word||spec.line?`<p>${word?`<strong>${esc(spec.headline)}</strong>${spec.line?'<br>':''}`:''}${esc(spec.line)}</p>`:''}${spec.button?`<a class=""button"" href=""#${slug((spec.links||[]).find(l=>/contact|book|order|yhteys|varaa|tilaa/i.test(l))||'contact')}"">${esc(spec.button)}</a>`:''}</div>
`:''}${PLAYS}</header>
`}; };
  const cover=(g,css,inner,facts,word,caps)=>{ const loud=facts!=='strip'||seed%2===1, dark=lum(t.white)>.5&&g.dark; return {vars:g.vars.replace(/--edge: [^;]+;/,`--edge: ${round(EDGE[F]*100,1)}cqw; --title: ${Math.round(clamp(type.big*14.4,38,72))}px;`),css:`.cover { display: grid; grid-template: minmax(0, 1fr) auto / minmax(0, 1fr); gap: 0; padding: 0; container-type: inline-size; }
.scene { position: relative; min-height: 0; overflow: clip; container-type: size; }
.scene > * { position: absolute; max-width: none; }
.cover h1 { max-width: none; margin: 0; font: var(--head); letter-spacing: var(--track); font-stretch: var(--stretch, 100%); white-space: nowrap; text-wrap: nowrap;${caps?' text-transform: uppercase;':''} }
.bar { inset: 0 0 auto; z-index: 3; padding: ${F==='wide'?'2.2cqw':'3.4cqw'} var(--edge); }
.bar .name { font-weight: 600; font-size: ${F==='wide'?1.7:3.1}cqw; line-height: 1.2; }
.cover .facts { display: grid; grid-template-columns: ${crew.length+(word?1:0)>1?`repeat(${crew.length+(word?1:0)}, auto)`:'1fr'}; justify-content: space-between; align-items: start; gap: 0 3cqw; padding: ${F==='wide'?'2.1cqw':'4cqw'} var(--edge) ${F==='wide'?'2.4cqw':'4.6cqw'}; font-size: ${one.film&&F==='tall'?3.9:one.slide?1.9:F==='wide'?2.1:crew.length+(word?1:0)<3?3.7:crew.length+(word?1:0)<4?3.1:2.75}cqw; font-weight: ${one.slide?400:600}; line-height: 1.3;${loud?' background: var(--accent); color: var(--on-accent);':' background: var(--ground);'} }
.facts p { margin: 0; max-width: ${crew.length>1?'15em':'44em'}; text-wrap: balance; }
${css.replace(/@media \(max-aspect-ratio: 4\/5\) \{[\s\S]*?\n\}\n/g,'')}`,html:`<section class=""${one.slide?'slide':'sheet'} cover"">
  <div class=""scene"">
${inner}${spec.name?`    <div class=""bar""><span class=""name"">${esc(spec.name)}</span></div>\n`:''}  </div>
  <div class=""facts"">${word?`<p>${esc(spec.headline)}</p>`:''}${crew.map(x=>`<p>${esc(x)}</p>`).join('')}</div>
</section>
`}; };
  const slug=x=>x.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase().replace(/[^\p{L}\p{N}]+/gu,'-').replace(/^-|-$/g,'');
  const facts=n=>['strip','block','loud'][(n+seed)%3];
  const grown=g=>g.top?`  .scene { background: ${hex(topTone)}; }\n  .scene .picture { mask-image: linear-gradient(transparent, #000 16%); }\n`:'';
  const lay=(family,name,score,code,note)=>list.push({family,name,score,vars:code.vars,css:code.css,html:code.html,note:JSON.stringify(note)});
  const grounds=[{n:'on paper',o:{}, on:t.ink},{n:'on the loud colour',o:{},loud:1,on:t.onAccent},{n:'in the dark',o:{ground:c.colours.night,ink:c.colours.white},on:t.white}], turnBy=(l,k)=>l.map((x,i)=>l[(i+k)%l.length]);
  const sheets=async()=>{
    const px=one.px||1, unit=one.unit||'px', W=one.w*px, H=one.h*px, P=clamp(spec.pages||1,1,6), many=W/H>1.15?3:W>1000?3:W>600?2:1, rim=W<600?.075:.062, made=[], groups=spec.groups, least=W<600?.0205:W>1000?.0125:.0158;
    const chilli='<svg viewBox=""0 0 24 24"" aria-hidden=""true""><path d=""M17.2 5.6c.2-1.6 1.2-2.7 2.8-3.1l.5 1.5c-.9.3-1.4.8-1.6 1.7 1.7.6 2.6 2 2.6 4C21.500 16 13 21.600 2.500 21.500c7-2 10.300-6 10.800-11.500.2-2.600 1.600-4.300 3.900-4.400z"" fill=""currentColor""/></svg>';
    const key=new Map(); let hot=0; groups.forEach(g=>g.items.forEach(i=>{ hot=Math.max(hot,i.hot||0); (i.marks||[]).forEach(m=>key.set(m[0],m[1])); }));
    const item=i=>`<div class=""item""><b>${esc(i.name)}${i.hot?` <span class=""hot"" role=""img"" aria-label=""${i.hot} of 3"">${chilli.repeat(i.hot)}</span>`:''}${(i.marks||[]).map(m=>` <abbr title=""${esc(m[1])}"">${esc(m[0])}</abbr>`).join('')}</b>${i.price?`<span class=""price"">${esc(i.price)}</span>`:''}${i.note?`<p>${esc(i.note)}</p>`:''}</div>`;
    const group=(g,from,to)=>`<section class=""group"">${from===0&&g.title?`<h2>${esc(g.title)}</h2>`:''}${g.items.slice(from,to).map(item).join('')}</section>`;
    const legend=[hot?`<span><span class=""hot"">${chilli}</span> mild</span><span><span class=""hot"">${chilli.repeat(Math.max(2,hot))}</span> ${hot>2?'very hot':'hot'}</span>`:'',...[...key].map(([k,v])=>`<span><abbr>${esc(k)}</abbr> ${esc(v)}</span>`)].join('');
    const look=(extra='')=>`:root { --w: ${one.w}${unit}; --h: ${one.h}${unit}; --rim: calc(var(--w) * ${rim}); }
.list { display: grid; grid-template: auto minmax(0, 1fr) auto / minmax(0, 1fr); padding: var(--rim) var(--rim) calc(var(--rim) * .8); font: var(--text); font-size: calc(var(--w) * .0165); line-height: 1.3; }
.list h1, .list h2 { max-width: none; margin: 0; font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); }
.list h1 { white-space: nowrap; }
.list h1 + p { margin-top: calc(var(--rim) * .55); font-size: calc(var(--w) * .021); line-height: 1.3; }
.list .cols { grid-row: 2; display: grid; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); gap: 0 var(--rim); min-height: 0; font-size: calc(var(--w) * var(--size)); }
.list > :is(h1, .cover) + .cols, .list > h1:has(+ .cols) + .cols { margin-top: calc(var(--rim) * 1.05); }
.list .col { display: grid; align-content: start; gap: calc(1.75em * var(--air)); }
.list h2 { font-size: 1.9em; line-height: 1; }
.item { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 0 1.2em; margin-top: calc(.62em * var(--air)); }
.group > h2 + .item { margin-top: .7em; }
.group:not(:has(h2)) > .item:first-child { margin-top: 0; }
.item b { font-weight: 600; text-wrap: balance; }
.item .price { font-weight: 600; font-variant-numeric: tabular-nums; }
.item p { grid-column: 1; max-width: 30em; margin: .1em 0 0; font-size: .8em; line-height: 1.35; color: var(--soft); text-wrap: pretty; }
.list abbr { font-size: .72em; font-weight: 600; text-decoration: none; color: var(--mark); }
.hot { white-space: nowrap; color: var(--mark); }
.hot svg { width: .95em; height: .95em; margin-right: -.16em; vertical-align: -.1em; }
.foot { grid-row: 3; display: flex; margin-top: calc(var(--rim) * .7); flex-wrap: wrap; justify-content: space-between; gap: .3em 2.4em; font-size: calc(var(--w) * .0142); }
.foot .key { display: flex; flex-wrap: wrap; gap: .3em 1.5em; }
.turn { --ground: ${hex(t.accent)}; --ink: ${hex(t.onAccent)}; --mark: ${hex(t.onAccent)}; --soft: color-mix(in oklch, var(--ink) 82%, var(--ground)); background: var(--ground); color: var(--ink); }
${extra}`;
    const foot=n=>{ const who=n===P&&P>1&&spec.name?`<b>${esc(spec.name)}</b>`:'', f=n===P?crew.map(x=>`<span>${esc(x)}</span>`).join(''):''; const l=n===1||P===1?legend:''; return l||f||who?`<div class=""foot"">${l?`<div class=""key"">${l}</div>`:''}${f||who?`<div class=""key"">${who}${f}</div>`:''}</div>`:''; };
    const box=document.createElement('div'); box.style.cssText=`position:absolute;left:0;top:0;width:${W}px`; document.body.append(box);
    const frame=`*, ::before, ::after { box-sizing: border-box; margin: 0; } .sheet { position: relative; overflow: hidden; width: ${W}px; height: ${H}px; }`;
    try{ await Promise.all([600,700].map(w=>document.fonts.load(`${w} 20px ""${t.faces.text.family}""`))); }catch(e){}
    const solve=(name,family,score,vs,css,pages,cap,low)=>{ const st=document.createElement('style'); st.textContent=frame+vs+css; document.head.append(st);
      const shell=pages.map((p,i)=>`<section class=""sheet list ${p.cls||''}"">\n${p.before||''}${p.cols?`<div class=""cols"">@${i}@</div>\n`:''}${p.foot===false?'':foot(i+1)}</section>`);
      box.innerHTML=shell.map((s,i)=>s.replace(`@${i}@`,'<div class=""col""></div>'.repeat(pages[i].cols||0))).join('');
      const cols=[]; pages.forEach((p,i)=>{ if(!p.cols) return; const e=box.children[i].querySelector('.cols'); e.style.alignSelf='stretch'; const h=e.clientHeight; [...e.children].forEach(k=>cols.push({page:i,w:k.clientWidth,h})); });
      const probe=document.createElement('div'); probe.className='list '+(/words/.test(pages[pages.length-1].cls||'')?'words':''); probe.style.cssText='display:block;padding:0;position:absolute;visibility:hidden;'; box.append(probe);
      const widths=[...new Set(cols.map(k=>k.w))], sizeUp=(size,air)=>{ const r={}; for(const w of widths){ probe.style.width=w+'px'; probe.innerHTML=`<div class=""cols"" style=""display:block;--size:${size};--air:${air}""><div class=""col"">${groups.map(g=>group(g,0,g.items.length)).join('')}</div></div>`; const col=probe.querySelector('.col'); r[w]={gap:parseFloat(getComputedStyle(col).rowGap)||0,g:[...col.children].map(s=>{ const top=s.getBoundingClientRect().top; return [...s.querySelectorAll(':scope > .item')].map(i=>i.getBoundingClientRect().bottom-top); })}; } return r; };
      const fit=(m,f,whole,solid)=>{ let ci=0, y=0; const put=cols.map(()=>[]), used=cols.map(()=>0);
        for(let gi=0;gi<groups.length;gi++){ const n=groups[gi].items.length, keep=[ci,y,put.map(l=>l.slice()),used.slice()]; let from=0, start=null, moved=false;
          while(from<n){ if(ci>=cols.length) return null; const k=cols[ci]; if(start===null) start=k.page;
            if(whole&&k.page!==start){ if(moved||(keep[0]===cols.findIndex(q=>q.page===start)&&!keep[1])) return null; moved=true; ci=cols.findIndex(q=>q.page===start+1); if(ci<0) return null; keep[2].forEach((l,i)=>{ put[i]=l; used[i]=keep[3][i]; }); y=0; from=0; start=start+1; continue; }
            const ms=m[k.w], ends=ms.g[gi], s0=from?ends[from-1]:0, top=y?y+(from?0:ms.gap):0; let to=from; while(to<n&&top+ends[to]-s0<=k.h*f+.5) to++; if(to<n&&n-to<2) to=n-2;
            if(solid&&!from&&to<n){ if(!y) return null; ci++; y=0; continue; }
            if(to-from<Math.min(2,n-from)){ if(!y) return null; ci++; y=0; continue; }
            put[ci].push([gi,from,to]); y=top+ends[to-1]-s0; used[ci]=y/k.h; from=to; if(from<n){ ci++; y=0; } } }
        put.used=used; return put; };
      let whole=true, solid=false; const pack=(m,f)=>fit(m,f,whole,solid);
      let a=low||least, b=cap, done=null; if(!pack(sizeUp(a*1.12,1),1)) whole=false; if(pack(sizeUp(a,1),1)){ for(let i=0;i<9;i++){ const q=(a+b)/2; if(pack(sizeUp(q,1),1)) a=q; else b=q; } solid=true; if(a*.8>=(low||least)*.94&&pack(sizeUp(a*.8,1),1)){ let u=a*.8, o=a*1.02; for(let i=0;i<7;i++){ const q=(u+o)/2; if(pack(sizeUp(q,1),1)) u=q; else o=q; } a=u; } else solid=false;
        const size=Math.floor(a*10000)/10000; let lo=1, hi=1.9; for(let i=0;i<7;i++){ const q=(lo+hi)/2; if(pack(sizeUp(size,q),1)) lo=q; else hi=q; } const air=Math.floor(lo*100)/100, m=sizeUp(size,air); let f0=.3, f1=1; for(let i=0;i<8;i++){ const q=(f0+f1)/2; if(pack(m,q)) f1=q; else f0=q; }
        const put=pack(m,f1)||pack(m,1); if(put){ const each=[...new Set(cols.map(q=>q.page))].map(n=>Math.max(...cols.map((q,i)=>q.page===n?put.used[i]:0))), used=put.filter(l=>l.length).length/cols.length; let k=0; const html=shell.map((s,i)=>{ const n=pages[i].cols||0, mine=put.slice(k,k+n); k+=n; return s.replace(`@${i}@`,mine.map(l=>`\n<div class=""col"">${l.map(([g,from,to])=>'\n'+group(groups[g],from,to)).join('')}\n</div>`).join('')+'\n'); }).join('\n')+'\n';
          done={family,name,score:score-1.6*(1-used)-each.reduce((a,v)=>a+2.2*Math.max(0,.78-v),0)/each.length-(whole?0:.4)+Math.min(.4,(size/least-1)*.4),vars:vs,css:css.replace('--rim:',`--size: ${size}; --air: ${air}; --rim:`),html,note:JSON.stringify({size,air,f:round(f1),used:round(used),each:each.map(v=>round(v)),whole})}; } }
      st.remove(); box.innerHTML=''; if(done) made.push(done); };
    const own=(o)=>{ const g={ground:c.colours.paper,ink:c.colours.ink,accent:c.colours.accent,'on-accent':c.colours.onAccent,...o}, dark=!!o.dark; g.mark=o.loud?g.ink:ratio(lum(t.accent),dark?lum(t.night):lum(t.paper))>=4.2?'var(--accent)':'var(--ink)'; return vars(g,dark); };
    const skins=[{n:'on paper',v:own({})},{n:'on the loud colour',v:own({ground:c.colours.accent,ink:c.colours.onAccent,loud:1}),loud:1},{n:'in the dark',v:own({ground:c.colours.night,ink:c.colours.white,dark:1})}];
    const inner=W*(1-2*rim), title=(wide,high,max)=>{ let b=null; for(const s of t.splits(spec.headline,max)){ const fs=Math.min(wide/s.wide,high/s.high,W*.42), v=fs*fs*s.wide*s.high; if(!b||v>b.v) b={v,s,fs}; } return b; };
    const h1=(b,x='')=>`<h1${x}>${b.s.lines.map(esc).join('<br>')}</h1>\n`, h1css=(b,sel='.list h1')=>`${sel} { font-size: calc(var(--w) * ${round(b.fs/W,4)}); line-height: ${b.s.lead}; margin: calc(${round(b.s.up-(b.s.lead+b.s.A-b.s.D)/2,3)}em) 0 calc(${round(b.s.dn-(b.s.lead-b.s.A+b.s.D)/2,3)}em) ${round(-b.s.lsb,3)}em; }\n`;
    const low1='.low .cols { align-self: end; }\n', rest=(n,cls)=>Array.from({length:P-n},()=>({cols:many,cls}));
    const across=title(inner,H*(P>1?.34:.26),2), order=turnBy(skins,seed); order.slice(0,c.plain?3:1).forEach((k,i)=>solve('The name across the sheet, '+k.n,'across'+k.n,2.2-i*.1,k.v,look(h1css(across)+low1),[{cols:many,cls:'low',before:h1(across)},...rest(1,k.loud?'':seed%2?'turn':'')],.03));
    if(P>1||groups.reduce((a,g)=>a+g.items.length,0)<=16){ const k=order[c.plain?1:2], b=title(inner*.5,H*.07,1); solve('Every line set large, '+k.n,'words',2.1,k.v,look(h1css(b)+`.words .cols { font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); font-size: calc(var(--w) * var(--size)); }
.words .item { display: block; margin-top: calc(.3em * var(--air)); line-height: 1.02; }
.words .item b { font-weight: inherit; }
.words .item .price { margin-left: .5em; font: var(--text); font-size: .42em; font-weight: 600; line-height: 1; letter-spacing: 0; vertical-align: .85em; }
.words .item p, .words abbr { font: var(--text); letter-spacing: 0; }
.words .item p { max-width: none; font-size: .36em; line-height: 1.35; }
.words abbr { font-size: .34em; font-weight: 600; }
.words .hot svg { width: .5em; height: .5em; vertical-align: .1em; }
.words .group > h2 { margin-bottom: .3em; font: var(--text); font-size: .42em; font-weight: 600; letter-spacing: 0; color: var(--mark); }
.words .col { gap: calc(.8em * var(--air)); }
`),[{cols:1,cls:'words',before:h1(b)},...Array.from({length:P-1},()=>({cols:1,cls:'words'}))],W>1000?.05:.075,.026); }
    if(!c.plain){
      const again=async(h,line)=>{ const r=await openings({...spec,groups:null,edge:rim,format:{w:one.w,h:one.h*h},line,seed}); return r.list; }, put=l=>l.html.replace(/^<section class=""sheet cover"">/,'<div class=""cover"">').replace(/<\/section>\s*$/,'</div>\n'), noFacts='.cover .facts { display: none; }\n';
      for(const part of P>1?[.44,.54,.64]:[.3,.38,.46]) for(const l of (await again(part,'')).slice(0,2)) solve('The photograph above the list. '+l.name,'above'+l.family,2.6+.12*l.score/3,l.vars,look(l.css+noFacts+`.above { padding-top: 0; }\n.above > .cover { height: calc(var(--h) * ${part}); margin-inline: calc(var(--rim) * -1); }\n`),[{cols:many,cls:'above',before:put(l)},...rest(1,seed%2?'turn':'')],.028);
      if(P>1) for(const l of (await again(1,spec.line)).slice(0,1)) solve('A poster in front, the list on the back. '+l.name,'poster',2.7,l.vars,look(l.css+'.front-page { display: block; padding: 0; }\n.front-page > .cover { height: 100%; }\n'),[{cls:'front-page',before:put(l),foot:false},...rest(1,'')],.03);
      if(W>600){ const side=.4, b=title(W*(1-side-rim*1.7),H*.2,3), k=skins[seed%2?2:0], cx=sub?(sub.x0+sub.x1)/2:.5, pics=(cls)=>`<img class=""${cls}"" src=""${esc(spec.picture.src)}"" alt=""${esc(cls==='side'?spec.alt:'')}"" width=""${spec.picture.w}"" height=""${spec.picture.h}"">\n`, shown=side*W/(H*ar), ox=clamp((cx-shown/2)/Math.max(.001,1-shown),0,1);
        solve('The photograph down one side','side',2.4,k.v,look(h1css(b)+`.beside { padding-left: calc(var(--w) * ${round(side+rim*.7,3)}); }\n.list .side { position: absolute; inset: 0 auto 0 0; width: ${side*100}%; height: 100%; max-width: none; object-fit: cover; object-position: ${pc(ox)} 50%; }\n`+low1),[{cols:1,cls:'beside low',before:pics('side')+h1(b)},...rest(1,'')],.032); }
    }
    box.remove(); made.sort((a,b)=>b.score-a.score); const best=[]; for(const m of made) if(!best.some(q=>q.family===m.family)) best.push(m); return {about:{colours:c.colours},list:best.slice(0,6)};
  };
  if(spec.groups&&one) return await sheets();
  const biggest=(fmt,max,high,wide)=>{ const v=t.sizes[fmt][0], e=EDGE[fmt]*v.w; let best=null; for(const s of texts(max)){ const fs=Math.min(wide*(v.w-2*e)/s.wide,high*v.h/s.high), score=fs*fs*s.high*s.wide/(v.w*v.h)*.4+1.2*fs*s.up/v.h*3-.05*s.lines.length-.25*Math.max(0,.45-Math.min(...s.w)/s.wide); if(!best||score>best.score) best={score,s,fs}; } return best; };
  if(c.plain&&!spec.shot){ const caps=false, [w,m]=both((f)=>f==='wide'?biggest(f,3,.8,1):biggest(f,5,.74,1),()=>0,()=>0), [lw,lm]=both((f)=>f==='wide'?biggest(f,2,.44,.8):biggest(f,4,.46,1),()=>0,()=>0);
    for(const g of turnBy(grounds,seed)) lay('type'+g.n,'Letters fill the screen, '+g.n,3-(list.length*.1),sheet(g.o,`${g.loud?`.scene { background: var(--accent); color: var(--on-accent); }\n`:''}.scene { --sink: 20cqh; }
.scene h1 { ${size(w.s,w.fs,V,true)} left: var(--edge); bottom: ${round(EDGE.wide*.55*100,1)}cqw; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U,true)} bottom: ${round(EDGE.tall*1.2*100,1)}cqw; }
}
`,`    <h1>${breaks(w.s,m.s)}</h1>\n`,g.loud?'strip':'block'),{});
    for(const g of turnBy(grounds,seed+1).slice(0,2)) lay('foot'+g.n,'Headline at the foot, '+g.n,2.6-(list.length*.05),sheet(g.o,`${g.loud?`.scene { background: var(--accent); color: var(--on-accent); }\n`:''}.scene { --sink: 20cqh; }
.scene h1 { ${size(lw.s,lw.fs,V,true)} left: var(--edge); bottom: ${round(EDGE.wide*.55*100,1)}cqw; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(lm.s,lm.fs,U,true)} bottom: ${round(EDGE.tall*1.2*100,1)}cqw; }
}
`,`    <h1>${breaks(lw.s,lm.s)}</h1>\n`,g.loud?'loud':'strip'),{}); }
  if(spec.shot){ const sr=spec.shot.w/spec.shot.h, held=sr<.8, body=(r,k)=>`border-radius: ${r}cqw; box-shadow: 0 0 0 ${k}cqw #0c0c0d, 0 0 0 calc(${k}cqw + 1.5px) color-mix(in oklch, var(--ink) 30%, transparent), 0 32px 80px -18px color-mix(in oklch, var(--dark) 46%, transparent);`, img=`    <img class=""shot"" src=""${esc(spec.shot.src)}"" alt=""${esc(spec.alt)}"" width=""${spec.shot.w}"" height=""${spec.shot.h}"">\n`, look=`.scene .shot { height: auto; border-radius: .7rem; box-shadow: 0 0 0 1px color-mix(in oklch, var(--dark) 16%, transparent), 0 2px 6px color-mix(in oklch, var(--dark) 12%, transparent), 0 32px 80px -18px color-mix(in oklch, var(--dark) 46%, transparent); }\n`;
    const [w,m]=both((f)=>f==='wide'?biggest(f,2,.3,1):biggest(f,4,.36,1),()=>0,()=>0), b=one&&F==='tall'?w:biggest('wide',4,.62,.46), hw=w.s.high*w.fs, hm=m.s.high*m.fs, topW=NAV.wide+8, topM=NAV.tall+8;
    for(const g of turnBy(grounds,seed)){ const bg=g.loud?`.scene { background: var(--accent); color: var(--on-accent); }\n`:'';
      if(!held) lay('under'+g.n,'The program under the headline, '+g.n,3-(list.length*.1),sheet(g.o,`${bg}${look}.scene { --sink: 15cqh; }
.scene h1 { ${size(w.s,w.fs,V)} left: var(--edge); top: ${round((topW-4)/V.w*100,2)}cqw; }
.scene .shot { left: var(--edge); width: ${sr>1.2?'calc(100cqw - 2 * var(--edge))':'min(60cqw, 100cqh)'}; top: ${round((topW+hw+44)/V.w*100,2)}cqw; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} top: ${round((topM-2)/U.w*100,2)}cqw; }
  .scene .shot { width: ${sr>1.2?Math.round(100*Math.min(2.1,1.25*sr)):88}cqw; top: ${round((topM+hm+28)/U.w*100,2)}cqw; }
}
`,`    <h1>${breaks(w.s,m.s)}</h1>\n`+img,g.loud?'strip':'block'),{});
      lay('besideshot'+g.n,'The program beside the headline, '+g.n,2.9-(list.length*.1),sheet(g.o,`${bg}${look}.scene h1 { ${size(b.s,b.fs,V,true)} left: var(--edge); top: ${round((topW+20)/V.h*100,1)}cqh; }
.scene .shot { ${held?`left: auto; right: calc(var(--edge) * 1.6); width: 34cqw; ${body(3.6,.7)}`:`left: ${round(EDGE.wide*100+(b.s.wide*b.fs)/V.w*100+4.5,1)}cqw; width: ${sr>1.2?80:46}cqw;`} top: ${round((topW+(held?26:10))/V.h*100,1)}cqh; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} top: ${round((topM-2)/U.w*100,2)}cqw; }
  .scene .shot { ${held?`right: auto; left: calc(var(--edge) + 1.8cqw); width: 66cqw; ${body(8,1.8)}`:`left: var(--edge); width: ${sr>1.2?Math.round(100*Math.min(2.1,1.25*sr)):88}cqw;`} top: ${round((topM+hm+(held?36:28))/U.w*100,2)}cqw; }
}
`,`    <h1>${breaks(b.s,m.s)}</h1>\n`+img,held&&g.loud?'loud':'strip'),{}); } }
  if(!c.plain&&!spec.shot){
  if(solid) for(const kind of ['headline','word']){ if(kind==='word'&&!spec.word) continue; const [w,m]=both(behind,()=>texts(2,kind),()=>texts(4,kind)); if(!w||!m) continue;
    lay('behind',kind==='word'?'The name behind the subject':'The headline behind the subject',(w.score+m.score)/2+(kind==='word'?-.1:.15),sheet({},`${one?grown(w.g).replace(/^  /gm,''):''}.scene .picture, .scene .front { left: 0; width: 100%; object-fit: cover; ${layer(w.g)} }
.scene { --sink: 22cqh; }
.scene h1 { ${size(w.s,w.fs,V)} ${across(w)} ${glued(w.g,w.s,w.vp)} color: ${inkOf(w.ink)}; }
${bar(t.place(V,w.g),V,'wide',topY)}@media (max-aspect-ratio: 4/5) {
${grown(m.g)}  .scene .picture, .scene .front { ${layer(m.g)} }
  .scene h1 { ${size(m.s,m.fs,U)} ${across(m)} ${glued(m.g,m.s,m.vp)} color: ${inkOf(m.ink)}; }
${bar(t.place(U,m.g),U,'tall',topY)}}
`,pic('picture',spec.picture.src,spec.alt)+`    <h1>${breaks(w.s,m.s)}</h1>\n`+pic('front',spec.front.src,''),facts(2),kind==='word'),{w:{g:w.g,cov:round(w.r.cov),low:round(w.r.low),hid:w.r.hid,busy:round(w.r.busy,3)},t:{g:m.g,cov:round(m.r.cov),low:round(m.r.low),hid:m.r.hid}}); }
  { const [w,m]=both(calm,()=>texts(3),()=>texts(4)); if(w&&m) lay('calm','In a calm place of the picture',(w.score+m.score)/2+.2,sheet({},`${one?grown(w.g).replace(/^  /gm,''):''}.scene .picture { left: 0; width: 100%; object-fit: cover; ${layer(w.g)} }
.scene h1 { ${size(w.s,w.fs,V,true)} left: ${w.side==='left'?'var(--edge)':round(w.x/V.w*100,1)+'cqw'}; ${w.at===1?(LOW?`bottom: ${round(LOW*100+3,1)}cqh`:`bottom: ${round(EDGE.wide*.7*100,1)}cqw`):`top: ${round((w.y-4)/V.h*100,1)}cqh`}; color: ${inkOf(w.ink)}; }
${bar(t.place(V,w.g),V,'wide',topY)}@media (max-aspect-ratio: 4/5) {
${grown(m.g)}  .scene .picture { ${layer(m.g)} }
  .scene h1 { ${size(m.s,m.fs,U,true)} left: var(--edge); ${m.at===1?`top: auto; bottom: ${round(EDGE.tall*1.4*100,1)}cqw`:`bottom: auto; top: ${round((m.y-2)/U.h*100,1)}cqh`}; color: ${inkOf(m.ink)}; }
${bar(t.place(U,m.g),U,'tall',topY)}}
`,pic('picture',spec.picture.src,spec.alt)+`    <h1>${breaks(w.s,m.s)}</h1>\n`,facts(1)),{w:{g:w.g,side:w.side,at:w.at,busy:round(w.r.busy,3),low:round(w.r.low)},t:{g:m.g,at:m.at,busy:round(m.r.busy,3)}}); }
  if(solid) for(const kind of ['headline','word']){ if(kind==='word'&&!spec.word) continue; const caps=loudCaps&&(seed+(kind==='word'?1:0))%2===0, [w,m]=both(free,()=>texts(2,kind,caps),()=>texts(4,kind,caps)); if(!w||!m) continue;
    const loud=t.accent, on=ratio(lum(loud),Yk)>=4.5||ratio(lum(loud),Yk)>=ratio(lum(loud),Yw)?t.ink:t.white, q=(n,v)=>round(n/v.w*100,2), top=(b,v)=>`max(${q(b.p.y,v)}cqw, 100cqh - ${q(v.h-b.p.y,v)}cqw)`, put=(b,v)=>`width: ${q(b.p.w,v)}cqw; height: auto; left: ${q(b.p.x,v)}cqw; top: ${top(b,v)};`, words=(b,v)=>`top: calc(${top(b,v)} + ${q(b.y-b.p.y,v)}cqw - ${round(base(b.s,b.s.lead),3)}em);`;
    lay('free',kind==='word'?'Cut out on one colour, with the name':'Cut out on one colour',(w.score+m.score)/2-.2+(kind==='word'?-.1:.15),sheet({},`.scene { background: ${hex(loud)}; color: ${hex(on)}; }
.scene { --sink: 15cqh; }
.scene h1 { ${size(w.s,w.fs,V)} ${across(w)} ${words(w,V)} }
.scene .front { ${put(w,V)} }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} ${across(m)} ${words(m,U)} }
  .scene .front { ${put(m,U)} }
}
`,`    <h1>${breaks(w.s,m.s)}</h1>\n`+pic('front alone',spec.front.src,spec.alt),'strip',kind==='word',caps),{w:{hs:w.hs,deep:w.deep,cov:round(w.r.cov),hid:w.r.hid},t:{hs:m.hs,deep:m.deep,cov:round(m.r.cov),hid:m.r.hid}}); }
  { const caps=loudCaps&&seed%3===1, [w,m]=both(frame,()=>texts(2,'',caps),()=>texts(4,'',caps)); if(w&&m) for(const dark of [false,true]){
    const hang=(b,v)=>{ const h=100*b.z/ar, y=v.h/v.w*100-b.vc*h; return `max(${round(y,2)}cqw, 100cqh - ${round(h,2)}cqw)`; }, im=(b,v)=>`left: ${round(-(b.z-1)*100*b.ox,2)}cqw; width: ${round(b.z*100,1)}cqw; height: auto; top: ${hang(b,v)};`, on=(b,v)=>`top: calc(${hang(b,v)} + ${round(b.vb*100*b.z/ar,2)}cqw - ${round(b.up+(b.s.lines.length-1)*b.s.lead+base(b.s,b.s.lead),3)}em);`, cut=b=>`  .scene .picture { clip-path: inset(${pc(b.vb)} 0 0); }\n${solid?`  .scene .front { clip-path: inset(0 0 ${pc(1-Math.min(1,b.vb+.02))}); }\n`:''}`;
    lay('frame',dark?'Out of the frame, dark':'Out of the frame',(w.score+m.score)/2-(dark?.1:0),sheet(dark?{ground:c.colours.night,ink:c.colours.white}:{},`.scene h1 { ${size(w.s,w.fs,V)} left: var(--edge); ${on(w,V)} }
.scene { --sink: 22cqh; }
.scene .picture, .scene .front { z-index: 1; }
.scene .picture, .scene .front { ${im(w,V)} }
${cut(w).replace(/^  /gm,'')}@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} ${on(m,U)} }
  .scene .picture, .scene .front { ${im(m,U)} }
${cut(m)}}
`,pic('picture',spec.picture.src,spec.alt)+`    <h1>${breaks(w.s,m.s)}</h1>\n`+(solid?pic('front',spec.front.src,''):''),dark?facts(1):facts(0),false,caps),{w:{z:w.z,vb:w.vb,vc:w.vc,rise:round(w.rise),cov:round(w.r.cov),hid:w.r.hid},t:{z:m.z,vb:m.vb,rise:round(m.rise),hid:m.r.hid}}); } }
  if(F!=='tall'){ const w=beside(texts(3)), m=w&&(one?w:frame('tall',texts(4))); if(w&&m){ const dark=w.ink==='white', b=m, cross=solid&&w.r.cov>.004, hang=b=>{ const h=100*b.z/ar; return `max(${round(U.h/U.w*100-b.vc*h,2)}cqw, 100cqh - ${round(h,2)}cqw)`; };
    lay('beside','Beside the picture',(w.score+m.score)/2,sheet(dark?{ground:c.colours.night,ink:c.colours.white}:{},`.scene h1 { ${size(w.s,w.fs,V,true)} left: var(--edge); ${w.at===1?(LOW?`bottom: ${round(LOW*100+3,1)}cqh`:`bottom: ${round(EDGE.wide*.7*100,1)}cqw`):`top: ${round((w.y-4)/V.h*100,1)}cqh`}; }
.scene .picture, .scene .front { left: ${round(w.L*100,1)}cqw; width: ${round(100-w.L*100,1)}cqw; height: 100cqh; object-fit: cover; object-position: ${pc(w.g.ox)} ${pc(w.g.oy)}; }
${bar(t.place(V,w.g),V,'wide',dark?lum(t.night):lum(t.paper),'nav')}${cross?'':'.scene .front { display: none; }\n'}@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} bottom: auto; top: calc(${hang(b)} + ${round(b.vb*100*b.z/ar,2)}cqw - ${round(b.up+(b.s.lines.length-1)*b.s.lead+base(b.s,b.s.lead),3)}em); }
  .scene { --sink: 22cqh; }
  .scene .picture, .scene .front { z-index: 1; }
  .scene .picture, .scene .front { display: block; left: ${round(-(b.z-1)*100*b.ox,2)}cqw; width: ${round(b.z*100,1)}cqw; height: auto; top: ${hang(b)}; }
  .scene .picture { clip-path: inset(${pc(b.vb)} 0 0); }
${solid?`  .scene .front { clip-path: inset(0 0 ${pc(1-Math.min(1,b.vb+.02))}); }\n`:''}  .bar nav { color: inherit; background: none; }
}
`,pic('picture',spec.picture.src,spec.alt)+`    <h1>${breaks(w.s,m.s)}</h1>\n`+(solid?pic('front',spec.front.src,''):''),facts(0)),{w:{L:w.L,g:w.g,into:round(w.into),at:w.at,cov:round(w.r.cov),busy:round(w.r.busy,3),low:round(w.r.low)},t:{z:m.z,vb:m.vb}}); } }
  }
  list.sort((a,b)=>b.score-a.score);
  const first=[], more=[]; for(const l of list) (first.some(f=>f.family===l.family)?more:first).push(l);
  while(first.length<6&&more.length&&more[0].score>first[0].score-1.4) first.push(more.shift());
  list.length=0; list.push(...first.filter((l,i)=>i<2||l.score>first[0].score-1.25).slice(0,6));
  return {about:{doubt:round(c.doubt),colours:c.colours,sub:sub&&Object.fromEntries(Object.entries(sub).map(([k,v])=>[k,typeof v==='number'?round(v):v])),pop:c.pop&&{L:round(c.pop.L),C:round(c.pop.C,3),h:Math.round(c.pop.h*180/Math.PI),n:round(c.pop.n,4)},smoothTop,type},list:list.slice(0,8)};
}
async function plainly(spec){
  const pic=spec.picture||null, c=await compose({...spec}), t=c.tools, {clamp,ratio,lum,hex}=t, seed=spec.seed||0, quiet=spec.tone==='quiet', esc=s=>String(s==null?'':s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/""/g,'&quot;'), r=(v,n=2)=>+(+v).toFixed(n), list=[];
  const slug=s=>String(s||'').toLowerCase().normalize('NFKD').replace(/[\u0300-\u036f]/g,'').replace(/[^a-z0-9]+/g,'-').replace(/^-|-$/g,'')||'top', name=x=>/^[\w .-]+$/.test(x)?x:'', face=f=>`""${f.family}"", ${f.kind||'sans-serif'}`;
  const facts=(spec.facts||[]).slice(0,6), things=(spec.groups||[]).flatMap(g=>g.items).slice(0,24), titled=(spec.groups||[]).filter(g=>g.title), icon=(d,cls='')=>d?`<svg class=""i${cls}"" viewBox=""0 0 24 24"" aria-hidden=""true""><path d=""${d}""/></svg>`:'';
  const S=100; t.setHead(S); const w=t.cx.measureText('Prices and opening hours in Tampere').width/S/35, H=t.faces.head, heavy=+H.weight>=800, up=t.cx.measureText('H').actualBoundingBoxAscent/S, dn=t.cx.measureText('g').actualBoundingBoxDescent/S;
  const k=clamp(.5/w,.84,1.3), long=String(spec.headline).length, big=(quiet?1.95:long>38?2.35:long>24?2.7:3.05)*k, small=(quiet?1.6:long>38?1.8:2.05)*k, corner=['.5rem','0rem','.9rem','.25rem'][seed%4], sharp=corner==='0rem', C=c.colours, mark=ratio(lum(t.accent),lum(t.paper))>=3?'var(--accent)':'var(--ink)';
  const flow=([a,b])=>{ const v=(b-a)*16/10.5; return `clamp(${a}rem, ${r(a-v*.24375,4)}rem + ${r(v,3)}vw, ${b}rem)`; };
  const vars=`:root {
  --ground: ${C.paper}; --ink: ${C.ink}; --accent: ${C.accent}; --on-accent: ${C.onAccent};
  --raised: var(--ground); --soft: color-mix(in oklch, var(--ink) 72%, var(--ground)); --line: color-mix(in oklch, var(--ink) 16%, transparent); --mark: ${mark}; --dark: ${C.ink}; --field: var(--ground); --field-ink: var(--ink); --shade: color-mix(in oklch, var(--ink) 6%, var(--ground));
  --radius: ${corner}; --edge: max(clamp(1.25rem, 4vw, 3rem), (100vw - ${quiet?64:74}rem) / 2); --gap: clamp(1.5rem, 4vw, 4rem); --rest: clamp(${quiet?'2.5rem, 4.5vw, 4rem':'3.25rem, 6.5vw, 5.75rem'}); --mid: calc((100% - var(--gap)) * .32 + var(--gap));
  --columns: minmax(0, .32fr) minmax(0, .68fr); --turned: minmax(0, .68fr) minmax(0, .32fr);
  --t: 1rem; --s: calc(var(--t) / 1.2); --l: 1.25rem;
  --text: ${t.faces.text.weight} var(--t)/1.6 ${face(t.faces.text)}; --head: ${H.weight} 1em/1 ${face(H)}; --track: ${H.track||0}em; --lead: ${r(clamp(up+dn+.16,1.04,1.18))};
  --h1: clamp(${r(small)}rem, ${r(small-.55)}rem + ${r((big-small+.55)/14.4*16*.62,2)}vw, ${r(big)}rem); --h2: ${flow(quiet===k>1.15?[1.5625,1.9375]:quiet?[1.25,1.5625]:[1.9375,2.4375])}; --h3: ${quiet&&k<=1.15?'1rem':'1.25rem'}; --h2-end: var(--h2);
  --pen: ${heavy?1.9:1.7}; --cap: ${sharp?'square':'round'}; --join: ${sharp?'miter':'round'};
  --out: cubic-bezier(.22, 1, .36, 1); --move: cubic-bezier(.77, 0, .18, 1);
}`;
  const common=`.opening h1 { max-width: 17em; font-size: var(--h1); line-height: var(--lead); }
.opening .bar { display: flex; align-items: center; justify-content: space-between; gap: 1rem 2rem; padding: 1rem var(--edge); }
.opening .bar a { display: inline-flex; align-items: center; min-height: 2.75rem; text-decoration: none; white-space: nowrap; }
.opening .name { gap: .55rem; font: var(--head); font-size: 1.25rem; letter-spacing: var(--track); }
.opening .name .i { width: 1.5em; height: 1.5em; color: var(--mark); }
.opening nav { display: flex; flex-wrap: wrap; margin-right: -.8rem; }
.opening nav:first-child { margin-left: -.8rem; }
.opening nav a { padding-inline: .8rem; border-radius: var(--radius); }
@media (hover: hover) { .opening nav a:hover { background: var(--shade); } }
.opening .line { max-width: 38em; margin-top: 1.1rem; font-size: var(--l); line-height: 1.5; }
.opening .do { display: flex; flex-wrap: wrap; align-items: center; gap: .75rem 1.5rem; margin-top: 1.75rem; }
.opening .do > a:not(.button) { display: inline-flex; align-items: center; gap: .5rem; min-height: 2.75rem; font-weight: 600; white-space: nowrap; }
.opening .photo { width: 100%; object-fit: cover; border-radius: var(--radius); }
.glance { display: grid; gap: 1.1rem var(--gap); }
.glance > div { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 0 .8rem; align-content: start; align-items: start; }
.glance .i { grid-row: 1 / 3; width: 1.6rem; height: 1.6rem; margin-top: .1rem; color: var(--mark); }
.glance dt { color: var(--soft); font-size: var(--s); line-height: 1.45; }
.glance dd { grid-column: 2; font-weight: 600; line-height: 1.45; }
.glance > div:not(:has(.i)) { grid-template-columns: minmax(0, 1fr); }
.glance > div:not(:has(.i)) dd { grid-column: 1; }
.opening:has(+ .end) { padding-bottom: var(--rest); }
body { min-height: 100svh; }
.end { position: sticky; top: 100vh; }
.rows { display: grid; }
.rows h2 { margin-bottom: .6rem; font-size: var(--h3); }
.rows ul + h2 { margin-top: 2.25rem; }
.rows li { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 0 1.5rem; max-width: none; padding-block: .85rem; border-top: 1px solid var(--line); }
.rows li:last-child { border-bottom: 1px solid var(--line); }
.rows b { font-weight: 600; }
.rows .when { font-weight: 600; text-align: right; font-variant-numeric: tabular-nums; }
.rows small { grid-column: 1; color: var(--soft); }
.end { --ground: ${seed%2?'var(--shade)':C.ink}; --ink: ${seed%2?C.ink:C.white}; --soft: ${seed%2?`color-mix(in oklch, ${C.ink} 74%, transparent)`:`color-mix(in oklch, ${C.white} 78%, transparent)`}; --line: ${seed%2?`color-mix(in oklch, ${C.ink} 18%, transparent)`:`color-mix(in oklch, ${C.white} 26%, transparent)`}; --mark: ${seed%2?mark.replace('var(--ink)',C.ink):C.white}; gap: var(--rest); padding-block: var(--rest) 1.75rem; }
.end .button { background: ${seed%2?'var(--accent)':C.white}; color: ${seed%2?'var(--on-accent)':C.ink}; }
@media (hover: hover) { .end .button:not(.quiet):hover { background: ${seed%2?'color-mix(in oklch, var(--accent), var(--ink) 14%)':`color-mix(in oklch, ${C.white}, #000 10%)`}; box-shadow: none; } }
@media (prefers-reduced-motion: no-preference) {
  .opening .arrive { animation: arrive .55s calc(var(--n, 0) * 70ms) var(--out) both; }
  @keyframes arrive { from { opacity: 0; translate: 0 10px; } }
  @supports (animation-timeline: view()) { .end > * { animation: none; } }
}
`;
  const DRESS=['',`.opening > .bar { background: var(--accent); color: var(--on-accent); padding-block: .6rem; }
.opening > .bar .name .i { color: inherit; }
@media (hover: hover) { .opening > .bar nav a:hover { background: color-mix(in oklch, var(--on-accent) 14%, transparent); } }
.opening > .bar { margin-bottom: clamp(.75rem, 2vw, 1.75rem); }
`,`.opening { background: var(--shade); padding-bottom: clamp(2rem, 4.5vw, 3.75rem); }
.opening .at { background: var(--ground); }
@media (hover: hover) { .opening nav a:hover { background: color-mix(in oklch, var(--ink) 8%, transparent); } }
`,`.opening > .bar { box-shadow: 0 1px var(--line); margin-bottom: clamp(.75rem, 2vw, 1.75rem); }
.opening h1 { color: ${ratio(lum(t.accent),lum(t.paper))>=4.5?'var(--accent)':'inherit'}; }
`][(seed>>2)%4];
  const nav=(spec.links||[]).slice(0,6), book=slug(nav.find(l=>/contact|book|order|join|call|yhteys|varaa|tilaa|ota yhteytt/i.test(l))||'contact'), sign=spec.symbol||'';
  const bare=s=>String(s||'').toLowerCase().replace(/[^\p{L}\p{N}]+/gu,' ').trim(), echo=bare(spec.name)===bare(spec.headline);
  const bar=(cls='')=>echo&&!nav.length?'':`  <div class=""bar${cls}"">${echo?'':`<a class=""name"" href=""#top"">${icon(sign)}${esc(spec.name)}</a>`}<nav>${nav.map(l=>`<a href=""#${slug(l)}"">${esc(l)}</a>`).join('')}</nav></div>\n`;
  const doing=spec.button||spec.second?`<div class=""do"">${spec.button?`<a class=""button"" href=""#${book}"">${esc(spec.button)}</a>`:''}${spec.second?`<a href=""${/^[+\d][\d\s()-]{5,}$/.test(spec.second)?'tel:'+spec.second.replace(/[^\d+]/g,''):/@/.test(spec.second)?'mailto:'+esc(spec.second):'#'+slug(spec.second)}"">${icon(spec.secondIcon)}${esc(spec.second)}</a>`:''}</div>`:'';
  const say=(n=0)=>`<div class=""say arrive"" style=""--n: ${n}""><h1>${esc(spec.headline)}</h1>${spec.line?`<p class=""line"">${esc(spec.line)}</p>`:''}${doing}</div>`;
  const glance=(cls,n)=>facts.length?`<dl class=""glance ${cls} arrive"" style=""--n: ${n}"">${facts.map(f=>`<div>${icon(f.d)}<dt>${esc(f.label)}</dt><dd>${esc(f.value)}</dd></div>`).join('')}</dl>`:'';
  const photo=(n,ar)=>pic?`<img class=""photo arrive"" style=""--n: ${n}; aspect-ratio: ${ar}; object-position: ${aim()}"" src=""${esc(pic.src)}"" alt=""${esc(spec.alt)}"" width=""${pic.w}"" height=""${pic.h}"">`:'';
  const aim=()=>{ const s=c.sub; return s?`${Math.round(clamp((s.x0+s.x1)/2,0,1)*100)}% ${Math.round(clamp(s.y0+(s.y1-s.y0)*.4,0,1)*100)}%`:'50% 45%'; };
  const rows=(n,most)=>{ const g=titled.length?titled:[{title:'',items:things}]; let left=most; return `<div class=""rows arrive"" style=""--n: ${n}"">${g.map(x=>{ const l=x.items.slice(0,left); left-=l.length; return l.length?`${x.title?`<h2>${esc(x.title)}</h2>`:''}<ul>${l.map(i=>`<li><b>${esc(i.name)}</b>${i.price?`<span class=""when"">${esc(i.price)}</span>`:''}${i.note?`<small>${esc(i.note)}</small>`:''}</li>`).join('')}</ul>`:''; }).join('')}</div>`; };
  const add=(family,title,score,css,html)=>list.push({family,name:title,score,vars,css:common+(family==='band'?'':DRESS)+css,html:`<header class=""opening"" id=""top"">\n${html}</header>\n`,note:'{}'});
  const phone='@media (max-width: 52rem) {\n  .opening .bar { flex-wrap: wrap; padding-bottom: .5rem; }\n  .opening nav { margin-left: -.8rem; }\n  .opening nav a { min-height: 2.5rem; padding-inline: .8rem; }\n';
  const line=n=>`.glance.across { grid-template-columns: repeat(auto-fit, minmax(min(100%, ${n>4?11:13}rem), 1fr)); padding: 1.75rem var(--edge) 0; }\n`, ar=pic?pic.w/pic.h:1.5, tall=pic&&ar<.95;
  if(pic) add('split','Words beside the photograph',3-(facts.length>4?.1:0),`${line(facts.length)}.lead { display: grid; grid-template-columns: minmax(0, ${tall?1.25:1}fr) minmax(0, ${tall?.85:1.12}fr); gap: 2rem var(--gap); align-items: center; padding: clamp(1rem, 2.5vw, 2.25rem) var(--edge) 0; }
${phone}  .lead { grid-template-columns: minmax(0, 1fr); }
  .lead .photo { max-height: 46svh; }
}
`,bar()+`  <div class=""lead"">${say()}${photo(1,tall?'4 / 5':'3 / 2')}</div>\n`+(facts.length?'  '+glance('across',2)+'\n':''));
  if(pic&&ar>1.15) add('bleed','The photograph runs out of the page',2.95,`${line(facts.length)}.lead { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1.2fr); gap: 2rem var(--gap); align-items: center; padding-left: var(--edge); }
.opening > .bar { margin-bottom: 0; }
.lead .photo { height: clamp(19rem, 58svh, 34rem); border-radius: 0; }
.lead .say { padding-block: 2rem; }
${phone}  .lead { grid-template-columns: minmax(0, 1fr); gap: 0; padding: 0 var(--edge); }
  .lead .photo { order: -1; width: auto; min-width: calc(100% + 2 * var(--edge)); height: 34svh; margin-inline: calc(-1 * var(--edge)); }
  .lead .say { padding-block: 1.25rem 0; }
}
`,bar()+`  <div class=""lead"">${say()}${photo(1,'auto')}</div>\n`+(facts.length?'  '+glance('across',2)+'\n':''));
  if(pic&&ar>1.2) add('wide','The photograph across, words under it',2.8,`${line(facts.length)}.wide-photo { padding: .5rem var(--edge) 0; }
.lead { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 1.5rem var(--gap); padding: clamp(1.5rem, 3vw, 2.5rem) var(--edge) 0; }
.lead .say { display: contents; }
.lead .line { margin: .3rem 0 0; }
.lead .do { grid-column: 2; margin: 0; }
${phone}  .lead { grid-template-columns: minmax(0, 1fr); gap: 1rem; }
  .lead .do { grid-column: 1; margin-top: .5rem; }
}
`,bar()+`  <div class=""wide-photo"">${photo(0,'21 / 8')}</div>\n  <div class=""lead"">${say(1)}</div>\n`+(facts.length?'  '+glance('across',2)+'\n':''));
  if(facts.length>=3) add('glance','What people ask first, beside the words',2.9+(pic?-.05:.15),`.lead { display: grid; grid-template-columns: minmax(0, 1.35fr) minmax(0, 1fr); gap: 2rem var(--gap); align-items: start; padding: clamp(1.25rem, 3vw, 2.75rem) var(--edge) 0; }
.at { display: grid; gap: 1.5rem; padding: ${corner==='0rem'?'1.75rem':'1.75rem 1.9rem'}; border-radius: var(--radius); background: var(--shade); }
.at .photo { margin: ${corner==='0rem'?'-1.75rem -1.75rem 0':'-1.75rem -1.9rem 0'}; width: auto; min-width: calc(100% + ${corner==='0rem'?'3.5rem':'3.8rem'}); border-radius: var(--radius) var(--radius) 0 0; }
${phone}  .lead { grid-template-columns: minmax(0, 1fr); }
}
`,bar()+`  <div class=""lead"">${say()}<div class=""at"">${photo(1,'16 / 9')}${glance('down',1)}</div></div>\n`);
  if(things.length>=3) add('rows','The list first',3+(things.length>=5?.15:0),`.lead { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1.15fr); gap: 2.25rem var(--gap); align-items: start; padding: clamp(1.25rem, 3vw, 2.75rem) var(--edge) 0; }
.left { display: grid; gap: 2rem; }
${phone}  .lead { grid-template-columns: minmax(0, 1fr); }
  .left .photo { display: none; }
}
`,bar()+`  <div class=""lead""><div class=""left"">${say()}${photo(2,'3 / 2')||glance('down',2)}</div>${rows(1,titled.length>1?10:8)}</div>\n`+(pic&&facts.length?'  '+glance('across',3).replace('class=""glance across','style=""padding: 1.75rem var(--edge) 0; grid-template-columns: repeat(auto-fit, minmax(min(100%, 13rem), 1fr)); --n: 3"" class=""glance')+'\n':''));
  add('band','On the colour',2.7+(pic?-.5:.1)-(quiet?1:0),`${line(facts.length)}.field-of { background: var(--accent); color: var(--on-accent); }
.field-of .bar .name .i { color: inherit; }
.field-of .lead { display: grid; grid-template-columns: minmax(0, 1.5fr) minmax(0, 1fr); gap: 2rem var(--gap); align-items: end; padding: clamp(1.5rem, 4vw, 3.5rem) var(--edge) clamp(2rem, 4.5vw, 4rem); }
.field-of .button { background: var(--on-accent); color: var(--accent); }
@media (hover: hover) { .field-of nav a:hover { background: color-mix(in oklch, var(--on-accent) 14%, transparent); } .field-of .button:hover { background: var(--on-accent); box-shadow: 0 0 0 .2rem color-mix(in oklch, var(--on-accent) 34%, transparent); } }
.field-of .glance { --mark: currentColor; --soft: color-mix(in oklch, var(--on-accent) 84%, transparent); }
${phone}  .field-of .lead { grid-template-columns: minmax(0, 1fr); }
}
`,`  <div class=""field-of"">\n${bar()}  <div class=""lead"">${say()}${facts.length?glance('down',1):''}</div>\n  </div>\n`);
  if(things.length>=4&&things.every(x=>x.name.length<34)) add('ways','The things themselves, each with its sign',2.85+(things.some(x=>x.d)?.15:-.4),`.lead { padding: clamp(1.25rem, 3vw, 2.5rem) var(--edge) 0; }
.ways { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 17rem), 1fr)); gap: 0 var(--gap); margin: 0; padding: clamp(1.5rem, 3vw, 2.5rem) var(--edge) 0; }
.ways li { max-width: none; border-top: 1px solid var(--line); }
.ways a { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: 0 1rem; align-items: center; min-height: 5rem; padding-block: .9rem; text-decoration: none; }
.ways .i { grid-row: span 2; width: 2.1rem; height: 2.1rem; color: var(--mark); }
.ways b { font: var(--head); font-size: var(--h3); line-height: 1.25; letter-spacing: calc(var(--track) / 3); }
.ways a:not(:has(small)) b { grid-row: span 2; }
.ways small { grid-column: 2; color: var(--soft); }
.ways .when { grid-row: 1 / 3; grid-column: 3; font-weight: 600; font-variant-numeric: tabular-nums; }
@media (hover: hover) { .ways a:hover b { text-decoration: underline; text-decoration-thickness: 1px; text-underline-offset: .2em; } }
${phone}}
`,bar()+`  <div class=""lead"">${say()}</div>\n  <ul class=""ways arrive"" style=""--n: 1"">${things.slice(0,9).map(x=>`<li><a href=""#${slug(x.name)}"">${icon(x.d)}<b>${esc(x.name)}</b>${x.note?`<small>${esc(x.note)}</small>`:''}${x.price?`<span class=""when"">${esc(x.price)}</span>`:''}</a></li>`).join('')}</ul>\n`);
  if(quiet||(!pic&&!facts.length&&!things.length)) add('text','Words first',quiet?3.1:2.6,`.lead { max-width: none; padding: clamp(1.5rem, 4vw, 3.5rem) var(--edge) 0; }
.lead .photo { margin-top: 2rem; }
${phone}}
`,bar()+`  <div class=""lead"">${say()}${pic?photo(1,'16 / 7'):''}</div>\n`+(things.length>=3?`  <div class=""lead"">${rows(1,8)}</div>\n`:''));
  const turn=(seed%5)*.04; list.forEach((l,i)=>{ l.score+=((i*7+seed)%5)*.05-turn; }); list.sort((a,b)=>b.score-a.score);
  return {about:{colours:C,type:{w}},list:list.slice(0,6)};
}";

        public const string Moves = @"const MOVES=""const $ = (s, at = document) => at.querySelector(s), $$ = (s, at = document) => [...at.querySelectorAll(s)];\nconst calm = matchMedia('(prefers-reduced-motion: reduce)').matches, OUT = 'cubic-bezier(.22, 1, .36, 1)';\nconst shape = text => String(text).replace(/\\d/g, '0');\nconst roll = (at, text) => {\n  text = String(text);\n  if (at.dataset.shape !== shape(text)) {\n    at.classList.add('rolls');\n    at.dataset.shape = shape(text);\n    at.replaceChildren(...[...text].map(c => {\n      const box = document.createElement('span');\n      if (!/\\d/.test(c)) { box.className = 'flat'; box.textContent = c; return box; }\n      const tape = document.createElement('span');\n      box.className = 'roll';\n      for (let n = 0; n < 10; n++) { const i = document.createElement('i'); i.textContent = n; tape.append(i); }\n      box.append(tape);\n      return box;\n    }));\n    if (!calm) at.offsetWidth;\n  }\n  const digits = text.replace(/\\D/g, '');\n  $$('.roll > span', at).forEach((tape, i, all) => { tape.style.transitionDelay = (all.length - 1 - i) * 35 + 'ms'; tape.style.setProperty('--at', digits[i]); });\n  at.setAttribute('aria-label', text);\n};\nconst shake = el => el.animate([0, -10, 10, -6, 6, -3, 0].map(x => ({ translate: x + 'px 0' })), calm ? 1 : 360);\nconst flip = (items, change, time = 260) => {\n  const was = new Map(items.map(i => [i, i.getBoundingClientRect()]));\n  change();\n  if (!calm) was.forEach((a, i) => { const b = i.getBoundingClientRect(), x = a.left - b.left, y = a.top - b.top; if (b.width && (x || y)) i.animate([{ translate: x + 'px ' + y + 'px' }, { translate: '0 0' }], { duration: time, easing: OUT }); });\n};\nconst fly = (el, change) => {\n  const a = el.getBoundingClientRect();\n  change();\n  if (calm) return;\n  const b = el.getBoundingClientRect(), x = a.left - b.left, y = a.top - b.top, high = Math.min(56, 18 + Math.hypot(x, y) * .07);\n  el.animate([{ translate: x + 'px ' + y + 'px', scale: 1, zIndex: 6 }, { translate: x * .44 + 'px ' + (y * .44 - high) + 'px', scale: 1.05, boxShadow: 'var(--float)', zIndex: 6, offset: .45 }, { translate: '0 0', scale: 1, zIndex: 6 }], { duration: 440, easing: 'cubic-bezier(.45, 0, .2, 1)' });\n};\nconst drop = (el, after) => {\n  if (calm) return after();\n  el.animate([{ opacity: 1, translate: '0 0', scale: 1 }, { opacity: 0, translate: '0 18px', scale: .96 }], { duration: 170, easing: 'ease-in' }).onfinish = after;\n};\nconst tick = button => {\n  if ($('.ticked', button)) return;\n  button.insertAdjacentHTML('beforeend', '<svg class=\""ticked\"" viewBox=\""0 0 24 24\"" aria-hidden=\""true\""><path pathLength=\""1\"" d=\""m5 12.5 4.5 4.5L19 7\""/></svg>');\n  setTimeout(() => $('.ticked', button)?.remove(), 1500);\n};\nconst enter = main => {\n  if (calm || 'seen' in main.dataset) return;\n  main.dataset.seen = '';\n  const near = e => { const r = e.getBoundingClientRect(); return r.width && r.top < innerHeight && r.bottom > 0; };\n  $$('tbody tr, .machines li, .meters > div, .rows > li, .lane li, .next > li, .offers label, .lists li, .others > div', main).filter(near).slice(0, 14).forEach((e, i) => e.animate([{ opacity: 0, translate: '0 14px' }, { opacity: 1, translate: '0 0' }], { duration: 360, delay: 40 + i * 26, easing: OUT, fill: 'backwards' }));\n  $$('.meters i', main).filter(near).forEach((e, i) => e.animate([{ backgroundSize: '0% 100%' }, {}], { duration: 700, delay: 120 + i * 60, easing: OUT, fill: 'backwards' }));\n  $$('.first > *', main).forEach((e, i) => e.animate([{ translate: '0 114%', clipPath: 'inset(-10% -10% 114% -10%)' }, { translate: '0 0', clipPath: 'inset(-10% -10% 0% -10%)' }], { duration: 760, delay: i * 80, easing: OUT, fill: 'backwards' }));\n  $$('.curve svg', main).forEach(s => s.animate([{ clipPath: 'inset(-14px 100% -14px -14px)' }, { clipPath: 'inset(-14px)' }], { duration: 950, easing: 'cubic-bezier(.65, 0, .2, 1)' }));\n  $$('.knob', main).forEach(k => k.animate([{ scale: 0 }, { scale: 1 }], { duration: 300, delay: 820, easing: OUT, fill: 'backwards' }));\n  $$('.bars i', main).forEach((b, i) => b.animate([{ scale: '1 0' }, { scale: 1 }], { duration: 560, delay: i * 35, easing: OUT, fill: 'backwards' }));\n};\nlet undo, going, rest;\nconst told = $('.toast'), wait = () => { clearTimeout(going); going = setTimeout(() => { told.hidden = true; }, rest); };\nconst tell = (text, back) => { $('span', told).textContent = text; $('button', told).hidden = !back; undo = back; told.hidden = false; rest = back ? 6000 : 2600; wait(); };\n$('button', told).addEventListener('click', () => { undo?.(); told.hidden = true; });\ntold.addEventListener('pointerenter', () => clearTimeout(going));\ntold.addEventListener('pointerleave', wait);\ndocument.addEventListener('visibilitychange', () => { if (document.hidden) clearTimeout(going); else if (!told.hidden) wait(); });\nconst openMenu = (menu, button) => {\n  menu.showPopover();\n  const a = button.getBoundingClientRect(), w = menu.offsetWidth, h = menu.offsetHeight, below = a.bottom + h + 12 < innerHeight, right = a.left + w + 8 > innerWidth;\n  menu.style.left = Math.max(8, right ? a.right - w : a.left) + 'px';\n  menu.style.top = (below ? a.bottom + 6 : a.top - h - 6) + 'px';\n  menu.style.transformOrigin = (right ? 'right ' : 'left ') + (below ? 'top' : 'bottom');\n};\nconst TRIAL = /[?&]trial\\b/.test(location.search);\nconst store = (() => { try { const s = TRIAL ? sessionStorage : localStorage; s.getItem('kept'); return s; } catch { return null; } })();\nconst keep = holder => {\n  if (!holder || !store) return;\n  const html = holder.innerHTML, key = 'kept ' + location.pathname + '#' + (holder.closest('main')?.id || '') + ' ' + (holder.classList[0] || holder.localName), from = [...html].reduce((h, c) => (h * 33 ^ c.codePointAt(0)) >>> 0, 5381);\n  try { const had = JSON.parse(store.getItem(key)); if (had?.from === from) { holder.innerHTML = had.now; holder.hidden = had.off || holder.hidden; } } catch { }\n  let soon;\n  const save = () => {\n    if (holder.querySelector('.held, .gap')) return;\n    const now = holder.cloneNode(true);\n    now.querySelectorAll('tr[hidden], li[hidden]').forEach(e => e.removeAttribute('hidden'));\n    try { store.setItem(key, JSON.stringify({ from, now: now.innerHTML, off: holder.localName !== 'main' && holder.hidden })); } catch { }\n  };\n  new MutationObserver(() => { clearTimeout(soon); soon = setTimeout(save, 300); }).observe(holder, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['aria-checked', 'aria-pressed', 'value', 'checked', 'selected', 'data-value', 'style', 'hidden'] });\n  holder.addEventListener('change', e => {\n    const i = e.target;\n    if (i.matches('select')) [...i.options].forEach(o => o.toggleAttribute('selected', o.selected));\n    else if (i.matches('textarea')) i.textContent = i.value;\n    else if (i.matches('[type=checkbox]:not(.tick)')) i.toggleAttribute('checked', i.checked);\n    else if (i.matches('[type=radio]')) $$('[type=radio]', holder).filter(r => r.name === i.name).forEach(r => r.toggleAttribute('checked', r.checked));\n    else if (!i.matches('[type=password], .tick')) i.setAttribute('value', i.value);\n  });\n};\nconst written = $$('main *').filter(e => !e.firstElementChild).map(e => e.textContent).join('\\n');\nconst MARK = /\\d,\\d{1,2}(?!\\d)/.test(written) ? ',' : /\\d\\.\\d{1,2}(?!\\d)/.test(written) || /^en/.test(document.documentElement.lang) ? '.' : ',', gap = (/\\d([ \\u00a0\\u202f.,'\\u2019])\\d{3}(?!\\d)/.exec(written) || [])[1], GAP = gap && gap !== MARK ? gap : MARK === '.' && !gap ? ',' : ' ';\nconst say = (n, cents = n % 1 ? 1 : 0) => { const [a, b] = Math.abs(n).toFixed(cents).split('.'); return (n < 0 ? '-' : '') + a.replace(/\\B(?=(\\d{3})+(?!\\d))/g, GAP) + (b ? MARK + b : ''); };\nconst alike = (was, n) => was.replace(/-?\\d[\\d\\s\\u00a0\\u202f.,'\\u2019]*\\d|\\d/, say(n, /[.,]\\d\\d(\\D|$)/.test(was) ? 2 : undefined));\nconst hour = () => new Date().toLocaleTimeString(/\\d\\s?[ap]\\.?m\\b/i.test(document.body.textContent) ? 'en-US' : 'en-GB', { hour: '2-digit', minute: '2-digit' });\nconst asks = (main, save, box = $('dialog.add:not(.lend)', main), button = $('[data-new]', main)) => {\n  const form = box && $('form', box), time = v => { const m = /^(\\d{1,2})(?:[:.]?(\\d\\d))?\\s*(?:([ap])\\.?m?\\.?)?$/i.exec(v.trim()), h = m && (m[3] ? m[1] % 12 + (/p/i.test(m[3]) ? 12 : 0) : +m[1]); return m && h < 24 && (m[2] || 0) < 60 ? String(h).padStart(2, '0') + ':' + (m[2] || '00') : ''; };\n  if (!box) return () => {};\n  const open = fill => { form.reset(); $$('[data-day]', form).forEach(i => i.put?.()); Object.entries(fill || {}).forEach(([k, v]) => { const i = form.elements[k]; if (i.put) i.put(v); else i.value = v; }); box.returnValue = ''; box.showModal(); };\n  button?.addEventListener('click', () => open());\n  form.addEventListener('submit', e => { const wrong = e.submitter?.value === 'save' && $$('input', form).find((i, k) => (!k && !i.value.trim()) || !i.checkValidity() || ('number' in i.dataset && i.value.trim() && !/^\\D{0,4}\\d/.test(i.value.trim())) || ('time' in i.dataset && i.value.trim() && !time(i.value))); if (wrong) { e.preventDefault(); shake(wrong.parentElement); wrong.focus(); } });\n  box.addEventListener('click', e => { if (e.target === box || e.target.matches('[data-shut]')) box.close(); });\n  box.addEventListener('close', () => { if (box.returnValue !== 'save') return; const f = Object.fromEntries(new FormData(form)); $$('[data-time]', form).forEach(i => { const k = i.name.slice(0, -1); if (f[k] && time(i.value)) f[k] += 'T' + time(i.value); }); save(f); });\n  return open;\n};\nconst sure = (title, verb, then) => {\n  const box = document.createElement('dialog');\n  box.innerHTML = '<form method=\""dialog\""><div><h2></h2><p class=\""soft\""></p></div><div class=\""ends\""><button class=\""button quiet\"" value=\""cancel\"">@{Cancel}</button><button class=\""button danger\"" value=\""yes\""></button></div></form>';\n  const [asked, ...more] = title.split(/(?<=\\?)\\s+/);\n  $('h2', box).textContent = asked;\n  $('p', box).textContent = more.join(' ');\n  $('.danger', box).textContent = verb;\n  box.addEventListener('close', () => { setTimeout(() => box.remove(), 260); if (box.returnValue === 'yes') then(); });\n  document.body.append(box);\n  box.showModal();\n};\nconst tip = $('#tip');\nlet due;\nconst hint = el => {\n  clearTimeout(due);\n  if (!el) { due = setTimeout(() => tip.classList.remove('on', 'goes'), 60); return; }\n  const shown = tip.classList.contains('on'), put = () => {\n    tip.textContent = el.dataset.tip || el.getAttribute('aria-label');\n    tip.classList.toggle('goes', shown);\n    const a = el.getBoundingClientRect(), y = a.top - tip.offsetHeight - 8;\n    tip.style.transform = 'translate(' + Math.round(Math.max(8, Math.min(innerWidth - tip.offsetWidth - 8, a.left + a.width / 2 - tip.offsetWidth / 2))) + 'px, ' + Math.round(y < 8 ? a.bottom + 8 : y) + 'px)';\n    tip.classList.add('on');\n  };\n  if (shown) put(); else due = setTimeout(put, 450);\n};\ndocument.addEventListener('pointerover', e => { if (e.pointerType === 'mouse') hint(e.target.closest('.button.bare[aria-label], [data-tip]')); });\ndocument.addEventListener('pointerdown', () => { clearTimeout(due); tip.classList.remove('on', 'goes'); });\n//days\nconst TONGUE = /^(en)?$/.test(document.documentElement.lang) ? /^en-/.test(navigator.language) ? navigator.language : 'en-GB' : document.documentElement.lang;\nconst iso = d => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0'), date = s => new Date(s + 'T00:00'), today = () => iso(new Date());\nconst hours = d => d.toLocaleTimeString(TONGUE, { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });\nconst day = s => {\n  if (s.length > 10) return day(s.slice(0, 10)) + ' ' + new Date(s).toLocaleTimeString(TONGUE, { hour: 'numeric', minute: '2-digit' });\n  const n = Math.round((date(s) - date(today())) / 864e5);\n  if (Math.abs(n) > 1) return date(s).toLocaleDateString(TONGUE, { day: 'numeric', month: 'short', ...(s.slice(0, 4) === today().slice(0, 4) ? {} : { year: 'numeric' }) });\n  const w = new Intl.RelativeTimeFormat(TONGUE, { numeric: 'auto' }).format(n, 'day');\n  return w[0].toUpperCase() + w.slice(1);\n};\nconst showDays = at => $$('td[data-day], time[data-day]', at).forEach(c => { const text = c.dataset.day ? day(c.dataset.day) : ''; if (c.textContent !== text) c.textContent = text; });\nconst calendar = input => {\n  const button = $('button', input.parentElement), box = document.createElement('div'), way = d => '<svg viewBox=\""0 0 18 18\"" aria-hidden=\""true\""><path d=\""' + d + '\""/></svg>';\n  box.className = 'menu month';\n  box.popover = 'auto';\n  box.innerHTML = '<header><b aria-live=\""polite\""></b><button type=\""button\"">' + way('M11 4L6 9L11 14') + '</button><button type=\""button\"">' + way('M7 4L12 9L7 14') + '</button></header><div class=\""week\"" aria-hidden=\""true\""></div><div class=\""days\"" role=\""group\""></div>';\n  (input.closest('dialog') || document.body).append(box);\n  const [back, on] = $$('header button', box), grid = $('.days', box);\n  let at, first = 1;\n  try { const l = new Intl.Locale(TONGUE); first = (l.getWeekInfo?.() || l.weekInfo)?.firstDay || 1; } catch { }\n  $('.week', box).innerHTML = Array.from({ length: 7 }, (_, i) => '<span>' + new Date(2024, 0, first + i).toLocaleDateString(TONGUE, { weekday: 'narrow' }) + '</span>').join('');\n  const go = (d, turn) => {\n    at = d;\n    const y = d.getFullYear(), m = d.getMonth(), month = n => new Date(y, m + n, 1).toLocaleDateString(TONGUE, { month: 'long', year: 'numeric' });\n    $('b', box).textContent = month(0)[0].toUpperCase() + month(0).slice(1);\n    back.setAttribute('aria-label', month(-1));\n    on.setAttribute('aria-label', month(1));\n    grid.innerHTML = Array.from({ length: new Date(y, m + 1, 0).getDate() }, (_, i) => { const s = iso(new Date(y, m, i + 1)); return '<button type=\""button\"" data-d=\""' + s + '\"" tabindex=\""' + (i + 1 === d.getDate() ? 0 : -1) + '\"" aria-pressed=\""' + (s === input.value) + '\""' + (s === today() ? ' aria-current=\""date\""' : '') + '>' + (i + 1) + '</button>'; }).join('');\n    grid.firstChild.style.gridColumnStart = (new Date(y, m, 1).getDay() - first % 7 + 7) % 7 + 1;\n    if (turn && !calm) grid.animate([{ opacity: 0, translate: turn * 18 + 'px' }, {}], { duration: 220, easing: 'cubic-bezier(.22, 1, .36, 1)' });\n  };\n  const move = (d, turn) => { go(d, turn); $('[tabindex=\""0\""]', grid).focus(); };\n  const months = n => { const d = new Date(at.getFullYear(), at.getMonth() + n, 1); return new Date(d.getFullYear(), d.getMonth(), Math.min(at.getDate(), new Date(d.getFullYear(), d.getMonth() + 1, 0).getDate())); };\n  input.put = (s = today()) => { input.value = s; button.textContent = s && input.closest('.pair') ? day(s) : s ? day(s) + ', ' + date(s).toLocaleDateString(TONGUE, Math.abs(date(s) - date(today())) < 13e7 ? { day: 'numeric', month: 'long' } : { weekday: 'long' }) : '\\u2013'; };\n  button.addEventListener('click', () => { go(date(input.value || today())); openMenu(box, button.parentElement); if (innerWidth < 761) box.style.left = (innerWidth - box.offsetWidth) / 2 + 'px'; $('[tabindex=\""0\""]', grid).focus({ preventScroll: true }); });\n  back.addEventListener('click', () => go(months(-1), -1));\n  on.addEventListener('click', () => go(months(1), 1));\n  grid.addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; input.put(b.dataset.d); box.hidePopover(); button.focus(); });\n  box.addEventListener('keydown', e => {\n    const n = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }[e.key], m = { PageUp: -1, PageDown: 1 }[e.key];\n    if (!n && !m || e.target.closest('header')) return;\n    e.preventDefault();\n    const to = n ? new Date(at.getFullYear(), at.getMonth(), at.getDate() + n) : months(m);\n    move(to, to.getMonth() === at.getMonth() ? 0 : Math.sign(n || m));\n  });\n  input.put();\n};\n"";
";

        public const string Screens = @"const ICONS={archive:'M4 3.5L14 3.5C14.55 3.5 15 3.95 15 4.5L15 6C15 6.55 14.55 7 14 7L4 7C3.45 7 3 6.55 3 6L3 4.5C3 3.95 3.45 3.5 4 3.5ZM4 7L4 13.4C4 14.28 4.72 15 5.6 15L12.4 15C13.28 15 14 14.28 14 13.4L14 7M7.5 10L10.5 10',arrowdown:'M9 4L9 14M4.5 9.5L9 14L13.5 9.5',arrowup:'M9 14V4M4.5 8.5L9 4L13.5 8.5',ask:'M5.6 3L12.4 3C13.84 3 15 4.16 15 5.6L15 10.4C15 11.84 13.84 13 12.4 13L9 13L5.6 15.9L5.6 13C4.16 13 3 11.84 3 10.4L3 5.6C3 4.16 4.16 3 5.6 3ZM7.6 6.6C7.81 6.01 8.37 5.61 9 5.6C9.83 5.6 10.5 6.27 10.5 7.1C10.5 8.1 9 8.2 9 9.2M9 10.9h.01',back:'M14 9L4 9M8.5 4.5L4 9L8.5 13.5',bell:'M9 3a4.2 4.2 0 0 1 4.2 4.2C13.2 10.8 14.5 11.9 14.5 11.9H3.5S4.8 10.8 4.8 7.2A4.2 4.2 0 0 1 9 3ZM7.6 14.3C7.9 14.9 8.4 15.2 9 15.2S10.1 14.9 10.4 14.3',board:'M4.3 3.5H6.2A.9.9 0 0 1 7.1 4.4V13.6A.9.9 0 0 1 6.2 14.5H4.3A.9.9 0 0 1 3.4 13.6V4.4A.9.9 0 0 1 4.3 3.5ZM11.8 3.5H13.7A.9.9 0 0 1 14.6 4.4V10A.9.9 0 0 1 13.7 10.9H11.8A.9.9 0 0 1 10.9 10V4.4A.9.9 0 0 1 11.8 3.5Z',bookmark:'M5.8 3L12.2 3C12.92 3 13.5 3.58 13.5 4.3L13.5 15L9 11.9L4.5 15L4.5 4.3C4.5 3.58 5.08 3 5.8 3ZM7.2 6.2L10.8 6.2',calendar:'M4.8 4.2H13.2A1.7 1.7 0 0 1 14.9 5.9V13.1A1.7 1.7 0 0 1 13.2 14.8H4.8A1.7 1.7 0 0 1 3.1 13.1V5.9A1.7 1.7 0 0 1 4.8 4.2ZM3.2 7.7H14.8M6.3 2.8V5.2M11.7 2.8V5.2',card:'M4.4 4.3H13.6A1.6 1.6 0 0 1 15.2 5.9V12.1A1.6 1.6 0 0 1 13.6 13.7H4.4A1.6 1.6 0 0 1 2.8 12.1V5.9A1.6 1.6 0 0 1 4.4 4.3ZM2.9 7.3H15.1M5.4 10.9H8',chart:'M3 3L3 13.4C3 14.28 3.72 15 4.6 15L15 15M7 11.5L7 9.2M13.4 11.5L13.4 7.4M10.2 11.5L10.2 5',chat:'M5.6 3L12.4 3C13.84 3 15 4.16 15 5.6L15 10.4C15 11.84 13.84 13 12.4 13L9 13L5.6 15.9L5.6 13C4.16 13 3 11.84 3 10.4L3 5.6C3 4.16 4.16 3 5.6 3ZM6 6.6L12 6.6M6 9.4L9.4 9.4',check:'M4 9.5L7.3 12.8L14 5.5',checklist:'M9 5.4L15 5.4M9 12.4L15 12.4M3 5.3L4.3 6.6L6.6 3.9M3 12.3L4.3 13.6L6.6 10.9',copy:'M8.2 6.4L13.2 6.4C14.19 6.4 15 7.21 15 8.2L15 13.2C15 14.19 14.19 15 13.2 15L8.2 15C7.21 15 6.4 14.19 6.4 13.2L6.4 8.2C6.4 7.21 7.21 6.4 8.2 6.4ZM11.6 3.9C11.27 3.33 10.66 2.99 10 3L4.8 3C3.81 3 3 3.81 3 4.8L3 10C2.99 10.66 3.33 11.27 3.9 11.6',cross:'M5 5L13 13M13 5L5 13',cube:'M9 2.7L14.5 5.8L14.5 12.2L9 15.3L3.5 12.2L3.5 5.8ZM3.8 6L9 9L14.2 6M9 9L9 15',cursor:'M4.2 3.8L13.8 7.5L9.7 9.2L8 13.3ZM10.8 10.8L14 14',design:'M11 5.2L11 4.6C11 3.72 10.28 3 9.4 3L4.6 3C3.72 3 3 3.72 3 4.6L3 9.4C3 10.28 3.72 11 4.6 11L5.2 11M7 11C7 13.21 8.79 15 11 15C13.21 15 15 13.21 15 11C15 8.79 13.21 7 11 7C8.79 7 7 8.79 7 11Z',dot:'M9 9h.01M9 5.5a3.5 3.5 0 1 0 0 7a3.5 3.5 0 1 0 0-7Z',down:'M4.7 7L9 11.3L13.3 7',download:'M9 3L9 11M5.5 7.7L9 11.2L12.5 7.7M3.5 12.5L3.5 13.4C3.5 14.28 4.22 15 5.1 15L12.9 15C13.78 15 14.5 14.28 14.5 13.4L14.5 12.5',expand:'M11 3.5L14.5 3.5L14.5 7M14.5 11L14.5 14.5L11 14.5M7 14.5L3.5 14.5L3.5 11M3.5 7L3.5 3.5L7 3.5',external:'M8 4L5.1 4C4.22 4 3.5 4.72 3.5 5.6L3.5 12.9C3.5 13.78 4.22 14.5 5.1 14.5L12.4 14.5C13.28 14.5 14 13.78 14 12.9L14 10M11 3.5L14.5 3.5L14.5 7M14.2 3.8L8.5 9.5',eye:'M2.6 9C2.6 9 4.9 4.6 9 4.6C13.1 4.6 15.4 9 15.4 9C15.4 9 13.1 13.4 9 13.4C4.9 13.4 2.6 9 2.6 9ZM7.1 9C7.1 10.05 7.95 10.9 9 10.9C10.05 10.9 10.9 10.05 10.9 9C10.9 7.95 10.05 7.1 9 7.1C7.95 7.1 7.1 7.95 7.1 9Z',file:'M10 3L5.6 3C4.72 3 4 3.72 4 4.6L4 13.4C4 14.28 4.72 15 5.6 15L12.4 15C13.28 15 14 14.28 14 13.4L14 7ZM10 3L10 5.6C10 6.37 10.63 7 11.4 7L14 7',film:'M4.8 4L13.2 4C14.19 4 15 4.81 15 5.8L15 12.2C15 13.19 14.19 14 13.2 14L4.8 14C3.81 14 3 13.19 3 12.2L3 5.8C3 4.81 3.81 4 4.8 4ZM7.6 6.9L7.6 11.1L11 9Z',filter:'M3.5 5H14.5M5.5 9H12.5M7.7 13H10.3',folder:'M3 5.6C3 4.72 3.72 4 4.6 4L7.1 4L8.9 6L13.4 6C14.28 6 15 6.72 15 7.6L15 12.4C15 13.28 14.28 14 13.4 14L4.6 14C3.72 14 3 13.28 3 12.4ZM6 9.5L12 9.5',gear:'M15.5 9L15.49 9.28L15.45 9.56L15.32 9.83L14.87 10.03L14.02 10.11L13.56 10.22L13.41 10.39L13.33 10.57L13.25 10.76L13.17 10.95L13.1 11.14L13.09 11.36L13.34 11.76L13.88 12.42L14.06 12.88L13.96 13.16L13.79 13.39L13.6 13.6L13.39 13.79L13.16 13.96L12.88 14.06L12.42 13.88L11.76 13.34L11.36 13.09L11.14 13.1L10.95 13.17L10.76 13.25L10.57 13.33L10.39 13.41L10.22 13.56L10.11 14.02L10.03 14.87L9.83 15.32L9.56 15.45L9.28 15.49L9 15.5L8.72 15.49L8.44 15.45L8.17 15.32L7.97 14.87L7.89 14.02L7.78 13.56L7.61 13.41L7.43 13.33L7.24 13.25L7.05 13.17L6.86 13.1L6.64 13.09L6.24 13.34L5.58 13.88L5.12 14.06L4.84 13.96L4.61 13.79L4.4 13.6L4.21 13.39L4.04 13.16L3.94 12.88L4.12 12.42L4.66 11.76L4.91 11.36L4.9 11.14L4.83 10.95L4.75 10.76L4.67 10.57L4.59 10.39L4.44 10.22L3.98 10.11L3.13 10.03L2.68 9.83L2.55 9.56L2.51 9.28L2.5 9L2.51 8.72L2.55 8.44L2.68 8.17L3.13 7.97L3.98 7.89L4.44 7.78L4.59 7.61L4.67 7.43L4.75 7.24L4.83 7.05L4.9 6.86L4.91 6.64L4.66 6.24L4.12 5.58L3.94 5.12L4.04 4.84L4.21 4.61L4.4 4.4L4.61 4.21L4.84 4.04L5.12 3.94L5.58 4.12L6.24 4.66L6.64 4.91L6.86 4.9L7.05 4.83L7.24 4.75L7.43 4.67L7.61 4.59L7.78 4.44L7.89 3.98L7.97 3.13L8.17 2.68L8.44 2.55L8.72 2.51L9 2.5L9.28 2.51L9.56 2.55L9.83 2.68L10.03 3.13L10.11 3.98L10.22 4.44L10.39 4.59L10.57 4.67L10.76 4.75L10.95 4.83L11.14 4.9L11.36 4.91L11.76 4.66L12.42 4.12L12.88 3.94L13.16 4.04L13.39 4.21L13.6 4.4L13.79 4.61L13.96 4.84L14.06 5.12L13.88 5.58L13.34 6.24L13.09 6.64L13.1 6.86L13.17 7.05L13.25 7.24L13.33 7.43L13.41 7.61L13.56 7.78L14.02 7.89L14.87 7.97L15.32 8.17L15.45 8.44L15.49 8.72ZM7 9C7 10.1 7.9 11 9 11C10.1 11 11 10.1 11 9C11 7.9 10.1 7 9 7C7.9 7 7 7.9 7 9Z',globe:'M2.8 9C2.8 12.42 5.58 15.2 9 15.2C12.42 15.2 15.2 12.42 15.2 9C15.2 5.58 12.42 2.8 9 2.8C5.58 2.8 2.8 5.58 2.8 9ZM2.9 9L15.1 9M9 2.8C10.8 4.6 11.7 6.7 11.7 9C11.7 11.3 10.8 13.4 9 15.2C7.2 13.4 6.3 11.3 6.3 9C6.3 6.7 7.2 4.6 9 2.8Z',heart:'M9 14.6L4 9.7A3.2 3.2 0 0 1 8.5 5.1L9 5.6L9.5 5.1A3.2 3.2 0 0 1 14 9.7Z',history:'M2.8 9C2.8 12.42 5.58 15.2 9 15.2C12.42 15.2 15.2 12.42 15.2 9C15.2 5.58 12.42 2.8 9 2.8C5.58 2.8 2.8 5.58 2.8 9ZM9 5.6L9 9L11.5 10.5',home:'M3.3 8L9 3.2L14.7 8M4.8 7V14.6H13.2V7M7.4 14.6V10.7H10.6V14.6',image:'M4.8 4L13.2 4C14.19 4 15 4.81 15 5.8L15 12.2C15 13.19 14.19 14 13.2 14L4.8 14C3.81 14 3 13.19 3 12.2L3 5.8C3 4.81 3.81 4 4.8 4ZM3.4 12.3L6.7 9L9.5 11.8L11.2 10.1L14.6 13.4M10.5 7C10.5 7.5 10.9 7.9 11.4 7.9C11.9 7.9 12.3 7.5 12.3 7C12.3 6.5 11.9 6.1 11.4 6.1C10.9 6.1 10.5 6.5 10.5 7Z',inbox:'M3 10.5L4.9 4.9A1.6 1.6 0 0 1 6.4 3.8H11.6A1.6 1.6 0 0 1 13.1 4.9L15 10.5V12.9A1.6 1.6 0 0 1 13.4 14.5H4.6A1.6 1.6 0 0 1 3 12.9ZM3 10.5H6.3L7.3 12H10.7L11.7 10.5H15',lock:'M5.8 8L12.2 8C13.19 8 14 8.81 14 9.8L14 13.2C14 14.19 13.19 15 12.2 15L5.8 15C4.81 15 4 14.19 4 13.2L4 9.8C4 8.81 4.81 8 5.8 8ZM6 8L6 5.9C6 4.24 7.34 2.9 9 2.9C10.66 2.9 12 4.24 12 5.9L12 8M9 10.8L9 12.2',mail:'M4.4 4.3H13.6A1.6 1.6 0 0 1 15.2 5.9V12.1A1.6 1.6 0 0 1 13.6 13.7H4.4A1.6 1.6 0 0 1 2.8 12.1V5.9A1.6 1.6 0 0 1 4.4 4.3ZM3.2 5.3L9 9.6L14.8 5.3',mic:'M9 2.6L9 2.6C10.27 2.6 11.3 3.63 11.3 4.9L11.3 8.3C11.3 9.57 10.27 10.6 9 10.6L9 10.6C7.73 10.6 6.7 9.57 6.7 8.3L6.7 4.9C6.7 3.63 7.73 2.6 9 2.6ZM4 8.6C4 11.36 6.24 13.6 9 13.6C11.76 13.6 14 11.36 14 8.6M9 13.6L9 15.5',minus:'M4 9L14 9',moon:'M14.8 10.6A6 6 0 0 1 7.4 3.2A6 6 0 1 0 14.8 10.6Z',more:'M3.4 9a.6.6 0 1 0 1.2 0a.6.6 0 1 0-1.2 0M8.4 9a.6.6 0 1 0 1.2 0a.6.6 0 1 0-1.2 0M13.4 9a.6.6 0 1 0 1.2 0a.6.6 0 1 0-1.2 0',notes:'M5.8 3L12.2 3C13.19 3 14 3.81 14 4.8L14 13.2C14 14.19 13.19 15 12.2 15L5.8 15C4.81 15 4 14.19 4 13.2L4 4.8C4 3.81 4.81 3 5.8 3ZM7 6.4L11 6.4M7 9L11 9M7 11.6L9 11.6',pause:'M6.5 4.5V13.5M11.5 4.5V13.5',pencil:'M12 3.5L14.5 6L6.6 13.9L3.5 14.5L4.1 11.4ZM10 5.5L12.5 8',phone:'M6.3 3.2L7.7 6.3L6.2 7.7C6.9 9.3 8.2 10.7 10 11.6L11.5 10.1L14.8 11.6V13.7A1.3 1.3 0 0 1 13.4 15C7.8 14.7 3.3 10.2 3 4.6A1.3 1.3 0 0 1 4.3 3.2Z',pin:'M9 15.4C9 15.4 13.7 11.3 13.7 7.5A4.7 4.7 0 0 0 4.3 7.5C4.3 11.3 9 15.4 9 15.4ZM9 9.2a1.7 1.7 0 1 0 0-3.4a1.7 1.7 0 1 0 0 3.4Z',play:'M6 4.2V13.8L13.7 9Z',plus:'M9 3.5V14.5M3.5 9H14.5',redo:'M11.5 3.8L14.7 7L11.5 10.2M14.5 7L7.5 7C5.35 7 3.6 8.75 3.6 10.9C3.6 13.05 5.35 14.8 7.5 14.8L10.8 14.8',reload:'M14.6 7.2C13.49 4.33 10.39 2.77 7.42 3.58C4.45 4.39 2.58 7.32 3.09 10.35C3.59 13.39 6.31 15.55 9.38 15.35C12.45 15.16 14.88 12.67 15 9.6M14.8 3.7L14.8 7.2L11.3 7.2',right:'M7 4.7L11.3 9L7 13.3',search:'M3.2 8C3.2 10.65 5.35 12.8 8 12.8C10.65 12.8 12.8 10.65 12.8 8C12.8 5.35 10.65 3.2 8 3.2C5.35 3.2 3.2 5.35 3.2 8ZM11.6 11.6L15 15',send:'M9 14L9 4M4.5 8.5L9 4L13.5 8.5',sidebar:'M5.4 3.5L12.6 3.5C13.93 3.5 15 4.57 15 5.9L15 12.1C15 13.43 13.93 14.5 12.6 14.5L5.4 14.5C4.07 14.5 3 13.43 3 12.1L3 5.9C3 4.57 4.07 3.5 5.4 3.5ZM7.2 3.5L7.2 14.5',sliders:'M3 6L8.8 6M13 6L15 6M3 12L5 12M9.2 12L15 12M8.8 6C8.8 7.16 9.74 8.1 10.9 8.1C12.06 8.1 13 7.16 13 6C13 4.84 12.06 3.9 10.9 3.9C9.74 3.9 8.8 4.84 8.8 6ZM5 12C5 13.16 5.94 14.1 7.1 14.1C8.26 14.1 9.2 13.16 9.2 12C9.2 10.84 8.26 9.9 7.1 9.9C5.94 9.9 5 10.84 5 12Z',star:'M9 3L10.8 6.9L15 7.4L11.9 10.3L12.7 14.5L9 12.4L5.3 14.5L6.1 10.3L3 7.4L7.2 6.9Z',sun:'M9 12a3 3 0 1 0 0-6a3 3 0 1 0 0 6ZM9 2.3V3.4M9 14.6V15.7M2.3 9H3.4M14.6 9H15.7M4.3 4.3L5 5M13 13L13.7 13.7M13.7 4.3L13 5M5 13L4.3 13.7',table:'M4.8 4L13.2 4C14.19 4 15 4.81 15 5.8L15 12.2C15 13.19 14.19 14 13.2 14L4.8 14C3.81 14 3 13.19 3 12.2L3 5.8C3 4.81 3.81 4 4.8 4ZM3 7.4L15 7.4M7.4 7.4L7.4 14M9.8 10.7L12.5 10.7',talk:'M5.6 3L12.4 3C13.84 3 15 4.16 15 5.6L15 10.4C15 11.84 13.84 13 12.4 13L9 13L5.6 15.9L5.6 13C4.16 13 3 11.84 3 10.4L3 5.6C3 4.16 4.16 3 5.6 3ZM6.6 7.2L6.6 8.8M9 6L9 10M11.4 7.2L11.4 8.8',trash:'M3.5 5L14.5 5M7 5L7 3.9C7 3.4 7.4 3 7.9 3L10.1 3C10.6 3 11 3.4 11 3.9L11 5M5 5L5.5 13.5C5.55 14.34 6.25 15 7.1 15L10.9 15C11.75 15 12.45 14.34 12.5 13.5L13 5',undo:'M6.5 3.8L3.3 7L6.5 10.2M3.5 7L10.5 7C12.65 7 14.4 8.75 14.4 10.9C14.4 13.05 12.65 14.8 10.5 14.8L7.2 14.8',user:'M9 9.2a3 3 0 1 0 0-6a3 3 0 1 0 0 6ZM3.6 14.9C4.1 12.7 6.2 11.5 9 11.5S13.9 12.7 14.4 14.9',users:'M7 8.7a2.7 2.7 0 1 0 0-5.4a2.7 2.7 0 1 0 0 5.4ZM2.2 14.5C2.6 12.3 4.5 11.1 7 11.1S11.4 12.3 11.8 14.5M11.7 3.6a2.7 2.7 0 0 1 0 4.9M13.3 11.4C14.7 11.9 15.6 13 15.9 14.5',warning:'M9 3.2C9.5 3.2 9.9 3.5 10.2 3.9L15.1 12.5C15.6 13.4 15 14.5 13.9 14.5L4.1 14.5C3 14.5 2.4 13.4 2.9 12.5L7.8 3.9C8.1 3.5 8.5 3.2 9 3.2ZM9 7.2L9 10.2M9 12.2h.01'};
const [MOVE,DAYS]=MOVES.split('//days\n');
const SOLO=text=>{ const odd={people:'person',men:'man',women:'woman',children:'child',feet:'foot',lives:'life',knives:'knife',shelves:'shelf',leaves:'leaf'}, w=text.split(' ');
  let k=w.findIndex(x=>odd[x]); if(k>=0){ w[k]=odd[w[k]]; return w.join(' '); }
  for(k=w.length-1;k>=0;k--) if(/[a-z]{2}s$/i.test(w[k])&&!/(ss|us|is|series|species|news)$/i.test(w[k])) break;
  if(k<0) return text;
  w[k]=/(movie|cookie|pie|tie|brownie|calorie|zombie|selfie)s$/i.test(w[k])?w[k].slice(0,-1):/[^aeiou]ies$/i.test(w[k])?w[k].slice(0,-3)+'y':/(x|ch|sh|ss|zz)es$/i.test(w[k])?w[k].slice(0,-2):w[k].slice(0,-1);
  return w.join(' '); };
async function interfaces(spec){
  if(spec.button) spec={...spec,button:String(spec.button).replace(/^[\s+\u2795]+/,'')};
  if(spec.program){ if(spec.head&&spec.head.family) spec={...spec,face:['Segoe UI Variable Display, Segoe UI',HEAVY[spec.head.weight]||'Bold']}; else { const f=FACES[(spec.seed||0)%FACES.length]; spec={...spec,face:f,head:{family:f[2],weight:f[3],...(f[4]?{stretch:f[4]}:{})}}; } spec={...spec,text:{family:'Segoe UI Variable Text',weight:400}}; }
  const c=await compose({...spec,picture:null}), t=c.tools, {lch,hex,lum,ratio,clamp}=t, seed=spec.seed||0, esc=s=>String(s??'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/""/g,'&quot;');
  const H=t.faces.head, T=t.faces.text, cx=t.cx, WIDE={'50%':'ultra-condensed','62.5%':'extra-condensed','75%':'condensed','87.5%':'semi-condensed','112.5%':'semi-expanded','125%':'expanded','150%':'extra-expanded','200%':'ultra-expanded'};
  const serif=/serif|slab|garamond|bodoni|caslon|baskerville|besley|literata|petrona|piazzolla|goudy|rozha|bevan|chonburi/i.test(H.family), track=serif||parseFloat(H.stretch)>105||/expanded|exp\b/i.test(H.family)?-.02:-.045;
  try{ await document.fonts.load(`${H.weight} 100px ""${H.family}""`); }catch(e){}
  const wide=s=>{ s=String(s).replace(/\d/g,'0'); cx.save(); cx.font=`${H.weight} 100px ""${H.family}"", sans-serif`; try{ cx.letterSpacing='0px'; }catch(e){} if('fontStretch' in cx) cx.fontStretch=WIDE[H.stretch]||'normal'; const w=cx.measureText(String(s)).width+String(s).length*track*100; cx.restore(); return Math.max(20,w); };
  const fit=(s,room,most)=>{ const one=room/wide(s)*100; if(one>=most*.62) return Math.min(most,one); const w=String(s).split(/\s+/); if(w.length<2) return Math.min(most,one); let best=1e9; for(let k=1;k<w.length;k++) best=Math.min(best,Math.max(wide(w.slice(0,k).join(' ')),wide(w.slice(k).join(' ')))); return Math.min(most*.72,room/best*100); };
  const lie=(()=>{ cx.save(); cx.font=`${H.weight} 100px ""${H.family}"", sans-serif`; const m=cx.measureText('0'); cx.restore(); const A=m.fontBoundingBoxAscent/100, D=m.fontBoundingBoxDescent/100, base=(1.1-(A+D))/2+A; return [Math.max(0,base-m.actualBoundingBoxAscent/100),Math.max(0,1.1-base-m.actualBoundingBoxDescent/100)]; })();
  const STEPS=[273,182,122,81,54,36,24], step=(s,room,most)=>{ const f=fit(s,room,most); return STEPS.find(x=>x<=f*1.02)||24; };
  const icon=n=>`<svg class=""icon"" viewBox=""0 0 18 18"" aria-hidden=""true""><path d=""${ICONS[n]||ICONS.dot}""/></svg>`;
  const groups=spec.groups||[], all=groups.flatMap(g=>g.items), first=all[0]||{name:spec.headline,price:'',note:''};
  const guess=(s,l)=>{ s=String(s).toLowerCase(); for(const [k,v] of l) if(k.test(s)) return v; return null; };
  const WORDS=[[/inbox|mail|message/,'inbox'],[/calend|schedule|day|week|booking|plan/,'calendar'],[/task|to.?do|done|check/,'checklist'],[/setting|prefer|option/,'sliders'],[/people|team|customer|client|contact|user|member|guest/,'users'],[/report|chart|stat|number|insight|overview|analytic|dashboard|sales/,'chart'],[/file|doc|invoice|order|receipt|paper/,'file'],[/folder|project|archive/,'folder'],[/home|start|today/,'home'],[/note|journal|draft/,'notes'],[/board|kanban/,'board'],[/bill|pay|card|cost|price|money/,'card'],[/product|stock|part|item|room|equipment/,'cube'],[/star|favou?rite|saved/,'star'],[/help|support|faq/,'ask'],[/map|place|location|area/,'pin'],[/photo|picture|image|gallery/,'image'],[/account|profile/,'user'],[/bell|alert|notif/,'bell'],[/history|log|activity/,'history'],[/secur|password|access/,'lock']];
  const TALK=spec.words||{}, english=!spec.lang||/^en/i.test(spec.lang), tr=k=>TALK[k]||(k==='More options'?'More':k), put=(k,x)=>{ const [a,b]=tr(k).split('%'); return [a&&`'${a}'`,x,b&&`'${b}'`].filter(Boolean).join(' + '); }, told=s=>typeof s==='string'?s.replace(/@\{([^{}]+)\}/g,(_,k)=>tr(k)):s;
  const PLAINLY=[[/\b(paid|done|ok|open|active|ready|good|in stock|live|online|in use|free|approved|delivered|verified|healthy|running|signed)\b/,'good'],[/\b(late|over\w*|fail\w*|error|blocked|bad|down|cancell?ed|broken|missing|suspended|declined|banned|expired|sold out|out of \w+|run out)\b/,'bad'],[/\b(lent|rented|hired|loaned|on loan|booked|out)\b|due|soon|low|wait|pend|progress|invited|review|paused|trial|planned|repair|reserved/,'warn']];
  const ABROAD={
    fi:['maksettu|valmis|tehty|hyväksytty|aktiivinen|käytössä|toimitettu|vapaa|vapaana|saatavilla|vahvistettu|kunnossa|palautettu','myöhässä|erääntynyt|maksamatta|epäonnistui|virhe|peruttu|rikki|puuttuu|hylätty|vanhentunut|loppu','odottaa|kesken|tulossa|pian|vähissä|tauolla|huollossa|varattu|kutsuttu|lainassa|vuokralla|vuokrattu'],
    sv:['betalda?|betalt|klart?|aktiva?|godkänd|levererad|ledig|tillgänglig|bekräftad|återlämnad','försenad|sena?|obetalda?|förfallen|misslyckades|fel|avbokad|trasig|saknas|nekad|utgången|slut','väntar|pågår|snart|lågt|granskas|pausad|på lagning|reserverad|inbjuden|utlånad|uthyrd'],
    no:['betalt|ferdig|aktive?|godkjent|levert|ledig|tilgjengelig|bekreftet|returnert','forsinket|sent?|ubetalt|forfalt|feilet|feil|avlyst|ødelagt|mangler|avslått|utløpt|utsolgt','venter|pågår|snart|lavt|på pause|til reparasjon|reservert|invitert|utlånt|utleid'],
    da:['betalt|færdig|aktive?|godkendt|leveret|ledig|tilgængelig|bekræftet|returneret','forsinket|sent?|ubetalt|forfalden|fejlede|fejl|aflyst|i stykker|mangler|afvist|udløbet|udsolgt','venter|i gang|snart|lavt|på pause|til reparation|reserveret|inviteret|udlånt|udlejet'],
    de:['bezahlt|fertig|erledigt|aktiv|genehmigt|geliefert|frei|bestätigt|verfügbar|zurückgegeben','überfällig|verspätet|unbezahlt|fehlgeschlagen|fehler|storniert|abgesagt|defekt|kaputt|fehlt|abgelehnt|abgelaufen|ausverkauft','offen|ausstehend|wartet|in arbeit|bald|knapp|in prüfung|pausiert|in reparatur|reserviert|eingeladen|verliehen|ausgeliehen|vermietet'],
    nl:['betaald|klaar|gereed|actief|goedgekeurd|geleverd|vrij|bevestigd|beschikbaar|teruggebracht','te laat|verlopen|onbetaald|mislukt|fout|geannuleerd|kapot|ontbreekt|afgewezen|uitverkocht','wacht|bezig|binnenkort|bijna op|in behandeling|gepauzeerd|gereserveerd|uitgenodigd|uitgeleend|verhuurd'],
    fr:['payée?s?|terminée?|faite?|active?|approuvée?|livrée?|libre|confirmée?|disponible|rendue?','en retard|impayée?|échouée?|erreur|annulée?|cassée?|manquante?|refusée?|expirée?|épuisée?','en attente|en cours|bientôt|faible|en pause|en réparation|réservée?|invitée?|prêtée?|louée?'],
    es:['pagad[oa]|list[oa]|hech[oa]|activ[oa]|aprobad[oa]|entregad[oa]|libre|confirmad[oa]|disponible|devuelt[oa]','atrasad[oa]|vencid[oa]|impagad[oa]|fallid[oa]|error|cancelad[oa]|rot[oa]|falta|rechazad[oa]|caducad[oa]|agotad[oa]','pendiente|en curso|pronto|baj[oa]|en pausa|en reparación|reservad[oa]|invitad[oa]|prestad[oa]|alquilad[oa]'],
    it:['pagat[oa]|fatt[oa]|pront[oa]|attiv[oa]|approvat[oa]|consegnat[oa]|liber[oa]|confermat[oa]|disponibile|restituit[oa]','in ritardo|scadut[oa]|non pagat[oa]|fallit[oa]|errore|annullat[oa]|rott[oa]|manca|rifiutat[oa]|esaurit[oa]','in attesa|in corso|presto|bass[oa]|in pausa|in riparazione|riservat[oa]|invitat[oa]|prestat[oa]|noleggiat[oa]|affittat[oa]'],
    pt:['pag[oa]|pront[oa]|feit[oa]|ativ[oa]|aprovad[oa]|entregue|livre|confirmad[oa]|disponível|devolvid[oa]','atrasad[oa]|vencid[oa]|não pag[oa]|falhou|erro|cancelad[oa]|quebrad[oa]|falta|recusad[oa]|expirad[oa]|esgotad[oa]','pendente|em andamento|em breve|baix[oa]|em pausa|em conserto|reservad[oa]|convidad[oa]|emprestad[oa]|alugad[oa]'],
    pl:['zapłacon[aeoy]|opłacon[aeoy]|gotow[aeoy]|aktywn[aeoy]|zatwierdzon[aeoy]|dostarczon[aeoy]|woln[aeoy]|dostępn[aeoy]|potwierdzon[aeoy]|zwrócon[aeoy]','spóźnion[aeoy]|zaległ[aeoy]|niezapłacon[aeoy]|nieudan[aeoy]|błąd|anulowan[aeoy]|zepsut[aeoy]|brak|odrzucon[aeoy]|wygasł[aeoy]|wyprzedan[aeoy]','oczekuje|w toku|wkrótce|niski|wstrzyman[aeoy]|w naprawie|zarezerwowan[aeoy]|zaproszon[aeoy]|wypożyczon[aeoy]|wynajęt[aeoy]']
  };
  const tongue=String(spec.lang||'en').slice(0,2).toLowerCase(), STATES=[...(english?[]:(ABROAD[tongue]||[]).map((w,k)=>[new RegExp('(?<!\\p{L})('+w+')(?!\\p{L})','u'),['good','bad','warn'][k]])),...PLAINLY];
  const slug=(s,k)=>String(s||'').toLowerCase().normalize('NFKD').replace(/[\u0300-\u036f]/g,'').replace(/[^a-z0-9]+/g,'-').replace(/^-|-$/g,'')||'screen-'+(k+1), cap=s=>{ s=String(s||''); return s?s[0].toUpperCase()+s.slice(1):s; };
  const links=(spec.links&&spec.links.length?spec.links:[spec.headline]).slice(0,7), same=(a,b)=>String(a).trim().toLowerCase()===String(b).trim().toLowerCase();
  let here=links.findIndex(l=>same(l,spec.headline)); if(here<0) here=links.findIndex(l=>spec.screen==='settings'&&/setting|prefer|asetuk|einstell/i.test(l)); if(here<0) here=spec.add?-1:0;
  const watch=(()=>{ const [w,none]=String(spec.watch||'').split('|').map(x=>x.trim()); if(!w) return null; const src='(?<!\\p{L})'+w.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')+'(?!\\p{L})', re=new RegExp(src,'iu'); return {word:w,none:none||'0 '+w,src,is:v=>re.test(String(v||''))}; })();
  const top=(more='',beside=0,hot=-1)=>`<div class=""head"" style=""--em: ${((hot<0?wide(spec.headline):wide(hot?'10 '+watch.word:watch.none))/100).toFixed(2)}${beside?`; --beside: ${beside}px`:''}""><h1>${hot<0?esc(spec.headline):hot?`<span class=""n"">${hot}</span> ${esc(low(watch.word))}`:esc(watch.none)}</h1>${more}</div>`;
  const id=slug(here<0?spec.headline:links[here],here<0?links.length:here), sign=d=>`<svg class=""icon"" viewBox=""0 0 24 24"" aria-hidden=""true""><path d=""${esc(d)}""/></svg>`, entry=(l,k,on)=>`<li><a href=""#${slug(l,k)}""${on?' aria-current=""page""':''}>${spec.icons&&spec.icons[k]?sign(spec.icons[k]):''}<span data-word=""${esc(l)}"">${esc(l)}</span></a></li>`;
  const plain=links.length<2, side=()=>spec.add||plain&&!spec.bare?'':`  <nav class=""side"">
    <a class=""brand"" href=""#${slug(links[0],0)}"">${esc(spec.name)}</a>
    <ul class=""nav"">
${links.map((l,i)=>'      '+entry(l,i,i===here)).join('\n')}
    </ul>
  </nav>
`;
  const act=spec.button||tr('Add'), plus=spec.button===''?'':`<button class=""button"" data-new>${esc(act)}</button>`, find=`<label class=""input search"">${icon('search')}<input type=""search"" placeholder=""@{Search}"" aria-label=""@{Search}""></label>`;
  const ask=l=>plus?`    <dialog class=""add"" aria-label=""${esc(act)}""><form method=""dialog"" novalidate><h2>${esc(act)}</h2>${l.map(([x,n,o])=>field(x,n,o)).join('')}<div class=""ends""><button type=""button"" class=""button quiet"" data-shut>@{Cancel}</button><button class=""button"" value=""save"">@{Save}</button></div></form></dialog>
`:'';
  const field=(x,n,o)=>`<label class=""field"">${esc(x)}<span class=""input${o==='day'?' day':''}"">${o==='day'?`<button type=""button"" aria-haspopup=""dialog""></button>${icon('calendar')}<input type=""hidden"" name=""${n}"" data-day>`:Array.isArray(o)?`<select name=""${n}"">${o.map(v=>`<option${v===o.on&&v!==o[0]?' selected':''}>${esc(v)}</option>`).join('')}</select>`:`<input name=""${n}""${o==='number'?' inputmode=""decimal"" data-number':o==='mail'?' type=""email""':o?` placeholder=""${esc(o)}""`:''} autocomplete=""off"">`}</span></label>`;
  const tone=s=>guess(s,STATES), mark=s=>`<span class=""mark""${tone(s)?` style=""--tone: var(--${tone(s)})""`:''}>${esc(cap(s))}</span>`, status=i=>{ const m=(i.marks||[])[0]; return m?mark(m[1]):''; };
  const figure=s=>{ const m=/-?\d[\d\s\u00a0.,']*/.exec(String(s)); if(!m) return NaN; let n=m[0].replace(/[\s\u00a0']/g,'').replace(/[.,]$/,''); if(/,\d{1,2}$/.test(n)) n=n.replace(/\./g,'').replace(',','.'); else n=n.replace(/,/g,''); if(/\.\d{3}$/.test(n)&&!/^0\./.test(n)) n=n.replace(/\./g,''); return parseFloat(n); };
  const said=o=>n=>{ try { return n.map(d=>d.toLocaleDateString(spec.lang||'en',o).toLowerCase().replace(/\.$/,'')); } catch { return n.map(()=>'-'); } }, MONTHS=english?[]:said({month:'long'})(Array.from({length:12},(_,k)=>new Date(2024,k,15))), WEEK=english?[]:[...said({weekday:'long'})(Array.from({length:7},(_,k)=>new Date(2024,0,k+1))),...said({weekday:'short'})(Array.from({length:7},(_,k)=>new Date(2024,0,k+1)))];
  const monthOf=w=>{ const k=MONTHS.findIndex(m=>w.length>2&&(m.startsWith(w)||w.startsWith(m))); return k; };
  const dayOf=s=>{ s=String(s||'').trim().toLowerCase(); const c=/^(?:(.*?)[\s,]+)?(?:(klo|kl\.?|um|at|om|\u00e0|a las|alle|\u00e0s|o)\s*)?(\d{1,2})(?:([:.])(\d\d))?(?:\s*(?:uhr|h))?$/.exec(s); if(c&&+c[3]<24&&(c[5]||0)<60&&(c[2]||c[4]===':'||c[4]&&c[1]&&dateOf(c[1]))){ const d=c[1]?dateOf(c[1].replace(/,$/,'')):dateOf('today'); return d?d+'T'+c[3].padStart(2,'0')+':'+(c[5]||'00'):''; } return dateOf(s); };
  const dateOf=s=>{ s=String(s||'').trim().toLowerCase(); { const k=WEEK.length?WEEK.indexOf(s.replace(/\.$/,''))%7:'mon tue wed thu fri sat sun'.split(' ').findIndex(d=>/^(mon(day)?|tue(s|sday)?|wed(nesday)?|thu(rs?|rsday)?|fri(day)?|sat(urday)?|sun(day)?)\.?$/.test(s)&&s.startsWith(d)); if(s&&k>=0){ const n=new Date(), d=new Date(n.getFullYear(),n.getMonth(),n.getDate()+(k+1-(n.getDay()||7)+7)%7); return `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}`; } } s=s.replace(/^(mon|tue|wed|thu|fri|sat|sun)[a-z]*\.?,?\s+/,''); if(WEEK.length) s=s.replace(new RegExp('^('+WEEK.map(w=>w.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')).join('|')+')[a-z\u00e4\u00f6]*\\.?,?\\s+(?=\\d)','u'),'').replace(/^(\d{1,2})\.?\s+(?:de\s+)?(\p{L}{3,})\.?(?=\s|$)/u,(all,n,w)=>{ const k=monthOf(w); return k<0?all:n+'.'+(k+1)+'.'; }).replace(/^(\d{1,2}\.\d{1,2}\.)\s+(?:de\s+)?(?=\d{4}$)/,'$1'); const now=new Date(), iso=d=>`${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}`, word={today:0,tomorrow:1,yesterday:-1,[tr('Today').toLowerCase()]:0,[tr('Tomorrow').toLowerCase()]:1,[tr('Yesterday').toLowerCase()]:-1}[s], MON='jan feb mar apr may jun jul aug sep oct nov dec'.split(' ');
    if(word!=null) return iso(new Date(now.getFullYear(),now.getMonth(),now.getDate()+word));
    let m, d, mo, y; if(m=/^(\d{4})-(\d\d)-(\d\d)$/.exec(s)) return s;
    if(m=/^(\d{1,2})\.?\s+([a-z]{3})[a-z]*\.?,?(?:\s+(\d{4}))?$/.exec(s)) [d,mo,y]=[+m[1],MON.indexOf(m[2]),+m[3]]; else if(m=/^([a-z]{3})[a-z]*\.?\s+(\d{1,2})(?:,?\s+(\d{4}))?$/.exec(s)) [d,mo,y]=[+m[2],MON.indexOf(m[1]),+m[3]]; else if(m=/^(\d{1,2})\.(\d{1,2})\.(\d{4})?$/.exec(s)) [d,mo,y]=[+m[1],m[2]-1,+m[3]]; else return '';
    if(mo<0||mo>11||d<1||d>31) return '';
    const near=[-1,0,1].map(k=>new Date(now.getFullYear()+k,mo,d)).sort((a,b)=>Math.abs(a-now)-Math.abs(b-now))[0]; return iso(y?new Date(y,mo,d):near); };
  const DATE=/\b(mon|tue|wed|thu|fri|sat|sun|jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec|today|yesterday|tomorrow|ago|now)|\d{1,2}[:.\/]\d\d\b|\b(19|20)\d\d\b/i, MONEY=/[€$£¥]|\b(eur|usd|gbp|sek|nok|dkk|kr)\b/i;
  const person=s=>/^\p{Lu}[\p{L}'-]+(\s\p{Lu}[\p{L}.'-]*){1,2}$/u.test(String(s).trim());
  const lines=k=>s=>String(s||'').split(/\s*\/\s*(?!\d)/).map(x=>x.trim()).filter(Boolean).slice(0,k);
  const day=(()=>{ const f=s=>{ const m=/(\d{1,2})[:.](\d\d)\s*(?:-|to|\u2013)?\s*(?:(\d{1,2})[:.](\d\d))?/.exec(s||''); return m?[+m[1]+m[2]/60,m[3]?+m[3]+m[4]/60:+m[1]+m[2]/60+1]:null; }; return f; })();
  const grid=()=>{
    let cols=(spec.columns||[]).slice(0,7), rows;
    const raw=cols.length>1&&all.filter(i=>(i.cells||[]).length===cols.length).length>=all.length*.6;
    if(raw) rows=all.map(i=>cols.map((_,k)=>(i.cells||[])[k]||''));
    else { const st=all.some(i=>(i.marks||[]).length); if(cols.length<3) cols=[tr('Name'),tr('Details'),...(st?[tr('Status')]:[]),tr('Amount')]; else cols=[cols[0],cols[1],...(st?[cols[2]]:[]),cols[cols.length-1]]; rows=all.map(i=>[i.name,i.note,...(st?[((i.marks||[])[0]||['',''])[1]]:[]),i.price]); if(!all.some(i=>i.note)){ cols.splice(1,1); rows.forEach(r=>r.splice(1,1)); } }
    rows.forEach(r=>r.forEach((v,k)=>{ if(/^[\s\-\u2013\u2014]*$/.test(String(v))) r[k]=''; }));
    const kind=cols.map((h,k)=>{ const v=rows.map(r=>r[k]).filter(Boolean), part=f=>v.length?v.filter(f).length/v.length:0, few=new Set(v.map(x=>x.toLowerCase())).size;
      if(part(x=>/^-?\d+([.,]\d+)?\s*%$/.test(x))>.7) return 'part';
      if(part(x=>/^-?\d+([.,]\d+)?(\s*[;,]\s*-?\d+([.,]\d+)?){4,}$/.test(x))>.7) return 'run';
      if(part(x=>/^\S+@\S+\.\S+$/.test(x))>.7) return 'mail';
      if(/role|access|permission|rooli|rolle/i.test(h)&&few<=6) return 'role';
      if(k&&(/status|state|tila/i.test(h)||h.toLowerCase().includes(tr('Status').toLowerCase())||part(tone)>.55&&few<=7)&&part(x=>x.length<22)>.8) return 'state';
      if(part(x=>MONEY.test(x)&&/\d/.test(x))>.6) return 'money';
      if(k&&part(x=>/^[-+]?[\d\s.,]+(\s?\p{L}{1,3})?$/u.test(x)&&!DATE.test(x)&&!dayOf(x))>.7) return 'num';
      if(part(x=>DATE.test(x)&&!MONEY.test(x)&&/\d|day|now/i.test(x)||dayOf(x))>.6) return 'date';
      if(k===0&&(/customer|client|user|member|person|owner|guest|patient|contact|student|driver|name|people/i.test(h)&&part(person)>.6||part(person)>.8)) return 'who';
      return k?'text':'name'; });
    let mail=''; if(kind[0]==='who'){ const m=kind.indexOf('mail'); if(m>0){ mail=cols[m]; rows.forEach(r=>{ r[0]=[r[0],r[m]]; r.splice(m,1); }); cols.splice(m,1); kind.splice(m,1); } }
    const auto=cols.map((h,k)=>{ if(!k||kind[k]!=='date'||!/\b(last|seen|updated?|changed?|checked|edited|modified|created|added|joined|viimeksi|n\u00e4hty|p\u00e4ivitetty|muutettu|lis\u00e4tty|tarkistettu|zuletzt|ge\u00e4ndert|erstellt|aktualisiert)\b/i.test(h)) return null;
      const v=rows.map(r=>r[k]).filter(Boolean), had=x=>v.find(y=>x.test(y)), word=had(/^(never|ei koskaan|nie)$/i)||had(/^(now|just now|today|nyt|t\u00e4n\u00e4\u00e4n|jetzt|heute)$/i); return word||(v.length&&v.filter(x=>/^\d{1,2}[:.]\d\d$/.test(x)).length>v.length*.5?true:null); });
    return {cols,rows,kind,mail,auto};
  };
  const run=v=>{ const n=v.split(/[;,]\s*/).map(x=>parseFloat(x)).filter(x=>!isNaN(x)), a=Math.min(...n), b=Math.max(...n); return `<svg class=""run"" viewBox=""0 0 96 30"" role=""img"" aria-label=""${esc(v)}""><path d=""${n.map((y,k)=>`${k?'L':'M'}${(2+k/(n.length-1)*92).toFixed(1)} ${(27-(y-a)/((b-a)||1)*24).toFixed(1)}`).join('')}""/></svg>`; };
  const shown=v=>{ v=String(v??''); const f=/^(.{8,})(.{4}\.[a-z0-9]{2,5})$/i.exec(v); if(f&&!/\s/.test(f[2])&&/[a-z]/i.test(f[2].split('.')[1])) return `<span class=""file""><span>${esc(f[1])}</span><span>${esc(f[2])}</span></span>`; return /^([A-Z]{2}\d{2}[A-Z0-9]{8,30}|\d{9,22})$/.test(v)?`<span class=""groups"">${v.match(/.{1,4}/g).map(x=>`<span>${x}</span>`).join('')}</span>`:esc(v); };
  const cell=(k,v)=>k==='who'?`<td><span class=""who"">${shown(Array.isArray(v)?v[0]:v)}${Array.isArray(v)?`<small>${esc(v[1])}</small>`:''}</span></td>`:k==='state'?`<td data-state data-is=""${esc(String(v||'').toLowerCase())}"">${v?mark(v):''}</td>`:k==='money'||k==='num'?`<td class=""end"">${esc(v)}</td>`:k==='part'?`<td><span class=""part""><i style=""--v: ${parseFloat(v)||0}""></i><span class=""num"">${esc(v)}</span></span></td>`:k==='run'?`<td>${run(v)}</td>`:k==='role'?`<td><button class=""role"" data-role>${esc(v)}</button></td>`:k==='name'?`<td>${shown(v)}</td>`:k==='date'?`<td class=""num"">${esc(v)}</td>`:`<td class=""soft"">${shown(v)}</td>`;
  const many=(()=>{ const w=(here<0?spec.headline:links[here])||spec.headline; return w.toLowerCase(); })();
  const counted=n=>{ if(!english) return put('% in total',n); const one=SOLO(many); return one===many?`${n} + ${JSON.stringify(' '+many)}`:`${n} + (${n} === 1 ? ${JSON.stringify(' '+one)} : ${JSON.stringify(' '+many)})`; };
  const grouped=v=>{ let l=[...new Set(v.filter(Boolean).map(x=>String(x).toLowerCase()))]; if(l.filter(x=>/\d/.test(x)).length>1) l=l.filter(x=>!/\d/.test(x)); if(watch) l=[watch.word.toLowerCase(),...l.filter(x=>!watch.is(x))]; return l.slice(0,5); };
  const fresh=(picks,fin)=>picks.find(x=>!/bad|good/.test(tone(x))&&x!==fin)||picks.find(x=>tone(x)!=='bad'&&x!==fin)||picks[0]||'', usual=(roles,k,rows=grid().rows)=>roles.map(r=>[r,rows.filter(x=>x[k]===r).length]).sort((a,b)=>b[1]-a[1])[0]?.[0];
  const DUEWORD=/\b(?:due|back|return\w*|until|till|deadline|expir\w*|ends?|valid|pay by|best before)\b|palaut|er\u00e4p|viimeist|voimassa|m\u00e4\u00e4r\u00e4|takaisin|\u00e5ter|f\u00f6rfal|senast|tillbaka|g\u00e4ller|retur|forfal|frist|senest|tilbag|tilbak|gyldig|udl\u00f8b|utl\u00f8p|f\u00e4llig|r\u00fcckgabe|zur\u00fcck|\bbis\b|ablauf|g\u00fcltig|terug|verval|uiterlijk|geldig|\btot\b|\u00e9ch\u00e9ance|limite|jusqu|devol|vence|l\u00edmite|hasta|caduc|restitu|scad|\bentro\b|\bfino\b|\bat\u00e9\b|prazo|zwrot|termin|wa\u017cn|wygas/i;
  const LATEWORD=/\b(?:late|overdue|past due|expired?)\b|my\u00f6h|er\u00e4\u00e4nty|vanhentun|f\u00f6rsena|\bsena?\b|f\u00f6rfall|utg\u00e5ng|forsink|forfal|utl\u00f8p|udl\u00f8b|\u00fcberf\u00e4llig|versp\u00e4tet|abgelaufen|te laat|verlopen|retard|\u00e9chu|expir|retras|atras|vencid|caduc|ritardo|scadut|sp\u00f3\u017anion|po terminie|zaleg\u0142|wygas\u0142/i, EVERWORD=/expir|vanhentun|utg\u00e5ng|utl\u00f8p|udl\u00f8b|abgelaufen|caduc|wygas\u0142/i;
  const FREEWORD=/^(?:free|available|in stock|on the shelf|in|vapaa|vapaana|saatavilla|hyllyss\u00e4|paikalla|ledig|tillg\u00e4nglig|inne|tilgjengelig|tilg\u00e6ngelig|hjemme|frei|verf\u00fcgbar|da|vrij|beschikbaar|libre|disponible|liber[oa]|disponibile|livre|dispon\u00edvel|woln[aeoy]|dost\u0119pn[aeoy])$/i;
  const low=s=>{ s=String(s||''); return /^\p{Lu}\p{Ll}/u.test(s)&&(tongue!=='de'||/(ig|et|en|t)$/.test(s))?s[0].toLowerCase()+s.slice(1):s; };
  const lives=(g,people)=>{ const s=g.kind.indexOf('state'), r=g.kind.indexOf('role'), f=s>0?s:r, days=g.kind.map((k,i)=>k==='date'&&!g.auto[i]&&g.rows.some(v=>v[i])&&g.rows.every(v=>!v[i]||dayOf(v[i]))), dated=days.some(Boolean), timed=days.map((d,i)=>d&&g.rows.some(v=>dayOf(v[i]).length>10));
    const due=(()=>{ if(!watch||s<0||people||!LATEWORD.test(watch.word)) return -1; const l=[...days.keys()].filter(i=>days[i]), k=l.find(i=>DUEWORD.test(g.cols[i])); return k!=null?k:l.length>1?l[l.length-1]:-1; })(), ever=due>0&&EVERWORD.test(watch.word), ends=v=>{ const d=dayOf(v); return d?+new Date(d.length>10?d:d+'T23:59:59'):Infinity; };
    const free=(()=>{ if(s<0||people) return null; const w=g.rows.map(x=>x[s]).find(x=>FREEWORD.test(String(x).trim())); if(!w) return null; const at=g.rows.filter(x=>same(x[s],w)), none=[...g.cols.keys()].filter(i=>i&&i!==s&&at.every(x=>!x[i])&&g.rows.some(x=>x[i])); return none.length&&at.length<g.rows.length?{word:String(w).trim().toLowerCase(),none}:null; })();
    const past=x=>due>0&&ends(x[due])<Date.now()&&!(free&&same(x[s],free.word))&&!(spec.done&&same(x[s],spec.done))&&(ever||tone(x[s])!=='good'), heat=x=>x.some(c=>watch.is(Array.isArray(c)?c[0]:c))||past(x)?1:0, hot=watch?g.rows.sort((a,b)=>heat(b)-heat(a)||(due>0?ends(a[due])-ends(b[due])||0:0)).filter(heat).length:-1, picks=grouped(f>0?g.rows.map(x=>x[f]):[]), m=g.kind.lastIndexOf('money'), good=picks.find(x=>tone(x)==='good'), roles=r>0?[...new Set(g.rows.map(x=>x[r]).filter(Boolean))]:[], hide=[...g.cols.keys()].filter(k=>k&&k!==f&&k!==(m>0?m:g.cols.length-1));
    const running=picks.find(x=>!(watch&&watch.is(x))&&tone(x)!=='good'&&!(free&&same(x,free.word))&&!same(x,spec.done||''))||''; if(due>0) g.rows.forEach(x=>{ if(x[due]&&(watch.is(x[s])||/\d/.test(x[s]))) x[s]=cap(running); });
    const fin=s>0&&!people?String(spec.done||(watch&&good)||'').trim().toLowerCase():'', one=free?cap(!spec.done?tr('Returned'):english&&!/^mark\b/i.test(spec.done)?'Mark '+low(spec.done):spec.done):!fin?'':fin==='done'?tr('Done'):!spec.lang||/^en/i.test(spec.lang)?'Mark '+fin:cap(fin), end=free?free.word:fin||good, over=v=>tone(v)==='good'||String(v).trim().toLowerCase()===fin, asks1=v=>one&&!over(v)&&(spec.done||watch.is(v)); if(fin&&!free&&!picks.includes(fin)) picks.push(fin);
    const strip=picks.length>(watch?0:1), out=free?(spec.button?act:tr('Give out')):'', asked=free?free.none.filter(i=>!(days[i]&&i!==due&&free.none.filter(k=>days[k]).length>1)):[], from=free?free.none.find(i=>!asked.includes(i)):null, till=due>0?due:asked.find(i=>days[i]);
    const span=(()=>{ if(!free||till==null) return 0; const start=from!=null?from:-1, l=start<0?[]:g.rows.map(x=>x[start]&&x[till]?new Date(dayOf(x[till]).length>10?dayOf(x[till]):dayOf(x[till])+'T00:00')-new Date(dayOf(x[start]).length>10?dayOf(x[start]):dayOf(x[start])+'T00:00'):0).filter(x=>x>0).sort((a,b)=>a-b); return l.length?Math.round(l[l.length>>1]/6e4):timed[till]?240:20160; })();
    const rests=[...new Set([fin,free&&free.word,...(ever?[]:g.rows.map(x=>String(s>0?x[s]:'').toLowerCase()).filter(x=>tone(x)==='good'))].filter(Boolean))], told1=due>0?(ever?cap(watch.word):english?'% '+low(watch.word):tr('% late')):'';
    return {s,r,f,days,dated,timed,due,ever,free,hot,picks,m,good,roles,hide,running,fin,one,end,asks1,strip,out,asked,from,till,span,rests,told1}; };
  const records=people=>{ const g=grid(), {s,r,f,days,dated,timed,due,ever,free,hot,picks,m,good,roles,hide,running,fin,one,end,asks1,strip,out,asked,from,till,span,rests,told1}=lives(g,people);
    const box=(name,l)=>`    <dialog class=""add${name}"" aria-label=""${esc(name?out:act)}""><form method=""dialog"" novalidate><h2>${name?'':esc(free?tr('Add'):act)}</h2>${l.map(([x,n,o,k])=>o==='moment'?`<div class=""pair"">${field(x,n,'day')}<label class=""field"">${esc(tr('Time'))}<span class=""input""><input name=""${n}t"" data-time inputmode=""numeric"" autocomplete=""off""></span></label></div>`:field(x,n,o)).join('')}<div class=""ends""><button type=""button"" class=""button quiet"" data-shut>@{Cancel}</button><button class=""button"" value=""save"">${name?esc(out):'@{Save}'}</button></div></form></dialog>
`;
    const WIDTH={who:230,name:170,text:140,state:112,role:120,money:112,num:112,part:176,run:140,date:124,mail:220}, room=g.kind.map((k,i)=>Math.max(k==='date'&&timed[i]?150:WIDTH[k]||130,/money|num/.test(k)?String(g.cols[i]).length*7+44:0)), last=['run','part','text','mail','date','num','role','money','state'], vital=k=>g.kind[k]==='text'&&g.rows.filter(x=>person(x[k])).length>g.rows.filter(x=>x[k]).length*.6, gone=[...g.cols.keys()].slice(1).sort((a,b)=>vital(a)-vital(b)||last.indexOf(g.kind[a])-last.indexOf(g.kind[b])||b-a), narrow=[]; { let w=88+(one?Math.max(one.length,out.length)*9+62:0)+room.reduce((a,b)=>a+b,0); for(const k of gone.slice(0,-1)){ narrow.push(`@container (max-width: ${w}px) { :is(th, td):nth-child(${k+2}) { display: none; } }`); w-=room[k]; } }
    return {html:side()+`  <main class=""main records"">
    ${top((watch&&!strip?`<p class=""count""></p>`:'')+find+(free?'':plus),(plus&&!free?356:196)+(watch&&!strip?Math.round(String(g.rows.length+' '+many).length*12+32):0),hot)}
${strip?`    <div class=""strip pick"" role=""group"" aria-label=""@{Show}"">${[tr('All'),...picks].map((x,k)=>`<button aria-pressed=""${!k}"" data-only=""${k?esc(x):''}"">${esc(cap(x))}<span></span></button>`).join('')}</div>
`:''}    <div class=""fit""><table>
      <thead><tr><th class=""ticks""><input class=""tick"" type=""checkbox"" aria-label=""@{All}""></th>${g.cols.map((x,k)=>`<th${/money|num/.test(g.kind[k])?' class=""end""':''}><button>${esc(x)}</button></th>`).join('')}<th class=""acts""></th></tr></thead>
      <tbody>
${g.rows.map(x=>`        <tr><td class=""ticks""><input class=""tick"" type=""checkbox"" aria-label=""${esc(Array.isArray(x[0])?x[0][0]:x[0])}""></td>${x.map((v,k)=>days[k]?`<td class=""num"" data-day=""${dayOf(v)}"">${esc(v)}</td>`:cell(g.kind[k],v)).join('')}<td class=""acts"">${one?`<button class=""button quiet one""${(free?!same(x[s],free.word):asks1(x[s]))?'':' hidden'}>${esc(one)}</button>`:''}${out?`<button class=""button quiet one"" data-out${same(x[s],free.word)?'':' hidden'}>${esc(out)}</button>`:''}<button class=""button bare"" aria-label=""@{More options}"">${icon('more')}</button></td></tr>`).join('\n')}
      </tbody>
${(watch||strip)&&m<1?'':`      <tfoot><tr><td class=""ticks""></td>${g.cols.map((c,k)=>k===0&&!watch?'<td><span class=""count""></span></td>':k===m?'<td class=""end""><span class=""sum""></span></td>':'<td></td>').join('')}<td class=""acts""></td></tr></tfoot>
`}    </table></div>
    <div class=""empty"" hidden><h2>@{Nothing found}</h2><button class=""button quiet"">@{Show all}</button></div>
${free&&plus?`    <p class=""more""><button class=""button quiet"" data-new>@{Add}</button></p>
`:''}    <div class=""menu"" popover><div class=""facts""></div>${out?`<button data-lend>${esc(out)}</button>`:''}${end&&s>0?`<button data-to=""${esc(end)}"">${esc(free?one:tr('Mark as %').replace('%',end))}</button>`:''}${roles.map(x=>`<button data-role=""${esc(x)}"">${esc(x)}</button>`).join('')}<button class=""danger"" data-gone>${people?'@{Remove}':'@{Delete}'}</button></div>
    <div class=""bulk"" hidden><span>${tr('% chosen').replace('%','<b class=""many""></b>')}</span>${end&&s>0?`<button class=""button quiet"" data-to=""${esc(end)}"">${esc(free?one:tr('Mark as %').replace('%',end))}</button>`:''}<button class=""button quiet"" data-gone>${people?'@{Remove}':'@{Delete}'}</button><button class=""button bare"" aria-label=""@{Cancel}"">${icon('cross')}</button></div>
${free&&plus?box(' lend',asked.map(k=>[g.cols[k],'f'+k,days[k]?timed[k]?'moment':'day':g.kind[k]==='num'||g.kind[k]==='money'?'number':''])):''}${plus&&box('',g.cols.map((x,k)=>[x,g.kind[k],k]).filter(x=>!/run|part/.test(x[1])&&!g.auto[x[2]]&&!(free&&(x[2]===s||free.none.includes(x[2])))).slice(0,5).flatMap(([x,q,k])=>[[x,'f'+k,/state|role/.test(q)&&(q==='role'?roles:picks).length>1?(q==='role'?Object.assign([...roles],{on:usual(roles,k)}):Object.assign(picks.map(cap),{on:cap(fresh(picks,fin))})):q==='money'||q==='num'?'number':days[k]?timed[k]?'moment':'day':''],...(k===0&&g.mail?[[g.mail,'mail','mail']]:[])]))}  </main>
`,css:`
${dated?`.input.day { gap: 0; padding: 0; }
.input.day button { flex: 1; min-height: 50px; margin-right: -50px; padding: 0 50px 0 16px; border-radius: inherit; text-align: left; }
.input.day .icon { margin-right: 16px; color: var(--soft); pointer-events: none; }
.month { width: min(334px, 100vw - 16px); padding: 12px; }
.month header { display: flex; align-items: center; padding-left: 13px; }
.month header b { flex: 1; font-weight: 600; }
.month button { display: grid; place-items: center; min-width: 0; min-height: 0; padding: 0; text-align: center; }
.month header button { width: 44px; height: 44px; color: var(--soft); }
.month svg { width: 18px; height: 18px; fill: none; stroke: currentColor; stroke-width: 1.6; stroke-linecap: round; stroke-linejoin: round; }
.month .week, .month .days { display: grid; grid-template-columns: repeat(7, 1fr); text-align: center; }
.month .week { padding: 4px 0; color: var(--soft); font-size: 13.5px; }
.month .days { grid-auto-rows: 44px; min-height: 264px; font-variant-numeric: tabular-nums; }
.month .days button { position: relative; width: 42px; height: 42px; margin: auto; border-radius: 50%; }
.month .days [aria-current] { font-weight: 700; }
.month .days [aria-current]::after { content: """"; position: absolute; bottom: 6px; width: 4px; height: 4px; border-radius: 50%; background: currentColor; }
.month .days [aria-pressed=true] { background: var(--press); color: var(--on-press); font-weight: 700; }
@media (hover: hover) { .month button:hover { background: var(--fill); } .month .days [aria-pressed=true]:hover { background: var(--press); } }
`:''}${watch?`.head h1 { flex: none; align-self: baseline; min-width: 0; margin-right: auto; white-space: nowrap; }
.head .n { font: inherit; letter-spacing: inherit; }
.head h1:has(+ .count) { margin-right: 0; }
.head .count { flex: none; align-self: baseline; margin: 0 auto 0 0; color: var(--soft); font-size: 24px; white-space: nowrap; }
@media (max-width: 760px) { .head .count { order: 1; flex-basis: 100%; margin-top: -16px; } .head .button { order: 2; } }
`:''}.pick { margin-top: 32px; }
.pick button > span { margin-left: .5em; color: var(--soft); font-variant-numeric: tabular-nums; }
.pick [aria-pressed=true] > span { color: inherit; opacity: .75; }
${free&&plus?`.more { margin-top: 24px; }
`:''}.fit { container-type: inline-size; margin-top: 24px; }
@media (min-width: 761px) {
  ${narrow.join('\n  ')}
}
.fit table { width: calc(100% + 30px); margin-left: -30px; }
.ticks { width: 30px; padding-right: 0; border: 0; }
.ticks .tick { display: block; transition: opacity .12s; }
@media (hover: hover) {
  .ticks .tick { opacity: 0; }
  :is(tr:hover, table:has(.tick:checked)) .tick, .tick:focus-visible { opacity: 1; }
}
.acts { width: 46px; padding: 0; text-align: right; white-space: nowrap; }
.acts .bare { min-width: 40px; min-height: 40px; margin-right: -10px; color: var(--soft); }
.acts .one { min-height: 40px; margin-right: 8px; padding: 0 16px; font-size: 13.5px;${out?` min-width: ${Math.round(Math.max(one.length,out.length)*8+34)}px;`:''} }
.facts { display: none; }
td.end + td:not(.acts), th.end + th:not(.acts) { padding-left: 24px; }
td:nth-child(2) { font-size: 16px; font-weight: 600; letter-spacing: -.01em; }
td.ticks { font-size: 0; }
tbody tr { position: relative; z-index: 0; transition: opacity .16s; }
tbody td:first-child::before { content: """"; position: absolute; z-index: -1; inset: 0 -14px 0 -10px; border-radius: var(--r); }
tbody tr:has(.tick:checked) td:first-child::before { background: var(--fill); }
.role { min-height: 40px; margin-left: -12px; padding: 0 12px; border-radius: var(--r); }
.role::after { content: """"; display: inline-block; width: 7px; height: 7px; margin: 0 2px 3px 8px; border: solid currentColor; border-width: 0 1.6px 1.6px 0; rotate: 45deg; }
tfoot td { border-color: var(--ink); }
tfoot .count, tfoot .sum { font-size: 16px; font-weight: 700; white-space: nowrap; }
tfoot .end .rolls { justify-content: flex-end; }
.bulk { position: fixed; z-index: 5; left: 50%; bottom: 28px; display: flex; align-items: center; gap: 8px; padding: 8px 8px 8px 24px; border-radius: calc(var(--r) + 8px); background: var(--ink); color: var(--ground); font-weight: 600; translate: -50% 0; animation: rise .3s var(--out); }
.bulk > span, .bulk > .quiet { align-self: baseline; }
.bulk > span { display: flex; align-items: baseline; gap: 8px; margin-right: 16px; }
.bulk .quiet { background: color-mix(in srgb, var(--ground) 18%, transparent); color: inherit; }
@keyframes rise { from { opacity: 0; translate: -50% 26px; } }
@media (hover: hover) { tbody tr:hover td:first-child::before { background: var(--fill); } .role:hover { background: var(--fill-more); } }
@media (max-width: 760px) {
  .pick { margin-top: 16px; }
  table, tfoot { display: block; }
  tbody { display: grid; grid-template-columns: minmax(0, 1fr) repeat(${Math.max(1,g.cols.length-1-hide.length)}, auto); column-gap: 16px; }
  tfoot td:empty { display: none; }
  thead, .ticks, .acts .one, ${hide.map(k=>`tbody td:nth-child(${k+2})`).join(', ')||'.none'} { display: none; }
  .fit table { width: 100%; margin: 0; }
  tbody tr { position: relative; display: grid; grid-column: 1 / -1; grid-template-columns: subgrid; align-items: center; min-height: 66px; padding-right: 20px; border-top: 1px solid var(--line); }
  tbody tr::after { content: """"; position: absolute; right: 3px; top: 50%; width: 8px; height: 8px; margin-top: -4px; border: solid var(--soft); border-width: 1.6px 1.6px 0 0; rotate: 45deg; }
  tbody .acts, .acts .bare { position: absolute; inset: 0; width: 100%; height: 100%; margin: 0; }
  .acts .bare { opacity: 0; }
  .role { position: relative; z-index: 1; }
  .menu { inset: auto 0 0 !important; width: 100%; max-width: none; padding: 24px 16px max(16px, env(safe-area-inset-bottom)); border-radius: calc(var(--r) + 10px) calc(var(--r) + 10px) 0 0; opacity: 1; scale: 1; translate: 0 100%; transition: translate .3s var(--out), display .3s allow-discrete, overlay .3s allow-discrete; }
  .menu:popover-open { translate: 0 0; }
  .menu:not(:popover-open) { transition-duration: .2s; }
  @starting-style { .menu:popover-open { opacity: 1; scale: 1; translate: 0 100%; } }
  .menu::backdrop { background: var(--veil); opacity: 0; transition: opacity .24s ease-out, display .24s allow-discrete, overlay .24s allow-discrete; }
  .menu:popover-open::backdrop { opacity: 1; }
  @starting-style { .menu:popover-open::backdrop { opacity: 0; } }
  .menu button { justify-content: center; min-height: 50px; font-weight: 600; }
  .menu :is([data-to], [data-lend]) { background: var(--press); color: var(--on-press); }
  .facts:has(*) { display: block; }
  .facts h2 { padding-right: 24px; }
  .facts dl { margin: 16px 0 24px; }
  .facts dl > div { display: flex; justify-content: space-between; gap: 24px; padding: 12px 0; border-top: 1px solid var(--line); }
  .facts dt { color: var(--soft); }
  .facts dd { text-align: right; }
  tfoot tr { display: flex; align-items: center; gap: 16px; min-height: 66px; border-top: 1px solid var(--line); }
  td { height: auto; padding: 0; border: 0; }
  td:nth-child(2) { flex: 1; min-width: 0; }
  .bulk { bottom: 84px; }
}
`,js:`${watch?`const LATE = new RegExp(${JSON.stringify(watch.src)}, 'iu');
`:''}${dated?DAYS:''}keep($('tbody', main));
${dated?`showDays(main);
$$('dialog.add [data-day]', main).forEach(calendar);
`:''}const body = $('tbody', main), heads = $$('th:not(.ticks, .acts)', main), search = $('.search input', main), picks = $('.pick', main), menu = $('.menu', main), bulk = $('.bulk', main), count = $('.count', main), sum = $('.sum', main);
const number = s => { let n = (s.match(/-?\\d[\\d\\s\\u00a0.,']*/) || [''])[0].replace(/[\\s\\u00a0']/g, '').replace(/[.,]$/, ''); n = /,\\d{1,2}$/.test(n) ? n.replace(/\\./g, '').replace(',', '.') : n.replace(/,/g, ''); return parseFloat(n); };
const value = (row, k) => { const s = row.cells[k + 1].textContent.trim(), n = number(s); return ${dated?'row.cells[k + 1].dataset.day || ':''}(heads[k].classList.contains('end') || /%$/.test(s) ? n || 0 : s.toLowerCase()); };
const now = r => { const c = $('[data-state]', r); return c ? c.dataset.is ?? c.textContent.trim().toLowerCase() : ''; };
const hot = r => ${watch?`'late' in r.dataset || LATE.test(($('[data-state]', r) || r).textContent)`:'false'};
const fits = (r, only) => !only || ${watch?`(only === ${JSON.stringify(watch.word.toLowerCase())} ? hot(r) : !hot(r) && [...r.cells].slice(1, -1).some(c => (c.dataset.is ?? c.textContent).trim().toLowerCase() === only))`:`[...r.cells].slice(1, -1).some(c => (c.dataset.is ?? c.textContent).trim().toLowerCase() === only)`};
const shown = () => [...body.rows].filter(r => !r.hidden), chosen = () => $$('.tick:checked', body).map(t => t.closest('tr'));
const tally = () => {
  const rows = shown();
${watch?`  const all = [...body.rows], many = all.filter(hot).length, title = $('h1', main);
  title.parentElement.style.setProperty('--em', many ? ${(wide('10 '+watch.word)/100).toFixed(2)} : ${(wide(watch.none)/100).toFixed(2)});
  if (many && $('.n', title)) roll($('.n', title), many);
  else title.innerHTML = many ? '<span class=""n"">' + many + '</span> ' + ${JSON.stringify(low(watch.word))} : ${JSON.stringify(watch.none)};
  if (count) roll(count, ${counted('all.length')});`:`  if (count) roll(count, ${counted('rows.length')});`}
  if (picks) $$('button', picks).forEach(b => roll(b.lastElementChild, [...body.rows].filter(r => fits(r, b.dataset.only)).length));
  if (sum) { const cells = rows.map(r => r.cells[${m+1}].textContent.trim()), like = cells[0] || '', cents = cells.some(c => /[.,]\\d\\d(\\D|$)/.test(c)), total = say(cells.reduce((a, c) => a + (number(c) || 0), 0), cents ? 2 : 0); roll(sum, like.replace(/-?\\d[\\d\\s\\u00a0.,']*\\d|\\d/, total)); }
  $('table', main).hidden = !rows.length;
  $('.empty', main).hidden = Boolean(rows.length);
};
const mind = () => { const n = chosen().length; bulk.hidden = !n; if (n) roll($('.many', bulk), n); $('th .tick', main).checked = n > 0 && n === shown().length; };
const filter = () => {
  const q = search.value.trim().toLowerCase(), only = picks ? $('[aria-pressed=true]', picks).dataset.only : '';
  [...body.rows].forEach(r => { r.hidden = !r.textContent.toLowerCase().includes(q) || !fits(r, only); });
${one?`  $$('.one', body).forEach(b => { const r = b.closest('tr'); b.hidden = ${free?`'out' in b.dataset !== (now(r) === HOME)`:`over(r)${spec.done?'':' || !hot(r)'}`}; });
`:''}  tally(); mind();
};
heads.forEach((head, k) => $('button', head).addEventListener('click', () => {
  const up = head.getAttribute('aria-sort') !== 'ascending';
  heads.forEach(h => h.removeAttribute('aria-sort'));
  head.setAttribute('aria-sort', up ? 'ascending' : 'descending');
  const rows = [...body.rows].sort((a, b) => { const x = value(a, k), y = value(b, k); return (x > y ? 1 : x < y ? -1 : 0) * (up ? 1 : -1); });
  if (rows.length < 40) flip(rows, () => body.append(...rows)); else body.append(...rows);
}));
search.addEventListener('input', filter);
picks?.addEventListener('click', e => {
  const button = e.target.closest('button');
  if (!button) return;
  $$('button', picks).forEach(b => b.setAttribute('aria-pressed', String(b === button)));
  filter();
});
$('.empty .button', main).addEventListener('click', () => { search.value = ''; picks && $$('button', picks).forEach((b, k) => b.setAttribute('aria-pressed', String(!k))); filter(); });
const label = rows => rows.length === 1 ? ${g.cols.length>1&&g.rows.some(x=>/^\W*\d{1,4}$/.test(String(x[0])))?`[rows[0].cells[1], rows[0].cells[2]].map(c => c.textContent.trim()).filter(Boolean).join(', ')`:`(rows[0].querySelector('.who')?.firstChild || rows[0].cells[1]).textContent.trim()`} : ${english?`rows.length + ' ' + ${JSON.stringify(many)}`:'String(rows.length)'};
const remove = rows => {
  const places = rows.map(r => [r, r.nextElementSibling]);
  rows.forEach(r => drop(r, () => { r.remove(); $('.tick', r).checked = false; tally(); mind(); }));
  tell(${put(people?'% removed':'% deleted','label(rows)')}, () => { places.reverse().forEach(([r, next]) => body.insertBefore(r, next?.isConnected ? next : null)); filter(); });
};
const TONES = ${JSON.stringify(Object.fromEntries([...new Set([...picks,...(free?[free.word]:[]),...(running?[running]:[])])].map(x=>[x,x===fin?'good':tone(x)||'faint'])))};
const paint = (r, text, tone, still) => {
  const mark = document.createElement('span');
  mark.className = 'mark';
  mark.style.setProperty('--tone', 'var(--' + (tone || 'faint') + ')');
  mark.textContent = text;
  $('[data-state]', r).replaceChildren(...(text ? [mark] : []));
  if (!calm && !still && text) mark.animate([{ opacity: 0, translate: '0 8px' }, { opacity: 1, translate: '0 0' }], { duration: 240, easing: OUT });
};
const give = (r, to) => { $('[data-state]', r).dataset.is = to.toLowerCase(); paint(r, to && to[0].toUpperCase() + to.slice(1), TONES[to.toLowerCase()]); };
${due>0?`const DUE = ${due+1}, RESTS = ${JSON.stringify(rests)};
const end = r => { const d = r.cells[DUE].dataset.day; return d ? +new Date(d.length > 10 ? d : d + 'T23:59:59') : Infinity; };
const apart = r => {
  const d = r.cells[DUE].dataset.day, m = (end(r) - Date.now()) / 6e4;
  return d.length < 11 || Math.abs(m) >= 1440 ? [Math.round((date(d.slice(0, 10)) - date(today())) / 864e5), 'day'] : Math.abs(m) < 60 ? [Math.trunc(m) || Math.sign(m), 'minute'] : [Math.trunc(m / 60), 'hour'];
};
const watching = still => {
  let fresh = false;
  showDays(body);
  [...body.rows].forEach(r => {
    const base = now(r), rests = RESTS.includes(base), late = !rests && end(r) < Date.now();
    if (late && !('late' in r.dataset)) fresh = true;
    r.toggleAttribute('data-late', late);
    if (rests || end(r) === Infinity) return;
    let text = base && base[0].toUpperCase() + base.slice(1);
    if (late) { const [n, unit] = apart(r); text = ${JSON.stringify(told1)}.replace('%', new Intl.NumberFormat(TONGUE, { style: 'unit', unit, unitDisplay: 'long' }).format(Math.abs(n))); }
    else if (!base) { const w = new Intl.RelativeTimeFormat(TONGUE, { numeric: 'auto' }).format(...apart(r)); text = ${english?`'Due ' + w`:`w[0].toUpperCase() + w.slice(1)`}; }
    if ($('[data-state]', r).textContent !== text) paint(r, text, late ? 'bad' : base ? TONES[base] : end(r) - Date.now() < 1728e5 ? 'warn' : '', still);
  });
  return fresh;
};
const arrange = () => {
  const rows = [...body.rows], rank = r => 'late' in r.dataset ? 0 : RESTS.includes(now(r)) ? 2 : 1, sorted = [...rows].sort((a, b) => rank(a) - rank(b) || (rank(a) < 2 ? end(a) - end(b) || 0 : 0));
  if (sorted.every((r, i) => r === rows[i])) return;
  const change = () => body.append(...sorted);
  if (rows.length < 60) flip(rows, change); else change();
};
`:''}const after = () => { ${due>0?'watching(); ':''}filter(); };
const set = (rows, to) => {
${free?`  if (to === HOME) return back(rows);
`:''}  const was = rows.map(r => [r, now(r)]);
  rows.forEach(r => { give(r, to); $('.tick', r).checked = false; });
  after();
  tell(label(rows) + ': ' + to, () => { was.forEach(([r, state]) => give(r, state)); after(); });
};
${end&&s>0?`const over = r => now(r) === ${JSON.stringify(end)} || TONES[now(r)] === 'good';
`:''}${free?`const HOME = ${JSON.stringify(free.word)}, BLANK = ${JSON.stringify(free.none.map(k=>k+1))};
const put = (c, v) => { if ('day' in c.dataset) { c.dataset.day = v; c.textContent = v ? day(v) : ''; } else c.textContent = v; };
const undoing = rows => { const was = rows.map(r => [r, r.innerHTML]); return () => { was.forEach(([r, html]) => { r.innerHTML = html; }); after(); }; };
const back = rows => {
  const undo = undoing(rows);
  rows.forEach(r => { BLANK.forEach(k => put(r.cells[k], '')); give(r, HOME); $('.tick', r).checked = false; });
  after();
  tell(label(rows) + ': ' + ${JSON.stringify(low(spec.done||tr('Returned')))}, undo);
};
let to;
const lending = asks(main, f => {
  const undo = undoing([to]), time = new Date();
  ${JSON.stringify(asked.map(k=>k+1))}.forEach(k => put(to.cells[k], f['f' + (k - 1)] || ''));
${from!=null?`  put(to.cells[${from+1}], iso(time)${timed[from]?` + 'T' + time.toTimeString().slice(0, 5)`:''});
`:''}  give(to, ${JSON.stringify(cap(running)||cap(out))});
  after();
  tell(label([to]) + ': ' + ${JSON.stringify(low(running||out))}, undo);
}, $('dialog.lend', main), null);
const lend = r => {
  to = r;
  $('dialog.lend h2', main).textContent = label([r]);
  const when = new Date(Math.ceil((Date.now() + ${span} * 6e4) / 9e5) * 9e5);
  lending({ ${till!=null&&asked.includes(till)?`f${till}: iso(when)${timed[till]?`, f${till}t: hours(when)`:''}`:''} });
};
`:''}let at;
main.addEventListener('click', e => {
${one?`  const one = e.target.closest('.one');
  if (one) { ${free?`if ('out' in one.dataset) lend(one.closest('tr')); else `:''}set([one.closest('tr')], ${JSON.stringify(free?free.word:fin)}); return; }
`:''}  const more = e.target.closest('.acts .button, .role');
  if (more) {
    at = more.closest('tr');
    const role = more.classList.contains('role'), facts = $('.facts', menu);
    $$('button', menu).forEach(b => { b.hidden = role ? !b.dataset.role : Boolean(b.dataset.role${end&&s>0?` || b.dataset.to && ${free?'now(at) === HOME':'over(at)'}`:''}${free?` || 'lend' in b.dataset && now(at) !== HOME`:''}); b.setAttribute('aria-checked', String(role && b.dataset.role === more.textContent)); });
    facts.replaceChildren();
    if (!role && matchMedia('(max-width: 760px)').matches) {
      const name = document.createElement('h2'), list = document.createElement('dl');
      name.textContent = label([at]);
      [...($('.who small', at) ? [[${JSON.stringify(g.mail||'')}, $('.who small', at)]] : []), ...heads.slice(1).map((h, k) => [h.textContent, at.cells[k + 2]])].forEach(([what, cell]) => {
        if (!cell.textContent.trim()) return;
        const row = document.createElement('div'), dt = document.createElement('dt'), dd = document.createElement('dd');
        dt.textContent = what;
        dd.append(...[...cell.cloneNode(true).childNodes]);
        row.append(dt, dd);
        list.append(row);
      });
      facts.append(name, list);
    }
    openMenu(menu, more);
    return;
  }
  if (e.target.closest('.bulk [data-gone]')) remove(chosen());
  else if (e.target.closest('.bulk [data-to]')) set(chosen(), e.target.closest('[data-to]').dataset.to);
  else if (e.target.closest('.bulk .bare')) { $$('.tick', main).forEach(t => { t.checked = false; }); mind(); }
});
menu.addEventListener('click', e => {
  const b = e.target.closest('button');
  if (!b) return;
  menu.hidePopover();
  if ('gone' in b.dataset) remove([at]);
${free?`  if ('lend' in b.dataset) lend(at);
`:''}  if (b.dataset.to) set([at], b.dataset.to);
  if (b.dataset.role) { const r = $('.role', at), was = r.textContent; r.textContent = b.dataset.role; filter(); if (was !== b.dataset.role) tell(label([at]) + ': ' + b.dataset.role, () => { r.textContent = was; filter(); }); }
});
main.addEventListener('change', e => { if (e.target.matches('th .tick')) shown().forEach(r => { $('.tick', r).checked = e.target.checked; }); if (e.target.matches('.tick')) mind(); });
asks(main, f => {
  const like = body.rows[0];
  if (!like) return;
  const row = like.cloneNode(true);
  row.hidden = false;
  [...row.cells].slice(1, -1).forEach((c, k) => {
    const v = f['f' + k], who = $('.who', c), role = $('.role', c);
    if (who) { who.firstChild.textContent = v; $('small', c)?.replaceChildren(f.mail || ''); }
    else if ('state' in c.dataset) give(row, ${free?'HOME':`v || now(row)`});
    else if (role) role.textContent = v || role.textContent;
${g.auto.some(Boolean)?`    else if (${JSON.stringify(Object.fromEntries(g.auto.map((v,k)=>[k,v]).filter(x=>x[1])))}[k]) c.textContent = ${g.auto.includes(true)?`[${g.auto.map(v=>v===true?'hour()':JSON.stringify(v||'')).join(', ')}][k]`:`${JSON.stringify(g.auto.map(v=>v||''))}[k]`};
`:''}    else if (c.classList.contains('end') && !isNaN(number(v || ''))) c.textContent = alike([...body.rows].map(r => r.cells[k + 1].textContent.trim()).find(Boolean) || v, number(v));
${dated?`    else if ('day' in c.dataset) { c.dataset.day = v || ''; c.textContent = v ? day(v) : ''; }
`:''}    else c.textContent = v || '';
  });
  $('.tick', row).checked = false;
  row.removeAttribute('data-late');
  flip([...body.rows], () => body.prepend(row));
  if (!calm) row.animate([{ opacity: 0 }, { opacity: 1 }], 260);
  after();
  tell(${put('% added','label([row])')}, () => { row.remove(); filter(); });
});
${due>0?`let waits = false;
const look = () => {
  if (document.hidden) return;
  waits = watching() || waits;
  if (waits && !$('dialog[open], :popover-open') && !body.matches(':hover')) { waits = false; arrange(); }
  filter();
};
watching(true);
arrange();
setInterval(look, 20000);
document.addEventListener('visibilitychange', look);
`:''}filter();
`}; };
  const S={
    table:()=>records(false), people:()=>records(true),
    dashboard(){ const [a,...rest]=(groups[0]||{items:[]}).items, lead=a||first, table=groups.slice(1,3), marks=(spec.points||[]).map(p=>Array.isArray(p)?p:['',+p]), has=marks.length>2, few=has&&marks.length<=12, named=has&&marks.every(p=>p[0]), views=(spec.columns||[]).slice(0,4), big=step(lead.price,few?700:900,273), small=step(lead.price,340,122);
      const total=marks.reduce((x,p)=>x+ +p[1],0), adds=has&&Math.abs(total-figure(lead.price))<=Math.abs(total)*.02;
      const span=v=>{ const s=v.toLowerCase(), n=marks.length, w=/week|viik|woche/.test(s)?7:/month|kuu|monat/.test(s)?30:/year|vuo|jahr/.test(s)?12:/day|today|p\u00e4iv/.test(s)?2:0; return w&&w<n?w:n; };
      return {html:side()+`  <main class=""main figures"">
    ${top(views.length>1?`<div class=""pick"" role=""group"" aria-label=""@{Period}"">${views.map((v,k)=>`<button aria-pressed=""${!k}"" data-last=""${span(v)}"">${esc(v)}</button>`).join('')}</div>`:'')}
    <section class=""lead"">
      <b class=""huge"">${esc(lead.price)}</b>
      <p><span>${esc(lead.name)}</span>${lead.note?`<span class=""soft"">${esc(lead.note)}</span>`:''}</p>
    </section>
${has&&spec.curve?`    <p class=""over""><span>${esc(spec.curve)}</span><b class=""num""></b></p>
`:''}${has?`    <figure class=""curve${few?' bars':''}"" data-points=""${esc(JSON.stringify(marks))}"" aria-label=""${esc(spec.curve||lead.name)}"">${few?`<ol></ol>`:`<svg preserveAspectRatio=""none"" aria-hidden=""true""><path/></svg><i class=""knob""></i><ol></ol>`}</figure>
`:''}${rest.length?`    <dl class=""strip others"">
${rest.slice(0,4).map(i=>`      <div><dd class=""huge"">${esc(i.price)}</dd><dt>${esc(i.name)}</dt>${i.note?`<dd class=""soft"">${esc(i.note)}</dd>`:''}</div>`).join('\n')}
    </dl>
`:''}${table.length?`    <div class=""lists"">
${table.map(g=>`      <section><h2>${esc(g.title)}</h2>
        <ul>
${g.items.slice(0,6).map(i=>`          <li><span>${esc(i.name)}${i.note?`<small>${esc(i.note)}</small>`:''}</span>${status(i)}<b class=""num"">${esc(i.price)}</b></li>`).join('\n')}
        </ul></section>`).join('\n')}
    </div>
`:''}  </main>
`,css:`.head h1 { font-size: 36px; line-height: 1.2; margin: 0; letter-spacing: -.025em; }
.lead { margin-top: 48px; }
.lead .huge { display: flex; width: max-content; margin-left: -.05em; font-size: min(${big.toFixed(0)}px, ${(big/14.4).toFixed(1)}vw); }
.lead p { display: flex; flex-wrap: wrap; gap: 4px 32px; margin-top: 24px; font-size: 24px; }
.over { display: flex; justify-content: space-between; gap: 16px; margin: 48px 0 0; font-size: 16px; }
.over b { font-weight: 600; }
.over + .curve { margin-top: 24px; }
.curve { position: relative; height: 230px; margin-top: 48px; touch-action: pan-y; }
.curve svg { width: 100%; height: 178px; overflow: visible; }
.curve path { fill: none; stroke: var(--ink); stroke-width: 2.5; stroke-linejoin: round; vector-effect: non-scaling-stroke; transition: d .5s var(--out); }
.curve ol { position: absolute; inset: auto 0 0; height: 24px; }
.curve li { position: absolute; left: var(--x); bottom: 0; color: var(--soft); font-size: 13.5px; white-space: nowrap; translate: calc(var(--x) * -1) 0; }
.knob { position: absolute; left: 0; top: 0; width: 22px; height: 22px; margin: -11px; border: 4px solid var(--sheet, var(--ground)); border-radius: 99px; background: var(--press); transition: translate .5s var(--out); }
.curve:hover .knob { transition-duration: .12s; }
.bars { height: 300px; }
.bars ol { inset: 0; display: flex; align-items: flex-end; gap: 12px; height: auto; }
.bars li { position: relative; left: 0; flex: 1; display: grid; grid-template-rows: auto auto 24px; justify-items: center; align-content: end; gap: 8px; height: 100%; translate: none; }
.bars i { width: 100%; height: calc(var(--v) * 210px); border-radius: var(--r) var(--r) 0 0; background: var(--flat); transition: height .5s var(--out), background-color .12s; }
.bars b { color: var(--ink); font-weight: 600; font-variant-numeric: tabular-nums; }
.bars li:last-child i { background: var(--press); }
.others { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 32px 32px; margin-top: 48px; }
.others div { display: grid; align-content: start; gap: 3px; }
.others .huge { margin: 0 0 4px -.03em; font-size: 36px; }
.others .soft { font-size: 13.5px; }
.lists { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 340px), 1fr)); gap: 48px 64px; margin-top: 64px; }
.lists ul { margin-top: 12px; }
.lists li { display: flex; align-items: center; gap: 24px; min-height: 62px; border-top: 1px solid var(--line); }
.lists li > span:first-child { flex: 1; min-width: 0; font-size: 16px; font-weight: 600; }
.lists small { display: block; color: var(--soft); font-size: 13.5px; font-weight: 400; }
@media (max-width: 760px) { .lead .huge { font-size: ${small.toFixed(0)}px; } .lead p { font-size: 16px; } .others { grid-template-columns: 1fr 1fr; } .others .huge { font-size: 36px; } .bars ol { gap: 4px; } .bars b { font-size: 13.5px; } .bars li { font-size: 13.5px; } }
`,js:has?`const curve = $('.curve', main), list = $('ol', curve), knob = $('.knob', curve), big = $('.lead .huge', main), points = JSON.parse(curve.dataset.points), whole = big.textContent, label = $('.lead p span', main), title = label.textContent${spec.curve?`, over = $('.over b', main)`:''};
const write = n => alike(whole, n);
let now = points;
${few?`const show = part => {
  now = part;
  const high = Math.max(...part.map(p => p[1]));
  if (list.children.length !== part.length) list.replaceChildren(...part.map(() => { const li = document.createElement('li'); li.innerHTML = '<b></b><i></i><span></span>'; return li; }));
  requestAnimationFrame(() => [...list.children].forEach((li, k) => { li.children[0].textContent = say(part[k][1]); li.children[1].style.setProperty('--v', part[k][1] / high); li.children[2].textContent = part[k][0]; }));
};
`:`const at = (part, k) => { const v = part.map(p => p[1]), high = Math.max(...v), low = Math.min(...v, high * .5); return 170 - (v[k] - low) / (high - low || 1) * 156; };
const show = part => {
  now = part;
  const n = 60, wide = curve.clientWidth, y = x => { const k = x * (part.length - 1), a = Math.floor(k), b = Math.min(a + 1, part.length - 1), f = k - a, e = f * f * (3 - 2 * f); return at(part, a) * (1 - e) + at(part, b) * e; };
  $('svg', curve).setAttribute('viewBox', '0 0 ' + wide + ' 178');
  $('path', curve).setAttribute('d', Array.from({ length: n + 1 }, (_, i) => (i ? 'L' : 'M') + (i / n * wide).toFixed(1) + ' ' + y(i / n).toFixed(1)).join(''));
  const every = Math.max(1, Math.ceil(part.length / Math.max(2, Math.floor(wide / 150))));
  list.replaceChildren(...part.map((p, k) => [p, k]).filter(([p, k]) => k % every === 0).map(([p, k]) => { const li = document.createElement('li'); li.textContent = p[0]; li.style.setProperty('--x', k / (part.length - 1) * 100 + '%'); return li; }));
  hold(part.length - 1);
};
const hold = k => { knob.style.translate = k / (now.length - 1) * curve.clientWidth + 'px ' + at(now, k) + 'px'; };
${named?`curve.addEventListener('pointermove', e => {
  const box = curve.getBoundingClientRect(), k = Math.max(0, Math.min(now.length - 1, Math.round((e.clientX - box.left) / box.width * (now.length - 1))));
  hold(k);
  ${spec.curve?`over.textContent = now[k][0] + ': ' + say(now[k][1]);`:`roll(big, write(now[k][1]));
  label.textContent = now[k][0];`}
});
curve.addEventListener('pointerleave', () => { hold(now.length - 1); ${spec.curve?`over.textContent = ''`:'total()'}; });
`:''}addEventListener('resize', () => show(now));
`}const total = () => { roll(big, ${adds&&!spec.curve?`write(now.reduce((a, p) => a + p[1], 0))`:'whole'}); label.textContent = title; };
$('.pick', main)?.addEventListener('click', e => {
  const button = e.target.closest('button');
  if (!button) return;
  $$('.pick button', main).forEach(b => b.setAttribute('aria-pressed', String(b === button)));
  show(points.slice(-button.dataset.last));
  total();
});
roll(big, whole);
show(points);
new ResizeObserver(() => { if (curve.clientWidth) show(now); }).observe(curve);
`:`roll($('.lead .huge', main), $('.lead .huge', main).textContent);
`}; },
    control(){ const LOG=/\b(console|log|logs|output|terminal|events?|activity|konsoli|loki|konsol|protokoll|journal|registro)\b/i, text=i=>((i.cells&&i.cells.length?i.cells:[i.name,i.price,i.note]).filter(Boolean).join(' | ')), PLAY='M7 4v16l13-8l-13-8', STOP='M5 7a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2h-10a2 2 0 0 1-2-2l0-10', AGAIN='M19.933 13.041a8 8 0 1 1-9.925-8.788c3.899-1 7.935 1.007 9.425 4.747M20 4v5h-5';
      const part=v=>{ v=String(v||''); let m=/^\s*(\d+(?:[.,]\d+)?)\s*%/.exec(v); if(m) return [+m[1].replace(',','.'),100]; m=/^\s*(\d+(?:[.,]\d+)?)\s*(\p{L}*)\s*(?:\/|of|out of|von|av|af|sur|de)\s*(\d+(?:[.,]\d+)?)/iu.exec(v); return m?[+m[1].replace(',','.'),+m[3].replace(',','.')]:null; };
      const is=i=>/^(state|status|tila|zustand|tillst\u00e5nd|\u00e9tat|estado|stato)$/i.test(i.name), WORD=/^(running|online|started|up|active|healthy|stopped|offline|down|off|paused|sleeping|crashed|starting|restarting|k\u00e4ynniss\u00e4|p\u00e4\u00e4ll\u00e4|pys\u00e4ytetty|sammutettu|ig\u00e5ng|stoppad|l\u00e4uft|gestoppt|en marche|arr\u00eat\u00e9|en marcha|detenido|in funzione|fermo)(?=\W|$)/i, OFF=/stop|off|down|crash|paus|sleep|sammu|pys\u00e4y|gestoppt|arr\u00eat|deten|ferm/i;
      const tell=x=>{ let m; if(m=/^(\d+)\s*(?:of|\/|out of)\s*(\d+)\s*(\p{L}[\p{L}\s]*)?$/iu.exec(x)) return {name:cap(m[3]||tr('In use')),price:m[1]+' / '+m[2]}; if(m=/^(\d+(?:[.,]\d+)?)\s*%\s*(\p{L}[\p{L}\s]*)?$/iu.exec(x)) return {name:cap(m[2]||'CPU'),price:m[1]+' %'}; if(m=/^(cpu|ram|memory|disk|tps|ping|uptime|port|version)\s*:?\s+(.+)$/i.exec(x)) return {name:/^(cpu|ram|tps)$/i.test(m[1])?m[1].toUpperCase():cap(m[1]),price:m[2]}; if(/^[\w.-]+\.[a-z][\w-]+(:\d+)?$|^\d+(\.\d+){3}(:\d+)?$/i.test(x)) return {name:tr('Address'),price:x}; if(/\d\.\d/.test(x)) return {name:tr('Version'),price:x}; return {name:tr('Note'),price:x}; };
      const said=groups.filter(g=>LOG.test(g.title)), sorts=groups.filter(g=>!LOG.test(g.title)), blocks=sorts.filter(g=>g.items.some(is)), first0=sorts[0]||{items:[]}, bits=i=>(i.cells&&i.cells.length?i.cells.slice(1):[i.price,i.note]).filter(Boolean).join(', ').split(/\s*,\s*/).filter(Boolean), rows=blocks.length?[]:first0.items.filter(i=>bits(i).some(x=>WORD.test(x)));
      const logOf=(name,k)=>{ const g=said.find(s=>s.title.toLowerCase().includes(String(name).toLowerCase()))||(k?null:said.find(s=>!sorts.some(b=>s.title.toLowerCase().includes(b.title.toLowerCase())))); return g?g.items.map(text):[]; };
      const of=(name,items,k)=>{ const st=items.find(is)||{price:tr('Running'),note:''}, rest=items.filter(i=>!is(i)); return {name,state:st.price,note:st.note||'',on:!OFF.test(st.price),meters:rest.filter(i=>part(i.price)).slice(0,5),facts:rest.filter(i=>!part(i.price)).slice(0,8),lines:logOf(name,k)}; };
      const many=blocks.length>1?blocks.map((g,k)=>of(g.title,g.items,k)):rows.length>1&&rows.length>=first0.items.length*.6?first0.items.map((i,k)=>{ const l=bits(i), at=l.findIndex(x=>WORD.test(x)), st=at<0?tr('Stopped'):l.splice(at,1)[0]; return of(i.name,[{name:'State',price:st,note:''},...l.map(tell)],k); }):null, all1=many||[{...of(spec.headline,(blocks[0]||first0).items,0),name:spec.headline}], more=sorts.filter(g=>many?!blocks.includes(g)&&!(rows.length&&g===first0):g!==(blocks[0]||first0)).slice(0,2);
      const own=!many&&spec.button&&!/^(start|stop|restart)$/i.test(spec.button)?spec.button:'', does=m=>`<div class=""does"">${own?`<button class=""button quiet"" data-own>${esc(own)}</button>`:''}<button class=""button quiet"" data-again>${sign(AGAIN)}<span>@{Restart}</span></button><button class=""button"" data-turn data-start=""@{Start}"" data-stop=""@{Stop}"">${sign(m.on?STOP:PLAY)}<span>${m.on?'@{Stop}':'@{Start}'}</span></button></div>`;
      const other=more.map(g=>`        <section><h2>${esc(g.title)}</h2><ul>${g.items.slice(0,8).map(i=>`<li><span>${esc(i.name)}${i.note?`<small>${esc(i.note)}</small>`:''}</span>${i.price?`<b class=""num"">${esc(i.price)}</b>`:''}</li>`).join('')}</ul></section>`).join('\n'), count=m=>(m.meters.find(i=>!/%/.test(i.price)&&!/[a-z]{2}\s*$/i.test(i.price))||{}).price||'';
      const room=m=>`    <p class=""state"" role=""status""><i></i><b>${esc(cap(m.state))}</b>${m.note?`<span class=""soft"">${esc(m.note)}</span>`:''}</p>
${m.meters.length?`    <dl class=""meters"">
${m.meters.map(i=>{ const [v,most]=part(i.price); return `      <div data-meter=""${esc(i.name)}"" data-most=""${most}""><dt>${esc(i.name)}</dt><dd>${esc(i.price)}</dd><i style=""--v: ${Math.max(0,Math.min(100,v/most*100)).toFixed(1)}""></i>${i.note?`<small>${esc(i.note)}</small>`:''}</div>`; }).join('\n')}
    </dl>
`:''}    <div class=""room"">
      <section class=""console"" aria-label=""Console"">
        <ol tabindex=""0"">
${m.lines.map(l=>`          <li>${esc(l)}</li>`).join('\n')}
        </ol>
        <form><label><span aria-hidden=""true"">&gt;</span><input autocomplete=""off"" autocapitalize=""off"" spellcheck=""false"" enterkeyhint=""send"" aria-label=""@{Command}"" placeholder=""@{Type a command}""></label></form>
      </section>
${m.facts.length||other&&!many?`      <div class=""aside"">
${m.facts.length?`        <dl class=""known"">
${m.facts.map(i=>`          <div><dt>${esc(i.name)}</dt><dd>${/^[\w-]+(\.[\w-]+)+(:\d+)?$/.test(i.price)&&/[a-z]{2}(:\d+)?$|^\d+(\.\d+){3}/i.test(i.price)?`<button data-copy>${esc(i.price)}</button>`:esc(i.price)}${i.note?`<small>${esc(i.note)}</small>`:''}</dd></div>`).join('\n')}
        </dl>
`:''}${many?'':other}
      </div>
`:''}    </div>`;
      return {html:side()+(many?`  <main class=""main control"">
    ${top(plus)}
    <div class=""fleet"">
      <div class=""beside"">
        <ul class=""machines"">
${many.map((m,k)=>`          <li><button data-on=""${m.on}"" aria-pressed=""${!k}""><i></i><b>${esc(m.name)}</b><small><span>${esc(cap(m.state))}</span>${count(m)?`, ${esc(count(m))}`:''}</small></button></li>`).join('\n')}
        </ul>
${other}
      </div>
${many.map((m,k)=>`      <section class=""machine"" data-name=""${esc(m.name)}"" data-on=""${m.on}"" aria-label=""${esc(m.name)}""${k?' hidden':''}>
    <header><h2>${esc(m.name)}</h2>${does(m)}</header>
${room(m)}
      </section>`).join('\n')}
    </div>
${ask([[tr('Name'),'name']])}  </main>
`:`  <main class=""main control machine"" data-name=""${esc(spec.headline)}"" data-on=""${all1[0].on}"">
    ${top(does(all1[0]))}
${room(all1[0])}
  </main>
`),css:`.control:not([hidden]), .machine:not([hidden]) { display: flex; flex-direction: column; min-width: 0; min-height: 0; }
.head { flex-wrap: wrap; }
.fleet { flex: 1 1 auto; display: grid; grid-template-columns: minmax(200px, 250px) minmax(0, 1fr); gap: 0 48px; min-height: 0; margin-top: 28px; }
.beside { display: grid; align-content: start; gap: 32px; min-height: 0; overflow: auto; scrollbar-width: none; }
.machines { display: grid; gap: 2px; }
.machines button { display: grid; grid-template-columns: auto minmax(0, 1fr); align-items: center; gap: 1px 12px; width: 100%; padding: 11px 14px; border-radius: var(--r); text-align: left; }
.machines [aria-pressed=true] { background: var(--fill); }
.machines b { overflow: hidden; font-weight: 600; text-overflow: ellipsis; white-space: nowrap; }
.machines small { grid-column: 2; color: var(--soft); font-size: 13.5px; }
.machine > header { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px 16px; }
.does { display: flex; flex-wrap: wrap; gap: 8px; }
.does .button { min-height: 46px; padding-inline: 20px; }
.does .icon { stroke-width: 2.1; }
.state { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 10px; margin-top: 14px; line-height: 1.4; }
.fleet .state { margin-top: 4px; }
:is(.state, .machines) i { width: 10px; height: 10px; border-radius: 99px; background: var(--faint); transition: background-color .3s; }
:is(.machine[data-on=true] .state, .machines [data-on=true]) i { background: var(--good); }
:is(.machine[data-on=wait] .state, .machines [data-on=wait]) i { background: var(--warn); }
.meters { display: grid; grid-template-columns: repeat(auto-fit, minmax(130px, 1fr)); gap: 24px 40px; margin-top: 28px; }
.meters > div { display: grid; grid-template-columns: minmax(0, 1fr) auto; align-content: start; align-items: baseline; gap: 0 12px; }
.meters dt { color: var(--soft); }
.meters:not(:has(:nth-child(3))) { grid-template-columns: repeat(2, minmax(0, 260px)); }
.meters dd { font-weight: 600; white-space: nowrap; }
.meters i { grid-column: 1 / -1; height: 6px; margin-top: 10px; border-radius: 9px; background: linear-gradient(var(--tone, var(--press-ink)) 0 0) 0 0 / calc(var(--v) * 1%) 100% no-repeat var(--fill-more); transition: background-size .5s var(--out); }
.meters small { grid-column: 1 / -1; margin-top: 8px; color: var(--soft); font-size: 13.5px; }
.room { flex: 1 1 auto; display: grid; grid-template-columns: minmax(0, 1fr) minmax(200px, ${many?28:25}%); gap: 24px ${many?32:48}px; min-height: 340px; margin-top: 32px; }
.room:not(:has(.aside)) { grid-template-columns: minmax(0, 1fr); }
.console { display: grid; grid-template-rows: minmax(0, 1fr) auto; min-height: 0; border-radius: var(--r); background: var(--well); color: #f2f2f3; font: 14px/1.6 ${spec.mono?`""${esc(spec.mono)}"", `:''}ui-monospace, ""Cascadia Mono"", Consolas, Menlo, monospace; }
.console ol { min-height: 0; padding: 18px 20px 10px; overflow: auto; overscroll-behavior: contain; scrollbar-color: #ffffff40 transparent; outline-offset: -3px; }
.console li { white-space: pre-wrap; overflow-wrap: anywhere; }
.console li.mine { color: #ffffff9e; }
.console li.bad { color: #ff8f82; }
.console li.warn { color: #ffcf70; }
.console label { display: flex; align-items: center; gap: 10px; min-height: 50px; padding: 0 20px; border-top: 1px solid #ffffff24; }
.console input { width: 100%; min-height: 50px; padding: 0; border: 0; outline: 0; background: none; color: inherit; font: inherit; }
.console input::placeholder { color: #ffffff9e; }
.aside { display: grid; align-content: start; gap: 32px; min-height: 0; overflow: auto; }
.known { display: grid; gap: 16px; }
.known dt { color: var(--soft); font-size: 13.5px; }
.known dd { font-weight: 600; overflow-wrap: anywhere; }
.known small { display: block; color: var(--soft); font-size: 13.5px; font-weight: 400; }
.known button { min-height: 30px; font-weight: 600; text-align: left; text-decoration: underline 1px var(--faint); text-underline-offset: .25em; }
:is(.aside, .beside) h2 { font-size: 16px; }
:is(.aside, .beside) section li { display: flex; justify-content: space-between; gap: 16px; padding-block: 10px; border-top: 1px solid var(--line); }
:is(.aside, .beside) section ul { margin-top: 8px; }
:is(.aside, .beside) section li small { display: block; color: var(--soft); font-size: 13.5px; }
:is(.aside, .beside) section b { font-weight: 600; white-space: nowrap; }
@media (hover: hover) { .machines button:not([aria-pressed=true]):hover { background: var(--hover); } }
@supports (anchor-scope: --picked) {
  .machines { position: relative; isolation: isolate; anchor-scope: --picked; }
  .machines [aria-pressed=true] { anchor-name: --picked; background: none; }
  .machines::before { content: """"; position: absolute; z-index: -1; position-anchor: --picked; inset: anchor(top) anchor(right) anchor(bottom) anchor(left); border-radius: var(--r); background: var(--fill); transition: top .3s var(--out), right .3s var(--out), bottom .3s var(--out), left .3s var(--out); }
}
@media (max-width: 1200px) { .fleet .room { grid-template-columns: minmax(0, 1fr); } .fleet .console { height: 46svh; min-height: 280px; } .fleet .aside { overflow: visible; } }
@media (max-width: 1000px) { .room { grid-template-columns: minmax(0, 1fr); } .console { height: 52svh; min-height: 300px; } .aside { overflow: visible; } .known { grid-template-columns: 1fr 1fr; } }
@media (max-width: 760px) { .machine > :is(header, .head) { display: contents; } .machine > :is(header, .head) > * { order: -1; } .machine > :is(header, .head) > :is(h1, h2) { order: -3; } .machine > .state, .fleet .state { order: -2; margin-top: 6px; } .control.machine > .head { display: contents; } .control.machine > .head > h1 { flex: none; order: -3; font-size: clamp(24px, calc((100vw - 2 * var(--gut)) / var(--em, 5)), var(--h1)); } .control.machine > .state { order: -2; margin-top: 10px; } .control.machine > .head > .does { order: -1; } .does { width: 100%; margin-top: 18px; } .does .button { flex: 1 0 auto; padding-inline: 10px; } .meters { grid-template-columns: 1fr 1fr; gap: 20px 24px; margin-top: 24px; } .room { margin-top: 24px; } .console input { font-size: 16px; } .fleet { grid-template-columns: minmax(0, 1fr); gap: 24px; margin-top: 18px; } .beside { gap: 0; overflow: visible; } .beside section { display: none; } .machines { display: flex; gap: 6px; margin-inline: -16px; padding-inline: 16px; overflow: auto; scrollbar-width: none; } .machines button { width: max-content; max-width: 62vw; } }
`,js:`const GO = '${PLAY}', END = '${STOP}', wait = ms => new Promise(done => setTimeout(done, ms));
const swap = (el, change) => {
  if (calm || !el.checkVisibility()) return change();
  el.animate([{ opacity: 1, scale: 1, filter: 'blur(0)' }, { opacity: 0, scale: .8, filter: 'blur(3px)' }], { duration: 90, easing: 'ease-in' }).onfinish = () => {
    change();
    el.animate([{ opacity: 0, scale: .8, filter: 'blur(3px)' }, { opacity: 1, scale: 1, filter: 'blur(0)' }], { duration: 170, easing: OUT });
  };
};
const run = box => {
  const log = $('.console ol', box), form = $('.console form', box), line = $('input', form), state = $('.state', box), turn = $('[data-turn]', box), again = $('[data-again]', box), past = [], me = { name: box.dataset.name, box, send: { start: () => {}, stop: () => {}, command: text => {}, own: () => {} } };
  let at = 0;
  const kind = text => /\\b(error|fail(ed|ure)?|exception|fatal)\\b/i.test(text) ? 'bad' : /\\bwarn(ing)?\\b/i.test(text) ? 'warn' : '';
  const entry = () => $$('.machines button', main)[$$('.machine', main).indexOf(box)];
  me.write = (text, how) => {
    const low = log.scrollTop + log.clientHeight > log.scrollHeight - 40, li = document.createElement('li');
    li.textContent = text;
    li.className = how || kind(text);
    log.append(li);
    if (!calm && !how) li.animate([{ opacity: 0, translate: '0 6px' }, { opacity: 1, translate: '0 0' }], { duration: 170, easing: OUT });
    while (log.children.length > 2000) log.firstElementChild.remove();
    if (low) log.scrollTop = log.scrollHeight;
  };
  me.become = (on, word, more = '') => {
    box.dataset.on = on;
    swap($('b', state), () => { $('b', state).textContent = word; });
    $('span', state)?.remove();
    if (more) { const s = document.createElement('span'); s.className = 'soft'; s.textContent = more; state.append(s); }
    if (on !== 'wait') {
      const say = on ? turn.dataset.stop : turn.dataset.start;
      if ($('span', turn).textContent !== say) {
        swap($('svg', turn), () => $('path', turn).setAttribute('d', on ? END : GO));
        swap($('span', turn), () => { $('span', turn).textContent = say; });
      }
    }
    turn.disabled = on === 'wait';
    again.disabled = on !== true;
    const e = entry();
    if (e) { e.dataset.on = on; $('small span', e).textContent = word; }
  };
  me.meter = (name, value, most) => {
    const m = $$('.meters > div', box).find(d => d.dataset.meter === name);
    if (!m) return;
    const part = parseFloat(String(value).replace(',', '.')) / (most || +m.dataset.most) * 100;
    $('dd', m).textContent = value;
    $('i', m).style.setProperty('--v', Math.max(0, Math.min(100, part)));
    const fills = /mem|ram|cpu|gpu|disk|storage|space|load|us(age|ed)|quota|swap|bandwidth|traffic|temp|heat|muisti|levy|tila\\b|kuorma|käyt|speicher|platte|minne|lagring|memori|disco|disque|mémoire|carga|charge/i.test(name);
    $('i', m).style.setProperty('--tone', !fills ? '' : part > 90 ? 'var(--bad)' : part > 75 ? 'var(--warn)' : '');
  };
  turn.addEventListener('click', async () => {
    const on = box.dataset.on === 'true';
    me.become('wait', on ? '@{Stopping}' : '@{Starting}');
    await (on ? me.send.stop() : me.send.start());
    await wait(700);
    me.become(!on, on ? '@{Stopped}' : '@{Running}');
  });
  again.addEventListener('click', async () => {
    me.become('wait', '@{Restarting}');
    if (!calm) $('svg', again).animate([{ rotate: '0deg' }, { rotate: '360deg' }], { duration: 900, easing: 'cubic-bezier(.65, 0, .35, 1)' });
    await me.send.stop();
    await me.send.start();
    await wait(900);
    me.become(true, '@{Running}');
  });
  $('[data-own]', box)?.addEventListener('click', () => me.send.own());
  form.addEventListener('submit', e => {
    e.preventDefault();
    const text = line.value.trim();
    if (!text) return;
    past.push(text);
    at = past.length;
    me.write('> ' + text, 'mine');
    log.scrollTop = log.scrollHeight;
    me.send.command(text);
    line.value = '';
  });
  line.addEventListener('keydown', e => {
    if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown' || !past.length) return;
    e.preventDefault();
    at = Math.max(0, Math.min(past.length, at + (e.key === 'ArrowUp' ? -1 : 1)));
    line.value = past[at] || '';
  });
  [...log.children].forEach(li => { li.className = kind(li.textContent); });
  $$('.meters > div', box).forEach(d => me.meter(d.dataset.meter, $('dd', d).textContent, +d.dataset.most));
  again.disabled = box.dataset.on !== 'true';
  log.scrollTop = log.scrollHeight;
  return me;
};
main.addEventListener('click', e => {
  const copy = e.target.closest('[data-copy]');
  if (!copy) return;
  navigator.clipboard?.writeText(copy.textContent);
  tell('@{Copied}');
});
${many?`const servers = $$('.machine', main).map(run), list = $('.machines', main);
const open = k => {
  const was = servers.findIndex(s => !s.box.hidden), box = servers[k].box, log = $('.console ol', box);
  $$('button', list).forEach((b, n) => b.setAttribute('aria-pressed', String(n === k)));
  servers.forEach((s, n) => { s.box.hidden = n !== k; });
  log.scrollTop = log.scrollHeight;
  if (calm || was === k) return;
  $$('h2, .state, .meters > div, .console ol, .aside', box).forEach((e, i) => e.animate([{ opacity: 0, translate: '0 ' + (k > was ? 14 : -14) + 'px' }, { opacity: 1, translate: '0 0' }], { duration: 320, delay: i * 28, easing: OUT, fill: 'backwards' }));
  $$('.meters i', box).forEach((e, i) => e.animate([{ backgroundSize: '0% 100%' }, {}], { duration: 520, delay: 60 + i * 28, easing: OUT, fill: 'backwards' }));
};
list.addEventListener('click', e => { const b = e.target.closest('button'); if (b) open($$('button', list).indexOf(b)); });
${plus?`asks(main, given => {
  const box = servers[0].box.cloneNode(true), li = list.firstElementChild.cloneNode(true), name = given.name || Object.values(given)[0];
  box.dataset.name = name;
  box.setAttribute('aria-label', name);
  $('h2', box).textContent = $('b', li).textContent = name;
  $('.console ol', box).replaceChildren();
  $('.aside', box)?.remove();
  $$('.meters > div', box).forEach(d => { $('dd', d).textContent = $('dd', d).textContent.replace(/^[\\d.,]+/, '0'); });
  servers.at(-1).box.after(box);
  list.append(li);
  $('small', li).innerHTML = '<span></span>';
  if (!calm) li.animate([{ height: 0, opacity: 0 }, { height: li.offsetHeight + 'px', opacity: 1 }], { duration: 280, easing: OUT });
  servers.push(run(box));
  servers.at(-1).become(false, '@{Stopped}');
  open(servers.length - 1);
});
`:''}`:`const server = run(main);
`}`}; },
    list(){ const long=i=>(i.body&&i.body.length?i.body:[i.note]).filter(Boolean), who=all.filter(i=>person(i.name.split(/[,:]/)[0])).length>all.length*.6; const facts=i=>(i.cells||[]).length>3?i.cells.slice(3):[];
      return {html:side()+`  <main class=""main two"">
    <section class=""list"" aria-label=""${esc(spec.headline)}"">
      ${top(plus?`<button class=""button bare"" data-new aria-label=""${esc(act)}"">${icon('plus')}</button>`:'',64)}
      ${find}
      <ul class=""rows"" role=""listbox"">
${all.map((i,k)=>`        <li role=""option"" tabindex=""${k?-1:0}""${k?'':' aria-selected=""true""'}><b>${shown(i.name)}</b><time>${esc(i.price)}</time><p>${esc(i.note)}</p>${long(i).length>1?`<div hidden>${long(i).map(p=>`<p>${esc(p)}</p>`).join('')}</div>`:''}</li>`).join('\n')}
      </ul>
      <p class=""empty soft"" hidden>@{Nothing here}</p>
    </section>
    <article class=""open"">
      <div class=""bar""><button class=""button bare back"" aria-label=""@{Back}"">${icon('back')}</button><button class=""button bare"" data-gone aria-label=""@{Delete}"">${icon('trash')}</button><button class=""button"" data-done>${esc(spec.done||tr('Done'))}</button></div>
      <h2 class=""huge"">${esc(first.name)}</h2>
      <p class=""soft when"">${esc(first.price)}</p>
      <div class=""body"">${long(first).map(p=>`<p>${esc(p)}</p>`).join('')}</div>
    </article>
${ask([[tr(who?'Name':'Title'),'name'],[tr('Text'),'text']])}  </main>
`,css:`.two { display: grid; grid-template-columns: minmax(300px, 420px) minmax(0, 1fr); padding: 0; overflow: hidden; }
.open.none > * { display: none; }
.list .empty { grid-area: 3 / 1; padding: 0 16px; }
.list { display: grid; grid-template-rows: auto auto minmax(0, 1fr); gap: 24px; min-height: 0; padding: var(--pad-top) 0 0 calc(var(--gut) - 16px); }
.list > :is(.head, .search) { margin-inline: 16px; }
.list .search { order: 0; width: auto; }
.list h1 { font-size: min(var(--h1), 54px); }
.rows { padding: 0 0 24px; overflow: auto; }
.rows li { display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; gap: 1px 12px; padding: 12px 16px; border-radius: var(--r); cursor: pointer; }
.rows b { font-size: 16px; font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.rows time { color: var(--soft); font-size: 13.5px; font-variant-numeric: tabular-nums; }
.rows li > p { grid-column: 1 / -1; overflow: hidden; color: var(--soft); text-overflow: ellipsis; white-space: nowrap; }
.rows [aria-selected=true] { background: var(--flat); color: var(--on-flat); }
.rows [aria-selected=true] :is(time, p) { color: color-mix(in srgb, currentColor var(--dim), transparent); }
.open { min-width: 0; padding: var(--pad-top) var(--gut) 64px clamp(32px, 5vw, 96px); overflow: auto; }
.bar { display: flex; justify-content: flex-end; gap: 8px; }
.back { display: none; margin-right: auto; }
.open .huge { max-width: 12em; margin: 48px 0 16px -.04em; font-size: clamp(36px, 5.6vw, 81px); line-height: .96; }
.when { font-size: 16px; }
.body { display: grid; gap: 16px; max-width: 34em; margin-top: 32px; font-size: 24px; line-height: 1.45; }
@media (hover: hover) { .rows li:not([aria-selected=true]):hover { background: var(--fill); } }
@media (max-width: 960px) {
  .two { grid-template-columns: minmax(0, 1fr); }
  .list { padding: 24px max(4px, calc(var(--gut) - 16px)) 0; }
  .open { position: fixed; inset: 0; z-index: 3; padding: 16px 16px 48px; background: var(--ground); translate: 100% 0; visibility: hidden; transition: translate .32s var(--out), visibility 0s .32s; }
  .two.shown .open { translate: 0 0; visibility: visible; transition-delay: 0s; }
  .back { display: inline-flex; margin-left: -10px; }
  .open .huge { margin-top: 24px; }
}
`,js:`keep($('.rows', main));
const rows = $('.rows', main), open = $('.open', main);
const show = (row, enter) => {
  const old = $('[aria-selected]', rows);
  if (!row) return;
  old?.removeAttribute('aria-selected');
  $$('li', rows).forEach(r => { r.tabIndex = r === row ? 0 : -1; });
  row.setAttribute('aria-selected', 'true');
  $('.huge', open).textContent = $('b', row).textContent;
  $('.when', open).textContent = $('time', row).textContent;
  const more = $('div', row);
  if (more) $('.body', open).replaceChildren(...[...more.children].map(p => p.cloneNode(true)));
  else { const p = document.createElement('p'); p.textContent = $(':scope > p', row).textContent; $('.body', open).replaceChildren(p); }
  open.scrollTop = 0;
  main.classList.toggle('shown', enter);
};
const bare = () => { const none = !$('li:not([hidden])', rows); $('.empty', main).hidden = !none; open.classList.toggle('none', !$('li', rows)); };
const leave = word => {
  const row = $('[aria-selected]', rows), next = row && (row.nextElementSibling || row.previousElementSibling), after = row?.nextElementSibling;
  if (!row) return;
  drop(row, () => flip($$('li', rows), () => { row.remove(); show(next, false); bare(); }));
  tell(word.replace('%', $('b', row).textContent), () => { flip($$('li', rows), () => rows.insertBefore(row, after)); show(row, false); bare(); });
};
asks(main, f => {
  const li = document.createElement('li');
  li.role = 'option';
  li.innerHTML = '<b></b><time></time><p></p>';
  $('b', li).textContent = f.name;
  $('time', li).textContent = hour();
  $('p', li).textContent = f.text;
  flip($$('li', rows), () => rows.prepend(li));
  if (!calm) li.animate([{ opacity: 0 }, { opacity: 1 }], 260);
  show(li, false);
  bare();
  tell(${put('% added','f.name')}, () => { flip($$('li', rows), () => li.remove()); show($('li', rows), false); bare(); });
});
rows.addEventListener('click', e => { const row = e.target.closest('li'); if (row) show(row, true); });
rows.addEventListener('keydown', e => {
  const next = { ArrowDown: 'nextElementSibling', ArrowUp: 'previousElementSibling' }[e.key], row = next && e.target[next];
  if (row) { e.preventDefault(); row.focus(); show(row, false); }
  if (e.key === 'Enter') show(e.target, true);
});
$('.back', main).addEventListener('click', () => main.classList.remove('shown'));
$('[data-done]', main).addEventListener('click', () => leave(${JSON.stringify('% '+(spec.done||tr('Done')).toLowerCase())}));
$('[data-gone]', main).addEventListener('click', () => leave('@{% deleted}'));
$('.search input', main).addEventListener('input', e => { const q = e.target.value.trim().toLowerCase(); $$('li', rows).forEach(r => { r.hidden = !r.textContent.toLowerCase().includes(q); }); bare(); });
`}; },
    settings(){ const ctl=(i,n)=>{ const v=(i.price||'').trim(), o=v.split('/').map(x=>x.trim()).filter(Boolean), lab=`aria-label=""${esc(i.name)}""`; if(/^(on|off)$/i.test(v)) return `<button class=""switch"" role=""switch"" aria-checked=""${/on/i.test(v)}"" ${lab}></button>`; if(o.length>1&&o.length<6&&o.every(x=>x.length<22)) return `<div class=""pick"" role=""group"" ${lab}>${o.map((x,k)=>`<button aria-pressed=""${o.some(y=>/\*$/.test(y))?/\*$/.test(x):!k}"">${esc(x.replace(/\*$/,''))}</button>`).join('')}</div>`; if(/^-?\d+([.,]\d+)?(\s?\D{1,8})?$/.test(v)) return `<div class=""step"" role=""group"" ${lab} data-value=""${esc(v)}""><button aria-label=""@{Less}"">\u2212</button><output>${esc(v)}</output><button aria-label=""@{More}"">+</button></div>`; return v?`<form class=""own""><label class=""input""><input value=""${esc(v)}"" ${lab}${/@/.test(v)?' type=""email""':''}></label><button class=""button"" hidden>@{Save}</button></form>`:/delete|remove|close/i.test(i.name)?`<button class=""button quiet"" data-gone=""${esc(i.name)}"">@{Delete}</button>`:`<button class=""button quiet"">${tr(/password/i.test(i.name)?'Change':'Open')}</button>`; };
      return {html:side()+`  <main class=""main set"">
    ${top()}
${groups.map(g=>`    <section>
      <h2>${esc(g.title)}</h2>
      <div>
${g.items.map((i,n)=>`        <div class=""row""><div><b>${esc(i.name)}</b>${i.note?`<small>${esc(i.note)}</small>`:''}</div>${ctl(i,n)}</div>`).join('\n')}
      </div>
    </section>`).join('\n')}
  </main>
`,css:`.set section { display: grid; grid-template-columns: minmax(150px, 240px) minmax(0, 700px); gap: 4px 48px; margin-top: 64px; }
.set h2 { padding-top: 16px; }
.row { display: flex; align-items: center; justify-content: space-between; gap: 32px; min-height: 66px; padding-block: 8px; }
.row b { font-size: 16px; font-weight: 400; }
.row small { display: block; max-width: 46ch; color: var(--soft); font-size: 13.5px; }
.row .pick { margin-block: 2px; }
.own { display: flex; gap: 8px; }
.own .input { width: 300px; }
.row:has(.pick, .own) { flex-wrap: wrap; }
@media (max-width: 1100px) { .set section { grid-template-columns: minmax(0, 1fr); margin-top: 48px; } }
@media (max-width: 760px) { .row { gap: 12px 16px; } .own, .own .input { width: 100%; } }
`,js:`keep(main);
const pace = v => /[.,]\\d\\d/.test(v) ? .1 : /[.,]\\d/.test(v) ? .5 : 1;
$$('.step', main).forEach(s => roll($('output', s), s.dataset.value));
main.addEventListener('click', e => {
  const flick = e.target.closest('.switch'), choice = e.target.closest('.pick button'), step = e.target.closest('.step button');
  if (flick) flick.setAttribute('aria-checked', String(flick.getAttribute('aria-checked') !== 'true'));
  if (choice) $$('button', choice.parentElement).forEach(b => b.setAttribute('aria-pressed', String(b === choice)));
  if (step) {
    const at = step.parentElement, was = at.dataset.value, part = /[.,](\\d+)/.exec(was), n = Math.max(0, parseFloat(was.replace(',', '.')) + (step.nextElementSibling ? -1 : 1) * pace(was));
    at.dataset.value = was.replace(/\\d+([.,]\\d+)?/, n.toFixed(part ? part[1].length : 0).replace('.', was.includes(',') ? ',' : '.'));
    roll($('output', at), at.dataset.value);
  }
});
main.addEventListener('input', e => { const f = e.target.closest('.own'); if (f) $('.button', f).hidden = e.target.value === e.target.defaultValue; });
main.addEventListener('submit', e => { e.preventDefault(); const i = $('input', e.target), was = i.defaultValue; i.defaultValue = i.value; $('.button', e.target).hidden = true; tell('@{Saved}', () => { i.defaultValue = i.value = was; }); });
main.addEventListener('click', e => { const b = e.target.closest('[data-gone]'); if (b) sure(b.dataset.gone + '?', b.textContent, () => tell('@{Deleted}')); });
`}; },
    signin(){ const g=groups[0]||{items:[]}, asks=(g.items.length?g.items:[{name:tr('Email'),price:'',note:''},{name:tr('Password'),price:'',note:''}]).slice(0,3), ways=groups.slice(1).flatMap(x=>x.items).slice(0,4), word=spec.name||spec.headline, w=wide(word)/100;
      const input=(i,k)=>/code|pin|koodi/i.test(i.name)?`<span class=""code""><input name=""s${k}"" inputmode=""numeric"" autocomplete=""one-time-code"" maxlength=""6"" aria-label=""${esc(i.name)}"">${'<i></i>'.repeat(6)}</span>`:/pass|sala|kenn/i.test(i.name)?`<span class=""input""><input name=""s${k}"" type=""password"" autocomplete=""current-password"" aria-label=""${esc(i.name)}""><button type=""button"" class=""button bare"" aria-label=""@{Show}"">${icon('eye')}</button></span>`:`<label class=""input""><input name=""s${k}"" type=""${/mail/i.test(i.name)?'email':/phone|puhelin/i.test(i.name)?'tel':'text'}"" autocomplete=""${/mail/i.test(i.name)?'email':/phone/i.test(i.name)?'tel':'username'}"" aria-label=""${esc(i.name)}""></label>`;
      return {bare:true,html:`  <main class=""door"">
    <h1 class=""huge"">${esc(word)}</h1>
    <form novalidate>
${asks.map((i,k)=>`      <fieldset${k?' hidden':''}><legend>${esc(i.name)}<small>${esc(i.note)}</small></legend>${input(i,k)}</fieldset>`).join('\n')}
      <button class=""button"">${esc(asks.length>1?tr('Continue'):act)}</button>
    </form>
    <p class=""ways"">${ways.map(i=>`<a href=""#"">${esc(i.name)}</a>`).join('')}</p>
  </main>
`,css:`.door { position: relative; z-index: 0; display: grid; grid-template-rows: minmax(0, 1fr) auto auto; align-items: end; gap: 0; min-height: 100dvh; padding: 48px var(--gut) 48px; overflow: hidden; }
.door h1 { font-size: min(calc((100vw - 2 * var(--gut)) / ${w.toFixed(3)}), 54dvh); line-height: 1.1; margin: 0 0 .2em -.05em; white-space: nowrap; }
.door form { display: flex; align-items: center; gap: 12px; min-height: 92px; }
.door fieldset { display: flex; align-items: center; gap: 32px; min-width: 0; padding: 0; border: 0; }
.door legend { float: left; width: 210px; padding: 0; font-size: 24px; font-weight: 600; letter-spacing: -.01em; line-height: 1.25; }
.door small { display: block; margin-top: 4px; font-size: 16px; font-weight: 400; letter-spacing: 0; }
.door .input { width: min(400px, 42vw); min-height: 68px; padding: 0 8px 0 24px; background: #fff; color: #0a0a0b; box-shadow: var(--float); font-size: 24px; }
.door form > .button { min-height: 68px; padding: 0 32px; font-size: 16px; }
.code { position: relative; display: flex; gap: 8px; }
.code input { position: absolute; inset: 0; width: 100%; border: 0; opacity: 0; font-size: 16px; }
.code i { display: grid; place-items: center; width: 66px; height: 84px; border-radius: calc(var(--r) + 3px); background: #fff; color: #0a0a0b; box-shadow: var(--float); font-size: 36px; font-style: normal; font-weight: 600; }
.code i:nth-of-type(4) { margin-left: 12px; }
.code :focus ~ i.at { box-shadow: 0 0 0 3px var(--press); }
.ways { display: flex; flex-wrap: wrap; gap: 4px 24px; min-height: 44px; margin-top: 16px; }
.ways a { padding: 12px 0; text-decoration: underline; text-underline-offset: .2em; }
@media (max-width: 760px) { .door { padding: 24px 16px 24px; } .door h1 { margin-bottom: .34em; } .door form { display: grid; gap: 16px; } .door fieldset { display: grid; gap: 12px; } .door legend { float: none; width: auto; margin-bottom: 12px; } .door .input { width: 100%; min-height: 60px; } .door form > .button { min-height: 58px; } .code { gap: 8px; } .code i { width: calc((100vw - 82px) / 6); height: 66px; font-size: 36px; } }
`,js:`const next = '';
const right = async (step, value) => step.type === 'email' ? /^\\S+@\\S+\\.\\S+$/.test(value) : step.type === 'password' ? value.length > 7 : value.length > 3;
const form = $('.door form'), steps = $$('fieldset', form), go = $('.button:not([type])', form);
let at = 0;
const code = $('.code input'), cells = $$('.code i');
const mark = () => cells.forEach((c, i) => { c.textContent = code.value[i] || ''; c.classList.toggle('at', i === Math.min(cells.length - 1, code.value.length)); });
code?.addEventListener('input', () => { code.value = code.value.replace(/\\D/g, ''); mark(); if (code.value.length === cells.length) form.requestSubmit(); });
if (code) mark();
const turn = to => {
  const old = steps[at], way = to > at ? 1 : -1;
  at = to;
  steps.forEach((s, k) => { s.hidden = k !== at; });
  if (!calm) steps[at].animate([{ opacity: 0, translate: way * 34 + 'px 0' }, { opacity: 1, translate: '0 0' }], { duration: 280, easing: OUT });
  go.textContent = at < steps.length - 1 ? '@{Continue}' : ${JSON.stringify(act)};
  $('input', steps[at]).focus({ preventScroll: true });
};
form.addEventListener('click', e => {
  const eye = e.target.closest('[aria-label=Show], [aria-label=Hide]');
  if (!eye) return;
  const i = $('input', eye.parentElement), open = i.type === 'password';
  i.type = open ? 'text' : 'password';
  eye.setAttribute('aria-label', open ? '@{Hide}' : '@{Show}');
});
form.addEventListener('submit', async e => {
  e.preventDefault();
  const i = $('input', steps[at]), words = go.textContent;
  go.disabled = true;
  const fine = await right(i, i.value.trim());
  go.disabled = false;
  if (!fine) { shake(i.parentElement); i.setAttribute('aria-invalid', 'true'); $('small', steps[at]).textContent = i.type === 'email' ? '@{Write it like name@example.com}' : '@{That is not right, try again}'; if (i.type !== 'email') i.value = ''; if (code) mark(); i.focus(); return; }
  if (at < steps.length - 1) return turn(at + 1);
  if (next) { location.href = next; return; }
  tell('@{Signed in}');
});
`}; },
    form(){ const field=(i,k,n)=>{ const v=(i.price||'').trim(), hint=/^\[.*\]$/.test(v)?v.slice(1,-1):'', o=v.split('/').map(x=>x.trim()).filter(Boolean), q=`name=""${n}-${k}""`, nm=i.name+' '+hint, note=i.note?`<small>${esc(i.note)}</small>`:'';
        if(/^(on|off)$/i.test(v)) return `<label class=""field across""><span>${esc(i.name)}${note}</span><button type=""button"" class=""switch"" role=""switch"" aria-checked=""${/on/i.test(v)}"" aria-label=""${esc(i.name)}""></button></label>`;
        if(!hint&&o.length>1) return o.length<5&&o.join('').length<44?`<div class=""field all""><span>${esc(i.name)}</span>${note}<div class=""pick"" role=""group"" aria-label=""${esc(i.name)}"">${o.map((x,j)=>`<button type=""button"" aria-pressed=""${o.some(y=>/\*$/.test(y))?/\*$/.test(x):!j}"">${esc(x.replace(/\*$/,''))}</button>`).join('')}</div></div>`:`<label class=""field""><span>${esc(i.name)}</span>${note}<span class=""input""><select ${q}>${o.map(x=>`<option${/\*$/.test(x)?' selected':''}>${esc(x.replace(/\*$/,''))}</option>`).join('')}</select></span></label>`;
        if(/message|description|notes?\b|details|comment|address|why|about/i.test(nm)&&!/mail/i.test(nm)) return `<label class=""field all""><span>${esc(i.name)}</span>${note}<span class=""input""><textarea ${q}>${esc(hint?'':v)}</textarea></span></label>`;
        const type=/mail/i.test(nm)?'email':/phone|mobile/i.test(nm)?'tel':/\bdate\b|day of|birth|starts?$|ends?$|due/i.test(nm)?'date':/pass/i.test(nm)?'password':'text', short=/amount|price|number|qty|quantity|post.?code|zip|age|size|weight|length|hours|cost/i.test(nm), opt=/optional/i.test(i.note||'');
        return `<label class=""field${short||type==='date'?' short':''}""><span>${esc(i.name)}</span>${note}<span class=""input""><input ${q} type=""${type}""${short?' inputmode=""decimal""':''}${hint&&type==='text'?` placeholder=""${esc(hint)}""`:''}${hint||!v?'':` value=""${esc(v)}""`}${opt?'':' required'}></span></label>`; };
      return {html:side()+`  <main class=""main fill"">
    <form novalidate>
      ${top()}
${groups.map((g,n)=>`      <section>
        <h2>${esc(g.title)}</h2>
        <div>
${g.items.map((i,k)=>'          '+field(i,k,n)).join('\n')}
        </div>
      </section>`).join('\n')}
      <footer><button type=""button"" class=""button quiet"" data-back>@{Cancel}</button><button class=""button"">${esc(act)}</button></footer>
    </form>
  </main>
`,css:`.fill { padding-bottom: 0; }
.fill form { gap: 0; }
.fill section { display: grid; grid-template-columns: minmax(150px, 240px) minmax(0, 700px); gap: 16px 48px; margin-top: 64px; }
.fill section > div { display: grid; grid-template-columns: 1fr 1fr; gap: 24px 16px; }
.fill h2 { padding-top: 32px; }
.all { grid-column: 1 / -1; }
.short .input { max-width: 200px; }
.across { grid-column: 1 / -1; display: flex; align-items: center; justify-content: space-between; min-height: 60px; }
.across small { display: block; }
.field .pick { justify-self: start; }
.fill footer { position: sticky; bottom: 0; display: flex; justify-content: flex-end; gap: 8px; margin: 64px calc(-1 * var(--gut)) 0; padding: 16px var(--gut); border-top: 1px solid var(--line); background: var(--sheet, var(--ground)); }
@media (max-width: 1100px) { .fill section { grid-template-columns: minmax(0, 1fr); margin-top: 48px; } .fill h2 { padding: 0; } }
@media (max-width: 760px) { .fill section > div { grid-template-columns: minmax(0, 1fr); } .fill footer { margin-inline: -18px; padding: 12px 16px; } .fill footer .button { flex: 1; } }
`,js:`const form = $('form', main);
const check = f => {
  const i = $('input, textarea', f), v = i?.value.trim();
  if (!i) return '';
  if (i.required && !v) return '@{Fill this in}';
  if (i.type === 'email' && v && !/^\\S+@\\S+\\.\\S+$/.test(v)) return '@{Write it like name@example.com}';
  return '';
};
const say = (f, text) => { let w = $('.wrong', f); if (!text) { w?.remove(); return; } if (!w) { w = document.createElement('small'); w.className = 'wrong'; w.role = 'alert'; f.append(w); } w.textContent = text; };
form.addEventListener('click', e => {
  const flick = e.target.closest('.switch'), choice = e.target.closest('.pick button');
  if (flick) { e.preventDefault(); flick.setAttribute('aria-checked', String(flick.getAttribute('aria-checked') !== 'true')); }
  if (choice) $$('button', choice.parentElement).forEach(b => b.setAttribute('aria-pressed', String(b === choice)));
});
form.addEventListener('input', e => { const f = e.target.closest('.field'); if ($('.wrong', f)) say(f, check(f)); });
form.addEventListener('submit', e => {
  e.preventDefault();
  const bad = $$('.field', form).filter(f => { const w = check(f); say(f, w); return w; });
  if (bad.length) { bad.forEach(f => shake($('.input', f))); $('input, textarea', bad[0]).focus(); return; }
  tick(e.submitter || $('.button:not(.quiet, .bare)', form));
  tell('@{Saved}');
});
$('[data-back]', main).addEventListener('click', () => history.back());
`}; },
    record(){ const g=groups[0]||{items:[]}, rest=groups.slice(1,4), times=x=>x.items.filter(i=>DATE.test(i.price||'')&&!MONEY.test(i.price||'')).length>x.items.length*.6, st=(g.items.find(i=>/status|state/i.test(i.name))||{}).price;
      return {html:side()+`  <main class=""main record"">
    ${top(`<button class=""button quiet"" data-edit>@{Edit}</button>${plus}`,plus?280:110)}
    <p class=""lead"">${[st?mark(st):'',spec.line?`<span>${esc(spec.line)}</span>`:''].filter(Boolean).join('')}</p>
    <dl class=""strip facts"">
${g.items.filter(i=>i.price!==st).map(i=>`      <div><dt>${esc(i.name)}</dt><dd>${shown(i.price)}${i.note?`<small>${esc(i.note)}</small>`:''}</dd></div>`).join('\n')}
    </dl>
    <div class=""parts"">
${rest.map(x=>times(x)?`      <section><h2>${esc(x.title)}</h2>
        <ol class=""line"">${x.items.map(i=>`<li><time>${esc(i.price)}</time><b>${esc(i.name)}</b>${i.note?`<p>${esc(i.note)}</p>`:''}</li>`).join('')}</ol></section>`:`      <section><h2>${esc(x.title)}</h2>
        <ul class=""rows"">${x.items.map(i=>`<li><span>${esc(i.name)}${i.note?`<small>${esc(i.note)}</small>`:''}</span>${status(i)}<b class=""num"">${esc(i.price)}</b></li>`).join('')}</ul></section>`).join('\n')}
    </div>
  </main>
`,css:`.record .lead { display: flex; flex-wrap: wrap; gap: 4px 24px; margin-top: 24px; font-size: 24px; }
.facts { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 24px 32px; margin-top: 48px; }
.facts dt { color: color-mix(in srgb, currentColor var(--dim), transparent); font-size: 13.5px; }
.facts dd { margin-top: 2px; font-size: 24px; font-weight: 600; letter-spacing: -.01em; }
.facts small { display: block; font-size: 13.5px; font-weight: 400; letter-spacing: 0; color: color-mix(in srgb, currentColor var(--dim), transparent); }
.facts input { width: 100%; height: 48px; margin: 4px 0 8px; font-size: 16px; letter-spacing: 0; padding: 0 16px; border: 0; border-radius: var(--r); background: var(--raised); color: var(--raised-ink); font-weight: 600; }
.parts { display: grid; gap: 64px; margin-top: 64px; }
.rows, .line { margin-top: 16px; }
.rows li { display: flex; align-items: center; gap: 24px; min-height: 64px; border-top: 1px solid var(--line); }
.rows li > span:first-child { flex: 1; font-size: 16px; font-weight: 600; }
.rows small { display: block; color: var(--soft); font-size: 13.5px; font-weight: 400; }
.line li { position: relative; display: grid; grid-template-columns: 150px minmax(0, 1fr); gap: 0 24px; padding: 0 0 24px 32px; }
.line li::before { content: """"; position: absolute; left: 0; top: 6px; width: 12px; height: 12px; border-radius: 99px; background: var(--ink); }
.line li:first-child::before { background: var(--press); }
.line li:not(:last-child)::after { content: """"; position: absolute; left: 5px; top: 18px; bottom: -6px; width: 2px; background: var(--fill-more); }
.line time { color: var(--soft); font-variant-numeric: tabular-nums; }
.line b { font-size: 16px; font-weight: 600; }
.line p { grid-column: 2; color: var(--soft); }
@media (max-width: 760px) { .facts { grid-template-columns: 1fr 1fr; } .line li { grid-template-columns: minmax(0, 1fr); } .line p { grid-column: 1; } }
`,js:`const edit = $('[data-edit]', main), facts = $$('.facts dd', main);
edit.addEventListener('click', () => {
  const on = edit.dataset.edit !== 'on';
  edit.dataset.edit = on ? 'on' : '';
  edit.textContent = on ? '@{Save}' : '@{Edit}';
  edit.classList.toggle('quiet', !on);
  if (on) facts.forEach(d => { const i = document.createElement('input'); i.value = d.firstChild.textContent; i.setAttribute('aria-label', d.previousElementSibling.textContent); d.dataset.was = i.value; d.firstChild.replaceWith(i); });
  else {
    const was = facts.map(d => d.dataset.was), now = facts.map(d => $('input', d).value);
    facts.forEach((d, k) => $('input', d).replaceWith(now[k]));
    if (was.some((w, k) => w !== now[k])) tell('@{Saved}', () => facts.forEach((d, k) => d.firstChild.replaceWith(was[k])));
  }
  if (on) $('input', facts[0])?.focus();
});
$('[data-new]', main)?.addEventListener('click', e => {
  const b = e.currentTarget, line = $('.line', main), li = document.createElement('li');
  b.disabled = true;
  li.innerHTML = '<time></time><b></b>';
  $('time', li).textContent = hour();
  $('b', li).textContent = ${JSON.stringify(spec.done||tr('Done'))};
  if (line) flip($$('li', line), () => line.prepend(li));
  tell(${JSON.stringify(spec.done||tr('Done'))}, () => { b.disabled = false; if (line) flip($$('li', line), () => li.remove()); });
});
`}; },
    plan(){ const plans=(groups[0]||{items:[]}).items.slice(0,4), rest=groups.slice(1,3), two=plans.some(p=>/\d.*\/.*\d/.test(p.price||'')), now=Math.max(0,plans.findIndex(p=>(p.marks||[]).some(m=>/current|yours|now/i.test(m[1])))), share=i=>{ const v=String(i.price||''), m=/^(\d+(?:[.,]\d+)?)\s*(?:of|\/|\u2009\/)\s*(\d+(?:[.,]\d+)?)/.exec(v); return m?figure(m[1])/figure(m[2])*100:/%/.test(v)?parseFloat(v):NaN; };
      return {html:side()+`  <main class=""main plans"">
    ${top(two?`<div class=""pick"" role=""group"" aria-label=""@{Period}""><button aria-pressed=""true"">@{Monthly}</button><button aria-pressed=""false"">@{Yearly}</button></div>`:'',two?230:0)}
    <form class=""offers"">
${plans.map((p,k)=>{ const q=String(p.price||'').split(/\s*\/\s*/); return `      <label><input type=""radio"" name=""plan"" value=""${esc(p.name)}""${k===now?' checked data-now':''}><span class=""name"">${esc(p.name)}${k===now?'<small>@{Your plan}</small>':''}</span><span class=""what"">${esc(p.note)}</span><b data-prices=""${esc(JSON.stringify(two?[q[0],q[1]||q[0]]:[p.price]))}"">${esc(two?q[0]:p.price)}</b></label>`; }).join('\n')}
      <button class=""button"" hidden></button>
    </form>
${rest.map(g=>g.items.some(i=>!isNaN(share(i)))?`    <section class=""use""><h2>${esc(g.title)}</h2>
      <ul>${g.items.map(i=>`<li><span>${esc(i.name)}</span><b class=""num"">${esc(i.price)}</b><i style=""--v: ${Math.min(100,share(i)||0).toFixed(1)}""></i>${i.note?`<small>${esc(i.note)}</small>`:''}</li>`).join('')}</ul></section>`:`    <section class=""bills""><h2>${esc(g.title)}</h2>
      <ul>${g.items.map(i=>`<li><b>${shown(i.name)}</b><span class=""soft"">${esc(i.note)}</span>${status(i)}<span class=""num"">${esc(i.price)}</span><button class=""button bare"" aria-label=""@{Download} ${esc(i.name)}"">${icon('download')}</button></li>`).join('')}</ul></section>`).join('\n')}
  </main>
`,css:`.offers { gap: 0; margin-top: 48px; }
.offers label { position: relative; display: grid; grid-template-columns: minmax(200px, 1fr) minmax(0, 2fr) minmax(130px, auto); align-items: center; gap: 32px; min-height: 112px; padding: 16px 32px; border-radius: calc(var(--r) + 8px); cursor: pointer; transition: background-color .16s, color .16s; }
.offers input { position: absolute; opacity: 0; }
.offers .name, .offers b { font: var(--head); font-stretch: var(--stretch, 100%); font-size: 36px; letter-spacing: var(--track); line-height: 1.05; }
.offers .name small { display: block; margin-top: 4px; font: var(--text); font-size: 16px; letter-spacing: 0; }
.offers b { justify-self: end; font-variant-numeric: tabular-nums; }
.offers label:has(:checked) { background: var(--flat); color: var(--on-flat); }
.offers label:has(:focus-visible) { outline: 2.5px solid var(--press-ink); }
.offers > .button { justify-self: end; margin-top: 16px; }
.plans section { margin-top: 64px; }
.use ul { display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 32px 48px; margin-top: 24px; }
.use li { display: grid; grid-template-columns: 1fr auto; align-content: start; gap: 8px; font-size: 16px; }
.use i { grid-column: 1 / -1; height: 14px; border-radius: 99px; background: linear-gradient(var(--ink) 0 0) 0 0 / calc(var(--v) * 1%) 100% no-repeat var(--fill-more); }
.use small { grid-column: 1 / -1; color: var(--soft); font-size: 13.5px; }
.bills ul { margin-top: 12px; }
.bills li { display: grid; grid-template-columns: minmax(140px, 1fr) minmax(0, 2fr) auto auto 46px; align-items: center; gap: 24px; min-height: 60px; border-top: 1px solid var(--line); }
@media (hover: hover) { .offers label:not(:has(:checked)):hover { background: var(--fill); } }
@media (max-width: 760px) { .offers label { grid-template-columns: 1fr auto; gap: 4px 16px; padding: 16px 16px; margin-inline: -8px; } .offers .what { grid-area: 2 / 1 / 3 / 3; } .offers .name, .offers b { font-size: 24px; } .offers > .button { justify-self: stretch; } .bills li { grid-template-columns: 1fr auto 40px; gap: 12px; } .bills .soft, .bills .mark { display: none; } }
`,js:`const offers = $('.offers', main), button = $('.button', offers), prices = $$('[data-prices]', offers);
let term = 0;
const price = b => JSON.parse(b.dataset.prices)[term] || b.textContent;
const same = () => { const c = $(':checked', offers), own = 'now' in c.dataset; button.hidden = own; button.textContent = ${put('Change to %','c.value')}; };
prices.forEach(b => roll(b, price(b)));
offers.addEventListener('change', same);
$('.pick', main)?.addEventListener('click', e => { const b = e.target.closest('button'), all = $$('.pick button', main); if (!b) return; all.forEach(x => x.setAttribute('aria-pressed', String(x === b))); term = all.indexOf(b); prices.forEach(p => roll(p, price(p))); });
const settle = r => { $$('small', offers).forEach(s => s.remove()); $$('input', offers).forEach(i => { delete i.dataset.now; }); r.dataset.now = ''; r.checked = true; const s = document.createElement('small'); s.textContent = '@{Your plan}'; $('.name', r.parentElement).append(s); same(); };
offers.addEventListener('submit', e => { e.preventDefault(); const was = $('[data-now]', offers), now = $(':checked', offers); settle(now); tell(${put('You are on % now','now.value')}, () => settle(was)); });
`}; },
    tool(){ const ins=(groups[0]||{items:[]}).items, outs=(groups[1]||{items:[]}).items, a=outs[0]||{name:'',price:'0',note:''}, big=step(a.price,640,273);
      const ctl=(i,k)=>{ const v=(i.price||'').trim(), o=v.split('/').map(x=>x.trim()).filter(Boolean), lab=`aria-label=""${esc(i.name)}""`, r=/^(-?[\d.,]+)\s*(\D*?)\s*\(\s*(-?[\d.,]+)\s*(?:to|-|\u2013)\s*(-?[\d.,]+)\s*\)$/.exec(v); if(/^(on|off)$/i.test(v)) return `<button type=""button"" class=""switch"" name=""i${k}"" role=""switch"" aria-checked=""${/on/i.test(v)}"" ${lab}></button>`; if(r) return `<output class=""num"">${esc(r[1]+(r[2]?' '+r[2]:''))}</output><input type=""range"" name=""i${k}"" value=""${figure(r[1])}"" min=""${figure(r[3])}"" max=""${figure(r[4])}"" step=""${/[.,]/.test(r[1])?.1:1}"" data-unit=""${esc(r[2])}"" ${lab}>`; if(o.length>1) return `<div class=""pick"" role=""group"" ${lab}>${o.map((x,j)=>`<button type=""button"" aria-pressed=""${o.some(y=>/\*$/.test(y))?/\*$/.test(x):!j}"">${esc(x.replace(/\*$/,''))}</button>`).join('')}</div>`; return `<label class=""input""><input name=""i${k}"" value=""${esc(v)}"" ${lab}${/^[\d\s.,]+$/.test(v)?' inputmode=""decimal""':''}></label>`; };
      return {html:side()+`  <main class=""main works"">
    ${top()}
    <form>
${ins.map((i,k)=>`      <div class=""given""><span>${esc(i.name)}${i.note?`<small>${esc(i.note)}</small>`:''}</span>${ctl(i,k)}</div>`).join('\n')}
    </form>
    <section class=""strip result"" aria-live=""polite"">
      <b class=""huge"">${esc(a.price)}</b>
      <p>${esc(a.name)}${a.note?`<small>${esc(a.note)}</small>`:''}</p>
      <dl>
${outs.slice(1).map(i=>`        <div><dt>${esc(i.name)}</dt><dd>${esc(i.price)}</dd></div>`).join('\n')}
      </dl>
    </section>
  </main>
`,css:`.works { display: grid; grid-template-columns: minmax(280px, 440px) minmax(0, 1fr); grid-template-rows: auto 1fr; gap: 48px clamp(48px, 7vw, 96px); align-content: start; }
.works .head { grid-column: 1 / -1; }
.works form { align-content: start; gap: 24px; }
.given { display: grid; grid-template-columns: 1fr auto; align-items: center; gap: 12px 16px; font-size: 16px; }
.given small { display: block; color: var(--soft); font-size: 13.5px; }
.given > :is(.input, .pick, input[type=range]) { grid-column: 1 / -1; justify-self: stretch; }
.given .pick { justify-self: start; }
.given output { font-size: 24px; font-weight: 600; }
.result { align-self: start; }
.result .huge { margin-left: -.045em; font-size: min(${big.toFixed(0)}px, ${(big/14.4).toFixed(1)}vw); }
.result p { margin-top: 24px; font-size: 24px; }
.result small { display: block; color: color-mix(in srgb, currentColor var(--dim), transparent); font-size: 16px; }
.result dl { margin-top: 48px; }
.result dl div { display: flex; justify-content: space-between; gap: 24px; min-height: 58px; align-items: center; border-top: 1px solid var(--line); font-size: 16px; }
.result dd { font-weight: 600; font-variant-numeric: tabular-nums; }
@media (max-width: 760px) { .works { grid-template-columns: minmax(0, 1fr); gap: 32px; } .result { order: -1; } .works .head { order: -2; } .result .huge { font-size: ${step(a.price,340,122)}px; } }
`,js:`keep($('form', main));
const form = $('form', main), outs = [$('.result .huge', main), ...$$('.result dd', main)];
const read = () => Object.fromEntries($$('.given', form).map(g => [$(':scope > span', g).firstChild.textContent, g.querySelector('.switch')?.getAttribute('aria-checked') === 'true' || g.querySelector('[aria-pressed=true]')?.textContent || g.querySelector('input')?.value || false]));
const work = given => outs.map(o => o.dataset.now || o.textContent);
const show = () => work(read()).forEach((v, k) => { outs[k].dataset.now = v; roll(outs[k], v); });
form.addEventListener('input', e => { if (e.target.type === 'range') e.target.previousElementSibling.textContent = say(Number(e.target.value), e.target.step < 1 ? 1 : 0) + (e.target.dataset.unit ? ' ' + e.target.dataset.unit : ''); show(); });
form.addEventListener('click', e => {
  const flick = e.target.closest('.switch'), choice = e.target.closest('.pick button');
  if (flick) flick.setAttribute('aria-checked', String(flick.getAttribute('aria-checked') !== 'true'));
  if (choice) $$('button', choice.parentElement).forEach(b => b.setAttribute('aria-pressed', String(b === choice)));
  if (flick || choice) show();
});
form.addEventListener('submit', e => e.preventDefault());
show();
`}; },
    board(){ return {html:side()+`  <main class=""main boarded"">
    ${top(plus,plus?190:0)}
    <div class=""board"">
${groups.map(g=>`      <section class=""lane""><h2>${esc(g.title)} <span class=""num"">${g.items.length}</span></h2>
        <ul>
${g.items.map(i=>`          <li tabindex=""0""><b>${esc(i.name)}</b>${i.note?`<p>${esc(i.note)}</p>`:''}${i.price||(i.marks||[]).length?`<div><span class=""num"">${esc(i.price)}</span>${status(i)}</div>`:''}</li>`).join('\n')}
        </ul></section>`).join('\n')}
    </div>
    <div class=""menu"" popover><small>@{Move to}</small>${groups.map((g,k)=>`<button data-lane=""${k}"">${esc(g.title)}</button>`).join('')}<button class=""danger"" data-gone>@{Delete}</button></div>
${ask([[tr('Title'),'name'],[tr('Note'),'text']])}  </main>
`,css:`.boarded { display: grid; grid-template-rows: auto minmax(0, 1fr); gap: 48px; padding: var(--pad-top) 0 0; overflow: hidden; }
.boarded .head { padding-inline: var(--gut); }
.boarded h1 { font-size: min(var(--h1), 81px); }
.board { display: grid; grid-auto-flow: column; grid-auto-columns: minmax(232px, 1fr); gap: 24px; padding: 0 var(--gut) 32px; overflow: auto; scroll-snap-type: x proximity; }
.lane { display: flex; flex-direction: column; min-height: 0; scroll-snap-align: start; scroll-margin-left: var(--gut); }
.lane h2 { display: flex; align-items: baseline; gap: 8px; margin-bottom: 8px; font-size: 24px; }
.lane h2 span { letter-spacing: 0; color: var(--soft); font-weight: 400; }
.lane ul { display: flex; flex-direction: column; flex: 1; gap: 8px; min-height: 160px; }
.lane li { display: grid; gap: 4px; padding: 16px 24px; border-radius: calc(var(--r) + 4px); background: var(--card); color: var(--card-ink); cursor: grab; user-select: none; touch-action: none; transition: rotate .2s var(--out), box-shadow .2s, scale .2s var(--out); }
.lane li b { display: -webkit-box; overflow: hidden; font-size: 24px; font-weight: 600; line-height: 1.3; -webkit-box-orient: vertical; -webkit-line-clamp: 2; }
.lane li p { color: color-mix(in srgb, currentColor var(--dim), transparent); font-size: 16px; }
.lane li div { display: flex; justify-content: space-between; gap: 12px; margin-top: 12px; font-size: 13.5px; }
.lane li.held { position: fixed; z-index: 8; margin: 0; rotate: 2.5deg; scale: 1.03; box-shadow: var(--float); cursor: grabbing; pointer-events: none; }
.lane li.gap { background: var(--fill); padding: 0; }
@media (max-width: 760px) { .boarded { padding-top: 24px; gap: 40px; } .board { grid-auto-columns: 84%; padding-inline: 16px; scroll-snap-type: x mandatory; } .lane { scroll-margin-left: 18px; } .lane li { touch-action: pan-x pan-y; } }
`,js:`keep($('.board', main));
const board = $('.board', main), lanes = $$('.lane', board), cards = l => $$('li:not(.held)', l);
const count = () => lanes.forEach(l => roll($('h2 span', l), $$('li', l).length)), menu = $('.menu', main);
let held, gap, from, grab, one, slid;
const move = e => {
  if (!held) return;
  if (!gap) {
    if (Math.hypot(e.clientX - grab.x, e.clientY - grab.y) < 5) return;
    slid = true;
    const r = held.getBoundingClientRect();
    from = [held.parentElement, held.nextElementSibling];
    gap = document.createElement('li');
    gap.className = 'gap';
    gap.style.height = r.height + 'px';
    held.before(gap);
    held.style.cssText = 'width:' + r.width + 'px;height:' + r.height + 'px;left:' + r.left + 'px;top:' + r.top + 'px';
    held.classList.add('held');
  }
  held.style.translate = e.clientX - grab.x + 'px ' + (e.clientY - grab.y) + 'px';
  const lane = lanes.find(l => { const r = l.getBoundingClientRect(); return e.clientX >= r.left && e.clientX <= r.right; });
  if (!lane) return;
  const next = cards(lane).find(c => { if (c === gap) return false; const r = c.getBoundingClientRect(); return e.clientY < r.top + r.height / 2; }) || null;
  if (gap.parentElement === $('ul', lane) && (gap.nextElementSibling === next || next === null && gap === $('ul', lane).lastElementChild)) return;
  flip($$('li:not(.held, .gap)', board), () => $('ul', lane).insertBefore(gap, next), 200);
};
const let_go = () => {
  removeEventListener('pointermove', move);
  if (held && gap) {
    const a = held.getBoundingClientRect(), card = held, back = from, moved = back[0] !== gap.parentElement;
    gap.replaceWith(card);
    card.classList.remove('held');
    card.style.cssText = '';
    const b = card.getBoundingClientRect();
    if (!calm) card.animate([{ translate: a.left - b.left + 'px ' + (a.top - b.top) + 'px', rotate: '2.5deg' }, { translate: '0 0', rotate: '0deg' }], { duration: 240, easing: OUT });
    count();
    if (moved) tell($('b', card).textContent + ': ' + $('h2', card.closest('.lane')).firstChild.textContent.trim(), () => { flip($$('li', board), () => back[0].insertBefore(card, back[1]?.parentElement === back[0] ? back[1] : null)); count(); });
  }
  held = gap = null;
};
const put = (card, lane) => {
  const back = [card.parentElement, card.nextElementSibling];
  flip($$('li', board).filter(l => l !== card), () => fly(card, () => $('ul', lane).prepend(card)));
  count();
  tell($('b', card).textContent + ': ' + $('h2', lane).firstChild.textContent.trim(), () => { flip($$('li', board), () => back[0].insertBefore(card, back[1])); count(); });
};
board.addEventListener('click', e => {
  const card = e.target.closest('li');
  if (!card || slid) return;
  one = card;
  $$('[data-lane]', menu).forEach(b => { b.hidden = lanes[b.dataset.lane] === card.closest('.lane'); });
  openMenu(menu, card);
});
menu.addEventListener('click', e => {
  const b = e.target.closest('button'), card = one, at = card.parentElement, after = card.nextElementSibling;
  if (!b) return;
  menu.hidePopover();
  if (b.dataset.lane) put(card, lanes[b.dataset.lane]);
  else { drop(card, () => flip($$('li', board), () => { card.remove(); count(); })); tell(${put('% deleted',""$('b', card).textContent"")}, () => { flip($$('li', board), () => at.insertBefore(card, after)); count(); }); }
});
asks(main, f => {
  const li = document.createElement('li');
  li.tabIndex = 0;
  li.innerHTML = '<b></b>' + (f.text ? '<p></p>' : '');
  $('b', li).textContent = f.name;
  if (f.text) $('p', li).textContent = f.text;
  flip($$('li', board), () => $('ul', lanes[0]).prepend(li));
  if (!calm) li.animate([{ opacity: 0, scale: .96 }, { opacity: 1, scale: 1 }], { duration: 220, easing: OUT });
  count();
  tell(${put('% added','f.name')}, () => { flip($$('li', board), () => li.remove()); count(); });
});
board.addEventListener('pointerdown', e => {
  slid = false;
  if (e.button || e.pointerType === 'touch') return;
  held = e.target.closest('li');
  if (!held) return;
  grab = { x: e.clientX, y: e.clientY };
  addEventListener('pointermove', move);
  addEventListener('pointerup', let_go, { once: true });
});
board.addEventListener('keydown', e => {
  const card = e.target.closest('li'), way = { ArrowRight: 1, ArrowLeft: -1 }[e.key], to = card && way && lanes[lanes.indexOf(card.closest('.lane')) + way];
  if (card && e.key === 'Enter') return card.click();
  if (!to || !e.ctrlKey) return;
  e.preventDefault();
  put(card, to);
  card.focus();
});
count();
`}; },
    calendar(){ const plainDay=s=>s.replace(/\s*\(today\)/i,'').trim(), long=groups.slice(0,7).some(g=>plainDay(g.title).length>8), brief=s=>{ s=plainDay(s); if(!long) return s; const w=s.split(/[\s,]+/), n=w.find(x=>/^\d{1,2}\.?$/.test(x)); return /^\p{L}{3,}/u.test(w[0])?w[0].slice(0,3)+(n?' '+n:''):s; }, gs=groups.slice(0,7).map(g=>({...g,title:brief(g.title)+(/\(today\)/i.test(g.title)?' (today)':'')})), clock=day, spans=gs.flatMap(g=>g.items.map(i=>clock(i.price))).filter(Boolean), from=Math.max(0,Math.floor(Math.min(8,...spans.map(s=>s[0])))), to=Math.min(24,Math.ceil(Math.max(17,...spans.map(s=>s[1])))), n=to-from;
      return {html:side()+`  <main class=""main week"">
    ${top(`<button class=""button bare"" data-turn=""-1"" aria-label=""@{Earlier}"">${icon('right')}</button><button class=""button quiet"" data-turn=""0"">@{Today}</button><button class=""button bare"" data-turn=""1"" aria-label=""@{Later}"">${icon('right')}</button>${plus}`,plus?400:250)}
    <div class=""grid"" style=""--days: ${gs.length}; --hours: ${n}"">
      <ol class=""hours"">${Array.from({length:n},(_,k)=>`<li>${String(from+k).padStart(2,'0')}</li>`).join('')}</ol>
${gs.map(g=>`      <section class=""day${/\(today\)/i.test(g.title)?' today':''}""><h2>${esc(g.title.replace(/\s*\(today\)/i,''))}</h2>
        <div>${g.items.map(i=>{ const s=clock(i.price)||[from,from+1]; return `<button${s[1]-s[0]<1.25?' class=""short""':''} style=""--at: ${+(s[0]-from).toFixed(2)}; --long: ${+(s[1]-s[0]).toFixed(2)}""><b>${esc(i.name)}</b><span class=""num"">${esc(i.price.replace(/\s*-\s*/,'\u2013'))}</span>${i.note?`<span>${esc(i.note)}</span>`:''}</button>`; }).join('')}</div></section>`).join('\n')}
    </div>
    <div class=""menu peek"" popover><h3></h3><p class=""num""></p><p class=""soft""></p><div class=""ends""><button class=""button quiet"" data-gone>@{Delete}</button></div></div>
${ask([[tr('Title'),'name'],[tr('Day'),'day',gs.map(g=>g.title.replace(/\s*\(today\)/i,''))],[tr('From'),'from',/^0/.test(all[0]?.price)?'09:00':'9:00'],[tr('To'),'to','10:00'],[tr('Note'),'text']])}  </main>
`,css:`.week { display: grid; grid-template-rows: auto minmax(0, 1fr); gap: 32px; padding: var(--pad-top) 0 0; overflow: hidden; }
.week .head { padding-inline: var(--gut); }
.week h1 { font-size: min(var(--h1), 81px); }
.week .head .button.quiet + .bare { margin-right: 12px; }
[data-turn=""-1""] .icon { scale: -1 1; }
.grid { --hour: max(62px, calc((100dvh - 270px) / var(--hours))); position: relative; display: grid; grid-template-columns: 50px repeat(var(--days), minmax(${gs.length>5?112:128}px, 1fr)); padding: 0 var(--gut) 32px calc(var(--gut) - 8px); overflow: auto; }
.hours { padding-top: 48px; }
.hours li { height: var(--hour); color: var(--soft); font-size: 13.5px; line-height: 1; font-variant-numeric: tabular-nums; translate: 0 -.5em; }
.day h2 { position: sticky; top: 0; z-index: 2; height: 52px; padding: 4px 4px 0 8px; overflow: hidden; background: var(--sheet, var(--ground)); font-size: ${gs.length>5?16:24}px; line-height: 32px; text-overflow: ellipsis; white-space: nowrap; }
.day.today h2 { color: var(--press-ink); }
.day > div { position: relative; height: calc(var(--hour) * var(--hours)); background: repeating-linear-gradient(var(--line) 0 1px, transparent 1px var(--hour)); }
.day > div button { position: absolute; top: calc(var(--at) * var(--hour) + 2px); left: calc(var(--col, 0) / var(--cols, 1) * 100% + 4px); width: calc(100% / var(--cols, 1) - 8px); display: grid; align-content: start; height: calc(var(--long) * var(--hour) - 4px); min-height: 32px; padding: 12px 12px; border-radius: var(--r); background: var(--flat); color: var(--on-flat); font-size: 13.5px; line-height: 1.3; text-align: left; overflow: hidden; transition: scale .15s ease-out; }
.day > div button:active { scale: .98; }
.day > div b { font-size: 16px; font-weight: 700; }
.day .short { padding-block: 8px; }
.day .short span:nth-child(3) { display: none; }
.day .short b { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.day.today > div button { background: var(--press); color: var(--on-press); }
.peek { width: 280px; padding: 24px; }
.peek h3 { font-size: 24px; margin-bottom: 8px; }
.peek .ends button { width: auto; min-width: 0; margin-top: 12px; justify-content: center; background: var(--fill); }
@media (max-width: 760px) { .week .head .quiet { display: none; } .week { padding-top: 24px; } .grid { grid-template-columns: 34px repeat(var(--days), 76%); padding-inline: 12px; } }
`,js:`const peek = $('.peek', main), grid = $('.grid', main), days = $$('.day', main), heads = $$('.day h2', main), names = heads.map(h => h.textContent), today = days.findIndex(d => d.classList.contains('today')), weeks = new Map();
let one, week = 0;
const clock = s => { const m = /(\\d{1,2})(?:[:.](\\d\\d))?/.exec(s); return m ? +m[1] + (m[2] || 0) / 60 : null; }, two = /^0/.test($('.day .num', main)?.textContent || ''), written = n => String(Math.floor(n)).padStart(two ? 2 : 1, '0') + ':' + String(Math.round(n % 1 * 60)).padStart(2, '0');
const lay = at => {
  const all = [...at.children].map(e => ({ e, a: +e.style.getPropertyValue('--at'), b: +e.style.getPropertyValue('--at') + +e.style.getPropertyValue('--long') })).sort((x, y) => x.a - y.a);
  let set = [], end = -1;
  const close = () => { const n = Math.max(1, ...set.map(x => x.col + 1)); set.forEach(x => { x.e.style.setProperty('--col', x.col); x.e.style.setProperty('--cols', n); }); set = []; };
  all.forEach(x => { if (x.a >= end - .01) close(); x.col = 0; while (set.some(y => y.col === x.col && y.b > x.a + .01)) x.col++; set.push(x); end = Math.max(end, x.b); });
  close();
};
days.forEach(d => lay($('div', d)));
if (today > 0 && grid.scrollWidth > grid.clientWidth) grid.scrollLeft = days[today].offsetLeft - 58;
const start = (() => {
  const n = names.map(s => +(/\\d+/.exec(s) || [0])[0]), now = new Date(), on = k => new Date(now.getFullYear(), now.getMonth(), now.getDate() + k);
  for (let k = 0; n[0] && k < 200; k++) for (const s of [k, -k]) if (on(s).getDate() === n[0] && on(s + n.length - 1).getDate() === n[n.length - 1]) return on(s);
})();
const title = $('h1', main).textContent, on = to => new Date(start.getFullYear(), start.getMonth(), start.getDate() + to * 7), month = d => d.toLocaleDateString(document.documentElement.lang || 'en', { month: 'long' });
const count = d => { const a = new Date(d.getFullYear(), d.getMonth(), d.getDate() + 3 - (d.getDay() + 6) % 7), b = new Date(a.getFullYear(), 0, 4); return 1 + Math.round(((a - b) / 864e5 - 3 + (b.getDay() + 6) % 7) / 7); };
const turn = to => {
  const way = Math.sign(to - week);
  weeks.set(week, days.map(d => [...$('div', d).children]));
  week = to;
  days.forEach((d, k) => {
    $('div', d).replaceChildren(...(weeks.get(to)?.[k] || []));
    if (start) heads[k].textContent = names[k].replace(/\\d+/, new Date(start.getFullYear(), start.getMonth(), start.getDate() + k + to * 7).getDate());
    d.classList.toggle('today', !to && k === today);
  });
  if (start) $('h1', main).textContent = title.replace(new RegExp('\\\\b' + count(start) + '\\\\b'), count(on(to))).replace(month(start), month(on(to)));
  if (!calm && way) days.forEach(d => d.animate([{ opacity: 0, translate: way * 32 + 'px 0' }, { opacity: 1, translate: '0 0' }], { duration: 260, easing: OUT }));
};
$('.head', main).addEventListener('click', e => { const b = e.target.closest('[data-turn]'); if (b) turn(+b.dataset.turn && week + +b.dataset.turn); });
const ask = asks(main, f => {
  const a = Math.min(${to} - .5, Math.max(${from}, clock(f.from) ?? ${from} + 1)), b = Math.min(${to}, Math.max(a + .5, clock(f.to) ?? a + 1)), at = $('div', days[names.indexOf(f.day)]), e = document.createElement('button');
  e.innerHTML = '<b></b><span class=""num""></span>' + (f.text ? '<span></span>' : '');
  $('b', e).textContent = f.name;
  $('.num', e).textContent = written(a) + '\u2013' + written(b);
  if (f.text) e.lastElementChild.textContent = f.text;
  if (b - a < 1.25) e.className = 'short';
  e.style.setProperty('--at', a - ${from});
  e.style.setProperty('--long', b - a);
  at.append(e);
  lay(at);
  if (!calm) e.animate([{ opacity: 0, scale: .95 }, { opacity: 1, scale: 1 }], { duration: 220, easing: OUT });
  tell(${put('% added','f.name')}, () => { e.remove(); lay(at); });
});
grid.addEventListener('click', e => {
  if (!e.target.matches('.day > div')) return;
  const a = ${from} + Math.floor(e.offsetY / e.target.offsetHeight * ${n} * 2) / 2;
  ask({ day: names[days.indexOf(e.target.parentElement)], from: written(a), to: written(a + 1) });
});
main.addEventListener('click', e => {
  const b = e.target.closest('.day > div button');
  if (!b) return;
  one = b;
  $('h3', peek).textContent = $('b', b).textContent;
  $$('p', peek).forEach((p, k) => { p.textContent = $$('span', b)[k]?.textContent || ''; });
  openMenu(peek, b);
});
$('[data-gone]', peek).addEventListener('click', () => { const b = one, at = b.parentElement; peek.hidePopover(); drop(b, () => { b.remove(); lay(at); }); tell(${put('% deleted',""$('b', b).textContent"")}, () => { at.append(b); lay(at); }); });
`}; },
    chat(){ return {html:side()+`  <main class=""main thread"">
    ${top()}
    <ol>
${all.map((i,k)=>{ const me=(i.marks||[]).some(m=>/me|you|mine/i.test(m[1]))||/^(me|you)$/i.test(i.name); const same=k&&all[k-1].name===i.name; return `      <li${me?' class=""me""':''}>${me||same?'':`<b>${esc(i.name)}</b>`}<p>${esc(i.note)}</p><time>${esc(i.price)}</time></li>`; }).join('\n')}
    </ol>
    <form class=""say""><button type=""button"" class=""button bare"" aria-label=""@{Attach a file}"">${icon('plus')}</button><textarea rows=""1"" placeholder=""@{Write a message}"" enterkeyhint=""send"" aria-label=""@{Message}""></textarea><button class=""button"" aria-label=""@{Send}"">${icon('arrowup')}</button></form>
  </main>
`,css:`.thread { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; padding: 0; overflow: hidden; }
.thread .head { align-items: center; padding: var(--pad-top) var(--gut) 16px; }
.thread h1 { font-size: min(var(--h1), 54px); }
.thread ol { display: flex; flex-direction: column; gap: 4px; padding: 24px var(--gut) 32px; overflow: auto; }
.thread ol::before { content: """"; flex: 1; }
.thread li { display: grid; grid-template-columns: auto auto; justify-content: start; align-items: end; gap: 2px 12px; }
.thread li b { grid-column: 1 / -1; margin-top: 16px; font-size: 16px; font-weight: 600; }
.thread li p { max-width: 46ch; padding: 12px 16px; border-radius: calc(var(--r) + 8px); background: var(--fill); font-size: 16px; }
.thread time { color: var(--soft); font-size: 13.5px; line-height: 2.4; opacity: 0; transition: opacity .15s; }
.thread li:is(:hover, :last-child) time { opacity: 1; }
.thread .me { justify-content: end; margin-block: 8px; }
.thread .me p { order: 2; background: var(--press); color: var(--on-press); }
.say { display: flex; align-items: end; gap: 8px; margin: 0 var(--gut) 24px; padding: 8px; border-radius: calc(var(--r) + 8px); background: var(--field); }
.say textarea { flex: 1; min-height: 40px; max-height: 180px; padding: 12px 4px; border: 0; outline: 0; background: none; font-size: 16px; line-height: 24px; resize: none; field-sizing: content; }
.say .button:last-child { width: 46px; min-height: 46px; padding: 0; }
@media (max-width: 760px) { .thread .head { padding: 24px 16px 12px; } .thread ol { padding: 12px 16px; } .say { margin: 0 12px 12px; } }
@media (hover: hover) { .thread li:hover time { opacity: 1; } }
`,js:`keep($('ol', main));
const say = $('.say', main), words = $('textarea', say), thread = $('ol', main);
const end = () => { thread.scrollTop = thread.scrollHeight; };
end();
addEventListener('hashchange', end);
words.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); say.requestSubmit(); } });
say.addEventListener('submit', e => {
  e.preventDefault();
  const text = words.value.trim();
  if (!text) return;
  const li = document.createElement('li'), p = document.createElement('p'), time = document.createElement('time');
  li.className = 'me';
  p.textContent = text;
  time.textContent = hour();
  li.append(p, time);
  thread.append(li);
  if (!calm) li.animate([{ opacity: 0, scale: .95, translate: '0 14px' }, { opacity: 1, scale: 1, translate: '0 0' }], { duration: 220, easing: OUT });
  words.value = '';
  thread.scrollTo({ top: thread.scrollHeight, behavior: 'smooth' });
});
const pick = document.createElement('input');
pick.type = 'file';
$('[type=button]', say).addEventListener('click', () => pick.click());
pick.addEventListener('change', () => { const was = words.value; if (!pick.files.length) return; words.value = pick.files[0].name; say.requestSubmit(); words.value = was; pick.value = ''; });
`}; },
    focus(){ const [num,unit]=(()=>{ const m=/^(\S+)\s+(.+)$/.exec(first.price||''); return m?[m[1],m[2]]:[first.price||first.name,'']; })(), rest=all.slice(1);
      return {bare:true,html:`  <main class=""stage"">
    <header><span class=""brand"">${esc(spec.name)}</span>${(spec.links||[]).length>1?`<nav>${links.slice(0,3).map((l,k)=>`<a href=""#""${k?'':' aria-current=""page""'}>${esc(l)}</a>`).join('')}</nav>`:''}${plus}</header>
    <section class=""first"">
      <h1>${esc(first.name)}</h1>
      <p class=""big""><b class=""huge num"">${esc(num)}</b>${unit?`<span>${esc(unit)}</span>`:''}</p>
      <p class=""when""><span>${esc(first.note)}</span><button class=""button bare"" aria-label=""@{Remove} ${esc(first.name)}"">${icon('cross')}</button></p>
    </section>
${rest.length||plus?`    <ul class=""next"">
${rest.map(i=>{ const m=/^(\S+)\s+(.+)$/.exec(i.price||''); return `      <li tabindex=""0""><b class=""huge num"">${esc(m?m[1]:i.price)}</b>${m?`<span class=""unit"">${esc(m[2])}</span>`:''}<strong>${esc(i.name)}</strong><span class=""soft"">${esc(i.note)}</span><button class=""button bare"" aria-label=""@{Remove} ${esc(i.name)}"">${icon('cross')}</button></li>`; }).join('\n')}
    </ul>
`:''}${ask([[tr('Name'),'name'],[tr(/\d/.test(first.price||'')?'How many':'Value'),'value',first.price||''],[tr('Note'),'text']])}  </main>
`,css:`.stage { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; gap: 24px; min-height: 100dvh; padding: 24px var(--gut) 32px; }
.stage header { display: flex; align-items: center; gap: 24px; }
.stage .brand { margin-right: auto; padding: 0; }
.stage nav { display: flex; }
.stage nav a { padding: 8px 12px; border-radius: var(--r); color: var(--soft); }
.stage nav [aria-current] { color: var(--ink); }
.first { align-self: end; }
.first h1 { max-width: 16em; font-size: clamp(24px, 3.8vw, 54px); }
.first .big { display: flex; align-items: baseline; gap: .07em; margin: 28px 0 24px -.02em; font-size: min(${Math.min(410,fit(num+' ',1250,410)).toFixed(0)}px, ${(Math.min(410,fit(num+' ',1250,410))/14.4).toFixed(1)}vw, 50vh); line-height: 1.1; }
.first .huge { font-size: 1em; line-height: 1.1; }
.first .big span { font: var(--head); font-stretch: var(--stretch, 100%); font-size: .22em; letter-spacing: var(--track); }
.when { display: flex; align-items: center; justify-content: space-between; gap: 16px; }
.next { display: grid; }
.next li { display: grid; grid-template-columns: 2.6em 4.5em minmax(0, 1fr) minmax(0, 1fr) 40px; align-items: center; gap: 0 16px; min-height: 66px; border-top: 1px solid var(--line); }
.next .huge { font-size: 36px; }
.next li:not(:has(.unit)) { grid-template-columns: minmax(3em, auto) minmax(0, 1fr) minmax(0, 1fr) 40px; }
.next .unit { color: var(--soft); }
.next strong { font-weight: 600; font-size: 16px; }
.next .bare { opacity: 0; }
.next li:is(:hover, :focus-within) .bare { opacity: 1; }
@media (hover: none) { .next .bare { opacity: 1; } }
@media (max-width: 760px) { .stage nav { display: none; } .next li, .next li:not(:has(.unit)) { grid-template-columns: 2.4em auto minmax(0, 1fr) 40px; padding-block: 8px; } .next .unit { display: none; } .next li > .soft { grid-area: 2 / 2 / 3 / 4; } .next strong { grid-column: 2 / 4; } .next .bare { grid-area: 1 / 4 / 3 / 5; } }
`,js:`keep($('.first'));
keep($('.next'));
const first = $('.first'), next = $('.next');
const put = (at, from) => { const a = first.querySelector(at), b = next.querySelector('li ' + from); if (a) a.textContent = b ? b.textContent : ''; };
next?.addEventListener('click', e => {
  const row = e.target.closest('.bare')?.closest('li'), after = row?.nextElementSibling;
  if (!row) return;
  drop(row, () => flip([...next.children], () => row.remove()));
  tell(${put('% removed',""$('strong', row).textContent"")}, () => flip([...next.children], () => next.insertBefore(row, after)));
});
first.querySelector('.when .bare').addEventListener('click', () => {
  const was = $$('h1, .big .num, .big span, .when span', first).map(e => [e, e.textContent]), up = next?.firstElementChild;
  if (up) { put('h1', 'strong'); put('.big .num', '.num'); put('.big span', '.unit'); put('.when span', '.soft'); up.remove(); }
  else first.hidden = true;
  tell(${put('% removed','was[0][1]')}, () => { first.hidden = false; was.forEach(([e, t]) => { e.textContent = t; }); if (up) next.prepend(up); });
});
asks($('.stage'), f => {
  const li = document.createElement('li'), part = /^(\\S+)\\s+(.+)$/.exec(f.value.trim()) || [0, f.value, ''];
  li.tabIndex = 0;
  li.innerHTML = '<b class=""huge num""></b><span class=""unit""></span><strong></strong><span class=""soft""></span><button class=""button bare"">${icon('cross')}</button>';
  ['.num', '.unit', 'strong', '.soft'].forEach((s, k) => { $(s, li).textContent = [part[1], part[2], f.name, f.text][k]; });
  $('button', li).setAttribute('aria-label', '@{Remove} ' + f.name);
  flip([...next.children], () => next.append(li));
  if (!calm) li.animate([{ opacity: 0 }, { opacity: 1 }], 260);
  tell(${put('% added','f.name')}, () => flip([...next.children], () => li.remove()));
});
`}; },
    steps(){ const gs=groups.slice(0,8); return {bare:true,html:`  <form class=""steps"" novalidate>
    <header><button type=""button"" class=""button bare back"" aria-label=""@{Back}"">${icon('back')}</button><span class=""brand"">${esc(spec.name)}</span><progress max=""${gs.length}"" value=""1"" aria-label=""@{Progress}""></progress></header>
${gs.map((g,k)=>`    <fieldset${k?' hidden':''}>
      <legend>${esc(g.title)}</legend>
${g.items.map((i,j)=>/^\[.*\]$/.test(i.price||'')||g.items.length===1?`      <label class=""ask""><span>${esc(i.name)}</span><input name=""q${k+1}-${j+1}"" placeholder=""${esc((i.price||'').replace(/[[\]]/g,''))}""></label>`:`      <label class=""choice""><input type=""radio"" name=""q${k+1}"" value=""${esc(i.name)}""><span><b>${esc(i.name)}</b>${i.note?`<small>${esc(i.note)}</small>`:''}</span><span class=""num"">${esc(i.price)}</span></label>`).join('\n')}
    </fieldset>`).join('\n')}
    <section class=""done"" hidden><h1>${esc(spec.headline)}</h1><dl></dl></section>
    <footer><p class=""soft"">${esc(spec.line||'')}</p><button class=""button"" disabled>${esc(gs.length>1?tr('Continue'):act)}</button></footer>
  </form>
`,css:`.steps { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; min-height: 100dvh; width: min(100%, 940px); margin-inline: auto; padding: 24px 24px 32px; }
.steps header { display: flex; align-items: center; gap: 12px; min-height: 46px; }
.steps .brand { padding: 0; }
.steps .back { display: none; margin-left: -12px; }
.steps.moved .back { display: inline-flex; }
progress { width: 120px; margin-left: auto; height: 4px; border: 0; border-radius: 9px; background: var(--fill-more); overflow: hidden; appearance: none; }
progress::-webkit-progress-bar { background: var(--fill-more); }
progress::-webkit-progress-value { background: var(--press); transition: width .4s var(--out); }
progress::-moz-progress-bar { background: var(--press); }
.steps fieldset { align-self: center; min-width: 0; padding: 24px 0 48px; border: 0; }
.steps legend, .done h1 { max-width: 14em; padding: 0; margin-bottom: 32px; font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); font-size: clamp(54px, 5.6vw, 81px); margin-left: -.03em; text-wrap: balance; }
.choice { display: flex; align-items: center; gap: 16px; min-height: 78px; padding: 16px 24px; border-radius: calc(var(--r) + 6px); cursor: pointer; transition: background-color .15s, color .15s; }
.choice + .choice { margin-top: 8px; }
.choice { background: var(--fill); }
.choice > span:nth-child(2) { flex: 1; }
.choice b { display: block; font-size: 24px; font-weight: 600; }
.choice small { color: var(--soft); font-size: 16px; }
.choice input { position: absolute; opacity: 0; }
.choice:has(:checked) { background: var(--press); color: var(--on-press); }
.choice:has(:checked) small { color: color-mix(in srgb, currentColor var(--dim), transparent); }
.choice:has(:focus-visible) { outline: 2px solid var(--ink); outline-offset: 2px; }
.ask { display: grid; gap: 8px; margin-top: 24px; }
.ask span { font-weight: 500; }
.ask input { width: 100%; padding: 8px 0 12px; border: 0; border-bottom: 2px solid var(--line); border-radius: 0; background: none; font-size: 24px; outline: 0; transition: border-color .15s; }
.ask input:focus { border-color: var(--press); }
@property --hole { syntax: '<length>'; inherits: false; initial-value: 0px; }
.done { align-self: center; border-radius: calc(var(--r) + 14px); }
.done h1 svg { display: inline-block; vertical-align: -.05em; width: .68em; height: .68em; margin-left: .2em; fill: none; stroke: currentColor; stroke-width: 2.4; stroke-linecap: round; stroke-linejoin: round; stroke-dasharray: 1; }
.over .done { width: min(100%, 620px); padding: 40px 44px 24px; background: var(--press); color: var(--on-press); mask: radial-gradient(circle var(--hole) at 0 var(--cut), #0000 97%, #000), radial-gradient(circle var(--hole) at 100% var(--cut), #0000 97%, #000); mask-composite: intersect; --hole: 13px; animation: print .75s var(--out) both, punch .3s .5s var(--out) both; }
.over .done h1 { font-size: clamp(40px, 5vw, 64px); }
.over .done h1 svg { animation: drawn .5s .35s var(--out) both; }
.over .done dl > div { border-color: color-mix(in srgb, currentColor 28%, transparent); }
.over .done dl > div:first-child { border-top: 2px dashed color-mix(in srgb, currentColor 55%, transparent); padding-top: 24px; }
.over .done dt { color: color-mix(in srgb, currentColor 78%, transparent); }
@keyframes print { from { opacity: 0; translate: 0 70px; rotate: -2.5deg; scale: .96; } }
@keyframes punch { from { --hole: 0px; } }
.done dl > div { display: flex; justify-content: space-between; gap: 24px; padding: 16px 0; border-top: 1px solid var(--line); font-size: 16px; }
.done dt { color: var(--soft); }
.done dd { font-weight: 600; text-align: right; }
.steps footer { display: flex; align-items: center; justify-content: space-between; gap: 24px; }
.steps.over footer { visibility: hidden; }
.steps footer .button { min-width: 150px; font-size: 16px; }
@media (hover: hover) { .choice:not(:has(:checked)):hover { background: var(--fill-more); } }
`,js:`const form = $('.steps'), steps = [...form.querySelectorAll('fieldset')], next = form.querySelector('footer .button'), bar = form.querySelector('progress'), done = form.querySelector('.done');
let at = 0;
const filled = () => { const s = steps[at], text = [...s.querySelectorAll('.ask input')]; return text.length ? text.every(i => i.value.trim()) : Boolean(s.querySelector(':checked')); };
const go = to => {
  const way = to >= at ? 1 : -1;
  at = to;
  steps.forEach((s, k) => { s.hidden = k !== at; });
  if (!calm && steps[at]) steps[at].animate([{ opacity: 0, translate: way * 40 + 'px 0' }, { opacity: 1, translate: '0 0' }], { duration: 300, easing: OUT });
  done.hidden = at < steps.length;
  form.classList.toggle('moved', at > 0);
  bar.value = Math.min(at + 1, steps.length);
  if (at === steps.length) {
    done.querySelector('dl').replaceChildren(...steps.map(s => {
      const row = document.createElement('div'), dt = document.createElement('dt'), dd = document.createElement('dd');
      dt.textContent = s.querySelector('legend').textContent;
      dd.textContent = s.querySelector(':checked')?.value || [...s.querySelectorAll('.ask input')].map(i => i.value).join(', ');
      row.append(dt, dd);
      return row;
    }));
    next.textContent = ${JSON.stringify(act)};
    next.disabled = false;
    return;
  }
  next.textContent = '@{Continue}';
  next.disabled = !filled();
  (steps[at].querySelector(':checked') || steps[at].querySelector('input')).focus({ preventScroll: true });
};
form.addEventListener('input', () => { next.disabled = !filled(); });
form.addEventListener('submit', e => {
  e.preventDefault();
  if (at < steps.length) return go(at + 1);
  form.classList.remove('moved');
  form.classList.add('over');
  done.querySelector('h1').textContent = ${JSON.stringify(spec.done||tr('Done'))};
  done.querySelector('h1').insertAdjacentHTML('beforeend', '<svg viewBox=""0 0 24 24"" aria-hidden=""true""><path pathLength=""1"" d=""m4 12.5 5 5L20 6.5""/></svg>');
  done.style.setProperty('--cut', done.querySelector('dl').offsetTop + 'px');
});
form.querySelector('.back').addEventListener('click', () => go(Math.max(0, at - 1)));
`}; },
    editor(){ const tools=['cursor','pencil','design','image','talk']; return {bare:true,html:`  <div class=""editor"">
    <main class=""canvas""><div class=""page""><p class=""huge"">${esc(spec.headline)}</p></div></main>
    <header class=""panel""><a class=""button bare"" href=""#"" aria-label=""@{Back}"">${icon('back')}</a><b>${esc(spec.name)}</b><span class=""soft"">@{Saved}</span></header>
    <div class=""top panel""><button class=""button bare"" aria-label=""@{Undo}"">${icon('undo')}</button><button class=""button bare"" aria-label=""@{Redo}"">${icon('redo')}</button><button class=""button"">${esc(act)}</button></div>
    <div class=""tools panel"" role=""toolbar"" aria-label=""@{Tools}"">${tools.map((n,k)=>`<button class=""button bare"" aria-pressed=""${!k}"" aria-label=""${tr(['Select','Draw','Shape','Picture','Text'][k])}"">${icon(n)}</button>`).join('')}</div>
    <aside class=""props panel"">
${groups.map(g=>`      <section><h2>${esc(g.title)}</h2>
${g.items.map(i=>/%$/.test(i.price||'')?`        <label class=""slide""><span>${esc(i.name)}</span><output class=""num"">${esc(i.price)}</output><input type=""range"" value=""${parseInt(i.price,10)||0}""></label>`:/^#[0-9a-f]{6}$/i.test(i.price||'')?`        <label class=""prop""><span>${esc(i.name)}</span><input type=""color"" value=""${esc(i.price)}""></label>`:`        <label class=""prop""><span>${esc(i.name)}</span><input class=""num"" value=""${esc(i.price)}""></label>`).join('\n')}
      </section>`).join('\n')}
    </aside>
    <div class=""zoom panel""><button class=""button bare"" aria-label=""@{Smaller}"">${icon('minus')}</button><span class=""num"">100 %</span><button class=""button bare"" aria-label=""@{Larger}"">${icon('plus')}</button></div>
  </div>
`,css:`.editor { position: relative; height: 100dvh; overflow: hidden; font-size: 16px; }
.editor .button { min-height: 44px; }
.canvas { position: absolute; inset: 0; display: grid; place-items: safe center; padding: 96px 320px 80px 96px; overflow: auto; }
.page { container-type: inline-size; display: grid; align-items: end; width: calc(min(100vw - 416px, 1000px, (100dvh - 176px) * 4 / 3) * var(--zoom, 1)); aspect-ratio: 4 / 3; padding: 6%; border-radius: 3px; background: var(--paper); color: var(--paper-ink); box-shadow: var(--float); transition: width .24s var(--out); }
.page .huge { font-size: 9cqw; line-height: 1; }
.editor > :is(header, .top, .tools, .zoom, aside) { position: absolute; display: flex; align-items: center; gap: 2px; padding: 4px; border-radius: calc(var(--r) + 5px); background: var(--raised); color: var(--raised-ink); box-shadow: var(--float); }
.editor > header { top: 14px; left: 14px; padding-right: 16px; }
.editor > header .soft { margin-left: 12px; font-size: 13.5px; }
.editor > .top { top: 14px; right: 14px; }
.editor > .top .button:last-child { margin-left: 8px; }
.editor > .tools { left: 14px; top: 50%; flex-direction: column; translate: 0 -50%; }
.tools [aria-pressed=true] { background: var(--press); color: var(--on-press); }
.editor > .zoom { left: 50%; bottom: 14px; translate: -50% 0; }
.zoom > span { justify-content: center; min-width: 58px; text-align: center; }
.editor > .props { top: 78px; right: 14px; bottom: 14px; display: block; width: 272px; padding: 16px; overflow: auto; }
aside section + section { margin-top: 24px; padding-top: 24px; border-top: 1px solid var(--line); }
aside h2 { margin-bottom: 8px; font: inherit; font-weight: 600; letter-spacing: 0; }
.prop { display: grid; grid-template-columns: minmax(0, 1fr) 116px; align-items: center; min-height: 42px; color: var(--soft); }
.prop input:not([type=color]) { width: 100%; height: 34px; padding: 0 12px; border: 0; border-radius: calc(var(--r) - 2px); background: var(--fill); color: var(--ink); }
.prop input[type=color] { width: 100%; height: 34px; padding: 0; border: 0; border-radius: calc(var(--r) - 2px); background: none; overflow: hidden; }
.slide { display: grid; grid-template-columns: 1fr auto; gap: 4px; padding-block: 8px; color: var(--soft); }
.slide output { color: var(--ink); }
.slide input { grid-column: 1 / -1; }
@media (max-width: 760px) { .prop input:not([type=color]), .prop input[type=color] { height: 44px; } .canvas { padding: 64px 16px 180px; } .page { width: calc((100vw - 32px) * var(--zoom, 1)); } .editor > .top { top: 14px; } .editor > header .soft, .zoom, .top [aria-label] { display: none !important; } .editor > .tools { top: auto; left: 50%; bottom: 14px; flex-direction: row; translate: -50% 0; } .editor > .props { inset: auto 14px 76px; width: auto; max-height: 96px; } }
`,js:`$('.tools').addEventListener('click', e => {
  const tool = e.target.closest('button');
  if (tool) $$('.tools button').forEach(b => b.setAttribute('aria-pressed', String(b === tool)));
});
const page = $('.page'), zoom = $('.zoom span'), [undoes, redoes] = $$('.top .bare'), past = [], ahead = [];
let size = 100;
$('.zoom').addEventListener('click', e => {
  const b = e.target.closest('button');
  if (!b) return;
  size = Math.min(400, Math.max(25, size + (b === $('.zoom button') ? -25 : 25)));
  page.style.setProperty('--zoom', size / 100);
  roll(zoom, size + ' %');
});
roll(zoom, '100 %');
const same = () => { undoes.disabled = !past.length; redoes.disabled = !ahead.length; };
const shows = i => { if (i.type === 'range') i.previousElementSibling.textContent = i.value + ' %'; };
$$('.props input').forEach(i => {
  let was = i.value;
  i.addEventListener('input', () => shows(i));
  i.addEventListener('change', () => { past.push([i, was, i.value]); ahead.length = 0; was = i.value; same(); });
  i.addEventListener('back', () => { was = i.value; });
});
const go = (one, other, k) => { const c = one.pop(); if (!c) return; other.push(c); c[0].value = c[k]; shows(c[0]); c[0].dispatchEvent(new Event('back')); same(); };
undoes.addEventListener('click', () => go(past, ahead, 1));
redoes.addEventListener('click', () => go(ahead, past, 2));
addEventListener('keydown', e => { if (!(e.ctrlKey || e.metaKey) || e.target.matches('input, textarea')) return; if (e.key === 'z') { e.preventDefault(); e.shiftKey ? go(ahead, past, 2) : go(past, ahead, 1); } if (e.key === 'y') { e.preventDefault(); go(ahead, past, 2); } });
same();
`}; }
  };
  const PAL=[['midnight tangerine','#ff8f45','#0a1533'],['turquoise navy','#50e7d4','#053142'],['persimmon plum','#f2733f','#441c3b'],['mint emerald','#60dfb4','#0c3f31'],['black cherry','#f4737e','#3d0d13'],['cobalt','#9fe6ff','#122a96'],['pink wine','#ff93c9','#4a0d2f'],['sea chart','#ffd02e','#0b2f4f','#d4006f'],['signal yellow','#ffc400','#0a0a0b'],['signal green','#19c37d','#00382a']];
  const rgb=h=>[1,3,5].map(i=>parseInt(h.substr(i,2),16)), polar=h=>{ const l=t.lab(...rgb(h)); return {L:l[0],C:Math.hypot(l[1],l[2]),h:Math.atan2(l[2],l[1]),d:((Math.atan2(l[2],l[1])*180/Math.PI)%360+360)%360}; };
  const BLACK='#0a0a0b', WHITE='#ffffff', on=h=>ratio(lum(rgb(h)),1)>=4.3?WHITE:BLACK, dull=h=>{ const p=polar(h); return p.L>.85&&p.C<.06&&p.C>.004&&(p.d<115||p.d>345)||p.L>.15&&p.L<.62&&p.C>.011&&p.d>20&&p.d<110&&p.C<(p.d<35?.1:.12); }, grey=h=>polar(h).C<.03, warm=h=>{ const p=polar(h); return p.C>.07&&p.d>22&&p.d<112; };
  const strong=(h,against,want)=>{ const p=polar(h), dark=lum(rgb(against))<.2; let l=p.L; for(let i=0;i<90;i++){ const x=lch(l,p.C,p.h); if(ratio(lum(x),lum(rgb(against)))>=want) return hex(x); l+=dark?.006:-.006; if(l<.08||l>.99) break; } return dark?WHITE:BLACK; };
  const own=(()=>{ const c=(spec.colours||[]).map(x=>String(x).toLowerCase()).filter(x=>/^#[0-9a-f]{6}$/.test(x)&&(spec.free||!dull(x))); if(c.length<1) return null; const loud=c.filter(x=>!grey(x)).sort((a,b)=>polar(b).C-polar(a).C); if(!loud.length) return ['own','#ffc400',BLACK,BLACK]; const flat=[...loud].sort((a,b)=>polar(b).L-polar(a).L)[0], rest=loud.filter(x=>x!==flat), press=rest.find(x=>ratio(lum(rgb(x)),1)>=3)||(ratio(lum(rgb(flat)),1)>=4.3?flat:BLACK), deep=[...c].sort((a,b)=>polar(a).L-polar(b).L).find(x=>polar(x).L<.42&&x!==press)||(p=>hex(lch(.24,Math.min(.09,p.C),p.h)))(polar(rest[0]||flat)); return ['own',flat,deep,press]; })();
  const redish=h=>{ const p=polar(h), a=Math.abs(p.d-27); return p.C>.08&&Math.min(a,360-a)<24; };
  for(const p of PAL) if(!p[3]){ const d=polar(p[2]); p[3]=d.C<.03||redish(hex(lch(.44,Math.max(.13,d.C),d.h)))?BLACK:strong(hex(lch(.44,Math.max(.13,d.C),d.h)),WHITE,5.5); }
  const mix=(a,p,b)=>`color-mix(in srgb, ${a} ${p}%, ${b})`, mixed=(a,p,b)=>hex(rgb(a).map((v,i)=>v*p/100+rgb(b)[i]*(100-p)/100)), thin=(h,p)=>'#'+Math.round(p*2.55).toString(16).padStart(2,'0')+h.slice(1);
  const head=spec.headline, most=spec.loud?122:spec.watch||/^(signin|steps|focus)$/.test(spec.screen)?54:36, h1=step(head,820,most), h1s=spec.loud||most>36?step(head,340,54):Math.min(30,step(head,340,36)), R=[14,10,18,4][seed%4], faceOf=f=>`""${f.family}"", ${f.kind||'system-ui, sans-serif'}`;
  const TOP=`.app { grid-template: auto minmax(0, 1fr) / minmax(0, 1fr); }
  .side { align-items: center; height: 88px; padding: 0 calc(var(--gut) - 14px) 0 var(--gut); }
  .side .nav { display: flex; margin-left: auto; overflow: auto; scrollbar-width: none; }
  .nav .icon { display: none; }`, RAIL=`.side .brand { white-space: normal; overflow-wrap: anywhere; line-height: 1.15; }
  .app { grid-template: minmax(0, 1fr) / clamp(188px, 19vw, 248px) minmax(0, 1fr); }
  .side { flex-direction: column; gap: 34px; padding: 42px 16px 20px; background: var(--rail); color: var(--on-rail); }
  .side .brand { padding: 0 14px; }
  .side .nav a { min-height: 48px; }`;
  const kind=S[spec.screen]?spec.screen:'list', scr=S[kind](), OWN={list:'two',dashboard:'figures',table:'records',people:'records',board:'boarded',calendar:'week',settings:'set',chat:'thread',form:'fill',record:'record',plan:'plans',tool:'works',control:'control'}[kind], strips=/class=""strip/.test(scr.html), GOOD=d=>d?'#3ddc97':'#0a7d45', BAD=d=>d?'#ff7a6b':'#c21a1a', WARN=d=>d?'#ffc247':'#b26b00';
  const ALONE='.app { grid-template: minmax(0, 1fr) / minmax(0, 1fr); }';
  const look=(name,p,o)=>{ const nav=plain&&!spec.add?ALONE:o.nav||TOP; if(plain&&!spec.add) o={...o,rail:null};
    const [pn,flat,deep,press0]=p, dark=lum(rgb(o.ground))<.18, ink=dark?WHITE:BLACK, sheet=o.sheet||o.ground, on0=o.sheet?BLACK:ink, night=lum(rgb(sheet))<.18, coloured=!grey(o.ground)&&!o.sheet;
    const press=o.press||(night?(ratio(lum(rgb(flat)),lum(rgb(sheet)))>=3?flat:WHITE):coloured?BLACK:press0), hot=coloured&&!night&&warm(o.ground), softly=night?70:hot?100:coloured?76:66, own2=polar(o.ground), lift=d=>hex(lch(own2.L+d,Math.min(own2.C*(own2.L+d)/own2.L*1.04,own2.C+.025),own2.h)), raised=night?(grey(o.ground)?'#1d1d1f':lift(.065)):WHITE, tint=!coloured&&!(night&&!grey(o.ground))||hot?null:hex(night?lch(.8,clamp(own2.C*2.4,.1,.17),own2.h):lch(.42,clamp(own2.C*1.6,.08,.14),own2.h)), well=night?(grey(o.ground)?raised:hex(lch(own2.L*.62,own2.C*.62,own2.h))):'#0c0c0d', part=tint?(night?[13,23]:[12,20]):[night?10:coloured?9:6,night?18:coloured?16:11], flatHere=coloured||night&&press===flat&&!o.keep?(night?raised:WHITE):flat, card=night?raised:coloured?WHITE:o.rail||o.css&&!DOOR?'#f0f0f1':flat;
    const vars=`:root {
  color-scheme: ${night?'dark':'light'};
  --ground: ${o.ground}; --veil: rgb(0 0 0 / ${night?'.6':'.4'});${o.sheet?` --sheet: ${o.sheet};`:''} --raised: ${raised}; --raised-ink: ${night?WHITE:BLACK}; --field: ${night?raised:coloured?WHITE:'#f0f0f1'}; --card: ${card}; --card-ink: ${on(card)}; --ink: ${ink}; --press: ${press}; --on-press: ${on(press)}; --press-ink: ${strong(press,sheet,3)};
  --flat: ${flatHere}; --on-flat: ${on(flatHere)}; --chosen: ${ink}; --on-chosen: ${dark?BLACK:WHITE}; --rail: ${o.rail||'transparent'}; --on-rail: ${o.rail?on(o.rail):ink};
  --soft: ${mix('var(--ink)',softly,'var(--ground)')}; --faint: ${mix('var(--ink)',hot?78:45,'var(--ground)')}; --dim: ${warm(flat)?100:76}%; --line: ${mix('var(--ink)',night?18:coloured?22:14,'transparent')}; --fill: ${hot?mix('#fff',30,'transparent'):mix(tint||'var(--ink)',part[0],'transparent')}; --fill-more: ${hot?mix('#fff',46,'transparent'):mix(tint||'var(--ink)',part[1],'transparent')}; --well: ${well};${night&&tint?` --glaze: ${tint};`:''} --hover: color-mix(in srgb, currentColor 9%, transparent); --off: ${night?'#5a5a5e':coloured?mixed(BLACK,42,o.ground):'#b9bcc1'};
  --good: ${GOOD(night)}; --warn: ${WARN(night)}; --bad: ${BAD(night)}; --on-bad: ${night?BLACK:WHITE}; --gone: ${redish(press)?'var(--ink)':'var(--bad)'}; --paper: #ffffff; --paper-ink: ${BLACK};
  --r: ${R}px; --gut: 48px; --pad-top: ${plain?48:nav===RAIL?46:30}px; --pad: var(--pad-top) var(--gut) 60px; --h1: ${h1.toFixed(0)}px;${spec.loud?' --base: flex-end;':''}
  --float: ${night?`0 0 0 1px rgb(255 255 255 / .1), inset 0 1px 0 rgb(255 255 255 / .1), 0 18px 44px -10px rgb(0 0 0 / .7)`:`0 0 0 1px ${thin2(deep,8)}, 0 2px 5px ${thin2(deep,9)}, 0 18px 40px -12px ${thin2(deep,36)}`};
  --text: ${T.weight} 1em/1.4 ${faceOf(T)}; --head: ${H.weight} 1em/1 ${faceOf(H)}; --up: ${lie[0].toFixed(3)}; --down: ${lie[1].toFixed(3)}; --track: ${H.track&&H.track!==-.02?H.track:track}em;${H.stretch?` --stretch: ${H.stretch};`:''}
  --out: cubic-bezier(.22, 1, .36, 1);
}
@media (min-width: 761px) {
  ${nav}${o.css&&DOOR?'\n  '+o.css:''}
}${o.css&&!DOOR?`
@media (min-width: 1101px) {
  ${o.css}
}`:''}
@media (max-width: 1100px) { :root { --gut: 32px; --h1: ${Math.min(h1,81).toFixed(0)}px; } }
@media (max-width: 760px) { :root { --h1: ${h1s.toFixed(0)}px; --pad-top: 26px; --gut: 18px; } }`;
    const strip=o.css&&!DOOR?p[1]:night?raised:coloured?WHITE:flat, thinner=(c,n)=>thin(c,n), tones={Ground:o.ground,Raised:raised,RaisedInk:night?WHITE:BLACK,Field:night?raised:coloured?WHITE:'#f0f0f1',Ink:ink,OnInk:dark?BLACK:WHITE,Soft:mixed(ink,softly,o.ground),Faint:mixed(ink,hot?78:45,o.ground),Dim:warm(flat)?1:.76,Line:thinner(ink,night?18:coloured?22:14),Fill:hot?thinner(WHITE,30):thinner(tint||ink,part[0]),FillMore:hot?thinner(WHITE,46):thinner(tint||ink,part[1]),Flat:flatHere,OnFlat:on(flatHere),Press:press,OnPress:on(press),Accent:press,OnAccent:on(press),Side:o.rail||o.ground,SideInk:o.rail?on(o.rail):ink,Strip:strip,StripInk:on(strip),StripLine:thinner(on(strip),24),Off:night?'#5a5a5e':coloured?mixed(BLACK,42,o.ground):'#b9bcc1',Wash:thinner(dark?BLACK:WHITE,22),Good:GOOD(night),Warn:WARN(night),Bad:BAD(night),OnBad:night?BLACK:WHITE};
    const full=name+', '+pn;
    return {family:name,name:full,kind,score:0,vars,dark:night,tones,r:R,gutter:o.sheet?16:0,css:scr.css,js:scr.js,id,entry:here<0?entry(head,links.length,false):'',nav:spec.bare?(a=>{ spec.add=false; const s=side(); spec.add=a; return s; })(spec.add):'',html:spec.add?scr.html:scr.bare?scr.html+END:`<div class=""app${plain?' plain':''}"">\n${scr.html}</div>\n${END}`}; };
  const thin2=(h,p)=>{ const c=rgb(h); return `rgb(${c.join(' ')} / ${(p/100).toFixed(2).replace(/^0/,'')})`; };
  const END=`<div class=""toast"" role=""status"" hidden><span></span><button>@{Undo}</button></div>\n<div id=""tip"" role=""tooltip""></div>\n`;
  const SW=kind==='tool'?'56vw':'clamp(210px, 21vw, 330px)';
  const STRIP=`.main:has(> .strip) { padding-right: calc(${SW} + 52px); }
  .side { padding-right: calc(${SW} + 34px); }
  .app .main > .strip { position: fixed; z-index: 2; inset: 0 0 0 auto; width: ${SW}; margin: 0; padding: 124px 32px 40px; background: var(--strip); color: var(--on-strip); overflow: auto; --ink: var(--on-strip); --soft: color-mix(in srgb, var(--on-strip) var(--dim), transparent); --line: color-mix(in srgb, var(--on-strip) 24%, transparent); }
  .app .main > .strip.pick { display: flex; flex-direction: column; justify-content: flex-start; gap: 2px; border-radius: 0; }
  .app .strip.pick button { flex: none; min-height: 56px; padding: 0; background: none; color: inherit; font: var(--head); font-stretch: var(--stretch, 100%); font-size: 36px; letter-spacing: -.03em; text-align: left; text-decoration: underline 3px transparent; text-underline-offset: .16em; transition: text-decoration-color .15s; }
  .app .strip.pick :is([aria-pressed=true], button:hover) { text-decoration-color: currentColor; }
  .app .main > .strip:is(.others, .facts) { display: grid; grid-template-columns: minmax(0, 1fr); align-content: start; gap: 32px; }
  .app .strip.others .huge { font-size: 54px; }
  .app .main > .result { display: grid; align-self: stretch; align-content: center; padding: 40px 60px; }
  .works { grid-template-columns: minmax(0, 1fr); }
  .app .bulk { left: calc(50% - 11vw); }`;
  const DOOR=kind==='signin'?`.door::before { content: """"; position: absolute; z-index: -1; inset: 0 0 0 auto; width: 31vw; background: var(--strip); }`:'';
  const LOOKS=[
    ['White',p=>look('White',p,{ground:WHITE,css:DOOR&&DOOR+`\n  :root { --strip: ${p[1]}; }`})],
    ['Colour at the side',p=>look('Colour at the side',p,{ground:WHITE,nav:RAIL,rail:p[1],css:DOOR&&DOOR.replace('0 0 0 auto','0 auto 0 0')+`\n  :root { --strip: ${p[1]}; }`})],
    ['Colour on the right',p=>look('Colour on the right',p,{ground:WHITE,css:DOOR?DOOR.replace('31vw','62vw')+`\n  :root { --strip: ${p[1]}; }`:STRIP+`\n  :root { --strip: ${p[1]}; --on-strip: ${on(p[1])}; }`})],
    ['Black',p=>look('Black',p,{ground:'#0b0b0c',keep:true})],
    ['Colour all over',p=>look('Colour all over',p,{ground:p[1]})],
    ['Deep',p=>look('Deep',p,{ground:p[2]})],
    ['Dark side',p=>look('Dark side',p,{ground:WHITE,nav:RAIL,rail:p[2]})]
  ];
  const split=(s,by)=>{ const l=['']; let d=0; for(const c of s){ if(c==='('||c==='[') d++; if(c===')'||c===']') d--; if(c===by&&!d) l.push(''); else l[l.length-1]+=c; } return l.map(x=>x.trim()).filter(Boolean); };
  const inside=css=>{ let r='',i=0; while(i<css.length){ const o=css.indexOf('{',i); if(o<0){ r+=css.slice(i); break; } let d=1,k=o+1; while(d&&k<css.length){ if(css[k]==='{') d++; if(css[k]==='}') d--; k++; } const lead=/^\s*/.exec(css.slice(i,o))[0], sel=css.slice(i,o).trim(), body=css.slice(o+1,k-1); r+=lead+(sel[0]==='@'?sel+' {'+(/^@(media|supports)/.test(sel)?inside(body):body)+'}':split(sel,',').map(s=>new RegExp('^\\.'+OWN+'\\b').test(s)?s:'.'+OWN+' '+s).join(', ')+' {'+body+'}'); i=k; } return r; };
  if(OWN){
    scr.css=inside(scr.css);
    scr.html=scr.html.replace(/<main class=""/,`<main id=""${id}""${spec.add?' hidden':''} class=""`);
    if(scr.js) scr.js=`{\n  const main = document.getElementById('${id}');\n${scr.js.trimEnd().split('\n').map(l=>l?'  '+l:l).join('\n')}\n}\n`;
    if(!spec.add) scr.js=MOVE+`const screens = $$('.app > main'), entries = $$('.nav a');
const turn = () => {
  const open = screens.find(s => '#' + s.id === location.hash) || screens[0];
  screens.forEach(s => { s.hidden = s !== open; });
  entries.forEach(a => { if (a.hash === '#' + open.id) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current'); });
  enter(open);
};
addEventListener('hashchange', () => (document.startViewTransition && !calm ? document.startViewTransition(turn) : turn()));
turn();
`+scr.js;
  } else scr.js=MOVE+scr.js+'enter(document.body);\n';
  const done=l=>{ if(spec.program){ const pair=own||PAL[(seed+1)%PAL.length], hue=s=>own||PAL.find(p=>s.name.endsWith(', '+p[0]))||pair, at={spec,groups,kind,links,guess,WORDS,STATES,person,grid,tone,cap,wide,watch,grouped,dayOf,tr,english,fresh,usual,lives,low}; for(const s of l) Object.assign(s,program(at,s,/all over|Deep/.test(s.family)?null:{...LOOKS[s.dark?1:3][1](hue(s)),family:s.family})); } return l; };
  const give=l=>{ const all=done(l); for(const s of all) for(const k of ['html','js','nav','entry','code','look','part']) if(s[k]) s[k]=told(s[k]); return {about:{colours:{accent:l[0].tones.Accent,onAccent:l[0].tones.OnAccent},screen:kind},list:all}; };
  if(spec.skin){ const k=LOOKS.find(l=>spec.skin.startsWith(l[0]+',')), p=PAL.find(x=>spec.skin.endsWith(', '+x[0]))||(/, own$/.test(spec.skin)?own:null); if(k&&p) return give([k[1](p)]); }
  const daily=/^(table|people|list|board|calendar|settings|form|record|plan|chat)$/.test(kind), order=scr.bare&&kind!=='signin'?[4,5,0,3,4,5]:plain?(strips?[2,4,5,0,3,4]:[4,5,0,3,4,5]):kind==='signin'?[2,1,4,5,0,3]:strips?(daily?[2,1,0,6,3,5]:[2,4,1,5,3,0]):[1,0,6,5,3,1], shift=seed%PAL.length;
  const list=order.map((n,k)=>{ if(own) return LOOKS[n][1](own); let j=(shift+k*3)%PAL.length; if(n===5) while(grey(PAL[j][2])) j=(j+1)%PAL.length; if(n===4) while(lum(rgb(PAL[j][1]))<.25) j=(j+1)%PAL.length; return LOOKS[n][1](PAL[j]); }).filter((l,k,all)=>all.findIndex(x=>x.name===l.name)===k);
  const measure=i=>{ const v=(i.price||'').trim(), n=(i.note||'').trim(), date=/\b(19|20)\d\d\b|\d{1,2}[.\/]\d{1,2}|\d{1,2}:\d\d/; if(/^\d[\d\s.,]*\s+\p{L}[\p{L}\s]*$/u.test(v)&&!date.test(v)&&v.length<16) return i; const m=/^(?:\p{L}+\s+)?(\d+)\s+(\p{L}+)$/u.exec(n.split(/[,;]/)[0]); return m&&!date.test(m[0])?{...i,price:m[1]+' '+m[2],note:[v,n.split(/[,;]\s*/).slice(1).join(', ')].filter(Boolean).join(', ')}:null; };
  if(kind==='list'&&links.length<2&&!spec.add&&!spec.only&&!spec.skin){ const big=all.map(measure).filter(Boolean); if(big.length>1&&big.length>=all.length*.6){ const o=await interfaces({...spec,screen:'focus',groups:[{title:'',items:big}],only:true,seed:seed+3}); return give([...list.slice(0,3)]).list.length?{...give(list.slice(0,3)),list:[...done(list.slice(0,3)),...o.list.slice(0,3)]}:o; } }
  return give(list);
}";

        public const string Programs = @"const STYLES=`<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <CubicEase x:Key='Out' EasingMode='EaseOut'/>
  <Style x:Key='Ring'><Setter Property='Control.Template'><Setter.Value><ControlTemplate><Border BorderBrush='{DynamicResource Ink}' BorderThickness='2' CornerRadius='@R3' Margin='-3'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Icon' TargetType='Path'><Setter Property='Width' Value='18'/><Setter Property='Height' Value='18'/><Setter Property='Stroke' Value='{Binding (TextElement.Foreground), RelativeSource={RelativeSource Self}}'/><Setter Property='StrokeThickness' Value='1.4'/><Setter Property='StrokeStartLineCap' Value='Round'/><Setter Property='StrokeEndLineCap' Value='Round'/><Setter Property='StrokeLineJoin' Value='Round'/></Style>
  <Style x:Key='Title' TargetType='TextBlock'><Setter Property='FontFamily' Value='{DynamicResource HeadFont}'/><Setter Property='FontWeight' Value='@HW'/><Setter Property='FontSize' Value='24'/><Setter Property='TextTrimming' Value='CharacterEllipsis'/></Style>
  <Style x:Key='Small' TargetType='TextBlock'><Setter Property='Foreground' Value='{DynamicResource Soft}'/><Setter Property='FontSize' Value='13.5'/><Setter Property='TextTrimming' Value='CharacterEllipsis'/></Style>
  <Style TargetType='ButtonBase'><Setter Property='Cursor' Value='Hand'/></Style>
  <Style TargetType='Button'>
    <Setter Property='Background' Value='{DynamicResource Press}'/><Setter Property='Foreground' Value='{DynamicResource OnPress}'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Padding' Value='20,0,20,2'/><Setter Property='MinHeight' Value='46'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Grid x:Name='All' RenderTransformOrigin='.5,.5'><Grid.RenderTransform><ScaleTransform x:Name='Size'/></Grid.RenderTransform>
        <Border Background='{TemplateBinding Background}' CornerRadius='@R'/><Border x:Name='Wash' Background='{TemplateBinding Foreground}' CornerRadius='@R' Opacity='0'/>
        <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='True'/></Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Wash' Property='Opacity' Value='.1'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Size' Storyboard.TargetProperty='ScaleX' To='.97' Duration='0:0:.15'/><DoubleAnimation Storyboard.TargetName='Size' Storyboard.TargetProperty='ScaleY' To='.97' Duration='0:0:.15'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Size' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:.15'/><DoubleAnimation Storyboard.TargetName='Size' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:.15'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='All' Property='Opacity' Value='.4'/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Quiet' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'><Setter Property='Background' Value='{DynamicResource Fill}'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/></Style>
  <Style x:Key='Bare' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'><Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Padding' Value='0'/><Setter Property='MinWidth' Value='44'/><Setter Property='AutomationProperties.Name' Value='{Binding ToolTip, RelativeSource={RelativeSource Self}}'/></Style>
  <Style x:Key='Danger' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'><Setter Property='Background' Value='{DynamicResource Bad}'/><Setter Property='Foreground' Value='{DynamicResource OnBad}'/></Style>
  <Style x:Key='Head' TargetType='Button'><Setter Property='Foreground' Value='{DynamicResource Soft}'/><Setter Property='FontSize' Value='13.5'/><Setter Property='FontWeight' Value='Normal'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border Background='Transparent' Padding='0,12'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border></ControlTemplate></Setter.Value></Setter><Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='{DynamicResource Ink}'/></Trigger><Trigger Property='Tag' Value='on'><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='FontWeight' Value='Bold'/></Trigger></Style.Triggers></Style>
  <Style x:Key='Caption' TargetType='Button'><Setter Property='AutomationProperties.Name' Value='{Binding ToolTip, RelativeSource={RelativeSource Self}}'/><Setter Property='Width' Value='46'/><Setter Property='Height' Value='32'/><Setter Property='VerticalAlignment' Value='Top'/><Setter Property='Focusable' Value='False'/><Setter Property='WindowChrome.IsHitTestVisibleInChrome' Value='True'/><Setter Property='Foreground' Value='{DynamicResource CaptionInk}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid><Border x:Name='Wash' Background='{TemplateBinding Foreground}' Opacity='0'/><Path x:Name='Sign' Data='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' Stroke='{TemplateBinding Foreground}' StrokeThickness='1' HorizontalAlignment='Center' VerticalAlignment='Center' Width='12' Height='12'/><Border Background='Transparent'/></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Wash' Property='Opacity' Value='.12'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='TextBox'>
    <Setter Property='AutomationProperties.Name' Value='{Binding Tag, RelativeSource={RelativeSource Self}}'/>
    <Setter Property='Background' Value='{DynamicResource Field}'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='CaretBrush' Value='{DynamicResource Ink}'/><Setter Property='SelectionBrush' Value='{DynamicResource Press}'/><Setter Property='MinHeight' Value='46'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Grid><Border Background='{TemplateBinding Background}' CornerRadius='@R'/><Border x:Name='Edge' BorderBrush='{DynamicResource Ink}' BorderThickness='2' CornerRadius='@R' Opacity='0'/><DockPanel Margin='14,0,14,2'><Path x:Name='Glass' Style='{StaticResource Icon}' Data='@SEARCH' Margin='0,0,10,0' Opacity='.6' Visibility='Collapsed'/><Grid><TextBlock x:Name='Hint' Foreground='{DynamicResource Soft}' VerticalAlignment='Center' IsHitTestVisible='False' Visibility='Collapsed' Text='{TemplateBinding Tag}'/><ScrollViewer x:Name='PART_ContentHost' Margin='-2,0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Grid></DockPanel></Grid>
      <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='Hint' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Edge' Property='Opacity' Value='1'/></Trigger><Trigger Property='Tag' Value='@{Search}'><Setter TargetName='Glass' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><DockPanel Background='Transparent'>
      <Grid DockPanel.Dock='Right' Width='52' Height='30' VerticalAlignment='Center'><Border CornerRadius='15' Background='{DynamicResource Off}'/><Border x:Name='Track' CornerRadius='15' Background='{DynamicResource Press}' Opacity='0'/><Border x:Name='Knob' Width='22' Height='22' CornerRadius='11' HorizontalAlignment='Left' Margin='4,0' Background='White'><Border.RenderTransform><TranslateTransform x:Name='Slide'/></Border.RenderTransform></Border></Grid>
      <ContentPresenter VerticalAlignment='Center' Margin='0,0,16,0'/></DockPanel>
      <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Slide' Storyboard.TargetProperty='X' To='22' Duration='0:0:.24' EasingFunction='{StaticResource Out}'/><DoubleAnimation Storyboard.TargetName='Track' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:.2'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Slide' Storyboard.TargetProperty='X' To='0' Duration='0:0:.24' EasingFunction='{StaticResource Out}'/><DoubleAnimation Storyboard.TargetName='Track' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:.2'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='RadioButton'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FontWeight' Value='Medium'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'><Border x:Name='Face' Background='Transparent' CornerRadius='@R2' Padding='16,0,16,2' MinHeight='38'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Face' Property='Background' Value='{DynamicResource Ink}'/><Setter Property='Foreground' Value='{DynamicResource OnInk}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Word' TargetType='RadioButton'><Setter Property='Foreground' Value='{DynamicResource StripInk}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/><Setter Property='FontFamily' Value='{DynamicResource HeadFont}'/><Setter Property='FontWeight' Value='@HW'/><Setter Property='FontSize' Value='24'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'><Border Background='Transparent' Padding='0,4'><Grid HorizontalAlignment='Left'><ContentPresenter Margin='0,0,0,3'/><Border x:Name='Under' Height='3' VerticalAlignment='Bottom' Background='{TemplateBinding Foreground}' Opacity='0'/></Grid></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Under' Property='Opacity' Value='1'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='Under' Property='Opacity' Value='1'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Pick' TargetType='Border'><Setter Property='Background' Value='{DynamicResource Fill}'/><Setter Property='CornerRadius' Value='@R1'/><Setter Property='Padding' Value='4'/><Setter Property='HorizontalAlignment' Value='Left'/></Style>
  <Style TargetType='ListBox'><Style.Resources><Style TargetType='Button' BasedOn='{StaticResource Quiet}'><Setter Property='MinHeight' Value='36'/><Style.Triggers><DataTrigger Binding='{Binding Watched, FallbackValue=False}' Value='True'><Setter Property='Background' Value='{DynamicResource Press}'/><Setter Property='Foreground' Value='{DynamicResource OnPress}'/></DataTrigger></Style.Triggers></Style></Style.Resources><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='0'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/><Setter Property='VirtualizingPanel.ScrollUnit' Value='Pixel'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/></Style>
  <Style TargetType='ListBoxItem'>
    <Setter Property='Padding' Value='14,11'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Border x:Name='Row' Background='Transparent' CornerRadius='@R'><ContentPresenter Margin='{TemplateBinding Padding}'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource Fill}'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource Flat}'/><Setter Property='Foreground' Value='{DynamicResource OnFlat}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Ruled' TargetType='ListBoxItem' BasedOn='{StaticResource {x:Type ListBoxItem}}'><Setter Property='Padding' Value='0'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Grid><Border x:Name='Row' Background='Transparent' CornerRadius='@R'/><Border BorderBrush='{DynamicResource Line}' BorderThickness='0,1,0,0' Margin='12,0,0,0'><ContentPresenter Margin='{TemplateBinding Padding}'/></Border></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource Fill}'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource FillMore}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Entry' TargetType='ListBoxItem'><Setter Property='Foreground' Value='{DynamicResource SideInk}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/><Setter Property='WindowChrome.IsHitTestVisibleInChrome' Value='True'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Grid><Border x:Name='Row' Background='{DynamicResource SideInk}' CornerRadius='@R' Opacity='0'/><StackPanel Orientation='Horizontal' Margin='14,11'><Viewbox x:Name='Sign' Width='20' Height='20' Margin='0,0,12,0'><Canvas Width='24' Height='24'><Path x:Name='Line' Data='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}' Stroke='{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}' StrokeThickness='1.75' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/></Canvas></Viewbox><ContentPresenter VerticalAlignment='Center'/></StackPanel></Grid><ControlTemplate.Triggers><Trigger Property='Tag' Value='{x:Null}'><Setter TargetName='Sign' Property='Visibility' Value='Collapsed'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Row' Property='Opacity' Value='.09'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter Property='FontWeight' Value='Bold'/><Setter TargetName='Line' Property='StrokeThickness' Value='2.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Thumb' TargetType='Thumb'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Border x:Name='Bar' Background='{DynamicResource Ink}' Opacity='.25' CornerRadius='3' Margin='2'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bar' Property='Opacity' Value='.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb Style='{StaticResource Thumb}'/></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter>
    <Style.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0'/></Trigger><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='10'/><Setter Property='MinHeight' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track'><Track.Thumb><Thumb Style='{StaticResource Thumb}'/></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers>
  </Style>
  <Style TargetType='Slider'><Setter Property='Height' Value='34'/><Setter Property='IsMoveToPointEnabled' Value='True'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'><Grid Background='Transparent'><Border Height='6' CornerRadius='3' Background='{DynamicResource FillMore}'/><Track x:Name='PART_Track'><Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'><Border Height='6' CornerRadius='3' Background='{DynamicResource Press}'/></Border></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton><Track.Thumb><Thumb Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Width='26' Height='26' CornerRadius='13' Background='{DynamicResource Press}'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ComboBoxItem'><Setter Property='Padding' Value='14,11'/><Setter Property='Foreground' Value='{DynamicResource RaisedInk}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Grid><Border x:Name='Row' Background='{DynamicResource RaisedInk}' Opacity='0' CornerRadius='@R2'/><ContentPresenter Margin='{TemplateBinding Padding}'/></Grid><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Opacity' Value='.08'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter Property='FontWeight' Value='Bold'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Background' Value='{DynamicResource Field}'/><Setter Property='MinHeight' Value='46'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>
      <ToggleButton Focusable='False' ClickMode='Press' Background='{TemplateBinding Background}' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='{TemplateBinding Background}' CornerRadius='@R'><Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,16,0' Data='M0 0L5 5L10 0' Stroke='{DynamicResource Soft}' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton>
      <ContentPresenter Margin='14,0,36,2' VerticalAlignment='Center' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/>
      <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Placement='Bottom' VerticalOffset='4' HorizontalOffset='-16' Focusable='False' PopupAnimation='Fade'><Border Margin='16,0,16,22' Padding='6' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='320' Background='{DynamicResource Raised}' CornerRadius='@R1'><Border.Effect><DropShadowEffect BlurRadius='20' ShadowDepth='6' Direction='270' Opacity='.26'/></Border.Effect><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='DayField' TargetType='ToggleButton'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Background' Value='{DynamicResource Field}'/><Setter Property='MinHeight' Value='46'/><Setter Property='Cursor' Value='Hand'/><Setter Property='ClickMode' Value='Press'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToggleButton'><Border Background='{TemplateBinding Background}' CornerRadius='@R'><DockPanel><Path DockPanel.Dock='Right' Style='{StaticResource Icon}' Margin='0,0,14,0' Opacity='.7' Data='M3 7.5H15M5.5 2.5V5M12.5 2.5V5M3 5.8A1.8 1.8 0 0 1 4.8 4H13.2A1.8 1.8 0 0 1 15 5.8V13.2A1.8 1.8 0 0 1 13.2 15H4.8A1.8 1.8 0 0 1 3 13.2Z'/><ContentPresenter Margin='14,0,12,2' VerticalAlignment='Center' HorizontalAlignment='Left'/></DockPanel></Border></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='DayCell' TargetType='Button'>
    <Setter Property='Foreground' Value='{DynamicResource RaisedInk}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid Background='Transparent'><Ellipse x:Name='Wash' Margin='1' Fill='{DynamicResource RaisedInk}' Opacity='0'/><Ellipse x:Name='Spot' Margin='1' Fill='{DynamicResource Press}' Visibility='Collapsed'/><Ellipse x:Name='Edge' Margin='1' Stroke='{DynamicResource RaisedInk}' StrokeThickness='2' Visibility='Collapsed'/><Ellipse x:Name='Dot' Width='4' Height='4' VerticalAlignment='Bottom' Margin='0,0,0,5' Fill='{DynamicResource RaisedInk}' Visibility='Collapsed'/><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='0,0,0,1'/></Grid>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Wash' Property='Opacity' Value='.1'/></Trigger><Trigger Property='Tag' Value='today'><Setter Property='FontWeight' Value='Bold'/><Setter TargetName='Dot' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='Tag' Value='on'><Setter TargetName='Spot' Property='Visibility' Value='Visible'/><Setter Property='Foreground' Value='{DynamicResource OnPress}'/><Setter Property='FontWeight' Value='Bold'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Edge' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ToolTip'><Setter Property='Placement' Value='Bottom'/><Setter Property='VerticalOffset' Value='6'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='{DynamicResource Ink}' CornerRadius='6' Padding='10,6'><ContentPresenter TextBlock.Foreground='{DynamicResource OnInk}' TextBlock.FontSize='13.5'/></Border></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ContextMenu'><Setter Property='HasDropShadow' Value='False'/><Setter Property='Foreground' Value='{DynamicResource RaisedInk}'/><Setter Property='FontSize' Value='15'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'><Border x:Name='Card' Margin='14,4,14,22' Padding='6' MinWidth='180' Background='{DynamicResource Raised}' CornerRadius='@R1' RenderTransformOrigin='.1,0'><Border.RenderTransform><ScaleTransform x:Name='Size'/></Border.RenderTransform><Border.Effect><DropShadowEffect BlurRadius='20' ShadowDepth='6' Direction='270' Opacity='.26'/></Border.Effect><ItemsPresenter/></Border><ControlTemplate.Triggers><EventTrigger RoutedEvent='FrameworkElement.Loaded'><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Size' Storyboard.TargetProperty='ScaleX' From='.95' To='1' Duration='0:0:.18' EasingFunction='{StaticResource Out}'/><DoubleAnimation Storyboard.TargetName='Size' Storyboard.TargetProperty='ScaleY' From='.95' To='1' Duration='0:0:.18' EasingFunction='{StaticResource Out}'/><DoubleAnimation Storyboard.TargetName='Card' Storyboard.TargetProperty='Opacity' From='0' To='1' Duration='0:0:.12'/></Storyboard></BeginStoryboard></EventTrigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='MenuItem'><Setter Property='Foreground' Value='{DynamicResource RaisedInk}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Grid><Border x:Name='Row' Background='{DynamicResource RaisedInk}' Opacity='0' CornerRadius='@R2'/><DockPanel Margin='14,11'><TextBlock DockPanel.Dock='Right' Text='{TemplateBinding InputGestureText}' Opacity='.6' Margin='28,0,0,0'/><ContentPresenter ContentSource='Header'/></DockPanel></Grid><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Opacity' Value='.08'/></Trigger><Trigger Property='Tag' Value='bad'><Setter Property='Foreground' Value='{DynamicResource Bad}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ProgressBar'><Setter Property='Height' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ProgressBar'><Grid><Border x:Name='PART_Track' Background='{DynamicResource FillMore}' CornerRadius='4'/><Border x:Name='PART_Indicator' Background='{DynamicResource Ink}' CornerRadius='4' HorizontalAlignment='Left'/></Grid></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>`;
const LOOK=`    static class Look
    {
        [DllImport(""dwmapi.dll"")]
        static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

        static readonly string[] Names = { @@NAMES@@ };
        static readonly string[] Light = { @@LIGHT@@ };
        static readonly string[] Dark = { @@DARK@@ };

        static readonly string[,] Moods = { @@MOODS@@ };

        internal const string Made = @""@@MADE@@"";
        const string Name = @""@@NAME@@"";

        public static string Mood(string state)
        {
            for (int i = 0; i < Moods.GetLength(0); i++) if (System.Text.RegularExpressions.Regex.IsMatch((state ?? """").ToLower(), Moods[i, 0])) return Moods[i, 1];
            return """";
        }

        static bool Night { get { return Equals(Registry.GetValue(@""HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"", ""AppsUseLightTheme"", 1), 0); } }
        internal static bool Calm { get { return @@CALM@@; } }

        public static void Apply(Application app)
        {
            app.Resources = (ResourceDictionary)XamlReader.Parse(Styles);
            app.Resources[""HeadFont""] = Face();
            Colours(app);
            SystemEvents.UserPreferenceChanged += delegate { app.Dispatcher.BeginInvoke(new Action(delegate { Colours(app); foreach (Window w in app.Windows) Bar(w); })); };
        }

        static FontFamily Face()
        {
            try { foreach (FontFamily f in Fonts.GetFontFamilies(new Uri(""pack://application:,,,/""), ""./fonts/"")) return f; } catch (Exception) { }
            return new FontFamily(""@@FACE@@"");
        }

        static void Colours(Application app)
        {
            string[] now = Night ? Dark : Light;
            for (int i = 0; i < Names.Length; i++)
            {
                SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(now[i]));
                b.Freeze();
                app.Resources[Names[i]] = b;
            }
        }

        public static void Frame(Window w)
        {
            WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = 48, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0, 0, 0, 1), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false });
            w.Width = Math.Min(w.Width, SystemParameters.WorkArea.Width - 24);
            w.Height = Math.Min(w.Height, SystemParameters.WorkArea.Height - 24);
            w.MinWidth = Math.Min(w.MinWidth, w.Width);
            w.MinHeight = Math.Min(w.MinHeight, w.Height);
            FrameworkElement all = (FrameworkElement)w.Content;
            Button max = (Button)w.FindName(""Max"");
            ((Button)w.FindName(""Min"")).Click += delegate { w.WindowState = WindowState.Minimized; };
            max.Click += delegate { w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            ((Button)w.FindName(""Shut"")).Click += delegate { w.Close(); };
            w.StateChanged += delegate
            {
                bool full = w.WindowState == WindowState.Maximized;
                all.Margin = new Thickness(full ? 7 : 0);
                max.Tag = Geometry.Parse(full ? ""M3.5 1.5H10.5V8.5M1.5 3.5H8.5V10.5H1.5Z"" : ""M1.5 1.5H10.5V10.5H1.5Z"");
                max.ToolTip = full ? ""@{Restore}"" : ""@{Maximize}"";
            };
            w.SourceInitialized += delegate { Bar(w); };
            Free(all);
        }

        static void Free(DependencyObject at)
        {
            foreach (Control c in Find<Control>(at)) if (c is System.Windows.Controls.Primitives.ButtonBase || c is TextBox || c is ComboBox || c is ListBox) WindowChrome.SetIsHitTestVisibleInChrome(c, true);
        }

        static readonly Dictionary<string, string> Signs = new Dictionary<string, string>
        {
@@SIGNS@@
        };

        public static void Pages(Window w, Dictionary<string, Func<Window, FrameworkElement>> pages)
        {
            Grid at = (Grid)w.FindName(""Page"");
            ListBox menu = w.FindName(""Menu"") as ListBox;
            Dictionary<string, FrameworkElement> made = new Dictionary<string, FrameworkElement>();
            Action<string> show = delegate(string name)
            {
                FrameworkElement page;
                if (!made.TryGetValue(name, out page))
                {
                    made[name] = page = pages[name](w);
                    Free(page);
                    Enter(page);
                }
                at.Children.Clear();
                at.Children.Add(page);
                foreach (string b in new[] { ""Min"", ""Max"", ""Shut"" }) ((Button)w.FindName(b)).SetResourceReference(Control.ForegroundProperty, page.Tag as string ?? ""Ink"");
                if (bell != null) bell.SetResourceReference(Control.ForegroundProperty, page.Tag as string ?? ""Ink"");
                if (made.Count > 1) Climb(page, 0, 12);
            };
            string first = null;
            bool drawn = w.FindName(""Rail"") != null && pages.Count > 1;
            foreach (string name in pages.Keys) drawn &= Signs.ContainsKey(name);
            foreach (string name in pages.Keys)
            {
                if (first == null) first = name;
                if (menu != null) menu.Items.Add(new ListBoxItem { Content = name, Tag = drawn ? Geometry.Parse(Signs[name]) : null });
            }
            if (menu != null)
            {
                menu.Visibility = pages.Count < 2 ? Visibility.Collapsed : Visibility.Visible;
                menu.SelectedIndex = 0;
                menu.SelectionChanged += delegate { if (menu.SelectedItem != null) show((string)((ListBoxItem)menu.SelectedItem).Content); };
            }
            ColumnDefinition rail = w.FindName(""Rail"") as ColumnDefinition;
            if (rail != null && pages.Count < 2) rail.Width = new GridLength(0);
            show(first);
        }

        static void Bar(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            Color g = ((SolidColorBrush)Application.Current.Resources[""Ground""]).Color;
            int dark = g.R * 3 + g.G * 6 + g.B < 1100 ? 1 : 0, round = 2, none = unchecked((int)0xFFFFFFFE);
            DwmSetWindowAttribute(h, 20, ref dark, 4);
            DwmSetWindowAttribute(h, 33, ref round, 4);
            DwmSetWindowAttribute(h, 34, ref none, 4);
        }

        public static List<T> Find<T>(DependencyObject at) where T : DependencyObject
        {
            List<T> l = new List<T>();
            foreach (object o in LogicalTreeHelper.GetChildren(at))
            {
                DependencyObject d = o as DependencyObject;
                if (d == null) continue;
                if (d is T) l.Add((T)d);
                l.AddRange(Find<T>(d));
            }
            return l;
        }

        static bool Trial { get { return Array.IndexOf(Environment.GetCommandLineArgs(), ""--trial"") > 0; } }

        static string File(string what)
        {
            string folder = Trial ? System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ""trial"") : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);
            System.IO.Directory.CreateDirectory(folder);
            return System.IO.Path.Combine(folder, what + "".txt"");
        }

        public static List<T> Kept<T>(string what, Converter<string[], T> read) where T : class
        {
            try
            {
                string file = File(what);
                if (!System.IO.File.Exists(file)) return null;
                List<T> l = new List<T>();
                foreach (string line in System.IO.File.ReadAllLines(file))
                {
                    T one = read(Array.ConvertAll(line.Split('\\t'), delegate(string s) { return System.Text.RegularExpressions.Regex.Replace(s, @""\\\\(.)"", delegate(System.Text.RegularExpressions.Match m) { return m.Groups[1].Value == ""n"" ? ""\\n"" : m.Groups[1].Value == ""t"" ? ""\\t"" : m.Groups[1].Value; }); }));
                    if (one != null) l.Add(one);
                }
                return l;
            }
            catch (System.IO.IOException) { return null; }
        }

        public static void Keep<T>(string what, IEnumerable<T> all, Converter<T, string[]> write)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (T one in all) sb.AppendLine(string.Join(""\\t"", Array.ConvertAll(write(one), delegate(string s) { return s.Replace(""\\\\"", ""\\\\\\\\"").Replace(""\\r"", """").Replace(""\\n"", ""\\\\n"").Replace(""\\t"", ""\\\\t""); })));
            try
            {
                string file = File(what), fresh = file + "".new"";
                System.IO.File.WriteAllText(fresh, sb.ToString());
                if (System.IO.File.Exists(file)) System.IO.File.Replace(fresh, file, null); else System.IO.File.Move(fresh, file);
            }
            catch (System.IO.IOException e) { Tell(Application.Current.MainWindow, ""@{Not saved}: "" + e.Message, null); }
        }

        public static void Remember(FrameworkElement page, string what)
        {
            Dictionary<string, string> now = new Dictionary<string, string>();
            List<string[]> old = Kept(what, delegate(string[] v) { return v.Length == 2 ? v : null; });
            if (old != null) foreach (string[] v in old) now[v[0]] = v[1];
            Action<string, string> set = delegate(string name, string value)
            {
                string was;
                if (now.TryGetValue(name, out was) && was == value) return;
                now[name] = value;
                Keep(what, now, delegate(KeyValuePair<string, string> p) { return new[] { p.Key, p.Value }; });
            };
            foreach (FrameworkElement one in Find<FrameworkElement>(page))
            {
                FrameworkElement e = one;
                if (e.Name.Length == 0) continue;
                string had;
                bool kept = now.TryGetValue(e.Name, out had);
                CheckBox check = e as CheckBox;
                TextBox text = e as TextBox;
                ComboBox combo = e as ComboBox;
                Slider slide = e as Slider;
                StackPanel panel = e as StackPanel;
                if (check != null) { if (kept) check.IsChecked = had == ""on""; check.Click += delegate { set(e.Name, check.IsChecked == true ? ""on"" : ""off""); }; }
                else if (text != null) { if (kept) text.Text = had; text.LostKeyboardFocus += delegate { set(e.Name, text.Text); }; }
                else if (slide != null) { double v; if (kept && double.TryParse(had, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) slide.Value = v; slide.ValueChanged += delegate { set(e.Name, slide.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); }; }
                else if (combo != null) { int n; if (kept && int.TryParse(had, out n) && n >= 0 && n < combo.Items.Count) combo.SelectedIndex = n; combo.SelectionChanged += delegate { set(e.Name, combo.SelectedIndex.ToString()); }; }
                else if (panel != null && panel.Tag is string && panel.Children.Count == 3) { if (kept) { panel.Tag = had; ((TextBlock)panel.Children[1]).Text = had; } }
                else if (panel != null && panel.Children.Count > 0 && panel.Children[0] is RadioButton)
                    foreach (RadioButton one2 in panel.Children) { RadioButton b = one2; if (kept) b.IsChecked = Equals(b.Content, had); b.Checked += delegate { set(e.Name, (string)b.Content); }; }
            }
            Steps(page, set);
        }

        static DoubleAnimation To(double from, double to, int ms) { return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(Calm ? 1 : ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; }

        static void Late(IAnimatable at, DependencyProperty what, double from, double to, int wait, int ms)
        {
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait + ms)), new QuinticEase { EasingMode = EasingMode.EaseOut }));
            at.BeginAnimation(what, a);
        }

        public static void Climb(FrameworkElement one, int wait, double far)
        {
            if (Calm) return;
            Late(one, UIElement.OpacityProperty, 0, one.Opacity, wait, 340);
            TranslateTransform t = one.RenderTransform as TranslateTransform;
            if (t == null || t.IsFrozen) { if (one.RenderTransform.Value != Matrix.Identity) return; one.RenderTransform = t = new TranslateTransform(); }
            Late(t, TranslateTransform.YProperty, far, 0, wait, far > 20 ? 760 : 420);
        }

        static void Enter(FrameworkElement page)
        {
            RoutedEventHandler start = null;
            start = delegate
            {
                page.Loaded -= start;
                int n = 0;
                foreach (string name in new[] { ""Name"", ""Figure"", ""Unit"", ""Note"" }) { FrameworkElement one = page.FindName(name) as FrameworkElement; if (one != null && page.FindName(""Curve"") == null) Climb(one, n++ * 70, name == ""Note"" ? 14 : 46); }
                n = 0;
                foreach (ListBox list in Find<ListBox>(page)) for (int i = 0; i < list.Items.Count && n < 14; i++) { FrameworkElement row = list.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement; if (row != null) Climb(row, 60 + n++ * 28, 14); }
            };
            page.Loaded += start;
        }

        public static void Leave(FrameworkElement row, Action then)
        {
            if (row == null || Calm) { then(); return; }
            DoubleAnimation shut = To(row.ActualHeight, 0, 200);
            shut.Completed += delegate { row.BeginAnimation(FrameworkElement.HeightProperty, null); row.BeginAnimation(UIElement.OpacityProperty, null); then(); };
            row.BeginAnimation(UIElement.OpacityProperty, To(1, 0, 120));
            row.BeginAnimation(FrameworkElement.HeightProperty, shut);
        }

        public static void Arrive(FrameworkElement row)
        {
            if (row == null || Calm) return;
            DoubleAnimation open = To(0, row.ActualHeight, 220);
            open.Completed += delegate { row.BeginAnimation(FrameworkElement.HeightProperty, null); };
            row.BeginAnimation(FrameworkElement.HeightProperty, open);
            row.BeginAnimation(UIElement.OpacityProperty, To(0, 1, 260));
        }

        public static void Roll(Panel at, string text)
        {
            double size = LetterSize(at), high = Math.Round(size * 1.12);
            string shape = System.Text.RegularExpressions.Regex.Replace(text, @""\\d"", ""0"");
            if (!Equals(at.Tag, shape))
            {
                at.Tag = shape;
                at.Children.Clear();
                foreach (char c in text)
                {
                    if (!char.IsDigit(c)) { at.Children.Add(new TextBlock { Text = c.ToString(), LineHeight = high, LineStackingStrategy = LineStackingStrategy.BlockLineHeight }); continue; }
                    StackPanel tape = new StackPanel { RenderTransform = new TranslateTransform() };
                    for (int n = 0; n < 10; n++) tape.Children.Add(new TextBlock { Text = n.ToString(), LineHeight = high, Height = high, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, HorizontalAlignment = HorizontalAlignment.Left });
                    TextBlock sample = (TextBlock)tape.Children[0];
                    Canvas window = new Canvas { ClipToBounds = true, Height = high };
                    window.Loaded += delegate
                    {
                        System.Windows.Media.FormattedText all = new System.Windows.Media.FormattedText(""0123456789"", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(sample.FontFamily, sample.FontStyle, sample.FontWeight, sample.FontStretch), sample.FontSize, Brushes.Black, 1);
                        Rect ink = all.BuildGeometry(new Point()).Bounds;
                        if (!ink.IsEmpty) window.Clip = new RectangleGeometry(new Rect(-size, sample.BaselineOffset - all.Baseline + ink.Top - 1, size * 6, ink.Height + 2));
                    };
                    window.Children.Add(tape);
                    at.Children.Add(window);
                }
            }
            int k = 0, digits = System.Text.RegularExpressions.Regex.Matches(text, @""\\d"").Count;
            foreach (UIElement e in at.Children)
            {
                Canvas c = e as Canvas;
                if (c == null) continue;
                TranslateTransform t = (TranslateTransform)((StackPanel)c.Children[0]).RenderTransform;
                int n = -1, seen = -1;
                foreach (char d in text) { if (char.IsDigit(d) && ++seen == k) { n = d - '0'; break; } }
                TextBlock digit = (TextBlock)((StackPanel)c.Children[0]).Children[n];
                digit.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                bool first = double.IsNaN(c.Width);
                if (first) c.Width = digit.DesiredSize.Width;
                TimeSpan wait = TimeSpan.FromMilliseconds(Calm ? 0 : (digits - 1 - k) * 35);
                DoubleAnimation go = To(t.Y, -n * high, 600), wide = To(c.Width, digit.DesiredSize.Width, 300);
                go.BeginTime = wide.BeginTime = wait;
                t.BeginAnimation(TranslateTransform.YProperty, go);
                if (!first) c.BeginAnimation(FrameworkElement.WidthProperty, wide);
                k++;
            }
        }

        public static void Level(Panel figure, TextBlock word)
        {
            TextBlock tall = figure.Children[0] as TextBlock ?? (TextBlock)((StackPanel)((Canvas)figure.Children[0]).Children[0]).Children[0];
            Size all = new Size(double.PositiveInfinity, double.PositiveInfinity);
            tall.Measure(all);
            word.Measure(all);
            double under = tall.DesiredSize.Height - tall.BaselineOffset - (word.DesiredSize.Height - word.Margin.Top - word.Margin.Bottom - word.BaselineOffset);
            word.Margin = new Thickness(word.Margin.Left, 0, word.Margin.Right, Math.Round(under));
        }

        static double LetterSize(Panel p) { return (double)p.GetValue(System.Windows.Documents.TextElement.FontSizeProperty); }

        static DispatcherTimer going;
        static Action back;

        public static void Tell(Window w, string text, Action undo)
        {
            Border toast = (Border)w.FindName(""Toast"");
            Button button = (Button)w.FindName(""Undo"");
            TranslateTransform at = toast.RenderTransform as TranslateTransform;
            if (at == null || at.IsFrozen) toast.RenderTransform = at = new TranslateTransform(0, 20);
            ((TextBlock)w.FindName(""Said"")).Text = text;
            button.Visibility = undo == null ? Visibility.Collapsed : Visibility.Visible;
            if (going == null)
            {
                going = new DispatcherTimer();
                Action hide = delegate { going.Stop(); toast.IsHitTestVisible = false; toast.BeginAnimation(UIElement.OpacityProperty, To(toast.Opacity, 0, 160)); };
                going.Tick += delegate { if (!toast.IsMouseOver) hide(); };
                button.Click += delegate { hide(); if (back != null) back(); back = null; };
            }
            back = undo;
            going.Stop();
            going.Interval = TimeSpan.FromSeconds(undo == null ? 2.6 : 6);
            going.Start();
            toast.IsHitTestVisible = true;
            toast.BeginAnimation(UIElement.OpacityProperty, To(toast.Opacity, 1, 180));
            at.BeginAnimation(TranslateTransform.YProperty, To(20, 0, 340));
        }

        public static void Menu(Button at, Dictionary<string, Action> entries)
        {
            ContextMenu m = new ContextMenu { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, HorizontalOffset = -14 };
            foreach (KeyValuePair<string, Action> e in entries)
            {
                Action act = e.Value;
                MenuItem item = new MenuItem { Header = e.Key, Tag = e.Key == ""@{Delete}"" ? ""bad"" : null };
                item.Click += delegate { act(); };
                m.Items.Add(item);
            }
            m.IsOpen = true;
        }

        public static string Picked(object panel) { ComboBox c = panel as ComboBox; if (c != null) return (string)((ComboBoxItem)c.SelectedItem).Content; foreach (RadioButton b in ((Panel)panel).Children) if (b.IsChecked == true) return (string)b.Content; return """"; }

        public static string Written(object control) { TextBox t = control as TextBox; return t != null ? t.Text : control is Panel ? (string)((Panel)control).Tag : """"; }

        public static void Watch(FrameworkElement at, Action changed)
        {
            foreach (Slider s in Find<Slider>(at)) s.ValueChanged += delegate { changed(); };
            foreach (CheckBox c in Find<CheckBox>(at)) c.Click += delegate { changed(); };
            foreach (RadioButton r in Find<RadioButton>(at)) r.Checked += delegate { changed(); };
            foreach (ComboBox c in Find<ComboBox>(at)) c.SelectionChanged += delegate { changed(); };
            foreach (TextBox t in Find<TextBox>(at)) t.TextChanged += delegate { changed(); };
            Steps(at, delegate { changed(); });
            changed();
        }

        public static void Steps(FrameworkElement page, Action<string, string> changed)
        {
            foreach (Button b in Find<Button>(page))
            {
                if (!Equals(b.Tag, ""less"") && !Equals(b.Tag, ""more"")) continue;
                b.Click += delegate(object s, RoutedEventArgs e)
                {
                    Button me = (Button)s;
                    StackPanel at = (StackPanel)me.Parent;
                    System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match((string)at.Tag, @""\\d+(?:([.,])(\\d+))?"");
                    int cents = m.Groups[2].Length;
                    double step = Math.Pow(10, -Math.Min(1, cents)), v = double.Parse(m.Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) + (Equals(me.Tag, ""more"") ? step : -step);
                    string text = Math.Max(0, v).ToString(""F"" + cents, System.Globalization.CultureInfo.InvariantCulture);
                    if (m.Groups[1].Value == "","") text = text.Replace('.', ',');
                    at.Tag = ((string)at.Tag).Remove(m.Index, m.Length).Insert(m.Index, text);
                    ((TextBlock)at.Children[1]).Text = (string)at.Tag;
                    changed(at.Name, (string)at.Tag);
                };
            }
        }

        static readonly System.Globalization.NumberFormatInfo Numbers = new System.Globalization.NumberFormatInfo { NumberDecimalSeparator = ""@@MARK@@"", NumberGroupSeparator = ""@@GAP@@"" };

        public static string Say(double n, int cents = -1) { return n.ToString(cents < 0 ? ""#,0.##"" : ""N"" + cents, Numbers); }

        public static System.Globalization.CultureInfo Tongue = @@TONGUE@@;
        public static readonly string[] Days = { }, Moments = { """" };

        public static string Today { get { return Iso(DateTime.Today); } }

        public static string Iso(DateTime d) { return d.ToString(""yyyy-MM-dd"", System.Globalization.CultureInfo.InvariantCulture); }

        public static bool Dated(string iso, out DateTime d) { return DateTime.TryParseExact(iso ?? """", new[] { ""yyyy-MM-dd"", ""yyyy-MM-ddTHH:mm"" }, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d); }

        public static string Day(string iso)
        {
            DateTime d;
            if (!Dated(iso, out d)) return iso;
            int n = (d.Date - DateTime.Today).Days;
            return (n == 0 ? ""@{Today}"" : n == 1 ? ""@{Tomorrow}"" : n == -1 ? ""@{Yesterday}"" : @@BRIEF@@) + (iso.Length > 10 ? "" "" + d.ToString(""t"", Tongue) : """");
        }

        public static string Moment(DateTime d) { return d.ToString(""yyyy-MM-ddTHH:mm"", System.Globalization.CultureInfo.InvariantCulture); }

        public static string Many(int n, string one, string few, string many) { return (n == 1 ? one : n % 10 > 1 && n % 10 < 5 && (n % 100 < 12 || n % 100 > 14) ? few : many).Replace(""%"", n.ToString()); }

        static string Hours(string typed)
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(typed.Trim(), @""^(\\d{1,2})(?:[:.]?(\\d\\d))?\\s*(?:([ap])\\.?m?\\.?)?$"", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            int h = int.Parse(m.Groups[1].Value), min = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            if (m.Groups[3].Success) h = h % 12 + (m.Groups[3].Value.ToLower() == ""p"" ? 12 : 0);
            return h > 23 || min > 59 ? null : h.ToString(""00"") + "":"" + min.ToString(""00"");
        }

        static Grid DayBox(string iso, out Control field)
        {
            DateTime day, shown;
            bool some = Dated(iso, out day);
            shown = some ? day : DateTime.Today;
            bool us = Tongue.DateTimeFormat.MonthDayPattern.StartsWith(""M"");
            System.Windows.Controls.Primitives.ToggleButton b = new System.Windows.Controls.Primitives.ToggleButton { Style = (Style)Application.Current.Resources[""DayField""] };
            TextBlock month = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) };
            Button back = new Button { Style = (Style)Application.Current.Resources[""Bare""], ToolTip = ""@{Earlier}"", MinWidth = 36, MinHeight = 36, Focusable = false }, on = new Button { Style = (Style)Application.Current.Resources[""Bare""], ToolTip = ""@{Later}"", MinWidth = 36, MinHeight = 36, Focusable = false };
            back.Content = new System.Windows.Shapes.Path { Style = (Style)Application.Current.Resources[""Icon""], Data = Geometry.Parse(""M11 4L6 9L11 14"") };
            on.Content = new System.Windows.Shapes.Path { Style = (Style)Application.Current.Resources[""Icon""], Data = Geometry.Parse(""M7 4L12 9L7 14"") };
            DockPanel head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            DockPanel.SetDock(on, Dock.Right);
            DockPanel.SetDock(back, Dock.Right);
            head.Children.Add(on);
            head.Children.Add(back);
            head.Children.Add(month);
            System.Windows.Controls.Primitives.UniformGrid names = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 }, days = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7, Rows = 6, Height = 6 * 38, Width = 7 * 38 };
            int first = (int)Tongue.DateTimeFormat.FirstDayOfWeek;
            for (int i = 0; i < 7; i++) names.Children.Add(new TextBlock { Text = Tongue.DateTimeFormat.ShortestDayNames[(first + i) % 7], FontSize = 12.5, Opacity = .62, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 6) });
            StackPanel all = new StackPanel();
            all.Children.Add(head);
            all.Children.Add(names);
            all.Children.Add(days);
            Border card = new Border { Margin = new Thickness(16, 0, 16, 22), Padding = new Thickness(10), CornerRadius = new CornerRadius(@@R4@@), Child = all, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 20, ShadowDepth = 6, Direction = 270, Opacity = .26 } };
            card.SetResourceReference(Border.BackgroundProperty, ""Raised"");
            System.Windows.Documents.TextElement.SetFontSize(card, 15);
            System.Windows.Controls.Primitives.Popup pop = new System.Windows.Controls.Primitives.Popup { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, VerticalOffset = 4, HorizontalOffset = -16, StaysOpen = false, AllowsTransparency = true, PopupAnimation = System.Windows.Controls.Primitives.PopupAnimation.Fade, Child = card };
            Action say = delegate
            {
                b.Tag = some ? Iso(day) : """";
                b.Content = some ? Day(Iso(day)) + (day.Date == DateTime.Today || Math.Abs((day.Date - DateTime.Today).Days) == 1 ? @@LONG@@ : day.ToString("", dddd"", Tongue)) : ""@{Choose a day}"";
            };
            Action<DateTime> pick = delegate(DateTime d) { day = d; some = true; say(); pop.IsOpen = false; b.Focus(); };
            Action<int, bool> draw = delegate(int focus, bool take)
            {
                DateTime start = new DateTime(shown.Year, shown.Month, 1);
                month.Text = char.ToUpper(start.ToString(""MMMM yyyy"", Tongue)[0]) + start.ToString(""MMMM yyyy"", Tongue).Substring(1);
                days.Children.Clear();
                days.FirstColumn = ((int)start.DayOfWeek - first + 7) % 7;
                for (int i = 0; i < DateTime.DaysInMonth(start.Year, start.Month); i++)
                {
                    DateTime d = start.AddDays(i);
                    Button c = new Button { Style = (Style)Application.Current.Resources[""DayCell""], Content = (i + 1).ToString(), Tag = some && d == day.Date ? ""on"" : d == DateTime.Today ? ""today"" : null };
                    System.Windows.Automation.AutomationProperties.SetName(c, d.ToString(""D"", Tongue));
                    c.Click += delegate { pick(d); };
                    days.Children.Add(c);
                    if (take && i + 1 == focus) { Button at = c; c.Dispatcher.BeginInvoke(new Action(delegate { at.Focus(); }), DispatcherPriority.Input); }
                }
            };
            Action<DateTime, bool> go = delegate(DateTime d, bool take) { shown = d; draw(d.Day, take); };
            back.Click += delegate { go(shown.AddMonths(-1), true); };
            on.Click += delegate { go(shown.AddMonths(1), true); };
            card.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                int step = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : e.Key == Key.Up ? -7 : e.Key == Key.Down ? 7 : 0;
                if (step != 0) go(shown.AddDays(step), true);
                else if (e.Key == Key.PageUp || e.Key == Key.PageDown) go(shown.AddMonths(e.Key == Key.PageUp ? -1 : 1), true);
                else if (e.Key == Key.Enter || e.Key == Key.Space) pick(shown.Date);
                else if (e.Key == Key.Escape) { pop.IsOpen = false; b.Focus(); }
                else return;
                e.Handled = true;
            };
            pop.Opened += delegate { b.IsHitTestVisible = false; };
            pop.Closed += delegate { b.IsChecked = false; b.Dispatcher.BeginInvoke(new Action(delegate { b.IsHitTestVisible = true; }), DispatcherPriority.Input); };
            b.Checked += delegate { go(some ? day : DateTime.Today, true); pop.IsOpen = true; };
            b.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Down) { b.IsChecked = true; e.Handled = true; } };
            say();
            Grid both = new Grid();
            both.Children.Add(b);
            both.Children.Add(pop);
            field = b;
            return both;
        }

        public static bool Sure(Window owner, string question, string verb) { return Box(owner, question, verb, new StackPanel(), true, null, null); }

        public static string[] Ask(Window owner, string title, string verb, string[] labels, string[] values, Func<int, string[]> choices, Func<string[], int> wrong)
        {
            StackPanel fields = new StackPanel();
            Control[] boxes = new Control[labels.Length];
            TextBox[] clocks = new TextBox[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                string[] some = choices == null ? null : choices(i);
                DateTime day;
                Grid both = null;
                if (some == Days || some == Moments || some == null && Dated(values[i], out day))
                {
                    both = DayBox(values[i], out boxes[i]);
                    if (some == Moments || values[i].Length > 10)
                    {
                        Grid pair = new Grid();
                        pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                        pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
                        clocks[i] = new TextBox { Text = Dated(values[i], out day) ? day.ToString(""t"", Tongue) : """", Tag = ""@{Time}"", Margin = new Thickness(8, 0, 0, 0) };
                        System.Windows.Automation.AutomationProperties.SetName(clocks[i], ""@{Time}"");
                        Grid.SetColumn(clocks[i], 1);
                        pair.Children.Add(both);
                        pair.Children.Add(clocks[i]);
                        both = pair;
                    }
                }
                else if (some != null)
                {
                    ComboBox c = new ComboBox();
                    foreach (string s in some) c.Items.Add(new ComboBoxItem { Content = s });
                    c.SelectedIndex = Math.Max(0, Array.FindIndex(some, delegate(string s) { return s.Equals(values[i], StringComparison.CurrentCultureIgnoreCase); }));
                    boxes[i] = c;
                }
                else boxes[i] = new TextBox { Text = values[i] ?? """" };
                fields.Children.Add(new TextBlock { Text = labels[i], FontWeight = FontWeights.Medium, Margin = new Thickness(1, i == 0 ? 0 : 16, 0, 8) });
                fields.Children.Add(both != null ? (UIElement)both : boxes[i]);
            }
            Func<string[]> read = delegate { return Array.ConvertAll(boxes, delegate(Control c) { return c is TextBox ? ((TextBox)c).Text.Trim() : c is ComboBox ? (string)((ComboBoxItem)((ComboBox)c).SelectedItem).Content : (string)c.Tag; }); };
            Func<string[]> all = delegate { string[] v = read(); for (int i = 0; i < v.Length; i++) if (clocks[i] != null && v[i].Length > 0 && clocks[i].Text.Trim().Length > 0) v[i] += ""T"" + Hours(clocks[i].Text); return v; };
            return Box(owner, title, verb, fields, false, boxes, delegate { for (int i = 0; i < clocks.Length; i++) if (clocks[i] != null && clocks[i].Text.Trim().Length > 0 && Hours(clocks[i].Text) == null) return i; return wrong == null ? -1 : wrong(all()); }) ? all() : null;
        }

        static bool Box(Window owner, string title, string verb, StackPanel body, bool danger, Control[] boxes, Func<int> wrong, string not = ""@{Cancel}"")
        {
            StackPanel all = new StackPanel();
            all.Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.Resources[""Title""], FontSize = 24, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 22) });
            double room = SystemParameters.WorkArea.Height - 330;
            body.Measure(new Size(384, double.PositiveInfinity));
            if (body.DesiredSize.Height > room) all.Children.Add(new ScrollViewer { Content = body, MaxHeight = room, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(-6, -6, -16, -6), Padding = new Thickness(6, 6, 16, 6) });
            else all.Children.Add(body);
            Button ok = new Button { Content = verb, IsDefault = !danger, MinWidth = 96 }, no = new Button { Content = not, IsCancel = true, Style = (Style)Application.Current.Resources[""Quiet""], Margin = new Thickness(0, 0, 8, 0) };
            if (danger) ok.Style = (Style)Application.Current.Resources[""Danger""];
            StackPanel ends = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 28, 0, 0) };
            ends.Children.Add(no);
            ends.Children.Add(ok);
            all.Children.Add(ends);
            ScaleTransform size = new ScaleTransform(1, 1);
            Border card = new Border { Width = 440, Margin = new Thickness(40, 30, 40, 50), Padding = new Thickness(28, 26, 28, 28), CornerRadius = new CornerRadius(@@R4@@), Child = all, RenderTransform = size, RenderTransformOrigin = new Point(.5, .5), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 40, ShadowDepth = 12, Direction = 270, Opacity = .34 } };
            card.SetResourceReference(Border.BackgroundProperty, ""Raised"");
            string[] mine = { ""Ink"", ""RaisedInk"", ""Ground"", ""Raised"" };
            for (int i = 0; i < mine.Length; i += 2) card.Resources[mine[i]] = Application.Current.Resources[mine[i + 1]];
            Color ink = ((SolidColorBrush)Application.Current.Resources[""RaisedInk""]).Color, wash = ink.R > 128 ? ((SolidColorBrush)Application.Current.Resources[""Fill""]).Color : ink;
            foreach (string p in new string[] { ""Field"", ""Fill"" }) card.Resources[p] = new SolidColorBrush(Color.FromArgb(20, wash.R, wash.G, wash.B));
            card.Resources[""Soft""] = new SolidColorBrush(Color.FromArgb(165, ink.R, ink.G, ink.B));
            Window w = new Window { Owner = owner, Title = title, Content = card, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = owner.FontFamily, FontSize = owner.FontSize };
            w.SetResourceReference(Control.ForegroundProperty, ""RaisedInk"");
            FrameworkElement behind = (FrameworkElement)owner.Content;
            behind.BeginAnimation(UIElement.OpacityProperty, To(1, .3, 180));
            bool said = false;
            ok.Click += delegate
            {
                int bad = wrong == null ? -1 : wrong();
                if (bad >= 0)
                {
                    TranslateTransform t = new TranslateTransform();
                    boxes[bad].RenderTransform = t;
                    DoubleAnimationUsingKeyFrames shake = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(Calm ? 1 : 360) };
                    foreach (double x in new double[] { 0, -10, 10, -6, 6, -3, 0 }) shake.KeyFrames.Add(new LinearDoubleKeyFrame(x));
                    t.BeginAnimation(TranslateTransform.XProperty, shake);
                    boxes[bad].Focus();
                    return;
                }
                said = true;
                w.DialogResult = true;
            };
            w.Loaded += delegate
            {
                size.BeginAnimation(ScaleTransform.ScaleXProperty, To(.96, 1, 200));
                size.BeginAnimation(ScaleTransform.ScaleYProperty, To(.96, 1, 200));
                card.BeginAnimation(UIElement.OpacityProperty, To(0, 1, 160));
                if (boxes == null) { no.Focus(); return; }
                boxes[0].Focus();
                TextBox t = boxes[0] as TextBox;
                if (t != null) t.SelectAll();
            };
            w.ShowDialog();
            behind.BeginAnimation(UIElement.OpacityProperty, To(behind.Opacity, 1, 160));
            return said;
        }

        static System.Windows.Forms.NotifyIcon tray;
        static System.Threading.Mutex alone;
        static Button bell;
        static bool ending;

        static void Front(Window w)
        {
            w.Show();
            w.ShowInTaskbar = true;
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
        }

        static void Tray(Window w)
        {
            if (tray != null) { tray.Visible = true; return; }
            tray = new System.Windows.Forms.NotifyIcon { Text = Name.Length > 60 ? Name.Substring(0, 60) : Name };
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetEntryAssembly().Location); } catch (Exception) { tray.Icon = System.Drawing.SystemIcons.Application; }
            tray.Visible = true;
            EventHandler open = delegate { w.Dispatcher.BeginInvoke(new Action(delegate { Front(w); })); };
            tray.MouseClick += delegate(object s, System.Windows.Forms.MouseEventArgs e) { if (e.Button == System.Windows.Forms.MouseButtons.Left) open(s, e); };
            tray.BalloonTipClicked += open;
            tray.ContextMenu = new System.Windows.Forms.ContextMenu(new[] { new System.Windows.Forms.MenuItem(""@{Open}"", open), new System.Windows.Forms.MenuItem(""@{Quit}"", delegate { ending = true; w.Close(); }) });
            Application.Current.Exit += delegate { tray.Visible = false; tray.Dispose(); };
        }

        public static void Notify(Window w, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Tray(w);
            tray.ShowBalloonTip(20000, Name, text.Length > 250 ? text.Substring(0, 249) + ""\\u2026"" : text, System.Windows.Forms.ToolTipIcon.None);
        }

        static int Clock(string at)
        {
            TimeSpan t;
            return at != null && at.IndexOf(':') > 0 && TimeSpan.TryParse(at, System.Globalization.CultureInfo.InvariantCulture, out t) ? (int)t.TotalMinutes : -1;
        }

        public static void Remind(Window w, Func<string> due)
        {
            string key = ""Local\\\\"" + Name.Replace('\\\\', ' ') + (Trial ? "" trial"" : """"), exe = System.Reflection.Assembly.GetEntryAssembly().Location;
            bool first;
            alone = new System.Threading.Mutex(true, key, out first);
            System.Threading.EventWaitHandle call = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, key + "" opens"");
            if (!first) { call.Set(); Environment.Exit(0); }
            System.Threading.ThreadPool.RegisterWaitForSingleObject(call, delegate { w.Dispatcher.BeginInvoke(new Action(delegate { Front(w); })); }, null, -1, false);
            List<string[]> kept = Kept(""Reminder"", delegate(string[] v) { return v.Length == 2 ? v : null; });
            bool asked = kept != null && kept.Count > 0;
            string at = asked ? kept[0][0] : ""@{Never}"", told = asked ? kept[0][1] : """";
            Button min = (Button)w.FindName(""Min"");
            bell = new Button { Style = (Style)Application.Current.Resources[""Caption""], Tag = Geometry.Parse(""M6 .5C3.8 .5 2.5 2.1 2.5 4.2V6.8L1.2 9.5H10.8L9.5 6.8V4.2C9.5 2.1 8.2 .5 6 .5ZM4.5 11C4.8 11.5 5.4 11.8 6 11.8S7.2 11.5 7.5 11"") };
            ((Panel)min.Parent).Children.Insert(0, bell);
            Action note = delegate { Keep(""Reminder"", new[] { new[] { at, told } }, delegate(string[] v) { return v; }); };
            Action show = delegate
            {
                bool on = Clock(at) >= 0;
                bell.ToolTip = on ? ""@{Reminder every day at %}"".Replace(""%"", at) : ""@{No reminder}"";
                bell.ApplyTemplate();
                System.Windows.Shapes.Path sign = (System.Windows.Shapes.Path)bell.Template.FindName(""Sign"", bell);
                if (on) sign.SetBinding(System.Windows.Shapes.Shape.FillProperty, new System.Windows.Data.Binding(""Foreground"") { Source = bell }); else sign.Fill = null;
                if (on) Tray(w); else if (tray != null) tray.Visible = false;
                if (Trial) return;
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@""Software\\Microsoft\\Windows\\CurrentVersion\\Run""))
                    if (on) k.SetValue(Name, ""\\"""" + exe + ""\\"" --quiet""); else if (asked) k.DeleteValue(Name, false);
            };
            string[] times = { ""@{Never}"", ""6:00"", ""7:00"", ""8:00"", ""9:00"", ""10:00"", ""12:00"", ""15:00"", ""17:00"", ""18:00"", ""19:00"", ""20:00"", ""21:00"", ""22:00"" };
            bell.Click += delegate
            {
                string[] got = Ask(w, ""@{Reminder}"", ""@{Save}"", new[] { ""@{Every day at}"" }, new[] { asked ? at : ""9:00"" }, delegate(int k) { return times; }, null);
                if (got == null) return;
                at = got[0];
                asked = true;
                note();
                show();
                Tell(w, Clock(at) >= 0 ? ""@{You are told at % when something is due}"".Replace(""%"", at) : ""@{No reminders}"", null);
            };
            Action look = delegate
            {
                string today = DateTime.Today.ToString(""yyyy-MM-dd"");
                if (Clock(at) < 0 || told == today || DateTime.Now.TimeOfDay.TotalMinutes < Clock(at)) return;
                told = today;
                note();
                Notify(w, due());
            };
            DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            clock.Tick += delegate { look(); };
            clock.Start();
            Application.Current.SessionEnding += delegate { ending = true; };
            w.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (ending) return;
                if (!asked)
                {
                    StackPanel say = new StackPanel();
                    say.Children.Add(new TextBlock { Text = ""@{It tells you every day at 9:00 what is due, also while this window is closed. For that it starts with Windows and sits beside the clock.}"", TextWrapping = TextWrapping.Wrap, LineHeight = 22 });
                    at = Box(w, ""@{Want to be reminded?}"", ""@{Remind me}"", say, false, null, null, ""@{No}"") ? ""9:00"" : ""@{Never}"";
                    asked = true;
                    note();
                    show();
                }
                if (Clock(at) < 0) return;
                e.Cancel = true;
                w.Hide();
            };
            show();
            if (Clock(at) >= 0 && Array.IndexOf(Environment.GetCommandLineArgs(), ""--quiet"") > 0)
            {
                w.ShowInTaskbar = false;
                w.WindowState = WindowState.Minimized;
                w.Loaded += delegate { w.Hide(); };
            }
        }

        const string Styles = @""@@STYLES@@"";
    }
@@CURVE@@}
`;
const CURVE=`
    sealed class Curve
    {
        readonly Grid at;
        readonly KeyValuePair<string, double>[] all;
        readonly Action<int> read;
        readonly Path line = new Path { StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        readonly Ellipse knob = new Ellipse { Width = 14, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        readonly Grid names = new Grid { VerticalAlignment = VerticalAlignment.Bottom };
        int first, open = -1;
        bool shown;
        double[] was;
        System.Diagnostics.Stopwatch since;

        public Curve(Grid at, KeyValuePair<string, double>[] points, Action<int> read)
        {
            this.at = at;
            all = points;
            this.read = read;
            line.SetResourceReference(Shape.StrokeProperty, ""Ink"");
            knob.SetResourceReference(Shape.FillProperty, ""Ink"");
            at.Children.Add(line);
            at.Children.Add(knob);
            at.Children.Add(names);
            at.SizeChanged += delegate { Draw(); };
            at.MouseMove += delegate(object s, MouseEventArgs e) { int n = all.Length - first, k = first + Math.Max(0, Math.Min(n - 1, (int)Math.Round(e.GetPosition(at).X / Math.Max(1, at.ActualWidth) * (n - 1)))); if (k == open) return; open = k; Put(k); read(k); };
            at.MouseLeave += delegate { open = -1; Put(all.Length - 1); read(-1); };
        }

        public void Last(int count)
        {
            was = Look.Calm || at.ActualWidth < 20 ? null : Highs();
            first = count <= 0 || count >= all.Length ? 0 : all.Length - count;
            Draw();
            if (was == null) return;
            if (since == null) CompositionTarget.Rendering += Bend;
            since = System.Diagnostics.Stopwatch.StartNew();
            Bend(null, null);
        }

        double[] Highs()
        {
            double[] l = new double[97];
            for (int i = 0; i < l.Length; i++)
            {
                double x = i / 96.0 * (all.Length - 1 - first);
                int k = first + Math.Min(all.Length - 2 - first, (int)x);
                double u = x - (k - first), low = 0, high = 1;
                for (int n = 0; n < 14; n++) { double v = (low + high) / 2, m = 1 - v; if (3 * m * m * v * .42 + 3 * m * v * v * .58 + v * v * v < u) low = v; else high = v; }
                double s = low * low * (3 - 2 * low);
                l[i] = Spot(k).Y * (1 - s) + Spot(k + 1).Y * s;
            }
            return l;
        }

        void Bend(object s, EventArgs e)
        {
            double t = since.Elapsed.TotalMilliseconds / 520, p = 1 - Math.Pow(1 - Math.Min(1, t), 4);
            if (t >= 1) { CompositionTarget.Rendering -= Bend; since = null; Draw(); return; }
            double[] now = Highs();
            PolyLineSegment way = new PolyLineSegment { IsStroked = true, IsSmoothJoin = true };
            Func<int, Point> spot = delegate(int i) { return new Point(i / 96.0 * (at.ActualWidth - 14) + 7, was[i] + (now[i] - was[i]) * p); };
            for (int i = 1; i < 97; i++) way.Points.Add(spot(i));
            line.Data = new PathGeometry(new[] { new PathFigure(spot(0), new PathSegment[] { way }, false) });
            knob.Margin = new Thickness(spot(96).X - 7, spot(96).Y - 7, 0, 0);
        }

        void Show()
        {
            shown = true;
            if (Look.Calm) return;
            RectangleGeometry window = new RectangleGeometry();
            RectAnimation open = new RectAnimation(new Rect(0, -20, 0, at.ActualHeight + 40), new Rect(0, -20, at.ActualWidth, at.ActualHeight + 40), TimeSpan.FromMilliseconds(950)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
            open.Completed += delegate { line.Clip = null; };
            line.Clip = window;
            window.BeginAnimation(RectangleGeometry.RectProperty, open);
            Look.Climb(knob, 760, 0);
        }

        Point Spot(int k)
        {
            double high = double.MinValue, low = double.MaxValue;
            for (int i = first; i < all.Length; i++) { high = Math.Max(high, all[i].Value); low = Math.Min(low, all[i].Value); }
            low = Math.Min(low, high * .5);
            return new Point((k - first) / (double)Math.Max(1, all.Length - 1 - first) * (at.ActualWidth - 14) + 7, 10 + (high - all[k].Value) / Math.Max(1e-9, high - low) * (at.ActualHeight - 52));
        }

        void Put(int k) { Point p = Spot(k); knob.Margin = new Thickness(p.X - 7, p.Y - 7, 0, 0); }

        void Draw()
        {
            if (at.ActualWidth < 20) return;
            PathFigure f = new PathFigure { StartPoint = Spot(first), IsFilled = false };
            for (int k = first + 1; k < all.Length; k++)
            {
                Point a = Spot(k - 1), b = Spot(k);
                double m = (b.X - a.X) * .42;
                f.Segments.Add(new BezierSegment(new Point(a.X + m, a.Y), new Point(b.X - m, b.Y), b, true));
            }
            line.Data = new PathGeometry(new[] { f });
            Put(all.Length - 1);
            if (!shown) Show();
            names.Children.Clear();
            int n = all.Length - first, every = Math.Max(1, (int)Math.Ceiling(n / Math.Max(2, Math.Floor(at.ActualWidth / 150))));
            double free = 0;
            for (int k = first; k < all.Length; k += every)
            {
                TextBlock t = new TextBlock { Text = all[k].Key, Style = (Style)Application.Current.Resources[""Small""], HorizontalAlignment = HorizontalAlignment.Left };
                names.Children.Add(t);
                t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double left = Math.Max(0, Math.Min(Spot(k).X - 7, at.ActualWidth - t.DesiredSize.Width));
                if (left < free) { names.Children.Remove(t); continue; }
                t.Margin = new Thickness(left, 0, 0, 0);
                free = left + t.DesiredSize.Width + 12;
            }
        }
    }
`;
const FACES=[['Bahnschrift SemiCondensed, Bahnschrift','SemiBold','Bahnschrift',600,'87%'],['Segoe UI Variable Display, Segoe UI','Bold','Segoe UI Variable Display',700,''],['Sitka Display, Georgia','SemiBold','Sitka Display',600,''],['Bahnschrift Condensed, Bahnschrift','Bold','Bahnschrift',700,'75%'],['Georgia','Bold','Georgia',700,'']];
const HEAVY={100:'Thin',200:'ExtraLight',300:'Light',400:'Normal',500:'Medium',600:'SemiBold',700:'Bold',800:'ExtraBold',900:'Black'};

function program(at,skin,mate){
  const {spec,groups,links,guess,WORDS,STATES,person,grid,tone,cap,watch,grouped,dayOf,tr,english,fresh,usual,lives,low}=at, x=s=>String(s??'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/'/g,'&apos;').replace(/""/g,'&quot;').replace(/^\{/,'{}{'), q=s=>'""'+String(s??'').replace(/\\/g,'\\\\').replace(/""/g,'\\""').replace(/\n/g,'\\n')+'""';
  const MAP={people:'table',board:'table',calendar:'table',chat:'list',record:'list',control:'dashboard',form:'settings',plan:'settings',signin:'tool',steps:'tool',editor:'tool'}, use=MAP[at.kind]||at.kind, all=groups.flatMap(g=>g.items), first=all[0]||{name:spec.headline,price:'',note:''}, r=skin.r, act=spec.button||tr('Add'), done=spec.done||tr('Done'), put=(k,v)=>{ const [a,b]=tr(k).split('%'); return [a&&q(a),v,b&&q(b)].filter(Boolean).join(' + '); };
  const inked=(()=>{ const c=document.createElement('canvas').getContext('2d'); return (s,size,w=400)=>{ c.font=`${w} 100px ""Segoe UI Variable Text"", ""Segoe UI"", sans-serif`; return c.measureText(String(s??'')).width*size/100; }; })();
  const dark=skin.dark?skin.tones:(mate||skin).tones, light=skin.dark?(mate||skin).tones:skin.tones;
  const icon=(n,o='')=>`<Path Style='{StaticResource Icon}' Data='${ICONS[n]||ICONS.dot}'${o}/>`, face=spec.face, strip=skin.family==='Colour on the right'&&/^(table|dashboard|tool)$/.test(use), rail=/side$/i.test(skin.family), menu=links.length>1, lead=menu&&rail?52:menu||use==='focus'?94:56;
  const styles=STYLES.replace(/@SEARCH/g,ICONS.search).replace(/@HW/g,face[1]).replace(/@R3/g,String(r+3)).replace(/@R2/g,String(Math.max(2,r-3))).replace(/@R1/g,String(r+4)).replace(/@R/g,String(r));
  const title=(t,size,o='')=>`<TextBlock Style='{StaticResource Title}' FontSize='${size}' LineHeight='${(size*1.12).toFixed(0)}' LineStackingStrategy='BlockLineHeight'${o} Text='${x(t)}'/>`, small=(t,o='')=>`<TextBlock Style='{StaticResource Small}'${o} Text='${t}'/>`;
  const big=(n,size,o='')=>`<StackPanel x:Name='${n}' Orientation='Horizontal' TextElement.FontFamily='{DynamicResource HeadFont}' TextElement.FontWeight='${face[1]}' TextElement.FontSize='${size}'${o}/>`;
  const fit=(s,room,most)=>{ for(const n of [182,122,81,54,36]) if(n<=most&&at.wide(s)*n/100<=room) return n; return 24; };
  const add=(o='')=>spec.button===''?'':`<Button x:Name='Add' Content='${x(act)}'${o}/>`, seek=(o='')=>`<TextBox x:Name='Search' Tag='@{Search}'${o}/>`;
  const pick=(l,on,name,o='')=>`<Border Style='{StaticResource Pick}'${o}><StackPanel${name?` x:Name='${name}'`:''} Orientation='Horizontal'>${l.map((s,k)=>`<RadioButton Content='${x(cap(s))}' GroupName='${name||'P'+(++n)}'${k===on?"" IsChecked='True'"":''}/>`.replace(/GroupName='P\d+'/,`GroupName='P${n0}'`)).join('')}</StackPanel></Border>`;
  let n=0, n0=0;
  const state=(o='')=>`<StackPanel Orientation='Horizontal' VerticalAlignment='Center'${o}><Ellipse Width='8' Height='8' Margin='0,1,8,0'><Ellipse.Style><Style TargetType='Ellipse'><Setter Property='Fill' Value='{DynamicResource Faint}'/><Style.Triggers>${['good','warn','bad'].map(t=>`<DataTrigger Binding='{Binding Tone}' Value='${t}'><Setter Property='Fill' Value='{DynamicResource ${cap(t)}}'/></DataTrigger>`).join('')}<DataTrigger Binding='{Binding State}' Value=''><Setter Property='Visibility' Value='Collapsed'/></DataTrigger></Style.Triggers></Style></Ellipse.Style></Ellipse><TextBlock Text='{Binding State}'/></StackPanel>`;
  const control=(i,own)=>{ const v=(i.price||'').trim(), o=v.split('/').map(s=>s.trim()).filter(Boolean), id=own(i.name), nm=` AutomationProperties.Name='${x(i.name)}'`; n0++;
    if(/^(on|off)$/i.test(v)) return `<CheckBox x:Name='${id}' DockPanel.Dock='Right' VerticalAlignment='Center' IsChecked='${/on/i.test(v)?'True':'False'}'${nm}/>`;
    if(o.length>1&&o.length<5&&o.every(s=>s.length<18)){ const on=Math.max(0,o.findIndex(s=>/\*$/.test(s))); return pick(o.map(s=>s.replace(/\*$/,'')),on,id,"" DockPanel.Dock='Right' VerticalAlignment='Center'""); }
    if(o.length>1) return `<ComboBox x:Name='${id}' DockPanel.Dock='Right' Width='240' VerticalAlignment='Center' SelectedIndex='${Math.max(0,o.findIndex(s=>/\*$/.test(s)))}'>${o.map(s=>`<ComboBoxItem Content='${x(s.replace(/\*$/,''))}'/>`).join('')}</ComboBox>`;
    if(/^-?\d+([.,]\d+)?(\s?\D{1,8})?$/.test(v)) return `<StackPanel x:Name='${id}' Tag='${x(v)}' DockPanel.Dock='Right' Orientation='Horizontal' VerticalAlignment='Center'><Button Style='{StaticResource Quiet}' Padding='0' Width='44' Tag='less' ToolTip='@{Less}'>${icon('minus')}</Button><TextBlock MinWidth='96' FontSize='16' FontWeight='SemiBold' TextAlignment='Center' VerticalAlignment='Center' Text='${x(v)}'/><Button Style='{StaticResource Quiet}' Padding='0' Width='44' Tag='more' ToolTip='@{More}'>${icon('plus')}</Button></StackPanel>`;
    if(!v&&/delete|remove|close|reset|clear/i.test(i.name)) return `<Button x:Name='${id}' DockPanel.Dock='Right' VerticalAlignment='Center' Style='{StaticResource Quiet}' Tag='gone' Content='${/clear/i.test(i.name)?'@{Clear}':/reset/i.test(i.name)?'@{Reset}':'@{Delete}'}'/>`;
    if(!v) return `<Button x:Name='${id}' DockPanel.Dock='Right' VerticalAlignment='Center' Style='{StaticResource Quiet}' Content='${/folder|file|where/i.test(i.name)?'@{Choose}':'@{Open}'}'/>`;
    return `<TextBox x:Name='${id}' DockPanel.Dock='Right' Width='280' VerticalAlignment='Center' Text='${x(v.replace(/^\[|\]$/g,''))}'${nm}/>`; };
  const spanOf=unit=>[1,2,5].map(k=>{ try { return new Intl.NumberFormat(spec.lang||'en',{style:'unit',unit,unitDisplay:'long'}).format(k).replace(String(k),'%'); } catch { return '% '+unit+(k>1?'s':''); } });
  const names=()=>{ const had=new Set(['Add','Search','Rows','Menu','Figure','Unit','First','Filter','Period','Label','Curve','At','Detail','Done','Delete','Count','Page','Toast','Said','Undo','Veil','All','Min','Max','Shut']); return s=>{ let id=String(s).normalize('NFKD').replace(/[^A-Za-z0-9 ]/g,'').split(' ').filter(Boolean).map(w=>w[0].toUpperCase()+w.slice(1)).join('').replace(/^(\d)/,'Option$1')||'Option', k=1, a=id; while(had.has(a)) a=id+(++k); had.add(a); return a; }; }, own=names();
  const g=use==='table'?grid():null, end=k=>/money|num/.test(k), numsOf=g?g.kind.map((k,i)=>/money|num|part/.test(k)?i:0).filter(Boolean):[], roles=g&&g.kind.includes('role')?[...new Set(g.rows.map(v=>v[g.kind.indexOf('role')]).filter(Boolean))]:[], form=[];
  const L=g?lives(g,at.kind==='people'):{days:[],timed:[],due:-1}, {days,timed,due,free}=L;
  const nm=g&&g.cols.length>1&&g.rows.some(v=>/^\W*\d{1,4}$/.test(String(v[0])))?'Title':'Name';
  const said=all.map(i=>[i.name,i.price,i.note,...(i.cells||[])].join('  ')).join('  '), dot=/\d,\d{1,2}(?!\d)/.test(said)?',':/\d\.\d{1,2}(?!\d)/.test(said)?'.':',', gap0=(/\d([ \u00a0\u202f.,'\u2019])\d{3}(?!\d)/.exec(said)||[])[1], gap=gap0&&gap0!==dot?gap0:dot==='.'&&!gap0?',':' ';
  const sizes={focus:[920,700],list:[1100,740],table:[1160,760],dashboard:[1180,840],settings:[960,780],tool:[1020,680]}, stripW=use==='tool'?0:264;
  const B={
    focus(){ return `<Grid Margin='32,0,32,26'><Grid.RowDefinitions><RowDefinition/><RowDefinition Height='Auto'/></Grid.RowDefinitions>${add("" HorizontalAlignment='Right' VerticalAlignment='Top' Margin='0,-52,0,0'"")}
    <StackPanel x:Name='First' VerticalAlignment='Bottom'>${title('',36,"" x:Name='Name'"").replace(/ Text=''/,'')}<StackPanel Orientation='Horizontal' Margin='-4,14,0,10'>${big('Figure',182)}<TextBlock x:Name='Unit' Style='{StaticResource Title}' FontSize='36' Margin='14,0,0,0' VerticalAlignment='Bottom'/></StackPanel>
      <DockPanel><Button x:Name='Gone' DockPanel.Dock='Right' Style='{StaticResource Bare}' ToolTip='@{Remove}'>${icon('cross')}</Button><TextBlock x:Name='Note' VerticalAlignment='Center' TextWrapping='Wrap'/></DockPanel></StackPanel>
    <ListBox Grid.Row='1' x:Name='Rows' MaxHeight='260' Margin='-12,18,0,0' IsSynchronizedWithCurrentItem='False' ItemContainerStyle='{StaticResource Ruled}'><ListBox.ItemTemplate><DataTemplate><Grid MinHeight='58'><Grid.ColumnDefinitions><ColumnDefinition Width='Auto' MinWidth='76'/><ColumnDefinition Width='Auto' MinWidth='70'/><ColumnDefinition/><ColumnDefinition/><ColumnDefinition Width='44'/></Grid.ColumnDefinitions>
      <TextBlock Style='{StaticResource Title}' FontSize='36' VerticalAlignment='Center' Text='{Binding Big}'/><TextBlock Grid.Column='1' Style='{StaticResource Small}' FontSize='16' VerticalAlignment='Center' Margin='10,0,16,0' Text='{Binding Unit}'/><TextBlock Grid.Column='2' FontWeight='SemiBold' VerticalAlignment='Center' TextTrimming='CharacterEllipsis' Text='{Binding Name}'/><TextBlock Grid.Column='3' Style='{StaticResource Small}' FontSize='16' VerticalAlignment='Center' Text='{Binding Note}'/><Button Grid.Column='4' Style='{StaticResource Bare}' Tag='remove' ToolTip='@{Remove}'>${icon('cross')}</Button></Grid></DataTemplate></ListBox.ItemTemplate></ListBox>
  </Grid>`; },
    list(){ const who=all.filter(i=>person(i.name.split(/[,:]/)[0])).length>all.length*.6;
      return `<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='372' MinWidth='260'/><ColumnDefinition/></Grid.ColumnDefinitions>
    <DockPanel Margin='18,0,0,0'><DockPanel DockPanel.Dock='Top' Margin='14,0,0,16'>${spec.button===''?'':`<Button x:Name='Add' DockPanel.Dock='Right' Style='{StaticResource Bare}' ToolTip='${x(act)}'>${icon('plus')}</Button>`}${title(spec.headline,fit(spec.headline,280,spec.loud?54:36),"" VerticalAlignment='Center'"")}</DockPanel>${seek("" DockPanel.Dock='Top' Margin='14,0,14,14'"")}
      <Grid><TextBlock x:Name='Empty' Style='{StaticResource Small}' FontSize='16' Margin='28,8' Text='@{Nothing here}' Visibility='Collapsed'/><ListBox x:Name='Rows' SelectedIndex='0' Padding='0,0,0,18'><ListBox.ItemTemplate><DataTemplate><DockPanel><StackPanel><DockPanel><TextBlock DockPanel.Dock='Right' FontSize='13.5' Opacity='${light.Dim}' Margin='12,2,0,0' Text='{Binding Value}'/><TextBlock FontWeight='SemiBold' TextTrimming='CharacterEllipsis' Text='{Binding Name}'/></DockPanel><TextBlock Opacity='${light.Dim}' Margin='0,2,0,0' TextTrimming='CharacterEllipsis' Text='{Binding Note}'/></StackPanel></DockPanel></DataTemplate></ListBox.ItemTemplate></ListBox></Grid></DockPanel>
    <ScrollViewer Grid.Column='1' VerticalScrollBarVisibility='Auto'><StackPanel x:Name='Detail' DataContext='{Binding SelectedItem, ElementName=Rows}' Margin='46,0,32,40'><StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,0,0,30'><Button x:Name='Delete' Style='{StaticResource Bare}' Margin='0,0,6,0' ToolTip='@{Delete}'>${icon('trash')}</Button><Button x:Name='Done' Content='${x(done)}'/></StackPanel><TextBlock Style='{StaticResource Title}' FontSize='54' TextWrapping='Wrap' LineHeight='60' LineStackingStrategy='BlockLineHeight' Text='{Binding Name}'/><TextBlock Style='{StaticResource Small}' FontSize='16' Margin='0,12,0,0' Text='{Binding Value}'/><TextBlock FontSize='24' LineHeight='35' Margin='0,28,0,0' MaxWidth='620' HorizontalAlignment='Left' TextWrapping='Wrap' Text='{Binding Text}'/></StackPanel></ScrollViewer>
  </Grid>`; },
    table(){ const need=g.kind.map((k,i)=>Math.max(days[i]?inked(tr('Yesterday')+(timed[i]?' 00.00':''),16,400):0,k==='state'&&due>0?Math.max(...['minute','hour','day'].map(u=>inked(L.told1.replace('%',spanOf(u)[2].replace('%','23')),16))):0,...g.rows.map(v=>Array.isArray(v[i])?Math.max(inked(v[i][0],16,600),inked(v[i][1],13.5)):inked(v[i],16,i===0||end(k)?600:400)),0)+(k==='part'?104:k==='state'?34:end(k)?36:24)), heads=g.cols.map((h,i)=>inked(h,13.5,700)+(end(g.kind[i])?36:20)), size=(k,i)=>{ const n=Math.round(Math.max(need[i],heads[i])); return /money|num|state|part|role/.test(k)?`${n}*' MinWidth='${n}`:n+'*'; }, cols=`<Grid.ColumnDefinitions>${g.kind.map((k,i)=>`<ColumnDefinition Width='${size(k,i)}'/>`).join('')}@@ONE@@<ColumnDefinition Width='44'/></Grid.ColumnDefinitions>`, f=g.kind.findIndex(k=>k==='state'), k0=f<0?g.kind.indexOf('role'):f, picks=grouped(k0>0?g.rows.map(v=>v[k0]):[]);
      at.filter=k0; at.picks=L.picks.length?L.picks:picks; at.g=g; const good=picks.find(s=>tone(s)==='good'), fin=k0>0&&g.kind[k0]==='state'&&at.kind!=='people'?String(spec.done||(watch&&good)||'').trim().toLowerCase():''; at.fin=free?free.word:fin; at.one=free?L.one:!fin?'':fin==='done'?tr('Done'):english?'Mark '+fin:cap(fin); at.out=free?L.out:''; const oneW=at.one?Math.ceil(Math.max(inked(at.one,13.5,600),inked(at.out,13.5,600))+36):0;
      g.cols.forEach((h,k)=>{ if(g.auto[k]) return; form.push({label:h,at:k,of:k===k0?'states':g.kind[k]==='role'&&roles.length>1?'roles':'',num:numsOf.includes(k)}); if(!k&&g.mail) form.push({label:g.mail,at:'mail'}); });
      const c=(k,i)=>{ const b=`{Binding ${days[i]?'Shown':'Cells'}[${i}]}`; return k==='who'?`<StackPanel Grid.Column='${i}' VerticalAlignment='Center'><TextBlock FontWeight='SemiBold' Text='${b}'/>${g.rows.some(v=>Array.isArray(v[0]))?`<TextBlock Style='{StaticResource Small}' Text='{Binding Note}'/>`:''}</StackPanel>`:k==='state'?state(` Grid.Column='${i}'`):k==='part'?`<StackPanel Grid.Column='${i}' Orientation='Horizontal' VerticalAlignment='Center'><ProgressBar Width='76' Maximum='100' Value='{Binding Part, Mode=OneWay}' Margin='0,0,12,0'/><TextBlock Text='${b}'/></StackPanel>`:`<TextBlock Grid.Column='${i}' VerticalAlignment='Center'${end(k)?"" TextAlignment='Right' Margin='0,0,28,0'"":"" Margin='0,0,16,0' TextTrimming='CharacterEllipsis'""}${i===0||end(k)?"" FontWeight='SemiBold'"":k==='text'?"" Foreground='{DynamicResource Soft}'"":''} Text='${b}'/>`; };
      const sorts=picks.length>(watch?0:1), words=sorts?(strip?`<StackPanel x:Name='Filter'>${[tr('All'),...picks].map((s,k)=>`<RadioButton Style='{StaticResource Word}' GroupName='F' Content='${x(cap(s))}'${k?` Tag='${x(s)}'`:"" IsChecked='True'""}/>`).join('')}</StackPanel>`:`<Border DockPanel.Dock='Top' Style='{StaticResource Pick}' Margin='0,18,0,4'><StackPanel x:Name='Filter' Orientation='Horizontal'>${[tr('All'),...picks].map((s,k)=>`<RadioButton GroupName='F' Content='${x(cap(s))}'${k?` Tag='${x(s)}'`:"" IsChecked='True'""}/>`).join('')}</StackPanel></Border>`):'';
      const beside=(menu&&rail?204:0)+(strip?stripW:0); sizes.table[0]=Math.min(1400,Math.max(1160,Math.ceil(need.reduce((a,n,i)=>a+Math.max(n,heads[i]),0)+oneW+44+64+16+beside)));
      const room=sizes.table[0]-beside-64-330;
      const colsOne=cols.replace('@@ONE@@',oneW?`<ColumnDefinition Width='${oneW}'/>`:'');
      return {strip:strip&&sorts?words:'',body:`<DockPanel Margin='32,0,32,22'>
    <DockPanel DockPanel.Dock='Top' LastChildFill='False'>${watch?(()=>{ const all=g.rows.length+' '+String(spec.headline).toLowerCase(), left=room-inked(all,24)-40, z=fit('10 '+watch.word,left,spec.loud?81:54); at.big=z; at.none=Math.min(z,fit(watch.none,left,spec.loud?81:36)); return `<TextBlock Style='{StaticResource Title}' FontSize='${z}' LineHeight='${(z*1.12).toFixed(0)}' LineStackingStrategy='BlockLineHeight' VerticalAlignment='Bottom' Margin='-3,0,16,-4'><Run x:Name='Watched'/><Run FontSize='24' Text='  '/><Run x:Name='Count' FontFamily='Segoe UI Variable Text, Segoe UI' FontSize='24' FontWeight='Normal' Foreground='{DynamicResource Soft}'/></TextBlock>`; })():title(spec.headline,fit(spec.headline,room,spec.loud?81:36),spec.loud?"" VerticalAlignment='Bottom' Margin='-3,0,16,-4'"":"" VerticalAlignment='Center' Margin='-1,0,16,0'"")}${add("" DockPanel.Dock='Right' VerticalAlignment='Bottom'"")}${seek("" DockPanel.Dock='Right' Width='230' Margin='0,0,10,0' VerticalAlignment='Bottom'"")}</DockPanel>
    ${strip?'':words}
    <Grid DockPanel.Dock='Top' Margin='0,14,0,0'>${colsOne}${g.cols.map((h,i)=>`<Button Grid.Column='${i}' Style='{StaticResource Head}' HorizontalAlignment='${end(g.kind[i])?'Right':'Left'}'${end(g.kind[i])?"" Margin='0,0,28,0'"":''} Uid='${i}' Content='${x(h)}'/>`).join('')}</Grid>
${watch?'':`    <Border DockPanel.Dock='Bottom' BorderBrush='{DynamicResource Ink}' BorderThickness='0,1,0,0' Padding='0,14,0,0'><TextBlock x:Name='Count' FontWeight='SemiBold'/></Border>
`}    <Grid Margin='0,0,-16,0'><TextBlock x:Name='Empty' Style='{StaticResource Title}' Margin='0,28' Text='@{Nothing found}' Visibility='Collapsed'/><ListBox x:Name='Rows' Margin='-12,0,0,0' Padding='0,0,6,0' SelectionMode='Extended' ItemContainerStyle='{StaticResource Ruled}' ScrollViewer.VerticalScrollBarVisibility='Visible'><ListBox.ItemTemplate><DataTemplate><Grid MinHeight='${g.rows.some(v=>Array.isArray(v[0]))?64:54}'>${colsOne}${g.kind.map(c).join('')}${at.one?`<Button Grid.Column='${g.kind.length}' Style='{StaticResource Quiet}' Tag='one' Content='${x(at.one)}' Visibility='{Binding Open}' MinHeight='36' Padding='14,0' FontSize='13.5' Margin='0,0,8,0' HorizontalAlignment='${at.out?'Stretch':'Left'}' VerticalAlignment='Center'/>`:''}${at.out?`<Button Grid.Column='${g.kind.length}' Style='{StaticResource Quiet}' Tag='out' Content='${x(at.out)}' Visibility='{Binding Home}' MinHeight='36' Padding='14,0' FontSize='13.5' Margin='0,0,8,0' HorizontalAlignment='Stretch' VerticalAlignment='Center'/>`:''}<Button Grid.Column='${g.kind.length+(at.one?1:0)}' Style='{StaticResource Bare}' Tag='menu' ToolTip='@{More options}'>${icon('more')}</Button></Grid></DataTemplate></ListBox.ItemTemplate></ListBox></Grid>
  </DockPanel>`}; },
    dashboard(){ const [a,...rest]=(groups[0]||{items:[first]}).items, views=(spec.columns||[]).slice(0,4), has=(spec.points||[]).length>2; n0++;
      const others=`<${strip?'StackPanel':'UniformGrid Rows=\'1\' Margin=\'0,34,0,0\''}>${rest.slice(0,4).map(i=>`<StackPanel Margin='0,0,16,${strip?28:0}'>${title(i.price,strip?fit(i.price,stripW-78,54):fit(i.price,220,36))}<TextBlock Margin='0,4,0,0' Text='${x(i.name)}'/>${i.note?`<TextBlock FontSize='13.5' Opacity='${light.Dim}' Margin='0,2,0,0' TextWrapping='Wrap' Text='${x(i.note)}'/>`:''}</StackPanel>`).join('')}</${strip?'StackPanel':'UniformGrid'}>`;
      return {strip:strip&&rest.length?others:'',body:`<ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel Margin='32,0,32,32'>
    <DockPanel LastChildFill='False'>${title(spec.headline,36,"" VerticalAlignment='Center'"")}${views.length>1?pick(views,0,'Period',"" DockPanel.Dock='Right'""):''}</DockPanel>
    ${big('Figure',182,"" Margin='-6,20,0,8'"")}<StackPanel Orientation='Horizontal'><TextBlock x:Name='Label' FontSize='24' Text='${x(a.name)}'/><TextBlock FontSize='24' Foreground='{DynamicResource Soft}' Margin='18,0,0,0' Text='${x(a.note)}'/></StackPanel>
    ${has&&spec.curve?`<DockPanel Margin='0,40,0,0'><TextBlock x:Name='At' DockPanel.Dock='Right' FontWeight='SemiBold'/><TextBlock Text='${x(spec.curve)}'/></DockPanel>`:''}${has?`<Grid x:Name='Curve' Height='200' Margin='0,${spec.curve?16:26},0,0' Background='Transparent'/>`:''}${rest.length&&!strip?others:''}
    ${groups.slice(1,3).length?`<UniformGrid Rows='1' Margin='0,46,0,0'>${groups.slice(1,3).map((t,k)=>`<StackPanel Margin='${k?'22,0,0,0':'0,0,22,0'}'>${title(t.title,24,"" Margin='0,0,0,12'"")}${t.items.slice(0,6).map(i=>`<Border BorderBrush='{DynamicResource Line}' BorderThickness='0,1,0,0' Padding='0,12'><DockPanel><TextBlock DockPanel.Dock='Right' FontWeight='SemiBold' VerticalAlignment='Center' Text='${x(i.price)}'/><StackPanel><TextBlock FontWeight='SemiBold' Text='${x(i.name)}'/>${i.note?small(x(i.note),"" Margin='0,2,0,0'""):''}</StackPanel></DockPanel></Border>`).join('')}</StackPanel>`).join('')}</UniformGrid>`:''}
  </StackPanel></ScrollViewer>`}; },
    settings(){ return `<ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel Margin='32,0,32,40'>${title(spec.headline,fit(spec.headline,620,spec.loud?81:36),"" Margin='-2,0,0,0'"")}
${groups.map((t,k)=>`    <Grid Margin='0,${k?46:34},0,0'><Grid.ColumnDefinitions><ColumnDefinition Width='${menu&&rail?150:200}'/><ColumnDefinition/></Grid.ColumnDefinitions>${title(t.title,24,"" Margin='0,14,16,0' VerticalAlignment='Top'"")}<StackPanel Grid.Column='1' MaxWidth='660' HorizontalAlignment='Stretch'>
${t.items.map(i=>`      <DockPanel MinHeight='62'>${control(i,own)}<StackPanel VerticalAlignment='Center' Margin='0,8,24,8'><TextBlock TextWrapping='Wrap' Text='${x(i.name)}'/>${i.note?`<TextBlock Style='{StaticResource Small}' TextWrapping='Wrap' Margin='0,2,0,0' Text='${x(i.note)}'/>`:''}</StackPanel></DockPanel>`).join('\n')}</StackPanel></Grid>`).join('\n')}
  </StackPanel></ScrollViewer>`; },
    tool(){ const given=(groups.length>1?groups[0].items:all.slice(0,-1)), out=(groups.length>1?groups.slice(1).flatMap(t=>t.items):all.slice(-1)), a=out[0]||{name:'',price:'0',note:''}; at.given=[]; at.out=out;
      const row=i=>{ const v=(i.price||'').trim(), m=/^(-?\d[\d\s]*(?:[.,]\d+)?)\s*([^\d(]*?)\s*\((-?\d[\d\s]*(?:[.,]\d+)?)\s*(?:to|-|\u2013)\s*(\d[\d\s]*(?:[.,]\d+)?)\)$/.exec(v), id=own(i.name), num=s=>parseFloat(s.replace(/\s/g,'').replace(',','.')); at.given.push([i.name,id,m?'slide':/^(on|off)$/i.test(v)?'switch':v.split('/').length>1?'pick':'text',m?m[2]:'']);
        if(m){ const lo=num(m[3]), hi=num(m[4]), dot=/[.,]\d/.test(m[1])?.1:hi-lo>2000?100:hi-lo>200?10:1; return `<StackPanel Margin='0,0,0,26'><DockPanel><TextBlock x:Name='${id}Value' DockPanel.Dock='Right' FontSize='24' FontWeight='SemiBold'/><TextBlock VerticalAlignment='Center' Text='${x(i.name)}'/></DockPanel><Slider x:Name='${id}' Margin='0,8,0,0' Minimum='${lo}' Maximum='${hi}' Value='${num(m[1])}' SmallChange='${dot}' LargeChange='${dot*10}' TickFrequency='${dot}' IsSnapToTickEnabled='True' AutomationProperties.Name='${x(i.name)}'/></StackPanel>`; }
        return `<DockPanel MinHeight='62' Margin='0,0,0,10'>${control(i,()=>id)}<TextBlock VerticalAlignment='Center' Text='${x(i.name)}'/></DockPanel>`; };
      return `<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='1.25*'/></Grid.ColumnDefinitions>
    <ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel Margin='32,0,40,32'>${title(spec.headline,spec.loud?54:36,"" Margin='-2,0,0,28'"")}${given.map(row).join('')}${spec.button?`<Button x:Name='Go' Content='${x(act)}' HorizontalAlignment='Left' Margin='0,8,0,0'/>`:''}</StackPanel></ScrollViewer>
    <Border Grid.Column='1' x:Name='Result' Background='{DynamicResource Strip}' Margin='0,-${lead},0,0' TextElement.Foreground='{DynamicResource StripInk}'><StackPanel Margin='46,40' VerticalAlignment='Center'>${big('Figure',fit(a.price,450,122))}<TextBlock x:Name='Label' FontSize='24' Margin='0,14,0,0' Text='${x(a.name)}'/>${a.note?`<TextBlock Opacity='${light.Dim}' Margin='0,4,0,0' Text='${x(a.note)}'/>`:''}
      ${out.slice(1,6).map((i,k)=>`<Border BorderBrush='{DynamicResource StripLine}' BorderThickness='0,1,0,0' Margin='0,${k?0:34},0,0' Padding='0,16'><DockPanel><TextBlock x:Name='Out${k+2}' DockPanel.Dock='Right' FontWeight='SemiBold' Text='${x(i.price)}'/><TextBlock Text='${x(i.name)}'/></DockPanel></Border>`).join('')}</StackPanel></Border>
  </Grid>`; }
  };
  const made=B[use](), side=made.strip||'', inner=made.body||made, [w,h]=sizes[use];
  const brand=(size,o)=>title(spec.name,size,o), entries=(o,panel)=>`<ListBox x:Name='Menu' ItemContainerStyle='{StaticResource Entry}'${o}>${panel?`<ListBox.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation='Horizontal'/></ItemsPanelTemplate></ListBox.ItemsPanel>`:''}</ListBox>`;
  const over=side||use==='tool'?"" Tag='StripInk'"":'';
  const XMLNS=`xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'`;
  const sheet=side?`<Grid ${XMLNS}${over}><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='${stripW}'/></Grid.ColumnDefinitions>
  <Grid Margin='0,${lead},0,0'>${inner}</Grid>
  <Border Grid.Column='1' Background='{DynamicResource Strip}' Padding='30,92,24,24' TextElement.Foreground='{DynamicResource StripInk}'>${side}</Border>
</Grid>`:`<Grid ${XMLNS}${over}><Grid Margin='0,${lead},0,0'>${inner}</Grid></Grid>`;
  const body=`<Grid x:Name='All'>
  ${menu&&rail?`<Grid.ColumnDefinitions><ColumnDefinition x:Name='Rail' Width='204'/><ColumnDefinition/></Grid.ColumnDefinitions>
  <Border Background='{DynamicResource Side}'><DockPanel Margin='12,20,12,12'>${brand(24,"" DockPanel.Dock='Top' Margin='14,0,8,26' TextTrimming='None' TextWrapping='Wrap' Foreground='{DynamicResource SideInk}'"")}${entries('')}</DockPanel></Border>
  <Grid x:Name='Page' Grid.Column='1'/>`:menu?`<Grid x:Name='Page'/>
  <StackPanel Orientation='Horizontal' HorizontalAlignment='Left' VerticalAlignment='Top' Height='60' Margin='32,26,0,0'>${brand(24,"" VerticalAlignment='Center' Margin='0,0,34,0'"")}${entries("" VerticalAlignment='Center'"",true)}</StackPanel>`:use==='focus'?`<Grid x:Name='Page'/>
  ${brand(24,"" HorizontalAlignment='Left' VerticalAlignment='Top' Margin='32,49,0,0'"")}`:`<Grid x:Name='Page'/>`}
  <StackPanel Grid.ColumnSpan='2' Orientation='Horizontal' HorizontalAlignment='Right' VerticalAlignment='Top'><Button x:Name='Min' Style='{StaticResource Caption}' Tag='M1 6.5H11' ToolTip='@{Minimize}'/><Button x:Name='Max' Style='{StaticResource Caption}' Tag='M1.5 1.5H10.5V10.5H1.5Z' ToolTip='@{Maximize}'/><Button x:Name='Shut' Style='{StaticResource Caption}' Tag='M1.5 1.5L10.5 10.5M10.5 1.5L1.5 10.5' ToolTip='@{Close}'/></StackPanel>
  <Border x:Name='Toast' Grid.ColumnSpan='2' HorizontalAlignment='Center' VerticalAlignment='Bottom' Margin='0,0,0,${use==='table'&&!watch?72:26}' Padding='22,0,6,0' Height='52' CornerRadius='${r+4}' Background='{DynamicResource Ink}' Opacity='0' IsHitTestVisible='False' TextElement.Foreground='{DynamicResource OnInk}'><Border.RenderTransform><TranslateTransform Y='20'/></Border.RenderTransform><StackPanel Orientation='Horizontal'><TextBlock x:Name='Said' FontWeight='SemiBold' VerticalAlignment='Center' Margin='0,0,16,0'/><Button x:Name='Undo' Content='@{Undo}' MinHeight='38' Padding='16,0' VerticalAlignment='Center' Background='{DynamicResource Wash}' Foreground='{DynamicResource OnInk}'/></StackPanel></Border>
</Grid>`;
  const NAMES=['Ground','Raised','RaisedInk','Field','Ink','OnInk','Soft','Faint','Line','Fill','FillMore','Flat','OnFlat','Press','OnPress','Side','SideInk','Strip','StripInk','StripLine','Off','Wash','Good','Warn','Bad','OnBad'], arr=t=>NAMES.map(k=>`""${t[k]}""`).join(', ');
  const id=(String(spec.name).normalize('NFKD').replace(/[^A-Za-z0-9 ]/g,'').split(' ').filter(Boolean).map(s=>s[0].toUpperCase()+s.slice(1)).join('')||'Program').replace(/^(\d)/,'P$1');
  const mood=s=>tone(String(s||'').toLowerCase())||'', stateOf=i=>((i.marks||[])[0]||['',''])[1], show=use==='table'?g.rows.map(v=>({cells:v.map((c,k)=>days[k]?dayOf(c):Array.isArray(c)?c[0]:c),note:Array.isArray(v[0])?v[0][1]:'',state:at.filter>0?v[at.filter]:''})):all.map(i=>({cells:[i.name,i.price,i.note],state:stateOf(i),text:(i.body||[]).join('\n\n')}));
  const pts=(spec.points||[]).map(p=>Array.isArray(p)?[String(p[0]),+p[1]]:['',+p]);
  const item=v=>`                new Item(new[] { ${v.cells.map(q).join(', ')} }, ${q(cap(v.state||''))}, ${q(mood(v.state))}${v.note?`, ${q(v.note)}`:v.text?`, null, ${q(v.text)}`:''})`;
  const rows=/x:Name='Rows'/.test(sheet), many=String(spec.headline).toLowerCase(), one=SOLO(many), counted=n=>!english?put('% in total',n):one===many?`${n} + ${q(' '+many)}`:`${n} + (${n} == 1 ? ${q(' '+one)} : ${q(' '+many)})`;
  const wire={
    focus:`            Action refresh = delegate
            {
                first.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Hidden;
                if (items.Count > 0)
                {
                    ((TextBlock)page.FindName(""Name"")).Text = items[0].Name;
                    TextBlock unit = (TextBlock)page.FindName(""Unit"");
                    unit.Text = items[0].Unit;
                    ((TextBlock)page.FindName(""Note"")).Text = items[0].Note;
                    Look.Roll(figure, items[0].Big);
                    Look.Level(figure, unit);
                }
                view.Refresh();
            };
            view.Filter = delegate(object o) { return items.IndexOf((Item)o) > 0; };
            Action<Item> remove = delegate(Item i)
            {
                int at = items.IndexOf(i);
                Look.Leave(rows.ItemContainerGenerator.ContainerFromItem(i) as FrameworkElement, delegate { items.Remove(i); refresh(); });
                Look.Tell(window, ${put('% removed','i.Name')}, delegate { items.Insert(Math.Min(at, items.Count), i); refresh(); });
            };
            ((Button)page.FindName(""Gone"")).Click += delegate { if (items.Count > 0) remove(items[0]); };
            rows.AddHandler(Button.ClickEvent, new RoutedEventHandler(delegate(object s, RoutedEventArgs e) { Button b = e.OriginalSource as Button; if (b != null && Equals(b.Tag, ""remove"")) remove((Item)b.DataContext); }));
            refresh();
`,
    list:`            TextBlock empty = (TextBlock)page.FindName(""Empty"");
            FrameworkElement detail = (FrameworkElement)page.FindName(""Detail"");
            Action refresh = delegate { view.Refresh(); empty.Visibility = rows.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed; if (rows.SelectedItem == null && rows.Items.Count > 0) rows.SelectedIndex = 0; detail.Visibility = rows.SelectedItem == null ? Visibility.Hidden : Visibility.Visible; };
            view.Filter = delegate(object o) { return ((Item)o).Has(search.Text); };
            search.TextChanged += delegate { refresh(); };
            Action<string> leave = delegate(string word)
            {
                Item i = rows.SelectedItem as Item;
                if (i == null) return;
                int at = items.IndexOf(i), row = rows.SelectedIndex;
                Look.Leave(rows.ItemContainerGenerator.ContainerFromItem(i) as FrameworkElement, delegate { items.Remove(i); rows.SelectedIndex = Math.Min(row, rows.Items.Count - 1); refresh(); });
                Look.Tell(window, word.Replace(""%"", i.Name), delegate { items.Insert(Math.Min(at, items.Count), i); rows.SelectedItem = i; refresh(); });
            };
            ((Button)page.FindName(""Done"")).Click += delegate { leave(${q('% '+done.toLowerCase())}); };
            ((Button)page.FindName(""Delete"")).Click += delegate { leave(""@{% deleted}""); };
            rows.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Delete) leave(""@{% deleted}""); };
            refresh();
`,
    table:()=>`            TextBlock empty = (TextBlock)page.FindName(""Empty"")${watch?`;
            System.Windows.Documents.Run watched = (System.Windows.Documents.Run)page.FindName(""Watched""), count = (System.Windows.Documents.Run)page.FindName(""Count"");
            view.CustomSort = new UpFront(items);
`:`, count = (TextBlock)page.FindName(""Count"");
`}            string state = """";
            Action refresh = delegate
            {
                view.Refresh();
                empty.Visibility = rows.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
${watch?`                int hot = 0;
                foreach (Item i in items) if (i.Watched) hot++;
                watched.Text = hot == 0 ? ${q(watch.none)} : hot + ${q(' '+low(watch.word))};
${at.none<at.big?`                watched.FontSize = hot == 0 ? ${at.none} : ${at.big};
`:''}                count.Text = ${counted('items.Count')};
`:`                count.Text = ${counted('rows.Items.Count')};
`}            };
            view.Filter = delegate(object o) { Item i = (Item)o; return i.Has(search.Text) && (state.Length == 0 || ${watch?`(state == ${q(watch.word.toLowerCase())} ? i.Watched : ${due>0?'!i.Watched && i.Said':'i.State'}.Equals(state, StringComparison.CurrentCultureIgnoreCase))`:'i.State.Equals(state, StringComparison.CurrentCultureIgnoreCase)'}); };
            search.TextChanged += delegate { refresh(); };
${at.picks.length>1?`            foreach (RadioButton b in ((StackPanel)page.FindName(""Filter"")).Children) b.Checked += delegate(object s, RoutedEventArgs e) { state = (string)((RadioButton)s).Tag ?? """"; refresh(); };
`:''}            foreach (Button b in Look.Find<Button>(page))
            {
                int k;
                if (!int.TryParse(b.Uid, out k)) continue;
                b.Click += delegate(object s, RoutedEventArgs e)
                {
                    Button me = (Button)s;
                    ByCell now = view.CustomSort as ByCell;
                    bool up = !Equals(me.Tag, ""on"") || now == null || !now.Up;
                    foreach (Button o in Look.Find<Button>(page)) if (o.Uid.Length > 0) o.Tag = o == me ? ""on"" : null;
                    view.CustomSort = new ByCell(int.Parse(me.Uid), up);
                };
            }
            Action<List<Item>> remove = delegate(List<Item> gone)
            {
                List<int> at = gone.ConvertAll(delegate(Item i) { return items.IndexOf(i); });
                foreach (Item one in gone) { Item i = one; Look.Leave(rows.ItemContainerGenerator.ContainerFromItem(i) as FrameworkElement, delegate { items.Remove(i); refresh(); }); }
                Look.Tell(window, ${put('% deleted',english?`(gone.Count == 1 ? gone[0].${nm} : gone.Count + ${q(' '+many)})`:`(gone.Count == 1 ? gone[0].${nm} : gone.Count.ToString())`)}, delegate { for (int k = 0; k < gone.Count; k++) items.Insert(Math.Min(at[k], items.Count), gone[k]); refresh(); });
            };
${at.one?`            Action<Item> finish = delegate(Item i)
            {
                Item made = i.As(${q(cap(at.fin))});
                items[items.IndexOf(i)] = made;
                refresh();
                Look.Tell(window, made.${nm} + ${q(': '+(free?low(spec.done||tr('Returned')):at.fin))}, delegate { items[items.IndexOf(made)] = i; refresh(); });
            };
`:''}            rows.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Delete && rows.SelectedItems.Count > 0) remove(new List<Item>(System.Linq.Enumerable.Cast<Item>(rows.SelectedItems))); };
            string[] heads = { ${form.map(f=>q(f.label)).join(', ')} }${at.filter>0?`, states = { ${at.picks.map(s=>q(cap(s))).join(', ')} }`:''}${form.some(f=>f.of==='roles')?`, roles = { ${roles.map(q).join(', ')} }`:''};
            Action<Item${free?', bool':''}> change = delegate(Item i${free?', bool give':''})
            {
                string[] was = i == null ? new${form.some(f=>days[f.at]||f.of)?`[] { ${form.map(f=>days[f.at]?free&&free.none.includes(f.at)?'""""':timed[f.at]?'Look.Moment(DateTime.Now)':'Look.Today':f.of==='states'?q(cap(free?free.word:fresh(at.picks,String(spec.done||'').toLowerCase()))):f.of==='roles'?q(usual(roles,f.at,g.rows)||''):'""""').join(', ')} }`:` string[${form.length}]`} : new[] { ${form.map(f=>f.at==='mail'?'i.Note':`i.Cells[${f.at}]`).join(', ')} };
${free?`                if (give)
                {
                    long quarter = TimeSpan.TicksPerMinute * 15;
                    DateTime then = new DateTime((DateTime.Now.AddMinutes(${L.span}).Ticks + quarter - 1) / quarter * quarter);
${form.map((f,k)=>f.at===at.filter?`                    was[${k}] = ${q(cap(L.running)||cap(L.out))};`:f.at===L.till?`                    was[${k}] = ${timed[f.at]?'Look.Moment(then)':'Look.Iso(then)'};`:f.at===L.from&&days[f.at]?`                    was[${k}] = ${timed[f.at]?'Look.Moment(DateTime.Now)':'Look.Today'};`:'').filter(Boolean).join('\n')}
                }
`:''}${free?`                Func<int, string[]> choices = delegate(int k) { return ${form.map((f,k)=>f.of?`k == ${k} ? ${f.of} : `:days[f.at]?`k == ${k} ? Look.${timed[f.at]?'Moments':'Days'} : `:'').join('')}null; };
                string[] now;
                if (give)
                {
                    int[] some = { ${form.map((f,k)=>L.asked.includes(f.at)?k:'').filter(String).join(', ')} };
                    string[] said = Look.Ask(window, i.${nm}, ${q(L.out)}, Array.ConvertAll(some, delegate(int k) { return heads[k]; }), Array.ConvertAll(some, delegate(int k) { return was[k]; }), delegate(int k) { return choices(some[k]); }, null);
                    if (said == null) return;
                    now = (string[])was.Clone();
                    for (int k = 0; k < some.Length; k++) now[some[k]] = said[k];
                }
                else now = `:'                string[] now = '}Look.Ask(window, i == null ? ${q(free?tr('Add'):act)} : i.${nm}, ""@{Save}"", heads, was, ${free?'choices':form.some(f=>f.of)?`delegate(int k) { return ${form.map((f,k)=>f.of?`k == ${k} ? ${f.of} : `:'').join('')}null; }`:'null'}, delegate(string[] v) { ${form.some(f=>f.num)?`foreach (int k in new[] { ${form.map((f,k)=>f.num?k:'').filter(String).join(', ')} }) if (v[k].Length > 0 && double.IsNaN(Item.Number(v[k]))) return k; `:''}return v[0].Length == 0 ? 0 : -1; });
                if (now == null) return;
                string[] cells = { ${g.cols.map((h,k)=>{ const n=form.findIndex(f=>f.at===k); if(n>=0) return form[n].num?`Item.Alike(items, ${k}, now[${n}])`:`now[${n}]`; const v=g.auto[k]===true?'DateTime.Now.ToString(""HH:mm"")':q(g.auto[k]||''); return /update|change|check|edit|modif|tarkist|muutet|p\u00e4ivit|ge\u00e4nd|aktual/i.test(h)?v:`i == null ? ${v} : i.Cells[${k}]`; }).join(', ')} };
                Item made = new Item(cells, ${at.filter>0?`cells[${at.filter}]`:'""""'}, ${at.filter>0?`Look.Mood(cells[${at.filter}])`:'""""'}, ${g.mail?'now[1]':'i == null ? null : i.Note'});
${spec.invented?`                List<Item> gone = i == null ? clear() : new List<Item>();
`:''}                if (i == null) items.Insert(0, made); else items[items.IndexOf(i)] = made;
                refresh();
                rows.ScrollIntoView(made);
                Look.Arrive(rows.ItemContainerGenerator.ContainerFromItem(made) as FrameworkElement);
                Look.Tell(window, ${free?`give ? made.${nm} + ${q(': '+low(L.running||L.out))} : `:''}i != null ? ${put('% saved',`made.${nm}`)} : ${spec.invented?`gone.Count > 0 ? ${put('% added, the examples are gone',`made.${nm}`)} : `:''}${put('% added',`made.${nm}`)}, delegate { if (i == null) items.Remove(made); else items[items.IndexOf(made)] = i; ${spec.invented?'if (gone.Count > 0) { foreach (Item old in gone) items.Add(old); invented = true; } ':''}refresh(); });
            };
            rows.AddHandler(Button.ClickEvent, new RoutedEventHandler(delegate(object s, RoutedEventArgs e)
            {
                Button b = e.OriginalSource as Button;
${at.one?`                if (b != null && Equals(b.Tag, ""one"")) { finish((Item)b.DataContext); return; }
`:''}${free?`                if (b != null && Equals(b.Tag, ""out"")) { change((Item)b.DataContext, true); return; }
`:''}                if (b == null || !Equals(b.Tag, ""menu"")) return;
                Item i = (Item)b.DataContext;
                Look.Menu(b, new Dictionary<string, Action> { { ""@{Change}"", delegate { change(i${free?', false':''}); } }, { ""@{Delete}"", delegate { remove(new List<Item> { i }); } } });
            }));
            rows.MouseDoubleClick += delegate { if (rows.SelectedItem != null) change((Item)rows.SelectedItem${free?', false':''}); };
            refresh();
${due>0?`            Func<string> signs = delegate { string s = """"; foreach (Item i in items) s += i.State + ""|"" + string.Join(""|"", i.Shown) + ""\\n""; return s; };
            string seen = signs();
            DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            clock.Tick += delegate
            {
                string now = signs();
                if (now == seen) return;
                seen = now;
                foreach (Item i in items) if (i.Late) i.Front = true;
                refresh();
            };
            clock.Start();
`:''}`
  };
  const lets=[...sheet.matchAll(/x:Name='(Figure|First)'/g)].map(m=>m[1]), pascal=(s,d)=>(String(s).normalize('NFKD').replace(/[^A-Za-z0-9 ]/g,'').split(' ').filter(Boolean).map(w=>w[0].toUpperCase()+w.slice(1)).join('')||d).replace(/^(\d)/,'P$1');
  let own1=pascal(at.entry||spec.headline,'Main'); if(/^(Program|View|Look|Curve|Item|Window|Page|Application|Style|Brush|Button|Grid|Border|Control|Action|System|Console|Convert|Environment|File|Path|Table|List|Image)$/.test(own1)||own1===id) own1+='Page';
  const uses=`using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ${id}
{
`;
  const icon0=[light.Side,light.Strip,light.Flat,light.Press].filter(c=>/^#[0-9a-f]{6}$/i.test(c)).map(c=>{ const v=[1,3,5].map(i=>parseInt(c.slice(i,i+2),16)); return {c,v,s:Math.max(...v)-Math.min(...v)}; }).sort((a,b)=>b.s-a.s)[0]||{c:'#0a0a0b',v:[10,10,11]};
  const badge=()=>{ const g=spec.sign, [a,b,c]=icon0.v.map(n=>{ n/=255; return n<=.04045?n/12.92:((n+.055)/1.055)**2.4; }), ink=.2126*a+.7152*b+.0722*c>.32?'#0a0a0b':'#ffffff';
    return [16,20,24,32,40,48,64,256].map(s=>{ const e=document.createElement('canvas'); e.width=e.height=s; const d=e.getContext('2d'); d.fillStyle=icon0.c; d.beginPath(); d.roundRect(0,0,s,s,s*.22); d.fill(); if(g){ const k=s*(s<33?.72:.66)/Math.max(g.w,g.h); d.translate(s/2-(g.x+g.w/2)*k,s/2-(g.y+g.h/2)*k); d.scale(k,k); d.fillStyle=ink; d.fill(new Path2D(g.d)); } return {s,d:e.toDataURL('image/png').split(',')[1]}; }); };
  const lines=uses.replace(/using (System.Runtime.InteropServices|System.Windows.Interop|System.Windows.Media.Animation|System.Windows.Shapes|System.Windows.Shell|Microsoft.Win32);\n/g,'');
  const deep=s=>s.replace(/^(?=.)/gm,'    ');
  const models=`${rows?`    public sealed class Item
    {
        public string[] Cells { get; private set; }
${due>0?`        public string Said { get; private set; }
        readonly string mood;
`:`        public string State { get; private set; }
        public string Tone { get; private set; }
`}        readonly string note, text;
${use==='table'&&watch?`        public bool Front;
${due>0?`        public DateTime Place;
`:''}`:''}
        public Item(string[] cells, string state = """", string tone = """", string note = null, string text = null) { Cells = cells; ${due>0?'Said = state; mood = tone;':'State = state; Tone = tone;'} this.note = note; this.text = text;${use==='table'&&watch?` Front = Watched;${due>0?' Place = Resting ? DateTime.MaxValue : End;':''}`:''} }

        public static Item Read(string[] v) { return v.Length < 5 ? null : new Item(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Skip(v, 4)), v[0], v[1], v[2].Length == 0 ? null : v[2], v[3].Length == 0 ? null : v[3]); }

        public string[] Write()
        {
            List<string> l = new List<string> { ${due>0?'Said ?? """", mood ?? """"':'State ?? """", Tone ?? """"'}, note ?? """", text ?? """" };
            l.AddRange(Cells);
            return l.ToArray();
        }

${days.some(Boolean)?`        public string[] Shown { get { return Array.ConvertAll<string, string>(Cells, Look.Day); } }

`:''}        public string Name { get { return Cells[0]; } }
${nm==='Title'?`        public string Title { get { return Cells[1].Length > 0 ? Cells[0] + "", "" + Cells[1] : Cells[0]; } }
`:''}        public string Value { get { return Cells.Length > 1 ? Cells[1] : """"; } }
        public string Note { get { return note ?? (Cells.Length > 2 ? Cells[2] : """"); } }
        public string Text { get { return text ?? Note; } }
        public string Big { get { int i = Value.IndexOf(' '); return i < 0 ? Value : Value.Substring(0, i); } }
        public string Unit { get { int i = Value.IndexOf(' '); return i < 0 ? """" : Value.Substring(i + 1); } }
        public double Part { get { foreach (string c in Cells) if (c.EndsWith(""%"")) return Number(c); return 0; } }

${due>0?`        static readonly string[] Rests = { ${L.rests.map(q).join(', ')} };

        public bool Resting { get { return Array.IndexOf(Rests, (Said ?? """").ToLower()) >= 0; } }

        public DateTime End
        {
            get
            {
                DateTime d;
                if (!Look.Dated(Cells[${due}], out d)) return DateTime.MaxValue;
                return Cells[${due}].Length > 10 ? d : d.AddDays(1).AddSeconds(-1);
            }
        }

        public bool Late { get { return !Resting && End < DateTime.Now; } }
        public string Tone { get { return Late ? ""bad"" : Said.Length > 0 || End == DateTime.MaxValue ? mood : (End - DateTime.Now).TotalDays < 2 ? ""warn"" : """"; } }

        public string State
        {
            get
            {
                if (Resting || End == DateTime.MaxValue || !Late && Said.Length > 0) return Said;
                TimeSpan gap = Late ? DateTime.Now - End : End - DateTime.Now;
                int days = Math.Abs((End.Date - DateTime.Today).Days);
                string far = Cells[${due}].Length < 11 || gap.TotalDays >= 1 ? Look.Many(days, ${spanOf('day').map(q).join(', ')}) : gap.TotalHours >= 1 ? Look.Many((int)gap.TotalHours, ${spanOf('hour').map(q).join(', ')}) : Look.Many(Math.Max(1, (int)gap.TotalMinutes), ${spanOf('minute').map(q).join(', ')});
                return Late ? ${q(L.told1)}.Replace(""%"", far) : ${english?'days == 0 ? ""Due today"" : ""Due in "" + far':'days < 2 ? Look.Day(Cells['+due+']) : far'};
            }
        }

`:''}${watch?`        public bool Watched { get { return ${due>0?'Late || ':''}System.Text.RegularExpressions.Regex.IsMatch(State ?? """", @""(?<!\\p{L})${watch.word.replace(/[.*+?^${}()|[\]\\""]/g,'\\$&')}(?!\\p{L})"", System.Text.RegularExpressions.RegexOptions.IgnoreCase); } }

`:''}${at.one?`        public Visibility Open { get { return ${free?`Home == Visibility.Visible`:`${spec.done?'':'!Watched || '}${due>0?'mood':'Tone'} == ""good"" || ${due>0?'Said':'State'}.Equals(${q(at.fin)}, StringComparison.CurrentCultureIgnoreCase)`} ? Visibility.Hidden : Visibility.Visible; } }

${free?`        public Visibility Home { get { return ${due>0?'Said':'State'}.Equals(${q(free.word)}, StringComparison.CurrentCultureIgnoreCase) ? Visibility.Visible : Visibility.Hidden; } }

`:''}        public Item As(string state)
        {
            string[] c = (string[])Cells.Clone();
            c[${at.filter}] = state;
${free?`            foreach (int k in new[] { ${free.none.join(', ')} }) c[k] = """";
`:''}            return new Item(c, state, Look.Mood(state), note, text)${watch?` { Front = Front${due>0?', Place = Place':''} }`:''};
        }

`:''}        public override string ToString() { return string.Join("", "", Array.FindAll(${days.some(Boolean)?'Shown':'Cells'}, delegate(string c) { return c.Length > 0; })); }

        public bool Has(string words) { return (string.Join("" "", ${days.some(Boolean)?'Shown':'Cells'}) + "" "" + ${due>0?'State + "" "" + ':''}Note).IndexOf(words.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0; }

        public static double Number(string s)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (char c in s ?? """") { if (char.IsDigit(c) || c == '-' && b.Length == 0) b.Append(c); else if ((c == '.' || c == ',') && b.Length > 0) b.Append('.'); else if (b.Length > 0 && !char.IsWhiteSpace(c)) break; }
            double v;
            return double.TryParse(b.ToString().TrimEnd('.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : double.NaN;
        }
${numsOf.length?`
        public static string Alike(IEnumerable<Item> all, int at, string typed)
        {
            char[] digits = ""0123456789"".ToCharArray();
            if (typed.Length == 0 || typed.Trim(""0123456789 .,-"".ToCharArray()).Length > 0) return typed;
            foreach (Item i in all)
            {
                string like = i.Cells[at];
                int from = like.IndexOfAny(digits), to = like.LastIndexOfAny(digits) + 1;
                if (from >= 0) return like.Substring(0, from) + Look.Say(Number(typed), System.Text.RegularExpressions.Regex.IsMatch(like, @""[.,]\\d\\d(\\D|$)"") ? 2 : -1) + like.Substring(to);
            }
            return typed;
        }
`:''}    }

${use==='table'&&watch?`    sealed class UpFront : System.Collections.IComparer
    {
        readonly IList<Item> all;

        public UpFront(IList<Item> all) { this.all = all; }

        public int Compare(object a, object b)
        {
            Item x = (Item)a, y = (Item)b;
            if (x.Front != y.Front) return x.Front ? -1 : 1;
${due>0?`            if (x.Place != y.Place) return x.Place.CompareTo(y.Place);
`:''}            return all.IndexOf(x).CompareTo(all.IndexOf(y));
        }
    }

`:''}${use==='table'?`    sealed class ByCell : System.Collections.IComparer
    {
        readonly int at;
        public readonly bool Up;

        public ByCell(int at, bool up) { this.at = at; Up = up; }

        public int Compare(object a, object b)
        {
            string x = ((Item)a).Cells[at], y = ((Item)b).Cells[at];
            double n = Item.Number(x), m = Item.Number(y);
            int way = !double.IsNaN(n) && !double.IsNaN(m) && n != m ? n.CompareTo(m) : string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase);
            return Up ? way : -way;
        }
    }

`:''}`:''}`;
  const piece=`    static class ${own1}
    {
        public static FrameworkElement Open(Window window)
        {
            FrameworkElement page = (FrameworkElement)XamlReader.Parse(Sheet);
${lets.map(k=>`            Panel ${k.toLowerCase()} = (Panel)page.FindName(""${k}"");\n`).join('')}${rows?`            Item[] examples =
            {
${show.map(item).join(',\n')}
            };
${spec.invented?`            List<Item> kept = Look.Kept(""${own1}"", Item.Read);
            bool invented = kept == null;
            ObservableCollection<Item> items = new ObservableCollection<Item>(kept ?? new List<Item>(examples));
            Func<List<Item>> clear = delegate { List<Item> gone = new List<Item>(); if (invented) { gone.AddRange(items); items.Clear(); invented = false; } return gone; };
`:`            ObservableCollection<Item> items = new ObservableCollection<Item>(Look.Kept(""${own1}"", Item.Read) ?? new List<Item>(examples));
`}            items.CollectionChanged += delegate { Look.Keep(""${own1}"", items, delegate(Item i) { return i.Write(); }); };
            ListBox rows = (ListBox)page.FindName(""Rows"");
            ListCollectionView view = new ListCollectionView(items);
            rows.ItemsSource = view;
${/x:Name='Search'/.test(sheet)?`            TextBox search = (TextBox)page.FindName(""Search"");
`:''}${typeof wire[use]==='function'?wire[use]():wire[use]||''}`:''}${use==='table'&&spec.button!==''?`            ((Button)page.FindName(""Add"")).Click += delegate { change(null${use==='table'&&free?', false':''}); };
`:rows&&/x:Name='Add'/.test(sheet)?`            ((Button)page.FindName(""Add"")).Click += delegate
            {
                string[] got = Look.Ask(window, ${q(act)}, ""@{Save}"", new[] { ""@{Name}"", ${use==='focus'?`${q(tr(/\d/.test(first.price||'')?'How many':'Value'))}, ""@{Note}""`:'""@{When}"", ""@{Text}""'} }, new[] { """", ${use==='focus'?'""""':'DateTime.Now.ToString(""HH:mm"")'}, """" }, null, delegate(string[] v) { return v[0].Trim().Length == 0 ? 0 : -1; });
                if (got == null) return;
                Item made = new Item(got);
${spec.invented?`                List<Item> gone = clear();
`:''}                ${use==='focus'?'items.Add(made);':'items.Insert(0, made);'}
                refresh();
${use==='list'?'                rows.SelectedItem = made;\n':''}                rows.ScrollIntoView(made);
                Look.Arrive(rows.ItemContainerGenerator.ContainerFromItem(made) as FrameworkElement);
                Look.Tell(window, ${spec.invented?`gone.Count > 0 ? ${put('% added, the examples are gone','made.Name')} : `:''}${put('% added','made.Name')}, delegate { items.Remove(made); ${spec.invented?'if (gone.Count > 0) { foreach (Item old in gone) items.Add(old); invented = true; } ':''}refresh(); });
            };
`:''}${use==='dashboard'?`            Look.Roll(figure, ${q(first.price)});
${pts.length>2?`            KeyValuePair<string, double>[] points = { ${pts.map(p=>`P(${q(p[0])}, ${p[1]})`).join(', ')} };
${spec.curve?`            TextBlock now = (TextBlock)page.FindName(""At"");
            Curve curve = new Curve((Grid)page.FindName(""Curve""), points, delegate(int k) { now.Text = k < 0 ? """" : (points[k].Key.Length > 0 ? points[k].Key + "": "" : """") + Look.Say(points[k].Value); });
`:`            TextBlock label = (TextBlock)page.FindName(""Label"");
            string whole = ${q(first.price)}, name = label.Text;
            Curve curve = new Curve((Grid)page.FindName(""Curve""), points, delegate(int k) { label.Text = k < 0 || points[k].Key.Length == 0 ? name : points[k].Key; Look.Roll(figure, k < 0 ? whole : Look.Say(points[k].Value)); });
`}${(spec.columns||[]).length>1?`            foreach (RadioButton b in ((StackPanel)page.FindName(""Period"")).Children) b.Checked += delegate(object s, RoutedEventArgs e) { curve.Last(${(spec.columns||[]).map(v=>{ const s=v.toLowerCase(), m=/week|viik|woche/.test(s)?7:/month|kuu|monat/.test(s)?30:/year|vuo|jahr/.test(s)?12:0; return `Equals(((RadioButton)s).Content, ${q(cap(v))}) ? ${m||'0'} : `; }).join('')}0); };
`:''}`:''}`:''}${use==='tool'?`            Func<Dictionary<string, string>, string[]> work = delegate(Dictionary<string, string> given)
            {
                return new[] { ${at.out.slice(0,6).map(i=>q(i.price)).join(', ')} };
            };
            Action show = delegate
            {
                Dictionary<string, string> given = new Dictionary<string, string>();
${at.given.map(([nm,id,kind,unit])=>kind==='slide'?`                given[${q(nm)}] = ((Slider)page.FindName(""${id}"")).Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                ((TextBlock)page.FindName(""${id}Value"")).Text = Look.Say(((Slider)page.FindName(""${id}"")).Value)${unit?` + ${q(' '+unit)}`:''};`:kind==='switch'?`                given[${q(nm)}] = ((CheckBox)page.FindName(""${id}"")).IsChecked == true ? ""on"" : ""off"";`:kind==='pick'?`                given[${q(nm)}] = Look.Picked(page.FindName(""${id}""));`:`                given[${q(nm)}] = Look.Written(page.FindName(""${id}""));`).join('\n')}
                string[] got = work(given);
                Look.Roll(figure, got[0]);
                for (int i = 1; i < got.Length; i++) ((TextBlock)page.FindName(""Out"" + (i + 1))).Text = got[i];
            };
            Look.Watch(page, show);
${spec.button?`            ((Button)page.FindName(""Go"")).Click += delegate { show(); Look.Tell(window, ${q(done)}, null); };
`:''}`:''}${use==='settings'?`            Look.Remember(page, ""${own1}"");
            foreach (Button b in Look.Find<Button>(page)) if (Equals(b.Tag, ""gone"")) b.Click += delegate(object s, RoutedEventArgs e) { if (Look.Sure(window, ""@{Delete it for good?}"", (string)((Button)s).Content)) Look.Tell(window, ""@{Deleted}"", null); };
`:''}            return page;
        }
${use==='dashboard'&&pts.length>2?`
        static KeyValuePair<string, double> P(string name, double value) { return new KeyValuePair<string, double>(name, value); }
`:''}
${deep(models).replace(/\n+$/,'\n')}${rows?'\n':''}        const string Sheet = @""${sheet.replace(/""/g,'""""')}"";
    }
`;
  const code=`${lines}    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application app = new Application();
            Look.Apply(app);
            Window window = (Window)XamlReader.Parse(View);
            Look.Frame(window);
            Look.Pages(window, new Dictionary<string, Func<Window, FrameworkElement>>
            {
                { ${q(at.entry||spec.headline)}, ${own1}.Open }
            });
            app.Run(window);
        }

        const string View = @""<Window ${XMLNS}
  Title='${x(spec.name)}' Width='${w}' Height='${h}' MinWidth='${Math.round(w*.66)}' MinHeight='${Math.round(h*.7)}' WindowStartupLocation='CenterScreen' Background='{DynamicResource Ground}' Foreground='{DynamicResource Ink}' FontFamily='Segoe UI Variable Text, Segoe UI' FontSize='16' UseLayoutRounding='True' TextOptions.TextFormattingMode='Ideal'>
  ${body.replace(/""/g,'""""')}
</Window>"";
    }

${piece}}
`, part=`${lines}${piece}}
`;
  const look=uses.replace(/using System.Collections.ObjectModel;\n/,'')+LOOK.replace('@@FACE@@',()=>face[0]).replace('@@SIGNS@@',()=>spec.icons?links.map((l,k)=>spec.icons[k]?`            { ${q(l)}, ${q(spec.icons[k])} }`:'').filter(Boolean).join(',\n'):'').replace('@@BRIEF@@',()=>{ if(english) return 'd.ToString((Tongue.DateTimeFormat.MonthDayPattern.StartsWith(""M"") ? ""MMM d"" : ""d MMM"") + (d.Year == DateTime.Today.Year ? """" : "" yyyy""), Tongue)'; const two=String(spec.lang).slice(0,2).toLowerCase(); return two==='fi'?'d.ToString(d.Year == DateTime.Today.Year ? ""d.M."" : ""d.M.yyyy"", Tongue)':`d.ToString(""${/^(de|da|no|nb|nn)$/.test(two)?'d. MMM':'d MMM'}"" + (d.Year == DateTime.Today.Year ? """" : "" yyyy""), Tongue)`; }).replace('@@LONG@@',()=>english?'day.ToString(us ? "", MMMM d"" : "", d MMMM"", Tongue)':'"", "" + day.ToString(""m"", Tongue)').replace('@@TONGUE@@',()=>english?'System.Globalization.CultureInfo.CurrentCulture.Name.StartsWith(""en"") ? System.Globalization.CultureInfo.CurrentCulture : System.Globalization.CultureInfo.GetCultureInfo(""en-GB"")':`System.Globalization.CultureInfo.GetCultureInfo(""${String(spec.lang).replace(/[^A-Za-z-]/g,'')}"")`).replace('@@MOODS@@',()=>STATES.map(([k,v])=>`{ @""${k.source}"", ""${v}"" }`).join(', ')).replace('@@NAME@@',()=>String(spec.name).replace(/[\\/:*?""<>|]/g,'').trim()||id).replace('@@MADE@@',()=>[skin.name,(spec.colours||[]).join(','),spec.head.family,spec.head.weight].join('|').replace(/""/g,'""""')).replace('@@NAMES@@',()=>NAMES.map(k=>`""${k}""`).join(', ')).replace('@@LIGHT@@',()=>arr(light)).replace('@@DARK@@',()=>arr(dark)).replace(/@@R4@@/g,String(r+8)).replace('@@STYLES@@',()=>styles.replace(/""/g,'""""')).replace('@@MARK@@',dot).replace('@@GAP@@',gap).replace('@@CALM@@',spec.moves?'false':'!SystemParameters.ClientAreaAnimation').replace('@@CURVE@@',()=>CURVE);
  return {code,look,part,icon:spec.add?[]:badge(),entry:at.entry||spec.headline,page:own1,id,used:use};
}
";

        public const string App = @"*, ::before, ::after { box-sizing: border-box; margin: 0; }
:root { interpolate-size: allow-keywords; }
html { height: 100%; -webkit-text-size-adjust: 100%; accent-color: var(--press); }
body { height: 100%; background: var(--ground); color: var(--ink); font: var(--text); font-size: 16px; line-height: 1.3; -webkit-font-smoothing: antialiased; -webkit-tap-highlight-color: transparent; }
h1, h2, h3, .huge { font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); word-spacing: calc(var(--track) * -1); line-height: 1.1; text-wrap: balance; }
h1, .huge { text-box: trim-both cap alphabetic; }
h1 { font-size: var(--h1); margin-left: -.04em; }
h2, h3 { font-size: 24px; letter-spacing: calc(var(--track) * .3); line-height: 1.3; }
p { line-height: 1.6; text-wrap: pretty; }
ul, ol, dl { padding: 0; list-style: none; }
[hidden]:not(.toast) { display: none !important; }
a { color: inherit; text-decoration: none; }
button, input, select, textarea { font: inherit; color: inherit; letter-spacing: inherit; }
button { padding: 0; border: 0; background: none; cursor: pointer; touch-action: manipulation; }
svg { display: block; flex: none; }
.icon { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 1.4; stroke-linecap: round; stroke-linejoin: round; }
:focus-visible { outline: 2.5px solid var(--press-ink); outline-offset: 3px; }
main:focus-visible { outline: 0; }
::selection { background: var(--press); color: var(--on-press); }
::placeholder { color: var(--soft); opacity: 1; }
.soft { color: var(--soft); }
.num { font-variant-numeric: tabular-nums; }
.end { text-align: right; }
.app { display: grid; height: 100dvh; overflow: hidden; }
.side { display: flex; min-width: 0; }
.brand { font: var(--head); font-stretch: var(--stretch, 100%); font-size: 24px; line-height: 1.2; letter-spacing: -.02em; white-space: nowrap; }
.nav a { position: relative; display: flex; align-items: center; gap: 12px; min-height: 46px; padding: 0 16px; border-radius: var(--r); white-space: nowrap; }
.nav span { display: inline-grid; }
.nav span::after { content: attr(data-word); height: 0; overflow: hidden; font-weight: 700; visibility: hidden; }
.nav [aria-current] { font-weight: 700; }
.nav .icon { stroke-width: 1.75; }
.nav [aria-current] .icon { stroke-width: 2.4; }
.main { min-width: 0; min-height: 0; padding: var(--pad); overflow: auto; }
.head { display: flex; align-items: var(--base, center); gap: 24px 16px; }
.head { container-type: inline-size; }
.head h1 { flex: 1 1 auto; min-width: min(var(--em, 5) * 1.02em, 100cqi - var(--beside, 0px)); font-size: clamp(24px, calc((100cqi - var(--beside, 0px)) / var(--em, 5)), var(--h1)); }
.head .search { flex: 0 1 340px; min-width: 130px; }
.button { display: inline-flex; align-items: center; justify-content: center; gap: 8px; min-height: 50px; padding: 0 24px; border-radius: var(--r); background: var(--press); color: var(--on-press); font-weight: 600; white-space: nowrap; user-select: none; transition: background-color .15s, scale .15s ease-out; }
.pick button { text-box: trim-both cap alphabetic; }
@supports (text-box: trim-both cap alphabetic) {
  .button { display: inline-block; align-content: center; text-align: center; text-box: trim-both cap alphabetic; }
  .button > .icon { display: inline-block; vertical-align: calc((1cap - 20px) / 2); }
  .button:not([aria-label]) > .icon { margin-right: 8px; }
}
.button.quiet { background: var(--fill); color: var(--ink); }
.button.bare { min-width: 46px; min-height: 46px; padding: 0; background: none; color: inherit; }
.button:active { scale: .97; }
.button:disabled { opacity: .4; cursor: default; scale: 1; }
.input { display: flex; align-items: center; gap: 12px; min-height: 50px; padding: 0 16px; border-radius: var(--r); background: var(--field); }
.input :is(input, select, textarea) { width: 100%; min-width: 0; border: 0; outline: 0; background: none; }
.input textarea { min-height: 112px; max-height: 50vh; padding: 16px 0; resize: none; field-sizing: content; }
.input ::-webkit-search-cancel-button, .input ::-webkit-calendar-picker-indicator { width: 18px; height: 18px; margin: 0; opacity: 1; background: var(--soft); cursor: pointer; appearance: none; mask: url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 18 18' fill='none' stroke='%23000' stroke-width='1.5' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M5 5l8 8M13 5l-8 8'/%3E%3C/svg%3E"") center / contain no-repeat; }
.input ::-webkit-calendar-picker-indicator { mask-image: url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 18 18' fill='none' stroke='%23000' stroke-width='1.5' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4.5 4h9A1.5 1.5 0 0 1 15 5.500v8A1.5 1.5 0 0 1 13.500 15h-9A1.5 1.5 0 0 1 3 13.500v-8A1.5 1.5 0 0 1 4.500 4zM3 7.750h12M6.250 2.500v3M11.750 2.500v3'/%3E%3C/svg%3E""); }
.input select { min-height: 50px; appearance: none; cursor: pointer; }
.input option { background: var(--raised); color: var(--raised-ink); }
.input:has(select)::after { content: """"; flex: none; width: 9px; height: 9px; margin: -5px 4px 0 0; border: solid var(--soft); border-width: 0 2px 2px 0; rotate: 45deg; pointer-events: none; }
@supports (appearance: base-select) {
  .input select, .input ::picker(select) { appearance: base-select; }
  .input select { align-items: center; }
  .input select::picker-icon { display: none; }
  .input ::picker(select) { min-width: calc(anchor-size(width) + 45px); margin: 4px 0 4px -16px; padding: 8px; border: 0; border-radius: calc(var(--r) + 6px); background: var(--raised); color: var(--raised-ink); box-shadow: var(--float); opacity: 0; scale: .97; transform-origin: top; transition: opacity .13s ease-out, scale .2s var(--out), display .2s allow-discrete, overlay .2s allow-discrete; }
  .input select:open::picker(select) { opacity: 1; scale: 1; }
  .input option { min-height: 46px; padding: 0 16px; border-radius: var(--r); background: none; }
  .input option::checkmark { order: 1; margin-left: auto; }
  .input option:is(:hover, :focus-visible) { background: var(--hover); outline: 0; }
}
@starting-style { .input select:open::picker(select) { opacity: 0; scale: .97; } }
.input:focus-within { outline: 2.5px solid var(--press-ink); outline-offset: 0; }
.input .icon { color: var(--soft); }
.search { width: min(100%, 340px); }
.pick { display: inline-flex; max-width: 100%; padding: 4px; border-radius: calc(var(--r) + 4px); background: var(--fill); overflow: auto; scrollbar-width: none; }
@property --l { syntax: ""<number>""; inherits: false; initial-value: 1; }
@property --r { syntax: ""<number>""; inherits: false; initial-value: 1; }
@supports (animation-timeline: scroll()) {
  .pick { mask-image: linear-gradient(90deg, rgb(0 0 0 / var(--l)), #000 22px, #000 calc(100% - 22px), rgb(0 0 0 / var(--r))); animation: ends linear both; animation-timeline: scroll(self inline); }
  @keyframes ends { 0% { --l: 1; --r: 0; } 6% { --l: 0; } 94% { --r: 0; } 100% { --l: 0; --r: 1; } }
}
.pick button { min-height: 44px; padding: 0 16px; border-radius: var(--r); font-weight: 500; white-space: nowrap; transition: background-color .15s; }
.pick [aria-pressed=true] { background: var(--chosen); color: var(--on-chosen); }
@supports (anchor-scope: --picked) {
  .pick:not(.strip) { position: relative; isolation: isolate; anchor-scope: --picked; }
  .pick:not(.strip) button { transition: color .15s; }
  .pick:not(.strip) [aria-pressed=true] { anchor-name: --picked; background: none; }
  .pick:not(.strip)::before { content: """"; position: absolute; z-index: -1; position-anchor: --picked; inset: anchor(top) anchor(right) anchor(bottom) anchor(left); border-radius: var(--r); background: var(--chosen); transition: left .28s var(--out), right .28s var(--out); }
}
table { width: 100%; border-collapse: collapse; }
th { position: sticky; top: calc(-1 * var(--pad-top)); z-index: 1; height: 44px; padding: 0 24px 0 0; background: var(--sheet, var(--ground)); font-weight: 400; text-align: left; }
th { white-space: nowrap; }
th button { min-width: 24px; min-height: 44px; color: var(--soft); font-size: 13.5px; }
th[aria-sort] button { color: var(--ink); font-weight: 700; }
td { height: 56px; padding: 0 24px 0 0; border-top: 1px solid var(--line); }
td:first-child { font-size: 16px; font-weight: 600; letter-spacing: -.01em; }
:is(td, th):last-child { padding-right: 0; }
td.end { font-weight: 600; font-variant-numeric: tabular-nums; }
.file { display: inline-flex; max-width: 100%; vertical-align: bottom; white-space: pre; }
.file > :first-child { min-width: 3ch; overflow: hidden; text-overflow: ellipsis; }
@media (min-width: 761px) { td:has(.file) { width: 40%; max-width: 0; } }
.groups > span + span { margin-left: .3em; }
.who { display: block; }
.who small { display: block; color: var(--soft); font-size: 13.5px; font-weight: 400; letter-spacing: 0; }
.mark { display: inline-flex; align-items: center; gap: 8px; white-space: nowrap; }
.mark::before { content: """"; width: 10px; height: 10px; border-radius: 99px; background: var(--tone, var(--faint)); }
.part { display: flex; align-items: center; gap: 12px; }
:is(td.end, td.num, .part, .mark, time, .num) { white-space: nowrap; }
.part i { width: 84px; height: 8px; border-radius: 9px; background: linear-gradient(var(--ink) 0 0) 0 0 / calc(var(--v) * 1%) 100% no-repeat var(--fill-more); }
.run { width: 96px; height: 30px; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linejoin: round; stroke-linecap: round; }
.tick { flex: none; width: 22px; height: 22px; border-radius: 7px; background: var(--fill-more); appearance: none; cursor: pointer; }
.tick:checked { background: var(--press) url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 22 22' fill='none' stroke='white' stroke-width='2.4' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M6 11.5l3.4 3.3L16 7.8'/%3E%3C/svg%3E""); }
.switch { position: relative; flex: none; width: 58px; height: 34px; border-radius: 99px; background: var(--off); transition: background-color .2s; }
.switch::before { content: """"; position: absolute; inset: -5px 0; }
.switch::after { content: """"; position: absolute; left: 4px; top: 4px; width: 26px; height: 26px; border-radius: 99px; background: #fff; box-shadow: 0 1px 3px rgb(0 0 0 / .3); transition: translate .24s var(--out), width .15s; }
.switch[aria-checked=true] { background: var(--press); }
.switch[aria-checked=true]::after { translate: 24px 0; }
.switch:active::after { width: 30px; }
input[type=range] { width: 100%; height: 34px; margin: 0; background: none; appearance: none; cursor: grab; }
input[type=range]::-webkit-slider-runnable-track { height: 6px; border-radius: 9px; background: var(--fill-more); }
input[type=range]::-moz-range-track { height: 6px; border-radius: 9px; background: var(--fill-more); }
input[type=range]::-webkit-slider-thumb { width: 28px; height: 28px; margin-top: -11px; border: 0; border-radius: 99px; background: var(--press); appearance: none; transition: scale .15s ease-out; }
input[type=range]::-moz-range-thumb { width: 28px; height: 28px; border: 0; border-radius: 99px; background: var(--press); }
input[type=range]:active::-webkit-slider-thumb { scale: 1.16; }
.switch[aria-checked=true]:active::after { translate: 20px 0; }
.step { display: flex; align-items: center; gap: 4px; }
.step output { display: flex; justify-content: center; min-width: 92px; font-size: 24px; font-weight: 600; font-variant-numeric: tabular-nums; }
.step button { display: grid; place-items: center; width: 46px; height: 46px; border-radius: var(--r); background: var(--fill); font-size: 24px; line-height: 1; }
.step button:active { scale: .94; }
.button:has(.ticked) { position: relative; color: transparent; }
.ticked { position: absolute; left: 50%; top: 50%; width: 24px; height: 24px; margin: -12px; fill: none; stroke: var(--on-press); stroke-width: 2.6; stroke-linecap: round; stroke-linejoin: round; stroke-dasharray: 1; animation: drawn .4s var(--out) both; }
.quiet .ticked, .bare .ticked { stroke: var(--ink); }
@keyframes drawn { from { stroke-dashoffset: 1; } }
.flat, .roll { display: block; height: 1.1em; line-height: 1.1em; }
.huge.rolls { margin-block: calc(var(--up) * -1em) calc(var(--down) * -1em); }
.huge .roll { mask-image: linear-gradient(transparent calc(var(--up) * 1em - .05em), #000 calc(var(--up) * 1em - .02em), #000 calc(100% - var(--down) * 1em + .02em), transparent calc(100% - var(--down) * 1em + .05em)); }
.flat { white-space: pre; }
.roll { overflow-x: visible; overflow-y: clip; }
.roll > span { display: block; translate: 0 calc(var(--at, 0) * -1.4em); translate: 0 calc(var(--at, 0) * round(1.4em, 1px) * -1); transition: translate .6s var(--out); }
.roll i { display: block; height: 1.4em; height: round(1.4em, 1px); line-height: 1.1em; font-style: normal; }
.rolls { display: inline-flex; font-variant-numeric: tabular-nums; }
.field { display: grid; align-content: start; gap: 8px; font-weight: 500; }
.field small { color: var(--soft); font-size: 13.5px; font-weight: 400; }
.field .wrong, .wrong { color: var(--bad); }
.pair { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
form { display: grid; gap: 24px; }
dialog, .card { border: 0; border-radius: calc(var(--r) + 10px); background: var(--raised); color: var(--raised-ink); box-shadow: var(--float); }
dialog { width: min(100% - 32px, 480px); max-height: calc(100dvh - 48px); margin: auto; padding: 32px; overflow: auto; overscroll-behavior: contain; transition: opacity .16s ease-out, scale .22s var(--out), display .2s allow-discrete, overlay .2s allow-discrete; opacity: 0; scale: .96; }
dialog[open] { opacity: 1; scale: 1; }
dialog:not([open]) { transition-duration: .11s, .15s, .15s, .15s; }
@starting-style { dialog[open] { opacity: 0; scale: .96; } }
dialog, .menu, .card, .panel, ::picker(select) { --ink: var(--raised-ink); --ground: var(--raised); --field: color-mix(in srgb, var(--glaze, var(--raised-ink)) 9%, var(--raised)); --soft: color-mix(in srgb, var(--raised-ink) 64%, var(--raised)); --line: color-mix(in srgb, var(--raised-ink) 15%, transparent); --fill: color-mix(in srgb, var(--glaze, var(--raised-ink)) 8%, transparent); --fill-more: color-mix(in srgb, var(--glaze, var(--raised-ink)) 15%, transparent); }
dialog::backdrop { background: var(--veil); opacity: 0; transition: opacity .2s ease-out, display .2s allow-discrete, overlay .2s allow-discrete; }
dialog[open]::backdrop { opacity: 1; }
@starting-style { dialog[open]::backdrop { opacity: 0; } }
dialog h2 { margin-bottom: 24px; font-size: 36px; }
.ends { display: flex; justify-content: flex-end; gap: 8px; margin-top: 8px; }
.menu { position: fixed; inset: auto; margin: 0; padding: 8px; border: 0; border-radius: calc(var(--r) + 6px); background: var(--raised); color: var(--raised-ink); box-shadow: var(--float); opacity: 0; scale: .95; transition: opacity .13s ease-out, scale .2s var(--out), display .2s allow-discrete, overlay .2s allow-discrete; }
.menu:popover-open { opacity: 1; scale: 1; }
.menu:not(:popover-open) { transition-duration: .09s, .13s, .13s, .13s; }
@starting-style { .menu:popover-open { opacity: 0; scale: .95; } }
.menu button { display: flex; align-items: center; gap: 12px; width: 100%; min-width: 190px; min-height: 46px; padding: 0 16px; border-radius: var(--r); text-align: left; }
.menu > small { display: block; padding: 8px 16px 4px; color: var(--soft); font-size: 13.5px; }
.menu [aria-checked=true] { font-weight: 700; }
.menu .danger { color: var(--gone); }
.button.danger { background: var(--bad); color: var(--on-bad); }
.empty { display: grid; justify-items: start; gap: 16px; max-width: 28em; padding: 64px 0; }
.empty h2 { font-size: 36px; }
.toast { position: fixed; z-index: 9; left: 50%; bottom: 30px; display: flex; align-items: center; gap: 16px; min-height: 56px; padding: 8px 8px 8px 24px; border-radius: calc(var(--r) + 4px); background: var(--ink); color: var(--on-chosen); font-weight: 600; white-space: nowrap; translate: -50% 0; transition: translate .34s var(--out), opacity .18s; }
.toast span:last-child { padding-right: 12px; }
.toast button { min-height: 40px; padding: 0 16px; border-radius: calc(var(--r) - 2px); background: color-mix(in srgb, currentColor 18%, transparent); font-weight: 600; }
.toast[hidden] { opacity: 0; translate: -50% 24px; pointer-events: none; transition: translate .2s var(--out), opacity .14s; }
#tip { position: fixed; z-index: 10; left: 0; top: 0; margin: 0; padding: 8px 12px; border: 0; border-radius: 10px; background: var(--ink); color: var(--ground); font-size: 13.5px; font-weight: 600; white-space: nowrap; pointer-events: none; opacity: 0; transition: opacity .12s; }
#tip.on { opacity: 1; }
#tip.goes { transition: opacity .12s, transform .24s var(--out); }
.app > .main { view-transition-name: main; }
::view-transition-old(main) { animation: gone .12s ease-out both; }
::view-transition-new(main) { animation: come .22s var(--out) both; }
::view-transition-group(root) { animation-duration: .2s; }
@keyframes gone { to { opacity: 0; filter: blur(2px); } }
@keyframes come { from { opacity: 0; translate: 0 10px; filter: blur(2px); } }
@media (hover: hover) and (pointer: fine) {
  .nav a:not([aria-current]):hover { background: var(--hover); }
  .button:not(:disabled):hover { background: color-mix(in oklch, var(--press), var(--ink) 16%); }
  .button.quiet:not(:disabled):hover, .button.bare:not(:disabled):hover, .step button:hover, .menu button:hover { background: var(--fill-more); }
  .pick button:not([aria-pressed=true]):hover { background: var(--fill); }
}
@media (max-width: 760px) {
  .head { flex-wrap: wrap; gap: 16px 8px; }
  .head .button:not(.bare) { padding-inline: 16px; }
  .head { --beside: 0px !important; }
  .head h1 { min-width: min(100cqi, var(--em, 4) * 1em); }
  input[type=range] { height: 44px; }
  .app { grid-template: minmax(0, 1fr) auto / minmax(0, 1fr); }
  .side { grid-row: 2; padding: 4px 8px max(8px, env(safe-area-inset-bottom)); background: var(--ground); }
  .side .brand { display: none; }
  .side .nav { display: flex; flex: 1; justify-content: space-around; }
  .nav a { flex-direction: column; justify-content: center; gap: 3px; min-height: 54px; padding: 0 4px; font-size: 13.5px; }
  .nav a:has(.icon) { font-size: 12px; }
  .nav .icon { width: 22px; height: 22px; }
  .nav li { flex: 1 1 0; min-width: 0; }
  .nav span { max-width: 100%; }
  .main { padding: 24px 16px 32px; }
  th { top: -26px; }
  .head .search { flex: 1 1 100%; order: 3; }
  .toast { bottom: 82px; max-width: calc(100% - 28px); }
}
@media (prefers-reduced-motion: reduce) { *, ::before, ::after, ::view-transition-group(*), ::view-transition-old(*), ::view-transition-new(*) { animation: none !important; transition-duration: .01ms !important; transition-delay: 0s !important; } }
";

        public static readonly string[] Words =
        {
            "key|fi|sv|no|da|de|nl|fr|es|it|pt|pl",
            "% added|% lisätty|% har lagts till|% er lagt til|% er tilføjet|% hinzugefügt|% toegevoegd|% ajouté|% se ha añadido|Aggiunto: %|Adicionado: %|Dodano: %",
            "% added, the examples are gone|% lisätty, esimerkit poistettu|% har lagts till, exemplen är borta|% er lagt til, eksemplene er borte|% er tilføjet, eksemplerne er væk|% hinzugefügt, die Beispiele sind weg|% toegevoegd, de voorbeelden zijn weg|% ajouté, les exemples ont disparu|% se ha añadido, los ejemplos ya no están|Aggiunto: %, gli esempi non ci sono più|Adicionado: %, os exemplos saíram|Dodano: %, przykłady usunięto",
            "% chosen|% valittu|% valda|% valgt|% valgt|% ausgewählt|% geselecteerd|Sélection : %|Seleccionados: %|Selezionati: %|Selecionados: %|Wybrano: %",
            "% deleted|% poistettu|% har tagits bort|% er slettet|% er slettet|% gelöscht|% verwijderd|% supprimé|% se ha eliminado|Eliminato: %|Excluído: %|Usunięto: %",
            "% in total|yhteensä %|% totalt|% totalt|% i alt|% insgesamt|% in totaal|% au total|% en total|% in totale|% no total|łącznie %",
            "% removed|% poistettu|% har tagits bort|% er fjernet|% er fjernet|% entfernt|% verwijderd|% retiré|% se ha quitado|Rimosso: %|Removido: %|Usunięto: %",
            "% saved|% tallennettu|% har sparats|% er lagret|% er gemt|% gespeichert|% opgeslagen|% enregistré|% se ha guardado|Salvato: %|Salvo: %|Zapisano: %",
            "Add|Lisää|Lägg till|Legg til|Tilføj|Hinzufügen|Toevoegen|Ajouter|Añadir|Aggiungi|Adicionar|Dodaj",
            "All|Kaikki|Alla|Alle|Alle|Alle|Alle|Tout|Todos|Tutti|Todos|Wszystkie",
            "Amount|Summa|Belopp|Beløp|Beløb|Betrag|Bedrag|Montant|Importe|Importo|Valor|Kwota",
            "Attach a file|Liitä tiedosto|Bifoga en fil|Legg ved en fil|Vedhæft en fil|Datei anhängen|Bestand toevoegen|Joindre un fichier|Adjuntar un archivo|Allega un file|Anexar um arquivo|Załącz plik",
            "Back|Takaisin|Tillbaka|Tilbake|Tilbage|Zurück|Terug|Retour|Atrás|Indietro|Voltar|Wstecz",
            "Cancel|Peruuta|Avbryt|Avbryt|Annuller|Abbrechen|Annuleren|Annuler|Cancelar|Annulla|Cancelar|Anuluj",
            "Change|Muuta|Ändra|Endre|Ændr|Ändern|Wijzigen|Modifier|Cambiar|Modifica|Alterar|Zmień",
            "Change to %|Vaihda: %|Byt till %|Bytt til %|Skift til %|Zu % wechseln|Overstappen op %|Passer à %|Cambiar a %|Passa a %|Mudar para %|Zmień na %",
            "Choose|Valitse|Välj|Velg|Vælg|Auswählen|Kiezen|Choisir|Elegir|Scegli|Escolher|Wybierz",
            "Choose a day|Valitse päivä|Välj en dag|Velg en dag|Vælg en dag|Tag auswählen|Kies een dag|Choisir un jour|Elige un día|Scegli un giorno|Escolha um dia|Wybierz dzień",
            "Clear|Tyhjennä|Rensa|Tøm|Ryd|Leeren|Wissen|Effacer|Vaciar|Svuota|Limpar|Wyczyść",
            "Close|Sulje|Stäng|Lukk|Luk|Schließen|Sluiten|Fermer|Cerrar|Chiudi|Fechar|Zamknij",
            "Continue|Jatka|Fortsätt|Fortsett|Fortsæt|Weiter|Verder|Continuer|Continuar|Continua|Continuar|Dalej",
            "Day|Päivä|Dag|Dag|Dag|Tag|Dag|Jour|Día|Giorno|Dia|Dzień",
            "Delete|Poista|Ta bort|Slett|Slet|Löschen|Verwijderen|Supprimer|Eliminar|Elimina|Excluir|Usuń",
            "Delete it for good?|Poistetaanko pysyvästi?|Ta bort för gott?|Slette for godt?|Slet for altid?|Endgültig löschen?|Definitief verwijderen?|Supprimer définitivement ?|¿Eliminar para siempre?|Eliminare per sempre?|Excluir para sempre?|Usunąć na stałe?",
            "Deleted|Poistettu|Borttaget|Slettet|Slettet|Gelöscht|Verwijderd|Supprimé|Eliminado|Eliminato|Excluído|Usunięto",
            "Details|Tiedot|Detaljer|Detaljer|Detaljer|Details|Details|Détails|Detalles|Dettagli|Detalhes|Szczegóły",
            "Done|Valmis|Klart|Ferdig|Færdig|Fertig|Klaar|Terminé|Listo|Fatto|Pronto|Gotowe",
            "Download|Lataa|Ladda ner|Last ned|Hent|Herunterladen|Downloaden|Télécharger|Descargar|Scarica|Baixar|Pobierz",
            "Draw|Piirrä|Rita|Tegn|Tegn|Zeichnen|Tekenen|Dessiner|Dibujar|Disegna|Desenhar|Rysuj",
            "Earlier|Aiemmin|Tidigare|Tidligere|Tidligere|Früher|Eerder|Plus tôt|Antes|Prima|Antes|Wcześniej",
            "Edit|Muokkaa|Redigera|Rediger|Rediger|Bearbeiten|Bewerken|Modifier|Editar|Modifica|Editar|Edytuj",
            "Email|Sähköposti|E-post|E-post|E-mail|E-Mail|E-mail|E-mail|Correo|Email|E-mail|E-mail",
            "Every day at|Joka päivä klo|Varje dag kl.|Hver dag kl.|Hver dag kl.|Jeden Tag um|Elke dag om|Chaque jour à|Cada día a las|Ogni giorno alle|Todos os dias às|Codziennie o",
            "Fill this in|Täytä tämä|Fyll i det här|Fyll ut dette|Udfyld dette|Bitte ausfüllen|Vul dit in|À remplir|Rellena este campo|Compila questo campo|Preencha este campo|Wypełnij to pole",
            "From|Alkaa|Från|Fra|Fra|Von|Van|Début|Desde|Dalle|De|Od",
            "Hide|Piilota|Dölj|Skjul|Skjul|Verbergen|Verbergen|Masquer|Ocultar|Nascondi|Ocultar|Ukryj",
            "How many|Määrä|Antal|Antall|Antal|Anzahl|Aantal|Quantité|Cantidad|Quantità|Quantidade|Liczba",
            "It tells you every day at 9:00 what is due, also while this window is closed. For that it starts with Windows and sits beside the clock.|Se kertoo joka päivä klo 9:00, mitä on hoidettava, myös kun tämä ikkuna on kiinni. Siksi se käynnistyy Windowsin mukana ja näkyy kellon vieressä.|Den berättar varje dag kl. 9:00 vad som ska göras, även när fönstret är stängt. Därför startar den med Windows och syns bredvid klockan.|Den sier fra hver dag kl. 9:00 om det som må gjøres, også når vinduet er lukket. Derfor starter den med Windows og ligger ved siden av klokken.|Den siger til hver dag kl. 9:00, hvad der skal gøres, også når vinduet er lukket. Derfor starter den med Windows og ligger ved siden af uret.|Es sagt dir jeden Tag um 9:00, was ansteht, auch wenn dieses Fenster geschlossen ist. Dafür startet es mit Windows und sitzt neben der Uhr.|Elke dag om 9:00 hoor je wat er moet gebeuren, ook als dit venster dicht is. Daarvoor start het met Windows en staat het naast de klok.|Vous êtes prévenu chaque jour à 9:00 de ce qui est à faire, même si cette fenêtre est fermée. Pour cela, le programme démarre avec Windows et reste près de l’horloge.|Te avisa cada día a las 9:00 de lo que toca, también con esta ventana cerrada. Para eso se inicia con Windows y se queda junto al reloj.|Ogni giorno alle 9:00 ti dice cosa c’è da fare, anche a finestra chiusa. Per questo si avvia con Windows e resta accanto all’orologio.|Avisa todos os dias às 9:00 o que há para fazer, mesmo com esta janela fechada. Para isso, inicia com o Windows e fica ao lado do relógio.|Codziennie o 9:00 przypomina, co jest do zrobienia, także gdy to okno jest zamknięte. Dlatego uruchamia się z systemem Windows i siedzi obok zegara.",
            "Larger|Suurenna|Förstora|Forstørr|Forstør|Vergrößern|Vergroten|Agrandir|Ampliar|Ingrandisci|Ampliar|Powiększ",
            "Later|Myöhemmin|Senare|Senere|Senere|Später|Later|Plus tard|Después|Dopo|Depois|Później",
            "Less|Vähemmän|Mindre|Mindre|Mindre|Weniger|Minder|Moins|Menos|Meno|Menos|Mniej",
            "Mark as %|Merkitse: %|Markera som %|Merk som %|Markér som %|Als % markieren|Markeren als %|Marquer comme %|Marcar como %|Segna come %|Marcar como %|Oznacz: %",
            "Maximize|Suurenna|Maximera|Maksimer|Maksimer|Maximieren|Maximaliseren|Agrandir|Maximizar|Ingrandisci|Maximizar|Maksymalizuj",
            "Message|Viesti|Meddelande|Melding|Besked|Nachricht|Bericht|Message|Mensaje|Messaggio|Mensagem|Wiadomość",
            "Minimize|Pienennä|Minimera|Minimer|Minimer|Minimieren|Minimaliseren|Réduire|Minimizar|Riduci a icona|Minimizar|Minimalizuj",
            "Monthly|Kuukausittain|Per månad|Per måned|Pr. måned|Monatlich|Per maand|Par mois|Al mes|Al mese|Por mês|Miesięcznie",
            "More|Enemmän|Mer|Mer|Mere|Mehr|Meer|Plus|Más|Più|Mais|Więcej",
            "More options|Toiminnot|Mer|Mer|Mere|Mehr|Meer|Plus|Más|Altro|Mais|Więcej",
            "Move to|Siirrä|Flytta till|Flytt til|Flyt til|Verschieben nach|Verplaatsen naar|Déplacer vers|Mover a|Sposta in|Mover para|Przenieś do",
            "Name|Nimi|Namn|Navn|Navn|Name|Naam|Nom|Nombre|Nome|Nome|Nazwa",
            "Never|Ei koskaan|Aldrig|Aldri|Aldrig|Nie|Nooit|Jamais|Nunca|Mai|Nunca|Nigdy",
            "No|Ei|Nej|Nei|Nej|Nein|Nee|Non|No|No|Não|Nie",
            "No reminder|Ei muistutusta|Ingen påminnelse|Ingen påminnelse|Ingen påmindelse|Keine Erinnerung|Geen herinnering|Pas de rappel|Sin aviso|Nessun promemoria|Sem lembrete|Bez przypomnienia",
            "No reminders|Ei muistutuksia|Inga påminnelser|Ingen påminnelser|Ingen påmindelser|Keine Erinnerungen|Geen herinneringen|Aucun rappel|Sin avisos|Nessun promemoria|Sem lembretes|Bez przypomnień",
            "Not saved|Ei tallennettu|Inte sparat|Ikke lagret|Ikke gemt|Nicht gespeichert|Niet opgeslagen|Non enregistré|No guardado|Non salvato|Não salvo|Nie zapisano",
            "Note|Lisätieto|Anteckning|Notat|Note|Notiz|Notitie|Note|Nota|Nota|Nota|Notatka",
            "Nothing found|Ei tuloksia|Inget hittades|Ingen treff|Intet fundet|Nichts gefunden|Niets gevonden|Aucun résultat|Sin resultados|Nessun risultato|Nada encontrado|Nic nie znaleziono",
            "Nothing here|Täällä ei ole mitään|Inget här|Ingenting her|Intet her|Noch nichts da|Niets hier|Rien ici|Nada por aquí|Qui non c’è niente|Nada aqui|Nic tu nie ma",
            "Open|Avaa|Öppna|Åpne|Åbn|Öffnen|Openen|Ouvrir|Abrir|Apri|Abrir|Otwórz",
            "Password|Salasana|Lösenord|Passord|Adgangskode|Passwort|Wachtwoord|Mot de passe|Contraseña|Password|Senha|Hasło",
            "Period|Jakso|Period|Periode|Periode|Zeitraum|Periode|Période|Periodo|Periodo|Período|Okres",
            "Picture|Kuva|Bild|Bilde|Billede|Bild|Afbeelding|Image|Imagen|Immagine|Imagem|Obraz",
            "Progress|Eteneminen|Förlopp|Fremdrift|Fremskridt|Fortschritt|Voortgang|Progression|Progreso|Avanzamento|Progresso|Postęp",
            "Quit|Lopeta|Avsluta|Avslutt|Afslut|Beenden|Afsluiten|Quitter|Salir|Esci|Sair|Zakończ",
            "Redo|Tee uudelleen|Gör om|Gjør om|Gentag|Wiederholen|Opnieuw|Rétablir|Rehacer|Ripeti|Refazer|Ponów",
            "Remind me|Muistuta minua|Påminn mig|Minn meg på det|Mind mig om det|Erinnere mich|Herinner me|Me le rappeler|Avísame|Ricordamelo|Lembrar-me|Przypominaj",
            "Reminder|Muistutus|Påminnelse|Påminnelse|Påmindelse|Erinnerung|Herinnering|Rappel|Aviso|Promemoria|Lembrete|Przypomnienie",
            "Reminder every day at %|Muistutus joka päivä klo %|Påminnelse varje dag kl. %|Påminnelse hver dag kl. %|Påmindelse hver dag kl. %|Erinnerung jeden Tag um %|Elke dag om % een herinnering|Rappel chaque jour à %|Aviso cada día a las %|Promemoria ogni giorno alle %|Lembrete todos os dias às %|Przypomnienie codziennie o %",
            "Remove|Poista|Ta bort|Fjern|Fjern|Entfernen|Verwijderen|Retirer|Quitar|Rimuovi|Remover|Usuń",
            "Reset|Nollaa|Återställ|Tilbakestill|Nulstil|Zurücksetzen|Herstellen|Réinitialiser|Restablecer|Reimposta|Redefinir|Resetuj",
            "Restore|Palauta|Återställ|Gjenopprett|Gendan|Wiederherstellen|Vorig formaat|Restaurer|Restaurar|Ripristina|Restaurar|Przywróć",
            "Save|Tallenna|Spara|Lagre|Gem|Speichern|Opslaan|Enregistrer|Guardar|Salva|Salvar|Zapisz",
            "Saved|Tallennettu|Sparat|Lagret|Gemt|Gespeichert|Opgeslagen|Enregistré|Guardado|Salvato|Salvo|Zapisano",
            "Search|Hae|Sök|Søk|Søg|Suchen|Zoeken|Rechercher|Buscar|Cerca|Buscar|Szukaj",
            "Select|Valitse|Markera|Merk|Markér|Auswählen|Selecteren|Sélectionner|Seleccionar|Seleziona|Selecionar|Zaznacz",
            "Send|Lähetä|Skicka|Send|Send|Senden|Versturen|Envoyer|Enviar|Invia|Enviar|Wyślij",
            "Shape|Muoto|Form|Form|Form|Form|Vorm|Forme|Forma|Forma|Forma|Kształt",
            "Show|Näytä|Visa|Vis|Vis|Anzeigen|Tonen|Afficher|Mostrar|Mostra|Mostrar|Pokaż",
            "Show all|Näytä kaikki|Visa alla|Vis alle|Vis alle|Alle anzeigen|Alles tonen|Tout afficher|Mostrar todo|Mostra tutto|Mostrar tudo|Pokaż wszystko",
            "Signed in|Kirjauduttu sisään|Inloggad|Logget inn|Logget ind|Angemeldet|Ingelogd|Connecté|Sesión iniciada|Accesso effettuato|Sessão iniciada|Zalogowano",
            "Smaller|Pienennä|Förminska|Forminsk|Formindsk|Verkleinern|Verkleinen|Réduire|Reducir|Riduci|Reduzir|Pomniejsz",
            "Status|Tila|Status|Status|Status|Status|Status|Statut|Estado|Stato|Status|Status",
            "Text|Teksti|Text|Tekst|Tekst|Text|Tekst|Texte|Texto|Testo|Texto|Tekst",
            "That is not right, try again|Väärin, yritä uudelleen|Det stämmer inte, försök igen|Det stemmer ikke, prøv igjen|Det passer ikke, prøv igen|Das stimmt nicht, versuch es noch einmal|Dat klopt niet, probeer het opnieuw|Ce n’est pas correct, réessayez|No es correcto, inténtalo de nuevo|Non è corretto, riprova|Não está certo, tente de novo|To się nie zgadza, spróbuj ponownie",
            "Title|Otsikko|Rubrik|Tittel|Titel|Titel|Titel|Titre|Título|Titolo|Título|Tytuł",
            "To|Päättyy|Till|Til|Til|Bis|Tot|Fin|Hasta|Alle|Até|Do",
            "Today|Tänään|Idag|I dag|I dag|Heute|Vandaag|Aujourd’hui|Hoy|Oggi|Hoje|Dzisiaj",
            "Tomorrow|Huomenna|Imorgon|I morgen|I morgen|Morgen|Morgen|Demain|Mañana|Domani|Amanhã|Jutro",
            "Tools|Työkalut|Verktyg|Verktøy|Værktøjer|Werkzeuge|Gereedschap|Outils|Herramientas|Strumenti|Ferramentas|Narzędzia",
            "Undo|Kumoa|Ångra|Angre|Fortryd|Rückgängig|Ongedaan maken|Annuler|Deshacer|Annulla|Desfazer|Cofnij",
            "Value|Arvo|Värde|Verdi|Værdi|Wert|Waarde|Valeur|Valor|Valore|Valor|Wartość",
            "Want to be reminded?|Haluatko muistutuksen?|Vill du bli påmind?|Vil du bli påminnet?|Vil du mindes om det?|Möchtest du erinnert werden?|Wil je een herinnering?|Voulez-vous un rappel ?|¿Quieres un aviso?|Vuoi un promemoria?|Quer um lembrete?|Przypominać?",
            "When|Milloin|När|Når|Hvornår|Wann|Wanneer|Quand|Cuándo|Quando|Quando|Kiedy",
            "Write a message|Kirjoita viesti|Skriv ett meddelande|Skriv en melding|Skriv en besked|Nachricht schreiben|Schrijf een bericht|Écrire un message|Escribe un mensaje|Scrivi un messaggio|Escreva uma mensagem|Napisz wiadomość",
            "Write it like name@example.com|Kirjoita muodossa nimi@example.com|Skriv som namn@example.com|Skriv som navn@example.com|Skriv som navn@example.com|So schreiben: name@example.com|Schrijf het als naam@example.com|À écrire comme nom@example.com|Escríbelo como nombre@example.com|Scrivilo come nome@example.com|Escreva como nome@example.com|Wpisz tak: nazwa@example.com",
            "Yearly|Vuosittain|Per år|Per år|Pr. år|Jährlich|Per jaar|Par an|Al año|All’anno|Por ano|Rocznie",
            "Yesterday|Eilen|Igår|I går|I går|Gestern|Gisteren|Hier|Ayer|Ieri|Ontem|Wczoraj",
            "You are on % now|Tilauksesi on nyt %|Du har nu %|Du har nå %|Du har nu %|Du hast jetzt %|Je hebt nu %|Vous avez maintenant %|Ahora tienes %|Ora hai %|Agora você tem %|Masz teraz %",
            "You are told at % when something is due|Muistutus tulee klo %, kun jotain on hoidettava|Du får veta kl. % när något ska göras|Du får beskjed kl. % når noe må gjøres|Du får besked kl. %, når noget skal gøres|Um % erfährst du, was ansteht|Om % hoor je wat er moet gebeuren|À %, vous saurez ce qui est à faire|Te avisa a las % si toca algo|Alle % ti dice cosa c’è da fare|Às % avisa o que há para fazer|O % przypomni, co jest do zrobienia",
            "Your plan|Tilauksesi|Ditt abonnemang|Ditt abonnement|Dit abonnement|Dein Tarif|Jouw abonnement|Votre formule|Tu plan|Il tuo piano|Seu plano|Twój plan",
            "% late|% myöhässä|% försenad|% forsinket|% forsinket|% überfällig|% te laat|% de retard|% de retraso|% di ritardo|% de atraso|% po terminie",
            "Give out|Luovuta|Lämna ut|Lever ut|Udlever|Ausgeben|Uitgeven|Remettre|Entregar|Consegna|Entregar|Wydaj",
            "Returned|Palautettu|Återlämnad|Returnert|Returneret|Zurückgegeben|Teruggebracht|Rendu|Devuelto|Restituito|Devolvido|Zwrócone",
            "Time|Kello|Tid|Tid|Tid|Uhrzeit|Tijd|Heure|Hora|Ora|Hora|Godzina",
            "Start|Käynnistä|Starta|Start|Start|Starten|Starten|Démarrer|Iniciar|Avvia|Iniciar|Uruchom",
            "Stop|Pysäytä|Stoppa|Stopp|Stop|Stoppen|Stoppen|Arrêter|Detener|Ferma|Parar|Zatrzymaj",
            "Restart|Käynnistä uudelleen|Starta om|Start på nytt|Genstart|Neu starten|Opnieuw starten|Redémarrer|Reiniciar|Riavvia|Reiniciar|Uruchom ponownie",
            "Command|Komento|Kommando|Kommando|Kommando|Befehl|Opdracht|Commande|Comando|Comando|Comando|Polecenie",
            "Type a command|Kirjoita komento|Skriv ett kommando|Skriv en kommando|Skriv en kommando|Befehl eingeben|Typ een opdracht|Saisir une commande|Escribe un comando|Scrivi un comando|Digite um comando|Wpisz polecenie",
            "Starting|Käynnistyy|Startar|Starter|Starter|Startet|Start op|Démarrage|Iniciando|Avvio in corso|Iniciando|Uruchamianie",
            "Stopping|Pysähtyy|Stoppar|Stopper|Stopper|Stoppt|Stopt|Arrêt en cours|Deteniendo|Arresto in corso|Parando|Zatrzymywanie",
            "Restarting|Käynnistyy uudelleen|Startar om|Starter på nytt|Genstarter|Startet neu|Start opnieuw op|Redémarrage|Reiniciando|Riavvio in corso|Reiniciando|Ponowne uruchamianie",
            "Running|Käynnissä|Igång|Kjører|Kører|Läuft|Actief|En marche|En marcha|In funzione|Em execução|Działa",
            "Stopped|Pysäytetty|Stoppad|Stoppet|Stoppet|Gestoppt|Gestopt|Arrêté|Detenido|Fermo|Parado|Zatrzymano",
            "Copied|Kopioitu|Kopierat|Kopiert|Kopieret|Kopiert|Gekopieerd|Copié|Copiado|Copiato|Copiado|Skopiowano",
            "Address|Osoite|Adress|Adresse|Adresse|Adresse|Adres|Adresse|Dirección|Indirizzo|Endereço|Adres",
            "Version|Versio|Version|Versjon|Version|Version|Versie|Version|Versión|Versione|Versão|Wersja",
            "In use|Käytössä|I bruk|I bruk|I brug|In Gebrauch|In gebruik|Utilisé|En uso|In uso|Em uso|W użyciu"
        };
    }
}
