namespace MinGent
{
    static class AdScripts
    {
        public const string Page = @"(function (R) {
'use strict';
const W = globalThis, D = document;
let host = '';
try { host = location.hostname || new URL(W.origin).hostname; } catch (e) { }
const mine = R.filter(r => r.h === host)[0];
if (!mine || W[mine.k]) return;
try { Object.defineProperty(W, mine.k, { value: 1, enumerable: false }); } catch (e) { return; }
const N = {
JSONparse: JSON.parse, JSONwrite: JSON.stringify, apply: Reflect.apply, timeout: W.setTimeout.bind(W), text: Function.prototype.toString, fetch: W.fetch,
define: Object.defineProperty, desc: Object.getOwnPropertyDescriptor, proto: Object.getPrototypeOf
};
const quiet = 'x' + Math.random().toString(36).slice(2);
W.addEventListener('error', e => { if (e.error && e.error.message === quiet || typeof e.message === 'string' && e.message.includes(quiet)) { e.preventDefault(); e.stopImmediatePropagation(); } }, true);
const stop = () => { throw new ReferenceError(quiet); };
const esc = s => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
const tester = p => {
if (p === undefined || p === null || p === '' || p === '*') return () => true;
let not = false;
if (p[0] === '!') { not = true; p = p.slice(1); }
const m = /^\/(.+)\/([gimsuvy]*)$/.exec(p);
let t;
if (m) { try { const re = new RegExp(m[1], m[2].replace('g', '')); t = s => re.test(s); } catch (e) { t = () => false; } } else t = s => String(s).includes(p);
return not ? s => !t(s) : t;
};
const pattern = p => { const m = /^\/(.+)\/([gimsuvy]*)$/.exec(p); return m ? new RegExp(m[1], m[2]) : new RegExp(esc(p), 'g'); };
const source = f => { try { return typeof f === 'function' ? N.apply(N.text, f, []) : String(f); } catch (e) { return ''; } };
const stage = (fn, when) => {
const order = { loading: 0, asap: 0, interactive: 1, end: 1, 2: 1, complete: 2, idle: 2, 3: 2 }, need = order[when] || 0, now = { loading: 0, interactive: 1, complete: 2 }[D.readyState];
if (now >= need) return fn();
const go = () => { if ({ loading: 0, interactive: 1, complete: 2 }[D.readyState] >= need) { D.removeEventListener('readystatechange', go); fn(); } };
D.addEventListener('readystatechange', go);
};
const watch = (fn, forever) => {
let due = 0;
const run = () => { due = 0; fn(); };
const start = () => { fn(); if (forever !== false) new MutationObserver(() => { if (!due) due = N.timeout(run, 60); }).observe(D.documentElement || D, { childList: true, subtree: true, attributes: true, attributeFilter: ['class', 'id', 'style', 'href', 'src'] }); };
if (D.documentElement) start(); else new MutationObserver((l, o) => { if (D.documentElement) { o.disconnect(); start(); } }).observe(D, { childList: true });
};
const find = path => { const p = path.split('.'); let o = W; while (p.length > 1) { o = o[p.shift()]; if (o === null || o === undefined) return null; } return [o, p[0]]; };
const wrap = (path, apply, build) => {
const at = find(path);
if (!at || typeof at[0][at[1]] !== 'function') return;
const was = at[0][at[1]], h = {};
if (apply) h.apply = apply;
if (build) h.construct = build;
at[0][at[1]] = new Proxy(was, h);
};
const within = (path, touch) => {
const walk = (o, chain) => {
const dot = chain.indexOf('.');
if (dot < 0) return touch(o, chain);
const name = chain.slice(0, dot), rest = chain.slice(dot + 1);
let v = o[name];
if (v !== null && (typeof v === 'object' || typeof v === 'function')) return walk(v, rest);
const had = N.desc(o, name);
if (had && !had.configurable) return;
try { N.define(o, name, { configurable: true, get() { return v; }, set(a) { v = a; if (a !== null && (typeof a === 'object' || typeof a === 'function')) walk(a, rest); } }); } catch (e) { }
};
walk(W, path.replace(/^window\./, ''));
};
const noop = function () { };
const constant = s => {
const known = {
undefined: undefined, 'false': false, 'true': true, 'null': null, '': '', ""''"": '', noopFunc: noop, trueFunc: () => true, falseFunc: () => false, emptyArr: [], '[]': [], emptyObj: {}, '{}': {}, NaN: NaN, Infinity: Infinity,
throwFunc: () => { throw ''; }, noopCallbackFunc: () => noop, noopPromiseResolve: () => Promise.resolve(new Response()), noopPromiseReject: () => Promise.reject()
};
if (Object.prototype.hasOwnProperty.call(known, s)) return { v: known[s] };
if (/^-?\d+(\.\d+)?$/.test(s) && Math.abs(+s) <= 0x7FFF) return { v: +s };
if (/^(yes|no|on|off|y|n|t|f|ok|accept(ed)?|reject(ed)?|allow(ed)?|den(y|ied)|necessary|required|essential|enabled?|disabled?|hidden?|hide|granted|closed?|dismiss(ed)?|unknown|none|done|checked|all|essentials?)$/i.test(s)) return { v: s };
return null;
};
const words = s => { const l = []; for (const part of (s || '').split(/\s+/)) if (part) { const c = /^([a-z_A-Z]+):(.*)$/.exec(part); l.push(c && !/^https?$/.test(c[1]) ? [c[1], tester(c[2])] : ['url', tester(part)]); } return l; };
const asked = a => { const r = {}; let o = a[0]; try { if (o instanceof Request) { for (const k of ['url', 'method', 'mode', 'credentials', 'destination']) r[k] = o[k]; } else r.url = String(o); } catch (e) { r.url = String(o); } if (a[1] && typeof a[1] === 'object') for (const k in a[1]) { if (k === 'body') { try { r.body = typeof a[1].body === 'string' ? a[1].body : ''; } catch (e) { } } else if (typeof a[1][k] === 'string') r[k] = a[1][k]; } r.method = r.method || 'GET'; return r; };
const fits = (tests, r) => tests.every(t => t[1](r[t[0]] === undefined ? '' : r[t[0]]));
const fakeText = s => {
if (!s || s === ""''"") return '';
if (s === 'true') { let r = ''; while (r.length < 10) r += Math.random().toString(36).slice(2); return r.slice(0, 10); }
if (s === 'emptyArr' || s === '[]') return '[]';
if (s === 'emptyObj' || s === '{}') return '{}';
const m = /^length:(\d+)/.exec(s);
if (m) return ' '.repeat(Math.min(+m[1], 500000));
return /^(war:|join:)/.test(s) ? '' : s.length < 400 && !/[<(]/.test(s) ? s : '';
};
const answer = (body, was, type) => { const r = new Response(body, { status: was ? was.status || 200 : 200, statusText: 'OK', headers: was ? was.headers : { 'content-length': String(body.length) } }); try { N.define(r, 'url', { value: was ? was.url : '' }); if (type || was) N.define(r, 'type', { value: type || was.type }); } catch (e) { } return r; };

const paths = s => s ? s.split(/ +/).filter(p => p && p !== 'important' && p !== 'legacyImportant') : [];
const each = (o, path, act) => {
if (o === null || typeof o !== 'object') return false;
const dot = path.indexOf('.'), name = dot < 0 ? path : path.slice(0, dot), rest = dot < 0 ? '' : path.slice(dot + 1);
if (name === '[-]' || name === '{-}') { let did = false; for (const k of Object.keys(o).reverse()) if (each(o[k], rest, () => true)) { if (Array.isArray(o)) o.splice(+k, 1); else delete o[k]; did = true; } return did; }
if (name === '[]' || name === '{}' || name === '*') { let did = false; for (const k of Object.keys(o)) if (rest ? each(o[k], rest, act) : act(o, k)) did = true; return did; }
if (!Object.prototype.hasOwnProperty.call(o, name)) return false;
return rest ? each(o[name], rest, act) : act(o, name);
};
const prune = (o, cut, need) => {
if (o === null || typeof o !== 'object') return false;
if (!need.every(p => { let ok = false; each(o, p, () => ok = true); return ok; })) return false;
let did = false;
for (const p of cut) if (each(o, p, (x, k) => delete x[k])) did = true;
return did;
};
const onXhr = (want, change) => {
const X = W.XMLHttpRequest;
if (!X) return;
if (!onXhr.list) {
onXhr.list = [];
const open = X.prototype.open, about = new WeakMap();
X.prototype.open = new Proxy(open, { apply(t, x, a) { about.set(x, { method: a[0], url: String(a[1]) }); return N.apply(t, x, a); } });
for (const name of ['response', 'responseText']) {
const d = N.desc(X.prototype, name), kept = new WeakMap();
if (!d || !d.get) continue;
N.define(X.prototype, name, {
configurable: true, enumerable: true, get() {
const v = N.apply(d.get, this, []);
if (this.readyState !== 4 || v === null || v === '') return v;
const q = about.get(this), k = kept.get(this);
if (!q) return v;
if (k && k[0] === v) return k[1];
let out = v;
for (const [w, c] of onXhr.list) if (w(q)) { try { out = c(out, this.responseType); } catch (e) { } }
kept.set(this, [v, out]);
return out;
}
});
}
}
onXhr.list.push([want, change]);
};
const onFetch = (want, change) => {
if (!onFetch.list) {
onFetch.list = [];
wrap('fetch', (t, x, a) => {
const got = N.apply(t, x, a), use = onFetch.list.filter(l => l[0](asked(a)));
if (!use.length) return got;
return got.then(r => {
if (!r || !r.ok) return r;
return r.clone().text().then(s => { let out = s; for (const u of use) { try { out = u[1](out); } catch (e) { } } return out === s ? r : answer(out, r); }).catch(() => r);
});
});
}
onFetch.list.push([want, change]);
};
const asJson = f => (s, type) => { if (typeof s === 'string') { if (type && type !== 'text' && type !== 'json') return s; let o; try { o = N.JSONparse(s); } catch (e) { return s; } const r = f(o); return r === false ? s : N.JSONwrite(r === true ? o : r); } if (s && typeof s === 'object' && type === 'json') { const r = f(s); return r === false || r === true ? s : r; } return s; };
const named = a => { const o = {}; for (let i = 0; i + 1 < a.length; i += 2) o[a[i]] = a[i + 1]; return o; };

const query = (() => {
const parse = s => {
let i = 0;
const steps = [], name = () => { const m = /^[\w$-]+/.exec(s.slice(i)); if (m) { i += m[0].length; return m[0]; } return null; };
const inner = () => { let d = 0, q = '', from = i; for (; i < s.length; i++) { const c = s[i]; if (q) { if (c === '\\') i++; else if (c === q) q = ''; } else if (c === '""' || c === ""'"") q = c; else if (c === '/' && /[=~]$/.test(s.slice(from, i))) { const m = /^\/(?:\\.|[^/\\])+\/[a-z]*/.exec(s.slice(i)); if (m) i += m[0].length - 1; } else if (c === '[') d++; else if (c === ']' && --d === 0) { i++; break; } } return s.slice(from + 1, i - 1); };
if (s[0] === '$') i = 1;
while (i < s.length) {
if (s.startsWith('+=', i) || s[i] === '=') break;
let deep = false;
if (s.startsWith('..', i)) { deep = true; i += 2; } else if (s[i] === '.') i++;
if (s[i] === '[') {
const t = inner();
if (t[0] === '?') steps.push({ test: check(t.slice(1)), deep }); else if (t === '*') steps.push({ any: 1, deep }); else steps.push({ names: t.split(',').map(x => x.trim().replace(/^['""]|['""]$/g, '')), deep });
} else if (s[i] === '*') { i++; steps.push({ any: 1, deep }); } else { const n = name(); if (n === null) return null; steps.push({ names: [n], deep }); }
}
let act = 'cut', value;
if (i < s.length) {
act = s[i] === '+' ? 'add' : 'set';
const v = s.slice(i + (act === 'add' ? 2 : 1)), m = /^repl\((.+)\)$/.exec(v);
try { if (m) { const r = N.JSONparse(m[1]); act = 'swap'; value = [pattern(/^\//.test(r.regex) ? r.regex : '/' + (r.regex || esc(r.pattern || '')) + '/' + (r.flags || '')), r.replacement]; } else value = N.JSONparse(v); } catch (e) { return null; }
}
return { steps, act, value };
};
const check = t => {
let not = false;
if (t[0] === '!') { not = true; t = t.slice(1); }
const m = /^(.*?)(==|!=|\^=|\$=|\*=|>=|<=|>|<|=(?=\/))(.+)$/.exec(t);
const path = parse((m ? m[1] : t).trim() || '.*');
if (!path) return () => false;
let want = m && m[3].trim(), op = m && m[2], re = null;
if (m) { const r = /^\/(.+)\/([a-z]*)$/.exec(want); if (r) re = new RegExp(r[1], r[2]); else { try { want = N.JSONparse(want); } catch (e) { } } }
const ok = v => !m ? true : re ? re.test(String(v)) : op === '==' ? v === want : op === '!=' ? v !== want : op === '^=' ? String(v).startsWith(want) : op === '$=' ? String(v).endsWith(want) : op === '*=' ? String(v).includes(want) : op === '>' ? v > want : op === '<' ? v < want : op === '>=' ? v >= want : v <= want;
return o => { const l = (o !== null && typeof o === 'object') || !path.steps.length ? walk(o, path.steps) : []; return l.some(p => ok(p[0][p[1]])) !== not; };
};
const walk = (root, steps) => {
let at = [[{ $: root }, '$']];
for (const st of steps) {
const next = [];
for (const [o, k] of at) {
const v = o[k];
if (st.test && !st.deep) { if (Array.isArray(v) && !st.test(v)) { v.forEach((x, i) => { if (st.test(x)) next.push([v, i]); }); } else if (st.test(v)) next.push([o, k]); continue; }
if (v === null || typeof v !== 'object') continue;
const take = (x) => { for (const n of st.names || Object.keys(x)) if (Object.prototype.hasOwnProperty.call(x, n) && (!st.test || st.test(x[n]))) next.push([x, n]); };
take(v);
if (st.deep) { const go = (x, d) => { if (d > 40) return; for (const n of Object.keys(x)) { const y = x[n]; if (y !== null && typeof y === 'object') { take(y); go(y, d + 1); } } }; go(v, 0); }
}
at = next;
if (!at.length) break;
}
return at;
};
return text => {
const q = parse(text);
if (!q) return () => false;
return root => {
if (root === null || typeof root !== 'object') return false;
const l = walk(root, q.steps);
if (!l.length) return false;
for (const [o, k] of l.reverse()) {
if (q.act === 'cut') { if (Array.isArray(o)) o.splice(+k, 1); else delete o[k]; }
else if (q.act === 'set') o[k] = q.value;
else if (q.act === 'add') { if (o[k] !== null && typeof o[k] === 'object') Object.assign(o[k], q.value); }
else if (typeof o[k] === 'string') o[k] = o[k].replace(q.value[0], q.value[1]);
}
return true;
};
};
})();

const H = {
'set-constant'(path, value) {
const c = constant(value);
if (!c) return;
within(path, (o, name) => {
const had = N.desc(o, name);
if (had && !had.configurable) { try { o[name] = c.v; } catch (e) { } return; }
const was = had ? had.get ? undefined : had.value : undefined;
if (was !== undefined && was !== null && c.v !== undefined && c.v !== null && typeof was !== typeof c.v) return;
let v = c.v, off = false;
N.define(o, name, { configurable: true, enumerable: true, get() { return v; }, set(a) { if (!off && a !== undefined && a !== null && c.v !== undefined && c.v !== null && typeof a !== typeof c.v) { off = true; } if (off) v = a; } });
});
},
'abort-on-property-read'(path) { within(path, (o, name) => { const d = N.desc(o, name); if (d && !d.configurable) return; N.define(o, name, { configurable: true, get: stop, set: noop }); }); },
'abort-on-property-write'(path) { within(path, (o, name) => { delete o[name]; try { N.define(o, name, { configurable: true, get: () => undefined, set: stop }); } catch (e) { } }); },
'abort-current-script'(path, needle, context) {
const t = tester(needle), c = context ? tester(context) : null, me = D.currentScript;
const look = () => { const s = D.currentScript; if (!s || s === me || !(s instanceof HTMLScriptElement)) return; if (s.src && c && !c(s.src)) return; if (s.src && !c) return; let x = s.textContent || ''; if (s.src) { if (!needle || t(s.src)) stop(); return; } if (t(x)) stop(); };
within(path, (o, name) => { const d = N.desc(o, name); if (d && !d.configurable) return; let v = o[name]; const g = d && d.get, st = d && d.set; N.define(o, name, { configurable: true, get() { look(); return g ? N.apply(g, this, []) : v; }, set(a) { look(); if (st) N.apply(st, this, [a]); else v = a; } }); });
},
'abort-on-stack-trace'(path, needle) {
const t = tester(needle), look = () => { const s = (new Error().stack || '').split('\n').slice(2).join('\n'); if (t(s) || needle && /inlineScript/.test(needle) && s.includes(location.href)) stop(); };
within(path, (o, name) => { const d = N.desc(o, name); if (d && !d.configurable) return; let v = o[name]; N.define(o, name, { configurable: true, get() { look(); return v; }, set(a) { look(); v = a; } }); });
},
'remove-node-text'(kind, needle) {
const k = tester(/^\//.test(kind) ? kind : '/^' + esc(kind) + '$/i'), t = tester(needle), me = D.currentScript;
const see = n => { if (n === me || !k(n.nodeName)) return; const s = n.textContent; if (s && t(s)) n.textContent = ''; };
const o = new MutationObserver(l => { for (const m of l) for (const n of m.addedNodes) see(n); });
o.observe(D, { childList: true, subtree: true });
if (D.documentElement) for (const n of D.querySelectorAll('script,style')) see(n);
stage(() => N.timeout(() => o.disconnect(), 5000), 'complete');
},
'prevent-window-open'(p, delay, decoy) {
if (p === '1' || p === '0') { const flip = p === '0'; p = delay ? (flip ? '!' : '') + delay : ''; }
const t = tester(p);
wrap('open', (f, x, a) => {
if (!t(a.join(' '))) return N.apply(f, x, a);
if (decoy === undefined && !/^\d+$/.test(delay || '')) return null;
const w = D.createElement(decoy === 'obj' ? 'object' : 'iframe');
w.style.setProperty('display', 'none', 'important');
D.body && D.body.appendChild(w);
N.timeout(() => w.remove(), (parseInt(delay, 10) || 1) * 1000);
return w.contentWindow || W;
});
},
'prevent-setTimeout'(needle, delay) { hold('setTimeout', needle, delay); },
'prevent-setInterval'(needle, delay) { hold('setInterval', needle, delay); },
'prevent-requestAnimationFrame'(needle) { const t = tester(needle); wrap('requestAnimationFrame', (f, x, a) => N.apply(f, x, needle && t(source(a[0])) ? [noop] : a)); },
'adjust-setTimeout'(needle, delay, by) { hurry('setTimeout', needle, delay, by); },
'adjust-setInterval'(needle, delay, by) { hurry('setInterval', needle, delay, by); },
'prevent-addEventListener'(type, needle) {
const k = tester(type), t = tester(needle);
const go = (f, x, a) => { let hit = false; try { hit = !!(type || needle) && k(String(a[0])) && t(a[1] && typeof a[1] === 'object' && a[1].handleEvent ? source(a[1].handleEvent) : source(a[1])); } catch (e) { } return hit ? undefined : N.apply(f, x, a); };
wrap('EventTarget.prototype.addEventListener', go);
},
'prevent-fetch'(want, body, type) { if (!want) return; const w = words(want); wrap('fetch', (f, x, a) => fits(w, asked(a)) ? Promise.resolve(answer(fakeText(body), null, /^(basic|cors|opaque|default|error)$/.test(type || '') ? type : 'basic')) : N.apply(f, x, a)); },
'prevent-xhr'(want, body) {
if (!want) return;
const w = words(want), hit = new WeakMap();
wrap('XMLHttpRequest.prototype.open', (f, x, a) => { if (fits(w, { method: a[0], url: String(a[1]) })) hit.set(x, String(a[1])); return N.apply(f, x, a); });
wrap('XMLHttpRequest.prototype.send', (f, x, a) => {
const url = hit.get(x);
if (url === undefined) return N.apply(f, x, a);
const s = fakeText(body);
let r = s;
try { if (x.responseType === 'json') r = s ? N.JSONparse(s) : {}; else if (x.responseType === 'arraybuffer') r = new ArrayBuffer(0); else if (x.responseType === 'blob') r = new Blob([]); else if (x.responseType === 'document') r = new DOMParser().parseFromString('', 'text/html'); } catch (e) { }
const set = o => { for (const k in o) N.define(x, k, { configurable: true, value: o[k] }); };
set({ readyState: 4, status: 200, statusText: 'OK', response: r, responseURL: url });
if (x.responseType === '' || x.responseType === 'text') set({ responseText: s });
N.timeout(() => { for (const e of ['readystatechange', 'load', 'loadend']) x.dispatchEvent(e === 'readystatechange' ? new Event(e) : new ProgressEvent(e)); }, 1);
});
},
'noeval-if'(needle) { const t = tester(needle); wrap('eval', (f, x, a) => needle && t(String(a[0])) ? undefined : N.apply(f, x, a)); },
noeval() { wrap('eval', () => undefined); },
'json-prune'(cut, need, ...more) {
const c = paths(cut), n = paths(need), st = named(more).stackToMatch || (more.length === 1 ? more[0] : ''), t = st ? tester(st) : null;
const go = o => { if (!t || t(new Error().stack || '')) prune(o, c, n); return o; };
if (!c.length) return;
wrap('JSON.parse', (f, x, a) => go(N.apply(f, x, a)));
wrap('Response.prototype.json', (f, x, a) => N.apply(f, x, a).then(go));
},
'json-prune-fetch-response'(cut, need, ...more) { const c = paths(cut), n = paths(need), w = words(named(more).propsToMatch || ''); onFetch(r => fits(w, r), asJson(o => prune(o, c, n))); },
'json-prune-xhr-response'(cut, need, ...more) { const c = paths(cut), n = paths(need), w = words(named(more).propsToMatch || ''); onXhr(r => fits(w, r), asJson(o => prune(o, c, n))); },
'replace-fetch-response'(from, to, want) { const p = pattern(from), w = words(want || ''); onFetch(r => fits(w, r), s => s.replace(p, to || '')); },
'replace-xhr-response'(from, to, want) { const p = pattern(from), w = words(want || ''); onXhr(r => fits(w, r), (s, type) => typeof s === 'string' ? s.replace(p, to || '') : type === 'json' && s ? N.JSONparse(N.JSONwrite(s).replace(p, to || '')) : s); },
'json-edit'(q) { const go = query(q); wrap('JSON.parse', (f, x, a) => { const o = N.apply(f, x, a); try { go(o); } catch (e) { } return o; }); },
'json-edit-fetch-response'(q, ...more) { const go = query(q), w = words(named(more).propsToMatch || ''); onFetch(r => fits(w, r), asJson(o => go(o))); },
'json-edit-xhr-response'(q, ...more) { const go = query(q), w = words(named(more).propsToMatch || ''); onXhr(r => fits(w, r), asJson(o => go(o))); },
'jsonl-edit-xhr-response'(q, ...more) { const go = query(q), w = words(named(more).propsToMatch || ''); onXhr(r => fits(w, r), s => typeof s === 'string' ? s.split('\n').map(l => { try { const o = N.JSONparse(l); return go(o) ? N.JSONwrite(o) : l; } catch (e) { return l; } }).join('\n') : s); },
'json-edit-fetch-request'(q, ...more) { const go = query(q), w = words(named(more).propsToMatch || ''); wrap('fetch', (f, x, a) => { try { if (a[1] && typeof a[1].body === 'string' && fits(w, asked(a))) { const o = N.JSONparse(a[1].body); if (go(o)) a[1] = Object.assign({}, a[1], { body: N.JSONwrite(o) }); } } catch (e) { } return N.apply(f, x, a); }); },
'edit-inbound-object'(path, at, q) {
const go = query(q), i = parseInt(at, 10) || 0;
wrap(path, (f, x, a) => { try { if (a[i] && typeof a[i] === 'object') tube.around(a[i], go); } catch (e) { } return N.apply(f, x, a); });
},
'replace-argument'(path, at, value, ...more) {
const v = argument(value), t = named(more).condition ? tester(named(more).condition) : null;
if (!v) return;
const go = (f, x, a) => { try { if (at === 'this') { if (!t || t(String(x))) x = v(x); } else { const i = +at < 0 ? a.length + +at : +at; if (!t || t(String(a[i]))) a[i] = v(a[i]); } } catch (e) { } return a; };
const p = find(path);
if (!p || typeof p[0][p[1]] !== 'function') return;
wrap(path, (f, x, a) => { let y = x; if (at === 'this') { try { if (!t || t(String(x))) y = v(x); } catch (e) { } } else go(f, x, a); return N.apply(f, y, a); }, (f, a, n) => { if (at !== 'this') go(f, null, a); return Reflect.construct(f, a, n); });
},
'replace-outbound-text'(path, from, to, ...more) { const p = pattern(from), t = named(more).condition ? tester(named(more).condition) : null; wrap(path, (f, x, a) => { const r = N.apply(f, x, a); return typeof r === 'string' && (!t || t(r)) ? r.replace(p, to || '') : r; }); },
'suppress-native-method'(sign, how, stack) {
const m = /^([\w.]+)\((.*)\)$/.exec(sign || ''), path = m ? m[1] : (sign || '').split('|')[0].trim(), tests = (m ? m[2].split(',') : (sign || '').split('|').slice(1)).map(s => { s = s.trim().replace(/^['""]|['""]$/g, ''); return s && s !== '*' ? tester(s) : null; }), st = stack ? tester(stack) : null;
if (!path) return;
wrap(path, (f, x, a) => { if (tests.every((t, i) => !t || i < a.length && t(typeof a[i] === 'function' ? source(a[i]) : typeof a[i] === 'object' ? (() => { try { return N.JSONwrite(a[i]); } catch (e) { return ''; } })() : String(a[i]))) && (!st || st(new Error().stack || ''))) { if (how === 'abort') stop(); if (how === 'debug') return N.apply(f, x, a); return undefined; } return N.apply(f, x, a); });
},
'prevent-dom-bypass'(path, target) {
wrap(path, (f, x, a) => {
const r = N.apply(f, x, a);
try { for (const e of a) { if (!(e instanceof HTMLIFrameElement) || !e.contentWindow) continue; const w = e.contentWindow; if (target) { const p = target.split('.'); let from = W, to = w; while (p.length > 1) { const n = p.shift(); from = from[n]; to = to[n]; } to[p[0]] = from[p[0]]; } else N.define(e, 'contentWindow', { value: W }); } } catch (e) { }
return r;
});
},
'xml-prune'(cut, need, want) {
const w = words(want || ''), go = s => { if (typeof s !== 'string' || !/^\s*</.test(s)) return s; const d = new DOMParser().parseFromString(s, 'text/xml'); if (d.querySelector('parsererror') || need && !d.querySelector(need)) return s; const x = /^xpath\((.+)\)$/.exec(cut), l = []; if (x) { const r = d.evaluate(x[1], d, null, 6, null); for (let i = 0; i < r.snapshotLength; i++) l.push(r.snapshotItem(i)); } else l.push(...d.querySelectorAll(cut)); if (!l.length) return s; for (const n of l) n.nodeType === 2 ? n.ownerElement.removeAttribute(n.nodeName) : n.remove(); return new XMLSerializer().serializeToString(d); };
onFetch(r => fits(w, r), go); onXhr(r => fits(w, r), go);
},
'm3u-prune'(cut, want) {
const w = words(want || ''), multi = /^\/.*\/[a-z]*$/.test(cut) && /\\n|\[\\s\\S\]/.test(cut), t = tester(cut);
const go = s => { if (typeof s !== 'string' || !/^\s*#EXTM3U/.test(s)) return s; if (multi) return s.replace(pattern(cut.replace(/\/([a-z]*)$/, (m, f) => '/' + (f.includes('g') ? f : f + 'g'))), ''); const l = s.split(/\r?\n/), out = []; for (let i = 0; i < l.length; i++) { if (/^#EXTINF/.test(l[i]) && i + 1 < l.length && t(l[i + 1])) { i++; if (/^#EXT-X-DISCONTINUITY/.test(l[i + 1] || '')) i++; continue; } if (!/^#/.test(l[i]) && t(l[i]) && cut) continue; out.push(l[i]); } return out.join('\n'); };
onFetch(r => fits(w, r), go); onXhr(r => fits(w, r), go);
},
'remove-attr'(names, where, when) { const l = names.split(/\s*\|\s*/), sel = where || l.map(n => '[' + CSS.escape(n) + ']').join(','), go = () => { try { for (const e of D.querySelectorAll(sel)) for (const n of l) if (e.hasAttribute(n)) e.removeAttribute(n); } catch (e) { } }; stage(() => watch(go, /stay/.test(when || '') || !/complete/.test(when || '')), /complete/.test(when || '') ? 'complete' : /asap/.test(when || '') ? 'loading' : 'interactive'); },
'remove-class'(names, where, when) { const l = names.split(/\s*\|\s*/), sel = where || l.map(n => '.' + CSS.escape(n)).join(','), go = () => { try { for (const e of D.querySelectorAll(sel)) e.classList.remove(...l); } catch (e) { } }; stage(() => watch(go, /stay/.test(when || '') || !/complete/.test(when || '')), /complete/.test(when || '') ? 'complete' : 'interactive'); },
'set-attr'(sel, name, value) { if (!/^(\d{1,5}|true|false|\[[\w-]+\]|)$/.test(value || '') || /^on/i.test(name)) return; const go = () => { try { for (const e of D.querySelectorAll(sel)) { const m = /^\[(.+)\]$/.exec(value || ''), v = m ? e.getAttribute(m[1]) || '' : value || ''; if (e.getAttribute(name) !== v && !(m && /^\s*javascript:/i.test(v))) e.setAttribute(name, v); } } catch (e) { } }; stage(() => watch(go), 'interactive'); },
'set-local-storage-item'(k, v) { store('localStorage', k, v); },
'set-session-storage-item'(k, v) { store('sessionStorage', k, v); },
'remove-cookie'(needle) {
const t = tester(needle), go = () => { for (const c of D.cookie.split(';')) { const n = c.split('=')[0].trim(); if (!n || !t(n)) continue; const end = '; expires=Thu, 01 Jan 1970 00:00:00 GMT', p = location.hostname.split('.'); for (let d = ''; ;) { D.cookie = n + '=' + d + end; D.cookie = n + '=' + d + '; path=/' + end; if (!p.length) break; d = '; domain=' + p.join('.'); p.shift(); } } };
try { go(); W.addEventListener('beforeunload', go); stage(go, 'complete'); } catch (e) { }
},
'set-cookie'(name, value, path) { if (!/^(\d{1,5}|yes|no|y|n|t|f|true|false|on|off|ok|accept(ed)?|reject(ed)?|allow(ed)?|den(y|ied)|necessary|required|essential|enabled?|disabled?|hidden?|hide|granted|closed?|dismiss(ed)?|done|checked|none|all|unknown)$/i.test(value)) return; try { D.cookie = encodeURIComponent(name) + '=' + value + '; path=' + (path && path !== 'none' ? path : '/'); } catch (e) { } },
nowebrtc() { for (const n of ['RTCPeerConnection', 'webkitRTCPeerConnection']) if (n in W) { const P = function () { }; P.prototype = { close: noop, createDataChannel: noop, createOffer: noop, setRemoteDescription: noop, toString: () => '[object RTCPeerConnection]' }; W[n] = P; } },
'href-sanitizer'(sel, from) {
const src = from || 'text', go = () => { try { for (const a of D.querySelectorAll(sel)) { if (a.localName !== 'a') continue; let v = ''; const at = /^\[(.+)\]$/.exec(src), q = /^\?(.+?)(?:\s.*)?$/.exec(src); if (at) v = a.getAttribute(at[1]) || ''; else if (q) { try { v = new URL(a.href).searchParams.get(q[1]) || ''; if (/-base64/.test(src)) v = atob(v); } catch (e) { } } else v = (a.textContent || '').replace(/^[^\x21-\x7e]+/, '').replace(/\u2026.*$/, ''); try { const u = new URL(v); if (/^https?:$/.test(u.protocol) && a.href !== u.href) a.href = u.href; } catch (e) { } } } catch (e) { } };
stage(() => watch(go), 'interactive');
},
'disable-newtab-links'() { D.addEventListener('click', e => { const a = e.target && e.target.closest && e.target.closest('a[target]'); if (a && a.target !== '_self') e.preventDefault(); }, true); },
'prevent-refresh'() { stage(() => { for (const m of D.querySelectorAll('meta[http-equiv=""refresh"" i][content]')) { const s = parseFloat(m.getAttribute('content')); if (s > 1) W.stop(); } }, 'interactive'); },
'prevent-innerHTML'(sel, needle) { const d = N.desc(Element.prototype, 'innerHTML'), t = tester(needle); if (d) N.define(Element.prototype, 'innerHTML', { configurable: true, enumerable: true, get: d.get, set(v) { let hit = false; try { hit = (!sel || this.matches(sel)) && t(String(v)); } catch (e) { } if (!hit) N.apply(d.set, this, [v]); } }); },
'prevent-bab'() { const re = /babasbm|\bblockadblock\b|_bab/i; wrap('setTimeout', (f, x, a) => typeof a[0] === 'string' && re.test(a[0]) ? undefined : N.apply(f, x, a)); let b; try { N.define(W, 'adsbygoogle_status', { configurable: true, get: () => b, set: v => b = v }); } catch (e) { } },
'prevent-fab'() { const F = function () { this.onDetected = this.on = this.check = this.clearEvent = this.setOption = this.emitEvent = () => this; this.onNotDetected = f => { if (typeof f === 'function') f(); return this; }; }; for (const n of ['FuckAdBlock', 'BlockAdBlock', 'SniffAdBlock']) if (!W[n]) W[n] = F; const i = new F(); for (const n of ['fuckAdBlock', 'blockAdBlock', 'sniffAdBlock']) if (!W[n]) W[n] = i; },
'popads-dummy'() { for (const n of ['PopAds', 'popns']) { delete W[n]; try { N.define(W, n, { value: {} }); } catch (e) { } } },
'popads.net'() { for (const n of ['PopAds', 'popns']) try { N.define(W, n, { get: stop, set: stop }); } catch (e) { } },
'alert-buster'() { W.alert = noop; },
'spoof-css'(sel, ...more) { const w = {}; for (let i = 0; i + 1 < more.length; i += 2) w[more[i].replace(/[A-Z]/g, c => '-' + c.toLowerCase())] = more[i + 1]; wrap('getComputedStyle', (f, x, a) => { const s = N.apply(f, x, a); try { if (!a[0].matches(sel)) return s; } catch (e) { return s; } return new Proxy(s, { get(t, p) { const k = String(p).replace(/[A-Z]/g, c => '-' + c.toLowerCase()); if (k in w) return w[k]; if (p === 'getPropertyValue') return n => n in w ? w[n] : t.getPropertyValue(n); const v = t[p]; return typeof v === 'function' ? v.bind(t) : v; } }); }); },
'window-close-if'(p) { const t = tester(p); if (t(location.pathname + location.search)) stage(() => W.close(), 'interactive'); },
'click-element'(list, extra, delay) { const l = (list || '').split(/\s*,\s*(?![^(]*\))/); let i = 0; const go = () => { while (i < l.length) { let e = null; try { e = D.querySelector(l[i]); } catch (x) { } if (!e) return; i++; e.click(); } }; if (extra) return; stage(() => N.timeout(() => watch(go), parseInt(delay, 10) || 1), 'interactive'); }
};
const hold = (name, needle, delay) => {
if (!needle && !delay) return;
const t = tester(needle), m = /^(!?)(\d+)?(?:-(\d+)?)?$/.exec(delay || ''), span = /-/.test(delay || ''), d = m && delay ? v => { const n = +v || 0, a = m[2] === undefined ? 0 : +m[2], b = m[3] === undefined ? Infinity : +m[3], hit = span ? n >= a && n <= b : n === a; return m[1] ? !hit : hit; } : () => true;
wrap(name, (f, x, a) => N.apply(f, x, t(source(a[0])) && d(a[1]) ? [noop, a[1]] : a));
};
const hurry = (name, needle, delay, by) => { const t = tester(needle), d = delay === '*' ? null : parseInt(delay, 10) || 1000, b = Math.min(50, Math.max(.001, parseFloat(by) || .05)); wrap(name, (f, x, a) => { if ((d === null || a[1] === d) && t(source(a[0]))) a[1] = a[1] * b; return N.apply(f, x, a); }); };
const argument = s => { let m = /^repl:(\/.+?[^\\]\/)(.*)\/([a-z]*)$/.exec(s || ''); if (m) { const p = pattern(m[1] + m[3]); return v => typeof v === 'string' || v instanceof String ? String(v).replace(p, m[2]) : v; } m = /^add:(-?\d+(\.\d+)?)$/.exec(s || ''); if (m) return v => +v + +m[1]; m = /^json:(.+)$/.exec(s || ''); if (m) { try { const o = N.JSONparse(m[1]); return () => o; } catch (e) { return null; } } const c = constant(s || 'undefined'); return c ? () => c.v : typeof s === 'string' && s.length < 200 ? () => s : null; };
const store = (where, k, v) => { try { if (v === '$remove$') { const t = tester(k); for (const n of Object.keys(W[where])) if (t(n)) W[where].removeItem(n); return; } const c = constant(v); if (c || v === '$now$') W[where].setItem(k, v === '$now$' ? Date.now() : v === 'emptyArr' ? '[]' : v === 'emptyObj' ? '{}' : v === ""''"" ? '' : v); } catch (e) { } };

const tube = {
marks: mine.marks || [], step: 0,
around(o, go) {
const c = o.context && o.context.client, m = this.marks[this.step];
if (!c || typeof c.userAgent !== 'string' || !this.marks.length) return go(o);
if (!m) return;
const ua = c.userAgent, premium = this.paid();
if (premium) return;
c.userAgent = ua.replace(/(Mozilla\/5\.0 \([^)]+)/, '$1; ' + m);
try { go(o); } finally { c.userAgent = ua; }
},
paid() { try { return /PREMIUM/.test(((((((W.ytInitialData || {}).topbar || {}).desktopTopbarRenderer || {}).logo || {}).topbarLogoRenderer || {}).iconImage || {}).iconType || ''); } catch (e) { return false; } },
guard() {
if (!this.marks.length) return;
let id = '', since = 0, tried = 0;
W.setInterval(() => {
const p = D.getElementById('movie_player');
if (!p || !p.getPlayerState || !/^\/(watch|embed|live)/.test(location.pathname)) { since = 0; return; }
let v = '', stuck = false;
try { v = (p.getVideoData() || {}).video_id || ''; const s = p.getPlayerState(); stuck = !!v && (s === 3 || s === -1) && p.getVideoLoadedFraction() === 0 && p.getCurrentTime() < 1 || !!v && ((p.getPlayerResponse() || {}).playabilityStatus || {}).status === 'UNPLAYABLE' && this.step < this.marks.length; } catch (e) { return; }
if (v !== id) { id = v; since = 0; tried = 0; }
if (!stuck || D.hidden && !since) { since = 0; return; }
if (!since) { since = Date.now(); return; }
if (Date.now() - since < 7000 || tried > this.marks.length) return;
since = 0; tried++; this.step++;
try { p.loadVideoById(id, p.getCurrentTime() || 0); } catch (e) { }
}, 1000);
}
};

const alias = mine.a || {};
for (const [name, ...args] of mine.js || []) { const f = H[name]; if (f) try { f(...args); } catch (e) { } }
if (tube.marks.length) stage(() => tube.guard(), 'interactive');

const sheet = (rules) => {
if (!rules.length) return;
let s;
try { s = new CSSStyleSheet(); for (const r of rules) try { s.insertRule(r, s.cssRules.length); } catch (e) { } } catch (e) { return; }
const put = () => { try { if (![...D.adoptedStyleSheets].includes(s)) D.adoptedStyleSheets = [...D.adoptedStyleSheets, s]; } catch (e) { } };
put(); stage(put, 'interactive'); stage(put, 'complete'); N.timeout(put, 4000);
};
sheet((mine.css || []).map(c => c.indexOf('\u0001') > 0 ? c.replace('\u0001', '{') + '}' : c + '{display:none!important}'));

if (mine.proc && mine.proc.length) {
const mark = mine.k + 'p', ops = 'has-text|contains|-abp-contains|-abp-has|upward|nth-ancestor|matches-css-before|matches-css-after|matches-css|matches-path|matches-attr|matches-media|matches-prop|min-text-length|others|xpath|watch-attr|remove-attr|remove-class|remove|style';
const cut = s => {
const l = [], re = new RegExp(':(' + ops + ')\\(', 'g');
let at = 0, m;
while ((m = re.exec(s))) {
let d = 1, i = re.lastIndex, q = '';
if (nested(s, m.index)) continue;
for (; i < s.length && d; i++) { const c = s[i]; if (c === '\\') { i++; continue; } if (q) { if (c === q) q = ''; } else if (c === '/' && (i === re.lastIndex)) { const e = /^\/(?:\\.|\[(?:\\.|[^\]\\])*\]|[^/\\])+\/[a-z]*(?=[),])/.exec(s.slice(i)); if (e) { i += e[0].length - 1; } } else if ((c === '""' || c === ""'"") && !/text|contains/.test(m[1])) q = c; else if (c === '(') d++; else if (c === ')') d--; }
if (m.index > at) l.push(['css', s.slice(at, m.index)]);
l.push([m[1], s.slice(re.lastIndex, i - 1).trim()]);
at = re.lastIndex = i;
}
if (at < s.length) l.push(['css', s.slice(at)]);
return l;
};
const nested = (s, to) => { let d = 0; for (let i = 0; i < to; i++) { if (s[i] === '\\') { i++; continue; } if (s[i] === '(') d++; else if (s[i] === ')') d--; } return d > 0; };
const under = (e, sel) => { const t = sel.trim(); if (/^[>+~]/.test(t)) { const p = e.parentElement; if (!p) return []; try { if (t[0] === '>') return [...e.querySelectorAll(':scope ' + t)]; const k = 'k' + Math.random().toString(36).slice(2); e.setAttribute(k, ''); const r = [...p.querySelectorAll('[' + k + ']' + t)]; e.removeAttribute(k); return r; } catch (x) { return []; } } try { return /^\s/.test(sel) ? [...e.querySelectorAll(t)] : e.matches(t.startsWith(':') || /^[.#[]/.test(t) ? '*' + t : t) ? [e] : []; } catch (x) { return []; } };
const plans = mine.proc.map(s => { try { return cut(s); } catch (e) { return null; } }).filter(Boolean);
const css = (e, a, side) => { const i = a.indexOf(':'), k = a.slice(0, i).trim(), v = W.getComputedStyle(e, side || null).getPropertyValue(k), w = a.slice(i + 1).trim(); return /^\/.+\/[a-z]*$/.test(w) ? tester(w)(v) : v === w; };
const go = plan => {
let set = null, act = null;
for (const [op, a] of plan) {
if (op === 'css') { set = set ? set.flatMap(e => under(e, a)) : [...D.querySelectorAll(a)]; }
else if (op === 'matches-path') { if (!tester(a)(location.pathname + location.search)) return; if (!set) set = null; }
else if (op === 'matches-media') { if (!W.matchMedia(a).matches) return; }
else if (op === 'xpath') { const out = []; for (const e of set || [D]) { const r = D.evaluate(a.replace(/^['""]|['""]$/g, ''), e, null, 7, null); for (let i = 0; i < r.snapshotLength; i++) if (r.snapshotItem(i).nodeType === 1) out.push(r.snapshotItem(i)); } set = out; }
else if (op === 'remove' || op === 'style' || op === 'remove-attr' || op === 'remove-class') act = [op, a];
else {
if (!set) set = [...D.querySelectorAll('*')];
if (/contains|has-text/.test(op)) { const t = tester(a.replace(/^(['""])(.*)\1$/, '$2')); set = set.filter(e => t(e.textContent || '')); }
else if (op === '-abp-has') set = set.filter(e => { try { return !!e.querySelector(/^\s*[>+~]/.test(a) ? ':scope' + a : a); } catch (x) { return false; } });
else if (op === 'upward' || op === 'nth-ancestor') set = set.map(e => { if (/^\d+$/.test(a)) { for (let n = +a; n > 0 && e; n--) e = e.parentElement; return e; } return e.parentElement && e.parentElement.closest(a); }).filter(Boolean);
else if (op === 'matches-css') set = set.filter(e => css(e, a)); else if (op === 'matches-css-before') set = set.filter(e => css(e, a, '::before')); else if (op === 'matches-css-after') set = set.filter(e => css(e, a, '::after'));
else if (op === 'matches-attr') { const m = /^""?(.+?)""?(?:=""?(.*?)""?)?$/.exec(a), n = tester(m[1]), v = tester(m[2]); set = set.filter(e => [...e.attributes].some(x => n(x.name) && v(x.value))); }
else if (op === 'min-text-length') set = set.filter(e => (e.textContent || '').length >= +a);
else if (op === 'others') { const keep = new Set(); for (const e of set) for (let p = e; p; p = p.parentElement) keep.add(p); const out = []; for (const e of keep) if (e.parentElement) for (const s of e.parentElement.children) if (!keep.has(s) && !/^(SCRIPT|STYLE|HEAD|LINK)$/.test(s.nodeName) && !set.some(x => x.contains(s))) out.push(s); set = out; }
else if (op !== 'watch-attr') return;
}
if (set && !set.length) return;
}
for (const e of new Set(set || [])) {
if (!act) { if (!e.hasAttribute(mark)) e.setAttribute(mark, ''); }
else if (act[0] === 'remove') e.remove();
else if (act[0] === 'style') { const v = act[1]; if (!e.__s || e.__s !== v) { for (const d of v.split(';')) { const i = d.indexOf(':'); if (i > 0) e.style.setProperty(d.slice(0, i).trim(), d.slice(i + 1).replace(/!\s*important/, '').trim(), 'important'); } } }
else if (act[0] === 'remove-attr') { const t = tester(/^\//.test(act[1]) ? act[1] : '/^' + esc(act[1]) + '$/'); for (const x of [...e.attributes]) if (t(x.name)) e.removeAttribute(x.name); }
else { const t = tester(/^\//.test(act[1]) ? act[1] : '/^' + esc(act[1]) + '$/'); for (const c of [...e.classList]) if (t(c)) e.classList.remove(c); }
}
};
sheet(['[' + mark + ']{display:none!important}']);
let slow = 0;
stage(() => watch(() => { if (slow > 40) return; const t = performance.now(); for (const p of plans) try { go(p); } catch (e) { } if (performance.now() - t > 40) slow++; }), 'interactive');
}
})";

        public const string Rest = @"(function (key, names, longer, bare, skip) {
'use strict';
if (window[key + 'g'] || !document.body) return 0;
try { Object.defineProperty(window, key + 'g', { value: 1 }); } catch (e) { return 0; }
const D = document, off = new Set(skip), mark = key + 'h', all = new Set(names.split('\n')), more = new Map(), site = location.hostname.split('.').slice(-2).join('.');
for (const l of longer.split('\n')) { const i = l.indexOf('\t'); if (i > 0) { const k = l.slice(0, i), s = l.slice(i + 1); if (!off.has(s)) (more.get(k) || more.set(k, []).get(k)).push(s); } }
for (const s of off) all.delete(s);
const wide = bare.split('\n').filter(s => s && !off.has(s));
const s = new CSSStyleSheet();
s.insertRule('[' + mark + ']{display:none!important}');
D.adoptedStyleSheets = [...D.adoptedStyleSheets, s];
const own = u => { try { const h = new URL(u, location.href).hostname; return h === location.hostname || h.endsWith('.' + site) || h === site; } catch (e) { return false; } };
const known = e => /^(google_ads|div-gpt-ad|adfox_|taboola-|outbrain|ad-slot-)/.test(e.id || '') || e.localName === 'ins' && /adsbygoogle/.test(e.className);
const holds = e => {
if (known(e)) return false;
let other = false;
for (const n of [e, ...e.querySelectorAll('img,iframe,video,source,embed,object')].slice(0, 60)) {
const u = n.currentSrc || n.src || n.data || '';
if (n.srcdoc) { other = true; continue; }
if (!/^https?:/.test(u)) continue;
if (own(u) && !(n.localName === 'img' && n.naturalWidth > 0 && n.naturalWidth < 8)) return true;
other = true;
}
if (other) return false;
const t = (e.textContent || '').replace(/\s+/g, ' ').trim();
return t.length >= 30 && t.split(' ').length >= 5 || !!e.querySelector('input:not([type=hidden]),textarea,select,form,video,canvas');
};
const seen = new Set(), tested = new WeakMap();
const hide = sel => {
let l;
try { l = D.querySelectorAll(sel); } catch (e) { return; }
for (const e of l) {
if (e === D.body || e === D.documentElement || e.hasAttribute(mark)) continue;
const n = tested.get(e) || 0;
if (n > 6) continue;
tested.set(e, n + 1);
if (!holds(e)) e.setAttribute(mark, '');
}
};
const live = new Set();
const learn = root => {
const add = n => { if (seen.has(n)) return; seen.add(n); if (all.has(n)) live.add(n[0] + CSS.escape(n.slice(1))); const m = more.get(n); if (m) for (const x of m) live.add(x); };
const one = e => { if (e.id && typeof e.id === 'string') add('#' + e.id); if (e.classList) for (const c of e.classList) add('.' + c); };
if (root.nodeType === 1) one(root);
if (root.querySelectorAll) for (const e of root.querySelectorAll('[id],[class]')) one(e);
};
const pass = () => { for (const x of live) hide(x); };
learn(D.documentElement);
pass();
if (wide.length) { const go = () => { for (let i = 0; i < wide.length; i += 60) { const part = wide.slice(i, i + 60); let any = false; try { any = !!D.querySelector(part.join(',')); } catch (e) { any = true; } if (any) for (const x of part) hide(x); } }; go(); setTimeout(go, 1500); setTimeout(go, 5000); }
let due = 0, fresh = [], rounds = 0;
new MutationObserver(l => {
for (const m of l) { if (m.type === 'attributes') fresh.push(m.target); else for (const n of m.addedNodes) if (n.nodeType === 1) fresh.push(n); }
if (due || !fresh.length) return;
due = setTimeout(() => { due = 0; const f = fresh; fresh = []; if (++rounds > 4000) return; for (const n of f) if (n.isConnected) learn(n); pass(); }, rounds < 20 ? 50 : 250);
}).observe(D.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['class', 'id'] });
return D.querySelectorAll('[' + mark + ']').length;
})";
    }
}
