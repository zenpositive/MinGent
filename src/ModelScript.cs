namespace MinGent
{
    static class ModelScript
    {
        public const string Turn = @"(function () {
if (window.Model3d) return;
var still = window.matchMedia && matchMedia(""(prefers-reduced-motion: reduce)"").matches;
var bytes = function (s) { var b = atob(s), a = new Uint8Array(b.length); for (var i = 0; i < b.length; i++) a[i] = b.charCodeAt(i); return a.buffer; };
var mul = function (a, b) { var r = []; for (var c = 0; c < 4; c++) for (var i = 0; i < 4; i++) r.push(a[i] * b[c * 4] + a[4 + i] * b[c * 4 + 1] + a[8 + i] * b[c * 4 + 2] + a[12 + i] * b[c * 4 + 3]); return r; };
var VS = ""attribute vec3 p;attribute vec3 n;attribute vec4 k;uniform mat4 m,v;uniform vec3 lo,size;varying vec3 N,E;varying vec4 K;void main(){vec4 e=v*vec4(lo+p*size,1.);N=mat3(v[0].xyz,v[1].xyz,v[2].xyz)*n;E=e.xyz;K=k;gl_Position=m*e;}"";
var FS = ""precision mediump float;varying vec3 N,E;varying vec4 K;uniform vec3 own;vec3 lin(vec3 c){return c*c;}void main(){vec3 n=normalize(N),e=normalize(-E);if(dot(n,e)<0.)n=-n;vec3 c=lin(mix(own,K.rgb,K.a)),l=normalize(vec3(-.45,.75,.6)),f=normalize(vec3(.8,.15,.45));float d=max(dot(n,l),0.),g=max(dot(n,f),0.),up=.5+.5*n.y,s=pow(max(dot(n,normalize(l+e)),0.),38.),r=pow(1.-max(dot(n,e),0.),3.);vec3 o=c*(.17+.2*up+.78*d+.17*g)*(1.-.24*dot(c,vec3(.3,.6,.1)))+vec3(.075*s+.05*r*up);gl_FragColor=vec4(sqrt(o),1.);}"";
var SV = ""attribute vec2 p;uniform mat4 m,v;uniform vec4 at;uniform float y;varying vec2 u;void main(){u=p;gl_Position=m*v*vec4(at.x+p.x*at.z,y,at.y+p.y*at.w,1.);}"";
var SF = ""precision mediump float;varying vec2 u;uniform sampler2D t;uniform float a;void main(){gl_FragColor=vec4(0.,0.,0.,texture2D(t,u).a*a);}"";
var rgb = function (c) { var x = document.createElement(""canvas"").getContext(""2d""); x.fillStyle = ""#b4b8bd""; x.fillStyle = c; x.fillRect(0, 0, 1, 1); var d = x.getImageData(0, 0, 1, 1).data; return [d[0] / 255, d[1] / 255, d[2] / 255]; };
var show = function (canvas, d) {
var gl = canvas.getContext(""webgl"", { alpha: true, antialias: true, preserveDrawingBuffer: true }), flat = gl ? null : canvas.getContext(""2d"");
if (!gl && !flat) return;
var lo = d.lo, size = d.size, mid = [lo[0] + size[0] / 2, lo[1] + size[1] / 2, lo[2] + size[2] / 2], reach = Math.sqrt(size[0] * size[0] + size[1] * size[1] + size[2] * size[2]) / 2, round = Math.sqrt(size[0] * size[0] + size[2] * size[2]) / 2;
var first = (canvas.dataset.view || ""-32,18"").split("",""), yaw = first[0] * Math.PI / 180, tilt = (first[1] || 18) * Math.PI / 180, turning = gl && canvas.dataset.turn !== ""0"" && !still, speed = 0, held = false, seen = true, dirty = true, last = 0, shown = function () { return rgb(canvas.dataset.colour || canvas.dataset.color || ""#b4b8bd""); }, own = shown(), from = null, paint = 1, goal = null, near = 1;
var view = function (w, h) {
var cy = Math.cos(yaw), sy = Math.sin(yaw), cx = Math.cos(tilt), sx = Math.sin(tilt), f = 1 / Math.tan(.24), a = w / h, far = Math.max(round / a, size[1] / 2 * cx + round * Math.abs(sx)) * f * 1.05 / near + round * cx * .8;
var turn = [cy, sy * sx, -sy * cx, 0, 0, cx, sx, 0, sy, -cy * sx, cy * cx, 0, 0, 0, 0, 1], back = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -mid[0], -mid[1], -mid[2], 1], v = mul(turn, back);
v[14] -= far;
var n = Math.max(far - reach * 1.6, far * .02), z = far + reach * 2.4;
return { v: v, m: [f / a, 0, 0, 0, 0, f, 0, 0, 0, 0, (z + n) / (n - z), -1, 0, 0, 2 * z * n / (n - z), 0], far: far, f: f, a: a };
};
var draw;
if (gl) {
var make = function (a, b) { var p = gl.createProgram(); [[gl.VERTEX_SHADER, a], [gl.FRAGMENT_SHADER, b]].forEach(function (s) { var o = gl.createShader(s[0]); gl.shaderSource(o, s[1]); gl.compileShader(o); gl.attachShader(p, o); }); gl.linkProgram(p); return p; };
var body = make(VS, FS), under = make(SV, SF), u = function (p, n) { return gl.getUniformLocation(p, n); }, buf = function (kind, data) { var b = gl.createBuffer(); gl.bindBuffer(kind, b); gl.bufferData(kind, data, gl.STATIC_DRAW); return b; };
var wide = d.wide && gl.getExtension(""OES_element_index_uint""), verts = buf(gl.ARRAY_BUFFER, bytes(d.v)), list = d.wide ? new Uint32Array(bytes(d.i)) : new Uint16Array(bytes(d.i)), index = buf(gl.ELEMENT_ARRAY_BUFFER, list), quad = buf(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1])), tex = gl.createTexture();
gl.bindTexture(gl.TEXTURE_2D, tex);
gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
gl.texImage2D(gl.TEXTURE_2D, 0, gl.ALPHA, 64, 64, 0, gl.ALPHA, gl.UNSIGNED_BYTE, new Uint8Array(bytes(d.s)));
[[gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]].forEach(function (k) { gl.texParameteri(gl.TEXTURE_2D, k[0], k[1]); });
draw = function (w, h) {
var s = view(w, h);
gl.viewport(0, 0, w, h);
gl.clearColor(0, 0, 0, 0);
gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
gl.enable(gl.DEPTH_TEST);
if (canvas.dataset.shadow !== ""0"" && tilt > 0) {
gl.useProgram(under);
gl.enable(gl.BLEND);
gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
gl.depthMask(false);
gl.uniformMatrix4fv(u(under, ""m""), false, s.m); gl.uniformMatrix4fv(u(under, ""v""), false, s.v);
gl.uniform4fv(u(under, ""at""), d.at); gl.uniform1f(u(under, ""y""), lo[1]); gl.uniform1f(u(under, ""a""), .5 * Math.min(1, tilt * 6));
gl.bindBuffer(gl.ARRAY_BUFFER, quad);
gl.enableVertexAttribArray(0); gl.bindAttribLocation(under, 0, ""p"");
var q = gl.getAttribLocation(under, ""p"");
gl.enableVertexAttribArray(q); gl.vertexAttribPointer(q, 2, gl.FLOAT, false, 0, 0);
gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
gl.depthMask(true); gl.disable(gl.BLEND);
}
gl.useProgram(body);
gl.uniformMatrix4fv(u(body, ""m""), false, s.m); gl.uniformMatrix4fv(u(body, ""v""), false, s.v);
gl.uniform3fv(u(body, ""lo""), lo); gl.uniform3fv(u(body, ""size""), size); gl.uniform3fv(u(body, ""own""), own);
gl.bindBuffer(gl.ARRAY_BUFFER, verts);
[[""p"", 3, gl.UNSIGNED_SHORT, 0], [""n"", 3, gl.BYTE, 8], [""k"", 4, gl.UNSIGNED_BYTE, 12]].forEach(function (a) { var at = gl.getAttribLocation(body, a[0]); gl.enableVertexAttribArray(at); gl.vertexAttribPointer(at, a[1], a[2], true, 16, a[3]); });
gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, index);
gl.drawElements(gl.TRIANGLES, list.length, d.wide ? gl.UNSIGNED_INT : gl.UNSIGNED_SHORT, 0);
};
canvas.addEventListener(""webglcontextlost"", function (e) { e.preventDefault(); draw = function () { }; });
} else {
var V = new DataView(bytes(d.v)), I = d.wide ? new Uint32Array(bytes(d.i)) : new Uint16Array(bytes(d.i)), N = V.byteLength / 16;
draw = function (w, h) {
var s = view(w, h), P = new Float32Array(N * 3), T = [], i;
for (i = 0; i < N; i++) {
var x = lo[0] + V.getUint16(i * 16, true) / 65535 * size[0], y = lo[1] + V.getUint16(i * 16 + 2, true) / 65535 * size[1], z = lo[2] + V.getUint16(i * 16 + 4, true) / 65535 * size[2], v = s.v, Z = -(v[2] * x + v[6] * y + v[10] * z + v[14]);
P[i * 3] = w / 2 + (v[0] * x + v[4] * y + v[8] * z + v[12]) * s.f / s.a / Z * w / 2; P[i * 3 + 1] = h / 2 - (v[1] * x + v[5] * y + v[9] * z + v[13]) * s.f / Z * h / 2; P[i * 3 + 2] = Z;
}
for (i = 0; i < I.length; i += 3) { var a = I[i] * 3, b = I[i + 1] * 3, c = I[i + 2] * 3; if ((P[b] - P[a]) * (P[c + 1] - P[a + 1]) - (P[b + 1] - P[a + 1]) * (P[c] - P[a]) < 0) T.push([P[a + 2] + P[b + 2] + P[c + 2], i]); }
T.sort(function (a, b) { return b[0] - a[0]; });
flat.clearRect(0, 0, w, h);
flat.lineWidth = .7;
T.forEach(function (t) {
var g = 0, white = Math.sqrt(1 - .24 * (.3 * own[0] * own[0] + .6 * own[1] * own[1] + .1 * own[2] * own[2])), k = I[t[1]] * 16, v = s.v, n = [V.getInt8(k + 8) / 127, V.getInt8(k + 9) / 127, V.getInt8(k + 10) / 127], q = V.getUint8(k + 15) / 255;
var e = [v[0] * n[0] + v[4] * n[1] + v[8] * n[2], v[1] * n[0] + v[5] * n[1] + v[9] * n[2], v[2] * n[0] + v[6] * n[1] + v[10] * n[2]];
g = white * Math.sqrt(.17 + .1 * (1 + e[1]) + .78 * Math.max(0, -.42 * e[0] + .7 * e[1] + .56 * e[2]) + .17 * Math.max(0, .86 * e[0] + .16 * e[1] + .48 * e[2]));
flat.fillStyle = flat.strokeStyle = ""rgb("" + [0, 1, 2].map(function (j) { return Math.min(255, Math.round((own[j] * (1 - q) + V.getUint8(k + 12 + j) / 255 * q) * g * 255)); }) + "")"";
flat.beginPath();
for (var j = 0; j < 3; j++) flat.lineTo(P[I[t[1] + j] * 3], P[I[t[1] + j] * 3 + 1]);
flat.closePath(); flat.fill(); flat.stroke();
});
};
}
var fit = function () { var r = Math.min(2, window.devicePixelRatio || 1), w = Math.round(canvas.clientWidth * r), h = Math.round(canvas.clientHeight * r); if (w > 0 && h > 0 && (canvas.width !== w || canvas.height !== h)) { canvas.width = w; canvas.height = h; dirty = true; } };
var tick = function (now) {
var t = last ? Math.min(.05, (now - last) / 1000) : 0;
last = now;
if (seen) {
if (goal) { var k = still ? 1 : 1 - Math.pow(.0008, t); yaw += (goal[0] - yaw) * k; tilt += (goal[1] - tilt) * k; if (Math.abs(goal[0] - yaw) + Math.abs(goal[1] - tilt) < .002) { yaw = goal[0]; tilt = goal[1]; goal = null; } dirty = true; }
if (paint < 1) { paint = still ? 1 : Math.min(1, paint + t * 4); var to = shown(); own = to.map(function (v, i) { return from[i] + (v - from[i]) * paint; }); dirty = true; }
if (!held && !goal) { if (turning) { yaw += t * .35; dirty = true; } else if (Math.abs(speed) > .01) { yaw += speed * t; speed *= Math.pow(.04, t); dirty = true; } }
if (dirty) { dirty = false; draw(canvas.width, canvas.height); }
}
requestAnimationFrame(tick);
};
var x = 0, y = 0, when = 0, hands = {}, apart = 0, closer = function (by) { near = Math.max(1, Math.min(3.5, near * by)); dirty = true; };
var span = function () { var l = Object.keys(hands).map(function (k) { return hands[k]; }); return l.length > 1 ? Math.hypot(l[0][0] - l[1][0], l[0][1] - l[1][1]) : 0; };
canvas.addEventListener(""pointerdown"", function (e) { hands[e.pointerId] = [e.clientX, e.clientY]; apart = span(); held = true; turning = false; goal = null; speed = 0; x = e.clientX; y = e.clientY; when = e.timeStamp; canvas.setPointerCapture(e.pointerId); });
canvas.addEventListener(""pointermove"", function (e) {
if (!held) return;
[].forEach.call(document.querySelectorAll('[data-show-view][aria-pressed=""true""]'), function (o) { o.setAttribute(""aria-pressed"", ""false""); });
hands[e.pointerId] = [e.clientX, e.clientY];
var gap = span();
if (gap) { if (apart) closer(gap / apart); apart = gap; x = e.clientX; y = e.clientY; return; }
var by = (e.clientX - x) * .0085, t = Math.max(.004, (e.timeStamp - when) / 1000);
yaw += by; speed = still ? 0 : Math.max(-6, Math.min(6, speed * .6 + by / t * .4)); tilt = Math.max(-.35, Math.min(1.45, tilt + (e.clientY - y) * .0065));
x = e.clientX; y = e.clientY; when = e.timeStamp; dirty = true;
});
[""pointerup"", ""pointercancel""].forEach(function (k) { canvas.addEventListener(k, function (e) { delete hands[e.pointerId]; apart = span(); held = Object.keys(hands).length > 0; if (e.timeStamp - when > 80) speed = 0; }); });
canvas.addEventListener(""wheel"", function (e) { if (!e.ctrlKey) return; e.preventDefault(); closer(Math.exp(-e.deltaY * .01)); }, { passive: false });
canvas.addEventListener(""dblclick"", function () { near = near > 1.2 ? 1 : 1.6; dirty = true; });
canvas.addEventListener(""keydown"", function (e) { var k = { ArrowLeft: [-.2, 0], ArrowRight: [.2, 0], ArrowUp: [0, .12], ArrowDown: [0, -.12] }[e.key]; if (!k) return; e.preventDefault(); turning = false; goal = null; speed = 0; yaw += k[0]; tilt = Math.max(-.35, Math.min(1.45, tilt + k[1])); dirty = true; });
if (window.MutationObserver) new MutationObserver(function (l) {
l.forEach(function (m) {
if (m.attributeName !== ""data-view"") { from = own; paint = 0; return; }
var to = (canvas.dataset.view || """").split("",""), a = to[0] * Math.PI / 180, b = (to[1] === undefined ? 18 : +to[1]) * Math.PI / 180;
if (isNaN(a) || isNaN(b)) return;
a = yaw + Math.atan2(Math.sin(a - yaw), Math.cos(a - yaw));
turning = false; speed = 0; near = 1; goal = [a, Math.max(-.35, Math.min(1.45, b))];
});
}).observe(canvas, { attributes: true, attributeFilter: [""data-colour"", ""data-color"", ""data-view""] });
if (window.ResizeObserver) new ResizeObserver(fit).observe(canvas); else addEventListener(""resize"", fit);
if (window.IntersectionObserver) new IntersectionObserver(function (l) { seen = l[l.length - 1].isIntersecting; last = 0; }).observe(canvas);
fit();
draw(canvas.width, canvas.height);
requestAnimationFrame(tick);
};
addEventListener(""click"", function (e) {
var b = e.target.closest && e.target.closest(""[data-show-colour],[data-show-view]"");
if (!b) return;
var near1 = b, c = null;
while (near1 && !(c = near1.querySelector(""canvas[data-model]""))) near1 = near1.parentElement;
if (!c) return;
[""showColour"", ""showView""].forEach(function (k) {
if (!(k in b.dataset)) return;
if (k === ""showColour"") c.dataset.colour = b.dataset[k];
else if (c.dataset.view === b.dataset[k]) { c.dataset.view = """"; c.dataset.view = b.dataset[k]; } else c.dataset.view = b.dataset[k];
var at = k === ""showColour"" ? ""[data-show-colour]"" : ""[data-show-view]"";
[].forEach.call(b.parentElement.closest(""fieldset,ul,div,p,nav"").querySelectorAll(at), function (o) { o.setAttribute(""aria-pressed"", o === b); });
});
});
window.Model3d = function (name, d) {
var go = function () { document.querySelectorAll(""canvas[data-model]"").forEach(function (c) { if (!c.model && c.getAttribute(""data-model"").split(/[\\/]/).pop() === name) { c.model = true; show(c, d); } }); };
if (document.readyState === ""loading"") addEventListener(""DOMContentLoaded"", go); else go();
};
})();
";
    }
}
