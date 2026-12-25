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
  const plain=!spec.picture, own=(spec.colours||[]).map(x=>/^#?([0-9a-f]{6})$/i.exec(String(x).trim())).filter(Boolean).map(m=>[0,2,4].map(i=>parseInt(m[1].substr(i,2),16)));
  if(plain){ const k=document.createElement('canvas'); k.width=32; k.height=20; const x=k.getContext('2d'); x.fillStyle=own.length?hex(own[0]):'#f1f2ee'; x.fillRect(0,0,32,20); spec.picture={small:k.toDataURL(),w:1600,h:1000}; }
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
  const lightest=kinds.filter(k=>k.n>.03).sort((a,b)=>b.L-a.L)[0]||{L:.95,C:.01,h:body}, darkest=kinds.filter(k=>k.n>.02).sort((a,b)=>a.L-b.L)[0]||{L:.2,C:.01,h:body};
  let paper=lch(Math.max(.945,Math.min(.972,lightest.L+.12)),Math.min(deg(lightest.C>.008?lightest.h:body)>30&&deg(lightest.C>.008?lightest.h:body)<115?.007:.018,Math.max(.005,lightest.C*.45)),lightest.C>.008?lightest.h:body), ink=lch(clamp(darkest.L*.7,.17,.26),Math.min(.035,darkest.C*.6+.008),darkest.C>.012?darkest.h:body), night=lch(clamp(darkest.L*.8,.19,.27),Math.min(.045,darkest.C*.7+.012),darkest.C>.012?darkest.h:body);
  let white=lch(.985,.004,lightest.h);
  if(own.length>1){ const [a,b]=[own[0],own[1]].sort((p,q)=>lum(q)-lum(p)), A=lab(...a), B=lab(...b); paper=A[0]>.8?a:lch(.955,Math.min(.03,Math.hypot(A[1],A[2])),Math.atan2(A[2],A[1])); ink=B[0]<.45?b:lch(.22,Math.min(.05,Math.hypot(B[1],B[2])),Math.atan2(B[2],B[1])); night=B[0]<.36?b:ink; white=A[0]>.93?a:white; }
  const given=own.length>2?own[2]:null, tone=given?(([L,x,y])=>({L,C:Math.hypot(x,y),h:Math.atan2(y,x)}))(lab(...given)):{L:pop.L,C:clamp(pop.C*(pop.n<.02?1.75:1.2),.13,.22),h:pop.h}, glows=deg(tone.h)>40&&deg(tone.h)<118;
  let accent=given||(glows?lch(clamp(tone.L+.08,.76,.86),clamp(tone.C,.14,.18),tone.h):lch(clamp(tone.L,.5,.6),tone.C,tone.h)), onAccent=ink;
  if(!glows&&ratio(lum(accent),lum(white))>=2.9){ let L=lab(...accent)[0]; while(ratio(lum(accent),lum(white))<4.55&&L>.3) accent=lch(L-=.006,tone.C,tone.h); onAccent=white; }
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
  const splits=(text,most,up1)=>{ const w=text.trim().split(/\s+/), out=[]; const go=(i,l)=>{ if(i===w.length){ out.push(l); return; } if(l.length>=most) return; for(let j=i+1;j<=w.length;j++) go(j,[...l,w.slice(i,j).join(' ')]); }; if(w.length<=9) go(0,[]); else out.push([text]); const best={}; for(const l of out){ const s=shape(l,up1), k=l.length, rag=s.wide-Math.min(...s.w)*.25+l.filter((x,j)=>l.length>1&&/^(a|an|the|of|in|on|to|for|and|or|at|by|we|i|it|is)$/i.test(x)).length*2+l.filter(x=>/\s(a|an|the|of|in|on|to|for|and|or|at|by)$/i.test(x)).length*.5; if(!best[k]||rag<best[k].rag) best[k]={rag,s}; } return Object.values(best).map(b=>b.s); };
  const place=(v,g)=>{ const T=(g.top||0)*v.h, L=(g.left||0)*v.w, W=v.w-L-(g.right||0)*v.w, H=v.h-T-(g.low||0)*v.h, wide=W/H>=ar, dw=(wide?W:H*ar)*g.z, dh=(wide?W/ar:H)*g.z; return {x:L+(W-dw)*g.ox,y:T+(H-dh)*g.oy,w:dw,h:dh,T,L,W,H}; };
  const cell=(p,x,y)=>{ const u=(x-p.x)/p.w, w=(y-p.y)/p.h; return u<0||w<0||u>=1||w>=1?-1:Math.floor(w*GH)*GW+Math.floor(u*GW); };
  const inside=(p,v)=>{ if(!sub) return 1; const a=Math.max(p.x+sub.x0*p.w,p.L), b=Math.min(p.x+sub.x1*p.w,p.L+p.W), c=Math.max(p.y+sub.y0*p.h,p.T), d=Math.min(p.y+sub.y1*p.h,p.T+p.H); return clamp(b-a,0,1e9)*clamp(d-c,0,1e9)/((sub.x1-sub.x0)*p.w*(sub.y1-sub.y0)*p.h); };
  const sizes={ wide:[{w:1440,h:804},{w:1920,h:984},{w:1180,h:724}], tall:[{w:390,h:692},{w:360,h:568},{w:820,h:1060}] }, full={ wide:[{w:1440,h:900},{w:1920,h:1080},{w:1180,h:820}], tall:[{w:390,h:844},{w:360,h:720},{w:820,h:1180}] };
  return { spec, plain, ar, sub, doubt, kinds, pop, colours:{paper:hex(paper),ink:hex(ink),night:hex(night),white:hex(white),accent:hex(accent),onAccent:hex(onAccent)}, tools:{lab,shape,splits,place,cell,over,inside,Y,Busy,Mask,OK,GW,GH,sizes,full,lum,ratio,hex,lch,paper,ink,night,white,accent,onAccent,lightest,darkest,body,turn,clamp,mean,setHead,cx,faces} };
}
async function openings(spec){
  const c=await compose(spec), t=c.tools, {clamp,ratio,lum,hex}=t, sub=c.sub, ar=c.ar, solid=!!(sub&&spec.front&&c.doubt<.26), list=[];
  const Yw=lum(t.white), Yk=lum(t.ink), inks=[['white',Yw],['ink',Yk]], EDGE={wide:spec.edge||.044,tall:spec.edge||.052}, NAV={wide:84,tall:64}, one=spec.format||null, F=one?(one.w>one.h*1.04?'wide':'tall'):null, crew=one?String(spec.line||'').split(/\s*[;|\n]\s*/).filter(Boolean).slice(0,4):[];
  if(one){ const k=F==='wide'?1440:390, band=one.slide?.13:F==='wide'?.16:crew.length>2?.155:.14, v={w:k,h:k*one.h*(1-band)/one.w}; t.sizes.wide=[v]; t.sizes.tall=[v]; const named=(spec.name||'').trim().toLowerCase()!==(spec.headline||'').trim().toLowerCase(); NAV.wide=named?84:46; NAV.tall=named?56:24; if(!named) spec.name=''; }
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
      for(const [g,p,vis] of ways) for(const side of ['left','right']) for(const at of [0,.5,1]){ if(side==='right'&&(tall||wide>.6*v.w)) continue; const x=side==='left'?e:v.w-e-wide, y0=NAV[fmt]+(tall?6:10), room=v.h-y0-e*(tall?1.4:.7)-hh; if(room<0) continue; const y=y0+room*at;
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
  const links=spec.links||[], run=x=>x.length*9.4;
  const bar=(p,v,fmt,groundY,only)=>{ const e=EDGE[fmt]*v.w, wide=fmt==='tall'?run(links[links.length-1]||''):links.reduce((a,l)=>a+run(l)+29,-29), pick=(x,w)=>inks.map(([k,Y])=>({k,...small(x,20,Math.max(30,w),28,p,Y,groundY)})).sort((a,b)=>a.bad-b.bad)[0], ind=fmt==='tall'?'  ':'';
    const css=(sel,r,side)=>r.bad>.07?`${ind}${sel} { padding-inline: .9rem; margin-${side}: -.9rem; border-radius: var(--radius); background: var(--ground); color: var(--ink); }\n${sel.endsWith('nav')?`${ind}.bar nav { padding-inline: 0; margin-right: 0; }\n${ind}.bar nav a:last-child { margin-right: 0; }\n`:''}`:`${ind}${sel} { color: ${inkOf(r.k)};${fmt==='tall'?' background: none; padding-inline: 0;':''} }\n`;
    return (only==='nav'?'':css('.bar .name',pick(e,run(spec.name||'')*1.1),'left'))+(wide>0?css('.bar nav',pick(v.w-e-wide,wide),'right'):''); };
  const pic=(cls,src,alt)=>`    <img class=""${cls}"" src=""${esc(src)}"" alt=""${esc(alt)}"" width=""${spec.picture.w}"" height=""${spec.picture.h}"">\n`;
  const corner=['.6rem','0','99px','.35rem'][seed%4];
  const plain=x=>/^[\w .-]+$/.test(x)?x:'', face=f=>`""${f.family}"", ${f.kind||'sans-serif'}`;
  const type=(()=>{ const S=100; t.setHead(S); const w=t.cx.measureText('Prices and opening hours in Tampere').width/S/35, m=t.cx.measureText('Hxg'), up=t.cx.measureText('H').actualBoundingBoxAscent/S, dn=t.cx.measureText('g').actualBoundingBoxDescent/S, big=clamp(1.72/w,2.5,5.1); return {w,big,lead:round(clamp(up+dn+.12,.98,1.12))}; })();
  const mid=[.38,.34,.42,.5][seed%4];
  const vars=(g,dark)=>`:root {
  --ground: ${g.ground}; --ink: ${g.ink}; --accent: ${g.accent}; --on-accent: ${g['on-accent']};
  --raised: ${dark?'color-mix(in oklch, var(--ground), #fff 7%)':'color-mix(in oklch, var(--ground), #fff 65%)'}; --soft: color-mix(in oklch, var(--ink) 74%, var(--ground)); --line: color-mix(in oklch, var(--ink) 20%, transparent); --mark: ${g.mark}; --dark: ${c.colours.ink}; --field: var(--raised); --field-ink: var(--ink);
  --radius: ${corner}; --edge: clamp(1.25rem, 4.4vw, 6rem); --gap: clamp(1.5rem, 4vw, 5rem); --rest: clamp(5rem, 11vw, 11rem); --mid: calc((100% - var(--gap)) * ${mid} + var(--gap));
  --columns: minmax(0, ${mid}fr) minmax(0, ${round(1-mid)}fr); --turned: minmax(0, ${round(1-mid)}fr) minmax(0, ${mid}fr);
  --text: ${t.faces.text.weight} clamp(1.0625rem, 1rem + .2vw, 1.1875rem)/1.6 ${face(t.faces.text)}; --head: ${t.faces.head.weight} 1em/1 ${face(t.faces.head)}; --track: ${t.faces.head.track||0}em; --lead: ${type.lead};
  --h2: clamp(${round(type.big*.66)}rem, ${round(type.big*.5)}rem + ${round(type.big*.55,2)}vw, ${round(type.big*1.12)}rem); --h3: clamp(${round(type.big*.4)}rem, ${round(type.big*.34)}rem + ${round(type.big*.2,2)}vw, ${round(type.big*.56)}rem);
  --out: cubic-bezier(.22, 1, .36, 1); --move: cubic-bezier(.77, 0, .18, 1);
}`;
  const sheet=(o,css,inner,facts,word,caps)=>{ const g={ground:c.colours.paper,ink:c.colours.ink,accent:c.colours.accent,'on-accent':c.colours.onAccent,...o}, dark=!!o.ground, block=facts==='block', loud=facts==='loud'; g.mark=ratio(lum(t.accent),dark?lum(t.night):lum(t.paper))>=3?'var(--accent)':'var(--ink)'; if(one) return cover({vars:vars(g,dark),dark},css,inner,facts,word,caps); return {vars:vars(g,dark),css:`.opening { display: grid; grid-template-rows: 1fr auto; height: 100svh; min-height: 34rem; }
.scene { position: relative; min-height: 0; overflow: clip; container-type: size; }
.scene > * { position: absolute; max-width: none; }
.scene h1 { white-space: nowrap; text-wrap: nowrap;${t.faces.head.stretch?` font-stretch: ${t.faces.head.stretch};`:''}${caps?' text-transform: uppercase;':''} }
.scene > .front { pointer-events: none; }
.bar { inset: 0 0 auto; z-index: 3; display: flex; justify-content: space-between; align-items: center; gap: 1.5rem; padding: .8rem var(--edge); }
.bar a { display: inline-flex; align-items: center; min-height: 2.75rem; color: inherit; text-decoration: none; }
.bar .name { font-weight: 600; font-size: 1.2rem; }
.bar nav { display: flex; }
.bar nav a { padding-inline: .9rem; }
.bar nav a:last-child { margin-right: -.9rem; }
@media (hover: hover) { .bar nav a:hover { text-decoration: underline; } }
${block?`.facts { display: grid; grid-template-columns: 1fr minmax(18rem, 34%); }
.facts p { align-self: center; max-width: 52ch; padding: 1.4rem 2rem 1.4rem var(--edge); line-height: 1.45; }
.facts .button { justify-content: flex-start; min-height: 6rem; padding: 0 var(--edge) 0 2rem; border-radius: 0; font-size: 1.35rem; }
`:`.facts { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: .9rem 2rem; padding: 1.4rem var(--edge);${loud?' background: var(--accent); color: var(--on-accent);':''} }
.facts p { max-width: 52ch; line-height: 1.45; }
${loud?'.facts .button { background: var(--on-accent); color: var(--accent); }\n':''}`}.tall { display: none; }
${css}@media (max-aspect-ratio: 4/5) {
  .tall { display: inline; } .wide-only { display: none; }
  .bar nav a:not(:last-child) { display: none; }
${block?`  .facts { grid-template-columns: 1fr; }
  .facts p { padding: 1.1rem var(--edge); }
  .facts .button { min-height: 3.75rem; padding: 0 var(--edge); font-size: 1.15rem; }
`:`  .facts { padding-block: 1.1rem 1.25rem; }
`}}
@media (prefers-reduced-motion: no-preference) { .scene h1 { animation: rise .9s .1s var(--out) both; } @keyframes rise { from { translate: 0 14%; opacity: 0; } } }
`,html:`<header class=""opening"" id=""top"">
  <div class=""scene"">
${inner}    <div class=""bar""><a class=""name"" href=""#top"">${esc(spec.name)}</a><nav>${(spec.links||[]).map(l=>`<a href=""#${slug(l)}"">${esc(l)}</a>`).join('')}</nav></div>
  </div>
  <div class=""facts""><p>${word?`<strong>${esc(spec.headline)}</strong><br>`:''}${esc(spec.line)}</p><a class=""button"" href=""#${slug((spec.links||[]).find(l=>/contact|book|order|yhteys|varaa|tilaa/i.test(l))||'contact')}"">${esc(spec.button)}</a></div>
</header>
`}; };
  const cover=(g,css,inner,facts,word,caps)=>{ const loud=facts!=='strip'||seed%2===1, dark=lum(t.white)>.5&&g.dark; return {vars:g.vars.replace(/--edge: [^;]+;/,`--edge: ${round(EDGE[F]*100,1)}cqw; --title: ${Math.round(clamp(type.big*14.4,38,72))}px;`),css:`.cover { display: grid; grid-template: minmax(0, 1fr) auto / minmax(0, 1fr); gap: 0; padding: 0; container-type: inline-size; }
.scene { position: relative; min-height: 0; overflow: clip; container-type: size; }
.scene > * { position: absolute; max-width: none; }
.cover h1 { max-width: none; margin: 0; font: var(--head); letter-spacing: var(--track); font-stretch: var(--stretch, 100%); white-space: nowrap; text-wrap: nowrap;${caps?' text-transform: uppercase;':''} }
.bar { inset: 0 0 auto; z-index: 3; padding: ${F==='wide'?'2.2cqw':'3.4cqw'} var(--edge); }
.bar .name { font-weight: 600; font-size: ${F==='wide'?1.7:3.1}cqw; line-height: 1.2; }
.cover .facts { display: grid; grid-template-columns: ${crew.length+(word?1:0)>1?`repeat(${crew.length+(word?1:0)}, auto)`:'1fr'}; justify-content: space-between; align-items: start; gap: 0 3cqw; padding: ${F==='wide'?'2.1cqw':'4cqw'} var(--edge) ${F==='wide'?'2.4cqw':'4.6cqw'}; font-size: ${one.slide?1.9:F==='wide'?2.1:crew.length+(word?1:0)<3?3.7:crew.length+(word?1:0)<4?3.1:2.75}cqw; font-weight: ${one.slide?400:600}; line-height: 1.3;${loud?' background: var(--accent); color: var(--on-accent);':' background: var(--ground);'} }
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
    for(const g of turnBy(grounds,seed)) lay('type'+g.n,'Letters fill the screen, '+g.n,3-(list.length*.1),sheet(g.o,`${g.loud?`.scene { background: var(--accent); color: var(--on-accent); }\n`:''}.scene h1 { ${size(w.s,w.fs,V,true)} left: var(--edge); bottom: ${round(EDGE.wide*.55*100,1)}cqw; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U,true)} bottom: ${round(EDGE.tall*1.2*100,1)}cqw; }
}
`,`    <h1>${breaks(w.s,m.s)}</h1>\n`,g.loud?'strip':'block'),{});
    for(const g of turnBy(grounds,seed+1).slice(0,2)) lay('foot'+g.n,'Headline at the foot, '+g.n,2.6-(list.length*.05),sheet(g.o,`${g.loud?`.scene { background: var(--accent); color: var(--on-accent); }\n`:''}.scene h1 { ${size(lw.s,lw.fs,V,true)} left: var(--edge); bottom: ${round(EDGE.wide*.55*100,1)}cqw; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(lm.s,lm.fs,U,true)} bottom: ${round(EDGE.tall*1.2*100,1)}cqw; }
}
`,`    <h1>${breaks(lw.s,lm.s)}</h1>\n`,g.loud?'loud':'strip'),{}); }
  if(spec.shot){ const sr=spec.shot.w/spec.shot.h, img=`    <img class=""shot"" src=""${esc(spec.shot.src)}"" alt=""${esc(spec.alt)}"" width=""${spec.shot.w}"" height=""${spec.shot.h}"">\n`, look=`.scene .shot { height: auto; border-radius: .7rem; box-shadow: 0 0 0 1px color-mix(in oklch, var(--dark) 16%, transparent), 0 2px 6px color-mix(in oklch, var(--dark) 12%, transparent), 0 32px 80px -18px color-mix(in oklch, var(--dark) 46%, transparent); }\n`;
    const [w,m]=both((f)=>f==='wide'?biggest(f,2,.3,1):biggest(f,4,.36,1),()=>0,()=>0), b=one&&F==='tall'?w:biggest('wide',4,.62,.46), hw=w.s.high*w.fs, hm=m.s.high*m.fs, topW=NAV.wide+8, topM=NAV.tall+8;
    for(const g of turnBy(grounds,seed)){ const bg=g.loud?`.scene { background: var(--accent); color: var(--on-accent); }\n`:'';
      lay('under'+g.n,'The program under the headline, '+g.n,3-(list.length*.1),sheet(g.o,`${bg}${look}.scene h1 { ${size(w.s,w.fs,V)} left: var(--edge); top: ${round((topW-4)/V.w*100,2)}cqw; }
.scene .shot { left: var(--edge); width: ${sr>1.2?'calc(100cqw - 2 * var(--edge))':'min(60cqw, 100cqh)'}; top: ${round((topW+hw+44)/V.w*100,2)}cqw; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} top: ${round((topM-2)/U.w*100,2)}cqw; }
  .scene .shot { width: ${sr>1.2?Math.round(100*Math.min(2.1,1.25*sr)):88}cqw; top: ${round((topM+hm+28)/U.w*100,2)}cqw; }
}
`,`    <h1>${breaks(w.s,m.s)}</h1>\n`+img,g.loud?'strip':'block'),{});
      lay('besideshot'+g.n,'The program beside the headline, '+g.n,2.9-(list.length*.1),sheet(g.o,`${bg}${look}.scene h1 { ${size(b.s,b.fs,V,true)} left: var(--edge); top: ${round((topW+20)/V.h*100,1)}cqh; }
.scene .shot { left: ${round(EDGE.wide*100+(b.s.wide*b.fs)/V.w*100+4.5,1)}cqw; width: ${sr>1.2?80:46}cqw; top: ${round((topW+10)/V.h*100,1)}cqh; }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} top: ${round((topM-2)/U.w*100,2)}cqw; }
  .scene .shot { left: var(--edge); width: ${sr>1.2?Math.round(100*Math.min(2.1,1.25*sr)):88}cqw; top: ${round((topM+hm+28)/U.w*100,2)}cqw; }
}
`,`    <h1>${breaks(b.s,m.s)}</h1>\n`+img,'strip'),{}); } }
  if(!c.plain&&!spec.shot){
  if(solid) for(const kind of ['headline','word']){ if(kind==='word'&&!spec.word) continue; const [w,m]=both(behind,()=>texts(2,kind),()=>texts(4,kind)); if(!w||!m) continue;
    lay('behind',kind==='word'?'The name behind the subject':'The headline behind the subject',(w.score+m.score)/2+(kind==='word'?-.1:.15),sheet({},`${one?grown(w.g).replace(/^  /gm,''):''}.scene .picture, .scene .front { left: 0; width: 100%; object-fit: cover; ${layer(w.g)} }
.scene h1 { ${size(w.s,w.fs,V)} ${across(w)} ${glued(w.g,w.s,w.vp)} color: ${inkOf(w.ink)}; }
${bar(t.place(V,w.g),V,'wide',topY)}@media (max-aspect-ratio: 4/5) {
${grown(m.g)}  .scene .picture, .scene .front { ${layer(m.g)} }
  .scene h1 { ${size(m.s,m.fs,U)} ${across(m)} ${glued(m.g,m.s,m.vp)} color: ${inkOf(m.ink)}; }
${bar(t.place(U,m.g),U,'tall',topY)}}
`,pic('picture',spec.picture.src,spec.alt)+`    <h1>${breaks(w.s,m.s)}</h1>\n`+pic('front',spec.front.src,''),facts(2),kind==='word'),{w:{g:w.g,cov:round(w.r.cov),low:round(w.r.low),hid:w.r.hid,busy:round(w.r.busy,3)},t:{g:m.g,cov:round(m.r.cov),low:round(m.r.low),hid:m.r.hid}}); }
  { const [w,m]=both(calm,()=>texts(3),()=>texts(4)); if(w&&m) lay('calm','In a calm place of the picture',(w.score+m.score)/2+.2,sheet({},`${one?grown(w.g).replace(/^  /gm,''):''}.scene .picture { left: 0; width: 100%; object-fit: cover; ${layer(w.g)} }
.scene h1 { ${size(w.s,w.fs,V,true)} left: ${w.side==='left'?'var(--edge)':round(w.x/V.w*100,1)+'cqw'}; ${w.at===1?`bottom: ${round(EDGE.wide*.7*100,1)}cqw`:`top: ${round((w.y-4)/V.h*100,1)}cqh`}; color: ${inkOf(w.ink)}; }
${bar(t.place(V,w.g),V,'wide',topY)}@media (max-aspect-ratio: 4/5) {
${grown(m.g)}  .scene .picture { ${layer(m.g)} }
  .scene h1 { ${size(m.s,m.fs,U,true)} left: var(--edge); ${m.at===1?`top: auto; bottom: ${round(EDGE.tall*1.4*100,1)}cqw`:`bottom: auto; top: ${round((m.y-2)/U.h*100,1)}cqh`}; color: ${inkOf(m.ink)}; }
${bar(t.place(U,m.g),U,'tall',topY)}}
`,pic('picture',spec.picture.src,spec.alt)+`    <h1>${breaks(w.s,m.s)}</h1>\n`,facts(1)),{w:{g:w.g,side:w.side,at:w.at,busy:round(w.r.busy,3),low:round(w.r.low)},t:{g:m.g,at:m.at,busy:round(m.r.busy,3)}}); }
  if(solid) for(const kind of ['headline','word']){ if(kind==='word'&&!spec.word) continue; const caps=loudCaps&&(seed+(kind==='word'?1:0))%2===0, [w,m]=both(free,()=>texts(2,kind,caps),()=>texts(4,kind,caps)); if(!w||!m) continue;
    const loud=t.accent, on=ratio(lum(loud),Yk)>=3.4?t.ink:t.white, q=(n,v)=>round(n/v.w*100,2), top=(b,v)=>`max(${q(b.p.y,v)}cqw, 100cqh - ${q(v.h-b.p.y,v)}cqw)`, put=(b,v)=>`width: ${q(b.p.w,v)}cqw; height: auto; left: ${q(b.p.x,v)}cqw; top: ${top(b,v)};`, words=(b,v)=>`top: calc(${top(b,v)} + ${q(b.y-b.p.y,v)}cqw - ${round(base(b.s,b.s.lead),3)}em);`;
    lay('free',kind==='word'?'Cut out on one colour, with the name':'Cut out on one colour',(w.score+m.score)/2-.2+(kind==='word'?-.1:.15),sheet({},`.scene { background: ${hex(loud)}; color: ${hex(on)}; }
.scene h1 { ${size(w.s,w.fs,V)} ${across(w)} ${words(w,V)} }
.scene .front { ${put(w,V)} }
@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} ${across(m)} ${words(m,U)} }
  .scene .front { ${put(m,U)} }
}
`,`    <h1>${breaks(w.s,m.s)}</h1>\n`+pic('front',spec.front.src,spec.alt),'strip',kind==='word',caps),{w:{hs:w.hs,deep:w.deep,cov:round(w.r.cov),hid:w.r.hid},t:{hs:m.hs,deep:m.deep,cov:round(m.r.cov),hid:m.r.hid}}); }
  { const caps=loudCaps&&seed%3===1, [w,m]=both(frame,()=>texts(2,'',caps),()=>texts(4,'',caps)); if(w&&m) for(const dark of [false,true]){
    const hang=(b,v)=>{ const h=100*b.z/ar, y=v.h/v.w*100-b.vc*h; return `max(${round(y,2)}cqw, 100cqh - ${round(h,2)}cqw)`; }, im=(b,v)=>`left: ${round(-(b.z-1)*100*b.ox,2)}cqw; width: ${round(b.z*100,1)}cqw; height: auto; top: ${hang(b,v)};`, on=(b,v)=>`top: calc(${hang(b,v)} + ${round(b.vb*100*b.z/ar,2)}cqw - ${round(b.up+(b.s.lines.length-1)*b.s.lead+base(b.s,b.s.lead),3)}em);`, cut=b=>`  .scene .picture { clip-path: inset(${pc(b.vb)} 0 0); }\n${solid?`  .scene .front { clip-path: inset(0 0 ${pc(1-Math.min(1,b.vb+.02))}); }\n`:''}`;
    lay('frame',dark?'Out of the frame, dark':'Out of the frame',(w.score+m.score)/2-(dark?.1:0),sheet(dark?{ground:c.colours.night,ink:c.colours.white}:{},`.scene h1 { ${size(w.s,w.fs,V)} left: var(--edge); ${on(w,V)} }
.scene .picture, .scene .front { ${im(w,V)} }
${cut(w).replace(/^  /gm,'')}@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} ${on(m,U)} }
  .scene .picture, .scene .front { ${im(m,U)} }
${cut(m)}}
`,pic('picture',spec.picture.src,spec.alt)+`    <h1>${breaks(w.s,m.s)}</h1>\n`+(solid?pic('front',spec.front.src,''):''),dark?facts(1):facts(0),false,caps),{w:{z:w.z,vb:w.vb,vc:w.vc,rise:round(w.rise),cov:round(w.r.cov),hid:w.r.hid},t:{z:m.z,vb:m.vb,rise:round(m.rise),hid:m.r.hid}}); } }
  if(F!=='tall'){ const w=beside(texts(3)), m=w&&(one?w:frame('tall',texts(4))); if(w&&m){ const dark=w.ink==='white', b=m, cross=solid&&w.r.cov>.004, hang=b=>{ const h=100*b.z/ar; return `max(${round(U.h/U.w*100-b.vc*h,2)}cqw, 100cqh - ${round(h,2)}cqw)`; };
    lay('beside','Beside the picture',(w.score+m.score)/2,sheet(dark?{ground:c.colours.night,ink:c.colours.white}:{},`.scene h1 { ${size(w.s,w.fs,V,true)} left: var(--edge); ${w.at===1?`bottom: ${round(EDGE.wide*.7*100,1)}cqw`:`top: ${round((w.y-4)/V.h*100,1)}cqh`}; }
.scene .picture, .scene .front { left: ${round(w.L*100,1)}cqw; width: ${round(100-w.L*100,1)}cqw; height: 100cqh; object-fit: cover; object-position: ${pc(w.g.ox)} ${pc(w.g.oy)}; }
${bar(t.place(V,w.g),V,'wide',dark?lum(t.night):lum(t.paper),'nav')}${cross?'':'.scene .front { display: none; }\n'}@media (max-aspect-ratio: 4/5) {
  .scene h1 { ${size(m.s,m.fs,U)} bottom: auto; top: calc(${hang(b)} + ${round(b.vb*100*b.z/ar,2)}cqw - ${round(b.up+(b.s.lines.length-1)*b.s.lead+base(b.s,b.s.lead),3)}em); }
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
}";

        public const string Screens = @"const ICONS={archive:'M4 3.5L14 3.5C14.55 3.5 15 3.95 15 4.5L15 6C15 6.55 14.55 7 14 7L4 7C3.45 7 3 6.55 3 6L3 4.5C3 3.95 3.45 3.5 4 3.5ZM4 7L4 13.4C4 14.28 4.72 15 5.6 15L12.4 15C13.28 15 14 14.28 14 13.4L14 7M7.5 10L10.5 10',arrowdown:'M9 4L9 14M4.5 9.5L9 14L13.5 9.5',arrowup:'M9 14V4M4.5 8.5L9 4L13.5 8.5',ask:'M5.6 3L12.4 3C13.84 3 15 4.16 15 5.6L15 10.4C15 11.84 13.84 13 12.4 13L9 13L5.6 15.9L5.6 13C4.16 13 3 11.84 3 10.4L3 5.6C3 4.16 4.16 3 5.6 3ZM7.6 6.6C7.81 6.01 8.37 5.61 9 5.6C9.83 5.6 10.5 6.27 10.5 7.1C10.5 8.1 9 8.2 9 9.2M9 10.9h.01',back:'M14 9L4 9M8.5 4.5L4 9L8.5 13.5',bell:'M9 3a4.2 4.2 0 0 1 4.2 4.2C13.2 10.8 14.5 11.9 14.5 11.9H3.5S4.8 10.8 4.8 7.2A4.2 4.2 0 0 1 9 3ZM7.6 14.3C7.9 14.9 8.4 15.2 9 15.2S10.1 14.9 10.4 14.3',board:'M4.3 3.5H6.2A.9.9 0 0 1 7.1 4.4V13.6A.9.9 0 0 1 6.2 14.5H4.3A.9.9 0 0 1 3.4 13.6V4.4A.9.9 0 0 1 4.3 3.5ZM11.8 3.5H13.7A.9.9 0 0 1 14.6 4.4V10A.9.9 0 0 1 13.7 10.9H11.8A.9.9 0 0 1 10.9 10V4.4A.9.9 0 0 1 11.8 3.5Z',bookmark:'M5.8 3L12.2 3C12.92 3 13.5 3.58 13.5 4.3L13.5 15L9 11.9L4.5 15L4.5 4.3C4.5 3.58 5.08 3 5.8 3ZM7.2 6.2L10.8 6.2',calendar:'M4.8 4.2H13.2A1.7 1.7 0 0 1 14.9 5.9V13.1A1.7 1.7 0 0 1 13.2 14.8H4.8A1.7 1.7 0 0 1 3.1 13.1V5.9A1.7 1.7 0 0 1 4.8 4.2ZM3.2 7.7H14.8M6.3 2.8V5.2M11.7 2.8V5.2',card:'M4.4 4.3H13.6A1.6 1.6 0 0 1 15.2 5.9V12.1A1.6 1.6 0 0 1 13.6 13.7H4.4A1.6 1.6 0 0 1 2.8 12.1V5.9A1.6 1.6 0 0 1 4.4 4.3ZM2.9 7.3H15.1M5.4 10.9H8',chart:'M3 3L3 13.4C3 14.28 3.72 15 4.6 15L15 15M7 11.5L7 9.2M13.4 11.5L13.4 7.4M10.2 11.5L10.2 5',chat:'M5.6 3L12.4 3C13.84 3 15 4.16 15 5.6L15 10.4C15 11.84 13.84 13 12.4 13L9 13L5.6 15.9L5.6 13C4.16 13 3 11.84 3 10.4L3 5.6C3 4.16 4.16 3 5.6 3ZM6 6.6L12 6.6M6 9.4L9.4 9.4',check:'M4 9.5L7.3 12.8L14 5.5',checklist:'M9 5.4L15 5.4M9 12.4L15 12.4M3 5.3L4.3 6.6L6.6 3.9M3 12.3L4.3 13.6L6.6 10.9',copy:'M8.2 6.4L13.2 6.4C14.19 6.4 15 7.21 15 8.2L15 13.2C15 14.19 14.19 15 13.2 15L8.2 15C7.21 15 6.4 14.19 6.4 13.2L6.4 8.2C6.4 7.21 7.21 6.4 8.2 6.4ZM11.6 3.9C11.27 3.33 10.66 2.99 10 3L4.8 3C3.81 3 3 3.81 3 4.8L3 10C2.99 10.66 3.33 11.27 3.9 11.6',cross:'M5 5L13 13M13 5L5 13',cube:'M9 2.7L14.5 5.8L14.5 12.2L9 15.3L3.5 12.2L3.5 5.8ZM3.8 6L9 9L14.2 6M9 9L9 15',cursor:'M4.2 3.8L13.8 7.5L9.7 9.2L8 13.3ZM10.8 10.8L14 14',design:'M11 5.2L11 4.6C11 3.72 10.28 3 9.4 3L4.6 3C3.72 3 3 3.72 3 4.6L3 9.4C3 10.28 3.72 11 4.6 11L5.2 11M7 11C7 13.21 8.79 15 11 15C13.21 15 15 13.21 15 11C15 8.79 13.21 7 11 7C8.79 7 7 8.79 7 11Z',dot:'M9 9h.01M9 5.5a3.5 3.5 0 1 0 0 7a3.5 3.5 0 1 0 0-7Z',down:'M4.7 7L9 11.3L13.3 7',download:'M9 3L9 11M5.5 7.7L9 11.2L12.5 7.7M3.5 12.5L3.5 13.4C3.5 14.28 4.22 15 5.1 15L12.9 15C13.78 15 14.5 14.28 14.5 13.4L14.5 12.5',expand:'M11 3.5L14.5 3.5L14.5 7M14.5 11L14.5 14.5L11 14.5M7 14.5L3.5 14.5L3.5 11M3.5 7L3.5 3.5L7 3.5',external:'M8 4L5.1 4C4.22 4 3.5 4.72 3.5 5.6L3.5 12.9C3.5 13.78 4.22 14.5 5.1 14.5L12.4 14.5C13.28 14.5 14 13.78 14 12.9L14 10M11 3.5L14.5 3.5L14.5 7M14.2 3.8L8.5 9.5',eye:'M2.6 9C2.6 9 4.9 4.6 9 4.6C13.1 4.6 15.4 9 15.4 9C15.4 9 13.1 13.4 9 13.4C4.9 13.4 2.6 9 2.6 9ZM7.1 9C7.1 10.05 7.95 10.9 9 10.9C10.05 10.9 10.9 10.05 10.9 9C10.9 7.95 10.05 7.1 9 7.1C7.95 7.1 7.1 7.95 7.1 9Z',file:'M10 3L5.6 3C4.72 3 4 3.72 4 4.6L4 13.4C4 14.28 4.72 15 5.6 15L12.4 15C13.28 15 14 14.28 14 13.4L14 7ZM10 3L10 5.6C10 6.37 10.63 7 11.4 7L14 7',film:'M4.8 4L13.2 4C14.19 4 15 4.81 15 5.8L15 12.2C15 13.19 14.19 14 13.2 14L4.8 14C3.81 14 3 13.19 3 12.2L3 5.8C3 4.81 3.81 4 4.8 4ZM7.6 6.9L7.6 11.1L11 9Z',filter:'M3.5 5H14.5M5.5 9H12.5M7.7 13H10.3',folder:'M3 5.6C3 4.72 3.72 4 4.6 4L7.1 4L8.9 6L13.4 6C14.28 6 15 6.72 15 7.6L15 12.4C15 13.28 14.28 14 13.4 14L4.6 14C3.72 14 3 13.28 3 12.4ZM6 9.5L12 9.5',gear:'M15.5 9L15.49 9.28L15.45 9.56L15.32 9.83L14.87 10.03L14.02 10.11L13.56 10.22L13.41 10.39L13.33 10.57L13.25 10.76L13.17 10.95L13.1 11.14L13.09 11.36L13.34 11.76L13.88 12.42L14.06 12.88L13.96 13.16L13.79 13.39L13.6 13.6L13.39 13.79L13.16 13.96L12.88 14.06L12.42 13.88L11.76 13.34L11.36 13.09L11.14 13.1L10.95 13.17L10.76 13.25L10.57 13.33L10.39 13.41L10.22 13.56L10.11 14.02L10.03 14.87L9.83 15.32L9.56 15.45L9.28 15.49L9 15.5L8.72 15.49L8.44 15.45L8.17 15.32L7.97 14.87L7.89 14.02L7.78 13.56L7.61 13.41L7.43 13.33L7.24 13.25L7.05 13.17L6.86 13.1L6.64 13.09L6.24 13.34L5.58 13.88L5.12 14.06L4.84 13.96L4.61 13.79L4.4 13.6L4.21 13.39L4.04 13.16L3.94 12.88L4.12 12.42L4.66 11.76L4.91 11.36L4.9 11.14L4.83 10.95L4.75 10.76L4.67 10.57L4.59 10.39L4.44 10.22L3.98 10.11L3.13 10.03L2.68 9.83L2.55 9.56L2.51 9.28L2.5 9L2.51 8.72L2.55 8.44L2.68 8.17L3.13 7.97L3.98 7.89L4.44 7.78L4.59 7.61L4.67 7.43L4.75 7.24L4.83 7.05L4.9 6.86L4.91 6.64L4.66 6.24L4.12 5.58L3.94 5.12L4.04 4.84L4.21 4.61L4.4 4.4L4.61 4.21L4.84 4.04L5.12 3.94L5.58 4.12L6.24 4.66L6.64 4.91L6.86 4.9L7.05 4.83L7.24 4.75L7.43 4.67L7.61 4.59L7.78 4.44L7.89 3.98L7.97 3.13L8.17 2.68L8.44 2.55L8.72 2.51L9 2.5L9.28 2.51L9.56 2.55L9.83 2.68L10.03 3.13L10.11 3.98L10.22 4.44L10.39 4.59L10.57 4.67L10.76 4.75L10.95 4.83L11.14 4.9L11.36 4.91L11.76 4.66L12.42 4.12L12.88 3.94L13.16 4.04L13.39 4.21L13.6 4.4L13.79 4.61L13.96 4.84L14.06 5.12L13.88 5.58L13.34 6.24L13.09 6.64L13.1 6.86L13.17 7.05L13.25 7.24L13.33 7.43L13.41 7.61L13.56 7.78L14.02 7.89L14.87 7.97L15.32 8.17L15.45 8.44L15.49 8.72ZM7 9C7 10.1 7.9 11 9 11C10.1 11 11 10.1 11 9C11 7.9 10.1 7 9 7C7.9 7 7 7.9 7 9Z',globe:'M2.8 9C2.8 12.42 5.58 15.2 9 15.2C12.42 15.2 15.2 12.42 15.2 9C15.2 5.58 12.42 2.8 9 2.8C5.58 2.8 2.8 5.58 2.8 9ZM2.9 9L15.1 9M9 2.8C10.8 4.6 11.7 6.7 11.7 9C11.7 11.3 10.8 13.4 9 15.2C7.2 13.4 6.3 11.3 6.3 9C6.3 6.7 7.2 4.6 9 2.8Z',heart:'M9 14.6L4 9.7A3.2 3.2 0 0 1 8.5 5.1L9 5.6L9.5 5.1A3.2 3.2 0 0 1 14 9.7Z',history:'M2.8 9C2.8 12.42 5.58 15.2 9 15.2C12.42 15.2 15.2 12.42 15.2 9C15.2 5.58 12.42 2.8 9 2.8C5.58 2.8 2.8 5.58 2.8 9ZM9 5.6L9 9L11.5 10.5',home:'M3.3 8L9 3.2L14.7 8M4.8 7V14.6H13.2V7M7.4 14.6V10.7H10.6V14.6',image:'M4.8 4L13.2 4C14.19 4 15 4.81 15 5.8L15 12.2C15 13.19 14.19 14 13.2 14L4.8 14C3.81 14 3 13.19 3 12.2L3 5.8C3 4.81 3.81 4 4.8 4ZM3.4 12.3L6.7 9L9.5 11.8L11.2 10.1L14.6 13.4M10.5 7C10.5 7.5 10.9 7.9 11.4 7.9C11.9 7.9 12.3 7.5 12.3 7C12.3 6.5 11.9 6.1 11.4 6.1C10.9 6.1 10.5 6.5 10.5 7Z',inbox:'M3 10.5L4.9 4.9A1.6 1.6 0 0 1 6.4 3.8H11.6A1.6 1.6 0 0 1 13.1 4.9L15 10.5V12.9A1.6 1.6 0 0 1 13.4 14.5H4.6A1.6 1.6 0 0 1 3 12.9ZM3 10.5H6.3L7.3 12H10.7L11.7 10.5H15',lock:'M5.8 8L12.2 8C13.19 8 14 8.81 14 9.8L14 13.2C14 14.19 13.19 15 12.2 15L5.8 15C4.81 15 4 14.19 4 13.2L4 9.8C4 8.81 4.81 8 5.8 8ZM6 8L6 5.9C6 4.24 7.34 2.9 9 2.9C10.66 2.9 12 4.24 12 5.9L12 8M9 10.8L9 12.2',mail:'M4.4 4.3H13.6A1.6 1.6 0 0 1 15.2 5.9V12.1A1.6 1.6 0 0 1 13.6 13.7H4.4A1.6 1.6 0 0 1 2.8 12.1V5.9A1.6 1.6 0 0 1 4.4 4.3ZM3.2 5.3L9 9.6L14.8 5.3',mic:'M9 2.6L9 2.6C10.27 2.6 11.3 3.63 11.3 4.9L11.3 8.3C11.3 9.57 10.27 10.6 9 10.6L9 10.6C7.73 10.6 6.7 9.57 6.7 8.3L6.7 4.9C6.7 3.63 7.73 2.6 9 2.6ZM4 8.6C4 11.36 6.24 13.6 9 13.6C11.76 13.6 14 11.36 14 8.6M9 13.6L9 15.5',minus:'M4 9L14 9',moon:'M14.8 10.6A6 6 0 0 1 7.4 3.2A6 6 0 1 0 14.8 10.6Z',more:'M3.4 9a.6.6 0 1 0 1.2 0a.6.6 0 1 0-1.2 0M8.4 9a.6.6 0 1 0 1.2 0a.6.6 0 1 0-1.2 0M13.4 9a.6.6 0 1 0 1.2 0a.6.6 0 1 0-1.2 0',notes:'M5.8 3L12.2 3C13.19 3 14 3.81 14 4.8L14 13.2C14 14.19 13.19 15 12.2 15L5.8 15C4.81 15 4 14.19 4 13.2L4 4.8C4 3.81 4.81 3 5.8 3ZM7 6.4L11 6.4M7 9L11 9M7 11.6L9 11.6',pause:'M6.5 4.5V13.5M11.5 4.5V13.5',pencil:'M12 3.5L14.5 6L6.6 13.9L3.5 14.5L4.1 11.4ZM10 5.5L12.5 8',phone:'M6.3 3.2L7.7 6.3L6.2 7.7C6.9 9.3 8.2 10.7 10 11.6L11.5 10.1L14.8 11.6V13.7A1.3 1.3 0 0 1 13.4 15C7.8 14.7 3.3 10.2 3 4.6A1.3 1.3 0 0 1 4.3 3.2Z',pin:'M9 15.4C9 15.4 13.7 11.3 13.7 7.5A4.7 4.7 0 0 0 4.3 7.5C4.3 11.3 9 15.4 9 15.4ZM9 9.2a1.7 1.7 0 1 0 0-3.4a1.7 1.7 0 1 0 0 3.4Z',play:'M6 4.2V13.8L13.7 9Z',plus:'M9 3.5V14.5M3.5 9H14.5',redo:'M11.5 3.8L14.7 7L11.5 10.2M14.5 7L7.5 7C5.35 7 3.6 8.75 3.6 10.9C3.6 13.05 5.35 14.8 7.5 14.8L10.8 14.8',reload:'M14.6 7.2C13.49 4.33 10.39 2.77 7.42 3.58C4.45 4.39 2.58 7.32 3.09 10.35C3.59 13.39 6.31 15.55 9.38 15.35C12.45 15.16 14.88 12.67 15 9.6M14.8 3.7L14.8 7.2L11.3 7.2',right:'M7 4.7L11.3 9L7 13.3',search:'M3.2 8C3.2 10.65 5.35 12.8 8 12.8C10.65 12.8 12.8 10.65 12.8 8C12.8 5.35 10.65 3.2 8 3.2C5.35 3.2 3.2 5.35 3.2 8ZM11.6 11.6L15 15',send:'M9 14L9 4M4.5 8.5L9 4L13.5 8.5',sidebar:'M5.4 3.5L12.6 3.5C13.93 3.5 15 4.57 15 5.9L15 12.1C15 13.43 13.93 14.5 12.6 14.5L5.4 14.5C4.07 14.5 3 13.43 3 12.1L3 5.9C3 4.57 4.07 3.5 5.4 3.5ZM7.2 3.5L7.2 14.5',sliders:'M3 6L8.8 6M13 6L15 6M3 12L5 12M9.2 12L15 12M8.8 6C8.8 7.16 9.74 8.1 10.9 8.1C12.06 8.1 13 7.16 13 6C13 4.84 12.06 3.9 10.9 3.9C9.74 3.9 8.8 4.84 8.8 6ZM5 12C5 13.16 5.94 14.1 7.1 14.1C8.26 14.1 9.2 13.16 9.2 12C9.2 10.84 8.26 9.9 7.1 9.9C5.94 9.9 5 10.84 5 12Z',star:'M9 3L10.8 6.9L15 7.4L11.9 10.3L12.7 14.5L9 12.4L5.3 14.5L6.1 10.3L3 7.4L7.2 6.9Z',sun:'M9 12a3 3 0 1 0 0-6a3 3 0 1 0 0 6ZM9 2.3V3.4M9 14.6V15.7M2.3 9H3.4M14.6 9H15.7M4.3 4.3L5 5M13 13L13.7 13.7M13.7 4.3L13 5M5 13L4.3 13.7',table:'M4.8 4L13.2 4C14.19 4 15 4.81 15 5.8L15 12.2C15 13.19 14.19 14 13.2 14L4.8 14C3.81 14 3 13.19 3 12.2L3 5.8C3 4.81 3.81 4 4.8 4ZM3 7.4L15 7.4M7.4 7.4L7.4 14M9.8 10.7L12.5 10.7',talk:'M5.6 3L12.4 3C13.84 3 15 4.16 15 5.6L15 10.4C15 11.84 13.84 13 12.4 13L9 13L5.6 15.9L5.6 13C4.16 13 3 11.84 3 10.4L3 5.6C3 4.16 4.16 3 5.6 3ZM6.6 7.2L6.6 8.8M9 6L9 10M11.4 7.2L11.4 8.8',trash:'M3.5 5L14.5 5M7 5L7 3.9C7 3.4 7.4 3 7.9 3L10.1 3C10.6 3 11 3.4 11 3.9L11 5M5 5L5.5 13.5C5.55 14.34 6.25 15 7.1 15L10.9 15C11.75 15 12.45 14.34 12.5 13.5L13 5',undo:'M6.5 3.8L3.3 7L6.5 10.2M3.5 7L10.5 7C12.65 7 14.4 8.75 14.4 10.9C14.4 13.05 12.65 14.8 10.5 14.8L7.2 14.8',user:'M9 9.2a3 3 0 1 0 0-6a3 3 0 1 0 0 6ZM3.6 14.9C4.1 12.7 6.2 11.5 9 11.5S13.9 12.7 14.4 14.9',users:'M7 8.7a2.7 2.7 0 1 0 0-5.4a2.7 2.7 0 1 0 0 5.4ZM2.2 14.5C2.6 12.3 4.5 11.1 7 11.1S11.4 12.3 11.8 14.5M11.7 3.6a2.7 2.7 0 0 1 0 4.9M13.3 11.4C14.7 11.9 15.6 13 15.9 14.5',warning:'M9 3.2C9.5 3.2 9.9 3.5 10.2 3.9L15.1 12.5C15.6 13.4 15 14.5 13.9 14.5L4.1 14.5C3 14.5 2.4 13.4 2.9 12.5L7.8 3.9C8.1 3.5 8.5 3.2 9 3.2ZM9 7.2L9 10.2M9 12.2h.01'};
async function interfaces(spec){
  if(spec.button) spec={...spec,button:String(spec.button).replace(/^[\s+\u2795]+/,'')};
  if(spec.program){ const f=FACES[(spec.seed||0)%FACES.length]; spec={...spec,face:f,head:{family:f[2],weight:f[3],...(f[4]?{stretch:f[4]}:{})},text:{family:'Segoe UI Variable Text',weight:400}}; }
  const c=await compose({...spec,picture:null}), t=c.tools, {lch,hex,lum,ratio,clamp}=t, seed=spec.seed||0, esc=s=>String(s??'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/""/g,'&quot;');
  const icon=n=>`<svg class=""icon"" viewBox=""0 0 18 18"" aria-hidden=""true""><path d=""${ICONS[n]||ICONS.dot}""/></svg>`;
  const groups=spec.groups||[], all=groups.flatMap(g=>g.items), first=all[0]||{name:spec.headline,price:'',note:''}, tones={good:'var(--good)',bad:'var(--bad)',warn:'var(--warn)'};
  const guess=(s,l)=>{ s=s.toLowerCase(); for(const [k,v] of l) if(k.test(s)) return v; return null; };
  const WORDS=[[/inbox|mail|message/,'inbox'],[/calend|schedule|day|week|booking|plan/,'calendar'],[/task|to.?do|done|check/,'checklist'],[/setting|prefer|option/,'sliders'],[/people|team|customer|client|contact|user|member|guest/,'users'],[/report|chart|stat|number|insight|overview|analytic|dashboard|sales/,'chart'],[/file|doc|invoice|order|receipt|paper/,'file'],[/folder|project|archive/,'folder'],[/home|start|today|now/,'home'],[/search|find/,'search'],[/note|journal/,'notes'],[/photo|picture|image|media|galler/,'image'],[/chat|talk|conversation/,'chat'],[/map|place|site|locat/,'pin'],[/product|stock|item|inventory|parcel|box/,'cube'],[/money|pay|bank|price|budget|cost/,'card'],[/histor|recent|log|past/,'history'],[/board|kanban|pipeline/,'board'],[/star|favou?rit|saved/,'star'],[/help|support/,'ask'],[/music|song|play|listen|record/,'play'],[/list|all|table/,'table']];
  const slug=(s,k)=>String(s||'').toLowerCase().normalize('NFKD').replace(/[\u0300-\u036f]/g,'').replace(/[^a-z0-9]+/g,'-').replace(/^-|-$/g,'')||'screen-'+(k+1);
  const links=(spec.links&&spec.links.length?spec.links:[spec.headline]).slice(0,6), same=(a,b)=>String(a).trim().toLowerCase()===String(b).trim().toLowerCase();
  let here=links.findIndex(l=>same(l,spec.headline)); if(here<0) here=links.findIndex(l=>spec.screen==='settings'&&/setting|prefer|asetuk|einstell/i.test(l)); if(here<0) here=spec.add?-1:0;
  const id=slug(here<0?spec.headline:links[here],here<0?links.length:here), entry=(l,k,on)=>`<li><a href=""#${slug(l,k)}""${on?' aria-current=""page""':''}>${guess(l,WORDS)?icon(guess(l,WORDS)):`<i class=""letter"" aria-hidden=""true"">${esc([...l][0].toUpperCase())}</i>`}<span>${esc(l)}</span></a></li>`;
  const plain=links.length<2, side=add=>spec.add||plain&&!spec.bare?'':`  <nav class=""side"">
    <a class=""brand"" href=""#"">${esc(spec.name)}</a>
    <ul class=""nav"">
${links.map((l,i)=>'      '+entry(l,i,i===here)).join('\n')}
    </ul>
${add?`    ${add}\n`:''}  </nav>
`;
  const act=spec.button||'Add', plus=`<button class=""button"">${icon('plus')}${esc(act)}</button>`, find=`<label class=""input search"">${icon('search')}<input type=""search"" placeholder=""Search"" aria-label=""Search""></label>`;
  const status=i=>{ const m=(i.marks||[])[0]; if(!m) return ''; const k=guess(m[1],[[/\b(paid|done|ok|open|active|ready|good|in stock|sent|live)\b/,'good'],[/\b(late|over\w*|fail\w*|out|error|blocked|bad|down|cancell?ed|broken|missing)\b/,'bad'],[/due|soon|low|wait|pend|progress/,'warn']]); return `<span class=""mark""${k?` style=""--tone: ${tones[k]}""`:''}>${esc(m[1])}</span>`; };
  const day=['Mon','Tue','Wed','Thu','Fri','Sat','Sun'], clock=s=>{ const m=/(\d{1,2})[:.](\d\d)\s*(?:-|to|–)?\s*(?:(\d{1,2})[:.](\d\d))?/.exec(s||''); return m?[+m[1]+m[2]/60,m[3]?+m[3]+m[4]/60:+m[1]+m[2]/60+1]:null; };
  const S={
    list(){ return {html:side()+`  <main class=""main two"">
    <section class=""list"" aria-label=""${esc(spec.headline)}"">
      <div class=""head""><h1>${esc(spec.headline)}</h1><button class=""button bare"" aria-label=""${esc(act)}"">${icon('plus')}</button></div>
      ${find}
      <ul class=""rows"" role=""listbox"">
${all.map((i,k)=>`        <li role=""option"" tabindex=""${k?-1:0}""${k?'':' aria-selected=""true""'}><b>${esc(i.name)}</b><time>${esc(i.price)}</time><p>${esc(i.note)}</p></li>`).join('\n')}
      </ul>
    </section>
    <article class=""detail"">
      <div class=""bar""><button class=""button bare back"" aria-label=""Back"">${icon('back')}</button><span></span><button class=""button bare"" aria-label=""Archive"">${icon('archive')}</button><button class=""button bare"" aria-label=""Delete"">${icon('trash')}</button></div>
      <h2 class=""huge"">${esc(first.name)}</h2>
      <p class=""soft"">${esc(first.price)}</p>
      <p class=""body"">${esc(first.note)}</p>
    </article>
  </main>
`,css:`.two { display: grid; grid-template-columns: minmax(280px, 360px) minmax(0, 1fr); overflow: hidden; }
.list { display: grid; grid-template-rows: auto auto minmax(0, 1fr); gap: 16px; min-height: 0; padding: 26px 0 0; border-right: 1px solid var(--line); }
.list .head, .list .search { margin-inline: 24px; }
.list h1 { font-size: 26px; }
.rows { padding: 0 12px 16px; overflow: auto; }
.rows li { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 1px 12px; padding: 11px 12px; border-radius: var(--r); cursor: pointer; }
.rows b { font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.rows time { color: var(--soft); font-size: 13px; line-height: 22px; font-variant-numeric: tabular-nums; }
.rows p { grid-column: 1 / -1; overflow: hidden; color: var(--soft); text-overflow: ellipsis; white-space: nowrap; }
.rows [aria-selected=true] { background: var(--tint); }
.detail { min-width: 0; padding: 18px clamp(24px, 5vw, 72px) 56px; overflow: auto; }
.bar { display: flex; gap: 4px; margin: 0 -10px 40px; }
.bar span { flex: 1; }
.back { display: none; }
.detail .huge { max-width: 15em; margin-bottom: 10px; font-size: clamp(30px, 3.4vw, 46px); }
.body { max-width: 62ch; margin-top: 30px; font-size: 17px; line-height: 1.6; }
@media (hover: hover) { .rows li:not([aria-selected=true]):hover { background: var(--fill); } }
@media (max-width: 760px) {
  .two { grid-template-columns: minmax(0, 1fr); }
  .list { border: 0; }
  .detail { position: fixed; inset: 0; z-index: 2; background: var(--panel); translate: 100% 0; visibility: hidden; transition: translate .3s var(--out), visibility 0s .3s; }
  .two.open .detail { translate: 0 0; visibility: visible; transition-delay: 0s; }
  .back { display: inline-flex; }
}
`,js:`const rows = document.querySelector('.rows'), two = document.querySelector('.two'), detail = document.querySelector('.detail');
const show = (row, open) => {
  rows.querySelector('[aria-selected]')?.removeAttribute('aria-selected');
  rows.querySelectorAll('li').forEach(r => { r.tabIndex = r === row ? 0 : -1; });
  row.setAttribute('aria-selected', 'true');
  detail.querySelector('.huge').textContent = row.querySelector('b').textContent;
  detail.querySelector('.soft').textContent = row.querySelector('time').textContent;
  detail.querySelector('.body').textContent = row.querySelector('p').textContent;
  detail.scrollTop = 0;
  two.classList.toggle('open', open);
};
rows.addEventListener('click', e => { const row = e.target.closest('li'); if (row) show(row, true); });
rows.addEventListener('keydown', e => {
  const next = { ArrowDown: 'nextElementSibling', ArrowUp: 'previousElementSibling' }[e.key], row = next && e.target[next];
  if (row) { e.preventDefault(); row.focus(); show(row, false); }
  if (e.key === 'Enter') show(e.target, true);
});
document.querySelector('.back').addEventListener('click', () => two.classList.remove('open'));
document.querySelector('.search input').addEventListener('input', e => {
  const q = e.target.value.trim().toLowerCase();
  rows.querySelectorAll('li').forEach(r => { r.hidden = !r.textContent.toLowerCase().includes(q); });
});
`}; },
    dashboard(){ const [a,...rest]=(groups[0]||{items:[]}).items, table=groups.slice(1), marks=(spec.points||[]).map(p=>Array.isArray(p)?p:['',+p]), curve=marks.length>2, pts=curve?marks.map(p=>+p[1]):[0,1], named=curve&&marks.every(p=>p[0]), views=(spec.columns||[]).slice(0,4), hi=Math.max(...pts), lo=Math.min(...pts,hi*.4), X=k=>k/(pts.length-1)*1000, Y=v=>250-(v-lo)/(hi-lo||1)*220, line=pts.map((v,k)=>`${k?'L':'M'}${X(k).toFixed(1)} ${Y(v).toFixed(1)}`).join('');
      return {html:side()+`  <main class=""main pad figures"">
    <div class=""head""><h1>${esc(spec.headline)}</h1>${views.length>1?`<div class=""pick"" role=""group"" aria-label=""Period"">${views.map((v,k)=>`<button aria-pressed=""${!k}"">${esc(v)}</button>`).join('')}</div>`:''}</div>
    <section class=""lead"">
      <p>${esc((a||first).name)}</p>
      <b class=""huge num"">${esc((a||first).price)}</b>
      <p class=""soft"">${esc((a||first).note)}</p>
    </section>
${curve?`    <figure class=""curve""${named?` data-points=""${esc(JSON.stringify(marks))}""`:''}><svg viewBox=""0 0 1000 260"" preserveAspectRatio=""none"" role=""img"" aria-label=""${esc((a||first).name)}""><path class=""under"" d=""${line}L1000 260L0 260Z""/><path class=""line"" d=""${line}""/></svg>${named?'<i class=""at""></i>':''}</figure>
`:''}    <dl class=""others"">
${rest.slice(0,4).map(i=>`      <div><dt>${esc(i.name)}</dt><dd class=""num"">${esc(i.price)}</dd>${i.note?`<dd class=""soft"">${esc(i.note)}</dd>`:''}</div>`).join('\n')}
    </dl>
${table.slice(0,2).length?`    <div class=""tables"">\n${table.slice(0,2).map(g=>`      <section><h2>${esc(g.title)}</h2>\n        <ul>${g.items.slice(0,6).map(i=>`<li><span>${esc(i.name)}${i.note?`<small>${esc(i.note)}</small>`:''}</span>${status(i)}<b class=""num"">${esc(i.price)}</b></li>`).join('')}</ul></section>`).join('\n')}\n    </div>\n`:''}  </main>
`,css:`.lead { margin-top: 30px; }
.lead .huge { display: block; margin: 2px 0 6px -.03em; font-size: clamp(56px, 8.6vw, 124px); line-height: 1; }
.curve { position: relative; margin: 8px -40px 0; }
.curve svg { width: 100%; height: clamp(150px, 24vh, 250px); }
.curve .line { fill: none; stroke: var(--accent); stroke-width: 2.5; vector-effect: non-scaling-stroke; }
.curve .under { fill: var(--accent); opacity: .1; }
.at { position: absolute; left: 0; top: 0; width: 13px; height: 13px; margin: -6.5px; border-radius: 99px; background: var(--accent); box-shadow: 0 0 0 4px var(--panel); opacity: 0; pointer-events: none; }
.at::after { content: """"; position: absolute; left: 6px; top: 20px; width: 1px; height: 400px; background: var(--line); }
.curve { overflow: hidden; }
.curve:hover .at { opacity: 1; }
.others { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 24px 32px; margin-top: 32px; }
.others dt { color: var(--soft); }
.others dd.num { font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); font-size: 28px; line-height: 1.3; }
.tables { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 320px), 1fr)); gap: 40px 56px; margin-top: 52px; }
.tables ul { margin-top: 10px; }
.tables li { display: flex; align-items: center; gap: 20px; min-height: 52px; border-top: 1px solid var(--line); }
.tables li:first-child { border: 0; }
.tables li > span:first-child { flex: 1; min-width: 0; font-weight: 500; }
.tables small { display: block; color: var(--soft); font-size: 13px; font-weight: 400; }
.tables b { font-weight: 600; }
@media (max-width: 760px) { .curve { margin-inline: -18px; } .others { grid-template-columns: 1fr 1fr; } }
`,js:`document.querySelectorAll('.pick').forEach(pick => pick.addEventListener('click', e => {
  const button = e.target.closest('button');
  if (button) pick.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', String(b === button)));
}));
`+(named?`const curve = document.querySelector('.curve'), at = curve.querySelector('.at'), big = document.querySelector('.lead .huge'), note = document.querySelector('.lead .soft');
const points = JSON.parse(curve.dataset.points), before = [big.textContent, note.textContent], line = curve.querySelector('.line');
curve.addEventListener('pointermove', e => {
  const box = curve.getBoundingClientRect(), k = Math.round((e.clientX - box.left) / box.width * (points.length - 1)), [label, value] = points[k];
  const y = Number(line.getAttribute('d').slice(1).split('L')[k].split(' ')[1]) / 260 * box.height;
  at.style.translate = \`\${k / (points.length - 1) * box.width}px \${y}px\`;
  big.textContent = before[0].replace(/\\d[\\d\\s.,]*\\d|\\d/, Number(value).toLocaleString());
  note.textContent = label;
});
curve.addEventListener('pointerleave', () => { [big.textContent, note.textContent] = before; });
`:'')}; },
    table(){ const cols=(spec.columns&&spec.columns.length>=3?spec.columns:['Name','Details','Status','Amount']).slice(0,4), three=!all.some(i=>(i.marks||[]).length);
      return {html:side()+`  <main class=""main pad records"">
    <div class=""head""><h1>${esc(spec.headline)}</h1>${find}${plus}</div>
    <div class=""pick"" role=""group"" aria-label=""Show"">${['All',...new Set(all.flatMap(i=>(i.marks||[]).slice(0,1).map(m=>m[1][0].toUpperCase()+m[1].slice(1))))].slice(0,5).map((x,k)=>`<button aria-pressed=""${!k}"">${esc(x)}</button>`).join('')}</div>
    <table>
      <thead><tr><th><button>${esc(cols[0])}</button></th><th><button>${esc(cols[1])}</button></th>${three?'':`<th><button>${esc(cols[2])}</button></th>`}<th class=""end""><button>${esc(cols[3]||cols[cols.length-1])}</button></th></tr></thead>
      <tbody>
${all.map(i=>`        <tr><td><b>${esc(i.name)}</b></td><td class=""soft"">${esc(i.note)}</td>${three?'':`<td>${status(i)}</td>`}<td class=""end num"">${esc(i.price)}</td></tr>`).join('\n')}
      </tbody>
    </table>
  </main>
`,css:`.head .search { width: min(100%, 260px); }
.records > .pick { margin: 26px 0 14px; max-width: 100%; overflow: auto; }
tbody tr { cursor: pointer; }
tbody tr.chosen td { background: var(--tint); }
@media (hover: hover) { tbody tr:not(.chosen):hover td { background: var(--fill); } }
@media (max-width: 760px) {
  .head .search { order: 3; width: 100%; }
  thead { display: none; }
  tbody tr { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 0 12px; padding: 12px 0; border-top: 1px solid var(--line); }
  td { height: auto; padding: 0 !important; border: 0; }
  td.end { grid-area: 1 / 2; }
  td.soft { font-size: 13.5px; }
}
`,js:`const body = document.querySelector('tbody'), heads = [...document.querySelectorAll('th')];
const value = (row, k) => { const s = row.cells[k].textContent.trim(), n = parseFloat(s.replace(/[^\\d.,-]/g, '').replace(/[ ,](?=\\d{3})/g, '').replace(',', '.')); return /^[^a-z]*\\d/i.test(s) && !isNaN(n) ? n : s.toLowerCase(); };
heads.forEach((head, k) => head.querySelector('button').addEventListener('click', () => {
  const up = head.getAttribute('aria-sort') !== 'ascending';
  heads.forEach(h => h.removeAttribute('aria-sort'));
  head.setAttribute('aria-sort', up ? 'ascending' : 'descending');
  body.append(...[...body.rows].sort((a, b) => { const x = value(a, k), y = value(b, k); return (x > y ? 1 : x < y ? -1 : 0) * (up ? 1 : -1); }));
}));
const search = document.querySelector('.search input'), pick = document.querySelector('.pick');
const filter = () => {
  const q = search.value.trim().toLowerCase(), only = pick.querySelector('[aria-pressed=true]').textContent.toLowerCase();
  [...body.rows].forEach(r => { const s = r.textContent.toLowerCase(); r.hidden = !s.includes(q) || (only !== 'all' && !s.includes(only)); });
};
search.addEventListener('input', filter);
pick.addEventListener('click', e => {
  const button = e.target.closest('button');
  if (!button) return;
  pick.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', String(b === button)));
  filter();
});
body.addEventListener('click', e => e.target.closest('tr')?.classList.toggle('chosen'));
`}; },
    board(){ return {html:side()+`  <main class=""main boarded"">
    <div class=""head""><h1>${esc(spec.headline)}</h1>${find}${plus}</div>
    <div class=""board"">
${groups.map(g=>`      <section class=""lane""><h2>${esc(g.title)} <span>${g.items.length}</span></h2>
        <ul>
${g.items.map(i=>`          <li draggable=""true"" tabindex=""0""><b>${esc(i.name)}</b>${i.note?`<p>${esc(i.note)}</p>`:''}${i.price||(i.marks||[]).length?`<div><span class=""num"">${esc(i.price)}</span>${status(i)}</div>`:''}</li>`).join('\n')}
        </ul></section>`).join('\n')}
    </div>
  </main>
`,css:`.boarded { display: grid; grid-template-rows: auto minmax(0, 1fr); gap: 26px; padding: 34px 0 0; overflow: hidden; }
.boarded .head { padding-inline: 40px; }
.head .search { width: min(100%, 240px); }
.board { display: grid; grid-auto-flow: column; grid-auto-columns: minmax(262px, 1fr); gap: 14px; padding: 0 40px 28px; overflow: auto; scroll-snap-type: x proximity; }
.lane { display: flex; flex-direction: column; min-height: 0; border-radius: var(--r-card); scroll-snap-align: start; scroll-margin-left: 40px; }
.lane h2 { padding: 0 2px 12px; font: inherit; font-weight: 600; letter-spacing: 0; }
.lane h2 span { margin-left: 4px; color: var(--soft); font-weight: 400; font-variant-numeric: tabular-nums; }
.lane ul { display: grid; align-content: start; flex: 1; gap: 8px; min-height: 120px; border-radius: var(--r-card); transition: background-color .15s; }
.lane.over ul { background: var(--fill); }
.lane li { display: grid; gap: 4px; padding: 14px 16px; border-radius: var(--r-card); background: var(--raised); box-shadow: var(--small); cursor: grab; transition: box-shadow .15s, rotate .2s var(--out); }
.lane li.held { opacity: .4; }
.lane li b { font-weight: 600; }
.lane li p { color: var(--soft); font-size: 14px; }
.lane li div { display: flex; justify-content: space-between; gap: 12px; margin-top: 8px; color: var(--soft); font-size: 13px; }
@media (hover: hover) { .lane li:hover { box-shadow: var(--lift); } }
@media (max-width: 760px) { .boarded { padding-top: 22px; } .boarded .head { padding-inline: 18px; } .boarded .search { display: none; } .board { grid-auto-columns: 82%; padding-inline: 18px; scroll-snap-type: x mandatory; } .lane { scroll-margin-left: 18px; } }
`,js:`const board = document.querySelector('.board');
let held = null;
const count = () => board.querySelectorAll('.lane').forEach(l => { l.querySelector('h2 span').textContent = l.querySelectorAll('li').length; });
board.addEventListener('dragstart', e => { held = e.target.closest('li'); e.dataTransfer.effectAllowed = 'move'; requestAnimationFrame(() => held.classList.add('held')); });
board.addEventListener('dragend', () => { held?.classList.remove('held'); held = null; board.querySelectorAll('.over').forEach(l => l.classList.remove('over')); count(); });
board.addEventListener('dragover', e => {
  const lane = e.target.closest('.lane');
  if (!held || !lane) return;
  e.preventDefault();
  board.querySelectorAll('.lane').forEach(l => l.classList.toggle('over', l === lane));
  const next = [...lane.querySelectorAll('li:not(.held)')].find(c => { const r = c.getBoundingClientRect(); return e.clientY < r.top + r.height / 2; });
  lane.querySelector('ul').insertBefore(held, next || null);
});
board.addEventListener('keydown', e => {
  const card = e.target.closest('li'), way = { ArrowRight: 'nextElementSibling', ArrowLeft: 'previousElementSibling' }[e.key], lane = card && way && card.closest('.lane')[way];
  if (!lane || !e.ctrlKey) return;
  e.preventDefault();
  lane.querySelector('ul').prepend(card);
  card.focus();
  count();
});
`}; },
    calendar(){ const gs=groups.slice(0,7), spans=gs.flatMap(g=>g.items.map(i=>clock(i.price))).filter(Boolean), from=Math.max(0,Math.floor(Math.min(8,...spans.map(s=>s[0])))), to=Math.min(24,Math.ceil(Math.max(17,...spans.map(s=>s[1])))), n=to-from;
      return {html:side()+`  <main class=""main week"">
    <div class=""head""><h1>${esc(spec.headline)}</h1><button class=""button bare"" aria-label=""Earlier"">${icon('back')}</button><button class=""button quiet"">Today</button><button class=""button bare"" aria-label=""Later"">${icon('right')}</button>${plus}</div>
    <div class=""grid"" style=""--days: ${gs.length}; --hours: ${n}"">
      <ol class=""hours"">${Array.from({length:n},(_,k)=>`<li>${String(from+k).padStart(2,'0')}</li>`).join('')}</ol>
${gs.map((g,d)=>`      <section class=""day${/\(today\)/i.test(g.title)?' today':''}""><h2>${esc(g.title.replace(/\s*\(today\)/i,''))}</h2>
        <div>${g.items.map(i=>{ const s=clock(i.price)||[from,from+1]; return `<button${s[1]-s[0]<1.25?' class=""short""':''} style=""--at: ${+(s[0]-from).toFixed(2)}; --long: ${+(s[1]-s[0]).toFixed(2)}""><b>${esc(i.name)}</b><span class=""num"">${esc(i.price.replace(/\s*-\s*/,'\u2013'))}</span>${i.note?`<span>${esc(i.note)}</span>`:''}</button>`; }).join('')}</div></section>`).join('\n')}
    </div>
  </main>
`,css:`.week { display: grid; grid-template-rows: auto minmax(0, 1fr); gap: 22px; padding: 34px 0 0; overflow: hidden; }
.week .head { padding-inline: 40px; }
.week .head .button.quiet + .bare { margin-right: 8px; }
.grid { --hour: max(58px, calc((100dvh - 230px) / var(--hours))); position: relative; display: grid; grid-template-columns: 52px repeat(var(--days), minmax(128px, 1fr)); padding: 0 40px 24px 28px; overflow: auto; }
.hours { padding-top: 48px; }
.hours li { height: var(--hour); color: var(--soft); font-size: 12.5px; line-height: 1; font-variant-numeric: tabular-nums; translate: 0 -.5em; }
.day h2 { position: sticky; top: 0; z-index: 2; height: 48px; padding: 6px 0 0 10px; background: var(--panel); font: inherit; font-weight: 600; letter-spacing: 0; color: var(--soft); }
.day.today h2 { color: var(--accent-ink); }
.day > div { position: relative; height: calc(var(--hour) * var(--hours)); background: repeating-linear-gradient(var(--line) 0 1px, transparent 1px var(--hour)); }
.day.today > div { background-color: color-mix(in oklch, var(--accent) 5%, transparent); }
.day button { position: absolute; inset: calc(var(--at) * var(--hour) + 2px) 5px auto 5px; display: grid; align-content: start; height: calc(var(--long) * var(--hour) - 4px); min-height: 28px; padding: 7px 10px; border-radius: calc(var(--r) - 1px); background: var(--tint); color: var(--ink); font-size: 13.5px; line-height: 1.3; text-align: left; overflow: hidden; }
.day button b { font-weight: 600; }
.day .short { padding-block: 5px; }
.day .short span:nth-child(3) { display: none; }
.day button span { opacity: .85; }
.day.today button { background: var(--accent); color: var(--on-accent); }
@media (max-width: 760px) { .week .head .quiet, .week .head .bare { display: none; } .week { padding-top: 22px; } .week .head { padding-inline: 18px; } .grid { grid-template-columns: 34px repeat(var(--days), 74%); padding-inline: 14px; } }
`,js:''}; },
    settings(){ const ctl=i=>{ const v=(i.price||'').trim(), o=v.split('/').map(x=>x.trim()).filter(Boolean); if(/^(on|off)$/i.test(v)) return `<button class=""switch"" role=""switch"" aria-checked=""${/on/i.test(v)}"" aria-label=""${esc(i.name)}""></button>`; if(o.length>1) return `<div class=""pick"" role=""group"" aria-label=""${esc(i.name)}"">${o.map((x,k)=>`<button aria-pressed=""${o.some(y=>/\*$/.test(y))?/\*$/.test(x):!k}"">${esc(x.replace(/\*$/,''))}</button>`).join('')}</div>`; return v?`<label class=""input""><input value=""${esc(v)}"" aria-label=""${esc(i.name)}""></label>`:`<button class=""button quiet"">Change</button>`; };
      return {html:side()+`  <main class=""main pad set"">
    <h1>${esc(spec.headline)}</h1>
${groups.map(g=>`    <section>
      <h2>${esc(g.title)}</h2>
      <div>
${g.items.map(i=>`        <div class=""row""><div><b>${esc(i.name)}</b>${i.note?`<p>${esc(i.note)}</p>`:''}</div>${ctl(i)}</div>`).join('\n')}
      </div>
    </section>`).join('\n')}
    <p class=""toast"" role=""status"" hidden>Saved</p>
  </main>
`,css:`.set > h1 { margin-bottom: 44px; }
.set section { display: grid; grid-template-columns: minmax(140px, .28fr) minmax(0, 1fr); gap: 8px 48px; max-width: 980px; }
.set section + section { margin-top: 44px; padding-top: 44px; border-top: 1px solid var(--line); }
.set h2 { padding-top: 10px; }
.row { display: flex; align-items: center; justify-content: space-between; gap: 32px; min-height: 60px; padding-block: 9px; }
.row b { font-weight: 500; }
.row p { max-width: 44ch; color: var(--soft); font-size: 14px; }
.row .input { width: min(100%, 260px); }
@media (max-width: 760px) { .set > h1 { margin-bottom: 28px; } .set section { grid-template-columns: minmax(0, 1fr); } .row { flex-wrap: wrap; gap: 8px 20px; } .row > div:first-child { flex: 1; } }
`,js:`const toast = document.querySelector('.toast');
let timer;
const saved = () => { toast.hidden = false; clearTimeout(timer); timer = setTimeout(() => { toast.hidden = true; }, 1800); };
document.querySelector('.set').addEventListener('click', e => {
  const flip = e.target.closest('.switch'), choice = e.target.closest('.pick button');
  if (flip) flip.setAttribute('aria-checked', String(flip.getAttribute('aria-checked') !== 'true'));
  if (choice) choice.parentElement.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', String(b === choice)));
  if (flip || choice) saved();
});
document.querySelector('.set').addEventListener('change', saved);
`}; },
    focus(){ const [num,unit]=(()=>{ const m=/^(\S+)\s+(.+)$/.exec(first.price||''); return m?[m[1],m[2]]:[first.price||first.name,'']; })(), rest=all.slice(1);
      return {bare:true,html:`  <main class=""stage"">
    <header><span class=""brand"">${esc(spec.name)}</span>${(spec.links||[]).length>1?`<nav>${links.slice(0,3).map((l,k)=>`<a href=""#""${k?'':' aria-current=""page""'}>${esc(l)}</a>`).join('')}</nav>`:''}${plus}</header>
    <section class=""first"">
      <h1>${esc(first.name)}</h1>
      <p class=""big""><b class=""huge num"">${esc(num)}</b>${unit?`<span>${esc(unit)}</span>`:''}</p>
      <p class=""when""><span>${esc(first.note)}</span><button class=""button bare"" aria-label=""Remove ${esc(first.name)}"">${icon('cross')}</button></p>
    </section>
${rest.length?`    <ul class=""next"">
${rest.map(i=>{ const m=/^(\S+)\s+(.+)$/.exec(i.price||''); return `      <li tabindex=""0""><b class=""huge num"">${esc(m?m[1]:i.price)}</b>${m?`<span class=""unit"">${esc(m[2])}</span>`:''}<strong>${esc(i.name)}</strong><span class=""soft"">${esc(i.note)}</span><button class=""button bare"" aria-label=""Remove ${esc(i.name)}"">${icon('cross')}</button></li>`; }).join('\n')}
    </ul>
`:''}  </main>
`,css:`.stage { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; gap: 24px; min-height: 100dvh; padding: 18px clamp(18px, 3.4vw, 48px) clamp(18px, 3vw, 40px); }
.stage header { display: flex; align-items: center; gap: 24px; }
.stage .brand { margin-right: auto; padding: 0; }
.stage nav { display: flex; }
.stage nav a { padding: 9px 13px; border-radius: var(--r); color: var(--soft); font-weight: 500; }
.stage nav [aria-current] { color: var(--ink); }
.first { align-self: end; }
.first h1 { max-width: 16em; font-size: clamp(26px, 3.4vw, 46px); }
.first .big { display: flex; align-items: baseline; gap: .12em; margin: 0 0 6px -.02em; font-size: clamp(120px, min(27vw, 44vh), 420px); line-height: .92; }
.first .huge { font-size: 1em; line-height: .92; }
.first .big span { font: var(--head); font-stretch: var(--stretch, 100%); font-size: .22em; letter-spacing: var(--track); }
.when { display: flex; align-items: center; justify-content: space-between; gap: 14px; }
.next { display: grid; }
.next li { display: grid; grid-template-columns: 2.6em 4.5em minmax(0, 1fr) minmax(0, 1fr) 40px; align-items: center; gap: 0 14px; min-height: 60px; border-top: 1px solid var(--line); }
.next .huge { font-size: 28px; }
.next li:not(:has(.unit)) { grid-template-columns: minmax(3em, auto) minmax(0, 1fr) minmax(0, 1fr) 40px; }
.next .unit { color: var(--soft); }
.next strong { font-weight: 600; font-size: 17px; }
.next .bare { opacity: 0; }
.next li:is(:hover, :focus-within) .bare { opacity: 1; }
@media (hover: none) { .next .bare { opacity: 1; } }
@media (max-width: 760px) { .stage nav { display: none; } .next li, .next li:not(:has(.unit)) { grid-template-columns: 2.4em auto minmax(0, 1fr) 40px; padding-block: 8px; } .next .unit { display: none; } .next li > .soft { grid-area: 2 / 2 / 3 / 4; } .next strong { grid-column: 2 / 4; } .next .bare { grid-area: 1 / 4 / 3 / 5; } }
`,js:`const first = document.querySelector('.first'), next = document.querySelector('.next');
const put = (at, from) => { const a = first.querySelector(at), b = next.querySelector('li ' + from); if (a) a.textContent = b ? b.textContent : ''; };
next?.addEventListener('click', e => e.target.closest('.bare')?.closest('li').remove());
first.querySelector('.when .bare').addEventListener('click', () => {
  if (!next?.children.length) { first.hidden = true; return; }
  put('h1', 'strong'); put('.big .num', '.num'); put('.big span', '.unit'); put('.when span', '.soft');
  next.firstElementChild.remove();
});
`}; },
    steps(){ const gs=groups.slice(0,8); return {bare:true,html:`  <form class=""steps"" novalidate>
    <header><button type=""button"" class=""button bare back"" aria-label=""Back"">${icon('back')}</button><span class=""brand"">${esc(spec.name)}</span><progress max=""${gs.length}"" value=""1"" aria-label=""Progress""></progress></header>
${gs.map((g,k)=>`    <fieldset${k?' hidden':''}>
      <legend>${esc(g.title)}</legend>
${g.items.map((i,j)=>/^\[.*\]$/.test(i.price||'')||g.items.length===1?`      <label class=""ask""><span>${esc(i.name)}</span><input name=""q${k+1}-${j+1}"" placeholder=""${esc((i.price||'').replace(/[[\]]/g,''))}""></label>`:`      <label class=""choice""><input type=""radio"" name=""q${k+1}"" value=""${esc(i.name)}""><span><b>${esc(i.name)}</b>${i.note?`<small>${esc(i.note)}</small>`:''}</span><span class=""num"">${esc(i.price)}</span></label>`).join('\n')}
    </fieldset>`).join('\n')}
    <section class=""done"" hidden><h1>${esc(spec.headline)}</h1><dl></dl></section>
    <footer><p class=""soft"">${esc(spec.line||'')}</p><button class=""button"" disabled>${esc(gs.length>1?'Continue':act)}</button></footer>
  </form>
`,css:`.steps { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; min-height: 100dvh; width: min(100%, 760px); margin-inline: auto; padding: 18px 24px 28px; }
.steps header { display: grid; grid-template-columns: 40px 1fr 120px; align-items: center; gap: 12px; }
.steps .brand { padding: 0; }
.steps .back { visibility: hidden; }
.steps.moved .back { visibility: visible; }
progress { width: 100%; height: 4px; border: 0; border-radius: 9px; background: var(--fill-more); overflow: hidden; appearance: none; }
progress::-webkit-progress-bar { background: var(--fill-more); }
progress::-webkit-progress-value { background: var(--accent); transition: width .4s var(--out); }
progress::-moz-progress-bar { background: var(--accent); }
.steps fieldset { align-self: center; min-width: 0; padding: 24px 0 40px; border: 0; animation: come .35s var(--out); }
@keyframes come { from { opacity: 0; translate: 28px 0; } }
.steps legend, .done h1 { max-width: 14em; padding: 0; margin-bottom: 30px; font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); font-size: clamp(34px, 6vw, 60px); line-height: 1.04; text-wrap: balance; }
.choice { display: flex; align-items: center; gap: 16px; min-height: 68px; padding: 12px 20px; border-radius: var(--r-card); cursor: pointer; transition: background-color .15s, color .15s; }
.choice + .choice { margin-top: 6px; }
.choice { background: var(--fill); }
.choice > span:nth-child(2) { flex: 1; }
.choice b { display: block; font-size: 18px; font-weight: 600; }
.choice small { color: var(--soft); font-size: 14px; }
.choice input { position: absolute; opacity: 0; }
.choice:has(:checked) { background: var(--accent); color: var(--on-accent); }
.choice:has(:checked) small { color: inherit; opacity: .85; }
.choice:has(:focus-visible) { outline: 2px solid var(--ink); outline-offset: 2px; }
.ask { display: grid; gap: 6px; margin-top: 22px; }
.ask span { font-weight: 500; }
.ask input { width: 100%; padding: 6px 0 10px; border: 0; border-bottom: 2px solid var(--line); border-radius: 0; background: none; font-size: 26px; outline: 0; transition: border-color .15s; }
.ask input:focus { border-color: var(--accent); }
.done { align-self: center; }
.done dl > div { display: flex; justify-content: space-between; gap: 24px; padding: 14px 0; border-top: 1px solid var(--line); font-size: 17px; }
.done dt { color: var(--soft); }
.done dd { font-weight: 600; text-align: right; }
.steps footer { display: flex; align-items: center; justify-content: space-between; gap: 24px; }
.steps footer .button { min-height: 52px; min-width: 150px; font-size: 17px; }
@media (hover: hover) { .choice:not(:has(:checked)):hover { background: var(--fill-more); } }
`,js:`const form = document.querySelector('.steps'), steps = [...form.querySelectorAll('fieldset')], next = form.querySelector('footer .button'), bar = form.querySelector('progress'), done = form.querySelector('.done');
let at = 0;
const filled = () => { const s = steps[at], text = [...s.querySelectorAll('.ask input')]; return text.length ? text.every(i => i.value.trim()) : Boolean(s.querySelector(':checked')); };
const go = to => {
  at = to;
  steps.forEach((s, k) => { s.hidden = k !== at; });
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
  next.textContent = 'Continue';
  next.disabled = !filled();
  (steps[at].querySelector(':checked') || steps[at].querySelector('input')).focus({ preventScroll: true });
};
form.addEventListener('input', () => { next.disabled = !filled(); });
form.addEventListener('submit', e => { e.preventDefault(); if (at < steps.length) go(at + 1); });
form.querySelector('.back').addEventListener('click', () => go(Math.max(0, at - 1)));
`}; },
    chat(){ return {html:side()+`  <main class=""main thread"">
    <div class=""head""><h1>${esc(spec.headline)}</h1><button class=""button bare"" aria-label=""Search"">${icon('search')}</button><button class=""button bare"" aria-label=""More"">${icon('more')}</button></div>
    <ol>
${all.map((i,k)=>{ const me=(i.marks||[]).some(m=>/me|you|mine/i.test(m[1]))||/^(me|you)$/i.test(i.name); const same=k&&all[k-1].name===i.name; return `      <li${me?' class=""me""':''}>${me||same?'':`<b>${esc(i.name)}</b>`}<p>${esc(i.note)}</p><time>${esc(i.price)}</time></li>`; }).join('\n')}
    </ol>
    <form class=""say""><button type=""button"" class=""button bare"" aria-label=""Attach a file"">${icon('plus')}</button><textarea rows=""1"" placeholder=""Write a message"" aria-label=""Message""></textarea><button class=""button"" aria-label=""Send"">${icon('arrowup')}</button></form>
  </main>
`,css:`.thread { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; overflow: hidden; }
.thread .head { padding: 18px 24px 14px 32px; border-bottom: 1px solid var(--line); }
.thread h1 { font-size: 22px; }
.thread ol { display: flex; flex-direction: column; gap: 4px; padding: 28px clamp(18px, 8vw, 140px); overflow: auto; }
.thread ol::before { content: """"; flex: 1; }
.thread li { display: grid; grid-template-columns: auto auto; justify-content: start; align-items: end; gap: 2px 10px; }
.thread li b { grid-column: 1 / -1; margin-top: 16px; font-size: 13.5px; font-weight: 600; }
.thread li p { max-width: 46ch; padding: 10px 15px; border-radius: var(--r-card); background: var(--fill); font-size: 16px; }
.thread time { color: var(--faint); font-size: 12px; line-height: 2; opacity: 0; transition: opacity .15s; }
.thread li:is(:hover, :last-child) time { opacity: 1; }
.thread .me { justify-content: end; margin-block: 8px; }
.thread .me p { order: 2; background: var(--accent); color: var(--on-accent); }
.say { display: flex; align-items: end; gap: 6px; margin: 0 clamp(14px, 7vw, 128px) 22px; padding: 6px; border-radius: calc(var(--r-card) + 6px); background: var(--field); box-shadow: inset 0 0 0 1px var(--line), var(--small); }
.say textarea { flex: 1; min-height: 40px; max-height: 180px; padding: 9px 4px; border: 0; outline: 0; background: none; font-size: 16px; line-height: 22px; resize: none; field-sizing: content; }
.say .button:last-child { width: 40px; padding: 0; border-radius: var(--r-card); }
@media (hover: hover) { .thread li:hover time { opacity: 1; } }
`,js:`const say = document.querySelector('.say'), words = say.querySelector('textarea'), thread = document.querySelector('.thread ol');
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
  time.textContent = new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  li.append(p, time);
  thread.append(li);
  words.value = '';
  thread.scrollTo({ top: thread.scrollHeight, behavior: 'smooth' });
});
`}; },
    editor(){ const tools=['cursor','pencil','design','image','talk']; return {bare:true,html:`  <div class=""editor"">
    <main class=""canvas""><div class=""page""><p class=""huge"">${esc(spec.headline)}</p></div></main>
    <header><a class=""button bare"" href=""#"" aria-label=""Back"">${icon('back')}</a><b>${esc(spec.name)}</b><span class=""soft"">Saved</span></header>
    <div class=""top""><button class=""button bare"" aria-label=""Undo"">${icon('undo')}</button><button class=""button bare"" aria-label=""Redo"">${icon('redo')}</button><button class=""button"">${esc(act)}</button></div>
    <div class=""tools"" role=""toolbar"" aria-label=""Tools"">${tools.map((n,k)=>`<button class=""button bare"" aria-pressed=""${!k}"" aria-label=""${['Select','Draw','Shape','Picture','Text'][k]}"">${icon(n)}</button>`).join('')}</div>
    <aside class=""props"">
${groups.map(g=>`      <section><h2>${esc(g.title)}</h2>
${g.items.map(i=>/%$/.test(i.price||'')?`        <label class=""slide""><span>${esc(i.name)}</span><output class=""num"">${esc(i.price)}</output><input type=""range"" value=""${parseInt(i.price,10)||0}""></label>`:/^#[0-9a-f]{6}$/i.test(i.price||'')?`        <label class=""prop""><span>${esc(i.name)}</span><input type=""color"" value=""${esc(i.price)}""></label>`:`        <label class=""prop""><span>${esc(i.name)}</span><input class=""num"" value=""${esc(i.price)}""></label>`).join('\n')}
      </section>`).join('\n')}
    </aside>
    <div class=""zoom""><button class=""button bare"" aria-label=""Smaller"">${icon('minus')}</button><span class=""num"">100 %</span><button class=""button bare"" aria-label=""Larger"">${icon('plus')}</button></div>
  </div>
`,css:`.editor { position: relative; height: 100dvh; overflow: hidden; }
.canvas { position: absolute; inset: 0; display: grid; place-items: center; padding: 84px 320px 72px 96px; }
.page { display: grid; align-items: end; width: 100%; max-width: 1000px; max-height: 100%; aspect-ratio: 4 / 3; padding: 6%; border-radius: 3px; background: var(--paper); color: var(--paper-ink); box-shadow: var(--lift); }
.page .huge { font-size: clamp(34px, 6vw, 88px); line-height: 1; }
.editor > :is(header, .top, .tools, .zoom, aside) { position: absolute; display: flex; align-items: center; gap: 2px; padding: 5px; border-radius: calc(var(--r) + 5px); background: var(--raised); box-shadow: var(--lift); }
.editor > header { top: 14px; left: 14px; padding-right: 16px; }
.editor > header .soft { margin-left: 10px; font-size: 13.5px; }
.editor > .top { top: 14px; right: 14px; }
.editor > .top .button:last-child { margin-left: 6px; }
.editor > .tools { left: 14px; top: 50%; flex-direction: column; translate: 0 -50%; }
.tools [aria-pressed=true] { background: var(--accent); color: var(--on-accent); }
.editor > .zoom { left: 50%; bottom: 14px; translate: -50% 0; }
.zoom span { min-width: 58px; text-align: center; }
.editor > .props { top: 78px; right: 14px; bottom: 14px; display: block; width: 272px; padding: 18px; overflow: auto; }
aside section + section { margin-top: 24px; padding-top: 22px; border-top: 1px solid var(--line); }
aside h2 { margin-bottom: 8px; font: inherit; font-weight: 600; letter-spacing: 0; }
.prop { display: grid; grid-template-columns: minmax(0, 1fr) 116px; align-items: center; min-height: 42px; color: var(--soft); }
.prop input:not([type=color]) { width: 100%; height: 34px; padding: 0 10px; border: 0; border-radius: calc(var(--r) - 2px); background: var(--fill); color: var(--ink); }
.prop input[type=color] { width: 100%; height: 34px; padding: 0; border: 0; border-radius: calc(var(--r) - 2px); background: none; overflow: hidden; }
.slide { display: grid; grid-template-columns: 1fr auto; gap: 4px; padding-block: 8px; color: var(--soft); }
.slide output { color: var(--ink); }
.slide input { grid-column: 1 / -1; width: 100%; }
@media (max-width: 760px) { .canvas { padding: 76px 16px 180px; } .editor > .top { top: 14px; } .editor > header .soft, .zoom, .top [aria-label] { display: none !important; } .editor > .tools { top: auto; left: 50%; bottom: 14px; flex-direction: row; translate: -50% 0; } .editor > .props { inset: auto 14px 76px; width: auto; max-height: 96px; } }
`,js:`document.querySelector('.tools').addEventListener('click', e => {
  const tool = e.target.closest('button');
  if (tool) document.querySelectorAll('.tools button').forEach(b => b.setAttribute('aria-pressed', String(b === tool)));
});
document.querySelectorAll('.slide input').forEach(i => i.addEventListener('input', () => { i.previousElementSibling.textContent = i.value + ' %'; }));
`}; }
  };
  const kind=S[spec.screen]?spec.screen:'list', scr=S[kind](), OWN={list:'two',dashboard:'figures',table:'records',board:'boarded',calendar:'week',settings:'set',chat:'thread'}[kind];
  const split=(s,by)=>{ const l=['']; let d=0; for(const c of s){ if(c==='('||c==='[') d++; if(c===')'||c===']') d--; if(c===by&&!d) l.push(''); else l[l.length-1]+=c; } return l.map(x=>x.trim()).filter(Boolean); };
  const inside=css=>{ let r='',i=0; while(i<css.length){ const o=css.indexOf('{',i); if(o<0){ r+=css.slice(i); break; } let d=1,k=o+1; while(d&&k<css.length){ if(css[k]==='{') d++; if(css[k]==='}') d--; k++; } const lead=/^\s*/.exec(css.slice(i,o))[0], sel=css.slice(i,o).trim(), body=css.slice(o+1,k-1); r+=lead+(sel[0]==='@'?sel+' {'+(/^@(media|supports)/.test(sel)?inside(body):body)+'}':split(sel,',').map(s=>new RegExp('^\\.'+OWN+'\\b').test(s)?s:'.'+OWN+' '+s).join(', ')+' {'+body+'}'); i=k; } return r; };
  if(OWN){
    scr.css=inside(scr.css);
    scr.html=scr.html.replace(/<main class=""/,`<main id=""${id}""${spec.add?' hidden':''} class=""`);
    if(scr.js) scr.js=`{\n  const main = document.getElementById('${id}');\n${scr.js.replace(new RegExp(`document\\.querySelector\\('\\.${OWN}'\\)`,'g'),'main').replace(/document\.querySelector/g,'main.querySelector').trimEnd().split('\n').map(l=>'  '+l).join('\n')}\n}\n`;
    if(!spec.add) scr.js=`const screens = [...document.querySelectorAll('.app > main')], entries = [...document.querySelectorAll('.nav a')];
const turn = () => {
  const open = screens.find(s => '#' + s.id === location.hash) || screens[0];
  screens.forEach(s => { s.hidden = s !== open; });
  entries.forEach(a => { if (a.hash === '#' + open.id) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current'); });
};
addEventListener('hashchange', turn);
turn();
`+scr.js;
  }
  const rad=d=>d*Math.PI/180, own=(spec.colours||[]).length>2, lab3=h=>{ const m=[1,3,5].map(i=>parseInt(h.substr(i,2),16)); return t.lab(...m); }, polar=l=>({L:l[0],C:Math.hypot(l[1],l[2]),h:Math.atan2(l[2],l[1])});
  const HUES=[250,28,155,215,200,85,350,130,235,55], base=own?polar(lab3(spec.colours[2])):{L:.55,C:.17,h:rad(HUES[seed%HUES.length])}, gr=own?polar(lab3(spec.colours[0])):null, hue=gr&&gr.C>.02?gr.h:base.h, glow=(h=>{ const d=((h*180/Math.PI)%360+360)%360; return d>45&&d<130; })(base.h), other=base.h+rad(own&&gr&&gr.C>.05?0:150);
  const face=f=>`""${f.family}"", ${f.kind||'system-ui, sans-serif'}`, H=t.faces.head, T=t.faces.text;
  const white=[255,255,255], pair=c=>ratio(lum(c),1)>=3.2?white:lch(.18,.03,base.h);
  const strong=(L,C,h,against)=>{ let l=L; const dark=lum(against)<.2; for(let i=0;i<60;i++){ const x=lch(l,C,h); if(ratio(lum(x),lum(against))>=4.5) return x; l+=dark?.008:-.008; if(l<.1||l>.97) return x; } return lch(l,C,h); };
  const skin=(name,o)=>{ const dark=lum(o.panel)<.18, ink=o.ink, acc=o.accent, on=o.on||pair(acc), mix=(a,p,b)=>`color-mix(in oklch, ${a} ${p}%, ${b})`, r=o.r;
    const vars=`:root {
  color-scheme: ${dark?'dark':'light'};
  --ground: ${hex(o.ground)}; --panel: ${hex(o.panel)}; --raised: ${hex(o.raised)}; --field: ${hex(o.field||o.raised)}; --ink: ${hex(ink)}; --accent: ${hex(acc)}; --on-accent: ${hex(on)}; --accent-ink: ${hex(strong(polar(lab3(hex(acc))).L,polar(lab3(hex(acc))).C,polar(lab3(hex(acc))).h,o.panel))};
  --soft: ${mix('var(--ink)',dark?68:66,'var(--panel)')}; --faint: ${mix('var(--ink)',50,'var(--panel)')}; --line: ${mix('var(--ink)',dark?13:o.lines||11,'transparent')}; --fill: ${mix('var(--ink)',dark?8:6,'transparent')}; --fill-more: ${mix('var(--ink)',dark?14:11,'transparent')}; --tint: ${mix('var(--accent)',dark?24:14,'var(--panel)')};
  --side: ${o.side?hex(o.side):'transparent'}; --side-ink: ${hex(o.sideInk||ink)}; --side-soft: ${mix('var(--side-ink)',72,o.side?'var(--side)':'var(--ground)')}; --side-on: ${o.sideOn||mix('var(--side-ink)',9,'transparent')};
  --good: ${dark?'#54c98a':'#1a8a50'}; --warn: ${dark?'#e8b23c':'#b97a00'}; --bad: ${dark?'#f0776b':'#c8372d'}; --paper: ${dark?'#f4f4f2':'#ffffff'}; --paper-ink: #1a1a1a;
  --r: ${r}px; --r-card: ${Math.round(r*1.3)}px; --r-sheet: ${o.gutter?Math.round(r*1.5):0}px; --gutter: ${o.gutter||0}px; --gutter-left: 0px; --row: ${o.row||52}px; --h1: ${o.h1||30}px;
  --small: ${dark?`inset 0 1px 0 rgb(255 255 255 / .06), 0 1px 2px rgb(0 0 0 / .3)`:`0 0 0 1px ${mix(hex(ink),7,'transparent')}, 0 1px 2px ${mix(hex(ink),8,'transparent')}`}; --lift: ${dark?`inset 0 1px 0 rgb(255 255 255 / .08), 0 0 0 1px rgb(255 255 255 / .05), 0 12px 32px -8px rgb(0 0 0 / .6)`:`0 0 0 1px ${mix(hex(ink),7,'transparent')}, 0 2px 4px ${mix(hex(ink),5,'transparent')}, 0 14px 34px -10px ${mix(hex(ink),24,'transparent')}`}; --sheet: ${o.gutter?dark?'inset 0 1px 0 rgb(255 255 255 / .05)':`0 0 0 1px ${mix(hex(ink),6,'transparent')}, 0 1px 3px ${mix(hex(ink),6,'transparent')}`:'none'};
  --text: ${T.weight} 1em/1.45 ${face(T)}; --head: ${H.weight} 1em/1.1 ${face(H)}; --track: ${H.track??-.02}em;${H.stretch?` --stretch: ${H.stretch};`:''}
  --out: cubic-bezier(.22, 1, .36, 1);
}`;
    const blend=(a,p,b)=>{ const A=polar(lab3(hex(a))), B=polar(lab3(hex(b))), k=p/100; let d=A.h-B.h; if(d>Math.PI) d-=2*Math.PI; if(d<-Math.PI) d+=2*Math.PI; const h=A.C<.004?B.h:B.C<.004?A.h:B.h+d*k; return hex(lch(B.L+(A.L-B.L)*k,B.C+(A.C-B.C)*k,h)); }, thin=(c,p)=>'#'+Math.round(p*2.55).toString(16).padStart(2,'0')+hex(c).slice(1), sideOn=/^rgb\(0/.test(o.sideOn||'')?'#1a000000':/^rgb\(255/.test(o.sideOn||'')?'#29ffffff':o.sideOn==='transparent'?'#00000000':thin(o.sideInk||ink,9);
    const tones={Ground:hex(o.ground),Panel:hex(o.panel),Raised:hex(o.raised),Field:hex(o.field||o.raised),Ink:hex(ink),Soft:blend(ink,dark?68:66,o.panel),Faint:blend(ink,50,o.panel),Line:thin(ink,dark?15:o.lines||13),Fill:thin(ink,dark?9:7),FillMore:thin(ink,dark?18:15),Tint:blend(acc,dark?26:15,o.panel),Accent:hex(acc),OnAccent:hex(on),Side:hex(o.side||o.ground),SideInk:hex(o.sideInk||ink),SideSoft:blend(o.sideInk||ink,74,o.side||o.ground),SideOn:sideOn,Good:dark?'#54c98a':'#1a8a50',Warn:dark?'#e8b23c':'#b97a00',Bad:dark?'#f0776b':'#c8372d'};
    return {family:name,name,kind,score:0,vars,dark,tones,r,gutter:o.gutter||0,css:scr.css,js:scr.js,id,entry:here<0?entry(spec.headline,links.length,false):'',nav:spec.bare?(a=>{ spec.add=false; const s=side(); spec.add=a; return s; })(spec.add):'',html:spec.add?scr.html:scr.bare?`<div>\n${scr.html}</div>\n`.replace(/^<div>\n|<\/div>\n$/g,''):`<div class=""app${plain?' plain':''}"">\n${scr.html}</div>\n`}; };
  const A=glow?lch(.8,.16,base.h):lch(clamp(base.L,.5,.6),clamp(base.C,.12,.21),base.h), Adark=glow?lch(.82,.16,base.h):lch(clamp(base.L+.1,.64,.74),clamp(base.C,.11,.18),base.h);
  const pool=[
    ()=>skin('A sheet on tinted ground',{ground:lch(.948,.016,hue),panel:lch(.995,.003,hue),raised:lch(1,0,hue),ink:lch(.22,.02,hue),accent:A,r:11,gutter:10,sideOn:'color-mix(in oklch, var(--side-ink) 8%, transparent)'}),
    ()=>skin('Night, lit from in front',{ground:lch(.175,.014,hue),panel:lch(.215,.016,hue),raised:lch(.27,.018,hue),field:lch(.19,.014,hue),ink:lch(.95,.008,hue),accent:Adark,r:10,gutter:10}),
    ()=>skin('One deep colour',{ground:lch(.27,.075,base.h),panel:lch(.315,.08,base.h),raised:lch(.375,.085,base.h),field:lch(.285,.075,base.h),ink:lch(.965,.018,base.h),accent:lch(.86,.15,other),on:lch(.22,.05,other),r:14,gutter:10}),
    ()=>skin('A coloured side',{ground:lch(.99,.004,hue),panel:lch(.99,.004,hue),raised:lch(1,0,hue),ink:lch(.2,.02,hue),accent:A,side:glow?lch(.84,.15,base.h):lch(.42,clamp(base.C,.1,.17),base.h),sideInk:glow?lch(.2,.04,base.h):white,sideOn:glow?'rgb(0 0 0 / .1)':'rgb(255 255 255 / .16)',r:9,row:50,h1:32}),
    ()=>skin('Tinted all over',{ground:lch(.915,.048,base.h),panel:lch(.915,.048,base.h),raised:lch(.965,.024,base.h),field:lch(.955,.028,base.h),ink:lch(.24,.07,base.h),accent:lch(.26,.075,base.h),on:lch(.955,.03,base.h),r:18,lines:16,h1:38,row:56}),
    ()=>skin('Black and white print',{ground:[255,255,255],panel:[255,255,255],raised:[255,255,255],ink:[17,17,17],accent:A,r:0,lines:18,h1:44,row:54,sideOn:'transparent'})
  ];
  const done=l=>{ if(spec.program){ const night=pool[1](), day=pool[0](); for(const s of l){ const own=/deep|all over/.test(s.name); Object.assign(s,program(spec,groups,scr,kind,links,guess,WORDS,s,own?null:s.dark?day:night)); } } return l; };
  const ASKED='The colours that were asked for';
  if(spec.skin&&spec.skin!==ASKED){ const k=pool.map(f=>f()).find(s=>s.name===spec.skin); if(k) return {about:{colours:{accent:hex(A),onAccent:hex(pair(A))},screen:kind},list:done([k])}; }
  const start=seed%pool.length, picks=own?[0,1,2,3,4].map(k=>pool[k]):[...pool.slice(start),...pool.slice(0,start)].slice(0,6), list=[];
  if(own&&(!spec.skin||spec.skin===ASKED)){ const g=lab3(spec.colours[0]), i=lab3(spec.colours[1]), rgb=h=>[1,3,5].map(k=>parseInt(h.substr(k,2),16)), G=rgb(spec.colours[0]), I=rgb(spec.colours[1]), dark=g[0]<.45, p=polar(g); if(ratio(lum(G),lum(I))>=6) list.push(skin(ASKED,{ground:G,panel:dark?lch(p.L+.045,p.C,p.h):lch(Math.min(1,p.L+.03),p.C*.5,p.h),raised:dark?lch(p.L+.1,p.C,p.h):lch(Math.min(1,p.L+.05),p.C*.3,p.h),field:dark?lch(p.L+.02,p.C,p.h):null,ink:I,accent:rgb(spec.colours[2]),r:[11,6,16][seed%3],gutter:10})); }
  if(spec.skin&&list.length) return {about:{colours:{accent:hex(A),onAccent:hex(pair(A))},screen:kind},list:done(list)};
  for(const f of picks) list.push(f());
  const out=done(list.slice(0,6));
  const measure=i=>{ const v=(i.price||'').trim(), n=(i.note||'').trim(), date=/\b(19|20)\d\d\b|\d{1,2}[.\/]\d{1,2}|\d{1,2}:\d\d/; if(/^\d[\d\s.,]*\s+\p{L}[\p{L}\s]*$/u.test(v)&&!date.test(v)&&v.length<16) return i; const m=/^(?:\p{L}+\s+)?(\d+)\s+(\p{L}+)$/u.exec(n.split(/[,;]/)[0]); return m&&!date.test(m[0])?{...i,price:m[1]+' '+m[2],note:[v,n.split(/[,;]\s*/).slice(1).join(', ')].filter(Boolean).join(', ')}:null; };
  if(kind==='list'&&links.length<2&&!spec.add&&!spec.only&&!spec.skin){ const big=all.map(measure).filter(Boolean); if(big.length>1&&big.length>=all.length*.6){ const o=await interfaces({...spec,screen:'focus',groups:[{title:'',items:big}],only:true,seed:seed+3}); out.splice(3,3,...o.list.slice(0,3)); } }
  return {about:{colours:{accent:hex(A),onAccent:hex(pair(A))},screen:kind},list:out};
}";

        public const string Programs = @"const STYLES=`<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Ring'><Setter Property='Control.Template'><Setter.Value><ControlTemplate><Border BorderBrush='{DynamicResource Accent}' BorderThickness='2' CornerRadius='@R3' Margin='-3'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Icon' TargetType='Path'><Setter Property='Width' Value='18'/><Setter Property='Height' Value='18'/><Setter Property='Stroke' Value='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Control}}'/><Setter Property='StrokeThickness' Value='1.35'/><Setter Property='StrokeStartLineCap' Value='Round'/><Setter Property='StrokeEndLineCap' Value='Round'/><Setter Property='StrokeLineJoin' Value='Round'/><Setter Property='SnapsToDevicePixels' Value='False'/><Setter Property='VerticalAlignment' Value='Center'/></Style>
  <Style x:Key='Title' TargetType='TextBlock'><Setter Property='FontFamily' Value='@HEAD'/><Setter Property='FontWeight' Value='@HW'/><Setter Property='FontSize' Value='28'/><Setter Property='TextWrapping' Value='Wrap'/></Style>
  <Style x:Key='Huge' TargetType='TextBlock'><Setter Property='FontFamily' Value='@HEAD'/><Setter Property='FontWeight' Value='@HW'/></Style>
  <Style x:Key='Small' TargetType='TextBlock'><Setter Property='Foreground' Value='{DynamicResource Soft}'/><Setter Property='FontSize' Value='13'/><Setter Property='TextTrimming' Value='CharacterEllipsis'/></Style>
  <Style TargetType='Button'>
    <Setter Property='Background' Value='{DynamicResource Accent}'/><Setter Property='Foreground' Value='{DynamicResource OnAccent}'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Padding' Value='16,0'/><Setter Property='MinHeight' Value='38'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Grid x:Name='All' RenderTransformOrigin='.5,.5'><Grid.RenderTransform><ScaleTransform x:Name='Press'/></Grid.RenderTransform>
        <Border Background='{TemplateBinding Background}' CornerRadius='@R'/><Border x:Name='Wash' Background='{TemplateBinding Foreground}' CornerRadius='@R' Opacity='0'/>
        <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='True'/></Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Wash' Property='Opacity' Value='.1'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Press' Storyboard.TargetProperty='ScaleX' To='.97' Duration='0:0:.08'/><DoubleAnimation Storyboard.TargetName='Press' Storyboard.TargetProperty='ScaleY' To='.97' Duration='0:0:.08'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Press' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:.16'/><DoubleAnimation Storyboard.TargetName='Press' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:.16'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='All' Property='Opacity' Value='.45'/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Quiet' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'><Setter Property='Background' Value='{DynamicResource Fill}'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='FontWeight' Value='Normal'/></Style>
  <Style x:Key='Bare' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'><Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='{DynamicResource Soft}'/><Setter Property='Padding' Value='10,0'/><Setter Property='MinWidth' Value='38'/></Style>
  <Style TargetType='TextBox'>
    <Setter Property='Background' Value='{DynamicResource Field}'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='CaretBrush' Value='{DynamicResource Ink}'/><Setter Property='SelectionBrush' Value='{DynamicResource Accent}'/><Setter Property='Padding' Value='9,0'/><Setter Property='MinHeight' Value='38'/><Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='Edge' Background='{TemplateBinding Background}' BorderBrush='{DynamicResource Line}' BorderThickness='1' CornerRadius='@R'><Grid><TextBlock x:Name='Hint' Text='{TemplateBinding Tag}' Foreground='{DynamicResource Faint}' Margin='12,0' VerticalAlignment='Center' IsHitTestVisible='False' Visibility='Collapsed'/><ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}'/></Grid></Border>
      <ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='Hint' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Edge' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><DockPanel Background='Transparent'>
      <Grid DockPanel.Dock='Right' Width='42' Height='24' VerticalAlignment='Center'><Border x:Name='Track' CornerRadius='12' Background='{DynamicResource FillMore}'/><Ellipse x:Name='Knob' Width='18' Height='18' HorizontalAlignment='Left' Margin='3,0' Fill='White'><Ellipse.RenderTransform><TranslateTransform x:Name='Slide'/></Ellipse.RenderTransform></Ellipse></Grid>
      <ContentPresenter VerticalAlignment='Center' Margin='0,0,16,0'/></DockPanel>
      <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Track' Property='Background' Value='{DynamicResource Accent}'/><Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Slide' Storyboard.TargetProperty='X' To='18' Duration='0:0:.16'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Slide' Storyboard.TargetProperty='X' To='0' Duration='0:0:.16'/></Storyboard></BeginStoryboard></Trigger.ExitActions></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='RadioButton'>
    <Setter Property='Foreground' Value='{DynamicResource Soft}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'><Border x:Name='Face' Background='Transparent' CornerRadius='@R2' Padding='14,0' MinHeight='32'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Face' Property='Background' Value='{DynamicResource Raised}'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Pick' TargetType='Border'><Setter Property='Background' Value='{DynamicResource Fill}'/><Setter Property='CornerRadius' Value='@R1'/><Setter Property='Padding' Value='3'/><Setter Property='HorizontalAlignment' Value='Left'/></Style>
  <Style TargetType='ListBox'><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/></Style>
  <Style TargetType='ListBoxItem'>
    <Setter Property='Padding' Value='12,10'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Border x:Name='Row' Background='Transparent' CornerRadius='@R'><ContentPresenter Margin='{TemplateBinding Padding}'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource Fill}'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource Tint}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Entry' TargetType='ListBoxItem' BasedOn='{StaticResource {x:Type ListBoxItem}}'>
    <Setter Property='Foreground' Value='{DynamicResource SideSoft}'/><Setter Property='Margin' Value='0,1'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Border x:Name='Row' Background='Transparent' CornerRadius='@R' Cursor='Hand'><ContentPresenter Margin='12,10'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='{DynamicResource SideInk}'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource SideOn}'/><Setter Property='Foreground' Value='{DynamicResource SideInk}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='Thumb' TargetType='Thumb'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Border x:Name='Bar' Background='{DynamicResource Faint}' Opacity='.45' CornerRadius='3' Margin='2'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bar' Property='Opacity' Value='.8'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb Style='{StaticResource Thumb}'/></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter>
    <Style.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0'/></Trigger><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='10'/><Setter Property='MinHeight' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track'><Track.Thumb><Thumb Style='{StaticResource Thumb}'/></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers>
  </Style>
  <Style TargetType='ComboBoxItem'><Setter Property='Padding' Value='10,8'/><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='Row' Background='Transparent' CornerRadius='@R2'><ContentPresenter Margin='{TemplateBinding Padding}'/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource Fill}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='MinHeight' Value='38'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>
      <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='{DynamicResource Field}' BorderBrush='{DynamicResource Line}' BorderThickness='1' CornerRadius='@R'><Path HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,13,0' Data='M0,0 L4.500,4.500 L9,0' Stroke='{DynamicResource Soft}' StrokeThickness='1.4' StrokeStartLineCap='Round' StrokeEndLineCap='Round'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton>
      <ContentPresenter Margin='12,0,32,0' VerticalAlignment='Center' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/>
      <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Placement='Bottom' VerticalOffset='4' Focusable='False'><Border Margin='12,0,12,16' Padding='4' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='320' Background='{DynamicResource Raised}' BorderBrush='{DynamicResource Line}' BorderThickness='1' CornerRadius='@R1'><Border.Effect><DropShadowEffect BlurRadius='18' ShadowDepth='5' Direction='270' Opacity='.24'/></Border.Effect><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='ToolTip'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='{DynamicResource Ink}' CornerRadius='6' Padding='9,5'><ContentPresenter TextBlock.Foreground='{DynamicResource Panel}' TextBlock.FontSize='13'/></Border></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ContextMenu'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'><Border Margin='10,4,10,14' Padding='4' Background='{DynamicResource Raised}' BorderBrush='{DynamicResource Line}' BorderThickness='1' CornerRadius='@R1'><Border.Effect><DropShadowEffect BlurRadius='18' ShadowDepth='5' Direction='270' Opacity='.24'/></Border.Effect><ItemsPresenter/></Border></ControlTemplate></Setter.Value></Setter><Setter Property='HasDropShadow' Value='False'/></Style>
  <Style TargetType='MenuItem'><Setter Property='Foreground' Value='{DynamicResource Ink}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Border x:Name='Row' Background='Transparent' CornerRadius='@R2' Padding='12,8'><DockPanel><TextBlock DockPanel.Dock='Right' Text='{TemplateBinding InputGestureText}' Foreground='{DynamicResource Soft}' Margin='28,0,0,0'/><ContentPresenter ContentSource='Header' RecognizesAccessKey='True'/></DockPanel></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource Fill}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ProgressBar'><Setter Property='Height' Value='4'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ProgressBar'><Grid><Border x:Name='PART_Track' Background='{DynamicResource FillMore}' CornerRadius='2'/><Border x:Name='PART_Indicator' Background='{DynamicResource Accent}' CornerRadius='2' HorizontalAlignment='Left'/></Grid></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>`.replace(/(\d)00(?=[, ])/g,'$1');
const FACES=[['Bahnschrift SemiCondensed, Bahnschrift','SemiBold','Bahnschrift',600,'87%'],['Segoe UI Variable Display, Segoe UI','Bold','Segoe UI Variable Display',700,''],['Sitka Display, Georgia','SemiBold','Sitka Display',600,''],['Bahnschrift Condensed, Bahnschrift','Bold','Bahnschrift',700,'75%'],['Georgia','Normal','Georgia',400,''],['Segoe UI Variable Display, Segoe UI','Light','Segoe UI Variable Display',300,'']];
function program(spec,groups,scr,kind,links,guess,WORDS,skin,mate){
  const x=s=>String(s??'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/'/g,'&apos;').replace(/""/g,'&quot;').replace(/^\{/,'{}{'), all=groups.flatMap(g=>g.items), first=all[0]||{name:spec.headline,price:'',note:''};
  const icon=n=>`<Path Style='{StaticResource Icon}' Data='${ICONS[n]||ICONS.dot}'/>`, face=spec.face, r=skin.r, act=spec.button||'Add';
  const styles=STYLES.replace(/@HEAD/g,face[0]).replace(/@HW/g,face[1]).replace(/@R3/g,String(r+3)).replace(/@R2/g,String(Math.max(0,r-2))).replace(/@R1/g,String(r+1)).replace(/@R/g,String(r));
  const plus=(at='')=>`<Button x:Name='Add'${at}><StackPanel Orientation='Horizontal'>${icon('plus')}<TextBlock Text='${x(act)}' Margin='7,0,2,0' VerticalAlignment='Center'/></StackPanel></Button>`;
  const status=`<StackPanel Orientation='Horizontal' VerticalAlignment='Center'><Ellipse Width='8' Height='8' Margin='0,1,8,0'><Ellipse.Style><Style TargetType='Ellipse'><Setter Property='Fill' Value='{DynamicResource Faint}'/><Style.Triggers><DataTrigger Binding='{Binding Tone}' Value='good'><Setter Property='Fill' Value='{DynamicResource Good}'/></DataTrigger><DataTrigger Binding='{Binding Tone}' Value='warn'><Setter Property='Fill' Value='{DynamicResource Warn}'/></DataTrigger><DataTrigger Binding='{Binding Tone}' Value='bad'><Setter Property='Fill' Value='{DynamicResource Bad}'/></DataTrigger><DataTrigger Binding='{Binding State}' Value=''><Setter Property='Visibility' Value='Collapsed'/></DataTrigger></Style.Triggers></Style></Ellipse.Style></Ellipse><TextBlock Text='{Binding State}'/></StackPanel>`;
  const head=(find,add)=>`<DockPanel LastChildFill='False'><TextBlock Style='{StaticResource Title}' Text='${x(spec.headline)}' VerticalAlignment='Center'/>${add?plus("" DockPanel.Dock='Right'""):''}${find?`<TextBox x:Name='Search' DockPanel.Dock='Right' Tag='Search' Width='230' Margin='0,0,12,0'/>`:''}</DockPanel>`;
  const states=[...new Set(all.map(i=>((i.marks||[])[0]||['',''])[1]).filter(Boolean))], sizes={focus:[760,600],list:[1040,700],table:[1000,660],dashboard:[1100,780],settings:[820,700]};
  const B={
    focus(){ return `<Grid Margin='28,18,28,24'><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
    <DockPanel LastChildFill='False'>${plus("" DockPanel.Dock='Right'"")}</DockPanel>
    <Grid Grid.Row='1' x:Name='First' Margin='0,8,0,20'><Grid.RowDefinitions><RowDefinition/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
      <Viewbox HorizontalAlignment='Left' VerticalAlignment='Bottom' MaxHeight='330' StretchDirection='Both'><StackPanel>
        <TextBlock FontSize='22' Margin='3,0,0,14' Style='{StaticResource Title}' TextWrapping='NoWrap' Text='{Binding Name}'/>
        <StackPanel Orientation='Horizontal'><TextBlock x:Name='Figure' Style='{StaticResource Huge}' FontSize='170' VerticalAlignment='Bottom' Text='{Binding Big}'/><TextBlock x:Name='Unit' Style='{StaticResource Title}' FontSize='36' Margin='14,0,0,0' VerticalAlignment='Bottom' TextWrapping='NoWrap' Text='{Binding Unit}'/></StackPanel></StackPanel></Viewbox>
      <DockPanel Grid.Row='1' Margin='2,18,0,0'><Button DockPanel.Dock='Right' Style='{StaticResource Bare}' MinHeight='32' Tag='remove' ToolTip='Remove'>${icon('cross')}</Button><TextBlock FontSize='16' VerticalAlignment='Center' TextWrapping='Wrap' Text='{Binding Note}'/></DockPanel></Grid>
    <ListBox Grid.Row='2' x:Name='Rows' MaxHeight='240' Margin='-12,0'><ListBox.ItemTemplate><DataTemplate><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='Auto' MinWidth='64'/><ColumnDefinition Width='Auto' MinWidth='58'/><ColumnDefinition/><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
      <TextBlock Style='{StaticResource Title}' FontSize='26' Text='{Binding Big}'/><TextBlock Grid.Column='1' Style='{StaticResource Small}' VerticalAlignment='Center' Margin='0,3,14,0' Text='{Binding Unit}'/><TextBlock Grid.Column='2' FontWeight='SemiBold' FontSize='15' VerticalAlignment='Center' TextTrimming='CharacterEllipsis' Text='{Binding Name}'/><TextBlock Grid.Column='3' Style='{StaticResource Small}' VerticalAlignment='Center' Margin='14,0' Text='{Binding Note}'/><Button Grid.Column='4' Style='{StaticResource Bare}' MinHeight='32' Tag='remove' ToolTip='Remove'>${icon('cross')}</Button></Grid></DataTemplate></ListBox.ItemTemplate></ListBox>
  </Grid>`; },
    list(){ return `<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='330' MinWidth='240'/><ColumnDefinition/></Grid.ColumnDefinitions>
    <Border BorderBrush='{DynamicResource Line}' BorderThickness='0,0,1,0'><DockPanel><DockPanel DockPanel.Dock='Top' Margin='24,22,14,14'><Button x:Name='Add' DockPanel.Dock='Right' Style='{StaticResource Bare}' ToolTip='${x(act)}'>${icon('plus')}</Button><TextBlock Style='{StaticResource Title}' FontSize='24' Text='${x(spec.headline)}' VerticalAlignment='Center'/></DockPanel><TextBox x:Name='Search' DockPanel.Dock='Top' Tag='Search' Margin='24,0,24,10'/>
      <ListBox x:Name='Rows' SelectedIndex='0' Padding='12,0,12,12'><ListBox.ItemTemplate><DataTemplate><StackPanel><DockPanel><TextBlock DockPanel.Dock='Right' Style='{StaticResource Small}' Margin='12,1,0,0' Text='{Binding Value}'/><TextBlock FontWeight='SemiBold' TextTrimming='CharacterEllipsis' Text='{Binding Name}'/></DockPanel><TextBlock Style='{StaticResource Small}' FontSize='14' Margin='0,2,0,0' Text='{Binding Note}'/></StackPanel></DataTemplate></ListBox.ItemTemplate></ListBox></DockPanel></Border>
    <ScrollViewer Grid.Column='1' VerticalScrollBarVisibility='Auto'><StackPanel x:Name='Detail' DataContext='{Binding SelectedItem, ElementName=Rows}' Margin='56,20,40,40'><StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,0,-14,26'><Button x:Name='Delete' Style='{StaticResource Bare}' ToolTip='Delete'>${icon('trash')}</Button></StackPanel><TextBlock Style='{StaticResource Title}' FontSize='38' MaxWidth='620' HorizontalAlignment='Left' Text='{Binding Name}'/><TextBlock Style='{StaticResource Small}' FontSize='14' Margin='1,10,0,26' Text='{Binding Value}'/><TextBlock FontSize='16' LineHeight='25' MaxWidth='620' HorizontalAlignment='Left' TextWrapping='Wrap' Text='{Binding Note}'/></StackPanel></ScrollViewer>
  </Grid>`; },
    table(){ const c=(spec.columns&&spec.columns.length>=3?spec.columns:['Name','Details','State','Value']), cols=`<Grid.ColumnDefinitions><ColumnDefinition Width='1.100*'/><ColumnDefinition Width='1.300*'/><ColumnDefinition Width='${states.length?'130':'0'}'/><ColumnDefinition Width='120'/></Grid.ColumnDefinitions>`.replace(/(\d)00\*/g,'$1*');
      return `<DockPanel Margin='32,24,20,20'><ContentControl DockPanel.Dock='Top' Focusable='False' Margin='0,0,12,0'>${head(true,true)}</ContentControl>
    ${states.length>1?`<Border DockPanel.Dock='Top' Style='{StaticResource Pick}' Margin='0,22,0,4'><StackPanel x:Name='Filter' Orientation='Horizontal'>${['All',...states].slice(0,5).map((s,k)=>`<RadioButton Content='${x(s[0].toUpperCase()+s.slice(1))}'${k?` Tag='${x(s)}'`:"" IsChecked='True'""}/>`).join('')}</StackPanel></Border>`:''}
    <Grid DockPanel.Dock='Top' Margin='12,14,22,8'>${cols}${[0,1,2,3].map(k=>`<TextBlock Grid.Column='${k}' Style='{StaticResource Small}'${k===3?"" TextAlignment='Right'"":''} Text='${x(k===3?c[c.length-1]:c[k]||'')}'/>`).join('')}</Grid>
    <ListBox x:Name='Rows' ScrollViewer.VerticalScrollBarVisibility='Visible'><ListBox.ItemContainerStyle><Style TargetType='ListBoxItem' BasedOn='{StaticResource {x:Type ListBoxItem}}'><Setter Property='Padding' Value='12,14'/></Style></ListBox.ItemContainerStyle><ListBox.ItemTemplate><DataTemplate><Grid>${cols}<TextBlock FontWeight='SemiBold' TextTrimming='CharacterEllipsis' Text='{Binding Name}'/><TextBlock Grid.Column='1' Style='{StaticResource Small}' FontSize='14' Margin='0,0,16,0' Text='{Binding Note}'/><ContentControl Grid.Column='2' Focusable='False'>${status}</ContentControl><TextBlock Grid.Column='3' TextAlignment='Right' Text='{Binding Value}'/></Grid></DataTemplate></ListBox.ItemTemplate></ListBox>
  </DockPanel>`; },
    dashboard(){ const [a,...rest]=(groups[0]||{items:[first]}).items, pts=(spec.points||[]).map(p=>Array.isArray(p)?+p[1]:+p), hi=Math.max(...pts), lo=Math.min(...pts,hi*.4), line=pts.length>2?pts.map((v,k)=>`${k?'L':'M'}${(k/(pts.length-1)*1000).toFixed(0)},${(250-(v-lo)/(hi-lo||1)*220).toFixed(0)}`).join(' '):'';
      return `<ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel Margin='0,24,0,32'>
    <ContentControl Focusable='False' Margin='34,0'>${head(false,false)}</ContentControl>
    <StackPanel Margin='34,22,34,0'><TextBlock Text='${x(a.name)}' FontSize='15'/><TextBlock x:Name='Figure' Style='{StaticResource Huge}' FontSize='104' Margin='-4,14,0,18' HorizontalAlignment='Left' Text='${x(a.price)}'/><TextBlock Style='{StaticResource Small}' FontSize='15' Text='${x(a.note)}'/></StackPanel>
    ${line?`<Grid Height='190' Margin='0,10,0,0'><Path Stretch='Fill' Data='${line} L1000,260 L0,260 Z' Fill='{DynamicResource Accent}' Opacity='.12'/><Path x:Name='Curve' Stretch='Fill' Data='${line}' Stroke='{DynamicResource Accent}' StrokeThickness='2.500' StrokeLineJoin='Round' Margin='0,0,0,${Math.round(190*(1-(250-(Math.min(...pts)-lo)/(hi-lo||1)*220-(250-220))/(260-30)))}'/></Grid>`.replace('2.500','2.5'):''}
    <UniformGrid Rows='1' Margin='34,24,34,0'>${rest.slice(0,4).map(i=>`<StackPanel><TextBlock Style='{StaticResource Small}' FontSize='14' Text='${x(i.name)}'/><TextBlock Style='{StaticResource Title}' Margin='0,2,0,1' Text='${x(i.price)}'/><TextBlock Style='{StaticResource Small}' Text='${x(i.note)}'/></StackPanel>`).join('')}</UniformGrid>
    ${groups.length>1?`<StackPanel Margin='34,36,34,0'><TextBlock Style='{StaticResource Title}' FontSize='20' Text='${x(groups[1].title)}' Margin='0,0,0,8'/><ListBox x:Name='Rows' Margin='-12,0'><ListBox.ItemTemplate><DataTemplate><DockPanel><TextBlock DockPanel.Dock='Right' FontWeight='SemiBold' Text='{Binding Value}'/><TextBlock Style='{StaticResource Small}' FontSize='14' DockPanel.Dock='Right' Margin='16,0,28,0' Text='{Binding Note}'/><TextBlock Text='{Binding Name}' TextTrimming='CharacterEllipsis'/></DockPanel></DataTemplate></ListBox.ItemTemplate></ListBox></StackPanel>`:''}
  </StackPanel></ScrollViewer>`; },
    settings(){ let n=0; const ctl=i=>{ const v=(i.price||'').trim(), o=v.split('/').map(s=>s.trim()).filter(Boolean), id=(i.name.replace(/[^A-Za-z0-9 ]/g,'').split(' ').filter(Boolean).map(w=>w[0].toUpperCase()+w.slice(1)).join('')||'Option')+(/^\d/.test(i.name)?'':''), nm=/^[A-Za-z]/.test(id)?id:'Option'+(++n); if(/^(on|off)$/i.test(v)) return `<CheckBox x:Name='${nm}' DockPanel.Dock='Right' VerticalAlignment='Center'${/on/i.test(v)?"" IsChecked='True'"":''}/>`; if(o.length>1) return `<Border DockPanel.Dock='Right' VerticalAlignment='Center' Style='{StaticResource Pick}'><StackPanel x:Name='${nm}' Orientation='Horizontal'>${o.map((s,k)=>`<RadioButton Content='${x(s.replace(/\*$/,''))}'${(o.some(q=>/\*$/.test(q))?/\*$/.test(s):!k)?"" IsChecked='True'"":''}/>`).join('')}</StackPanel></Border>`; return v?`<TextBox x:Name='${nm}' DockPanel.Dock='Right' VerticalAlignment='Center' Width='240' Text='${x(v)}'/>`:`<Button x:Name='${nm}' DockPanel.Dock='Right' VerticalAlignment='Center' Style='{StaticResource Quiet}' Content='Change'/>`; };
      return `<ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel Margin='36,28,36,36' MaxWidth='760'>
    <TextBlock Style='{StaticResource Title}' Text='${x(spec.headline)}'/>
${groups.map((g,k)=>`    <TextBlock Style='{StaticResource Title}' FontSize='18' Margin='0,${k?34:28},0,8' Text='${x(g.title)}'/>
${g.items.map(i=>`    <DockPanel MinHeight='56'>${ctl(i)}<StackPanel VerticalAlignment='Center' Margin='0,8,24,8'><TextBlock FontSize='15' Text='${x(i.name)}'/>${i.note?`<TextBlock Style='{StaticResource Small}' TextWrapping='Wrap' Text='${x(i.note)}'/>`:''}</StackPanel></DockPanel>`).join('\n')}`).join('\n')}
  </StackPanel></ScrollViewer>`; }
  };
  const use=B[kind]?kind:'table', [w,h]=sizes[use], menu=links.length>1&&use!=='focus', wide=w+(menu?200:0);
  let body=B[use]();
  if(menu) body=`<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='206'/><ColumnDefinition/></Grid.ColumnDefinitions>
  <Border Background='{DynamicResource Side}'><DockPanel Margin='12,18,12,12'><TextBlock DockPanel.Dock='Top' Style='{StaticResource Title}' FontSize='20' Margin='12,0,0,14' Foreground='{DynamicResource SideInk}' Text='${x(spec.name)}'/><ListBox x:Name='Menu' SelectedIndex='${Math.max(0,links.findIndex(l=>l.toLowerCase()===String(spec.headline).toLowerCase()))}' ItemContainerStyle='{StaticResource Entry}'>${links.map(l=>`<ListBoxItem><StackPanel Orientation='Horizontal'>${icon(guess(l,WORDS)||'dot').replace('<Path',""<Path Margin='0,2,0,0'"")}<TextBlock Margin='11,0,0,0' Text='${x(l)}'/></StackPanel></ListBoxItem>`).join('')}</ListBox></DockPanel></Border>
  <Border Grid.Column='1' x:Name='Page' Background='{DynamicResource Panel}'${skin.gutter?` CornerRadius='${Math.round(r*1.4)}' Margin='0,8,8,8'`:''}>${body}</Border>
</Grid>`;
  const NAMES=['Ground','Panel','Raised','Field','Ink','Soft','Faint','Line','Fill','FillMore','Tint','Accent','OnAccent','Side','SideInk','SideSoft','SideOn','Good','Warn','Bad'], arr=t=>NAMES.map(n=>`""${t[n]}""`).join(', '), dark=skin.dark?skin.tones:(mate||skin).tones, light=skin.dark?(mate||skin).tones:skin.tones;
  const id=(String(spec.name).normalize('NFKD').replace(/[^A-Za-z0-9 ]/g,'').split(' ').filter(Boolean).map(s=>s[0].toUpperCase()+s.slice(1)).join('')||'Program').replace(/^(\d)/,'P$1'), q=s=>'""'+String(s||'').replace(/\\/g,'\\\\').replace(/""/g,'\\""')+'""';
  const tone=s=>guess(s||'',[[/\b(paid|done|ok|open|active|ready|good|sent|live)\b/,'good'],[/\b(late|over\w*|fail\w*|out|error|blocked|bad|missing)\b/,'bad'],[/due|soon|low|wait|pend|progress/,'warn']])||'';
  const shown=use==='dashboard'?(groups[1]||{items:[]}).items:use==='settings'?[]:all, rows=/x:Name='Rows'/.test(body);
  const code=`using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
namespace ${id}
{
    public sealed class Item
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public string Note { get; set; }
        public string State { get; set; }
        public string Tone { get; set; }
        public string Big { get { int i = Value.IndexOf(' '); return i < 0 ? Value : Value.Substring(0, i); } }
        public string Unit { get { int i = Value.IndexOf(' '); return i < 0 ? """" : Value.Substring(i + 1); } }
        public Item(string name, string value, string note, string state, string tone) { Name = name; Value = value; Note = note; State = state; Tone = tone; }
    }
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application app = new Application();
            Look.Apply(app);
            Window window = (Window)XamlReader.Parse(View.Window);
            Look.Frame(window);
${use==='focus'||use==='dashboard'?`            Look.Trim(window, ""Figure""${use==='focus'?', ""Unit""':''});
`:''}${rows?`            ObservableCollection<Item> items = new ObservableCollection<Item>
            {
${shown.map(i=>{ const s=((i.marks||[])[0]||['',''])[1]; return `                new Item(${q(i.name)}, ${q(i.price)}, ${q(i.note)}, ${q(s)}, ${q(tone(s))})`; }).join(',\n')}
            };
            ListBox rows = (ListBox)window.FindName(""Rows"");
${use==='focus'?`            ICollectionView view = CollectionViewSource.GetDefaultView(items);
            view.Filter = delegate(object o) { return items.IndexOf((Item)o) > 0; };
            rows.ItemsSource = view;
            FrameworkElement first = (FrameworkElement)window.FindName(""First"");
            Action refresh = delegate { first.DataContext = items.Count > 0 ? items[0] : null; view.Refresh(); };
            refresh();
            window.AddHandler(Button.ClickEvent, new RoutedEventHandler(delegate(object s, RoutedEventArgs e)
            {
                Button b = e.OriginalSource as Button;
                if (b != null && Equals(b.Tag, ""remove"")) { items.Remove((Item)b.DataContext); refresh(); }
            }));
`:`            ICollectionView view = CollectionViewSource.GetDefaultView(items);
            rows.ItemsSource = view;
${/x:Name='Search'/.test(body)?`            TextBox search = (TextBox)window.FindName(""Search"");
            string state = """";
            view.Filter = delegate(object o)
            {
                Item i = (Item)o;
                return (i.Name + "" "" + i.Note + "" "" + i.Value).IndexOf(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0 && (state.Length == 0 || i.State == state);
            };
            search.TextChanged += delegate { view.Refresh(); };
${/x:Name='Filter'/.test(body)?`            foreach (RadioButton b in ((StackPanel)window.FindName(""Filter"")).Children) b.Checked += delegate(object s, RoutedEventArgs e) { state = (string)((RadioButton)s).Tag ?? """"; view.Refresh(); };
`:''}`:''}${use==='list'?`            ((Button)window.FindName(""Delete"")).Click += delegate { int at = rows.SelectedIndex; items.Remove((Item)rows.SelectedItem); rows.SelectedIndex = Math.Min(at, rows.Items.Count - 1); };
`:''}`}`:''}${/x:Name='Add'/.test(body)&&rows?`            ((Button)window.FindName(""Add"")).Click += delegate
            {
                string[] got = Look.Ask(window, ${q(act)}, ""Add"", new[] { ${q((spec.columns||[])[0]||'Name')}, ${q((spec.columns||[]).slice(-1)[0]||'Value')}, ${q((spec.columns||[])[1]||'Note')} }, new[] { """", """", """" }, delegate(string[] v) { return v[0].Trim().Length == 0 ? ""Fill in the first field."" : null; });
                if (got == null) return;
                items.Add(new Item(got[0].Trim(), got[1].Trim(), got[2].Trim(), """", """"));
                ${use==='focus'?'refresh();':'rows.SelectedIndex = rows.Items.Count - 1;'}
            };
`:''}            app.Run(window);
        }
    }
    static class View
    {
        public const string Window = @""<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
  Title='${x(spec.name)}' Width='${wide}' Height='${h}' MinWidth='${Math.round(wide*.62)}' MinHeight='${Math.round(h*.7)}' WindowStartupLocation='CenterScreen' Background='{DynamicResource Ground}' Foreground='{DynamicResource Ink}' FontFamily='Segoe UI Variable Text, Segoe UI' FontSize='14.5' UseLayoutRounding='True' TextOptions.TextFormattingMode='Ideal'>
  ${body.replace(/""/g,'""""')}
</Window>"";
    }
    static class Look
    {
        [DllImport(""dwmapi.dll"")]
        static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
        static readonly string[] Names = { ${NAMES.map(n=>`""${n}""`).join(', ')} };
        static readonly string[] Light = { ${arr(light)} };
        static readonly string[] Dark = { ${arr(dark)} };
        static bool Night { get { return Equals(Registry.GetValue(@""HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"", ""AppsUseLightTheme"", 1), 0); } }
        public static void Apply(Application app)
        {
            app.Resources = (ResourceDictionary)XamlReader.Parse(Styles);
            Colours(app);
            SystemEvents.UserPreferenceChanged += delegate { app.Dispatcher.BeginInvoke(new Action(delegate { Colours(app); foreach (Window w in app.Windows) Bar(w); })); };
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
            w.SourceInitialized += delegate { Bar(w); };
        }
        public static void Trim(Window w, params string[] names)
        {
            foreach (string n in names)
            {
                TextBlock t = (TextBlock)w.FindName(n);
                GlyphTypeface g;
                if (t == null || !new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch).TryGetGlyphTypeface(out g)) continue;
                Thickness m = t.Margin;
                t.Margin = new Thickness(m.Left, m.Top - (t.FontFamily.Baseline - g.CapsHeight) * t.FontSize, m.Right, m.Bottom - (t.FontFamily.LineSpacing - t.FontFamily.Baseline) * t.FontSize);
            }
        }
        static void Bar(Window w)
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            Color g = ((SolidColorBrush)Application.Current.Resources[""Ground""]).Color, t = ((SolidColorBrush)Application.Current.Resources[""Ink""]).Color;
            int dark = g.R * 3 + g.G * 6 + g.B < 1100 ? 1 : 0, ground = g.R | g.G << 8 | g.B << 16, ink = t.R | t.G << 8 | t.B << 16;
            DwmSetWindowAttribute(h, 20, ref dark, 4);
            DwmSetWindowAttribute(h, 35, ref ground, 4);
            DwmSetWindowAttribute(h, 36, ref ink, 4);
        }
        public static string[] Ask(Window owner, string title, string button, string[] labels, string[] values, Func<string[], string> wrong)
        {
            string[] result = null;
            StackPanel all = new StackPanel();
            TextBox[] boxes = new TextBox[labels.Length];
            all.Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.Resources[""Title""], FontSize = 22, Margin = new Thickness(0, 0, 0, 6) });
            for (int i = 0; i < labels.Length; i++)
            {
                all.Children.Add(new TextBlock { Text = labels[i], FontWeight = FontWeights.SemiBold, Margin = new Thickness(1, 12, 0, 6) });
                all.Children.Add(boxes[i] = new TextBox { Text = values[i] });
            }
            TextBlock error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(1, 12, 0, 0), Visibility = Visibility.Collapsed };
            error.SetResourceReference(TextBlock.ForegroundProperty, ""Bad"");
            all.Children.Add(error);
            Button ok = new Button { Content = button, IsDefault = true, MinWidth = 90 }, no = new Button { Content = ""Cancel"", IsCancel = true, Style = (Style)Application.Current.Resources[""Quiet""], Margin = new Thickness(0, 0, 8, 0) };
            StackPanel ends = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
            ends.Children.Add(no);
            ends.Children.Add(ok);
            all.Children.Add(ends);
            Border card = new Border { Width = 400, Margin = new Thickness(28), Padding = new Thickness(24, 20, 24, 24), CornerRadius = new CornerRadius(${Math.round(r*1.4)}), Child = all, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 32, ShadowDepth = 10, Direction = 270, Opacity = .35 } };
            card.SetResourceReference(Border.BackgroundProperty, ""Raised"");
            Window w = new Window { Owner = owner, Title = title, Content = card, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = owner.FontFamily, FontSize = owner.FontSize };
            w.SetResourceReference(Control.ForegroundProperty, ""Ink"");
            ok.Click += delegate
            {
                string[] now = Array.ConvertAll(boxes, delegate(TextBox b) { return b.Text; });
                string bad = wrong == null ? null : wrong(now);
                if (bad != null) { error.Text = bad; error.Visibility = Visibility.Visible; return; }
                result = now;
                w.DialogResult = true;
            };
            w.Loaded += delegate { boxes[0].Focus(); boxes[0].SelectAll(); };
            w.ShowDialog();
            return result;
        }
        const string Styles = @""${styles.replace(/""/g,'""""')}"";
    }
}
`;
  return {code,id,face:face[0].split(',')[0],used:use};
}";

        public const string App = @"*, ::before, ::after { box-sizing: border-box; margin: 0; }
html { height: 100%; -webkit-text-size-adjust: 100%; accent-color: var(--accent); }
body { height: 100%; background: var(--ground); color: var(--ink); font: var(--text); font-size: 15px; line-height: 1.45; -webkit-font-smoothing: antialiased; }
h1, h2, h3, .huge { font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); line-height: 1.1; text-wrap: balance; }
h1 { font-size: var(--h1); }
h2 { font-size: 20px; }
h3 { font-size: 16px; line-height: 1.3; letter-spacing: 0; }
p { text-wrap: pretty; }
ul, ol, dl { padding: 0; list-style: none; }
[hidden]:not(.toast) { display: none !important; }
a { color: inherit; text-decoration: none; }
button, input, select, textarea { font: inherit; color: inherit; letter-spacing: inherit; }
button { padding: 0; border: 0; background: none; cursor: pointer; }
svg { display: block; flex: none; }
.icon { width: 20px; height: 20px; fill: none; stroke: currentColor; stroke-width: 1.35; stroke-linecap: round; stroke-linejoin: round; }
:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
::selection { background: var(--accent); color: var(--on-accent); }
::placeholder { color: var(--faint); opacity: 1; }
.soft { color: var(--soft); }
.num { font-variant-numeric: tabular-nums; }
.app { display: grid; grid-template-columns: 244px minmax(0, 1fr); height: 100dvh; overflow: hidden; }
.app.plain { grid-template-columns: minmax(0, 1fr); --gutter-left: var(--gutter); }
.side { display: flex; flex-direction: column; gap: 2px; min-height: 0; padding: 18px 12px 14px; background: var(--side); color: var(--side-ink); overflow: auto; }
.brand { padding: 4px 12px 18px; font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); font-size: 20px; line-height: 1.2; }
.nav a { display: flex; align-items: center; gap: 11px; min-height: 40px; padding: 0 12px; border-radius: var(--r); color: var(--side-soft); font-weight: 500; }
.nav a[aria-current] { background: var(--side-on); color: var(--side-ink); }
.letter { display: grid; place-items: center; flex: none; width: 20px; height: 20px; border-radius: 6px; background: color-mix(in oklch, currentColor 16%, transparent); font-size: 11px; font-style: normal; font-weight: 600; line-height: 1; }
.nav .count { margin-left: auto; font-size: 13px; font-variant-numeric: tabular-nums; opacity: .75; }
.side > .nav { flex: 1; }
.main { min-width: 0; min-height: 0; margin: var(--gutter) var(--gutter) var(--gutter) var(--gutter-left); border-radius: var(--r-sheet); background: var(--panel); box-shadow: var(--sheet); overflow: auto; }
.pad { padding: 34px 40px 48px; }
.head { display: flex; align-items: center; flex-wrap: wrap; gap: 12px 16px; }
.head h1 { margin-right: auto; }
.button { display: inline-flex; align-items: center; justify-content: center; gap: 8px; min-height: 40px; padding: 0 17px; border-radius: var(--r); background: var(--accent); color: var(--on-accent); font-weight: 600; white-space: nowrap; user-select: none; transition: background-color .15s, scale .16s var(--out); }
.button:has(> .icon:first-child) { padding-left: 12px; }
.button.quiet { background: var(--fill); color: var(--ink); }
.button.bare { min-width: 40px; padding: 0; background: none; color: var(--soft); }
.button:active { scale: .97; }
.button:disabled { opacity: .45; cursor: default; scale: 1; }
.input { display: flex; align-items: center; gap: 9px; min-height: 40px; padding: 0 12px; border-radius: var(--r); background: var(--field); box-shadow: inset 0 0 0 1px var(--line); color: var(--soft); transition: box-shadow .15s; }
.input input { width: 100%; min-width: 0; border: 0; outline: 0; background: none; color: var(--ink); }
.input :is(select, textarea) { width: 100%; min-width: 0; border: 0; outline: 0; background: none; color: var(--ink); }
.input textarea { min-height: 84px; padding: 9px 0; resize: vertical; }
.input option { background: var(--raised); color: var(--ink); }
.input:focus-within { box-shadow: inset 0 0 0 1px var(--accent), 0 0 0 3px color-mix(in oklch, var(--accent) 24%, transparent); }
.pick { display: inline-flex; padding: 3px; border-radius: calc(var(--r) + 1px); background: var(--fill); }
.pick button { min-height: 34px; padding: 0 14px; border-radius: calc(var(--r) - 2px); color: var(--soft); font-weight: 500; white-space: nowrap; }
.pick [aria-pressed=true] { background: var(--raised); color: var(--ink); box-shadow: var(--small); }
table { width: 100%; border-collapse: collapse; }
th { position: sticky; top: 0; z-index: 1; padding: 0; background: var(--panel); text-align: left; }
th button { min-height: 40px; color: var(--soft); font-size: 13px; font-weight: 500; }
th[aria-sort] button { color: var(--ink); }
th[aria-sort=ascending] button::after { content: "" \2191""; }
th[aria-sort=descending] button::after { content: "" \2193""; }
td { height: var(--row); padding: 0 24px 0 0; border-top: 1px solid var(--line); }
td:first-child, th:first-child { padding-left: 12px; }
td b { font-weight: 600; }
.end { padding-right: 12px; text-align: right; }
.switch { position: relative; flex: none; width: 44px; height: 26px; border-radius: 99px; background: color-mix(in oklch, var(--ink) 26%, transparent); transition: background-color .2s; }
.switch::after { content: """"; position: absolute; inset: 3px auto 3px 3px; width: 20px; border-radius: 99px; background: #fff; box-shadow: 0 1px 3px rgb(0 0 0 / .3); transition: translate .22s var(--out), width .15s; }
.switch[aria-checked=true] { background: var(--accent); }
.switch[aria-checked=true]::after { translate: 18px; }
.switch:active::after { width: 23px; }
.switch[aria-checked=true]:active::after { translate: 15px; }
.mark { display: inline-flex; align-items: center; gap: 7px; white-space: nowrap; }
.mark::before { content: """"; width: 8px; height: 8px; border-radius: 99px; background: var(--tone, var(--faint)); }
dialog { width: min(100% - 32px, 460px); max-height: calc(100dvh - 48px); margin: auto; padding: 26px; border: 0; border-radius: calc(var(--r-card) + 6px); background: var(--raised); color: var(--ink); box-shadow: var(--lift); overflow: auto; transition: opacity .18s, scale .22s var(--out), display .2s allow-discrete, overlay .2s allow-discrete; opacity: 0; scale: .97; }
dialog[open] { opacity: 1; scale: 1; }
@starting-style { dialog[open] { opacity: 0; scale: .97; } }
dialog::backdrop { background: rgb(0 0 0 / .38); }
dialog h2 { margin-bottom: 18px; }
dialog .ends { display: flex; justify-content: flex-end; gap: 8px; margin-top: 8px; }
.field { display: grid; align-content: start; gap: 6px; font-weight: 500; }
form { display: grid; gap: 16px; }
.pair { display: grid; grid-template-columns: 1fr 1fr; gap: 14px; }
.field small { color: var(--soft); font-size: 13px; font-weight: 400; }
.field .wrong { color: var(--bad); }
.menu { position: fixed; inset: auto; margin: 6px 0; padding: 5px; border: 0; border-radius: calc(var(--r) + 4px); background: var(--raised); color: var(--ink); box-shadow: var(--lift); }
.menu button { display: flex; align-items: center; gap: 10px; width: 100%; min-height: 38px; padding: 0 14px 0 10px; border-radius: calc(var(--r) - 1px); text-align: left; }
.menu button:hover { background: var(--fill); }
.empty { display: grid; justify-items: start; gap: 14px; max-width: 26em; padding: 48px 0; color: var(--soft); }
.empty h2 { color: var(--ink); }
.toast { position: fixed; z-index: 9; left: 50%; bottom: 28px; translate: -50% 0; padding: 11px 18px; border-radius: 99px; background: var(--ink); color: var(--panel); font-weight: 500; box-shadow: var(--lift); transition: opacity .2s, translate .28s var(--out); }
.toast[hidden] { display: block; opacity: 0; translate: -50% 12px; pointer-events: none; }
@media (hover: hover) {
  .nav a:not([aria-current]):hover { color: var(--side-ink); background: color-mix(in oklch, var(--side-on) 50%, transparent); }
  .button:not(:disabled):hover { background: color-mix(in oklch, var(--accent), var(--ink) 12%); }
  .button.quiet:not(:disabled):hover, .button.bare:not(:disabled):hover { background: var(--fill-more); color: var(--ink); }
}
@media (max-width: 760px) {
  .app { grid-template: minmax(0, 1fr) auto / minmax(0, 1fr); }
  .side { grid-row: 2; padding: 6px max(8px, env(safe-area-inset-left)) max(6px, env(safe-area-inset-bottom)); }
  .side .brand, .side > .button, .nav .count { display: none; }
  .side > .nav { display: flex; justify-content: space-around; }
  .nav a { flex-direction: column; justify-content: center; gap: 3px; min-height: 50px; padding: 0 3px; font-size: 11.5px; }
  .nav li { flex: 1 1 0; min-width: 0; }
  .nav span { max-width: 100%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .main { margin: 0; border-radius: 0; box-shadow: none; }
  .pad { padding: 22px 18px 32px; }
  .input input { font-size: 16px; }
}
@media (prefers-reduced-motion: reduce) { *, ::before, ::after { animation: none !important; transition-duration: .01ms !important; } }
";
    }
}
