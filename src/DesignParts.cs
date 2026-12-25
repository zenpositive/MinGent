using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class DesignParts
    {
        static readonly string[][] All =
        {
            new[] { "base", "colours, type and sizes as variables, reset, button, focus, reduced motion. Start with it", @"<style>
:root {
  --ground: #f4f5f2; --ink: #171a16; --accent: #b3261e; --on-accent: #fff;
  --text: 400 clamp(1.0625rem, 1rem + .2vw, 1.1875rem)/1.6 ""Text face"", sans-serif; --head: 700 1em/1 ""Headline face"", sans-serif; --track: -.015em; --lead: 1.08;
  --raised: color-mix(in oklch, var(--ground), #fff 60%); --soft: color-mix(in oklch, var(--ink) 74%, var(--ground)); --line: color-mix(in oklch, var(--ink) 20%, transparent); --mark: var(--accent); --dark: var(--ink); --field: var(--raised); --field-ink: var(--ink);
  --radius: .5rem; --edge: clamp(1.25rem, 4.4vw, 6rem); --gap: clamp(1.5rem, 4vw, 5rem); --rest: clamp(5rem, 11vw, 11rem); --mid: calc((100% - var(--gap)) * .38 + var(--gap));
  --columns: minmax(0, .38fr) minmax(0, .62fr); --turned: minmax(0, .62fr) minmax(0, .38fr);
  --h2: clamp(2.2rem, 1.7rem + 1.9vw, 3.9rem); --h3: clamp(1.35rem, 1.2rem + .7vw, 1.9rem);
  --out: cubic-bezier(.22, 1, .36, 1); --move: cubic-bezier(.77, 0, .18, 1);
}
*, ::before, ::after { box-sizing: border-box; margin: 0; }
html { -webkit-text-size-adjust: 100%; accent-color: var(--accent); interpolate-size: allow-keywords; }
body { background: var(--ground); color: var(--ink); font: var(--text); -webkit-font-smoothing: antialiased; }
h1, h2, h3, .big { font: var(--head); letter-spacing: var(--track); text-wrap: balance; font-stretch: var(--stretch, 100%); }
h1 { font-size: clamp(2.8rem, 1rem + 7vw, 7rem); line-height: 1; }
h2 { font-size: var(--h2); line-height: var(--lead); }
h3 { font-size: var(--h3); line-height: 1.15; letter-spacing: calc(var(--track) / 3); }
p, li, dd { max-width: 60ch; text-wrap: pretty; overflow-wrap: break-word; }
ul, ol, dl { padding: 0; list-style: none; }
img, svg, video { display: block; max-width: 100%; height: auto; }
small { font-size: .84rem; line-height: 1.45; }
a { color: inherit; text-decoration-thickness: 1px; text-underline-offset: .2em; }
button, input, select, textarea { font: inherit; color: inherit; }
button { border: 0; background: none; cursor: pointer; }
[id] { scroll-margin-top: 2rem; }
::selection { background: var(--accent); color: var(--on-accent); }
:focus-visible { outline: 2px solid var(--ink); outline-offset: 3px; }
.button { display: inline-flex; align-items: center; justify-content: center; min-height: 3rem; padding: .4rem 1.5rem; border: 0; border-radius: var(--radius); background: var(--accent); color: var(--on-accent); font-weight: 600; line-height: 1.2; text-decoration: none; cursor: pointer; transition: background-color .15s, scale .16s var(--out); }
.button:active { scale: .97; }
.button:disabled { opacity: .55; cursor: default; }
@media (hover: hover) { .button:hover { background: color-mix(in oklch, var(--accent), var(--ink) 14%); } }
@media (prefers-reduced-motion: reduce) {
  *, ::before, ::after { animation: none !important; transition-duration: .01ms !important; scroll-behavior: auto !important; }
}
</style>" },
            new[] { "finish", "shadows, corners inside corners, a fade under text on a picture, grain", @"<article class=""card""><img src=""room.jpg"" alt=""The front room"" width=""1200"" height=""900""><p>Text in a card</p><a class=""button"" href=""#go"">Open it</a></article>
<figure class=""caption""><img src=""harbour.jpg"" alt=""The harbour at six"" width=""1600"" height=""1000""><figcaption>Six in the morning, before the first boat.</figcaption></figure>
<div class=""dusk grain"">...</div>
<style>
:root {
  --shade: color-mix(in oklch, var(--ink) 80%, var(--ground));
  --lift: 0 0 0 1px color-mix(in oklch, var(--shade) 9%, transparent), 0 1px 2px color-mix(in oklch, var(--shade) 9%, transparent), 0 6px 14px -4px color-mix(in oklch, var(--shade) 10%, transparent), 0 22px 40px -14px color-mix(in oklch, var(--shade) 18%, transparent);
}
.card { --pad: .625rem; --inner: max(calc(var(--radius) - var(--pad)), calc(var(--radius) / 2)); display: grid; gap: .75rem; padding: var(--pad); border-radius: var(--radius); background: var(--raised); box-shadow: var(--lift); }
.card > img, .card > .button { width: 100%; border-radius: var(--inner); }
.card > p { padding-inline: .25rem; }
.caption { position: relative; overflow: clip; border-radius: var(--radius); color: #fff; }
.caption::after { content: """"; position: absolute; inset: 40% 0 0; background: linear-gradient(to top, rgb(0 0 0 / .74), rgb(0 0 0 / .69) 12%, rgb(0 0 0 / .55) 28%, rgb(0 0 0 / .34) 48%, rgb(0 0 0 / .15) 68%, rgb(0 0 0 / .04) 85%, transparent); }
.caption figcaption { position: absolute; z-index: 1; inset: auto clamp(1rem, 3vw, 2rem) clamp(1rem, 3vw, 1.75rem); }
.dusk { background: linear-gradient(in oklch to bottom, #10204a, #41508f 45%, #e79a6b 88%, #f3c08d); }
.grain { position: relative; isolation: isolate; }
.grain::before { content: """"; position: absolute; inset: 0; z-index: -1; pointer-events: none; background: url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='220' height='220'%3E%3Cfilter id='g'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.8' numOctaves='2' stitchTiles='stitch'/%3E%3CfeColorMatrix values='0 0 0 0 .5 0 0 0 0 .5 0 0 0 0 .5 0 0 0 1.4 -.2'/%3E%3C/filter%3E%3Crect width='220' height='220' filter='url(%23g)'/%3E%3C/svg%3E""); mix-blend-mode: overlay; opacity: .5; }
</style>" },
            new[] { "page", "the lines and distances every section below follows, and the coloured end of the page", @"<style>
main { display: grid; grid-template-columns: minmax(0, 1fr); gap: var(--rest); padding-block: var(--rest); }
.section { display: grid; grid-template-columns: var(--columns); gap: 2rem var(--gap); padding-inline: var(--edge); align-items: start; }
.section > * { grid-column: 2; min-width: 0; }
.section > h2, .section > .aside { grid-column: 1; }
.section > h2 + p, .words > p:first-child { max-width: 34ch; font-size: clamp(1.4rem, 1.1rem + 1.1vw, 2rem); line-height: 1.35; }
.section > p + p { margin-top: -.75rem; }
@media (max-width: 52rem) {
  .section { grid-template-columns: minmax(0, 1fr); }
  .section > *, .section > h2, .section > .aside { grid-column: 1; }
}
.end { --ground: var(--accent); --ink: var(--on-accent); --soft: var(--on-accent); --line: color-mix(in oklch, var(--on-accent) 34%, transparent); --mark: var(--on-accent); --field: color-mix(in oklch, var(--accent) 9%, #fff); --field-ink: var(--dark); display: grid; gap: clamp(3.5rem, 8vw, 8rem); padding-block: clamp(3.5rem, 7vw, 7rem) 1.75rem; background: var(--ground); color: var(--ink); }
.end .button { background: var(--on-accent); color: var(--accent); }
.print { display: grid; grid-template-columns: var(--columns); gap: .35rem var(--gap); padding-inline: var(--edge); font-size: .95rem; line-height: 1.5; }
@media (max-width: 52rem) { .print { grid-template-columns: minmax(0, 1fr); } }
</style>" },
            new[] { "prices", "a price list or menu, set large like a printed one", @"<section class=""prices"" id=""prices"">
  <h2>Prices</h2>
  <ul>
    <li><h3>[Service]</h3><p>[What it includes, how long it takes]</p><b>[price]</b></li>
  </ul>
  <p class=""note"">[What costs extra, how people pay]</p>
</section>
<style>
.prices { padding-inline: var(--edge); }
.prices h2 { margin-bottom: 1.75rem; }
.prices li { display: grid; grid-template-columns: var(--columns); align-items: baseline; gap: .25rem var(--gap); max-width: none; padding-block: 1.35rem; border-top: 1px solid var(--line); }
.prices li > p { grid-area: 1 / 2; padding-right: 9rem; }
.prices li > b { grid-area: 1 / 2; justify-self: end; font: var(--head); font-size: var(--h3); line-height: 1.15; font-variant-numeric: tabular-nums; white-space: nowrap; }
.prices .note { margin: 1rem 0 0 var(--mid); color: var(--soft); }
@media (max-width: 52rem) {
  .prices li { grid-template-columns: minmax(0, 1fr) auto; }
  .prices li > p { grid-area: 2 / 1; padding-right: 0; }
  .prices .note { margin-left: 0; }
}
</style>" },
            new[] { "words", "a heading on the left, text on the right, its first sentence large", @"<section class=""section"" id=""how"">
  <h2>[What this part is about]</h2>
  <div class=""words"">
    <p>[The sentence that matters most]</p>
    <p>[Everything else people need to know, in plain words]</p>
  </div>
</section>
<style>
.words { display: grid; gap: 1.25rem; }
</style>" },
            new[] { "steps", "what happens in which order. Only for a real order", @"<section class=""section"" id=""how"">
  <h2>How it works</h2>
  <ol class=""steps"">
    <li><h3>[What happens first]</h3><p>[One or two sentences]</p></li>
  </ol>
</section>
<style>
.steps { display: grid; gap: 2.25rem; counter-reset: step; }
.steps li { display: grid; grid-template-columns: 2.6em minmax(0, 1fr); gap: .35rem 0; max-width: none; counter-increment: step; }
.steps li::before { content: counter(step); grid-row: 1 / 3; font: var(--head); font-size: var(--h3); line-height: 1.15; color: var(--mark); font-variant-numeric: tabular-nums; }
.steps li > * { grid-column: 2; }
</style>" },
            new[] { "split", "a picture that runs off one side, text beside it. class=\"split turned\" puts it on the left", @"<section class=""split"" id=""about"">
  <img src=""[picture]"" alt=""[what it shows]"" width=""1600"" height=""1200"" loading=""lazy"">
  <div>
    <h2>[What people should know here]</h2>
    <p>[Two to four sentences with facts]</p>
  </div>
</section>
<style>
.split { display: grid; grid-template-columns: var(--columns); column-gap: var(--gap); padding-inline: var(--edge); }
.split > img { grid-area: 1 / 2; width: calc(100% + var(--edge)); max-width: none; height: clamp(26rem, 84svh, 54rem); object-fit: cover; }
.split > div { grid-area: 1 / 1; align-self: end; display: grid; gap: 1.25rem; }
.split.turned { grid-template-columns: var(--turned); }
.split.turned > img { grid-column: 1; margin-left: calc(-1 * var(--edge)); }
.split.turned > div { grid-column: 2; }
@media (max-width: 52rem) {
  .split, .split.turned { grid-template-columns: minmax(0, 1fr); gap: 1.75rem; padding: 0; }
  .split > img, .split.turned > img { grid-area: auto; width: 100%; height: auto; margin: 0; aspect-ratio: 1 / 1; }
  .split > div, .split.turned > div { grid-area: auto; padding-inline: var(--edge); }
}
</style>" },
            new[] { "wide", "one picture over the whole width with a caption", @"<figure class=""wide"">
  <img src=""[picture]"" alt=""[what it shows]"" width=""1920"" height=""1200"" loading=""lazy"">
  <figcaption>[What it shows, when, where]</figcaption>
</figure>
<style>
.wide img { width: 100%; height: clamp(22rem, 78svh, 56rem); object-fit: cover; }
.wide figcaption { padding: .8rem var(--edge) 0; color: var(--soft); font-size: .95rem; }
@media (max-width: 52rem) { .wide img { height: auto; aspect-ratio: 4 / 5; } }
</style>" },
            new[] { "catalogue", "things with a picture each: rooms, dishes, works, products", @"<section class=""catalogue"" id=""rooms"">
  <h2>[What these are]</h2>
  <ul>
    <li><img src=""[picture]"" alt=""[what it shows]"" width=""1200"" height=""900"" loading=""lazy""><h3>[Name]</h3><p>[One line with facts]</p><b>[price, if it has one]</b></li>
  </ul>
</section>
<style>
.catalogue { padding-inline: var(--edge); }
.catalogue h2 { margin-bottom: 1.75rem; }
.catalogue ul { display: grid; grid-template-columns: repeat(12, minmax(0, 1fr)); gap: clamp(2.5rem, 5vw, 5rem) var(--gap); }
.catalogue li { grid-column: span 5; display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: .2rem 1.5rem; align-content: start; align-items: baseline; max-width: none; }
.catalogue li:is(:nth-child(4n + 1), :nth-child(4n)) { grid-column: span 7; }
.catalogue li:last-child:nth-child(odd) { grid-column: 1 / -1; }
.catalogue img { grid-column: 1 / -1; width: 100%; height: clamp(18rem, 36vw, 38rem); margin-bottom: .75rem; object-fit: cover; }
.catalogue li:last-child:nth-child(odd) img { height: clamp(20rem, 48vw, 46rem); }
.catalogue li > p { grid-column: 1; }
.catalogue li > b { grid-area: 2 / 2; font-weight: 600; font-variant-numeric: tabular-nums; white-space: nowrap; }
@media (max-width: 52rem) {
  .catalogue ul { grid-template-columns: minmax(0, 1fr); }
  .catalogue li, .catalogue li:is(:nth-child(4n + 1), :nth-child(4n)) { grid-column: 1; }
  .catalogue img, .catalogue li:last-child:nth-child(odd) img { height: auto; aspect-ratio: 4 / 3; }
}
</style>" },
            new[] { "hours", "opening hours that say whether it is open right now, or any short list of pairs", @"<section class=""section"" id=""hours"">
  <h2>Opening hours</h2>
  <p class=""now"" role=""status"" data-open=""[Open now, until {time}]"" data-shut=""[Closed now. We open {day} at {time}]"" data-days=""[Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday]"" data-zone=""[Europe/Helsinki]"" hidden></p>
  <dl class=""hours"">
    <div data-on=""1-5""><dt>[Monday to Friday]</dt><dd>[7.00 to 16.00]</dd></div>
    <div data-on=""6""><dt>[Saturday]</dt><dd>[10.00 to 14.00]</dd></div>
    <div data-on=""7""><dt>[Sunday]</dt><dd>[Closed]</dd></div>
  </dl>
</section>
<style>
#hours { grid-template-rows: auto 1fr; }
.section > .now { grid-column: 1; max-width: 16ch; font: var(--head); font-size: var(--h3); font-stretch: var(--stretch, 100%); letter-spacing: calc(var(--track) / 2); line-height: 1.25; }
.section > .now + .hours { grid-row: 1 / 3; grid-column: 2; }
.hours { display: grid; align-content: start; }
.hours .today { font-weight: 700; }
.hours > div { display: flex; justify-content: space-between; align-items: baseline; gap: 1.5rem; padding-block: .8rem; border-top: 1px solid var(--line); font-size: clamp(1.2rem, 1rem + .7vw, 1.6rem); line-height: 1.3; }
.hours dd { font-variant-numeric: tabular-nums; text-align: right; }
@media (max-width: 52rem) { .section > .now, .section > .now + .hours { grid-area: auto; } }
</style>
<script>
document.querySelectorAll('.now').forEach(now => {
  const rows = [...now.parentElement.querySelectorAll('[data-on]')], names = now.dataset.days.split(',').map(d => d.trim()), week = [];
  rows.forEach(row => {
    const [from, to = from] = row.dataset.on.split('-').map(Number), t = [...row.querySelector('dd').textContent.matchAll(/(\d{1,2})(?:[.:](\d\d))?/g)].map(m => +m[1] * 60 + +(m[2] || 0));
    for (let d = from; d <= to; d++) week[d] = { row, open: t[0], shut: t[1] };
  });
  const tell = () => {
    let here;
    try { here = new Date(new Date().toLocaleString('en-US', { timeZone: now.dataset.zone })); } catch { here = new Date(); }
    const day = here.getDay() || 7, time = here.getHours() * 60 + here.getMinutes(), write = m => `${Math.floor(m / 60)}.${String(m % 60).padStart(2, '0')}`, on = week[day];
    rows.forEach(r => r.classList.toggle('today', r === on?.row));
    let text = '';
    if (on?.shut && time >= on.open && time < on.shut) text = now.dataset.open.replace('{time}', write(on.shut));
    else for (let k = 0; k < 8 && !text; k++) {
      const d = (day - 1 + k) % 7 + 1, next = week[d];
      if (next?.shut && (k || time < next.open)) text = now.dataset.shut.replace('{day}', names[d - 1]).replace('{time}', write(next.open));
    }
    now.textContent = text;
    now.hidden = !text;
  };
  tell();
  setInterval(tell, 60000);
});
</script>" },
            new[] { "contact", "the phone number very large, email, address, and if wanted a form that works without a server", @"<section class=""section"" id=""contact"">
  <h2>[Book a walk]</h2>
  <div class=""aside reach"">
    <a class=""big"" href=""tel:[number]"">[phone]</a>
    <a href=""mailto:[address]"">[email]</a>
    <p>[When someone answers, how fast]</p>
  </div>
  <form class=""form"" action=""mailto:[address]"" data-done=""[Your mail program opens with the message. Press send there.]"" data-failed=""[That did not go through. Write to us at address instead.]"" novalidate>
    <div class=""field""><label for=""name"">[Your name]</label><input id=""name"" name=""name"" autocomplete=""name"" required data-wrong=""[Write your name]""><p class=""help""></p></div>
    <div class=""field""><label for=""mail"">[Phone or email]</label><input id=""mail"" name=""mail"" autocomplete=""email"" required data-wrong=""[Write how we can reach you]""><p class=""help""></p></div>
    <div class=""field all""><label for=""message"">[What should we know?]</label><textarea id=""message"" name=""message"" rows=""4""></textarea></div>
    <button class=""button"">[Send]</button>
    <p class=""done"" role=""status""></p>
  </form>
</section>
<style>
#contact { grid-template-rows: auto 1fr; }
.reach { display: grid; justify-items: start; container-type: inline-size; }
#contact:not(:has(.form)) .reach { grid-column: 1 / -1; }
.reach a { display: inline-flex; align-items: center; min-height: 2.75rem; }
.reach .big { font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); font-size: clamp(var(--h3), 10cqi, 8.5rem); line-height: 1.1; text-decoration: none; }
.form { grid-row: 1 / 3; display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 1.25rem 1.5rem; }
.form > .all, .form > .done { grid-column: 1 / -1; }
.form > .button { justify-self: start; }
.field { display: grid; gap: .4rem; align-content: start; }
.field label { font-weight: 600; }
.field input, .field select, .field textarea { width: 100%; min-height: 3.25rem; padding: .7rem .9rem; border: 1px solid color-mix(in oklch, var(--ink) 48%, transparent); border-radius: min(var(--radius), .6rem); background: var(--field); color: var(--field-ink); font-size: max(1em, 16px); transition: border-color .15s, box-shadow .15s; }
.field textarea { min-height: 8rem; resize: vertical; }
.field :is(input, select, textarea):focus-visible { outline: 0; border-color: var(--ink); box-shadow: 0 0 0 3px color-mix(in oklch, var(--accent) 45%, transparent); }
.field .help { color: var(--soft); font-size: .92em; }
.field .help:empty, .done:empty { display: none; }
.field.wrong :is(input, select, textarea) { border-color: color-mix(in oklch, #e02424 72%, var(--ink)); }
.field.wrong .help { color: color-mix(in oklch, #e02424 72%, var(--ink)); }
.end .field.wrong .help { color: inherit; font-weight: 600; }
@media (max-width: 52rem) { .form { grid-row: auto; } }
@media (max-width: 34rem) { .form { grid-template-columns: minmax(0, 1fr); } }
</style>
<script>
document.querySelectorAll('.form').forEach(form => {
  const check = input => {
    const field = input.closest('.field'), help = field?.querySelector('.help');
    if (!field) return true;
    const good = input.checkValidity();
    field.classList.toggle('wrong', !good);
    input.setAttribute('aria-invalid', String(!good));
    if (help) help.textContent = good ? '' : input.dataset.wrong || input.validationMessage;
    return good;
  };
  form.addEventListener('focusout', e => { if (e.target.value) check(e.target); });
  form.addEventListener('input', e => { if (e.target.closest('.wrong')) check(e.target); });
  form.addEventListener('submit', e => {
    e.preventDefault();
    const bad = [...form.elements].filter(x => x.willValidate && !check(x));
    if (bad.length) return bad[0].focus();
    const to = form.getAttribute('action'), done = form.querySelector('.done'), button = form.querySelector('.button'), data = new FormData(form);
    if (to.startsWith('mailto:')) {
      const name = x => form.querySelector(`label[for=""${form.elements[x].id}""]`)?.textContent || x;
      location.href = `${to}?subject=${encodeURIComponent(document.title)}&body=${encodeURIComponent([...data].filter(x => x[1]).map(([k, v]) => `${name(k)}: ${v}`).join('\n'))}`;
      done.textContent = form.dataset.done;
      return;
    }
    button.disabled = true;
    fetch(to, { method: 'POST', body: data, headers: { Accept: 'application/json' } })
      .then(r => { if (!r.ok) throw r; form.reset(); done.textContent = form.dataset.done; })
      .catch(() => { done.textContent = form.dataset.failed; })
      .finally(() => { button.disabled = false; });
  });
});
</script>" },
            new[] { "lines", "a headline that rises line by line", @"<h1 data-lines>One sentence that carries the whole page</h1>
<style>
[data-lines] .line { display: block; overflow: clip; padding-block: .1em .2em; margin-block: -.1em -.2em; }
[data-lines] .line > span { display: inline-block; animation: rise .95s var(--out) both; animation-delay: calc(var(--n) * 85ms); }
@keyframes rise { from { translate: 0 118%; } }
</style>
<script>
document.fonts.ready.then(() => document.querySelectorAll('[data-lines]').forEach(title => {
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  const text = title.textContent.trim().replace(/\s+/g, ' '), rows = [];
  title.textContent = '';
  for (const word of text.split(' ')) {
    const s = document.createElement('span');
    s.textContent = word;
    title.append(s, ' ');
  }
  for (const s of [...title.children]) {
    const row = rows.at(-1);
    if (row && Math.abs(row.top - s.offsetTop) < 4) row.words.push(s.textContent);
    else rows.push({ top: s.offsetTop, words: [s.textContent] });
  }
  title.textContent = '';
  rows.forEach((row, n) => {
    const line = document.createElement('span'), inner = document.createElement('span');
    line.className = 'line';
    line.style.setProperty('--n', n);
    inner.textContent = row.words.join(' ') + ' ';
    line.append(inner);
    title.append(line);
  });
  title.lastElementChild.addEventListener('animationend', () => { title.textContent = text; });
}));
</script>" },
            new[] { "fit", "a headline whose lines all fill the width, for posters and first screens. Short lines come out biggest, so break it where the word that matters stands alone", @"<h1 class=""fit""><span>Harbour</span><span>swim</span></h1>
<style>
.fit { --between: .09em; }
.fit > * { display: block; width: max-content; white-space: nowrap; line-height: 1; letter-spacing: -.02em; }
</style>
<script>
document.fonts.ready.then(() => document.querySelectorAll('.fit').forEach(title => {
  const pen = document.createElement('canvas').getContext('2d');
  const set = () => [...title.children].forEach((line, n, all) => {
    const s = getComputedStyle(line), size = 200, text = s.textTransform === 'uppercase' ? line.textContent.toUpperCase() : line.textContent;
    pen.font = `${s.fontStyle} ${s.fontWeight} ${size}px ${s.fontFamily}`;
    pen.fontStretch = { '125%': 'expanded', '75%': 'condensed', '150%': 'extra-expanded', '200%': 'ultra-expanded' }[s.fontStretch] || 'normal';
    pen.letterSpacing = parseFloat(s.letterSpacing) / parseFloat(s.fontSize) * size + 'px';
    const ink = pen.measureText(text), left = ink.actualBoundingBoxLeft;
    const to = title.clientWidth / (left + ink.actualBoundingBoxRight);
    const base = (size - ink.fontBoundingBoxAscent - ink.fontBoundingBoxDescent) / 2 + ink.fontBoundingBoxAscent;
    line.style.fontSize = size * to + 'px';
    line.style.marginLeft = left * to + 'px';
    line.style.marginTop = (ink.actualBoundingBoxAscent - base) * to + 'px';
    line.style.marginBottom = `calc(${(base + ink.actualBoundingBoxDescent - size) * to}px + ${n + 1 < all.length ? 'var(--between)' : '0px'})`;
  });
  set();
  new ResizeObserver(set).observe(title.parentElement);
}));
</script>" },
            new[] { "lens", "the pointer opens a second picture inside the first", @"<figure class=""lens"">
  <img src=""day.jpg"" alt=""The square by day"" width=""1600"" height=""1000"">
  <img src=""night.jpg"" alt="""" width=""1600"" height=""1000"">
</figure>
<style>
@property --r { syntax: ""<length>""; inherits: true; initial-value: 0px; }
.lens { --x: 64%; --y: 42%; --r: 15vmin; position: relative; overflow: clip; touch-action: pan-y; transition: --r .5s var(--out); }
.lens img { width: 100%; height: 100%; object-fit: cover; }
.lens img + img { position: absolute; inset: 0; mask-image: radial-gradient(circle var(--r) at var(--x) var(--y), #000 82%, transparent); }
.lens.near { --r: 24vmin; }
</style>
<script>
document.querySelectorAll('.lens').forEach(lens => {
  const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  let to = null, at = null, on = 0;
  const step = () => {
    at = at && !calm ? at.map((v, i) => v + (to[i] - v) * .16) : [...to];
    lens.style.setProperty('--x', at[0] + 'px');
    lens.style.setProperty('--y', at[1] + 'px');
    on = Math.hypot(to[0] - at[0], to[1] - at[1]) > .3 ? requestAnimationFrame(step) : 0;
  };
  lens.addEventListener('pointermove', e => {
    const r = lens.getBoundingClientRect();
    to = [e.clientX - r.left, e.clientY - r.top];
    if (!at) at = [r.width * .64, r.height * .42];
    lens.classList.add('near');
    if (!on) on = requestAnimationFrame(step);
  });
  lens.addEventListener('pointerleave', () => lens.classList.remove('near'));
});
</script>" },
            new[] { "depth", "layers that follow the pointer", @"<div class=""depth"">
  <img src=""coast.jpg"" alt=""The coast in fog"" width=""1800"" height=""1100"" data-near="".35"">
  <h2 data-near="".8"">Closer than it looks</h2>
  <img class=""thing"" src=""lamp.png"" alt=""The lamp"" width=""700"" height=""900"" data-near=""1.6"">
</div>
<style>
.depth { --mx: 0; --my: 0; position: relative; display: grid; place-items: center; overflow: clip; isolation: isolate; }
.depth > * { grid-area: 1 / 1; translate: calc(var(--mx) * var(--near, 1) * -14px) calc(var(--my) * var(--near, 1) * -10px); }
.depth > img:first-child { width: 100%; height: 100%; object-fit: cover; scale: 1.05; }
.depth .thing { width: min(38%, 22rem); }
</style>
<script>
if (matchMedia('(prefers-reduced-motion: no-preference) and (hover: hover)').matches) document.querySelectorAll('.depth').forEach(scene => {
  for (const layer of scene.children) layer.style.setProperty('--near', layer.dataset.near || 1);
  let to = [0, 0], at = [0, 0], on = 0;
  const step = () => {
    at = at.map((v, i) => v + (to[i] - v) * .09);
    scene.style.setProperty('--mx', at[0].toFixed(4));
    scene.style.setProperty('--my', at[1].toFixed(4));
    on = Math.hypot(to[0] - at[0], to[1] - at[1]) > .002 ? requestAnimationFrame(step) : 0;
  };
  const aim = p => { to = p; if (!on) on = requestAnimationFrame(step); };
  scene.addEventListener('pointermove', e => {
    const r = scene.getBoundingClientRect();
    aim([(e.clientX - r.left) / r.width * 2 - 1, (e.clientY - r.top) / r.height * 2 - 1]);
  });
  scene.addEventListener('pointerleave', () => aim([0, 0]));
});
</script>" },
            new[] { "glass", "a picture behind ribbed glass, text sharp in front", @"<figure class=""ribbed"" style=""--picture: url(orchard.jpg)""><h2>Under glass</h2></figure>
<style>
.ribbed { position: relative; display: grid; align-content: end; min-height: 70svh; padding: var(--edge); overflow: clip; isolation: isolate; background: var(--picture) center / cover; color: #fff; }
.ribbed canvas { position: absolute; inset: 0; z-index: -1; width: 100%; height: 100%; }
</style>
<script>
document.querySelectorAll('.ribbed').forEach(box => {
  const picture = new Image(), glass = document.createElement('canvas'), pen = glass.getContext('2d');
  const rib = 34, bend = .72;
  const draw = () => {
    const w = glass.width = box.clientWidth * devicePixelRatio, h = glass.height = box.clientHeight * devicePixelRatio;
    const k = Math.max(w / picture.width, h / picture.height), left = (picture.width - w / k) / 2, top = (picture.height - h / k) / 2;
    const wide = rib * devicePixelRatio, slices = 12;
    for (let x = 0; x < w; x += wide)
      for (let s = 0; s < slices; s++) {
        const u = (s + .5) / slices * 2 - 1, from = x + wide / 2 + wide * bend * 1.6 * Math.asin(u) / 1.57;
        pen.drawImage(picture, Math.max(0, Math.min(picture.width - 1, left + from / k)), top, Math.max(1, wide / slices / k), h / k, x + s * wide / slices, 0, wide / slices + 1, h);
      }
    const shine = pen.createLinearGradient(0, 0, wide, 0);
    [[0, 'rgb(0 0 0 / .22)'], [.18, 'rgb(0 0 0 / .02)'], [.5, 'rgb(255 255 255 / .1)'], [.82, 'rgb(0 0 0 / .02)'], [1, 'rgb(0 0 0 / .22)']].forEach(s => shine.addColorStop(...s));
    pen.fillStyle = shine;
    for (let x = 0; x < w; x += wide) { pen.setTransform(1, 0, 0, 1, x, 0); pen.fillRect(0, 0, wide, h); }
    pen.setTransform(1, 0, 0, 1, 0, 0);
  };
  picture.onload = () => { box.prepend(glass); new ResizeObserver(draw).observe(box); };
  picture.src = getComputedStyle(box).getPropertyValue('--picture').trim().slice(4, -1).replace(/[""']/g, '');
});
</script>" },
            new[] { "stage", "a picture that stays and changes while the text scrolls", @"<section class=""stage"">
  <article class=""on"">
    <figure><img src=""dough.jpg"" alt=""Dough on the table"" width=""1200"" height=""1200""></figure>
    <div><h3>Nine in the evening</h3><p>The first thing that happens, in two or three lines.</p></div>
  </article>
  <article>
    <figure><img src=""oven.jpg"" alt=""Loaves in the oven"" width=""1200"" height=""1200""></figure>
    <div><h3>Three at night</h3><p>What changes next.</p></div>
  </article>
  <article>
    <figure><img src=""shop.jpg"" alt=""The shelf at seven"" width=""1200"" height=""1200""></figure>
    <div><h3>Seven, doors open</h3><p>Where it ends.</p></div>
  </article>
</section>
<style>
.stage article { display: grid; gap: 1.25rem; padding-block: 1.5rem; }
.stage figure { overflow: clip; aspect-ratio: 4 / 3; border-radius: var(--radius); background: var(--raised); }
.stage figure > * { width: 100%; height: 100%; object-fit: cover; }
@media (min-width: 52rem) {
  .stage { display: grid; grid-template-columns: 1.15fr 1fr; column-gap: clamp(2rem, 7vw, 7rem); }
  .stage article { display: contents; }
  .stage figure { grid-area: 1 / 1 / 4; position: sticky; top: 10svh; height: 80svh; aspect-ratio: auto; opacity: 0; transition: opacity .5s; }
  .stage figure > * { scale: 1.06; transition: scale 1.1s var(--out); }
  .stage .on figure { opacity: 1; z-index: 1; }
  .stage .on figure > * { scale: 1; }
  .stage article > div { grid-column: 2; min-height: 90svh; align-content: center; }
}
</style>
<script>
document.querySelectorAll('.stage').forEach(stage => {
  const steps = [...stage.children];
  const middle = new IntersectionObserver(list => list.forEach(e => {
    if (e.isIntersecting) steps.forEach(s => s.classList.toggle('on', s.contains(e.target)));
  }), { rootMargin: '-50% 0px -50% 0px' });
  steps.forEach(s => middle.observe(s.lastElementChild));
});
</script>" },
            new[] { "scrub", "a picture that opens or a line that draws itself with the scroll", @"<figure class=""scrub opens""><img src=""valley.jpg"" alt=""The valley from the ridge"" width=""2000"" height=""1200""></figure>
<svg class=""scrub draws"" viewBox=""0 0 600 200"" aria-hidden=""true""><path pathLength=""1"" d=""M10 180C120 60 220 190 320 90S520 40 590 20"" fill=""none"" stroke=""currentColor"" stroke-width=""3""/></svg>
<style>
@property --p { syntax: '<number>'; inherits: true; initial-value: 1; }
@keyframes pass { from { --p: 0; } to { --p: 1; } }
@supports (animation-timeline: view()) {
  @media (prefers-reduced-motion: no-preference) {
    .scrub { animation: pass linear both; animation-timeline: view(); animation-range: entry 10% cover 50%; }
  }
}
.scrub.opens { overflow: clip; }
.opens { clip-path: inset(calc((1 - var(--p)) * 9%) calc((1 - var(--p)) * 16%) round calc((1 - var(--p)) * 28px)); }
.opens > * { scale: calc(1.12 - var(--p) * .12); }
.draws path { stroke-dasharray: 1; stroke-dashoffset: calc(1 - var(--p)); }
</style>" },
            new[] { "reveal", "things that arrive once on scroll. For a few, not for all", @"<section data-reveal>...</section>
<ul><li data-reveal style=""--n:0"">...</li><li data-reveal style=""--n:1"">...</li></ul>
<style>
.waiting { opacity: 0; translate: 0 16px; }
.waiting.here { opacity: 1; translate: none; transition: opacity .7s var(--out), translate .7s var(--out); transition-delay: calc(var(--n, 0) * 70ms); }
</style>
<script>
if (matchMedia('(prefers-reduced-motion: no-preference)').matches) {
  const watch = new IntersectionObserver(list => list.forEach(e => {
    if (e.isIntersecting) { e.target.classList.add('here'); watch.unobserve(e.target); }
  }), { rootMargin: '0px 0px -10% 0px' });
  document.querySelectorAll('[data-reveal]').forEach(el => {
    if (el.getBoundingClientRect().top > innerHeight) { el.classList.add('waiting'); watch.observe(el); }
  });
}
</script>" },
            new[] { "gallery", "pictures in a strip that snaps, with arrows and keyboard", @"<section class=""gallery"" aria-label=""The rooms"">
  <ul>
    <li><figure><img src=""attic.jpg"" alt=""Attic room"" width=""900"" height=""1100""><figcaption>Attic, two beds</figcaption></figure></li>
    <li><figure><img src=""garden.jpg"" alt=""Garden room"" width=""900"" height=""1100""><figcaption>Garden, own door</figcaption></figure></li>
  </ul>
  <div class=""steps"">
    <button data-step=""-1"" aria-label=""Previous""></button>
    <button data-step=""1"" aria-label=""Next""></button>
  </div>
</section>
<style>
.gallery ul { display: flex; gap: clamp(1rem, 2.5vw, 2rem); margin-inline: calc(-1 * var(--edge, 1.25rem)); padding: 0 var(--edge, 1.25rem); overflow-x: auto; scroll-snap-type: x mandatory; scroll-padding-inline: var(--edge, 1.25rem); scrollbar-width: none; list-style: none; }
.gallery li { flex: 0 0 min(78%, 24rem); scroll-snap-align: start; }
.gallery figure > img { width: 100%; aspect-ratio: 4 / 5; object-fit: cover; border-radius: var(--radius); }
.gallery figcaption { padding-top: .75rem; }
.gallery .steps { display: flex; gap: .5rem; margin-top: 1rem; }
.gallery .steps button { display: grid; place-items: center; width: 2.75rem; height: 2.75rem; border: 0; border-radius: 50%; background: color-mix(in oklch, var(--ink) 8%, transparent); cursor: pointer; transition: background-color .15s, opacity .2s, scale .16s var(--out); }
.gallery .steps button::before { content: """"; width: .6rem; height: .6rem; border: solid currentColor; border-width: 2px 2px 0 0; rotate: 45deg; translate: -2px; }
.gallery .steps [data-step=""-1""]::before { rotate: 225deg; translate: 2px; }
.gallery .steps button:active { scale: .94; }
.gallery .steps button:disabled { opacity: .35; cursor: default; }
@media (hover: hover) { .gallery .steps button:hover:enabled { background: color-mix(in oklch, var(--ink) 15%, transparent); } }
</style>
<script>
document.querySelectorAll('.gallery').forEach(gallery => {
  const strip = gallery.querySelector('ul'), [back, on] = gallery.querySelectorAll('[data-step]');
  const state = () => {
    back.disabled = strip.scrollLeft < 4;
    on.disabled = strip.scrollLeft + strip.clientWidth > strip.scrollWidth - 4;
  };
  const step = by => strip.scrollBy({ left: by * (strip.children[1].offsetLeft - strip.children[0].offsetLeft), behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
  back.onclick = () => step(-1);
  on.onclick = () => step(1);
  strip.addEventListener('scroll', state, { passive: true });
  new ResizeObserver(state).observe(strip);
});
</script>" },
            new[] { "header", "a header with a phone menu", @"<header class=""top"">
  <a class=""name"" href=""/"">Name of the place</a>
  <nav id=""pages"" popover aria-label=""Pages"">
    <a href=""#menu"">Menu</a>
    <a href=""#hours"">Hours</a>
    <a href=""#find"">Find us</a>
  </nav>
  <button class=""more"" popovertarget=""pages"">Menu</button>
</header>
<style>
.top { position: sticky; top: 0; z-index: 10; display: flex; align-items: center; justify-content: space-between; gap: 1.5rem; padding: .75rem var(--edge, 1.25rem); background: var(--ground); transition: translate .35s var(--out), box-shadow .2s; }
.top.moved { box-shadow: 0 1px 0 var(--line); }
.top.away:not(:focus-within, :has(:popover-open)) { translate: 0 -100%; }
.top a { display: inline-flex; align-items: center; min-height: 2.75rem; text-decoration: none; }
.top .name { font-weight: 700; }
.top nav { position: static; display: flex; gap: 1.75rem; margin: 0; padding: 0; border: 0; background: none; color: inherit; }
.top nav a:hover { text-decoration: underline; }
.top .more { display: none; }
@media (max-width: 44rem) {
  .top .more { display: inline-flex; align-items: center; min-height: 2.75rem; padding: 0 1rem; border: 0; border-radius: var(--radius); background: color-mix(in oklch, var(--ink) 8%, transparent); font-weight: 600; }
  .top nav { position: fixed; inset: 0 0 auto; display: none; flex-direction: column; gap: 0; width: 100%; padding: 4.25rem var(--edge, 1.25rem) 1.5rem; background: var(--raised); box-shadow: 0 24px 48px -16px rgb(0 0 0 / .35); translate: 0 -1rem; opacity: 0; transition: opacity .2s, translate .3s var(--out), display .3s allow-discrete, overlay .3s allow-discrete; }
  .top nav:popover-open { display: flex; opacity: 1; translate: 0 0; }
  @starting-style { .top nav:popover-open { opacity: 0; translate: 0 -1rem; } }
  .top nav a { min-height: 3.5rem; border-bottom: 1px solid var(--line); font-size: 1.35rem; }
}
</style>
<script>
{
  const top = document.querySelector('.top'), pages = document.getElementById('pages');
  let last = scrollY;
  addEventListener('scroll', () => {
    const y = scrollY;
    top.classList.toggle('moved', y > 8);
    if (Math.abs(y - last) > 6) { top.classList.toggle('away', y > last && y > 200); last = y; }
  }, { passive: true });
  pages.addEventListener('click', e => { if (e.target.closest('a') && pages.matches(':popover-open')) pages.hidePopover(); });
}
</script>" },
            new[] { "button", "button and link button: hover, pressed, busy, disabled", @"<button class=""button"">Save changes</button>
<a class=""button quiet"" href=""/menu"">See the menu</a>
<style>
.button { display: inline-flex; align-items: center; justify-content: center; gap: .5em; min-height: 2.75rem; padding: .5em 1.15em; border: 0; border-radius: var(--radius); background: var(--accent); color: var(--on-accent); font-weight: 600; line-height: 1.2; text-decoration: none; cursor: pointer; user-select: none; transition: background-color .15s, scale .16s var(--out); }
.button:active { scale: .97; }
.button.quiet { background: transparent; color: var(--ink); box-shadow: inset 0 0 0 1px var(--line); }
@media (hover: hover) {
  .button:hover { background: color-mix(in oklch, var(--accent), var(--ink) 14%); }
  .button.quiet:hover { background: color-mix(in oklch, var(--ink) 7%, transparent); }
}
.button:disabled { opacity: .5; cursor: default; scale: 1; }
.button[aria-busy=true] { color: transparent; pointer-events: none; background-image: none; position: relative; }
.button[aria-busy=true]::after { content: """"; position: absolute; width: 1.1em; height: 1.1em; border-radius: 50%; border: 2px solid var(--on-accent); border-right-color: transparent; animation: turn .7s linear infinite; }
@keyframes turn { to { rotate: 1turn; } }
</style>" },
            new[] { "menu", "a menu that grows out of its button, with the keyboard", @"<button class=""button quiet"" popovertarget=""sort-menu"">Sort by</button>
<div id=""sort-menu"" popover class=""menu"" role=""menu"">
  <button role=""menuitem"">Newest first</button>
  <button role=""menuitem"">Price, low to high</button>
  <hr>
  <button role=""menuitem"">Clear</button>
</div>
<style>
.menu { position: fixed; inset: auto; margin: 0; min-width: 12rem; padding: .35rem; border: 0; border-radius: calc(var(--radius) + .35rem); background: var(--raised); color: var(--ink); box-shadow: 0 0 0 1px var(--line), 0 12px 32px -8px rgb(0 0 0 / .28); transform-origin: var(--ox, 0) var(--oy, 0); opacity: 0; scale: .96; transition: opacity .14s, scale .14s, display .14s allow-discrete, overlay .14s allow-discrete; }
.menu:popover-open { opacity: 1; scale: 1; transition-duration: .2s; transition-timing-function: var(--out); }
@starting-style { .menu:popover-open { opacity: 0; scale: .96; } }
.menu > button, .menu > a { display: flex; align-items: center; gap: .6em; width: 100%; min-height: 2.5rem; padding: .4rem .75rem; border: 0; border-radius: var(--radius); background: none; text-align: start; text-decoration: none; cursor: pointer; }
.menu > button:hover, .menu > a:hover, .menu > :focus-visible { background: color-mix(in oklch, var(--ink) 8%, transparent); outline: 0; }
.menu > hr { margin: .35rem .75rem; border: 0; border-top: 1px solid var(--line); }
</style>
<script>
document.querySelectorAll('.menu[popover]').forEach(menu => {
  const opener = document.querySelector(`[popovertarget=""${menu.id}""]`), items = [...menu.querySelectorAll('button, a')];
  let from = 0;
  menu.addEventListener('toggle', e => {
    if (e.newState !== 'open') return;
    from = scrollY;
    const r = opener.getBoundingClientRect(), w = menu.offsetWidth, h = menu.offsetHeight;
    const left = r.left + w > innerWidth - 8, up = r.bottom + h + 8 > innerHeight && r.top > h + 8;
    menu.style.left = Math.max(8, left ? r.right - w : r.left) + 'px';
    menu.style.top = (up ? r.top - h - 6 : r.bottom + 6) + 'px';
    menu.style.setProperty('--ox', left ? '100%' : '0');
    menu.style.setProperty('--oy', up ? '100%' : '0');
    items[0].focus({ focusVisible: false });
  });
  menu.addEventListener('keydown', e => {
    const step = { ArrowDown: 1, ArrowUp: -1 }[e.key];
    if (!step) return;
    e.preventDefault();
    items[(items.indexOf(document.activeElement) + step + items.length) % items.length].focus();
  });
  menu.addEventListener('click', e => { if (e.target.closest('button, a')) menu.hidePopover(); });
  addEventListener('scroll', () => { if (Math.abs(scrollY - from) > 60 && menu.matches(':popover-open')) menu.hidePopover(); }, { passive: true });
});
</script>" },
            new[] { "dialog", "a dialog, a bottom sheet on phones", @"<button class=""button"" data-open=""booking"">Book a table</button>
<dialog id=""booking"" aria-labelledby=""booking-title"">
  <h2 id=""booking-title"">Book a table</h2>
  <p>...</p>
  <button class=""button quiet"" data-close>Not now</button>
</dialog>
<style>
dialog { margin: auto; width: min(30rem, calc(100vw - 2rem)); max-height: calc(100svh - 2rem); overflow: auto; overscroll-behavior: contain; padding: clamp(1.25rem, 4vw, 2rem); border: 0; border-radius: calc(var(--radius) * 1.5); background: var(--raised); color: var(--ink); box-shadow: 0 0 0 1px var(--line), 0 24px 64px -16px rgb(0 0 0 / .4); opacity: 0; scale: .97; transition: opacity .16s, scale .16s, translate .22s, display .22s allow-discrete, overlay .22s allow-discrete; }
dialog[open] { opacity: 1; scale: 1; translate: 0 0; transition-duration: .24s, .24s, .42s, .42s, .42s; transition-timing-function: var(--out); }
dialog::backdrop { background: rgb(0 0 0 / 0); transition: background-color .24s, display .24s allow-discrete, overlay .24s allow-discrete; }
dialog[open]::backdrop { background: rgb(0 0 0 / .45); }
@starting-style {
  dialog[open] { opacity: 0; scale: .97; }
  dialog[open]::backdrop { background: rgb(0 0 0 / 0); }
}
@media (max-width: 40rem) {
  dialog { margin: auto 0 0; width: 100%; max-width: 100%; border-radius: 20px 20px 0 0; opacity: 1; scale: 1; translate: 0 100%; }
  @starting-style { dialog[open] { opacity: 1; scale: 1; translate: 0 100%; } }
}
html:has(dialog[open]) { overflow: hidden; }
</style>
<script>
document.addEventListener('click', e => {
  const open = e.target.closest('[data-open]'), close = e.target.closest('[data-close]');
  if (open) document.getElementById(open.dataset.open).showModal();
  if (close) close.closest('dialog').close();
  if (e.target.matches('dialog[open]')) {
    const r = e.target.getBoundingClientRect();
    if (e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom) e.target.close();
  }
});
</script>" },
            new[] { "tabs", "tabs with a mark that slides", @"<div class=""tabs"">
  <div role=""tablist"" aria-label=""Opening hours"">
    <button role=""tab"" aria-controls=""summer"" aria-selected=""true"">Summer</button>
    <button role=""tab"" aria-controls=""winter"" aria-selected=""false"" tabindex=""-1"">Winter</button>
  </div>
  <div role=""tabpanel"" id=""summer"">...</div>
  <div role=""tabpanel"" id=""winter"" hidden>...</div>
</div>
<style>
[role=tablist] { position: relative; display: inline-flex; gap: .25rem; padding: .25rem; border-radius: calc(var(--radius) + .25rem); background: color-mix(in oklch, var(--ink) 7%, transparent); }
[role=tablist]::before { content: """"; position: absolute; inset: .25rem auto .25rem 0; width: var(--w, 0); translate: var(--x, 0); border-radius: var(--radius); background: var(--raised); box-shadow: 0 0 0 1px var(--line), 0 1px 3px rgb(0 0 0 / .1); }
[role=tablist].ready::before { transition: translate .28s var(--out), width .28s var(--out); }
[role=tab] { position: relative; min-height: 2.5rem; padding: .4rem 1rem; border: 0; border-radius: var(--radius); background: none; color: var(--soft); cursor: pointer; transition: color .15s; }
[role=tab]:hover, [role=tab][aria-selected=true] { color: var(--ink); }
[role=tabpanel] { padding-top: 1.25rem; }
</style>
<script>
document.querySelectorAll('[role=tablist]').forEach(list => {
  const tabs = [...list.querySelectorAll('[role=tab]')];
  const mark = () => {
    const on = tabs.find(t => t.ariaSelected === 'true');
    list.style.setProperty('--x', on.offsetLeft + 'px');
    list.style.setProperty('--w', on.offsetWidth + 'px');
  };
  const pick = tab => {
    tabs.forEach(t => {
      t.ariaSelected = String(t === tab);
      t.tabIndex = t === tab ? 0 : -1;
      document.getElementById(t.getAttribute('aria-controls')).hidden = t !== tab;
    });
    mark();
  };
  list.addEventListener('click', e => e.target.closest('[role=tab]') && pick(e.target.closest('[role=tab]')));
  list.addEventListener('keydown', e => {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
    if (!step) return;
    const next = tabs[(tabs.indexOf(document.activeElement) + step + tabs.length) % tabs.length];
    next.focus();
    pick(next);
  });
  new ResizeObserver(mark).observe(list);
  mark();
  requestAnimationFrame(() => requestAnimationFrame(() => list.classList.add('ready')));
});
</script>" },
            new[] { "accordion", "questions and answers that open smoothly", @"<div class=""answers"">
  <details name=""answers""><summary>Can I bring a dog?</summary><div><p>Yes, on the terrace.</p></div></details>
  <details name=""answers""><summary>Is there parking?</summary><div><p>Behind the house, twelve places.</p></div></details>
</div>
<style>
.answers details { border-bottom: 1px solid var(--line); }
.answers summary { display: flex; align-items: center; justify-content: space-between; gap: 1rem; min-height: 3.25rem; padding-block: .75rem; font-weight: 600; cursor: pointer; list-style: none; }
.answers summary::-webkit-details-marker { display: none; }
.answers summary::after { content: """"; flex: none; width: .55rem; height: .55rem; margin-inline-end: .3rem; border: solid currentColor; border-width: 0 1.5px 1.5px 0; rotate: 45deg; translate: 0 -2px; transition: rotate .25s var(--out), translate .25s var(--out); }
.answers details[open] summary::after { rotate: 225deg; translate: 0 2px; }
.answers details > div { padding-bottom: 1.25rem; max-width: 62ch; }
.answers details::details-content { block-size: 0; overflow: clip; transition: block-size .3s var(--out), content-visibility .3s allow-discrete; }
.answers details[open]::details-content { block-size: auto; }
</style>" },
            new[] { "toast", "short messages that wait while they are read", @"<div class=""toasts"" role=""status""></div>
<style>
.toasts { position: fixed; inset: auto 1rem 1rem auto; z-index: 50; display: grid; gap: .5rem; justify-items: end; pointer-events: none; }
.toast { display: flex; align-items: center; gap: 1rem; max-width: min(26rem, calc(100vw - 2rem)); padding: .75rem 1rem; border-radius: var(--radius); background: var(--ink); color: var(--ground); box-shadow: 0 12px 32px -8px rgb(0 0 0 / .35); pointer-events: auto; transition: opacity .3s, translate .35s var(--out); }
.toast button { border: 0; background: none; color: inherit; font-weight: 600; text-decoration: underline; text-underline-offset: .2em; cursor: pointer; }
.toast.leaves { opacity: 0; translate: 0 .5rem; transition-duration: .18s; }
@starting-style { .toast { opacity: 0; translate: 0 1.25rem; } }
</style>
<script>
function toast(text, action, act) {
  const box = document.createElement('div');
  box.className = 'toast';
  box.append(text);
  if (action) {
    const b = document.createElement('button');
    b.textContent = action;
    b.onclick = () => { act(); leave(); };
    box.append(b);
  }
  let timer;
  const leave = () => { clearTimeout(timer); box.classList.add('leaves'); setTimeout(() => box.remove(), 200); };
  const wait = () => { timer = setTimeout(leave, action ? 7000 : 4000); };
  box.onpointerenter = () => clearTimeout(timer);
  box.onpointerleave = wait;
  document.querySelector('.toasts').append(box);
  wait();
}
</script>" },
            new[] { "field", "a form that checks when a field is left, with errors in place", @"<form class=""form"" novalidate>
  <div class=""field"">
    <label for=""mail"">Email</label>
    <input id=""mail"" name=""mail"" type=""email"" autocomplete=""email"" required aria-describedby=""mail-help"" data-wrong=""Write the address like name@example.com"">
    <p id=""mail-help"" class=""help"">Only used to confirm the booking.</p>
  </div>
  <button class=""button"">Send</button>
</form>
<style>
.form { display: grid; gap: 1.25rem; }
.form > button { justify-self: start; }
.field { display: grid; gap: .4rem; }
.field label { font-weight: 600; }
.field input, .field select, .field textarea { width: 100%; min-height: 2.75rem; padding: .55rem .8rem; border: 1px solid color-mix(in oklch, var(--ink) 45%, transparent); border-radius: var(--radius); background: var(--raised); font-size: max(1rem, 16px); transition: border-color .15s, box-shadow .15s; }
.field textarea { min-height: 7rem; resize: vertical; }
.field :is(input, select, textarea):focus-visible { outline: 0; border-color: var(--accent); box-shadow: 0 0 0 3px color-mix(in oklch, var(--accent) 30%, transparent); }
.field .help { color: var(--soft); font-size: .9em; }
.field.wrong :is(input, select, textarea) { border-color: color-mix(in oklch, #e02424 72%, var(--ink)); }
.field.wrong .help { color: color-mix(in oklch, #e02424 72%, var(--ink)); }
</style>
<script>
document.querySelectorAll('.form').forEach(form => {
  const check = input => {
    const field = input.closest('.field'), help = field?.querySelector('.help');
    if (!field) return true;
    const good = input.checkValidity();
    field.classList.toggle('wrong', !good);
    input.setAttribute('aria-invalid', String(!good));
    if (help) {
      help.dataset.hint ??= help.textContent;
      help.textContent = good ? help.dataset.hint : input.dataset.wrong || input.validationMessage;
    }
    return good;
  };
  form.addEventListener('focusout', e => { if (e.target.value) check(e.target); });
  form.addEventListener('input', e => { if (e.target.closest('.wrong')) check(e.target); });
  form.addEventListener('submit', e => {
    e.preventDefault();
    const bad = [...form.elements].filter(x => x.willValidate && !check(x));
    if (bad.length) return bad[0].focus();
    form.dispatchEvent(new CustomEvent('ready', { detail: Object.fromEntries(new FormData(form)) }));
  });
});
</script>" },
            new[] { "code", "a one-time code that sends itself", @"<form class=""code"" novalidate>
  <h2 id=""code-title"">Enter the code</h2>
  <p>Sent to +358 40 123 4567</p>
  <label class=""tiles""><input name=""code"" inputmode=""numeric"" autocomplete=""one-time-code"" maxlength=""6"" pattern=""[0-9]{6}"" aria-labelledby=""code-title"" required></label>
  <p class=""said"" role=""status""></p>
</form>
<style>
.code { display: grid; gap: .75rem; justify-items: center; text-align: center; }
.tiles { --w: clamp(2.5rem, 11vw, 3.25rem); position: relative; display: block; margin-top: .75rem; }
.tiles input { width: calc(var(--w) * 6.6); height: calc(var(--w) * 1.15); border: 0; outline: 0; background: none; color: transparent; caret-color: transparent; font-size: 1rem; }
.tiles span { position: absolute; top: 0; left: calc(var(--i) * var(--w) * 1.12); display: grid; place-items: center; width: var(--w); height: 100%; border-radius: var(--radius); background: var(--raised); box-shadow: 0 0 0 1px var(--line); font-size: 1.5rem; font-weight: 600; font-variant-numeric: tabular-nums; pointer-events: none; transition: box-shadow .15s; }
.tiles span b { animation: land .18s var(--out); }
.tiles:focus-within span.next { box-shadow: 0 0 0 2px var(--accent); }
.said { min-height: 1.6em; }
.code.wrong .tiles { animation: no .36s; }
@keyframes land { from { opacity: 0; scale: .7; } }
@keyframes no { 17% { translate: -10px; } 34% { translate: 10px; } 51% { translate: -6px; } 68% { translate: 6px; } 85% { translate: -3px; } }
</style>
<script>
document.querySelectorAll('.code').forEach(form => {
  const input = form.elements.code, tiles = [...Array(6)].map((_, i) => {
    const t = document.createElement('span');
    t.style.setProperty('--i', i);
    t.setAttribute('aria-hidden', 'true');
    input.after(t);
    return t;
  });
  const show = () => tiles.forEach((t, i) => {
    const c = input.value[i] || '';
    if (t.textContent !== c) t.innerHTML = c && '<b>' + c + '</b>';
    t.classList.toggle('next', i === Math.min(input.value.length, 5));
  });
  input.addEventListener('input', () => {
    input.value = input.value.replace(/\D/g, '').slice(0, 6);
    form.classList.remove('wrong');
    show();
    if (input.value.length === 6) form.requestSubmit();
  });
  form.addEventListener('submit', async e => {
    e.preventDefault();
    const said = form.querySelector('.said');
    said.textContent = 'Checking';
    const ok = await checkCode(input.value);
    said.textContent = ok ? 'Done, you are in' : 'That code is wrong. Try again.';
    if (!ok) { form.classList.add('wrong'); input.value = ''; show(); input.focus(); }
  });
  show();
});
async function checkCode(code) { await new Promise(r => setTimeout(r, 600)); return code === '482913'; }
</script>" },
            new[] { "table", "a table that sorts, keeps its head and works on phones", @"<div class=""sheet-scroll"" tabindex=""0"" role=""region"" aria-label=""Prices"">
  <table class=""data"">
    <thead><tr><th>Part</th><th data-number>In stock</th><th data-number>Price</th></tr></thead>
    <tbody>
      <tr><td>Chain, 9-speed</td><td data-number>14</td><td data-number>24.90</td></tr>
      <tr><td>Brake pads</td><td data-number>32</td><td data-number>11.50</td></tr>
    </tbody>
  </table>
</div>
<style>
.sheet-scroll { overflow: auto; max-height: 32rem; border-radius: var(--radius); background: linear-gradient(to right, var(--ground) 30%, transparent) 0 / 40px 100% no-repeat local, linear-gradient(to left, var(--ground) 30%, transparent) 100% / 40px 100% no-repeat local, linear-gradient(to right, color-mix(in oklch, var(--ink) 18%, transparent), transparent) 0 / 14px 100% no-repeat scroll, linear-gradient(to left, color-mix(in oklch, var(--ink) 18%, transparent), transparent) 100% / 14px 100% no-repeat scroll; }
.data { width: 100%; border-collapse: separate; border-spacing: 0; font-variant-numeric: tabular-nums; }
.data th, .data td { padding: .65rem .9rem; border-bottom: 1px solid var(--line); text-align: start; white-space: nowrap; }
.data th { position: sticky; top: 0; z-index: 1; background: var(--ground); color: var(--soft); font-weight: 600; }
.data [data-number] { text-align: end; }
.data tbody tr:last-child td { border-bottom: 0; }
.data th button { display: inline-flex; align-items: center; gap: .35em; margin: -.35rem; padding: .35rem; border: 0; background: none; color: inherit; font-weight: inherit; cursor: pointer; }
.data [data-number] button { flex-direction: row-reverse; }
.data th button::after { content: """"; border: .3em solid transparent; border-bottom-color: currentColor; border-top: 0; opacity: 0; transition: rotate .2s var(--out), opacity .15s; }
@media (pointer: coarse) { .data th button { min-height: 2.75rem; } }
.data th button:hover::after { opacity: .45; }
.data th[aria-sort] button::after { opacity: 1; }
.data th[aria-sort=descending] button::after { rotate: 180deg; }
@media (hover: hover) { .data tbody tr:hover td { background: color-mix(in oklch, var(--ink) 4%, transparent); } }
</style>
<script>
document.querySelectorAll('.data').forEach(table => {
  const heads = [...table.tHead.rows[0].cells], body = table.tBodies[0];
  heads.forEach((head, column) => {
    const button = document.createElement('button');
    button.textContent = head.textContent;
    head.replaceChildren(button);
    button.onclick = () => {
      const down = head.ariaSort === 'ascending', number = 'number' in head.dataset;
      heads.forEach(h => h.removeAttribute('aria-sort'));
      head.ariaSort = down ? 'descending' : 'ascending';
      const value = row => row.cells[column].dataset.value ?? row.cells[column].textContent.trim();
      const order = (a, b) => number ? parseFloat(value(a).replace(/[^\d.-]/g, '')) - parseFloat(value(b).replace(/[^\d.-]/g, '')) : value(a).localeCompare(value(b), undefined, { numeric: true });
      body.append(...[...body.rows].sort((a, b) => down ? order(b, a) : order(a, b)));
    };
  });
});
</script>" },
            new[] { "chart", "a line chart with a readout, from real numbers", @"<figure class=""chart"" id=""sales""></figure>
<style>
.chart { position: relative; font-variant-numeric: tabular-nums; }
.chart svg { width: 100%; height: auto; overflow: visible; }
.chart .grid { stroke: var(--line); }
.chart text { fill: var(--soft); font-size: 13px; }
.chart .line { fill: none; stroke: var(--c); stroke-width: 2.25; stroke-linejoin: round; stroke-linecap: round; }
.chart .last { fill: var(--c); font-weight: 600; }
.chart .bar { fill: var(--c); }
.chart .spot { fill: var(--c); stroke: var(--ground); stroke-width: 2; }
.chart .read { stroke: var(--soft); stroke-dasharray: 2 3; }
.chart output { position: absolute; top: 0; left: 0; padding: .4rem .65rem; border-radius: var(--radius); background: var(--ink); color: var(--ground); font-size: .85rem; line-height: 1.4; white-space: pre; pointer-events: none; opacity: 0; transition: opacity .12s; }
</style>
<script>
function chart(box, { labels, series, unit = '', bars = false, colours = ['var(--accent)', 'var(--soft)'] }) {
  const make = (name, attributes, text) => {
    const e = document.createElementNS('http://www.w3.org/2000/svg', name);
    for (const k in attributes) e.setAttribute(k, attributes[k]);
    if (text != null) e.textContent = text;
    return e;
  };
  const show = v => v.toLocaleString(undefined, { maximumFractionDigits: 2 }) + unit;
  const out = document.createElement('output');
  const draw = () => {
    const W = Math.max(280, box.clientWidth), H = Math.round(Math.min(380, Math.max(200, W * .5)));
    const all = series.flatMap(s => s.values), low = bars ? 0 : Math.min(...all), high = Math.max(...all);
    const rough = (high - low || 1) / 4, power = 10 ** Math.floor(Math.log10(rough)), step = [1, 2, 2.5, 5, 10].find(m => m * power >= rough) * power;
    const from = Math.floor(low / step) * step, to = Math.ceil(high / step) * step, n = labels.length;
    const left = 12 + 8 * Math.max(show(from).length, show(to).length), right = bars ? 4 : 14 + 8 * Math.max(...series.map(s => (s.name || show(s.values.at(-1))).length)), foot = 28;
    const slot = (W - left - right) / (bars ? n : Math.max(1, n - 1));
    const x = i => left + slot * (bars ? i + .5 : i), y = v => 10 + (H - 10 - foot) * (1 - (v - from) / (to - from));
    const svg = make('svg', { viewBox: `0 0 ${W} ${H}`, role: 'img', 'aria-label': series.map(s => `${s.name || ''}: ${labels.map((l, i) => l + ' ' + show(s.values[i])).join(', ')}`).join('. ') });
    for (let v = from; v <= to + step / 2; v += step) {
      svg.append(make('line', { class: 'grid', x1: left, x2: W - right, y1: y(v), y2: y(v) }), make('text', { x: left - 10, y: y(v) + 4, 'text-anchor': 'end' }, show(v)));
    }
    const every = Math.ceil(n / Math.max(2, Math.floor((W - left - right) / (18 + 8 * Math.max(...labels.map(l => l.length))))));
    labels.forEach((l, i) => { if (i % every === 0) svg.append(make('text', { x: x(i), y: H - 6, 'text-anchor': bars || i ? 'middle' : 'start' }, l)); });
    series.forEach((s, k) => {
      const g = make('g', { style: `--c:${colours[k % colours.length]}` });
      if (bars) {
        const w = Math.min(56, slot * .7) / series.length;
        s.values.forEach((v, i) => g.append(make('path', { class: 'bar', d: `M${x(i) + (k - series.length / 2) * w + 1} ${y(0)}V${y(v) + 3}q0-3 3-3h${w - 8}q3 0 3 3V${y(0)}z` })));
      } else {
        g.append(make('path', { class: 'line', d: 'M' + s.values.map((v, i) => `${x(i)} ${y(v)}`).join('L') }), make('circle', { class: 'spot', cx: x(n - 1), cy: y(s.values[n - 1]), r: 4.5 }), make('text', { class: 'last', x: x(n - 1) + 10, y: y(s.values[n - 1]) + 4 }, s.name || show(s.values[n - 1])));
      }
      svg.append(g);
    });
    const rule = make('line', { class: 'read', y1: 10, y2: H - foot, opacity: 0 });
    svg.append(rule);
    svg.onpointermove = e => {
      const i = Math.max(0, Math.min(n - 1, Math.round((e.offsetX * W / svg.clientWidth - left) / slot - (bars ? .5 : 0))));
      rule.setAttribute('x1', x(i));
      rule.setAttribute('x2', x(i));
      rule.setAttribute('opacity', bars ? 0 : 1);
      out.textContent = labels[i] + '\n' + series.map(s => (s.name ? s.name + '  ' : '') + show(s.values[i])).join('\n');
      out.style.opacity = 1;
      const at = x(i) * svg.clientWidth / W;
      out.style.translate = `${at > svg.clientWidth / 2 ? at - out.offsetWidth - 12 : at + 12}px 0`;
    };
    svg.onpointerleave = () => { out.style.opacity = 0; rule.setAttribute('opacity', 0); };
    box.replaceChildren(svg, out);
  };
  new ResizeObserver(draw).observe(box);
}
chart(document.getElementById('sales'), { labels: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun'], series: [{ name: 'This year', values: [12, 14, 13, 18, 22, 27] }, { name: 'Last year', values: [10, 11, 13, 14, 15, 17] }], unit: ' k' });
</script>" },
            new[] { "swap", "an icon that turns into another", @"<style>
@view-transition { navigation: auto; }
::view-transition-old(root) { animation: gone .16s both; }
::view-transition-new(root) { animation: come .3s .05s var(--out) both; }
@keyframes gone { to { opacity: 0; } }
@keyframes come { from { opacity: 0; translate: 0 8px; } }
@media (prefers-reduced-motion: reduce) { ::view-transition-group(*), ::view-transition-old(*), ::view-transition-new(*) { animation: none !important; } }
</style>
<script>
function swap(change, from, to) {
  if (!document.startViewTransition) return change();
  if (from) from.style.viewTransitionName = 'same';
  document.startViewTransition(() => {
    if (from) from.style.viewTransitionName = '';
    change();
    const next = to?.();
    if (next) next.style.viewTransitionName = 'same';
  }).finished.then(() => { const next = to?.(); if (next) next.style.viewTransitionName = ''; });
}
</script>" },
            new[] { "numbers", "digits that roll to a new value", @"<p class=""total"">Total <output class=""roll"" id=""total"">48.50</output> €</p>
<style>
.roll { display: inline-flex; font-variant-numeric: tabular-nums; line-height: 1.2; }
.roll > span { display: inline-block; height: 1.2em; overflow: clip; overflow-clip-margin: .1em; }
.roll > span > i { display: block; font-style: normal; white-space: pre-line; text-align: center; translate: 0 calc(var(--d) * -1.2em); transition: translate .5s var(--out); }
</style>
<script>
function roll(el, text) {
  text = String(text);
  if (el.dataset.now === undefined || el.children.length !== text.length) {
    el.innerHTML = [...text].map(c => /\d/.test(c) ? '<span aria-hidden=""true""><i>0\n1\n2\n3\n4\n5\n6\n7\n8\n9</i></span>' : '<b aria-hidden=""true"" style=""font-weight:inherit"">' + c + '</b>').join('');
  }
  el.dataset.now = text;
  el.setAttribute('aria-label', text);
  [...text].forEach((c, n) => { if (/\d/.test(c)) el.children[n].firstChild.style.setProperty('--d', c); else el.children[n].textContent = c; });
}
document.querySelectorAll('.roll').forEach(el => roll(el, el.textContent.trim()));
</script>" },
            new[] { "sheet", "posters, flyers, cards, posts in their real size", @"<section class=""sheet"">
  <img src=""[picture]"" alt=""[what it shows]"" width=""2400"" height=""3400"">
  <h1>[Two words, huge]</h1>
  <dl class=""facts""><div><dt>[Day and date]</dt><dd>[Times]</dd></div><div><dt>[Place]</dt><dd>[Address]</dd></div></dl>
</section>
<style>
@page { size: 297mm 420mm; margin: 0; }
*, ::before, ::after { box-sizing: border-box; margin: 0; }
:root { --w: 297mm; --h: 420mm; --rim: 16mm; }
body { font: var(--text, 400 16px/1.4 sans-serif); line-height: 1.4; }
.sheet h1, .sheet h2 { text-wrap: balance; }
.sheet { position: relative; display: grid; grid-template: repeat(12, minmax(0, 1fr)) / repeat(6, minmax(0, 1fr)); gap: calc(var(--rim) / 4); width: var(--w); height: var(--h); padding: var(--rim); overflow: hidden; break-after: page; break-inside: avoid; background: var(--ground); color: var(--ink); -webkit-print-color-adjust: exact; print-color-adjust: exact; }
.sheet:last-child { break-after: auto; }
.sheet > img { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
.sheet > :not(img) { position: relative; }
.sheet h1 { grid-area: 1 / 1 / 5 / -1; font-size: calc(var(--w) * .21); line-height: .84; letter-spacing: -.03em; }
.sheet .facts { grid-area: 11 / 1 / -1 / -1; align-self: end; display: grid; grid-template-columns: subgrid; font-size: calc(var(--w) * .017); line-height: 1.35; }
.sheet .facts > div { grid-column: span 2; }
.sheet dt { font-weight: 700; }
@media screen {
  body { display: grid; justify-content: center; gap: 32px; padding: 32px; background: #85888d; }
  .sheet { box-shadow: 0 10px 50px rgb(0 0 0 / .3); }
}
</style>" },
            new[] { "report", "long documents for paper or PDF, with page numbers", @"<article class=""report"">
  <h1>Water loss in the old town, 2026</h1>
  <p class=""lead"">Two of nine districts lose more than a third of their water. Replacing 3.4 km of pipe would halve it.</p>
  <h2>Where it is lost</h2>
  <p>...</p>
  <figure><table><thead><tr><th>District</th><th class=""n"">Pipe, km</th><th class=""n"">Loss, %</th></tr></thead><tbody><tr><td>Harbour</td><td class=""n"">1.9</td><td class=""n"">38</td></tr></tbody></table><figcaption>Table 1. Loss by district, metered from March to August.</figcaption></figure>
</article>
<style>
*, ::before, ::after { box-sizing: border-box; margin: 0; }
@page { size: A4; margin: 24mm 22mm 26mm; @bottom-right { content: counter(page); font: 9pt/1 var(--text, serif); color: #555; } }
@page :first { @bottom-right { content: none; } }
body { background: #fff; color: var(--ink); font-size: 10.5pt; line-height: 1.5; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
.report h1 { max-width: 14em; margin: 18mm 0 6mm; font-size: 27pt; line-height: 1.08; }
.report .lead { max-width: 32em; margin-bottom: 14mm; font-size: 13.5pt; line-height: 1.4; }
.report h2 { margin: 11mm 0 2.5mm; font-size: 15pt; line-height: 1.2; break-after: avoid; }
.report h3 { margin: 6mm 0 1mm; font-size: 11pt; break-after: avoid; }
.report p, .report li { max-width: 36em; orphans: 3; widows: 3; hyphens: auto; text-wrap: pretty; }
.report p + p { margin-top: 2.6mm; }
.report figure { margin: 6mm 0; break-inside: avoid; }
.report figcaption { margin-top: 2mm; font-size: 8.8pt; color: var(--soft); }
.report table { width: 100%; border-collapse: collapse; font-size: 9.6pt; font-variant-numeric: tabular-nums; }
.report thead { display: table-header-group; }
.report th { text-align: left; font-weight: 600; }
.report th, .report td { padding: 1.7mm 3mm 1.7mm 0; border-bottom: .3pt solid var(--line); vertical-align: top; }
.report tr { break-inside: avoid; }
.report .n { text-align: right; }
@media screen {
  html { background: #85888d; }
  body { max-width: 210mm; margin: 32px auto; padding: 24mm 22mm; box-shadow: 0 10px 50px rgb(0 0 0 / .3); }
}
</style>" },
            new[] { "slides", "slides with keyboard, full screen and PDF", @"<main class=""deck"">
  <section class=""slide full""><img src=""[picture]"" alt=""[what it shows]"" width=""1920"" height=""1080""><h1>[Title]</h1></section>
  <section class=""slide""><h2>[What this chart shows, as a sentence]</h2><figure>[one large chart, picture or table]</figure><p class=""source"">[Where the figures come from]</p></section>
  <section class=""slide words""><h2>[The thought as a sentence]</h2><div><p>[At most forty words]</p></div></section>
  <section class=""slide rows""><h2>[The thought as a sentence]</h2><ul><li>[Three to five short points, a few words each]</li></ul></section>
  <section class=""slide number""><h2>[What the figure means]</h2><b class=""big"">[42 %]</b><p class=""source"">[Source]</p></section>
  <section class=""slide half""><img src=""[picture]"" alt=""[what it shows]"" width=""1280"" height=""1440""><h2>[The thought as a sentence]</h2><p>[One or two sentences]</p></section>
  <section class=""slide two""><h2>[What the comparison shows]</h2><div><h3>[One side]</h3><p>[...]</p></div><div><h3>[Other side]</h3><p>[...]</p></div></section>
  <section class=""slide loud""><h2>[The one sentence people should remember]</h2></section>
</main>
<style>
@page { size: 1280px 720px; margin: 0; }
*, ::before, ::after { box-sizing: border-box; margin: 0; }
html, body { background: #17181b; }
html { scroll-snap-type: y mandatory; }
.slide { zoom: var(--fit, 1); position: relative; display: grid; grid-template: auto minmax(0, 1fr) / minmax(0, 1fr); gap: 32px 56px; width: 1280px; height: 720px; margin-inline: auto; padding: 58px 64px 60px; overflow: hidden; scroll-snap-align: center; break-after: page; background: var(--ground); color: var(--ink); font: var(--text, 400 1em/1.4 sans-serif); font-size: 26px; line-height: 1.4; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
.slide ul, .slide ol { padding: 0; list-style: none; }
.slide h1, .slide h2, .slide h3, .slide .big { font: var(--head, 700 1em/1 sans-serif); font-stretch: var(--stretch, 100%); letter-spacing: var(--track, -.015em); text-wrap: balance; }
.slide h1 { max-width: 12em; font-size: calc(var(--title, 48px) * 2); line-height: 1; }
.slide h2 { max-width: 22em; font-size: var(--title, 48px); line-height: 1.1; }
.slide > h2 { align-self: start; }
.slide h3 { font-size: 32px; line-height: 1.15; }
.slide p { max-width: 38em; text-wrap: pretty; }
.slide > figure { display: grid; min-height: 0; }
.slide > figure > :is(svg, img, canvas) { width: 100%; height: 100%; object-fit: contain; object-position: 0 50%; }
.slide:has(> .source) { padding-bottom: 92px; }
.slide .source { position: absolute; left: 64px; bottom: 36px; font-size: 18px; color: var(--soft, inherit); }
.slide.words, .slide.rows { grid-template: minmax(0, 1fr) / minmax(0, .4fr) minmax(0, .6fr); }
.slide.words > div { display: grid; gap: 24px; align-content: start; font-size: calc(36px * var(--grow, 1)); line-height: 1.36; }
.slide.rows li { max-width: none; padding-block: calc(20px * var(--grow, 1)); border-top: 1px solid var(--line, currentColor); font-size: calc(38px * var(--grow, 1)); line-height: 1.22; }
.slide.number > .big { align-self: end; margin-bottom: -.06em; font-size: 340px; line-height: .8; color: var(--mark, inherit); white-space: nowrap; }
.slide.half { grid-template: minmax(0, 1fr) auto / minmax(0, 1fr) minmax(0, 1fr); }
.slide.half > img { grid-area: 1 / 2 / 3 / 3; width: calc(100% + 64px); height: 720px; max-width: none; margin-block: -58px -60px; object-fit: cover; }
.slide.half > h2 { grid-area: 1 / 1; }
.slide.half > p { grid-area: 2 / 1; }
.slide.two { grid-template: auto minmax(0, 1fr) / minmax(0, 1fr) minmax(0, 1fr); }
.slide.two > h2 { grid-column: 1 / -1; }
.slide.two > div { display: grid; gap: 14px; align-content: start; padding-top: 22px; border-top: 1px solid var(--line, currentColor); font-size: calc(32px * var(--grow, 1)); }
.slide.two h3 { font-size: 1.25em; }
.slide.loud { grid-template: minmax(0, 1fr) / minmax(0, 1fr); background: var(--accent); color: var(--on-accent); }
.slide.loud > h2 { align-self: end; max-width: 13em; font-size: calc(var(--title, 48px) * 2); line-height: 1; }
.slide.full { grid-template: minmax(0, 1fr) / minmax(0, 1fr); color: #fff; }
.slide.full > img { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
.slide.full::before { content: """"; position: absolute; z-index: 1; inset: 35% 0 0; background: linear-gradient(to top, rgb(0 0 0 / .72), rgb(0 0 0 / .56) 25%, rgb(0 0 0 / .26) 58%, rgb(0 0 0 / .06) 84%, transparent); }
.slide.full > :is(h1, h2) { position: relative; z-index: 2; align-self: end; }
@media print { .slide { zoom: 1; margin: 0; } html, body { background: none; } }
</style>
<script>
const slides = [...document.querySelectorAll('.slide')];
const fit = () => document.documentElement.style.setProperty('--fit', Math.min(innerWidth / 1280, innerHeight / 720));
const now = () => slides.reduce((best, s, i) => Math.abs(s.getBoundingClientRect().top) < Math.abs(slides[best].getBoundingClientRect().top) ? i : best, 0);
const go = i => slides[Math.max(0, Math.min(slides.length - 1, i))].scrollIntoView({ block: 'center' });
document.fonts.ready.then(() => slides.filter(s => s.matches('.words, .rows, .two')).forEach(s => {
  for (let grow = 1.7; grow >= 1; grow -= .05) {
    s.style.setProperty('--grow', grow.toFixed(2));
    const box = s.getBoundingClientRect(), low = Math.max(...[...s.querySelectorAll('p, li, h2, h3, img')].map(e => e.getBoundingClientRect().bottom));
    if (low < box.top + box.height * .86 && s.scrollWidth <= s.clientWidth) break;
  }
}));
fit();
addEventListener('resize', () => { const i = now(); fit(); go(i); });
addEventListener('keydown', e => {
  const step = { ArrowRight: 1, ArrowDown: 1, PageDown: 1, ' ': 1, ArrowLeft: -1, ArrowUp: -1, PageUp: -1 }[e.key];
  if (step) { e.preventDefault(); go(now() + step); }
  if (e.key === 'Home') go(0);
  if (e.key === 'End') go(slides.length - 1);
  if (e.key === 'f') document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen();
});
</script>" },
            new[] { "wpf", "a Windows program with WPF: light and dark, buttons, fields, lists, scroll bars", @"XAML (Window1.xaml, or a string for XamlReader.Parse):
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""Parcel scale"" Width=""760"" Height=""520"" MinWidth=""520"" MinHeight=""380"" WindowStartupLocation=""CenterScreen""
        Background=""{DynamicResource Ground}"" Foreground=""{DynamicResource Ink}"" FontFamily=""Segoe UI Variable Text, Segoe UI"" FontSize=""14"" UseLayoutRounding=""True"">
  <Window.Resources>
    <Style x:Key=""Ring""><Setter Property=""Control.Template""><Setter.Value><ControlTemplate><Border BorderBrush=""{DynamicResource Accent}"" BorderThickness=""2"" CornerRadius=""9"" Margin=""-3""/></ControlTemplate></Setter.Value></Setter></Style>
    <Style TargetType=""Button"">
      <Setter Property=""Background"" Value=""{DynamicResource Accent}""/><Setter Property=""Foreground"" Value=""{DynamicResource OnAccent}""/><Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""Padding"" Value=""16,0""/><Setter Property=""MinHeight"" Value=""36""/><Setter Property=""Cursor"" Value=""Hand""/><Setter Property=""FocusVisualStyle"" Value=""{StaticResource Ring}""/>
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""Button"">
        <Grid><Border x:Name=""Face"" Background=""{TemplateBinding Background}"" CornerRadius=""6""/><Border x:Name=""Wash"" Background=""{DynamicResource Ink}"" CornerRadius=""6"" Opacity=""0""/>
          <ContentPresenter Margin=""{TemplateBinding Padding}"" HorizontalAlignment=""Center"" VerticalAlignment=""Center""/></Grid>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Wash"" Property=""Opacity"" Value=""0.1""/></Trigger>
          <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Wash"" Property=""Opacity"" Value=""0.2""/></Trigger>
          <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style x:Key=""Quiet"" TargetType=""Button"" BasedOn=""{StaticResource {x:Type Button}}""><Setter Property=""Background"" Value=""{DynamicResource Raised}""/><Setter Property=""Foreground"" Value=""{DynamicResource Ink}""/><Setter Property=""FontWeight"" Value=""Normal""/></Style>
    <Style TargetType=""TextBox"">
      <Setter Property=""Background"" Value=""{DynamicResource Raised}""/><Setter Property=""Foreground"" Value=""{DynamicResource Ink}""/><Setter Property=""CaretBrush"" Value=""{DynamicResource Ink}""/><Setter Property=""SelectionBrush"" Value=""{DynamicResource Accent}""/>
      <Setter Property=""Padding"" Value=""8,0""/><Setter Property=""MinHeight"" Value=""36""/><Setter Property=""VerticalContentAlignment"" Value=""Center""/>
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""TextBox""><Border x:Name=""Edge"" Background=""{TemplateBinding Background}"" BorderBrush=""{DynamicResource Line}"" BorderThickness=""1"" CornerRadius=""6""><ScrollViewer x:Name=""PART_ContentHost"" Margin=""{TemplateBinding Padding}""/></Border>
        <ControlTemplate.Triggers><Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Edge"" Property=""BorderBrush"" Value=""{DynamicResource Accent}""/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType=""ListBox""><Setter Property=""Background"" Value=""Transparent""/><Setter Property=""BorderThickness"" Value=""0""/><Setter Property=""ScrollViewer.HorizontalScrollBarVisibility"" Value=""Disabled""/></Style>
    <Style TargetType=""ListBoxItem"">
      <Setter Property=""Padding"" Value=""12,9""/><Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ListBoxItem""><Border x:Name=""Row"" Background=""Transparent"" CornerRadius=""6""><ContentPresenter Margin=""{TemplateBinding Padding}""/></Border>
        <ControlTemplate.Triggers><Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Row"" Property=""Background"" Value=""{DynamicResource Raised}""/></Trigger><Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""Row"" Property=""Background"" Value=""{DynamicResource Chosen}""/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType=""ScrollBar"">
      <Setter Property=""Width"" Value=""10""/><Setter Property=""MinWidth"" Value=""10""/>
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ScrollBar""><Track x:Name=""PART_Track"" IsDirectionReversed=""True""><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType=""Thumb""><Border Background=""{DynamicResource Line}"" CornerRadius=""3"" Margin=""2""/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter>
    </Style>
  </Window.Resources>
  <Grid Margin=""28""/>
</Window>

C#, called once before the window is shown. Put your own colours in, light and dark:
static class Look
{
    [DllImport(""dwmapi.dll"")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    public static bool Dark { get { return Equals(Registry.GetValue(@""HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"", ""AppsUseLightTheme"", 1), 0); } }
    public static void Apply(Window w)
    {
        string[] names = { ""Ground"", ""Raised"", ""Ink"", ""Soft"", ""Line"", ""Chosen"", ""Accent"", ""OnAccent"" };
        string[] light = { ""#EEF1EC"", ""#FFFFFF"", ""#16211B"", ""#55645C"", ""#C9D2CB"", ""#D5E3D9"", ""#0F6B45"", ""#FFFFFF"" };
        string[] dark = { ""#141B17"", ""#1F2923"", ""#E9F0EB"", ""#9DB0A5"", ""#3A4740"", ""#27392F"", ""#5FC796"", ""#08150E"" };
        for (int i = 0; i < names.Length; i++) w.Resources[names[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString((Dark ? dark : light)[i]));
        w.SourceInitialized += delegate { int on = Dark ? 1 : 0; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref on, 4); };
    }
}
In the program's manifest (or by SetProcessDpiAwarenessContext(new IntPtr(-4)) before the first window) say that it is per-monitor DPI aware, or Windows blurs it." },
            new[] { "winforms", "the same for Windows Forms", @"C#. Call Look.Start() first in Main, then Look.Apply(form) before showing it. Put your own colours in, light and dark:
static class Look
{
    [DllImport(""dwmapi.dll"")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    [DllImport(""uxtheme.dll"", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string list);
    [DllImport(""user32.dll"")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    public static bool Dark = Equals(Registry.GetValue(@""HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"", ""AppsUseLightTheme"", 1), 0);
    public static Color Ground = Dark ? Hex(""#141B17"") : Hex(""#EEF1EC""), Raised = Dark ? Hex(""#1F2923"") : Color.White, Ink = Dark ? Hex(""#E9F0EB"") : Hex(""#16211B""), Soft = Dark ? Hex(""#9DB0A5"") : Hex(""#55645C""),
        Line = Dark ? Hex(""#3A4740"") : Hex(""#C9D2CB""), Accent = Dark ? Hex(""#5FC796"") : Hex(""#0F6B45""), OnAccent = Dark ? Hex(""#08150E"") : Color.White;
    static Color Hex(string s) { return ColorTranslator.FromHtml(s); }
    public static void Start() { try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { } Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); }
    public static Font Text(float size, bool bold) { return new Font(new FontFamily(Array.Exists(FontFamily.Families, f => f.Name == ""Segoe UI Variable Text"") ? ""Segoe UI Variable Text"" : ""Segoe UI""), size, bold ? FontStyle.Bold : FontStyle.Regular); }
    public static void Apply(Form f)
    {
        f.AutoScaleMode = AutoScaleMode.Dpi; f.Font = Text(10.5f, false); f.BackColor = Ground; f.ForeColor = Ink; f.StartPosition = FormStartPosition.CenterScreen;
        f.HandleCreated += delegate { int on = Dark ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref on, 4); };
        foreach (Control c in f.Controls) Dress(c);
    }
    static void Dress(Control c)
    {
        if (c is TextBoxBase || c is ListControl || c is ListView || c is TreeView)
        {
            c.BackColor = Raised; c.ForeColor = Ink;
            if (c is TextBoxBase) ((TextBoxBase)c).BorderStyle = BorderStyle.FixedSingle;
            c.HandleCreated += delegate { if (Dark) SetWindowTheme(c.Handle, ""DarkMode_Explorer"", null); };
        }
        foreach (Control k in c.Controls) Dress(k);
    }
}
sealed class SoftButton : Button
{
    public bool Quiet; bool over, down;
    public SoftButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Height = 36; Cursor = Cursors.Hand; }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor);
        float s = DeviceDpi / 96f, r = 6 * s; RectangleF b = new RectangleF(2 * s, 2 * s, Width - 4 * s - 1, Height - 4 * s - 1);
        Color face = Quiet ? Look.Raised : Look.Accent, text = Quiet ? Look.Ink : Look.OnAccent;
        if (over || down) face = Mix(face, Look.Ink, down ? .2f : .1f);
        if (!Enabled) { face = Mix(face, Parent.BackColor, .55f); text = Mix(text, Parent.BackColor, .4f); }
        using (GraphicsPath p = Round(b, r)) using (SolidBrush f = new SolidBrush(face)) g.FillPath(f, p);
        if (Focused && ShowFocusCues) using (GraphicsPath p = Round(RectangleF.Inflate(b, s, s), r + s)) using (Pen ring = new Pen(Look.Ink, 1.5f * s)) g.DrawPath(ring, p);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
    static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    static GraphicsPath Round(RectangleF b, float r) { GraphicsPath p = new GraphicsPath(); float d = r * 2; p.AddArc(b.X, b.Y, d, d, 180, 90); p.AddArc(b.Right - d, b.Y, d, d, 270, 90); p.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90); p.AddArc(b.X, b.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
}
Lay the window out with TableLayoutPanel and FlowLayoutPanel (AutoSize, percent columns), not with fixed positions, so it survives 150 % scaling and long words." },
            new[] { "tkinter", "the same for Python with tkinter", @"import ctypes, tkinter as tk, winreg
from tkinter import ttk

def dark():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r""Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"") as k:
            return winreg.QueryValueEx(k, ""AppsUseLightTheme"")[0] == 0
    except OSError:
        return False

DARK = dark()
C = dict(ground=""#141B17"", raised=""#1F2923"", ink=""#E9F0EB"", soft=""#9DB0A5"", line=""#3A4740"", chosen=""#27392F"", accent=""#5FC796"", press=""#7BD6AB"", on=""#08150E"") if DARK else \
    dict(ground=""#EEF1EC"", raised=""#FFFFFF"", ink=""#16211B"", soft=""#55645C"", line=""#C9D2CB"", chosen=""#D5E3D9"", accent=""#0F6B45"", press=""#0B5436"", on=""#FFFFFF"")

ctypes.windll.shcore.SetProcessDpiAwareness(1)
root = tk.Tk()
S = root.winfo_fpixels(""1i"") / 96
px = lambda n: round(n * S)
root.title(""Parcel scale"")
root.geometry(f""{px(760)}x{px(520)}"")
root.minsize(px(520), px(380))
root.configure(bg=C[""ground""])
TEXT, STRONG, TITLE = (""Segoe UI Variable Text"", 11), (""Segoe UI Variable Text Semibold"", 11), (""Segoe UI Variable Display Semibold"", 20)

style = ttk.Style(root)
style.theme_use(""clam"")
style.configure(""."", background=C[""ground""], foreground=C[""ink""], fieldbackground=C[""raised""], bordercolor=C[""line""], lightcolor=C[""line""], darkcolor=C[""line""], troughcolor=C[""ground""], insertcolor=C[""ink""], selectbackground=C[""accent""], selectforeground=C[""on""], font=TEXT)
style.configure(""Soft.TLabel"", foreground=C[""soft""])
style.configure(""Title.TLabel"", font=TITLE)
style.configure(""TButton"", background=C[""accent""], foreground=C[""on""], borderwidth=0, focusthickness=px(2), focuscolor=C[""ink""], padding=(px(16), px(8)), font=STRONG)
style.map(""TButton"", background=[(""disabled"", C[""line""]), (""active"", C[""press""])], foreground=[(""disabled"", C[""soft""])])
style.configure(""Quiet.TButton"", background=C[""raised""], foreground=C[""ink""], font=TEXT)
style.map(""Quiet.TButton"", background=[(""active"", C[""chosen""])])
style.configure(""TEntry"", padding=(px(10), px(8)), borderwidth=1)
style.map(""TEntry"", bordercolor=[(""focus"", C[""accent""])], lightcolor=[(""focus"", C[""accent""])])
style.configure(""Treeview"", background=C[""ground""], fieldbackground=C[""ground""], borderwidth=0, rowheight=px(36))
style.map(""Treeview"", background=[(""selected"", C[""chosen""])], foreground=[(""selected"", C[""ink""])])
style.configure(""Treeview.Heading"", background=C[""ground""], foreground=C[""soft""], relief=""flat"", padding=(px(8), px(8)))
style.layout(""Vertical.TScrollbar"", [(""Vertical.Scrollbar.trough"", {""sticky"": ""ns"", ""children"": [(""Vertical.Scrollbar.thumb"", {""expand"": 1, ""sticky"": ""nswe""})]})])
style.configure(""Vertical.TScrollbar"", background=C[""line""], bordercolor=C[""ground""], lightcolor=C[""line""], darkcolor=C[""line""], width=px(8))

root.update_idletasks()
ctypes.windll.dwmapi.DwmSetWindowAttribute(ctypes.windll.user32.GetParent(root.winfo_id()), 20, ctypes.byref(ctypes.c_int(int(DARK))), 4)

page = ttk.Frame(root, padding=px(28))
page.pack(fill=""both"", expand=True)
Lay it out with grid and weights, not with fixed positions. Turn every pixel size through px()." }
        };

        const string Contract = "Ready blocks. They read variables that stand at the top of base: set --ground, --ink, --accent, --on-accent, --text and --head there to the colours and typefaces of this design, the rest follows from them. Keep how the blocks behave; change sizes, shapes, words and order so the design stays its own.";

        static readonly string[] Sections = { "prices", "words", "steps", "split", "wide", "catalogue", "hours", "contact" };

        static readonly string[] Alone = { "base", "sheet", "report", "slides", "wpf", "winforms", "tkinter" };

        public static string List()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string[] p in All) sb.Append("\n- ").Append(p[0]).Append(": ").Append(p[1]);
            return sb.ToString();
        }

        static readonly Regex Style = new Regex(@"<style>\n?(.*?)</style>\n?", RegexOptions.Singleline | RegexOptions.CultureInvariant), Script = new Regex(@"<script>\n?(.*?)</script>\n?", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        public static bool Piece(string name, out string html, out string css, out string js)
        {
            html = css = js = "";
            string[] p = Array.Find(All, delegate(string[] x) { return x[0] == name; });
            if (p == null) return false;
            foreach (Match m in Style.Matches(p[2] + "\n")) css += m.Groups[1].Value;
            foreach (Match m in Script.Matches(p[2] + "\n")) js += m.Groups[1].Value;
            html = Script.Replace(Style.Replace(p[2] + "\n", ""), "").Trim();
            return true;
        }

        public static List<string> Names(string wanted, out List<string> unknown)
        {
            List<string> got = new List<string>();
            unknown = new List<string>();
            foreach (string raw in (wanted ?? "").Split(new[] { ',', ' ', ';', '\n', '+' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string name = raw.Trim().Trim('"', '\'').ToLowerInvariant();
                if (name.Length == 0 || name == "and") continue;
                string[] p = Array.Find(All, delegate(string[] x) { return x[0] == name || x[0] == name + "s" || x[0] + "s" == name; });
                if (p == null) unknown.Add(name);
                else if (!got.Contains(p[0])) got.Add(p[0]);
            }
            return got;
        }

        public static string Get(string wanted, bool based, out List<string> got, out List<string> unknown)
        {
            got = Names(wanted, out unknown);
            StringBuilder sb = new StringBuilder();
            bool page = false, needs = false, lines = false;
            foreach (string name in got)
            {
                string[] p = Array.Find(All, delegate(string[] x) { return x[0] == name; });
                if (p[2].StartsWith("<", StringComparison.Ordinal)) page = true;
                if (Array.IndexOf(Alone, name) < 0) needs = true;
                if (Array.IndexOf(Sections, name) >= 0) lines = true;
                sb.Append("\n\n=== ").Append(name).Append(" ===\n").Append(p[2]);
            }
            if (lines && !got.Contains("page")) sb.Append("\n\n=== page (the sections stand on it) ===\n").Append(Array.Find(All, delegate(string[] x) { return x[0] == "page"; })[2]);
            if (needs && !based && !got.Contains("base")) sb.Append("\n\n=== base (the other blocks stand on it) ===\n").Append(All[0][2]);
            return got.Count == 0 ? "" : (page ? Contract : "") + sb.ToString().TrimEnd();
        }
    }
}
