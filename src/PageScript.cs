namespace MinGent
{
    static class PageScript
    {
        public const string Check = @"async function(phone, close){
  const d=document, root=d.documentElement, body=d.body, out={issues:[],over:[]}, W=innerWidth, V=innerHeight;
  if(!body) return out;
  const wait=t=>new Promise(r=>setTimeout(r,t)), go=y=>scrollTo({left:0,top:y,behavior:'instant'}), tall=()=>Math.max(root.scrollHeight,body.scrollHeight);
  let below=0, faded=0; for(const e of body.querySelectorAll('h2,h3,p,li,figure,img,section>div,article')){ const r=e.getBoundingClientRect(); if(r.top<V*1.05||r.width<40) continue; below++; let o=1; for(let p=e;p&&p!==body;p=p.parentElement) o*=+getComputedStyle(p).opacity; if(o<.15) faded++; }
  try{ await Promise.race([d.fonts.ready,wait(3000)]); }catch(e){}
  for(let y=0,n=0;y<tall()&&n<60;y+=V*.7,n++){ go(y); await wait(50); }
  const endless=[];
  const finish=()=>{ let l=[]; try{ l=d.getAnimations(); }catch(e){} for(const a of l){ try{ if(a.timeline&&a.timeline!==d.timeline){ const e=a.effect&&a.effect.target; if(e&&e.getBoundingClientRect().top>V) a.cancel(); continue; } const t=a.effect.getComputedTiming(); if(t.endTime===Infinity){ if(a.effect.target) endless.push(a.effect.target); a.pause(); } else a.finish(); }catch(e){} } };
  await wait(250); finish(); go(0); await wait(120); finish();

  const css=e=>getComputedStyle(e), short=(s,n)=>{ s=(s||'').replace(/\s+/g,' ').trim(); return s.length>n?s.slice(0,n-1)+'\u2026':s; };
  const seen=e=>{ const r=e.getBoundingClientRect(); if(r.width<1||r.height<1) return false; if(e.checkVisibility) return e.checkVisibility({checkOpacity:true,checkVisibilityCSS:true,opacityProperty:true,visibilityProperty:true}); const s=css(e); return s.visibility==='visible'&&s.display!=='none'; };
  const told=e=>{ const T=/0\s*1\s*2\s*3\s*4\s*5\s*6\s*7\s*8\s*9/, t=(e.nodeType===3?e.nodeValue:e.innerText)||''; if(e.nodeType===3||!T.test(t)&&!T.test(e.textContent)) return t; const c=e.cloneNode(true); for(const x of [...c.querySelectorAll('[aria-label]')].reverse()) if(T.test(x.textContent)) x.textContent=x.getAttribute('aria-label'); return T.test(c.textContent)&&c.getAttribute('aria-label')||c.textContent.replace(new RegExp(T.source,'g'),'0'); };
  const name=e=>{ let n=e.tagName.toLowerCase(); if(e.id) n+='#'+e.id; else { const c=(e.getAttribute('class')||'').trim().split(/\s+/).filter(x=>x)[0]; if(c) n+='.'+c; else if(e.parentElement&&e.parentElement!==body){ const p=e.parentElement, pc=(p.getAttribute('class')||'').trim().split(/\s+/)[0]; n=(p.id?'#'+p.id:pc?'.'+pc:p.tagName.toLowerCase())+' > '+n; } } const t=short(e.getAttribute('aria-label')||told(e)||(e.ownerSVGElement?e.textContent:'')||e.value||e.getAttribute('placeholder')||e.getAttribute('alt')||'',32); return n+(t?' ""'+t+'""':''); };
  const box=r=>[Math.round(r.left+scrollX),Math.round(r.top+scrollY),Math.round(r.width),Math.round(r.height)];
  const add=(k,o)=>{ o.k=k; out.issues.push(o); };
  const rgba=s=>{ let m=/rgba?\(([^)]+)\)/.exec(s||''); if(m){ const p=m[1].split(/[ ,\/]+/).filter(x=>x).map(x=>x.endsWith('%')?parseFloat(x)*2.55:parseFloat(x)); if(p.length>3&&/%\s*\)?$/.test(m[1])) p[3]/=255; return [p[0],p[1],p[2],p.length>3?p[3]:1]; } if(!s||s==='transparent') return [0,0,0,0]; cx.clearRect(0,0,1,1); cx.fillStyle='#000'; cx.fillStyle=s; cx.fillRect(0,0,1,1); const q=cx.getImageData(0,0,1,1).data; return [q[0],q[1],q[2],q[3]/255]; };
  const cv=d.createElement('canvas'); cv.width=cv.height=1; const cx=cv.getContext('2d',{willReadFrequently:true});
  const mix=(a,b)=>{ const t=a[3]; return [a[0]*t+b[0]*(1-t),a[1]*t+b[1]*(1-t),a[2]*t+b[2]*(1-t),1]; };
  const lum=c=>{ const f=v=>{ v/=255; return v<=.03928?v/12.92:Math.pow((v+.055)/1.055,2.4); }; return .2126*f(c[0])+.7152*f(c[1])+.0722*f(c[2]); };
  const ratio=(a,b)=>{ const x=lum(a), y=lum(b); return (Math.max(x,y)+.05)/(Math.min(x,y)+.05); };
  const hex=c=>'#'+[0,1,2].map(i=>Math.round(Math.max(0,Math.min(255,c[i]))).toString(16).padStart(2,'0')).join('');
  const okl=c=>{ const f=v=>{ v/=255; return v<=.04045?v/12.92:Math.pow((v+.055)/1.055,2.4); }, r=f(c[0]), g=f(c[1]), b=f(c[2]), l=Math.cbrt(.4122214708*r+.5363325363*g+.0514459929*b), m=Math.cbrt(.2119034982*r+.6806995451*g+.1073969566*b), s=Math.cbrt(.0883024619*r+.2817188376*g+.6299787005*b), A=1.9779984951*l-2.4285922050*m+.4505937099*s, B=.0259040371*l+.7827717662*m-.8086757660*s; return {L:.2104542553*l+.7936177850*m-.0040720468*s,C:Math.hypot(A,B),h:(Math.atan2(B,A)*180/Math.PI+360)%360}; };
  const milky=c=>{ const o=okl(c); return o.L>.85&&o.C>.007&&o.C<.062&&(o.h<115||o.h>345)?'cream':o.L>.9&&o.C>.007&&o.C<.028?'wash':o.L>.15&&o.L<.62&&o.C>.011&&o.h>20&&o.h<110&&o.C<(o.h<35?.1:.12)?'mud':''; };
  const stops=s=>{ const l=[]; const re=/(rgba?|hsla?|oklch|oklab|lab|lch|color)\([^()]*\)|#[0-9a-f]{3,8}\b/gi; let m; while((m=re.exec(s))) l.push(rgba(m[0])); return l; };

  const pen=d.createElement('canvas').getContext('2d'), pens=new Map();
  const ink=(s,own,h)=>{ const face=[s.fontStyle,s.fontWeight,s.fontSize,s.fontFamily].join(' '), key=face+'|'+s.textTransform+'|'+own.slice(0,60); let m=pens.get(key); if(!m){ pen.font=face; const q=pen.measureText(s.textTransform==='uppercase'?own.toUpperCase():own); m={A:q.fontBoundingBoxAscent,D:q.fontBoundingBoxDescent,a:q.actualBoundingBoxAscent,d:q.actualBoundingBoxDescent}; pens.set(key,m); } const k=h/((m.A+m.D)||h); return k>.8&&k<1.25?[(m.A-m.a)*k,(m.D-m.d)*k]:[0,0]; };
  const frame=e=>{ let l=-1e9, t=-1e9, r=1e9, b=1e9, held=css(e).position; if(held==='fixed') return [l,t,r,b]; for(let p=e;p&&p!==body;p=p.parentElement){ const s=css(p); if(p!==e&&(held!=='absolute'||s.position!=='static')){ if(s.position==='fixed'||s.position==='absolute') held=s.position; else if(s.position!=='static') held=''; } else if(p!==e) continue; if(/auto|scroll|hidden|clip/.test(s.overflowX+s.overflowY)){ const c=p.getBoundingClientRect(); if(s.overflowX!=='visible'){ l=Math.max(l,c.left); r=Math.min(r,c.right); } if(s.overflowY!=='visible'){ t=Math.max(t,c.top); b=Math.min(b,c.bottom); } } if(s.position==='fixed') break; } return [l+scrollX,t+scrollY,r+scrollX,b+scrollY]; };
  const texts=[], all=body.getElementsByTagName('*'), most=Math.min(all.length,6000);
  for(let i=0;i<most;i++){
    const e=all[i]; if(/^(SCRIPT|STYLE|NOSCRIPT|TEMPLATE|OPTION|TITLE)$/.test(e.tagName)||e.closest('svg')) continue;
    let own=''; for(const n of e.childNodes) if(n.nodeType===3) own+=n.nodeValue;
    if(!/[\p{L}\p{N}]/u.test(own)||!seen(e)) continue;
    const g=d.createRange(), rs=[]; for(const n of e.childNodes) if(n.nodeType===3&&n.nodeValue.trim()){ g.selectNodeContents(n); for(const r of g.getClientRects()) if(r.width>1&&r.height>1) rs.push(r); }
    if(!rs.length) continue;
    const s=css(e), f=frame(e), l=rs.map(r=>{ const k=ink(s,own.trim(),r.height); return {left:r.left+scrollX,top:r.top+scrollY+k[0],right:r.right+scrollX,bottom:r.bottom+scrollY-k[1],width:r.width,height:Math.max(1,r.height-k[0]-k[1])}; }), inside=l.filter(r=>Math.min(r.right,f[2])-Math.max(r.left,f[0])>2&&Math.min(r.bottom,f[3])-Math.max(r.top,f[1])>Math.min(3,r.height*.3)); if(!inside.length) continue; texts.push({e,s,own:own.trim(),rs:inside,vs:inside.map(r=>{ const l=Math.max(r.left,f[0]), t=Math.max(r.top,f[1]), x=Math.min(r.right,f[2]), y=Math.min(r.bottom,f[3]); return {left:l,top:t,right:x,bottom:y,width:x-l,height:y-t}; }),size:parseFloat(s.fontSize),bold:+s.fontWeight>=700});
  }
  const behind=(e,x,y)=>{
    const l=d.elementsFromPoint(x,y), at=l.indexOf(e); let layers=[], pic=false;
    const list=at>=0?l.slice(at):[]; if(!list.length) for(let p=e;p;p=p.parentElement) list.push(p);
    for(const q of list){
      if(q!==e&&/^(IMG|VIDEO|CANVAS|PICTURE|IFRAME|SVG)$/i.test(q.tagName)){ pic=true; break; }
      const s=css(q), c=rgba(s.backgroundColor), im=s.backgroundImage;
      if(im&&im!=='none'&&s.webkitBackgroundClip!=='text'&&s.backgroundClip!=='text'){ pic=true; break; }
      if(c[3]>0){ layers.push([c]); if(c[3]>=.99) return {layers,pic}; }
    }
    return {layers,pic};
  };
  const grounds=layers=>{ let r=[[255,255,255,1]]; for(let i=layers.length-1;i>=0;i--){ const n=[]; for(const a of layers[i]) for(const b of r.slice(0,4)) n.push(mix(a,b)); r=n.slice(0,8); } return r; };
  const bad=new Map(), marks=[];
  const control='a[href],button,input:not([type=hidden]),select,textarea,summary,[role=button],[role=link],[role=tab],[role=menuitem],[role=checkbox],[role=radio],[role=switch],[onclick]';
  const controls=[...d.querySelectorAll(control)].filter(e=>seen(e)&&!e.closest('[inert]')).slice(0,400);
  texts.sort((a,b)=>a.rs[0].top-b.rs[0].top);
  let at=-1; const total=tall();
  for(const t of texts){
    const r=t.vs[0], cy=r.top+r.height/2, px=Math.max(1,Math.min(W-2,r.left+Math.min(r.width/2,40)));
    if(at<0||cy<at+20||cy>at+V-20){ at=Math.max(0,Math.min(total-V,cy-V*.35)); go(at); at=scrollY; }
    const y=cy-at; if(y<0||y>=V||r.left>W||r.right<0) continue;
    if(t.e.closest('[aria-hidden=true]')&&t.own.length<3) continue;
    if(t.e.closest('button:disabled,input:disabled,[aria-disabled=true]')) continue;
    const top=d.elementFromPoint(px,y);
    if(top&&top!==t.e&&!t.e.contains(top)&&!top.contains(t.e)){
      const s=css(top), solid=rgba(s.backgroundColor)[3]>.6||/^(IMG|VIDEO|CANVAS)$/.test(top.tagName);
      if(solid&&s.position!=='sticky'&&!stuck(top)) add('hidden',{who:name(t.e),by:name(top),r:box({left:r.left-scrollX,top:r.top-scrollY,width:r.width,height:r.height})});
    }
    const clip=t.s.webkitBackgroundClip==='text'||t.s.backgroundClip==='text';
    if(clip) continue;
    const big=t.size>=24||(t.size>=18.66&&t.bold), need=big?3:4.5, b=behind(t.e,px,y);
    let fg=rgba(t.s.webkitTextFillColor&&t.s.webkitTextFillColor!==t.s.color?t.s.webkitTextFillColor:t.s.color); let o=1; for(let p=t.e;p;p=p.parentElement) o*=+css(p).opacity; fg=[fg[0],fg[1],fg[2],fg[3]*o];
    if(b.pic){ if(t.s.textShadow==='none') out.over.push({who:name(t.e),c:fg.slice(0,3),need,r:[Math.round(r.left),Math.round(r.top),Math.round(r.width),Math.round(r.height)]}); continue; }
    let worst=99, bg=null; for(const q of grounds(b.layers)){ const c=ratio(mix(fg,q),q); if(c<worst){ worst=c; bg=q; } }
    if(worst<need-.05){ const key=hex(mix(fg,bg))+hex(bg)+need; if(!bad.has(key)) bad.set(key,{ratio:+worst.toFixed(1),need,fg:hex(mix(fg,bg)),bg:hex(bg),n:0,who:name(t.e),r:[Math.round(r.left),Math.round(r.top),Math.round(r.width),Math.round(r.height)]}); bad.get(key).n++; }
  }
  function stuck(e){ for(let p=e;p&&p!==body;p=p.parentElement){ const z=css(p).position; if(z==='fixed'||z==='sticky') return true; } return false; }
  for(const v of [...bad.values()].sort((a,b)=>a.ratio/a.need-b.ratio/b.need)) add('contrast',v);

  go(0);
  if(root.scrollWidth>W+1||body.scrollWidth>W+1&&css(root).overflowX!=='hidden'&&css(body).overflowX!=='hidden'){
    const wide=[]; for(let i=0;i<most;i++){ const e=all[i], r=e.getBoundingClientRect(); if(r.right<=W+1||r.width<1||!seen(e)) continue; let held=false; for(let p=e.parentElement;p&&p!==body;p=p.parentElement){ if(/auto|scroll|hidden|clip/.test(css(p).overflowX)){ held=true; break; } } if(!held) wide.push([r.right,e,r]); }
    const outer=wide.filter(x=>!wide.some(y=>y!==x&&y[1].contains(x[1])&&y[0]>=x[0]-1)).sort((a,b)=>b[0]-a[0]).slice(0,3);
    add('wide',{by:Math.round(Math.max(root.scrollWidth,body.scrollWidth)-W),who:outer.map(x=>name(x[1])+' reaches '+Math.round(x[0])),r:outer.length?box(outer[0][2]):null});
  }
  const gone0=new Set();
  for(const t of texts){
    let l=1e9,tp=1e9,r=-1e9,b=-1e9; for(const q of t.rs){ l=Math.min(l,q.left); tp=Math.min(tp,q.top); r=Math.max(r,q.right); b=Math.max(b,q.bottom); }
    if(t.s.textOverflow==='ellipsis'||t.s.webkitLineClamp!=='none') continue;
    for(let p=t.e;p&&p!==body;p=p.parentElement){
      const s=css(p); if(/auto|scroll/.test(s.overflowX+s.overflowY)||s.webkitLineClamp!=='none'||s.textOverflow==='ellipsis') break;
      if(!/hidden|clip/.test(s.overflowX+s.overflowY)) continue;
      const c=p.getBoundingClientRect(), cl=c.left+scrollX, ct=c.top+scrollY; if(c.width<3||c.height<3) break;
      const lost=Math.max(s.overflowX==='visible'?0:Math.max(r-(cl+c.width),cl-l),s.overflowY==='visible'?0:Math.max(b-(ct+c.height),ct-tp));
      if(lost>4&&p.getAttribute('aria-hidden')!=='true'&&!t.e.closest('[aria-hidden=true]')&&r>cl&&l<cl+c.width&&b>ct&&tp<ct+c.height){ gone0.add(t); add('cut',{who:name(t.e),by:Math.round(lost),r:[Math.round(l),Math.round(tp),Math.round(r-l),Math.round(b-tp)]}); }
      break;
    }
  }
  const lines=texts.filter(t=>!gone0.has(t)&&!t.e.closest('[aria-hidden=true]')).slice(0,900); let clash=0; const laid=new Set(), whole=e=>e.closest('[data-shape]')||e;
  for(let i=0;i<lines.length&&clash<4;i++) for(let j=i+1;j<lines.length&&clash<4;j++){
    const a=lines[i], b=lines[j]; if(b.rs[0].top>a.rs[a.rs.length-1].bottom+2) { if(b.rs[0].top>a.rs[a.rs.length-1].bottom+400) break; continue; }
    if(a.e.contains(b.e)||b.e.contains(a.e)||stuck(a.e)||stuck(b.e)) continue;
    let hit=0, r0=null; for(const p of a.vs) for(const q of b.vs){ const x=Math.min(p.right,q.right)-Math.max(p.left,q.left), y=Math.min(p.bottom,q.bottom)-Math.max(p.top,q.top); if(x>4&&y>Math.min(p.height,q.height)*.45){ hit+=x*y; r0=r0||p; } }
    if(hit>60){ const A=whole(a.e), B=whole(b.e), pair=name(A)+' '+name(B); if(A===B||A.contains(B)||B.contains(A)||laid.has(pair)) continue; laid.add(pair); clash++; add('clash',{who:name(A),by:name(B),r:[Math.round(r0.left),Math.round(r0.top),Math.round(r0.width),Math.round(r0.height)]}); }
  }

  const rowsOf=t=>{ const m=new Map(); for(const r of t.rs){ const k=[...m.keys()].find(y=>Math.abs(y-r.top)<r.height*.5); const q=m.get(k); if(q){ q.l=Math.min(q.l,r.left); q.r=Math.max(q.r,r.right); } else m.set(r.top,{l:r.left,r:r.right}); } return [...m.entries()].sort((a,b)=>a[0]-b[0]).map(x=>x[1]); };
  const lone=[]; for(const t of texts){ if(!/^H[1-3]$/.test(t.e.tagName)||t.e.children.length||t.own.split(/\s+/).length<4) continue; const w=rowsOf(t); if(w.length<2) continue; const last=w[w.length-1], widest=Math.max(...w.map(x=>x.r-x.l)), word=t.own.split(/\s+/).pop().length*t.size*.62; if(last.r-last.l<widest*.34&&last.r-last.l<word*1.25) lone.push(t); }
  if(lone.length) add('alone',{n:lone.length,who:lone.slice(0,3).map(t=>name(t.e)),rs:lone.slice(0,4).map(t=>{ const r=t.rs[t.rs.length-1]; return [Math.round(r.left),Math.round(r.top),Math.round(r.width),Math.round(r.height)]; })});
  const bent=[]; for(const e of controls){ if(!(e.tagName==='BUTTON'||/\b(btn|button|cta)\b/i.test(e.getAttribute('class')||''))||e.children.length>2) continue; const t=texts.find(q=>q.e===e||e.contains(q.e)); if(t&&t.own.length<40&&rowsOf(t).length>1) bent.push(e); }
  if(bent.length) add('bent',{n:bent.length,who:bent.slice(0,3).map(name),rs:bent.slice(0,4).map(e=>box(e.getBoundingClientRect()))});
  const tight=[]; for(const h of d.querySelectorAll('h2,h3')){ if(!seen(h)||h.closest('nav,header,summary,dialog')) continue; const r=h.getBoundingClientRect(), top=r.top+scrollY, low=r.bottom+scrollY; let up=1e9, dn=1e9, own=null, prev=null; for(const t of texts){ if(h.contains(t.e)||t.e.contains(h)) continue; const a=t.rs[0], b=t.rs[t.rs.length-1]; if(Math.min(b.right,r.right)-Math.max(a.left,r.left)<8) continue; if(b.bottom<=top+2){ if(top-b.bottom<up){ up=top-b.bottom; prev=t.e; } } else if(a.top>=low-2&&a.top-low<dn){ dn=a.top-low; own=t; } } let edge=false; for(let p=h;prev&&p&&!p.contains(prev);p=p.parentElement){ const s=css(p); if(rgba(s.backgroundColor)[3]>.03||parseFloat(s.borderTopWidth)>0||s.boxShadow!=='none') edge=true; } if(own&&!/^H[1-3]$/.test(own.e.tagName)&&prev&&!edge&&up<48&&dn>8&&dn<120&&up<dn*.85&&parseFloat(css(h).fontSize)>=own.size) tight.push({h,up:Math.round(up),dn:Math.round(dn)}); }
  if(tight.length) add('tight',{n:tight.length,who:tight.slice(0,3).map(x=>name(x.h)+' ('+x.up+' px above, '+x.dn+' px below)'),rs:tight.slice(0,4).map(x=>box(x.h.getBoundingClientRect()))});
  const round=[]; for(let i=0;i<most&&round.length<20;i++){ const e=all[i], p=e.parentElement; if(!p||p===body||!seen(e)) continue; const s=css(e), r=parseFloat(s.borderTopLeftRadius)||0; if(r<5) continue; const q=css(p), R=parseFloat(q.borderTopLeftRadius)||0; if(R<5||R>60) continue; const a=e.getBoundingClientRect(), b=p.getBoundingClientRect(); if(r>=Math.min(a.width,a.height)/2-1||a.width<30) continue; const x=a.left-b.left, y=a.top-b.top, x2=b.right-a.right, y2=b.bottom-a.bottom, gap=[[x,y],[x2,y],[x,y2],[x2,y2]].find(g=>g[0]>1&&g[1]>1&&Math.abs(g[0]-g[1])<4&&g[0]<R*.95); if(!gap) continue; if(!(rgba(s.backgroundColor)[3]>.03||s.backgroundImage!=='none'||parseFloat(s.borderTopWidth)>0||/^(IMG|VIDEO|CANVAS)$/.test(e.tagName))) continue; const want=Math.max(R-gap[0],R/2); if(r>want+2.5) round.push({e,r:Math.round(r),R:Math.round(R),g:Math.round(gap[0]),w:Math.round(want)}); }
  if(round.length) add('corner',{n:round.length,who:round.slice(0,2).map(x=>name(x.e)+' ('+x.r+' px inside a '+x.R+' px corner with '+x.g+' px of room: use '+x.w+')'),r:box(round[0].e.getBoundingClientRect())});
  const steps=new Map(); for(const t of texts) if(t.own.length>1&&!t.e.closest('h1')){ const k=Math.round(t.size*2)/2; steps.set(k,(steps.get(k)||0)+1); } if(steps.size>7) add('sizes',{n:steps.size,who:[...steps.keys()].sort((a,b)=>a-b).join(', ')});
  if(!phone) for(const c of body.querySelectorAll('aside,nav,[role=navigation]')){ const b=c.getBoundingClientRect(); if(!seen(c)||b.width>440||b.height<220) continue; const l=[]; for(const e of c.querySelectorAll('a,button,span,p,h2,h3,h4,svg,img,li')){ if(!seen(e)||e.querySelector('a,button,span,p,svg,img')) continue; const g=texts.find(t=>t.e===e), x=g?g.rs[0].left-scrollX:/^(svg|IMG)$/i.test(e.tagName)?e.getBoundingClientRect().left:null; if(x!=null&&x<b.left+b.width*.5) l.push(x); } const lines=[]; for(const x of l.sort((a,b)=>a-b)) if(!lines.length||x-lines[lines.length-1]>2.5) lines.push(x); if(l.length>5&&lines.length>4){ add('edges',{n:lines.length,who:name(c),r:box(b)}); break; } }
  for(const v of body.querySelectorAll('svg')){ if(clash>3||!seen(v)||v.getBoundingClientRect().width<140) continue; const l=[...v.querySelectorAll('text')].filter(t=>(t.textContent||'').trim()&&seen(t)).map(t=>({t,r:t.getBoundingClientRect()})).filter(x=>x.r.width>2).slice(0,160);
    for(let i=0;i<l.length&&clash<4;i++) for(let j=i+1;j<l.length&&clash<4;j++){ const p=l[i].r, q=l[j].r, x=Math.min(p.right,q.right)-Math.max(p.left,q.left), y=Math.min(p.bottom,q.bottom)-Math.max(p.top,q.top); if(x>3&&y>Math.min(p.height,q.height)*.28){ clash++; add('clash',{who:'the label ""'+short(l[i].t.textContent,24)+'""',by:'the label ""'+short(l[j].t.textContent,24)+'""',r:box(p)}); } } }
  if(!phone){ const leftOf=q=>{ let x=1e9; for(const t of texts) if(q.contains(t.e)&&t.s.textAlign!=='center') x=Math.min(x,t.rs[0].left); for(const i of q.querySelectorAll('img,svg')) if(seen(i)) x=Math.min(x,i.getBoundingClientRect().left+scrollX); return x===1e9?null:Math.round(x); };
    const bar=[...body.querySelectorAll('header,nav,[role=banner]')].find(e=>{ const r=e.getBoundingClientRect(); return seen(e)&&r.width>W*.6&&r.height<200&&r.top+scrollY<140; }), foot=[...body.querySelectorAll('footer,[role=contentinfo]')].filter(seen).pop();
    const at=new Map(); for(const t of texts){ if(t.e.tagName!=='H2'||t.s.textAlign==='center'||(foot&&foot.contains(t.e))) continue; const x=Math.round(t.rs[0].left), k=[...at.keys()].find(v=>Math.abs(v-x)<4), key=k===undefined?x:k; at.set(key,(at.get(key)||0)+1); }
    const most1=[...at.entries()].sort((a,b)=>b[1]-a[1])[0], T=bar?leftOf(bar):null, F=foot?leftOf(foot):null;
    if(most1&&most1[1]>1&&F!=null&&Math.abs(F-most1[0])>10&&(T==null||Math.abs(F-T)>10)) add('lines',{who:(T==null?'':'the menu at '+T+' px, ')+'the sections at '+most1[0]+' px, the foot of the page at '+F+' px',r:box(foot.getBoundingClientRect())}); }

  const least=phone?44:20, small=[], covered=[];
  for(const e of controls){
    const s=css(e); let r=e.getBoundingClientRect(), lab=null;
    if(/^(INPUT|SELECT|TEXTAREA)$/.test(e.tagName)){ lab=e.closest('label')||(e.id&&d.querySelector('label[for=""'+CSS.escape(e.id)+'""]')); if(lab){ const q=lab.getBoundingClientRect(); r={left:Math.min(r.left,q.left),top:Math.min(r.top,q.top),width:Math.max(r.right,q.right)-Math.min(r.left,q.left),height:Math.max(r.bottom,q.bottom)-Math.min(r.top,q.top)}; } }
    const inline=e.tagName==='A'&&s.display==='inline'&&e.parentElement&&(e.parentElement.innerText||'').trim().length>(e.innerText||'').trim().length+3;
    let w=r.width, h=r.height; if(e.tagName==='A'&&s.display==='inline'){ for(const c of e.children){ const q=c.getBoundingClientRect(); w=Math.max(w,q.width); h=Math.max(h,q.height); } }
    const before=getComputedStyle(e,'::before'), after=getComputedStyle(e,'::after');
    for(const z of [before,after]) if(z.content!=='none'&&z.position==='absolute'&&/^-/.test(z.top+z.left)){ h=Math.max(h,parseFloat(z.height)||0); w=Math.max(w,parseFloat(z.width)||0); }
    if(!inline&&!e.disabled&&Math.min(w,h)<least-.6&&w>0) small.push({e,w:Math.round(w),h:Math.round(h),r:box(r)});
  }
  if(small.length){ small.sort((a,b)=>Math.min(a.w,a.h)-Math.min(b.w,b.h)); add('small',{least,n:small.length,who:small.slice(0,5).map(x=>name(x.e)+' '+x.w+' \u00d7 '+x.h),r:small[0].r,rs:small.slice(0,12).map(x=>x.r)}); }
  for(const e of controls){
    if(e.disabled||(/^(checkbox|radio|file)$/.test(e.type||'')&&(+css(e).opacity<.1||e.offsetWidth<3))) continue;
    e.scrollIntoView({block:'center',inline:'nearest',behavior:'instant'}); const r=e.getBoundingClientRect(); if(r.bottom<0||r.top>V||r.right<0||r.left>W) continue;
    let miss=0, by=null, mid=false; const pts=[[.5,.5],[.15,.25],[.85,.25],[.15,.75],[.85,.75]]; let tried=0;
    const line=css(e).display==='inline'?e.getClientRects()[0]:r;
    pts.forEach(([u,v],i)=>{ const x=line.left+line.width*u, y=line.top+line.height*v; if(x<0||y<0||x>=W||y>=V) return; tried++; const h=d.elementFromPoint(x,y); if(!h||h===e||e.contains(h)) return; const lb=h.closest&&h.closest('label'); if(lb&&lb.control===e) return; const rad=i>0&&h.contains(e); if(rad) return; miss++; by=by||h; if(i===0) mid=true; });
    if(tried&&(mid||miss>1)) covered.push({who:name(e),by:by?(by.contains(e)?'its own parent '+name(by)+' (pointer-events?)':name(by)):'nothing',part:!mid,r:box(r)});
  }
  for(const c of covered.slice(0,5)) add('covered',c);

  go(0);
  const tried=new Set(), blind=[]; let n=0;
  for(const e of controls){
    const key=e.tagName+(e.getAttribute('class')||''); if(tried.has(key)||e.disabled||n>=24||/^(checkbox|radio|file|range|color)$/.test(e.type||'')) continue; tried.add(key); n++;
    const look=()=>{ const f=x=>{ const s=css(x); return [s.outlineStyle==='none'||parseFloat(s.outlineWidth)===0?'':s.outlineStyle+s.outlineWidth+s.outlineColor,s.boxShadow,s.borderColor,s.borderWidth,s.backgroundColor,s.backgroundImage,s.textDecorationLine,s.color,s.transform].join('|'); }; return f(e)+(e.parentElement?f(e.parentElement):'')+(e.firstElementChild?f(e.firstElementChild):'')+(e.parentElement?[...e.parentElement.children].slice(0,10).map(f).join():''); };
    try{ if(d.activeElement&&d.activeElement!==body) d.activeElement.blur(); const a=look(); e.focus({preventScroll:true,focusVisible:true}); if(d.activeElement!==e) continue; finish(); const b=look(); if(a===b) blind.push(name(e)); e.blur(); }catch(x){}
  }
  if(blind.length) add('focus',{n:blind.length,who:blind.slice(0,4)});

  const gone1=[], sheets=[...d.querySelectorAll('link[rel~=stylesheet][href]')].filter(l=>!l.sheet&&!l.disabled&&(!l.media||matchMedia(l.media).matches)).map(l=>l.getAttribute('href')); if(sheets.length) add('css',{n:sheets.length,who:sheets.slice(0,3).map(s=>short(s,70))});
  const shots=new Map(); for(const i of d.images){ const r=i.getBoundingClientRect(); if(!i.currentSrc||r.width<200||r.height<150||!seen(i)||i.closest('[aria-hidden=true]')) continue; const l=shots.get(i.currentSrc)||[]; if(l.every(q=>Math.min(q.right,r.right)-Math.max(q.left,r.left)<40||Math.min(q.bottom,r.bottom)-Math.max(q.top,r.top)<40)) l.push(r); shots.set(i.currentSrc,l); }
  for(const [src,l] of shots) if(l.length>1) add('again',{who:short(decodeURIComponent(src.split(/[?#]/)[0].split('/').pop()),60),r:box(l[1])});
  for(const i of d.images){ if((!i.currentSrc&&!i.src)||(i.complete&&!i.naturalWidth)) gone1.push({s:short(i.getAttribute('src')||'(no address)',60),r:box(i.getBoundingClientRect())}); else if(seen(i)&&i.naturalWidth){ const r=i.getBoundingClientRect(), f=css(i).objectFit, a=i.naturalWidth/i.naturalHeight, b=r.width/r.height; if(f==='fill'&&Math.abs(a/b-1)>.06&&!/\.svg/i.test(i.src)) add('image',{who:name(i),why:'is stretched ('+Math.round(r.width)+' \u00d7 '+Math.round(r.height)+' from '+i.naturalWidth+' \u00d7 '+i.naturalHeight+')',r:box(r)}); } if(!i.hasAttribute('alt')) add('alt',{who:name(i)+' '+short(i.getAttribute('src'),40)}); }
  if(gone1.length) add('broken',{n:gone1.length,who:gone1.slice(0,4).map(x=>x.s),rs:gone1.slice(0,8).map(x=>x.r)});
  if(location.protocol==='file:'&&[...gone1.map(x=>x.s),...sheets].some(s=>s[0]==='/')) out.rooted=true;
  const lost=[], empty=[]; for(const a of d.querySelectorAll('a[href]')){ const h=a.getAttribute('href').trim(); if(h==='#'||h===''||/^javascript:/i.test(h)) empty.push(name(a)); else if(h[0]==='#'&&h!=='#top'){ let id=h.slice(1); try{ id=decodeURIComponent(id); }catch(e){} if(!d.getElementById(id)&&!d.getElementsByName(id).length) lost.push(name(a)+' to '+h); } }
  if(lost.length) add('anchor',{n:lost.length,who:lost.slice(0,4)}); if(empty.length) add('nolink',{n:empty.length,who:empty.slice(0,4)});
  const nolabel=controls.filter(e=>/^(INPUT|SELECT|TEXTAREA)$/.test(e.tagName)&&!/^(submit|button|reset|image)$/.test(e.type||'')&&!(e.labels&&e.labels.length)&&!e.getAttribute('aria-label')&&!e.getAttribute('aria-labelledby')&&!e.title); if(nolabel.length) add('label',{n:nolabel.length,who:nolabel.slice(0,4).map(name)});
  const mute=controls.filter(e=>/^(A|BUTTON)$/.test(e.tagName)&&!(e.innerText||'').trim()&&!e.getAttribute('aria-label')&&!e.getAttribute('aria-labelledby')&&!e.title&&!e.querySelector('img[alt]:not([alt=""""]),svg title,[aria-label]')); if(mute.length) add('mute',{n:mute.length,who:mute.slice(0,4).map(name)});
  if(phone){ const tiny=controls.filter(e=>/^(INPUT|SELECT|TEXTAREA)$/.test(e.tagName)&&!/^(checkbox|radio|range|color|file|submit|button)$/.test(e.type||'')&&parseFloat(css(e).fontSize)<16); if(tiny.length) add('zoom',{n:tiny.length,who:tiny.slice(0,3).map(name)}); }
  const drawn=[...body.querySelectorAll('svg text')].filter(e=>seen(e)&&(e.textContent||'').trim().length>1).map(e=>{ const m=e.getScreenCTM(); return {e,own:e.textContent.trim(),size:Math.round(parseFloat(css(e).fontSize)*(m?Math.hypot(m.b,m.d):1)*10)/10}; }).filter(t=>t.size<10);
  const little=texts.filter(t=>t.size<12&&t.own.length>2).concat(drawn); if(little.length) add('tiny',{n:little.length,size:Math.min(...little.map(t=>t.size)),who:little.slice(0,3).map(t=>name(t.e))});
  const long=texts.filter(t=>t.rs.length>=3&&/^(P|LI|DD|BLOCKQUOTE|DIV|TD)$/.test(t.e.tagName)&&(t.e.innerText||'').length/new Set(t.rs.map(r=>Math.round(r.top))).size>92); if(long.length) add('long',{n:long.length,chars:Math.round(Math.max(...long.map(t=>(t.e.innerText||'').length/new Set(t.rs.map(r=>Math.round(r.top))).size))),who:long.slice(0,2).map(t=>name(t.e))});
  const hs=[...d.querySelectorAll('h1,h2,h3,h4,h5,h6')].filter(seen), h1=hs.filter(h=>h.tagName==='H1').length; if(h1!==1) add('h1',{n:h1}); let last=0; for(const h of hs){ const l=+h.tagName[1]; if(last&&l>last+1){ add('skip',{who:name(h),from:last,to:l}); break; } last=l; }
  const app=!!d.querySelector('.app>.main')||controls.filter(e=>/^(INPUT|SELECT|TEXTAREA|BUTTON)$/.test(e.tagName)&&!e.closest('header,nav,footer')).length>9&&(body.innerText||'').length<3000; const lack=[]; if(!root.lang) lack.push('lang on <html>'); if(!d.title.trim()) lack.push('a <title>'); if(!d.querySelector('meta[name=viewport]')) lack.push('the viewport meta tag (phones show the page shrunk without it)'); if(!app&&!d.querySelector('meta[name=description]')) lack.push('a description'); if(!d.querySelector('link[rel~=icon]')) lack.push('a favicon'); if(lack.length) add('lack',{who:lack});

  const fams=new Map(); for(const t of texts){ const f=t.s.fontFamily.split(',')[0].replace(/[""']/g,'').trim(); fams.set(f,(fams.get(f)||0)+t.own.length); }
  const generic=/^(serif|sans-serif|monospace|cursive|fantasy|system-ui|ui-.*|-apple-system|BlinkMacSystemFont|Segoe UI.*|Arial|Helvetica.*|Times.*|Georgia|Verdana|Tahoma|Courier.*|Consolas|Cambria|Calibri|Trebuchet MS|Impact|inherit)$/i, gone=[];
  const m=d.createElement('canvas').getContext('2d'), sample='mmmwwwiiillll0123456789 Rag&'; const width=f=>{ m.font='72px '+f; return m.measureText(sample).width; };
  for(const f of fams.keys()) if(!generic.test(f)&&(fams.get(f)>.25*[...fams.values()].reduce((a,b)=>a+b,0)||[...d.fonts].some(x=>x.family.replace(/[""']/g,'')===f&&x.status==='error')||[...d.querySelectorAll('link[href*=font]')].some(l=>decodeURIComponent(l.href).replace(/\+/g,' ').includes(f)))&&width('""'+f+'"",monospace')===width('monospace')&&width('""'+f+'"",serif')===width('serif')) gone.push(f);
  if(gone.length) add('font',{who:gone}); out.fonts=[...fams.entries()].sort((a,b)=>b[1]-a[1]).slice(0,4).map(x=>x[0]);
  if(endless.length) out.moving=[...new Set(endless.filter(e=>e.isConnected&&seen(e)))].slice(0,4).map(name);

  const rules=[]; let lifts=0; const walk=(list,media)=>{ for(const r of list){ if(r.cssRules&&r.type!==7){ if(r.type===1) rules.push([r,media]); walk(r.cssRules,media+' '+(r.conditionText||(r.media&&r.media.mediaText)||'')); } else rules.push([r,media]); } }; for(const s of d.styleSheets){ try{ walk(s.cssRules,''); }catch(e){} }
  const craft=[]; let every=0, zero='', sticky=0, tallv='', slowin=0, moves=0;
  for(const [r,media] of rules){ if(r.type===7){ for(const k of r.cssRules) if(/^(0%|from)$/.test(k.keyText)&&(/scale\(0(\.0+)?\)/.test(k.style.transform)||/^0(\.0+)?$/.test(k.style.scale))) zero=r.name; continue; } if(!r.style||!r.selectorText) continue; const st=r.style, sel=r.selectorText;
    { const said=/reduce\)/.test(media)?'':r.cssText, go=/[{;]\s*transition(-property)?:\s*([^;]+)/.exec(said), an=/[{;]\s*animation(-name)?:\s*(?!none)/.test(said); if(an||go&&/\ball\b|transform|translate|scale|rotate|height|width|flex|clip|inset|\btop|\bleft|grid|opacity|--/.test(go[2])&&!/^none/.test(go[2])) moves++; } if(/\ball\b/.test(st.transitionProperty)&&parseFloat(st.transitionDuration)>0) every++; if(/(^|,\s*)ease-in(,|$)/.test(st.transitionTimingFunction)) slowin++;
    if(/:hover/.test(sel)){ if(!/hover/.test(media)&&(st.transform||st.translate||st.scale||st.backgroundColor||st.boxShadow||st.color)) sticky++; if(/translateY\(-|translate3d\(0(px)?, ?-/.test(st.transform)||/^0(px)? -/.test(st.translate)) lifts++; }
    if(/(^|[^\d.])100vh/.test(st.height+' '+st.minHeight)) tallv=sel; }
  if(every) craft.push('transition: all in '+every+' rules: name what moves (opacity, translate, scale), so nothing else animates by accident'); if(zero) craft.push('@keyframes '+zero+' grows from scale 0: start at .95 with opacity 0'); if(slowin) craft.push('ease-in makes a movement feel late: ease-out for what comes and goes, ease-in-out for what travels'); if(phone&&sticky>1) craft.push('hover styles outside @media (hover: hover) stay stuck after a tap'); if(phone&&tallv) craft.push('100vh on '+short(tallv,40)+' is taller than a phone screen: use 100svh or 100dvh');
  if(!phone){ const straight=texts.filter(t=>/\p{L}'\p{L}|(^|\s)""\S/u.test(t.own)&&!t.e.closest('pre,code,kbd,samp,textarea')); if(straight.length) craft.push('straight quotes in the text ('+straight[0].own.trim().slice(0,40)+'): write them curly, \u2019 and \u201c \u201d'); }
  out.craft=craft;
  if(!phone&&texts.length>8){ const code=[...d.scripts].map(s=>s.src?'.animate(':s.textContent).join('\n'), scripted=(code.match(/\.animate\(|startViewTransition/g)||[]).length, hands=d.querySelectorAll('button,[role=button],input,select,textarea,summary').length, least=hands>9?5:hands>3?3:2, all=moves+scripted*2+(/requestAnimationFrame/.test(code)?1:0); if(all<least) add('still',{n:all,hands}); }

  const looks=[], H=[...hs];
  const grad=texts.filter(t=>(t.s.webkitBackgroundClip==='text'||t.s.backgroundClip==='text')&&/gradient/.test(t.s.backgroundImage)); if(grad.length) looks.push('gradient text ('+name(grad[0].e)+')');
  const spaced=texts.filter(t=>t.size<=15&&t.s.textTransform==='uppercase'&&parseFloat(t.s.letterSpacing)>.4&&t.own.length<48&&H.some(h=>{ const r=h.getBoundingClientRect(), q=t.rs[t.rs.length-1]; const gap=r.top+scrollY-q.bottom; return gap>-4&&gap<48&&Math.abs(r.left-q.left)<260; })); if(spaced.length>1) looks.push('small spaced-out capitals above '+spaced.length+' headings ('+short(spaced[0].own,24)+', '+short(spaced[1].own,24)+')');
  const emo=texts.filter(t=>/^(\p{Extended_Pictographic}|\uFE0F|\u200D|\s)+$/u.test(t.own)); const emo2=[...body.querySelectorAll('span,div,i,p')].filter(e=>e.children.length===0&&/^(\p{Extended_Pictographic}|\uFE0F|\u200D|\s)+$/u.test(e.textContent)&&e.textContent.trim()&&seen(e)); if(emo2.length>1||emo.length>1) looks.push('emoji used as icons ('+[...new Set(emo2.map(e=>e.textContent.trim()))].slice(0,4).join(' ')+')');
  let trios=0, tn=''; for(const g of body.querySelectorAll('div,ul,section')){ const k=[...g.children].filter(seen); if(k.length!==3) continue; const s=css(g); if(!/grid|flex/.test(s.display)) continue; const r=k.map(e=>e.getBoundingClientRect()); if(Math.abs(r[0].top-r[2].top)>4&&!phone||Math.abs(r[0].width-r[2].width)>4) continue; const icon=k.every(e=>{ const f=e.firstElementChild; return f&&(f.matches('svg,i,img')||f.querySelector('svg,i')||/^\P{L}{1,4}$/u.test((f.textContent||'').trim()))&&e.querySelector('h2,h3,h4,strong')&&e.querySelector('p'); }); if(icon){ trios++; tn=name(g); } } if(trios) looks.push('three equal cards with an icon on top ('+tn+')');
  const blocks=texts.filter(t=>/^(P|H1|H2|H3|LI|SPAN|DIV|A)$/.test(t.e.tagName)&&t.own.length>12&&!t.e.closest('button,nav,table')); const mid=blocks.filter(t=>t.s.textAlign==='center'); if(!phone&&blocks.length>7&&mid.length/blocks.length>.6) looks.push('almost all text is centred ('+mid.length+' of '+blocks.length+' blocks)');
  const worn=/^(Inter|Inter Tight|Inter Display|Roboto|Arial|Open Sans|Lato|Poppins|Montserrat|Manrope|DM Sans|DM Serif Display|Space Grotesk|Space Mono|Playfair Display|Instrument Serif|Instrument Sans|Fraunces|Newsreader|Geist|Geist Mono|Bricolage Grotesque|JetBrains Mono|Plus Jakarta Sans|Syne)( Variable)?$/i, tired=out.fonts.filter(x=>worn.test(x)); if(tired.length) add('aifont',{who:tired.slice(0,3).join(', ')});
  let vio=0, vn=''; const shape=new Map(); let side=0, sn='';
  for(let i=0;i<most;i++){ const e=all[i]; if(!seen(e)) continue; const s=css(e), r=e.getBoundingClientRect(); if(/gradient/.test(s.backgroundImage)&&r.width*r.height>9000){ const hue=stops(s.backgroundImage).filter(c=>c[3]>.3).map(c=>{ const mx=Math.max(c[0],c[1],c[2]), mn=Math.min(c[0],c[1],c[2]), k=mx-mn; if(k<60) return -1; const h=mx===c[0]?(c[1]-c[2])/k:mx===c[1]?2+(c[2]-c[0])/k:4+(c[0]-c[1])/k; return (h*60+360)%360; }); if(hue.some(h=>h>=235&&h<=310)&&hue.length>1){ vio++; vn=name(e); } }
    if(parseFloat(s.borderRadius)>3&&r.width>140&&r.height>70&&!/pointer|grab/.test(s.cursor)&&!e.hasAttribute('tabindex')&&(rgba(s.backgroundColor)[3]>.02||parseFloat(s.borderTopWidth)>0)){ const k=s.borderRadius+'|'+s.boxShadow; shape.set(k,(shape.get(k)||0)+1); }
    if(parseFloat(s.borderLeftWidth)>=3&&parseFloat(s.borderRightWidth)<parseFloat(s.borderLeftWidth)&&r.height>50&&r.width>140&&e.tagName!=='BLOCKQUOTE'){ side++; sn=name(e); } }
  { const area=new Map(), first=Math.max(1,W*V), put=(c,e,share)=>{ const k=milky(c); if(!k) return; const h=hex(c), v=area.get(h)||{k,h,s:0,e}; v.s+=share; area.set(h,v); }; for(let i=0;i<most;i++){ const e=all[i]; const c=rgba(css(e).backgroundColor); if(c[3]<.6||!seen(e)||/^(IMG|VIDEO|CANVAS|IFRAME)$/.test(e.tagName)||e.closest('svg')) continue; const r=e.getBoundingClientRect(); put(c,e,Math.max(0,Math.min(r.width,W))*r.height/first); }
    let g=rgba(css(body).backgroundColor); if(g[3]<.5) g=rgba(css(root).backgroundColor); if(g[3]>.5) put(g,null,1);
    { const tab=document.querySelector('link[rel~=icon][href^=""data:image/svg""]'), h=tab?decodeURIComponent(tab.getAttribute('href')):''; const m=/<text[^>]*>\s*([^<\s]{1,2})\s*<\/text>/i.exec(h); if(m&&!phone) add('letter',{who:'the icon in the browser tab is ""'+m[1]+'""',tab:true});
      for(const e of document.querySelectorAll('header *,nav *,aside *,[class*=brand] *,[class*=logo]')){ const s=(e.textContent||'').trim(), r=e.getBoundingClientRect(); if(!/^[\p{L}\p{N}]{1,2}$/u.test(s)||r.width<18||r.width>80||Math.abs(r.width-r.height)>6||r.top>200||e.children.length>1) continue; const c=getComputedStyle(e), a=e.closest('a,[class*=brand],[class*=logo]'); if(!/^rgba?\((?!.*, 0\))/.test(c.backgroundColor)&&c.backgroundImage==='none'&&c.borderTopWidth==='0px') continue; if(e.closest('button,li,table,[class*=avatar],[class*=user],[class*=profile]')||!a) continue; add('letter',{who:'""'+s+'"" beside the name',r:box(r)}); break; } }
    for(const k of ['cream','wash','mud']){ const l=[...area.values()].filter(v=>v.k===k&&v.s>.07).sort((a,b)=>b.s-a.s); if(l.length) add(k,{who:[...new Set(l.map(v=>v.h))].slice(0,3).join(', '),r:l[0].e?box(l[0].e.getBoundingClientRect()):null}); } }
  { let sum=0; const got=new Map(); for(const t of texts){ const c=rgba(t.s.webkitTextFillColor||t.s.color); if(c[3]<.5) continue; const n=t.own.length*Math.max(1,t.size/16), o=okl(c); sum+=n; if(!(o.L>.8&&o.C>.012&&o.C<(o.L>.84?.125:.11)&&o.h>25&&o.h<112||o.L>=.2&&o.L<=.8&&o.C>.02&&o.C<(o.h<30?.1:o.L<.72?.15:.11)&&o.h>22&&o.h<112)) continue; const h=hex(c), v=got.get(h)||{h,n:0,t}; v.n+=n; got.set(h,v); } const l=[...got.values()].sort((a,b)=>b.n-a.n); if(l.length&&l.reduce((a,v)=>a+v.n,0)>sum*.1) add('ink',{who:l.slice(0,3).map(v=>v.h).join(', '),r:box(l[0].t.e.getBoundingClientRect())}); }
  { const got=new Map(); for(let i=0;i<most;i++){ const e=all[i]; const c=rgba(css(e).backgroundColor); if(c[3]<.6||!seen(e)||e.closest('svg')) continue; const o=okl(c), r=e.getBoundingClientRect(), a=Math.max(0,Math.min(r.width,W))*r.height/(W*V); if(o.C<.1||o.L<.22||o.L>.8||o.h<267||o.h>303||a<.0025) continue; const h=hex(c), v=got.get(h)||{h,s:0,e}; v.s+=a; got.set(h,v); } const l=[...got.values()].sort((a,b)=>b.s-a.s); if(l.length) add('violet',{who:l.slice(0,2).map(v=>v.h).join(', '),r:box(l[0].e.getBoundingClientRect())}); }
  for(const h of H){ const w=d.createTreeWalker(h,4); let n, hit=null; while(!hit&&(n=w.nextNode())){ const re=/(?<=\p{L})[-\u2010](?=\p{L})/gu; let m; while((m=re.exec(n.nodeValue))){ const a=d.createRange(), b=d.createRange(); a.setStart(n,m.index-1); a.setEnd(n,m.index); b.setStart(n,m.index+1); b.setEnd(n,m.index+2); const p=a.getBoundingClientRect(), q=b.getBoundingClientRect(); if(p.width&&q.width&&q.top>p.top+p.height*.5){ const s=n.nodeValue; hit=(/\S+$/.exec(s.slice(0,m.index))||[''])[0]+s[m.index]+(/^\S+/.exec(s.slice(m.index+1))||[''])[0]; break; } } } if(hit&&seen(h)){ add('torn',{who:hit,r:box(h.getBoundingClientRect())}); break; } }
  if(!phone&&!body.querySelector('.app,[role=application],dialog.add')){ const places=new Map(), part=e=>e.closest('table')||e.closest('section,header,footer,article,aside')||body; for(const t of texts){ if(t.e.closest('nav,label,button,input,select,small,.print')) continue; const s=(t.own||'').replace(/\u00a0/g,' '), found=[...s.matchAll(/\b\d{1,2}[:.]\d{2}\b(?!\s?(?:\u20ac|%|kr|eur))/gi)].map(m=>m[0].replace('.',':')).concat([...s.matchAll(/(?:[\u20ac$\u00a3]\s?\d[\d.,]*\d|[\u20ac$\u00a3]\s?\d|\b\d[\d.,]*\s?(?:\u20ac|eur(?:os?)?\b|\$|\u00a3|kr\b))/gi)].map(m=>m[0].replace(/\s|euros?|eur|\u20ac/gi,'')+' \u20ac'),[...s.matchAll(/\b(\d+) (people|persons|guests|seats|places|minutes|min|days|years|pages|rooms)\b/gi)].map(m=>m[0].toLowerCase())); for(const f of new Set(found)){ const v=places.get(f)||new Set(); v.add(part(t.e)); places.set(f,v); } }
    const often=[...places].filter(([,v])=>v.size>2).sort((a,b)=>b[1].size-a[1].size); if(often.length) add('twice',{who:often.slice(0,4).map(([f,v])=>f+' in '+v.size+' places').join(', ')}); }
  { let g=rgba(css(body).backgroundColor); if(g[3]<.5) g=rgba(css(root).backgroundColor); if(g[3]<.5) g=[255,255,255,1]; if(okl(g).L>.8){ let deep=null, n=0; for(const t of texts){ const c=rgba(t.s.color), o=okl(c); if(c[3]<.5) continue; n++; if(!deep||o.L<deep.L) deep={L:o.L,C:o.C,hex:hex(c)}; } if(n>4&&deep&&deep.L>(deep.C>.05?.46:.36)) add('faded',{who:deep.hex}); } }
  if(vio) looks.push('a purple-blue gradient ('+vn+')'); if(side>1) looks.push('a coloured bar down the side of '+side+' boxes ('+sn+')');
  const same=[...shape.entries()].sort((a,b)=>b[1]-a[1])[0]; if(same&&same[1]>=8) looks.push(same[1]+' boxes with the same corner radius and shadow');
  const arrows=controls.filter(e=>/[\u2192\u2197\u203A]\s*$/.test((e.innerText||'').trim())); if(arrows.length>2) looks.push('arrows after '+arrows.length+' links');
  for(const h of H.filter(x=>x.tagName==='H1')) for(const c of h.querySelectorAll('span,em,i,strong,mark')){ const a=css(h), b=css(c); if((a.color!==b.color||a.fontStyle!==b.fontStyle)&&(c.innerText||'').length<(h.innerText||'').length*.7){ looks.push('part of the headline in another colour or italics (""'+short(c.innerText,24)+'"")'); break; } }
  const glued=/\S\s+[\u00b7\u2022|]\s+\S|[^\d\s]\s+[\u2013\u2014]\s+[^\d\s]/, dots=texts.filter(t=>glued.test(t.e.innerText||'')&&(t.e.innerText||'').length<120&&!t.e.closest('nav,[aria-label*=readcrumb]')); if(dots.length>1) looks.push('scraps of text strung together with dots or dashes in '+dots.length+' places (""'+short(dots[0].e.innerText,36)+'""): give each its own place, a column or a line, or leave one out');
  const wordsOf=()=>{ const l=[], done=new Set(), w=d.createTreeWalker(d.body,4), solid='h1,h2,h3,h4,h5,h6,p,ul,ol,dl,div,section,article,button,table,figure,form'; let n; while((n=w.nextNode())&&l.length<400){ if(!n.nodeValue.trim()) continue; const p=n.parentElement; if(!p||p.closest('script,style,noscript,template,code,pre,svg,textarea,[aria-hidden=true]')) continue; let b=p.closest('h1,h2,h3,h4,h5,h6,button,a,summary,label,figcaption,caption,blockquote,p,li,dt,dd,th,td,legend')||p; if(b.tagName==='A'){ const q=b.parentElement.closest('p,li,dd,td,blockquote,figcaption,h1,h2,h3,h4'); if(q&&[...q.childNodes].some(c=>c.nodeType===3&&c.nodeValue.trim())) b=q; } if(done.has(b)) continue; done.add(b); const r=b.getBoundingClientRect(); if(r.width<2||getComputedStyle(b).visibility==='hidden') continue; const t=(b.querySelector(solid)&&!/^(H\d|BUTTON|A|P)$/.test(b.tagName)?[...b.childNodes].filter(c=>c.nodeType===3||(c.nodeType===1&&!c.matches(solid)&&!c.querySelector(solid))).map(c=>c.nodeType===3?c.textContent:told(c)).join(' '):told(b)).replace(/\s+/g,' ').trim(); if(!/\p{L}/u.test(t)) continue; const g=b.tagName, k=/^H\d$/.test(g)?'heading':/^(BUTTON|SUMMARY)$/.test(g)||g==='A'&&/\b(btn|button|cta)\b/i.test(b.className||'')?'button':g==='A'?'link':/^(LABEL|TH|LEGEND|DT)$/.test(g)?'label':/CAPTION$/.test(g)?'caption':g==='BLOCKQUOTE'||b.closest('blockquote')?'quote':'text'; l.push([k,t.slice(0,600)]); } return l; };
  out.app=app; if(!phone) out.words=wordsOf();
  const h1e=H.find(h=>h.tagName==='H1'), base=(()=>{ let c=rgba(css(body).backgroundColor); if(c[3]<.5) c=rgba(css(root).backgroundColor); return c[3]<.5?[255,255,255,1]:c; })();
  if(h1e){ const r=h1e.getBoundingClientRect(); const pill=[...body.querySelectorAll('span,div,a,p')].find(e=>{ if(!seen(e)||e.contains(h1e)||h1e.contains(e)) return false; const q=e.getBoundingClientRect(); if(q.height>44||q.height<14||q.width>460||q.bottom>r.top+4||r.top-q.bottom>90||Math.min(q.right,r.right)-Math.max(q.left,r.left)<20) return false; const s=css(e); return parseFloat(s.borderTopLeftRadius)>=q.height*.35&&(rgba(s.backgroundColor)[3]>.04||parseFloat(s.borderTopWidth)>0)&&(e.innerText||'').trim().length>2&&!e.closest('header nav,nav'); }); if(pill) looks.push('a pill above the headline (""'+short(pill.innerText,30)+'"")'); }
  const roll=[...new Set(endless.filter(e=>e.isConnected))]; const dot=roll.find(e=>{ const r=e.getBoundingClientRect(); return r.width>0&&r.width<=16&&r.height<=16; }); if(dot) looks.push('a pulsing dot ('+name(dot)+')'); const band=roll.find(e=>e.scrollWidth>W*1.2&&e.getBoundingClientRect().height<260); if(band) looks.push('a strip that scrolls by forever ('+name(band)+')');
  if(lum(base)<.02){ const neon=controls.map(e=>rgba(css(e).backgroundColor)).find(c=>{ const mx=Math.max(c[0],c[1],c[2]), mn=Math.min(c[0],c[1],c[2]); return c[3]>.8&&mx>200&&mn<90&&c[1]>=c[0]*.75&&c[1]>=c[2]; }); if(neon) looks.push('near-black with a neon accent ('+hex(neon)+')'); }
  const h2s=H.filter(h=>h.tagName==='H2'), subs=h2s.filter(h=>{ const n=h.nextElementSibling; return n&&n.tagName==='P'&&(n.innerText||'').length<170&&n.nextElementSibling==null&&h.parentElement.nextElementSibling||n&&n.tagName==='P'&&(n.innerText||'').length<170&&n.nextElementSibling&&/^(DIV|UL|SECTION)$/.test(n.nextElementSibling.tagName)&&n.nextElementSibling.children.length>1; }); if(h2s.length>2&&subs.length>=h2s.length*.75) looks.push('a short line under every section heading ('+subs.length+' of '+h2s.length+')');
  const nums=texts.filter(t=>/^0[1-9][.\/)]?$/.test(t.own)); if(nums.length>2) looks.push('parts numbered '+nums.slice(0,3).map(t=>t.own).join(', '));
  for(const g of body.querySelectorAll('div,ul,dl,section')){ const k=[...g.children].filter(seen); if(k.length<3||k.length>5) continue; const big=k.filter(e=>{ const t=texts.find(q=>e.contains(q.e)&&q.size>=26&&/\d/.test(q.own)&&q.own.length<9); return t&&(e.innerText||'').length<70; }); if(big.length===k.length&&Math.abs(k[0].getBoundingClientRect().top-k[k.length-1].getBoundingClientRect().top)<4){ looks.push('a row of big numbers ('+name(g)+')'); break; } }
  let glow='', grid='', boxed=0, drawing=null; for(let i=0;i<most;i++){ const e=all[i]; if(!seen(e)) continue; const s=css(e), r=e.getBoundingClientRect(), area=r.width*r.height; if(!glow&&area>40000&&(/blur\((\d+)/.test(s.filter)&&+RegExp.$1>=36||/radial-gradient/.test(s.backgroundImage)&&/transparent|, 0\)|\/ 0\)/.test(s.backgroundImage)&&!/auto|cover|contain|100%/.test(s.backgroundSize.replace(/^auto$/,'x'))===false&&area>90000&&!(e.innerText||'').trim())) glow=name(e); const size=/^([\d.]+)px/.exec(s.backgroundSize); if(!grid&&size&&+size[1]<=64&&/gradient/.test(s.backgroundImage)&&!/no-repeat/.test(s.backgroundRepeat)&&area>180000) grid=name(e); if(parseFloat(s.borderTopWidth)>0&&parseFloat(s.borderLeftWidth)>0&&parseFloat(s.borderBottomWidth)>0&&rgba(s.borderTopColor)[3]>.03&&r.width>150&&r.height>64&&!/^(TABLE|TD|TH|INPUT|TEXTAREA|SELECT)$/.test(e.tagName)) boxed++; }
  for(const v of body.querySelectorAll('svg')){ if(!seen(v)||v.parentElement.closest('svg')) continue; const r=v.getBoundingClientRect(); if(r.width*r.height<40000) continue; let shapes=0, curves=0; for(const p of v.querySelectorAll('path,circle,ellipse,polygon')){ const s=css(p); if((s.fill==='none'||rgba(s.fill)[3]<.05)&&s.stroke==='none') continue; const c=p.tagName==='path'?(p.getAttribute('d')||'').match(/[CcSsQqTtAa]/g)||[]:/circle|ellipse/.test(p.tagName)?[1]:[]; if(!c.length) continue; shapes++; curves+=c.length; } if(shapes>=12&&curves>=48||shapes>=7&&curves>=70){ drawing=v; break; } }
  if(drawing) add('drawn',{who:name(drawing),r:box(drawing.getBoundingClientRect())}); if(glow) looks.push('a glow or blurred blob behind the content ('+glow+')'); if(grid) looks.push('a dot or line grid behind the content ('+grid+')'); if(boxed>=10) looks.push(boxed+' bordered boxes: separate with space first, then a tone, then a line');
  const mono=texts.filter(t=>t.size<=14&&/mono|consolas|courier/i.test(t.s.fontFamily.split(',')[0])&&t.own.length<44&&!t.e.closest('pre,code,kbd,td')); if(mono.length>5) looks.push('monospace labels in '+mono.length+' places'); if(lifts>1) looks.push('boxes that lift on hover ('+lifts+' rules)'); if(below>5&&faded>below*.7) looks.push('everything below the first screen fades in on scroll');
  out.pictures=[...d.images].filter(i=>i.naturalWidth>300&&seen(i)&&!/\.svg|image\/svg/i.test(i.currentSrc||i.src)).length+[...body.querySelectorAll('video')].filter(seen).length;
  if(!phone){ const rows=[...new Set([...body.children].concat(...[...body.querySelectorAll('main,#root,#app,#__next')].map(m=>[...m.children])))].filter(e=>seen(e)&&!/^(HEADER|NAV|FOOTER|SCRIPT|STYLE|MAIN)$/.test(e.tagName)).filter(e=>{ const r=e.getBoundingClientRect(); return r.width>=W*.95&&r.height>180&&!e.querySelector(':scope > img,:scope > picture,:scope > video'); });
    const far=(a,b)=>Math.abs(a[0]-b[0])+Math.abs(a[1]-b[1])+Math.abs(a[2]-b[2])>9, run=rows.map(e=>{ const c=rgba(css(e).backgroundColor); return c[3]<.5?base:c; }), kinds=[]; let turns=0; run.forEach((c,i)=>{ if(i&&far(c,run[i-1])) turns++; if(!kinds.some(k=>!far(k,c))) kinds.push(c); });
    if(turns>2) looks.push('a differently tinted band for every section ('+turns+' changes): keep one ground, and let pictures, size and space tell the sections apart'); }
  if(h1e){ let b=h1e.parentElement, card=null; for(;b&&b!==body;b=b.parentElement){ const r=b.getBoundingClientRect(); if(r.width>=W*.95) break; if(rgba(css(b).backgroundColor)[3]>.3){ card=b; break; } }
    if(card){ const q=card.getBoundingClientRect(), pic=[...d.images,...body.querySelectorAll('video')].find(i=>{ if(!seen(i)||card.contains(i)) return false; const r=i.getBoundingClientRect(); return r.left<=q.left+2&&r.right>=q.right-2&&r.top<=q.top+2&&r.bottom>=q.bottom-2&&r.width*r.height>q.width*q.height*1.6; }); if(pic) looks.push('the headline in a box on top of the photograph ('+name(h1e)+'): take the box away, use a calm place, or darken the picture itself towards that side'); } }
  out.looks=looks;
  go(0); out.w=W; out.h=tall(); out.title=d.title;
  if(close){ let e=null; try{ e=d.querySelector(close); }catch(x){} if(!e){ const k=close.toLowerCase(); e=texts.map(t=>t.e).find(t=>(t.innerText||'').toLowerCase().includes(k)); } out.close=e?box(e.getBoundingClientRect()):null; }
  return out;
}";

        public const string Paper = @"async function(){
  const d=document, root=d.documentElement, wait=t=>new Promise(r=>setTimeout(r,t)); root.style.setProperty('--fit','1'); addEventListener('resize',e=>e.stopImmediatePropagation(),true); const still=d.createElement('style'); still.textContent='.slide,.sheet{zoom:1!important;margin-block:0!important}'; d.head.append(still);
  try{ await Promise.race([d.fonts.ready,wait(3000)]); }catch(e){} await Promise.all([...d.images].map(i=>i.complete?0:Promise.race([new Promise(r=>{ i.onload=i.onerror=r; }),wait(6000)]))); await wait(200);
  try{ for(const a of d.getAnimations()) a.finish(); }catch(e){}
  const seen=e=>{ const r=e.getBoundingClientRect(); return r.width>1&&r.height>1&&getComputedStyle(e).visibility!=='hidden'; }, short=(s,n)=>{ s=(s||'').replace(/\s+/g,' ').trim(); return s.length>n?s.slice(0,n-1)+'\u2026':s; };
  const l=[...d.querySelectorAll('.sheet,.slide,[data-sheet]')].filter(seen).filter(e=>!e.parentElement.closest('.sheet,.slide,[data-sheet]')), out={sheets:[],slides:l.some(e=>e.matches('.slide')),flow:!l.length};
  let rule=''; for(const s of d.styleSheets){ try{ for(const r of s.cssRules) if(r.type===6&&!r.selectorText) rule=r.style.size||rule; }catch(e){} } out.page=rule; out.mm=/mm|cm|in|A\d|letter|legal/i.test(rule);
  const first=l[0]&&getComputedStyle(l[0]), pt=out.mm&&!out.slides;
  l.forEach((e,i)=>{
    const b=e.getBoundingClientRect(), W=b.width, H=b.height, s={x:b.left+scrollX,y:b.top+scrollY,w:W,h:H,issues:[]}, rim=Math.min(W,H)*(pt?.022:.03), add=(k,o)=>s.issues.push(Object.assign({k},o)); let words=0, big=0; const small=[], edge=[], off=[];
    const walk=d.createTreeWalker(e,NodeFilter.SHOW_TEXT); let n; while(n=walk.nextNode()){ const t=n.nodeValue.trim(), p=n.parentElement; if(!/[\p{L}\p{N}]/u.test(t)||!seen(p)||p.closest('script,style,[aria-hidden=true]')) continue; const c=getComputedStyle(p), g=d.createRange(); g.selectNodeContents(n); const rs=[...g.getClientRects()].filter(r=>r.width>1); if(!rs.length) continue; const size=p.closest('svg')?rs[0].height*.8:parseFloat(c.fontSize); words+=t.split(/\s+/).length; big=Math.max(big,size);
      let L=1e9,T=1e9,R=-1e9,B=-1e9; for(const r of rs){ L=Math.min(L,r.left); T=Math.min(T,r.top); R=Math.max(R,r.right); B=Math.max(B,r.bottom); } const inset=size*.18; const who='""'+short(t,34)+'""';
      if(size<(pt?8.6:out.slides?(p.closest('svg')?21:18):Math.min(W,H)*.02)) small.push([who,pt?+(size*.75).toFixed(1)+' pt':Math.round(size)+' px',size]); const over=Math.max(b.left-L,b.top-(T+inset),R-b.right,(B-inset)-b.bottom); if(over>3&&size<Math.min(W,H)*.14) off.push(who); else if(size<Math.min(W,H)*.09){ const near=Math.min(L-b.left,T+inset-b.top,b.right-R,b.bottom-(B-inset)); if(near<rim) edge.push([who,pt?+(near/3.7795).toFixed(1)+' mm':Math.round(near)+' px']); } }
    if(off.length) add('off',{who:off.slice(0,3)}); if(e.scrollHeight>e.clientHeight+3||e.scrollWidth>e.clientWidth+3){ if(!off.length) add('spill',{by:Math.round(Math.max(e.scrollHeight-e.clientHeight,e.scrollWidth-e.clientWidth))}); } if(edge.length) add('edge',{n:edge.length,who:edge.slice(0,2).map(x=>x.join(' '))}); if(small.length){ small.sort((a,b)=>a[2]-b[2]); add('little',{n:small.length,who:small.slice(0,2).map(x=>x[0]+' '+x[1])}); } if(out.slides&&words>75) add('words',{n:words});
    if(out.slides&&l.length>2){ let area=0, low=0; const proof=[...e.querySelectorAll('figure,svg,table,img,canvas,video')].filter(x=>seen(x)&&!x.parentElement.closest('figure,svg,table')); for(const x of proof){ const r=x.getBoundingClientRect(); if(r.width*r.height<W*H*.05) continue; area+=r.width*r.height; low=Math.max(low,r.bottom-b.top); }
      const t2=d.createTreeWalker(e,NodeFilter.SHOW_TEXT); let m; while(m=t2.nextNode()){ const p=m.parentElement; if(!m.nodeValue.trim()||!seen(p)||parseFloat(getComputedStyle(p).fontSize)<20) continue; const g=d.createRange(); g.selectNodeContents(m); low=Math.max(low,g.getBoundingClientRect().bottom-b.top); }
      if(area>0&&area<W*H*.44&&H-low>H*.2||!area&&words>7&&big<H*.1&&low<H*.6) (out.thin=out.thin||[]).push(i+1);
      for(const v of proof) if(v.tagName==='svg'&&v.viewBox.baseVal&&v.viewBox.baseVal.width&&v.querySelectorAll('*').length>5){ const q=v.viewBox.baseVal, g=v.getBBox(); if(g.width*g.height<q.width*q.height*.5&&v.getBoundingClientRect().width*v.getBoundingClientRect().height>W*H*.2){ (out.hollow=out.hollow||[]).push(i+1); break; } } }
    const loose=[...e.children].some(c=>{ const r=c.getBoundingClientRect(); return r.height>H*.3; }); s.words=words; s.big=Math.round(big); s.pictures=e.querySelectorAll('img,video,canvas').length; out.sheets.push(s);
  });
  const told=e=>{ const T=/0\s*1\s*2\s*3\s*4\s*5\s*6\s*7\s*8\s*9/, t=(e.nodeType===3?e.nodeValue:e.innerText)||''; if(e.nodeType===3||!T.test(t)&&!T.test(e.textContent)) return t; const c=e.cloneNode(true); for(const x of [...c.querySelectorAll('[aria-label]')].reverse()) if(T.test(x.textContent)) x.textContent=x.getAttribute('aria-label'); return T.test(c.textContent)&&c.getAttribute('aria-label')||c.textContent.replace(new RegExp(T.source,'g'),'0'); };
  const wordsOf=()=>{ const l=[], done=new Set(), w=d.createTreeWalker(d.body,4), solid='h1,h2,h3,h4,h5,h6,p,ul,ol,dl,div,section,article,button,table,figure,form'; let n; while((n=w.nextNode())&&l.length<400){ if(!n.nodeValue.trim()) continue; const p=n.parentElement; if(!p||p.closest('script,style,noscript,template,code,pre,svg,textarea,[aria-hidden=true]')) continue; let b=p.closest('h1,h2,h3,h4,h5,h6,button,a,summary,label,figcaption,caption,blockquote,p,li,dt,dd,th,td,legend')||p; if(b.tagName==='A'){ const q=b.parentElement.closest('p,li,dd,td,blockquote,figcaption,h1,h2,h3,h4'); if(q&&[...q.childNodes].some(c=>c.nodeType===3&&c.nodeValue.trim())) b=q; } if(done.has(b)) continue; done.add(b); const r=b.getBoundingClientRect(); if(r.width<2||getComputedStyle(b).visibility==='hidden') continue; const t=(b.querySelector(solid)&&!/^(H\d|BUTTON|A|P)$/.test(b.tagName)?[...b.childNodes].filter(c=>c.nodeType===3||(c.nodeType===1&&!c.matches(solid)&&!c.querySelector(solid))).map(c=>c.nodeType===3?c.textContent:told(c)).join(' '):told(b)).replace(/\s+/g,' ').trim(); if(!/\p{L}/u.test(t)) continue; const g=b.tagName, k=/^H\d$/.test(g)?'heading':/^(BUTTON|SUMMARY)$/.test(g)||g==='A'&&/\b(btn|button|cta)\b/i.test(b.className||'')?'button':g==='A'?'link':/^(LABEL|TH|LEGEND|DT)$/.test(g)?'label':/CAPTION$/.test(g)?'caption':g==='BLOCKQUOTE'||b.closest('blockquote')?'quote':'text'; l.push([k,t.slice(0,600)]); } return l; };
  out.words=wordsOf(); scrollTo(0,0); return out;
}";

        public const string Rooms = @"(()=>{
  const shown=e=>e&&e.getClientRects().length>0, name=e=>{ const h=e.querySelector('h1,h2'), a=[...document.querySelectorAll('a[href]')].find(x=>x.hash==='#'+e.id); return ((h&&h.textContent)||(a&&a.textContent)||e.id).replace(/\s+/g,' ').trim().slice(0,28); };
  const l=[...document.querySelectorAll('a[href^=""#""]')].map(a=>decodeURIComponent(a.hash.slice(1))).filter((id,i,x)=>id&&x.indexOf(id)===i).map(id=>document.getElementById(id)).filter(Boolean);
  const hidden=l.filter(e=>!shown(e)&&!e.closest('dialog,[popover],details'));
  if(!hidden.length) return [];
  const first=l.find(shown)||document.querySelector('main:not([hidden])');
  return [{id:first?first.id:'',name:first?name(first):'Start'},...hidden.slice(0,7).map(e=>({id:e.id,name:name(e)}))];
})()";

        public const string Enter = @"async function(id){
  const e=document.getElementById(id), wait=n=>new Promise(r=>setTimeout(r,n)); if(!e) return false;
  const a=[...document.querySelectorAll('a[href]')].find(x=>x.hash==='#'+id&&x.getClientRects().length);
  if(a) a.click(); else location.hash=id;
  for(let i=0;i<20&&!e.getClientRects().length;i++) await wait(50);
  if(!e.getClientRects().length){ location.hash=id; await wait(200); }
  scrollTo(0,0); await wait(450);
  return e.getClientRects().length>0;
}";

        public const string Deeper = @"function(){
  if(document.documentElement.scrollHeight>innerHeight+40) return 0;
  let most=0;
  for(const e of document.querySelectorAll('body *')){ const s=getComputedStyle(e); if(!/auto|scroll/.test(s.overflowY)||e.clientHeight<innerHeight*.45||e.clientWidth<innerWidth*.3) continue; most=Math.max(most,e.scrollHeight-e.clientHeight); }
  return most;
}";
    }
}
