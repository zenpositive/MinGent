using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    sealed class WebPlayer
    {
        public string Url = "", Title = "", Source = "", Shape = "", Type = "", Html = "";
        public double Seconds;
        public int Width, Height;
        public BrowserPane Pane;

        public void Close() { BrowserPane p = Pane; Pane = null; if (p != null) p.Retire(); }
    }

    sealed class WebScan
    {
        public List<double> Times = new List<double>(), Change = new List<double>();
        public List<KeyValuePair<double, Bitmap>> Pictures = new List<KeyValuePair<double, Bitmap>>();
    }

    partial class BrowserPane
    {
        const string PlayerScript = @"(function () {
if (globalThis.__mgPlay) return 1;
const P = globalThis.__mgPlay = {}, wait = ms => new Promise(r => setTimeout(r, ms));
P.best = () => {
let v = null, most = -1;
for (const e of document.querySelectorAll('video')) { const r = e.getBoundingClientRect(), a = Math.max(1, r.width * r.height) * (e.readyState > 0 ? 4 : e.currentSrc ? 2 : 1) * (r.top < innerHeight && r.bottom > 0 ? 3 : 1) * (e.loop && e.duration < 12 ? .1 : 1); if (a > most) { most = a; v = e; } }
return v;
};
P.moves = v => { let at = v.currentTime, since = performance.now(); return () => { if (Math.abs(v.currentTime - at) > .001) { at = v.currentTime; since = performance.now(); } return performance.now() - since; }; };
P.sharp = tall => { const v = P.best(); return !!v && (Math.min(v.videoWidth, v.videoHeight) >= tall * .95 || Math.max(v.videoWidth, v.videoHeight) >= tall * 16 / 9 * .95); };
P.fine = tall => {
const m = document.getElementById('movie_player'), size = { hd1080: 1080, hd720: 720, large: 480, medium: 360, small: 240 };
if (!m || !m.setPlaybackQualityRange || !m.getAvailableQualityLevels) return 0;
const q = m.getAvailableQualityLevels().filter(k => size[k] && size[k] <= tall).sort((a, b) => size[b] - size[a])[0];
if (!q) return 0;
m.setPlaybackQualityRange(q, q);
return size[q];
};
P.ad = v => { const h = v && v.closest && v.closest('.html5-video-player'); return !!h && /(^|\s)ad-(showing|interrupting)(\s|$)/.test(h.className || ''); };
P.skip = () => { for (const b of document.querySelectorAll('.ytp-skip-ad-button,.ytp-ad-skip-button,.ytp-ad-skip-button-modern')) { const r = b.getBoundingClientRect(); if (r.width > 4 && r.height > 4) { b.click(); return true; } } return false; };
P.press = () => {
const box = (P.best() || document.body).getBoundingClientRect(), list = [...document.querySelectorAll('.ytp-large-play-button,.vjs-big-play-button,button[aria-label*=""play"" i],[role=button][aria-label*=""play"" i],button[title*=""play"" i],button[class*=""play"" i],[class*=""play-button"" i],[class*=""playbutton"" i],[class*=""play_button"" i]')];
for (const b of list) { const r = b.getBoundingClientRect(); if (r.width < 24 || r.height < 24 || r.bottom < 0 || b.closest('a[href]:not([href^=""#""])') || P.best() && P.best().readyState > 0) continue; if (box.width > 200 && (r.right < box.left || r.left > box.right || r.bottom < box.top || r.top > box.bottom)) continue; b.click(); return true; }
return false;
};
P.name = () => {
const t = (document.title || '').trim(), site = location.hostname.replace(/^(www|m)\./, '').split('.')[0].toLowerCase(), good = s => s && !s.toLowerCase().startsWith(site);
if (good(t) || !t) return t;
for (const q of ['[data-e2e=""browse-video-desc""]', 'meta[property=""og:title""]', 'h1']) { const e = document.querySelector(q), s = e ? (e.content || e.innerText || '').replace(/\s+/g, ' ').trim() : ''; if (good(s)) return s.slice(0, 140); }
return t;
};
P.look = async () => {
const out = { title: P.name(), lists: [], frames: [] };
const v = P.best();
const seen = performance.getEntriesByType('resource').map(e => e.name);
out.lists = seen.filter(u => /\.(m3u8|mpd)(\?|$)/i.test(u)).slice(0, 12);
out.frames = [...document.querySelectorAll('iframe')].map(f => { const r = f.getBoundingClientRect(); return [Math.round(r.width * r.height), f.src || f.getAttribute('data-src') || '']; }).filter(f => /^https?:/.test(f[1])).sort((a, b) => b[0] - a[0]).slice(0, 5).map(f => f[0] + ' ' + f[1]);
P.looks = (P.looks || 0) + 1;
if (P.looks % 5 === 3 && (!v || v.readyState === 0)) P.press();
if (!v) return JSON.stringify(out);
v.muted = true; v.loop = false;
if (v.readyState < 2 || v.paused) { try { const p = v.play(); if (p && p.catch) p.catch(() => {}); } catch (e) { } }
for (let i = 0; i < 40 && v.readyState < 2 && !v.error; i++) await wait(100);
out.video = 1; out.ad = P.ad(v); out.src = v.currentSrc || v.src || ''; out.d = isFinite(v.duration) ? v.duration : v.duration === Infinity ? -1 : 0; out.w = v.videoWidth; out.h = v.videoHeight; out.ready = v.readyState; out.locked = !!v.mediaKeys; out.bad = v.error ? v.error.code : 0;
if (out.ad) P.skip();
return JSON.stringify(out);
};
P.seek = async (v, t) => {
if (Math.abs(v.currentTime - t) > .02) { const p = new Promise(r => { v.addEventListener('seeked', r, { once: true }); setTimeout(r, 10000); }); v.currentTime = t; await p; }
for (let i = 0; i < 100 && (v.seeking || v.readyState < 3); i++) await wait(60);
};
P.take = url => {
const J = P.job = { state: 'run', got: [] };
(async () => {
try { const r = await fetch(url, { credentials: 'include' }); if (r.ok) { J.blob = await r.blob(); J.type = J.blob.type; } else J.err = 'answer ' + r.status; } catch (e) { J.err = 'blocked'; }
J.state = 'end';
})();
return 1;
};
P.start = (from, to, rate, only, last, size, pace) => {
const J = P.job = { state: 'seek', from: from, to: to, got: [], stalls: 0, first: -1, log: [] };
(async () => {
const v = P.best();
if (!v) { J.err = 'none'; J.state = 'end'; return; }
const t0 = performance.now(), say = s => { if (J.log.length < 40) J.log.push(((performance.now() - t0) / 1000).toFixed(1) + ' ' + s + ' ' + v.currentTime.toFixed(2)); };
v.muted = true; v.loop = false; v.playbackRate = 1; v.pause();
const tall = P.fine(only ? 360 : size || 1080), early = Math.max(0, from - .35);
await P.seek(v, early);
for (let i = 0; i < 80 && (tall && !P.sharp(tall) || v.readyState < 3); i++) await wait(50);
const ahead = () => { for (let i = 0; i < v.buffered.length; i++) if (v.buffered.start(i) <= v.currentTime + .1 && v.buffered.end(i) > v.currentTime) return v.buffered.end(i) - v.currentTime; return 0; };
for (let i = 0; i < 50 && ahead() < Math.min(6, to - early); i++) await wait(80);
const mime = (only ? ['audio/mp4;codecs=mp4a.40.2', 'audio/webm;codecs=opus', 'audio/webm'] : ['video/mp4;codecs=avc1.640028,mp4a.40.2', 'video/mp4;codecs=avc1.42E01E,mp4a.40.2', 'video/mp4;codecs=avc1,opus', 'video/webm;codecs=vp9,opus', 'video/webm']).find(t => MediaRecorder.isTypeSupported(t));
let s;
try { s = v.captureStream(); } catch (e) { J.err = 'locked ' + e.message; J.state = 'end'; return; }
for (let i = 0; only && i < 40 && !s.getAudioTracks().length; i++) await wait(50);
if (only && !s.getAudioTracks().length) { J.err = 'silent'; J.state = 'end'; return; }
const rec = new MediaRecorder(only ? new MediaStream(s.getAudioTracks()) : s, { mimeType: mime, videoBitsPerSecond: rate, audioBitsPerSecond: 192000 });
rec.ondataavailable = e => J.got.push(e.data);
rec.onerror = e => { J.err = 'recorder ' + (e.error && e.error.name); };
rec.onstart = () => { J.began = v.currentTime; say('recording'); };
const wide = () => v.videoWidth + 'x' + v.videoHeight, was = wide();
const stalled = e => {
if (J.state !== 'run' || v.ended || J.over) return;
say(e.type);
if (e.type === 'resize' && wide() === was) return;
J.stalls++;
if (!last) { J.err = J.err || 'halt'; return; }
if (e.type === 'resize') return;
if (rec.state === 'recording') rec.pause();
if (e.type === 'pause') v.play().catch(() => {});
};
const again = () => { if (rec.state === 'paused' && !J.over) { rec.resume(); say('on'); } };
for (const k of ['waiting', 'pause', 'resize']) v.addEventListener(k, stalled);
v.addEventListener('playing', again);
const off = () => { for (const k of ['waiting', 'pause', 'resize']) v.removeEventListener(k, stalled); v.removeEventListener('playing', again); };
const q0 = v.getVideoPlaybackQuality(), wall = performance.now(), pitch = v.preservesPitch;
if (pace > 1) { v.preservesPitch = false; v.playbackRate = pace; }
try { await v.play(); } catch (e) { J.err = 'play ' + e.message; J.state = 'end'; off(); return; }
rec.start();
J.state = 'run';
v.requestVideoFrameCallback((n, m) => { J.first = m.mediaTime; });
const still = P.moves(v);
let nudged = 0;
while (v.currentTime < to + .3 && !v.ended && !J.stop && !J.err && performance.now() - wall < (to - from) * 1000 + 20000) {
J.at = v.currentTime;
if (P.ad(v)) { J.err = 'ad'; break; }
const rest = still();
if (rest > 2500 && !last) { J.err = 'halt'; break; }
if (rest > 2500 * (nudged + 1)) { nudged++; say('nudge'); if (nudged > 3) { J.err = 'halt'; break; } v.currentTime += .04; v.play().catch(() => {}); }
await wait(25);
}
J.end = v.currentTime; J.over = 1; say('end');
const done = new Promise(r => rec.onstop = r);
rec.stop(); await done; v.pause(); off(); v.playbackRate = 1; v.preservesPitch = pitch;
if (!J.err && J.end < to - .15 && !v.ended) J.err = 'short';
const q = v.getVideoPlaybackQuality();
J.w = v.videoWidth; J.h = v.videoHeight; J.drop = q.droppedVideoFrames - q0.droppedVideoFrames; J.frames = q.totalVideoFrames - q0.totalVideoFrames;
J.blob = new Blob(J.got, { type: mime }); J.got = []; J.mp4 = mime.indexOf('mp4') > 0; J.state = 'end';
})();
return 1;
};
P.told = () => { const J = P.job || {}; return JSON.stringify({ state: J.state, err: J.err, at: J.at, first: J.first, end: J.end, began: J.began, stalls: J.stalls, drop: J.drop, frames: J.frames, w: J.w, h: J.h, mp4: !!J.mp4, type: J.type, log: (J.log || []).join('; '), size: J.blob ? J.blob.size : 0 }); };
P.piece = async (at, n) => { const b = P.job.blob.slice(at, at + n); return await new Promise(r => { const f = new FileReader(); f.onload = () => r(f.result.slice(f.result.lastIndexOf(',') + 1)); f.readAsDataURL(b); }); };
P.scan = (from, to, speed, most) => {
const J = P.eye = { state: 'seek', times: [], diff: [], thumbs: [] };
(async () => {
const v = P.best();
if (!v) { J.err = 'none'; J.state = 'end'; return; }
v.muted = true; v.loop = false; v.pause();
P.fine(480);
await P.seek(v, from);
const a = document.createElement('canvas'), g = a.getContext('2d', { willReadFrequently: true }); a.width = 32; a.height = 18;
const tall = 180, b = document.createElement('canvas'), k = b.getContext('2d'); b.height = tall; b.width = Math.max(2, Math.round(tall * (v.videoWidth || 16) / (v.videoHeight || 9)));
let last = null, kept = -9, dead = false;
const step = (n, m) => {
if (J.state !== 'run') return;
const t = m.mediaTime;
try {
g.drawImage(v, 0, 0, 32, 18);
const px = g.getImageData(0, 0, 32, 18).data;
let d = 0;
if (last) for (let i = 0; i < px.length; i += 4) d += Math.abs(px[i] - last[i]) + Math.abs(px[i + 1] - last[i + 1]) + Math.abs(px[i + 2] - last[i + 2]);
d /= 32 * 18 * 3; last = px;
J.times.push(+t.toFixed(3)); J.diff.push(+d.toFixed(1));
if (d > 14 || t - kept > .7) { kept = t; k.drawImage(v, 0, 0, b.width, b.height); J.thumbs.push([+t.toFixed(3), b.toDataURL('image/jpeg', .72).split(',')[1]]); if (J.thumbs.length > most) { let w = 1, least = 1e9; for (let i = 1; i < J.thumbs.length - 1; i++) { const gap = J.thumbs[i + 1][0] - J.thumbs[i - 1][0]; if (gap < least) { least = gap; w = i; } } J.thumbs.splice(w, 1); } }
} catch (e) { J.err = 'tainted'; dead = true; }
if (!dead) v.requestVideoFrameCallback(step);
};
const on = () => { if (J.state === 'run' && !J.over && !v.ended) v.play().catch(() => {}); };
v.addEventListener('pause', on);
J.state = 'run';
v.requestVideoFrameCallback(step);
v.playbackRate = Math.min(16, speed);
try { await v.play(); } catch (e) { J.err = 'play ' + e.message; }
const wall = performance.now();
const still = P.moves(v);
let nudged = 0, clock = wall, had = 0;
while (v.currentTime < to - .05 && !v.ended && !J.stop && !J.err && performance.now() - wall < (to - from) * 1000 + 30000) {
J.at = v.currentTime;
if (P.ad(v)) { J.err = 'ad'; break; }
if (performance.now() - clock > 900) {
const pace = Math.max(Math.min(4, speed), Math.min(12, (J.times.length - had) * 1000 / (performance.now() - clock) * .16));
if (Math.abs(pace - v.playbackRate) > .4) v.playbackRate = pace;
clock = performance.now(); had = J.times.length;
}
if (still() > 2000 * (nudged + 1)) { nudged++; if (nudged > 4) break; v.currentTime += .04; v.play().catch(() => {}); }
await wait(60);
}
J.over = 1; v.removeEventListener('pause', on); v.pause(); v.playbackRate = 1; J.end = v.currentTime; J.state = 'end';
})();
return 1;
};
P.eyes = () => { const J = P.eye || {}; return JSON.stringify({ state: J.state, err: J.err, at: J.at, end: J.end, n: (J.thumbs || []).length }); };
P.saw = () => { const J = P.eye; return JSON.stringify({ times: J.times, diff: J.diff }); };
P.thumb = i => JSON.stringify({ l: P.eye.thumbs.slice(i, i + 12) });
return 1;
})()";

        string Go(string url, CancelToken ct)
        {
            int start = navStarts;
            string note, err = Ui(delegate(Pending p) { int hr = wv.Navigate(url); if (hr < 0) p.Fail("that address could not be opened (0x" + hr.ToString("X8") + ")"); else p.Ok(null); }, 8000, ct, out note);
            return err ?? WaitNavigation(start, 3000, 30000, ct, out note);
        }

        const string Outer = "document.documentElement ? document.documentElement.outerHTML.slice(0, 9000000) : ''";

        public string OpenPage(string url, CancelToken ct, out WebPlayer page)
        {
            page = null;
            string err = Ensure(ct);
            if (err != null) return err;
            lock (opLock)
            {
                Reveal();
                Busy(true);
                try
                {
                    ArmEvents(ct);
                    err = Go(url, ct);
                    if (err != null) return err;
                    object type, html, none;
                    err = Js(PlayerScript, ct, out none);
                    if (err == null) err = Js("document.contentType", ct, out type); else type = null;
                    if (err != null) return err;
                    page = new WebPlayer { Url = url, Pane = this, Type = type as string ?? "" };
                    if (!page.Type.StartsWith("image/", StringComparison.Ordinal))
                    {
                        for (int i = 0; i < 12 && !ct.IsCancelled; i++)
                        {
                            err = Js(Outer, ct, out html);
                            page.Html = html as string ?? "";
                            if (PageMedia.Picture(page.Html, url) != null) break;
                            ct.Sleep(400);
                        }
                    }
                    return null;
                }
                finally { Busy(false); }
            }
        }

        static volatile int sharpest = 1080;
        public static bool SmallOnly { get { return sharpest <= 720; } }

        string Pull(long size, string file, CancelToken ct)
        {
            using (FileStream o = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
                for (long at = 0; at < size; at += 3000000)
                {
                    object b;
                    string bad = Js("globalThis.__mgPlay.piece(" + at.ToString(CultureInfo.InvariantCulture) + ",3000000)", ct, true, out b);
                    if (bad != null) return bad;
                    byte[] d = Convert.FromBase64String(b as string ?? "");
                    o.Write(d, 0, d.Length);
                }
            return null;
        }

        public string Fetch(string url, string file, CancelToken ct, out string type)
        {
            type = "";
            lock (opLock)
            {
                Busy(true);
                try
                {
                    object v, none;
                    string bad = Js("globalThis.__mgPlay.take(" + Json.Write(url) + ")", ct, out none);
                    if (bad == null) bad = Until("told()", 180, ct, out v); else v = null;
                    if (bad != null) return bad == "stopped by the user" ? "stopped" : "its site doesn't hand it out";
                    long size = (long)Json.Num(v, "size");
                    if (size < 100) return "its site doesn't hand it out";
                    type = Json.Str(v, "type") ?? "";
                    return Pull(size, file, ct);
                }
                catch (IOException e) { return e.Message; }
                catch (FormatException) { return "it could not be read"; }
                finally { Busy(false); }
            }
        }

        public string OpenPlayer(string url, CancelToken ct, Action<string> phase, out WebPlayer player)
        {
            player = null;
            string err = Ensure(ct);
            if (err != null) return err;
            lock (opLock)
            {
                Reveal();
                Busy(true);
                try
                {
                    ArmEvents(ct);
                    object res, v;
                    CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", 1920, "height", 1080, "deviceScaleFactor", 1, "mobile", false), ct, out res);
                    err = Go(url, ct);
                    if (err != null) return err;
                    DateTime until = DateTime.UtcNow.AddSeconds(Failed ? 4 : 25), ads = DateTime.UtcNow.AddSeconds(100);
                    int hops = 0, blank = 0, endless = 0;
                    bool told = false;
                    while (true)
                    {
                        if (ct.IsCancelled) return "stopped by the user";
                        err = Js(PlayerScript, ct, out v);
                        if (err == null) err = Js("globalThis.__mgPlay.look()", ct, true, out v);
                        if (err != null && DateTime.UtcNow > until) return err;
                        if (err != null || !(v is Dictionary<string, object>)) { ct.Sleep(300); continue; }
                        if (Json.Bool(v, "locked")) return WebStream.Locked;
                        if (Json.Bool(v, "ad"))
                        {
                            if (!told) { told = true; phase("Waiting for an advertisement to end"); }
                            if (DateTime.UtcNow > ads) return "advertisements keep playing before it";
                            until = DateTime.UtcNow.AddSeconds(12);
                            ct.Sleep(500);
                            continue;
                        }
                        bool has = Json.Num(v, "video") > 0;
                        if (has && Json.Num(v, "ready") >= 2 && Json.Num(v, "w") > 0)
                        {
                            double d = Json.Num(v, "d");
                            if (d <= 0 && ++endless < 14) { ct.Sleep(500); continue; }
                            if (d < 0)
                            {
                                object own;
                                player = new WebPlayer { Url = url, Pane = this, Title = Json.Str(v, "title") ?? "", Seconds = -1 };
                                if (Js(Outer, ct, out own) == null) player.Html = own as string ?? "";
                                return WebStream.Live;
                            }
                            string src = Json.Str(v, "src") ?? "";
                            List<object> lists = Json.List(v, "lists") ?? new List<object>();
                            player = new WebPlayer { Url = url, Pane = this, Title = Json.Str(v, "title") ?? "", Seconds = d, Width = (int)Json.Num(v, "w"), Height = (int)Json.Num(v, "h") };
                            string list = lists.ConvertAll<string>(delegate(object o) { return o as string ?? ""; }).Find(delegate(string s) { return Regex.IsMatch(s, "master|playlist|manifest|index", RegexOptions.IgnoreCase); }) ?? (lists.Count > 0 ? lists[0] as string : null);
                            if (src.StartsWith("http", StringComparison.OrdinalIgnoreCase)) { player.Source = src; player.Shape = Regex.IsMatch(src, @"\.m3u8(\?|$)") ? "hls" : "file"; }
                            else if (list != null) { player.Source = list; player.Shape = Regex.IsMatch(list, @"\.mpd(\?|$)", RegexOptions.IgnoreCase) ? "dash" : "hls"; }
                            else { object html; if (Js(Outer, ct, out html) == null) player.Html = html as string ?? ""; }
                            return null;
                        }
                        bool cleared;
                        if (has && ++blank % 6 == 3) VideoCover(true, ct, out cleared);
                        if (!has && (DateTime.UtcNow > until.AddSeconds(-21) || until < DateTime.UtcNow))
                        {
                            string frame = null;
                            foreach (object o in Json.List(v, "frames") ?? new List<object>()) { Match m = Regex.Match(o as string ?? "", @"^(\d+) (https?://\S+)$"); if (m.Success && double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) > 30000 && !AdHost.IsMatch(HostOf(m.Groups[2].Value) ?? "")) { frame = m.Groups[2].Value; break; } }
                            if (frame != null && hops < 2) { hops++; url = frame; err = Go(frame, ct); if (err != null) return err; until = DateTime.UtcNow.AddSeconds(25); continue; }
                        }
                        if (DateTime.UtcNow > until) return has ? "its video doesn't start to play" : "there is no video on that page";
                        ct.Sleep(350);
                    }
                }
                finally { Busy(false); }
            }
        }

        bool PastAd(CancelToken ct)
        {
            object v;
            if (Js(PlayerScript, ct, out v) != null) return false;
            for (int i = 0; i < 220 && !ct.IsCancelled; i++)
            {
                if (Js("globalThis.__mgPlay.look()", ct, true, out v) != null) return false;
                if (!Json.Bool(v, "ad")) return true;
                ct.Sleep(400);
            }
            return false;
        }

        string Until(string ask, double seconds, CancelToken ct, out object said)
        {
            said = null;
            DateTime until = DateTime.UtcNow.AddSeconds(seconds);
            while (true)
            {
                string err = Js("globalThis.__mgPlay." + ask, ct, out said);
                if (err != null) return err;
                if (Json.Str(said, "state") == "end") break;
                if (ct.IsCancelled) { object none; Js("globalThis.__mgPlay.job && (globalThis.__mgPlay.job.stop = 1); globalThis.__mgPlay.eye && (globalThis.__mgPlay.eye.stop = 1); 1", new CancelToken(), out none); return "stopped by the user"; }
                if (DateTime.UtcNow > until) return "its video stopped playing";
                Thread.Sleep(200);
            }
            string bad = Json.Str(said, "err");
            return bad == null || bad == "ad" || bad == "halt" || bad == "short" ? bad : bad == "silent" ? "it has no sound" : bad.StartsWith("locked", StringComparison.Ordinal) || bad == "tainted" ? WebStream.Locked : "its video could not be recorded (" + bad + ")";
        }

        static string At(double t) { return t.ToString("0.###", CultureInfo.InvariantCulture); }

        public const string Crowded = "other recordings running beside it took its frames";

        public string Record(double from, double to, bool only, string file, CancelToken ct, out double begins, out bool mp4, bool together = false)
        {
            begins = from;
            mp4 = false;
            lock (opLock)
            {
                Busy(true);
                try
                {
                    string bad = null;
                    for (int turn = 0, ads = 0; turn < 4; turn++)
                    {
                        object v, none;
                        bad = Js("globalThis.__mgPlay.start(" + At(from) + "," + At(to) + ",14e6," + (only ? "true" : "false") + "," + (turn == 3 ? "true" : "false") + "," + sharpest + ")", ct, out none);
                        if (bad == null) bad = Until("told()", (to - from) + 45, ct, out v); else v = null;
                        if (bad == "ad")
                        {
                            for (int i = 0; i < 160 && !ct.IsCancelled; i++) { if (Js("globalThis.__mgPlay.look()", ct, true, out none) != null || !Json.Bool(none, "ad")) break; ct.Sleep(400); }
                            if (++ads < 6) turn--;
                            continue;
                        }
                        if (bad == "halt" || bad == "short") { ct.Sleep(300); continue; }
                        if (bad != null) return bad;
                        double frames = Json.Num(v, "frames"), drop = Json.Num(v, "drop");
                        if (together && !only && frames > 10 && drop > Math.Max(3, frames * 0.04)) return Crowded;
                        if (!only && turn < 2 && frames > 20 && drop > frames * 0.12 && sharpest > 720) { object res; sharpest = 720; CdpCall("Emulation.setDeviceMetricsOverride", Json.O("width", 1280, "height", 720, "deviceScaleFactor", 1, "mobile", false), ct, out res); ct.Sleep(400); continue; }
                        long size = (long)Json.Num(v, "size");
                        if (size < 2000) { bad = "its video could not be recorded"; continue; }
                        double first = Json.Num(v, only ? "began" : "first");
                        begins = Math.Max(0, first > 0 ? only ? first : first - 0.06 : from - 0.35);
                        mp4 = Json.Bool(v, "mp4");
                        return Pull(size, file, ct);
                    }
                    return bad == "ad" ? "advertisements keep playing before it" : bad == null || bad == "halt" || bad == "short" ? "its video keeps stopping to load" : bad;
                }
                catch (IOException e) { return e.Message; }
                catch (FormatException) { return "its video could not be recorded"; }
                finally { Busy(false); }
            }
        }

        public string Hear(double from, double to, string file, CancelToken ct, out double begins)
        {
            begins = from;
            lock (opLock)
            {
                Busy(true);
                try
                {
                    string bad = null;
                    for (int turn = 0; turn < 3; turn++)
                    {
                        object v, none;
                        bad = Js("globalThis.__mgPlay.start(" + At(from) + "," + At(to) + ",1e6,true," + (turn == 2 ? "true" : "false") + ",360," + At(Haste) + ")", ct, out none);
                        if (bad == null) bad = Until("told()", (to - from) / Haste + 45, ct, out v); else v = null;
                        if (bad == "halt" || bad == "short") { ct.Sleep(300); continue; }
                        if (bad != null) return bad;
                        long size = (long)Json.Num(v, "size");
                        if (size < 2000) return "it has no sound";
                        begins = Math.Max(0, Json.Num(v, "began"));
                        return Pull(size, file, ct);
                    }
                    return "its video keeps stopping to load";
                }
                catch (IOException e) { return e.Message; }
                catch (FormatException) { return "it could not be read"; }
                finally { Busy(false); }
            }
        }

        public const double Haste = 4;

        public string Scan(double from, double to, double speed, int most, CancelToken ct, out WebScan scan)
        {
            scan = null;
            lock (opLock)
            {
                Busy(true);
                try
                {
                    string bad = null;
                    for (int turn = 0; turn < 2; turn++)
                    {
                        object v, none;
                        bad = Js("globalThis.__mgPlay.scan(" + At(from) + "," + At(to) + "," + At(speed) + "," + most + ")", ct, out none);
                        if (bad == null) bad = Until("eyes()", to - from + 45, ct, out v); else v = null;
                        if (bad == "ad") { for (int i = 0; i < 160 && !ct.IsCancelled; i++) { if (Js("globalThis.__mgPlay.look()", ct, true, out none) != null || !Json.Bool(none, "ad")) break; ct.Sleep(400); } continue; }
                        if (bad != null) return bad;
                        WebScan s = new WebScan();
                        object saw;
                        bad = Js("globalThis.__mgPlay.saw()", ct, out saw);
                        if (bad != null) return bad;
                        foreach (object o in Json.List(saw, "times") ?? new List<object>()) s.Times.Add(Convert.ToDouble(o, CultureInfo.InvariantCulture));
                        foreach (object o in Json.List(saw, "diff") ?? new List<object>()) s.Change.Add(Convert.ToDouble(o, CultureInfo.InvariantCulture));
                        for (int i = 0, n = (int)Json.Num(v, "n"); i < n; i += 12)
                        {
                            object t;
                            bad = Js("globalThis.__mgPlay.thumb(" + i + ")", ct, out t);
                            if (bad != null) return bad;
                            foreach (object o in Json.List(t, "l") ?? new List<object>())
                            {
                                List<object> p = o as List<object>;
                                if (p == null || p.Count < 2) continue;
                                using (MemoryStream ms = new MemoryStream(Convert.FromBase64String(p[1] as string ?? "")))
                                using (Image img = Image.FromStream(ms)) s.Pictures.Add(new KeyValuePair<double, Bitmap>(Convert.ToDouble(p[0], CultureInfo.InvariantCulture), new Bitmap(img)));
                            }
                        }
                        scan = s;
                        return null;
                    }
                    return bad == "ad" ? "advertisements keep playing before it" : bad;
                }
                catch (FormatException) { return "its video could not be read"; }
                catch (ArgumentException) { return "its video could not be read"; }
                finally { Busy(false); }
            }
        }
    }
}
