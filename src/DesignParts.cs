using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static partial class DesignParts
    {
        static readonly string[][] All =
        {
            new[] { "base", "colours, type and sizes as variables, reset, button, focus, reduced motion. Start with it", @"<style>
:root {
  --ground: #fff; --ink: #000; --accent: #000; --on-accent: #fff;
  --t: clamp(1rem, .875rem + .42vw, 1.125rem); --s: calc(var(--t) / 1.2); --l: calc(var(--t) * 1.5);
  --text: 400 var(--t)/1.6 ""Text face"", sans-serif; --head: 700 1em/1 ""Headline face"", sans-serif; --track: -.015em; --lead: 1.08;
  --raised: color-mix(in oklch, var(--ground), #fff 60%); --soft: color-mix(in oklch, var(--ink) 74%, var(--ground)); --line: color-mix(in oklch, var(--ink) 20%, transparent); --mark: var(--accent); --dark: var(--ink); --field: var(--raised); --field-ink: var(--ink);
  --radius: .5rem; --edge: clamp(1.25rem, 4.4vw, 6rem); --gap: clamp(1.5rem, 4vw, 5rem); --rest: clamp(5rem, 11vw, 11rem); --mid: calc((100% - var(--gap)) * .38 + var(--gap));
  --columns: minmax(0, .38fr) minmax(0, .62fr); --turned: minmax(0, .62fr) minmax(0, .38fr);
  --h2: clamp(var(--t) * 2.25, .7rem + 5.16vw, var(--t) * 3.375); --h3: var(--l);
  --out: cubic-bezier(.22, 1, .36, 1); --move: cubic-bezier(.77, 0, .18, 1);
}
*, ::before, ::after { box-sizing: border-box; margin: 0; }
html { -webkit-text-size-adjust: 100%; -webkit-tap-highlight-color: transparent; accent-color: var(--accent); interpolate-size: allow-keywords; }
body { background: var(--ground); color: var(--ink); font: var(--text); -webkit-font-smoothing: antialiased; }
h1, h2, h3, .big { font: var(--head); letter-spacing: var(--track); text-wrap: balance; font-stretch: var(--stretch, 100%); }
h1 { font-size: clamp(2.8rem, 1rem + 7vw, 7rem); line-height: 1; }
h2 { font-size: var(--h2); line-height: var(--lead); }
h3 { font-size: var(--h3); line-height: 1.15; letter-spacing: calc(var(--track) / 3); }
p, li, dd { max-width: 60ch; text-wrap: pretty; overflow-wrap: break-word; }
ul, ol, dl { padding: 0; list-style: none; }
img, svg, video { display: block; max-width: 100%; height: auto; }
small { font-size: var(--s); line-height: 1.45; }
.i { flex: none; width: 1.3em; height: 1.3em; fill: none; stroke: currentColor; stroke-width: var(--pen, 1.8); stroke-linecap: var(--cap, round); stroke-linejoin: var(--join, round); }
:is(b, strong, .button, h2, h3) > .i { stroke-width: calc(var(--pen, 1.8) + .45); }
a { color: inherit; text-decoration-thickness: 1px; text-underline-offset: .2em; }
button, input, select, textarea { font: inherit; color: inherit; }
button { border: 0; background: none; cursor: pointer; }
a, button, input, label, summary { touch-action: manipulation; }
sup, sub { line-height: 0; }
[id] { scroll-margin-top: 2rem; }
::selection { background: var(--accent); color: var(--on-accent); }
:focus-visible { outline: 2px solid var(--ink); outline-offset: 3px; }
.button { display: inline-flex; align-items: center; justify-content: center; min-height: 3rem; padding: .4rem 1.5rem; border: 0; border-radius: var(--radius); background: var(--accent); color: var(--on-accent); font-weight: 600; line-height: 1.2; text-decoration: none; cursor: pointer; transition: background-color .15s, box-shadow .15s, scale .16s var(--out); }
@supports (text-box: trim-both cap alphabetic) {
  .button { display: inline-block; align-content: center; text-align: center; text-box: trim-both cap alphabetic; }
  .button > svg { display: inline-block; vertical-align: calc((1cap - 1.25em) / 2); width: 1.25em; height: 1.25em; }
  .button:not([aria-label]) > svg { margin-right: .5em; }
}
.button:active { scale: .97; }
.button:disabled { opacity: .55; cursor: default; }
@media (max-width: 34rem) { p, li, dd { hyphens: auto; hyphenate-limit-chars: 9 4 4; } }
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
.section > h2 + p, .words > p:first-child { max-width: 34ch; font-size: var(--l); line-height: 1.35; }
.section > p + p { margin-top: -.75rem; }
.section:has(> .form, > .book, > .hours) { grid-template-rows: auto 1fr; }
@media (max-width: 52rem) {
  .section { grid-template-columns: minmax(0, 1fr); }
  .section > *, .section > h2, .section > .aside { grid-column: 1; }
}
.end { --ground: var(--accent); --ink: var(--on-accent); --soft: var(--on-accent); --line: color-mix(in oklch, var(--on-accent) 34%, transparent); --mark: var(--on-accent); --field: #fff; --field-ink: var(--dark); display: grid; gap: clamp(3.5rem, 8vw, 8rem); padding-block: clamp(3.5rem, 7vw, 7rem) 1.75rem; background: var(--ground); color: var(--ink); }
.end .button { background: var(--on-accent); color: var(--accent); }
@media (hover: hover) { .end .button:not(.quiet):hover { background: var(--on-accent); box-shadow: 0 0 0 .25rem color-mix(in oklch, var(--on-accent) 36%, transparent); } }
@media (min-width: 52.01rem) { .end .section > h2 { font-size: var(--h2-end, var(--h2)); hyphens: auto; overflow-wrap: break-word; } }
.field { display: grid; gap: .4rem; align-content: start; }
.field label { font-weight: 600; }
.field input, .field select, .field textarea { width: 100%; min-height: 3.25rem; padding: .7rem .9rem; border: 1px solid color-mix(in oklch, var(--ink) 48%, transparent); border-radius: min(var(--radius), .6rem); background: var(--field); color: var(--field-ink); font-size: max(var(--t), 16px); transition: border-color .15s, box-shadow .15s; }
.field textarea { min-height: 8rem; resize: vertical; }
.field :is(input, select, textarea):focus-visible { outline: 0; border-color: var(--ink); box-shadow: 0 0 0 3px color-mix(in oklch, var(--accent) 45%, transparent); }
.field .help { color: var(--soft); font-size: var(--s); }
.field .help:empty, .done:empty { display: none; }
.field.wrong :is(input, select, textarea) { border-color: color-mix(in oklch, #e02424 72%, var(--ink)); }
.field.wrong .help { color: color-mix(in oklch, #e02424 72%, var(--ink)); }
.end .field.wrong .help { color: inherit; font-weight: 600; }
.field input[type=number] { appearance: textfield; }
.field input::-webkit-inner-spin-button { appearance: none; margin: 0; }
@supports (appearance: base-select) {
  .field select, .field ::picker(select) { appearance: base-select; }
  .field select { display: flex; align-items: center; justify-content: space-between; gap: 1rem; text-align: left; cursor: pointer; }
  .field select::picker-icon { content: """"; flex: none; width: .55rem; height: .55rem; margin: -.3rem .15rem 0 0; border: solid currentColor; border-width: 0 1.8px 1.8px 0; rotate: 45deg; }
  .field ::picker(select) { margin-block: .4rem; padding: .35rem; border: 0; border-radius: min(var(--radius), .75rem); background: var(--field); color: var(--field-ink); box-shadow: 0 0 0 1px rgb(0 0 0 / .1), 0 .75rem 2.5rem rgb(0 0 0 / .22); }
  .field option { display: flex; gap: 1rem; padding: .6rem .7rem; border-radius: min(var(--radius), .45rem); }
  .field option::checkmark { order: 1; margin-left: auto; }
  .field option:is(:hover, :focus-visible) { outline: 0; background: color-mix(in oklch, var(--field-ink) 9%, transparent); }
  .field option:disabled { display: none; }
}
.print { display: grid; grid-template-columns: var(--columns); gap: .35rem var(--gap); padding-inline: var(--edge); font-size: var(--s); line-height: 1.5; }
@media (max-width: 52rem) { .print { grid-template-columns: minmax(0, 1fr); } }
@media (prefers-reduced-motion: no-preference) {
  html { scroll-behavior: smooth; }
  @supports (animation-timeline: view()) {
    .split > img, .wide img { --reach: calc(var(--tall) * .07); clip-path: inset(var(--reach) 0); animation: pan linear both; animation-timeline: view(); }
    @keyframes pan { from { translate: 0 calc(-1 * var(--reach)); clip-path: inset(calc(2 * var(--reach)) 0 0); } to { translate: 0 var(--reach); clip-path: inset(0 0 calc(2 * var(--reach))); } }
    .end { overflow: clip; }
    .end > * { animation: uncover linear both; animation-timeline: --end; animation-range: entry 0% entry 100%; }
    .end { view-timeline: --end; }
    @keyframes uncover { from { translate: 0 -9rem; } }
  }
}
</style>" },
            new[] { "prices", "a price list or menu, set large like a printed one; pointing at one row lets the others step back", @"<section class=""prices"" id=""prices"">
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
@media (hover: hover) {
  .prices li > * { transition: opacity .25s, translate .45s var(--out); }
  .prices ul:hover li:not(:hover) > * { opacity: .38; }
  .prices li:hover > h3 { translate: .5rem 0; }
}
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
            new[] { "facts", "what people ask first (when, where, how much), each with its icon", @"<section class=""section"" id=""facts"">
  <h2>[What people want to know first]</h2>
  <dl class=""facts-list"">
    <div><svg class=""i"" aria-hidden=""true""><use href=""#i-clock""/></svg><dt>[Open]</dt><dd>[Monday to Friday 8 to 16]</dd></div>
  </dl>
</section>
<style>
.facts-list { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 15rem), 1fr)); gap: 1.5rem var(--gap); }
.facts-list > div { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 0 .9rem; align-content: start; }
.facts-list .i { grid-row: 1 / 3; width: 1.75rem; height: 1.75rem; margin-top: .1rem; color: var(--mark); }
.facts-list dt { color: var(--soft); font-size: var(--s); line-height: 1.5; }
.facts-list dd { grid-column: 2; font-weight: 600; line-height: 1.45; }
.facts-list > div:not(:has(.i)) { grid-template-columns: minmax(0, 1fr); }
.facts-list > div:not(:has(.i)) dd { grid-column: 1; }
</style>" },
            new[] { "topics", "the ways into a page or site that holds a lot: a topic, one fact, its icon", @"<section class=""topics"" id=""topics"">
  <h2>[What you can do here]</h2>
  <ul>
    <li><a href=""#[its section]""><svg class=""i"" aria-hidden=""true""><use href=""#i-[name]""/></svg><b>[Topic]</b><small>[One fact about it]</small></a></li>
  </ul>
</section>
<style>
.topics { padding-inline: var(--edge); }
.topics h2 { margin-bottom: 1.5rem; }
.topics ul { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 18rem), 1fr)); gap: 0 var(--gap); }
.topics li { max-width: none; border-top: 1px solid var(--line); }
.topics a { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 0 1.1rem; align-content: center; min-height: 5.25rem; padding-block: 1rem; text-decoration: none; }
.topics .i { grid-row: 1 / 3; align-self: center; width: 2.1rem; height: 2.1rem; color: var(--mark); }
.topics b { align-self: end; font: var(--head); font-size: var(--h3); line-height: 1.25; letter-spacing: calc(var(--track) / 3); }
.topics small { grid-column: 2; color: var(--soft); }
.topics a:not(:has(small)) b { grid-row: 1 / 3; align-self: center; }
.topics a:not(:has(.i)) { grid-template-columns: minmax(0, 1fr); }
.topics a:not(:has(.i)) small { grid-column: 1; }
@media (hover: hover) { .topics a:hover b { text-decoration: underline; text-decoration-thickness: 1px; text-underline-offset: .2em; } }
</style>" },
            new[] { "plans", "two to four offers side by side, compared line by line; on phones one after the other", @"<section class=""plans"" id=""plans"">
  <h2>[What there is to choose from]</h2>
  <table>
    <thead><tr><td></td><th scope=""col""><b>[Name]</b><span>[price]</span><small>[for whom]</small></th></tr></thead>
    <tbody>
      <tr><th scope=""row"">[What differs]</th><td>[value]</td></tr>
      <tr><th scope=""row"">[What is included]</th><td><svg class=""i"" role=""img"" aria-label=""yes""><use href=""#i-check""/></svg></td></tr>
    </tbody>
    <tfoot><tr><td></td><td><a class=""button"" href=""#[order]"">[Choose this one]</a></td></tr></tfoot>
  </table>
</section>
<style>
.plans { padding-inline: var(--edge); }
.plans h2 { margin-bottom: 1.5rem; }
.plans table { width: 100%; border-collapse: collapse; table-layout: fixed; }
.plans th, .plans td { padding: .85rem 1rem .85rem 0; border-top: 1px solid var(--line); text-align: left; vertical-align: top; font-weight: 400; line-height: 1.45; }
.plans tbody th { color: var(--soft); }
.plans td { font-variant-numeric: tabular-nums; }
.plans thead :is(th, td), .plans tfoot td { border: 0; }
.plans thead th { padding-bottom: 1.25rem; }
.plans thead b { display: block; font: var(--head); font-size: var(--h3); line-height: 1.25; }
.plans thead span { display: block; margin-top: .15rem; font: var(--head); font-size: var(--h2); line-height: 1.25; }
.plans thead small { display: block; margin-top: .3rem; color: var(--soft); }
.plans tfoot td { padding-top: 1.35rem; }
.plans .i { color: var(--mark); }
.plans tr > :is(th, td):first-child { width: 28%; }
.plans tbody tr { position: relative; z-index: 0; }
.plans tbody th:first-child::before { content: """"; position: absolute; z-index: -1; inset: 0 -.9rem; border-radius: var(--radius); }
@media (hover: hover) { .plans tbody tr:hover th:first-child::before { background: color-mix(in oklch, var(--ink) 5%, transparent); } }
@media (max-width: 52rem) {
  .plans table, .plans :is(thead, tbody, tfoot) { display: block; }
  .plans.apart table { display: grid; gap: 2.75rem; }
  .plans .one { display: grid; gap: .1rem; }
  .plans .one > b { font: var(--head); font-size: var(--h3); }
  .plans .one > span { font: var(--head); font-size: var(--h2); line-height: 1.25; }
  .plans .one > small { color: var(--soft); }
  .plans .one dl { margin-block: .9rem 1.1rem; }
  .plans .one dl > div { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 1rem; padding-block: .6rem; border-top: 1px solid var(--line); }
  .plans .one dt { color: var(--soft); }
  .plans .one dd { text-align: right; }
}
</style>
<script>
for (const plans of document.querySelectorAll('.plans')) {
  const table = plans.querySelector('table'), whole = table.innerHTML, small = matchMedia('(max-width: 52rem)');
  const lay = () => {
    plans.classList.toggle('apart', small.matches);
    if (!small.matches) { table.innerHTML = whole; return; }
    const keep = document.createElement('table');
    keep.innerHTML = whole;
    const heads = [...keep.querySelectorAll('thead th')], rows = [...keep.querySelectorAll('tbody tr')], ends = [...keep.querySelectorAll('tfoot td')];
    table.replaceChildren(...heads.map((head, n) => {
      const one = document.createElement('div'), list = document.createElement('dl');
      one.className = 'one';
      one.innerHTML = head.innerHTML;
      for (const row of rows) {
        const value = row.children[n + 1], line = document.createElement('div');
        if (!value || !value.innerHTML.trim()) continue;
        line.innerHTML = `<dt>${row.children[0].innerHTML}</dt><dd>${value.innerHTML}</dd>`;
        list.append(line);
      }
      one.append(list);
      if (ends[n + 1]) one.append(...ends[n + 1].childNodes);
      return one;
    }));
  };
  small.addEventListener('change', lay);
  lay();
}
</script>" },
            new[] { "people", "who does what and how to reach them, with a photograph if there is one", @"<section class=""section"" id=""people"">
  <h2>[Who you deal with]</h2>
  <ul class=""people"">
    <li><b>[Name]</b><span>[What this person does here]</span><a href=""tel:[+358...]"">[phone or email]</a></li>
  </ul>
</section>
<style>
.people li { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1.2fr) auto; gap: .1rem var(--gap); align-items: baseline; max-width: none; padding-block: .95rem; border-top: 1px solid var(--line); }
.people li:has(img) { grid-template-columns: 4.5rem minmax(0, 1fr) minmax(0, 1.2fr) auto; align-items: center; }
.people img { width: 4.5rem; aspect-ratio: 1; object-fit: cover; border-radius: var(--radius); }
.people span { color: var(--soft); }
.people a { white-space: nowrap; font-variant-numeric: tabular-nums; }
@media (max-width: 52rem) {
  .people li { grid-template-columns: minmax(0, 1fr) auto; }
  .people span { grid-area: 2 / 1; }
  .people li:has(img) { grid-template-columns: 4.5rem minmax(0, 1fr); }
  .people li:has(img) img { grid-row: 1 / 4; }
  .people li:has(img) > :not(img) { grid-area: auto / 2; }
}
</style>" },
            new[] { "split", "a picture that runs off one side and drifts while the page scrolls, text beside it. class=\"split turned\" puts it on the left", @"<section class=""split"" id=""about"">
  <img src=""[picture]"" alt=""[what it shows]"" width=""1600"" height=""1200"" loading=""lazy"">
  <div>
    <h2>[What people should know here]</h2>
    <p>[Two to four sentences with facts]</p>
  </div>
</section>
<style>
.split { display: grid; grid-template-columns: var(--columns); column-gap: var(--gap); padding-inline: var(--edge); }
.split > img { --tall: clamp(26rem, 84svh, 54rem); grid-area: 1 / 2; width: calc(100% + var(--edge)); max-width: none; height: calc(var(--tall) + 2 * var(--reach, 0px)); margin-block: calc(-1 * var(--reach, 0px)); object-fit: cover; }
.split > div { grid-area: 1 / 1; align-self: end; display: grid; gap: 1.25rem; }
.split.turned { grid-template-columns: var(--turned); }
.split.turned > img { grid-column: 1; margin-left: calc(-1 * var(--edge)); }
.split.turned > div { grid-column: 2; }
@media (max-width: 52rem) {
  .split, .split.turned { grid-template-columns: minmax(0, 1fr); gap: 1.75rem; padding: 0; }
  .split > img, .split.turned > img { --tall: 100vw; grid-area: auto; width: 100%; margin-inline: 0; }
  .split > div, .split.turned > div { grid-area: auto; padding-inline: var(--edge); }
}
</style>" },
            new[] { "wide", "one picture over the whole width that drifts while the page scrolls, with a caption", @"<figure class=""wide"">
  <img src=""[picture]"" alt=""[what it shows]"" width=""1920"" height=""1200"" loading=""lazy"">
  <figcaption>[What it shows, when, where]</figcaption>
</figure>
<style>
.wide { display: grid; grid-template-columns: minmax(0, 1fr); }
.wide img { --tall: clamp(22rem, 78svh, 56rem); width: 100%; height: calc(var(--tall) + 2 * var(--reach, 0px)); margin-block: calc(-1 * var(--reach, 0px)); object-fit: cover; }
.wide figcaption { padding: .8rem var(--edge) 0; color: var(--soft); font-size: var(--s); }
@media (max-width: 52rem) { .wide img { --tall: 125vw; } }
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
@media (hover: hover) {
  .catalogue img { clip-path: inset(0); transition: scale .8s var(--out), clip-path .8s var(--out); }
  .catalogue li:hover img { scale: 1.035; clip-path: inset(1.691%); }
}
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
  <p class=""now"" role=""status"" data-open=""[Open now, until {time}]"" data-shut=""[Closed now. We open {day} at {time}]"" data-days=""[Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday]"" data-zone=""[Europe/Helsinki]"" data-season=""[05-01 09-30, or empty for the whole year]"" data-rest=""[Closed for the season. We open again on {date}]"" hidden></p>
  <dl class=""hours"">
    <div data-on=""1-5""><dt>[Monday to Friday]</dt><dd>[7.00 to 16.00]</dd></div>
    <div data-on=""6""><dt>[Saturday]</dt><dd>[10.00 to 14.00]</dd></div>
    <div data-on=""7""><dt>[Sunday]</dt><dd>[Closed]</dd></div>
  </dl>
</section>
<style>
.section > .now { grid-column: 1; max-width: 16ch; font: var(--head); font-size: var(--h3); font-stretch: var(--stretch, 100%); letter-spacing: calc(var(--track) / 2); line-height: 1.25; }
.section > .now + .hours { grid-row: 1 / 3; grid-column: 2; }
.hours { display: grid; align-content: start; }
.hours .today { font-weight: 700; }
.hours > div { display: flex; justify-content: space-between; align-items: baseline; gap: 1.5rem; padding-block: .8rem; border-top: 1px solid var(--line); font-size: var(--l); line-height: 1.3; }
.hours dd { flex: none; max-width: 62%; font-variant-numeric: tabular-nums; text-align: right; }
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
    const [from, to] = (/[[\]]/.test(now.dataset.season || '') ? '' : now.dataset.season || '').split(/[\s,]+/), key = `${String(here.getMonth() + 1).padStart(2, '0')}-${String(here.getDate()).padStart(2, '0')}`;
    if (to && (from <= to ? key < from || key > to : key < from && key > to)) text = now.dataset.rest.replace('{date}', new Date(2024, from.slice(0, 2) - 1, from.slice(3)).toLocaleDateString(document.documentElement.lang === 'en' && !/^America/.test(now.dataset.zone) ? 'en-GB' : document.documentElement.lang || 'en', { day: 'numeric', month: 'long' }));
    else if (on?.shut && time >= on.open && time < on.shut) text = now.dataset.open.replace('{time}', write(on.shut));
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
            new[] { "contact", "the phone number very large, email, address, and if wanted a form that turns into its own confirmation", @"<section class=""section"" id=""contact"">
  <h2>[Book a walk]</h2>
  <div class=""aside reach"">
    <a class=""big"" href=""tel:[number]"">[phone]</a>
    <a href=""mailto:[address]"">[email]</a>
    <p>[When someone answers, how fast]</p>
  </div>
  <form class=""form"" action=""mailto:[address]"" data-wait=""[Sending]"" data-done=""[Your mail program opens with the message. Press send there.]"" data-failed=""[That did not go through. Write to us at address instead.]"" data-unset=""[Nothing was sent: this page has no address for messages yet.]"" novalidate>
    <div class=""field""><label for=""name"">[Your name]</label><input id=""name"" placeholder="" "" name=""name"" autocomplete=""name"" required data-wrong=""[Write your name]""><p class=""help""></p></div>
    <div class=""field""><label for=""mail"">[Phone or email]</label><input id=""mail"" placeholder="" "" name=""mail"" autocomplete=""email"" required data-wrong=""[Write how we can reach you]""><p class=""help""></p></div>
    <div class=""field all""><label for=""message"">[What should we know?]</label><textarea id=""message"" placeholder="" "" name=""message"" rows=""4""></textarea></div>
    <button class=""button"">[Send]</button>
    <p class=""done"" role=""status""></p>
  </form>
</section>
<style>
.reach { display: grid; justify-items: start; container-type: inline-size; }
.section:not(:has(.form)) > .reach { grid-column: 1 / -1; }
.reach a { display: inline-flex; align-items: center; min-height: 2.75rem; }
.reach .big { font: var(--head); font-stretch: var(--stretch, 100%); letter-spacing: var(--track); font-size: clamp(var(--h3), 10cqi, 8.5rem); line-height: 1.1; text-decoration: none; }
.form { grid-row: 1 / 3; display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 1.25rem 1.5rem; }
.form > .all, .form > .done { grid-column: 1 / -1; }
.form > .button { justify-self: start; }
@media (max-width: 52rem) { .form { grid-row: auto; } }
.form .button { transition: background-color .15s, scale .16s var(--out), padding .5s var(--out), border-radius .5s var(--out); }
.form .button svg { fill: none; stroke: currentColor; stroke-width: 2.6; stroke-linecap: round; stroke-linejoin: round; stroke-dasharray: 1; }
.form.sent :is(input, select, textarea) { padding-inline: 0; border-color: transparent; background: transparent; color: var(--ink); resize: none; transition: padding .5s var(--out), border-color .4s, background-color .4s, color .4s; }
.form.sent .field { transition: opacity .3s; }
.form.sent .field:has(:is(input, textarea):placeholder-shown) { display: none; }
.form.sent textarea { min-height: 0; field-sizing: content; transition: min-height .5s var(--out), padding .5s var(--out), border-color .4s, background-color .4s, color .4s; }
.form.sent > .done { display: grid; align-content: center; min-height: 3rem; margin: -4.25rem 0 0 4rem; font: var(--head); font-size: var(--h3); font-stretch: var(--stretch, 100%); line-height: 1.2; animation: said .7s .25s var(--out) both; }
.form.sent > .button { width: 3rem; padding: 0; border-radius: 50%; opacity: 1; pointer-events: none; }
.form.sent > .button svg { animation: drawn .45s .2s var(--out) both; }
@keyframes said { from { opacity: 0; translate: 0 1rem; } }
@keyframes drawn { from { stroke-dashoffset: 1; } }
@media (max-width: 34rem) { .form { grid-template-columns: minmax(0, 1fr); } }
</style>
<script>
document.querySelectorAll('.form').forEach(form => {
  const done = form.querySelector('.done'), say = text => { if (done) done.textContent = text || ''; };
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
    const to = form.getAttribute('action'), button = form.querySelector('.button'), data = new FormData(form);
    if (to === null) return form.dispatchEvent(new CustomEvent('ready', { detail: Object.fromEntries(data) }));
    if (!to || to.includes('[')) return say(form.dataset.unset);
    if (to.startsWith('mailto:')) {
      const name = x => form.querySelector(`label[for=""${form.elements[x].id}""]`)?.textContent || x;
      location.href = `${to}?subject=${encodeURIComponent(document.title)}&body=${encodeURIComponent([...data].filter(x => x[1]).map(([k, v]) => `${name(k)}: ${v}`).join('\n'))}`;
      return say(form.dataset.done);
    }
    const word = button.textContent;
    button.disabled = true;
    button.style.minWidth = button.offsetWidth + 'px';
    if (form.dataset.wait) button.textContent = form.dataset.wait;
    fetch(to, { method: 'POST', body: data, headers: { Accept: 'application/json' } })
      .then(r => {
        if (!r.ok) throw r;
        for (const x of form.elements) if (x !== button) x.readOnly = true;
        button.style.minWidth = '';
        button.innerHTML = '<svg viewBox=""0 0 24 24"" aria-hidden=""true""><path pathLength=""1"" d=""m5 12.5 4.5 4.5L19 7""/></svg>';
        button.setAttribute('aria-label', form.dataset.done || '');
        say(form.dataset.done);
        form.classList.add('sent');
      })
      .catch(() => { button.textContent = word; say(form.dataset.failed); })
      .finally(() => { button.disabled = form.matches('.sent'); });
  });
});
</script>" },
            new[] { "booking", "a calendar with the free days, the times, how many of what and the sum; it turns into the ticket. For everything that has a day: seats, tables, rooms, rentals, courses, appointments", @"<section class=""section"" id=""booking"">
  <h2>[Book a seat]</h2>
  <div class=""aside""><p>[Where to come, what to bring, how people pay]</p></div>
  <form class=""book"" action=""mailto:[address]"" data-season=""[05-01 09-30, or empty for the whole year]"" data-days=""[1-7, Monday is 1]"" data-closed=""[2027-06-25, or empty]"" data-times=""[10.30 14.00, or 10.00-16.00/60 for every hour, or empty if only the day is chosen]"" data-notice=""[minutes before a start when booking ends]"" data-zone=""[Europe/Helsinki]"" data-sum=""[# €]"" data-choose=""[Choose a day]"" data-wrong=""[Choose a day first]"" data-wait=""[Sending]"" data-done=""[Booked. See you at the harbour]"" data-mail=""[Your mail program opens with the booking. Press send there to finish.]"" data-unset=""[Nothing was sent: this page has no address for bookings yet.]"" data-failed=""[That did not go through. Call us instead.]"" novalidate>
    <div class=""plan"">
      <div class=""day""></div>
      <div class=""pick"">
        <fieldset class=""time""><legend>[Leaves at]</legend></fieldset>
        <ul class=""what"">
          <li data-each=""[68]"">[Adult]</li>
          <li data-each=""[30]"">[Child under 15]</li>
        </ul>
      </div>
    </div>
    <div class=""who"">
      <div class=""field""><label for=""name"">[Your name]</label><input id=""name"" placeholder="" "" name=""name"" autocomplete=""name"" required data-wrong=""[Write your name]""><p class=""help""></p></div>
      <div class=""field""><label for=""mail"">[Phone or email]</label><input id=""mail"" placeholder="" "" name=""mail"" autocomplete=""email"" required data-wrong=""[Write how we can reach you]""><p class=""help""></p></div>
    </div>
    <p class=""sum""><span></span><output></output></p>
    <button class=""button"">[Book]</button>
    <p class=""done"" role=""status""></p>
  </form>
</section>
<style>
.book { grid-row: 1 / 3; container-type: inline-size; display: grid; gap: 1.75rem; }
.book > .button { justify-self: start; }
.plan, .who { display: grid; gap: 1.75rem clamp(1.5rem, 6cqi, 4rem); align-items: start; }
@media (max-width: 52rem) { .book { grid-row: auto; } }
@container (min-width: 40rem) { .plan, .who { grid-template-columns: 20rem minmax(0, 1fr); } }
.day { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto auto; align-items: center; gap: .25rem; }
.day > b { font: var(--head); font-size: var(--h3); font-stretch: var(--stretch, 100%); line-height: 1.2; }
.day > b::first-letter { text-transform: uppercase; }
.day > button, .step button { display: grid; place-items: center; width: 2.75rem; height: 2.75rem; border-radius: var(--radius); transition: background-color .15s, scale .16s var(--out), opacity .15s; }
.day > button svg, .step svg { width: 1.1rem; height: 1.1rem; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
.day > button:last-of-type { margin-right: -.8rem; }
:is(.day, .step) button:active { scale: .92; }
:is(.day, .step) button:disabled { opacity: .28; cursor: default; }
.week, .days { grid-column: 1 / -1; display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); text-align: center; }
.week { color: var(--soft); font-size: var(--s); }
.days { position: relative; grid-template-rows: repeat(6, 2.75rem); font-variant-numeric: tabular-nums; }
.days button { position: relative; z-index: 1; border-radius: var(--radius); transition: background-color .15s, color .2s; }
.days button:disabled { opacity: .3; }
.days button[aria-current] { text-decoration: underline; text-underline-offset: .3em; }
.days button[aria-pressed=true] { color: var(--ground); font-weight: 700; }
.days > i { position: absolute; inset: 0 auto auto 0; width: calc(100% / 7); height: 2.75rem; border-radius: var(--radius); background: var(--mark); translate: calc(var(--x) * 100%) calc(var(--y) * 100%); transition: translate .32s var(--move), opacity .15s, scale .2s var(--out); }
.days > i[hidden] { display: block; opacity: 0; scale: .6; }
.day.wrong { animation: no .36s; }
.pick { display: grid; gap: 1.5rem; }
.time { display: flex; flex-wrap: wrap; gap: .5rem; min-width: 0; padding: 0; border: 0; }
.time legend { display: flex; align-items: center; min-height: 2.75rem; padding: 0; font-weight: 600; }
.time label { position: relative; display: grid; place-items: center; min-height: 2.75rem; padding-inline: 1rem; border: 1px solid var(--line); border-radius: var(--radius); font-variant-numeric: tabular-nums; cursor: pointer; transition: background-color .15s, color .15s; }
.time input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
.time label:has(:checked) { border-color: transparent; background: var(--mark); color: var(--ground); font-weight: 700; }
.time label:has(:disabled) { opacity: .3; }
.time label:has(:focus-visible) { outline: 2px solid var(--ink); outline-offset: 3px; }
.time[hidden], .what[hidden] { display: none; }
.time.one:not([hidden]) { display: block; }
.time.one legend { float: left; margin-right: .5em; }
.time.one label { display: inline-flex; align-items: center; padding: 0; border: 0; background: none; color: inherit; }
.what li { display: grid; grid-template-columns: minmax(0, 1fr) auto auto; align-items: center; gap: .25rem 1.25rem; max-width: none; padding-block: .5rem; border-top: 1px solid var(--line); }
.what li:last-child { border-bottom: 1px solid var(--line); }
.what li > span { color: var(--soft); font-variant-numeric: tabular-nums; white-space: nowrap; }
.step { display: grid; grid-template-columns: 2.75rem 1.75rem 2.75rem; align-items: center; margin-right: -.8rem; text-align: center; font-weight: 700; font-variant-numeric: tabular-nums; }
.what label { display: contents; cursor: pointer; }
.what input { width: 1.35rem; height: 1.35rem; margin: .7rem 0; accent-color: var(--mark); }
@media (hover: hover) { .day > button:enabled:hover, .step button:enabled:hover, .days button:enabled:not([aria-pressed=true]):hover, .time label:not(:has(:checked), :has(:disabled)):hover { background: color-mix(in oklch, var(--ink) 9%, transparent); } }
.sum { display: flex; justify-content: space-between; align-items: baseline; gap: 1.5rem; max-width: none; font: var(--head); font-size: var(--l); font-stretch: var(--stretch, 100%); line-height: 1.25; }
.sum > span::first-letter { text-transform: uppercase; }
.sum.open > span { color: var(--soft); font: var(--text); font-size: var(--l); line-height: 1.25; }
.sum output { font-size: var(--h3); font-variant-numeric: tabular-nums; white-space: nowrap; }
.book > .done { font-weight: 600; }
.ticket { position: relative; overflow: clip; display: grid; gap: .3rem; justify-self: start; width: min(100%, 27rem); padding: 1.5rem 1.75rem 1.6rem; border-radius: .7rem; background: var(--mark); color: var(--ground); line-height: 1.4; }
.ticket p { max-width: none; }
.ticket .big { font-size: var(--h2); line-height: 1.05; }
.ticket .big::first-letter { text-transform: uppercase; }
.ticket .big + p { font: var(--head); font-size: var(--h3); font-stretch: var(--stretch, 100%); line-height: 1.3; font-variant-numeric: tabular-nums; }
.ticket hr { position: relative; width: calc(100% + 3.5rem); height: 1.5rem; margin: .5rem -1.75rem; border: 0; background: radial-gradient(circle at 50%, var(--ground) 1.5px, transparent 2px) 0 50% / 10px 4px repeat-x; }
.ticket hr::before, .ticket hr::after { content: """"; position: absolute; top: 0; left: -.75rem; width: 1.5rem; height: 1.5rem; border-radius: 50%; background: var(--ground); }
.ticket hr::after { left: auto; right: -.75rem; }
.ticket li { display: flex; gap: .6rem; max-width: none; font-variant-numeric: tabular-nums; }
.ticket li > span:empty { display: none; }
.ticket li > span:first-child { min-width: 1.1em; }
.ticket li > span:nth-child(2) { flex: 1; }
.ticket li:last-child { margin-top: .3rem; font-weight: 700; }
.slot { overflow: clip; overflow-clip-margin: 2px; }
.slot > .ticket { animation: print 1.5s both; }
.book.sent > :not(.slot, .done) { display: none; }
.book.sent > .done { order: -1; font: var(--head); font-size: var(--h3); font-stretch: var(--stretch, 100%); line-height: 1.25; }
@keyframes print { from { translate: 0 -101%; } to { translate: 0; } }
@supports (animation-timing-function: linear(0, 1)) { .slot > .ticket { animation-timing-function: linear(0, .16 9%, .18 14%, .37 26%, .39 31%, .6 46%, .62 51%, .82 68%, .84 73%, 1); } }
@keyframes no { 20%, 60% { translate: -.35rem; } 40%, 80% { translate: .35rem; } }
</style>
<script>
document.querySelectorAll('.book').forEach(form => {
  const set = form.dataset, said = document.documentElement.lang || 'en', lang = said === 'en' && !/^America/.test(set.zone) ? 'en-GB' : said, $ = s => form.querySelector(s), two = n => String(n).padStart(2, '0');
  const day = $('.day'), time = $('.time'), what = $('.what'), sum = $('.sum'), done = $('.done'), button = $('.button');
  const here = () => { try { return new Date(new Date().toLocaleString('en-US', { timeZone: set.zone })); } catch { return new Date(); } };
  const iso = d => `${d.getFullYear()}-${two(d.getMonth() + 1)}-${two(d.getDate())}`, inside = (v, a, b) => a <= b ? v >= a && v <= b : v >= a || v <= b;
  const at = t => { const [h, m] = t.split(/[.:]/).map(Number); return h * 60 + (m || 0); }, dot = /\d(\D)\d/.exec(set.times)?.[1] === ':' ? ':' : '.';
  const list = s => (/[[\]]/.test(s || '') ? '' : s || '').split(/[\s,]+/).filter(Boolean);
  const times = list(set.times).flatMap(t => {
    const [from, to, step] = t.split(/[-/]/);
    if (!to) return [t];
    const all = [];
    for (let m = at(from); m <= at(to); m += +step || 60) all.push(Math.floor(m / 60) + dot + two(m % 60));
    return all;
  });
  const week = new Set(list(set.days).flatMap(d => { const [a, b = a] = d.split('-').map(Number); return Array.from({ length: b - a + 1 }, (_, i) => a + i); })), closed = list(set.closed), [from = '01-01', to = '12-31'] = list(set.season), notice = parseInt(set.notice) || 0;
  const left = (d, t) => iso(d) > iso(here()) || iso(d) === iso(here()) && at(t) - notice > here().getHours() * 60 + here().getMinutes();
  const free = d => inside(iso(d).slice(5), from, to) && (!week.size || week.has(d.getDay() || 7)) && !closed.includes(iso(d)) && (times.length ? times.some(t => left(d, t)) : iso(d) >= iso(here()));
  const say = (d, o) => d.toLocaleDateString(lang, o), plus = (d, n) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
  const money = n => (set.sum || '#').replace('#', n.toLocaleString(lang, { minimumFractionDigits: n % 1 ? 2 : 0, maximumFractionDigits: 2 }));
  const sign = d => `<svg viewBox=""0 0 24 24"" aria-hidden=""true""><path d=""${d}""/></svg>`;
  let first = 1;
  try { const l = new Intl.Locale(lang); first = (l.getWeekInfo?.() || l.weekInfo)?.firstDay || 1; } catch {}

  let picked = null, focus = here();
  for (let k = 0; k < 400 && !free(focus); k++) focus = plus(focus, 1);
  const last = plus(here(), 400);
  let month = new Date(focus.getFullYear(), focus.getMonth(), 1);
  day.innerHTML = `<b aria-live=""polite""></b><button type=""button"">${sign('m14.5 6-6 6 6 6')}</button><button type=""button"">${sign('m9.5 6 6 6-6 6')}</button><div class=""week"" aria-hidden=""true"">${Array.from({ length: 7 }, (_, i) => `<span>${say(new Date(2024, 0, first + i), { weekday: 'short' })}</span>`).join('')}</div><div class=""days"" role=""group""></div>`;
  const [back, on] = day.querySelectorAll('button'), grid = day.querySelector('.days'), spot = document.createElement('i');
  const months = n => new Date(month.getFullYear(), month.getMonth() + n, 1);
  back.setAttribute('aria-label', say(months(-1), { month: 'long' }));

  const draw = way => {
    day.firstChild.textContent = say(month, { month: 'long', year: 'numeric' });
    grid.setAttribute('aria-label', day.firstChild.textContent);
    back.disabled = iso(month) <= iso(here()).slice(0, 8) + '01';
    on.disabled = months(1) > last;
    back.setAttribute('aria-label', say(months(-1), { month: 'long', year: 'numeric' }));
    on.setAttribute('aria-label', say(months(1), { month: 'long', year: 'numeric' }));
    const start = (month.getDay() - first % 7 + 7) % 7, days = new Date(month.getFullYear(), month.getMonth() + 1, 0).getDate();
    grid.innerHTML = Array.from({ length: days }, (_, i) => {
      const d = plus(month, i), ok = free(d);
      return `<button type=""button"" data-d=""${iso(d)}"" aria-label=""${say(d, { weekday: 'long', day: 'numeric', month: 'long' })}"" aria-pressed=""${iso(d) === picked}""${iso(d) === iso(here()) ? ' aria-current=""date""' : ''} tabindex=""-1""${i ? '' : ` style=""grid-column: ${start + 1}""`}${ok ? '' : ' disabled'}>${i + 1}</button>`;
    }).join('');
    grid.prepend(spot);
    const tab = grid.querySelector('[aria-pressed=true]') || grid.querySelector(`[data-d=""${iso(focus)}""]:enabled`) || grid.querySelector('button:enabled');
    if (tab) tab.tabIndex = 0;
    mark(true);
    if (way && matchMedia('(prefers-reduced-motion: no-preference)').matches) grid.animate([{ opacity: 0, translate: `${way * 1.5}rem` }, {}], { duration: 240, easing: 'cubic-bezier(.22, 1, .36, 1)' });
  };
  const mark = still => {
    const b = grid.querySelector('[aria-pressed=true]'), d = b && +b.textContent - 1, start = (month.getDay() - first % 7 + 7) % 7;
    const fresh = spot.hidden;
    spot.hidden = !b;
    if (!b) return;
    if (still || fresh) spot.style.transition = 'opacity .15s, scale .2s';
    spot.style.setProperty('--x', (start + d) % 7);
    spot.style.setProperty('--y', Math.floor((start + d) / 7));
    spot.offsetWidth;
    spot.style.transition = '';
  };
  spot.hidden = true;

  time.insertAdjacentHTML('beforeend', times.map(t => `<label><input type=""radio"" name=""time"" value=""${t}"">${t}</label>`).join(''));
  time.hidden = !times.length;
  time.classList.toggle('one', times.length === 1);
  const clocks = [...time.querySelectorAll('input')];
  if (times.length === 1) clocks[0].checked = true;

  const single = what.hasAttribute('data-one'), items = [...what.children].map((li, n) => {
    const name = li.textContent.trim(), each = parseFloat((li.dataset.each || '').replace(',', '.')) || 0, it = { name, each, n: n ? 0 : 1 };
    if (single) {
      li.innerHTML = `<label>${name}<span>${money(each)}</span><input type=""radio"" name=""what""${n ? '' : ' checked'}></label>`;
      li.querySelector('input').addEventListener('change', () => { items.forEach(x => { x.n = x === it ? 1 : 0; }); tell(); });
      return it;
    }
    li.innerHTML = `${name}<span>${money(each)}</span><div class=""step"" role=""group"" aria-label=""${name}""><button type=""button"" aria-label=""&minus; ${name}"">${sign('M6 12h12')}</button><output>${it.n}</output><button type=""button"" aria-label=""+ ${name}"">${sign('M6 12h12M12 6v12')}</button></div>`;
    const [less, more] = li.querySelectorAll('button'), out = li.querySelector('output');
    const go = by => {
      it.n = Math.max(0, Math.min(+set.most || 99, it.n + by));
      out.textContent = it.n;
      if (matchMedia('(prefers-reduced-motion: no-preference)').matches) out.animate([{ opacity: 0, translate: `0 ${by * .45}em` }, {}], { duration: 180, easing: 'cubic-bezier(.22, 1, .36, 1)' });
      tell();
    };
    less.addEventListener('click', () => go(-1));
    more.addEventListener('click', () => go(1));
    it.less = less;
    return it;
  });

  what.hidden = single && items.length < 2;

  const total = () => items.reduce((a, i) => a + i.n * i.each, 0), clock = () => clocks.find(c => c.checked)?.value || '', date = o => say(new Date(picked + 'T00:00'), o);
  const tell = () => {
    const some = items.reduce((a, i) => a + i.n, 0);
    items.forEach(i => { if (i.less) i.less.disabled = !i.n || some < 2; });
    if (picked) {
      clocks.forEach(c => { c.disabled = !left(new Date(picked + 'T00:00'), c.value); if (c.disabled) c.checked = false; });
      if (!clock() && clocks.length) (clocks.find(c => !c.disabled) || {}).checked = true;
    }
    sum.classList.toggle('open', !picked);
    sum.firstChild.textContent = picked ? date({ weekday: 'long', day: 'numeric', month: 'long' }) + (clock() ? ', ' + clock() : '') : set.choose || '';
    const out = sum.querySelector('output'), now = money(total());
    if (out.textContent && out.textContent !== now && matchMedia('(prefers-reduced-motion: no-preference)').matches) out.animate([{ opacity: 0, translate: '0 .3em' }, {}], { duration: 200, easing: 'cubic-bezier(.22, 1, .36, 1)' });
    out.textContent = now;
    done.textContent = '';
  };
  const choose = d => {
    picked = d;
    grid.querySelectorAll('button').forEach(b => { b.setAttribute('aria-pressed', String(b.dataset.d === d)); b.tabIndex = b.dataset.d === d ? 0 : -1; });
    mark();
    tell();
  };
  back.addEventListener('click', () => { month = months(-1); draw(-1); });
  on.addEventListener('click', () => { month = months(1); draw(1); });
  grid.addEventListener('click', e => { const b = e.target.closest('button'); if (b) choose(b.dataset.d); });
  grid.addEventListener('keydown', e => {
    const by = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }[e.key];
    if (!by) return;
    e.preventDefault();
    let d = plus(new Date(e.target.dataset.d + 'T00:00'), by);
    for (let k = 0; k < 60 && !free(d); k++) d = plus(d, by);
    if (!free(d) || d > last) return;
    if (d.getMonth() !== month.getMonth()) { month = new Date(d.getFullYear(), d.getMonth(), 1); focus = d; draw(Math.sign(by)); }
    grid.querySelector(`[data-d=""${iso(d)}""]`).focus();
  });
  time.addEventListener('change', tell);
  draw(0);
  tell();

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
  form.addEventListener('focusout', e => { if (e.target.value && e.target.closest('.field')) check(e.target); });
  form.addEventListener('input', e => { if (e.target.closest('.wrong')) check(e.target); });
  form.addEventListener('submit', e => {
    e.preventDefault();
    if (!picked) {
      done.textContent = set.wrong || '';
      day.classList.remove('wrong');
      day.offsetWidth;
      day.classList.add('wrong');
      return (grid.querySelector('[tabindex=""0""]') || on).focus();
    }
    const bad = [...form.elements].filter(x => x.closest('.field') && x.willValidate && !check(x));
    if (bad.length) return bad[0].focus();
    const to = form.getAttribute('action') || '', lines = items.filter(i => i.n).map(i => [single ? '' : i.n, i.name, money(i.n * i.each)]), data = new FormData();
    const label = x => form.querySelector(`label[for=""${x.id}""]`)?.textContent || x.name;
    data.set('day', picked);
    data.set('time', clock());
    data.set('what', lines.map(l => `${l[0]} ${l[1]}`.trim()).join(', '));
    data.set('total', money(total()));
    form.querySelectorAll('.field :is(input, select, textarea)').forEach(x => data.set(x.name, x.value));
    if (!to || to.includes('[')) { done.textContent = set.unset || ''; return; }
    if (to.startsWith('mailto:')) {
      const head = `${date({ weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })}${clock() ? ', ' + clock() : ''}`;
      location.href = `${to}?subject=${encodeURIComponent(head)}&body=${encodeURIComponent([head, ...lines.map(l => `${l[0]} ${l[1]}: ${l[2]}`.trim()), money(total()), '', ...[...form.querySelectorAll('.field :is(input, select, textarea)')].filter(x => x.value).map(x => `${label(x)}: ${x.value}`)].join('\n'))}`;
      done.textContent = set.mail || '';
      return;
    }
    const word = button.textContent;
    button.disabled = true;
    button.style.minWidth = button.offsetWidth + 'px';
    if (set.wait) button.textContent = set.wait;
    fetch(to, { method: 'POST', body: data, headers: { Accept: 'application/json' } }).then(r => {
      if (!r.ok) throw r;
      const slot = document.createElement('div'), row = all => { const li = document.createElement('li'); li.append(...all.map(t => Object.assign(document.createElement('span'), { textContent: t }))); return li; };
      slot.className = 'slot';
      slot.innerHTML = '<div class=""ticket"" tabindex=""-1""><p></p><p class=""big""></p><p></p><hr><ul></ul></div>';
      const [name, big, small] = slot.querySelectorAll('p'), ul = slot.querySelector('ul');
      name.textContent = document.querySelector('.bar .name')?.textContent || document.title.split(':')[0];
      big.textContent = date({ day: 'numeric', month: 'long' });
      small.textContent = date({ weekday: 'long' }) + (clock() ? ', ' + clock() : '');
      ul.append(...lines.map(row), row(['', form.elements.name?.value || '', money(total())]));
      form.classList.add('sent');
      form.append(slot);
      done.textContent = set.done || '';
      slot.firstChild.focus({ preventScroll: true });
      form.closest('section').scrollIntoView({ block: 'nearest', behavior: 'smooth' });
    }).catch(() => { button.textContent = word; done.textContent = set.failed || ''; }).finally(() => { button.disabled = false; });
  });
});
</script>" },
            new[] { "lines", "a headline that rises line by line", @"<h1 data-lines>One sentence that carries the whole page</h1>
<style>
[data-lines]:has(> .line) { display: grid; }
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
.lens { --x: 64%; --y: 42%; --r: 17vmin; position: relative; overflow: clip; touch-action: pan-y; transition: --r .5s var(--out); }
.lens img { width: 100%; height: 100%; object-fit: cover; }
.lens img + img { position: absolute; inset: 0; mask-image: radial-gradient(circle var(--r) at var(--x) var(--y), #000 calc(100% - 1px), transparent); }
.lens::after { content: """"; position: absolute; left: var(--x); top: var(--y); width: calc(2 * var(--r)); height: calc(2 * var(--r)); border-radius: 50%; box-shadow: 0 0 0 3px #fff, 0 .75rem 2.5rem rgb(0 0 0 / .45); translate: -50% -50%; pointer-events: none; }
.lens.near { --r: 26vmin; }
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
            new[] { "divider", "before and after under one line that is dragged", @"<figure class=""divider"">
  <img src=""[picture before]"" alt=""[what it looked like]"" width=""1600"" height=""1000"">
  <img src=""[picture after]"" alt=""[what it looks like now]"" width=""1600"" height=""1000"">
  <input type=""range"" min=""0"" max=""100"" value=""50"" step=""1"" aria-label=""[Before and after]"">
</figure>
<style>
@property --at { syntax: ""<number>""; inherits: true; initial-value: 50; }
.divider { position: relative; height: clamp(20rem, 80svh, 56rem); overflow: clip; cursor: ew-resize; touch-action: pan-y; user-select: none; }
.divider.free { transition: --at .45s var(--out); }
.divider img { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; pointer-events: none; }
.divider img + img { clip-path: inset(0 0 0 calc(var(--at) * 1%)); }
.divider::before, .divider::after { content: """"; position: absolute; z-index: 1; left: calc(var(--at) * 1%); pointer-events: none; }
.divider::before { inset-block: 0; width: 2px; margin-left: -1px; background: #fff; box-shadow: 0 0 10px rgb(0 0 0 / .4); }
.divider::after { top: 50%; width: 3.25rem; height: 3.25rem; margin: -1.625rem; border-radius: 50%; background: #fff url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 52 52'%3E%3Cpath d='m20 19-7 7 7 7M32 19l7 7-7 7' fill='none' stroke='%23000' stroke-width='2.6' stroke-linecap='round' stroke-linejoin='round'/%3E%3C/svg%3E""); box-shadow: 0 2px 12px rgb(0 0 0 / .35); transition: scale .2s var(--out); }
.divider:active::after { scale: .92; }
.divider input { position: absolute; inset: 0; width: 100%; height: 100%; margin: 0; opacity: 0; pointer-events: none; }
.divider:has(:focus-visible) { outline: 2px solid var(--ink); outline-offset: 3px; }
</style>
<script>
document.querySelectorAll('.divider').forEach(box => {
  const knob = box.querySelector('input'), set = v => { knob.value = v; box.style.setProperty('--at', v); };
  const aim = e => { const r = box.getBoundingClientRect(); set(Math.max(0, Math.min(100, (e.clientX - r.left) / r.width * 100))); };
  let held = false;
  box.classList.add('free');
  knob.addEventListener('input', () => set(knob.value));
  box.addEventListener('pointerdown', e => { held = true; box.setPointerCapture(e.pointerId); aim(e); knob.focus({ preventScroll: true, focusVisible: false }); });
  box.addEventListener('pointermove', e => { if (held) { box.classList.remove('free'); aim(e); } });
  for (const end of ['pointerup', 'pointercancel']) box.addEventListener(end, () => { held = false; box.classList.add('free'); });
  if (matchMedia('(prefers-reduced-motion: no-preference)').matches) new IntersectionObserver((list, me) => {
    if (!list[0].isIntersecting) return;
    me.disconnect();
    if (!held) box.animate([{ '--at': 50 }, { '--at': 78, offset: .3 }, { '--at': 30, offset: .7 }, { '--at': 50 }], { duration: 1900, easing: 'ease-in-out' });
  }, { threshold: .6 }).observe(box);
});
</script>" },
            new[] { "fan", "three to six tall pictures, the one pointed at opens wide", @"<ul class=""fan"">
  <li tabindex=""0""><img src=""[picture]"" alt=""[what it shows]"" width=""1200"" height=""1200"" loading=""lazy""><div><h3>[Name]</h3><p>[One line with facts]</p></div></li>
</ul>
<style>
.fan { display: flex; gap: .4rem; height: clamp(26rem, 80svh, 52rem); }
.fan li { position: relative; flex: 1 1 0; min-width: 0; max-width: none; overflow: clip; color: #fff; cursor: pointer; transition: flex-grow .7s var(--out); }
.fan .on { flex-grow: 5; cursor: default; }
.fan img { position: absolute; left: 50%; width: min(68vw, 78rem); max-width: none; height: 100%; object-fit: cover; translate: -50% 0; }
.fan li::after { content: """"; position: absolute; inset: 45% 0 0; background: linear-gradient(to top, rgb(0 0 0 / .8), rgb(0 0 0 / .68) 25%, rgb(0 0 0 / .38) 55%, rgb(0 0 0 / .1) 82%, transparent); opacity: 0; transition: opacity .3s; }
.fan div { position: absolute; z-index: 1; left: clamp(1.25rem, 2.4vw, 2.5rem); bottom: clamp(1.1rem, 2.2vw, 2.2rem); width: min(26rem, 68vw); opacity: 0; translate: 0 1rem; transition: opacity .15s, translate .2s; }
.fan .on::after { opacity: 1; }
.fan .on div { opacity: 1; translate: 0 0; transition: opacity .35s .22s, translate .6s .22s var(--out); }
.fan li:focus-visible { outline-offset: -5px; outline-color: #fff; }
@media (max-width: 52rem) {
  .fan { flex-direction: column; height: min(46rem, 118svh); }
  .fan img { left: 0; top: 50%; width: 100%; height: 30rem; translate: 0 -50%; }
}
</style>
<script>
document.querySelectorAll('.fan').forEach(fan => {
  const open = li => { if (li) [...fan.children].forEach(x => x.classList.toggle('on', x === li)); };
  open(fan.firstElementChild);
  for (const kind of ['pointerover', 'focusin', 'click']) fan.addEventListener(kind, e => open(e.target.closest('li')));
});
</script>" },
            new[] { "follow", "a list of names, and the picture of each follows the pointer", @"<section class=""follow"" id=""works"">
  <h2>[What these are]</h2>
  <ul>
    <li><a href=""[where it leads]""><h3>[Name]</h3><span>[One fact]</span><img src=""[picture]"" alt=""[what it shows]"" width=""900"" height=""1100"" loading=""lazy""></a></li>
  </ul>
</section>
<style>
.follow { padding-inline: var(--edge); }
.follow h2 { margin-bottom: 1.75rem; }
.follow li { max-width: none; border-top: 1px solid var(--line); }
.follow a { display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; gap: .1rem 1.5rem; padding-block: 1.1rem; text-decoration: none; }
.follow h3 { font-size: var(--h2); line-height: 1.1; }
.follow img { grid-area: 1 / 2 / 3; width: 5.5rem; aspect-ratio: 4 / 5; object-fit: cover; }
@media (hover: hover) and (min-width: 52rem) {
  .follow a { align-items: baseline; }
  .follow li :is(h3, span) { transition: opacity .25s, translate .45s var(--out); }
  .follow ul:has(.on) li:not(.on) :is(h3, span) { opacity: .32; }
  .follow .on h3 { translate: 1rem 0; }
  .follow img { position: fixed; z-index: 5; left: 0; top: 0; width: clamp(13rem, 21vw, 22rem); translate: var(--x) var(--y); clip-path: inset(100% 0 0); pointer-events: none; transition: clip-path .5s var(--out); }
  .follow .on img { z-index: 6; clip-path: inset(0); }
}
</style>
<script>
document.querySelectorAll('.follow ul').forEach(list => {
  const rows = [...list.children], calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  let to = [0, 0], at = null, on = 0;
  const step = () => {
    at = at && !calm ? at.map((v, i) => v + (to[i] - v) * .14) : [...to];
    list.style.setProperty('--x', at[0].toFixed(1) + 'px');
    list.style.setProperty('--y', at[1].toFixed(1) + 'px');
    on = Math.hypot(to[0] - at[0], to[1] - at[1]) > .4 ? requestAnimationFrame(step) : 0;
  };
  const edge = (s, side) => Math[side === 'right' ? 'max' : 'min'](...rows.map(r => { const at = document.createRange(); at.selectNodeContents(r.querySelector(s)); return at.getBoundingClientRect()[side]; }));
  const aim = (x, y) => {
    const box = rows[0].querySelector('img').getBoundingClientRect(), w = box.width, h = box.height, left = edge('h3', 'right') + 40, room = Math.max(0, edge('span', 'left') - 40 - w - left);
    to = [Math.min(left, innerWidth - w - 12) + room * Math.max(0, Math.min(1, x / innerWidth)), Math.max(12, Math.min(innerHeight - h - 12, y - h / 2))];
    if (!on) on = requestAnimationFrame(step);
  };
  const show = row => rows.forEach(r => r.classList.toggle('on', r === row));
  list.addEventListener('pointermove', e => { if (e.pointerType !== 'mouse') return; show(e.target.closest('li')); aim(e.clientX, e.clientY); });
  list.addEventListener('pointerleave', () => { show(null); at = null; });
  list.addEventListener('focusin', e => { if (!e.target.matches(':focus-visible')) return; const row = e.target.closest('li'), r = row.getBoundingClientRect(); show(row); aim(r.left + r.width * .6, r.top + r.height / 2); });
  list.addEventListener('focusout', () => show(null));
  addEventListener('scroll', () => { if (at) show(null); }, { passive: true });
});
</script>" },
            new[] { "zoom", "pictures of any shape in even rows; a click carries one on an arc into the middle", @"<ul class=""zoom"">
  <li><button><img src=""[picture]"" alt=""[what it shows]"" width=""1600"" height=""1100"" loading=""lazy""></button><p>[Name or what it is]</p></li>
</ul>
<style>
.zoom { display: flex; flex-wrap: wrap; gap: 1.5rem .75rem; padding-inline: var(--edge); }
.zoom::after { content: """"; flex-grow: 9999; }
.zoom li { flex: var(--wide, 1.4) 1 calc(var(--wide, 1.4) * clamp(9rem, 21vw, 21rem)); max-width: none; }
@media (max-width: 34rem) { .zoom li { flex-basis: 100%; } }
.zoom button { display: block; width: 100%; padding: 0; cursor: zoom-in; }
.zoom img { width: 100%; }
.zoom p { padding-top: .5rem; }
.zoomed { display: grid; place-items: center; align-content: center; gap: 1rem; width: 100%; max-width: none; height: 100%; max-height: none; padding: 1.25rem; border: 0; background: none; color: var(--ink); cursor: zoom-out; }
.zoomed:not([open]) { display: none; }
.zoomed::backdrop { background: var(--ground); opacity: 0; transition: opacity .4s; }
.zoomed.shown::backdrop { opacity: 1; }
.zoomed img { box-shadow: none; will-change: translate, scale; }
.zoomed p { max-width: 60ch; opacity: 0; transition: opacity .25s; }
.zoomed.shown p { opacity: 1; transition-delay: .25s; }
</style>
<script>
document.querySelectorAll('.zoom').forEach(list => {
  const all = [...list.querySelectorAll('button')], box = document.createElement('dialog'), big = new Image(), said = document.createElement('p'), calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  let one = -1, busy = false;
  box.className = 'zoomed';
  box.append(big, said);
  list.after(box);
  for (const b of all) { const i = b.firstElementChild; b.closest('li').style.setProperty('--wide', i.getAttribute('width') / i.getAttribute('height')); }
  const put = n => {
    if (one >= 0) all[one].style.visibility = '';
    const i = all[one = n].firstElementChild, wide = i.getAttribute('width') / i.getAttribute('height');
    big.src = i.currentSrc || i.src;
    big.alt = i.alt;
    big.style.width = Math.min(innerWidth - 40, (innerHeight - 110) * wide) + 'px';
    big.style.aspectRatio = wide;
    said.textContent = all[n].parentElement.querySelector('p')?.textContent || '';
    all[n].style.visibility = 'hidden';
  };
  const fly = back => {
    const a = all[one].getBoundingClientRect(), b = big.getBoundingClientRect(), way = { duration: calm ? 1 : 560, fill: 'both', direction: back ? 'reverse' : 'normal' };
    const x = a.left + a.width / 2 - b.left - b.width / 2, y = a.top + a.height / 2 - b.top - b.height / 2;
    big.animate([{ translate: x + 'px 0' }, { translate: '0 0' }], { ...way, easing: 'cubic-bezier(.5, 0, .2, 1)' });
    big.animate([{ translate: '0 ' + y + 'px' }, { translate: '0 0' }], { ...way, easing: 'cubic-bezier(.12, .8, .2, 1)', composite: 'add' });
    return big.animate([{ scale: a.width / b.width }, { scale: 1 }], { ...way, easing: 'cubic-bezier(.4, 0, .1, 1)' }).finished.then(() => big.getAnimations().forEach(m => m.cancel()));
  };
  const shut = () => {
    if (busy || !box.open) return;
    busy = true;
    box.classList.remove('shown');
    fly(true).then(() => { box.close(); all[one].style.visibility = ''; all[one].focus({ preventScroll: true }); one = -1; busy = false; });
  };
  const turn = by => {
    if (busy || all.length < 2) return;
    put((one + by + all.length) % all.length);
    if (!calm) big.animate([{ opacity: 0, translate: by * 60 + 'px 0' }, { opacity: 1, translate: '0 0' }], { duration: 320, easing: 'cubic-bezier(.22, 1, .36, 1)' });
  };
  all.forEach((b, n) => b.addEventListener('click', () => { put(n); box.showModal(); box.offsetWidth; box.classList.add('shown'); busy = true; big.decode().catch(() => {}).then(() => fly(false)).then(() => { busy = false; }); }));
  box.addEventListener('click', shut);
  box.addEventListener('cancel', e => { e.preventDefault(); shut(); });
  box.addEventListener('keydown', e => { if (e.key === 'ArrowRight') turn(1); if (e.key === 'ArrowLeft') turn(-1); });
});
</script>" },
            new[] { "flap", "a split-flap board: departures, a programme, prices of the day", @"<table class=""flap"">
  <caption>[What the board shows]</caption>
  <tr><td>[10:05]</td><td>[Name]</td><td>[Pier 2]</td></tr>
  <tr><td>[11:20]</td><td>[Name]</td><td>[Pier 1]</td></tr>
</table>
<style>
.flap { display: grid; gap: .3em; width: fit-content; max-width: 100%; margin-inline: auto; padding: 1em 1.1em 1.2em; border-radius: var(--radius); background: #000; color: #fff; font-size: min(4rem, calc((100vw - 2 * var(--edge)) / var(--letters, 26) / .78)); line-height: 1; }
.flap caption { display: block; margin-bottom: .9rem; font-size: var(--t); text-align: left; }
.flap tbody { display: grid; gap: .22em; }
.flap tr { display: flex; gap: .7em; }
.flap td { display: flex; gap: .05em; padding: 0; }
.flap i { position: relative; width: .72em; height: 1.24em; font: var(--text); font-size: 1em; font-weight: 600; font-style: normal; line-height: 1.24; text-align: center; letter-spacing: 0; perspective: 5em; }
.flap i::before, .flap i::after, .flap b::before, .flap b::after { position: absolute; inset: 0; border-radius: .08em; background: #1d1d1f; font-weight: inherit; }
.flap i::before, .flap b::before { clip-path: inset(0 0 calc(50% + .5px)); }
.flap i::after, .flap b::after { clip-path: inset(calc(50% + .5px) 0 0); background: #242427; }
.flap i::before { content: attr(data-next); }
.flap i::after, .flap b::before { content: attr(data-now); }
.flap b { position: absolute; inset: 0; font-weight: inherit; perspective: 5em; }
.flap b::after { content: attr(data-next); rotate: x 90deg; }
.flap .read { position: absolute; width: 1px; height: 1px; overflow: clip; clip-path: inset(50%); }
</style>
<script>
const flap = (cell, text) => {
  const LETTERS = ' ABCDEFGHIJKLMNOPQRSTUVWXYZ\u00c5\u00c4\u00d60123456789:.,-', calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  let i = cell.children[0], read = cell.querySelector('.read');
  if (!read) { cell.textContent = ''; read = document.createElement('span'); read.className = 'read'; cell.append(read); }
  read.textContent = text;
  const letters = [...text.toUpperCase().padEnd(+cell.dataset.long || text.length)], plates = [...cell.querySelectorAll('i')];
  while (plates.length < letters.length) { i = document.createElement('i'); i.ariaHidden = 'true'; i.innerHTML = '<b></b>'; i.dataset.now = i.dataset.next = i.firstChild.dataset.now = i.firstChild.dataset.next = ' '; cell.append(i); plates.push(i); }
  plates.forEach(async (plate, n) => {
    const to = letters[n] ?? ' ', leaf = plate.firstChild, a = LETTERS.indexOf(plate.dataset.now), b = LETTERS.indexOf(to), way = [];
    if (plate.dataset.now === to) return;
    if (!calm && b >= 0) for (let k = Math.max(1, (b - a + LETTERS.length) % LETTERS.length - 7); (a + k) % LETTERS.length !== b; k++) way.push(LETTERS[(a + k) % LETTERS.length]);
    way.push(to);
    if (!calm) await new Promise(on => setTimeout(on, n * 45 + Math.random() * 60));
    for (const [k, letter] of way.entries()) {
      plate.dataset.next = leaf.dataset.next = letter;
      if (!calm) {
        const time = k === way.length - 1 ? 110 : 42;
        await leaf.animate([{ rotate: 'x 0deg' }, { rotate: 'x -90deg' }], { pseudoElement: '::before', duration: time, easing: 'ease-in', fill: 'forwards' }).finished;
        await leaf.animate([{ rotate: 'x 90deg' }, { rotate: 'x 0deg' }], { pseudoElement: '::after', duration: time, easing: 'ease-out', fill: 'forwards' }).finished;
      }
      plate.dataset.now = leaf.dataset.now = letter;
      leaf.getAnimations({ subtree: true }).forEach(m => m.cancel());
    }
  });
};
document.querySelectorAll('.flap').forEach(board => {
  const rows = [...board.rows].map(r => [...r.cells]), long = rows[0].map((c, k) => Math.max(...rows.map(r => r[k].textContent.trim().length)));
  board.style.setProperty('--letters', long.reduce((a, n) => a + n, 0) + long.length * 1.6 + 2);
  const texts = rows.map(r => r.map((c, k) => { const text = c.textContent.trim(); c.dataset.long = long[k]; flap(c, ' '); return text; }));
  new IntersectionObserver((list, me) => { if (!list[0].isIntersecting) return; me.disconnect(); rows.forEach((r, n) => setTimeout(() => r.forEach((c, k) => flap(c, texts[n][k])), n * 160)); }, { threshold: .5 }).observe(board);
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
.gallery figure > img { cursor: zoom-in; }
.large { width: 100vw; max-width: none; height: 100dvh; max-height: none; padding: 0; border: 0; background: none; overflow: hidden; cursor: zoom-out; outline: 0; }
.large[open] { display: grid; place-items: center; }
.large img { max-width: 94vw; max-height: 92dvh; border-radius: var(--radius); }
.large::backdrop { background: var(--ground); opacity: 0; transition: opacity .32s, display .32s allow-discrete, overlay .32s allow-discrete; }
.large.up::backdrop { opacity: .94; }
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
  const pictures = [...strip.querySelectorAll('figure > img')], large = document.createElement('dialog'), whole = new Image(), calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  let at = -1;
  large.className = 'large';
  large.append(whole);
  gallery.append(large);
  const travel = way => {
    const a = pictures[at].getBoundingClientRect(), b = whole.getBoundingClientRect(), k = Math.max(a.width / b.width, a.height / b.height);
    const x = a.left + a.width / 2 - b.left - b.width / 2, y = a.top + a.height / 2 - b.top - b.height / 2, cut = `inset(${(1 - a.height / b.height / k) * 50}% ${(1 - a.width / b.width / k) * 50}% round 1rem)`;
    const how = { duration: calm ? 1 : way ? 460 : 320, direction: way ? 'normal' : 'reverse', fill: 'both' };
    whole.animate([{ transform: `translateX(${x}px)` }, { transform: 'translateX(0)' }], { ...how, easing: 'cubic-bezier(.3, 0, .2, 1)' });
    whole.animate([{ transform: `translateY(${y}px)` }, { transform: 'translateY(0)' }], { ...how, easing: 'cubic-bezier(.1, .8, .3, 1)', composite: 'add' });
    return whole.animate([{ scale: k, clipPath: cut }, { scale: 1, clipPath: 'inset(0% 0% round 1rem)' }], { ...how, easing: 'cubic-bezier(.3, 0, .2, 1)' }).finished;
  };
  const show = async i => {
    at = i;
    whole.src = pictures[i].currentSrc || pictures[i].src;
    whole.alt = pictures[i].alt;
    await whole.decode().catch(() => {});
    if (large.open) return;
    large.showModal();
    large.classList.add('up');
    pictures[i].style.visibility = 'hidden';
    await travel(1);
    whole.getAnimations().forEach(a => a.cancel());
  };
  const leave = async () => {
    if (!large.open || !large.classList.contains('up')) return;
    large.classList.remove('up');
    pictures.forEach((p, i) => { p.style.visibility = i === at ? 'hidden' : ''; });
    await travel(0);
    large.close();
    pictures[at].style.visibility = '';
    whole.getAnimations().forEach(a => a.cancel());
  };
  pictures.forEach((p, i) => {
    p.tabIndex = 0;
    p.setAttribute('role', 'button');
    p.onclick = () => show(i);
    p.onkeydown = e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); show(i); } };
  });
  large.onclick = leave;
  large.addEventListener('cancel', e => { e.preventDefault(); leave(); });
  large.addEventListener('keydown', e => {
    const to = at + (e.key === 'ArrowRight') - (e.key === 'ArrowLeft');
    if (to === at || !pictures[to]) return;
    pictures[at].style.visibility = '';
    pictures[to].scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'instant' });
    show(to);
  });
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
  .top nav a { min-height: 3.5rem; border-bottom: 1px solid var(--line); font-size: var(--t); }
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
  const leave = () => { clearTimeout(timer); document.removeEventListener('visibilitychange', wait); box.classList.add('leaves'); setTimeout(() => box.remove(), 200); };
  const wait = () => { clearTimeout(timer); if (!document.hidden) timer = setTimeout(leave, action ? 7000 : 4000); };
  box.onpointerenter = () => clearTimeout(timer);
  box.onpointerleave = wait;
  document.addEventListener('visibilitychange', wait);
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
.field input, .field select, .field textarea { width: 100%; min-height: 2.75rem; padding: .55rem .8rem; border: 1px solid color-mix(in oklch, var(--ink) 45%, transparent); border-radius: var(--radius); background: var(--raised); font-size: max(var(--t), 16px); transition: border-color .15s, box-shadow .15s; }
.field textarea { min-height: 7rem; resize: vertical; }
.field :is(input, select, textarea):focus-visible { outline: 0; border-color: var(--accent); box-shadow: 0 0 0 3px color-mix(in oklch, var(--accent) 30%, transparent); }
.field .help { color: var(--soft); font-size: var(--s); }
.field.wrong :is(input, select, textarea) { border-color: color-mix(in oklch, #e02424 72%, var(--ink)); }
.field.wrong .help { color: color-mix(in oklch, #e02424 72%, var(--ink)); }
</style>
<script>
document.querySelectorAll('.form').forEach(form => {
  const done = form.querySelector('.done'), say = text => { if (done) done.textContent = text || ''; };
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
    const to = form.getAttribute('action'), button = form.querySelector('.button'), data = new FormData(form);
    if (to === null) return form.dispatchEvent(new CustomEvent('ready', { detail: Object.fromEntries(data) }));
    if (!to || to.includes('[')) return say(form.dataset.unset);
    if (to.startsWith('mailto:')) {
      const name = x => form.querySelector(`label[for=""${form.elements[x].id}""]`)?.textContent || x;
      location.href = `${to}?subject=${encodeURIComponent(document.title)}&body=${encodeURIComponent([...data].filter(x => x[1]).map(([k, v]) => `${name(k)}: ${v}`).join('\n'))}`;
      return say(form.dataset.done);
    }
    const word = button.textContent;
    button.disabled = true;
    button.style.minWidth = button.offsetWidth + 'px';
    if (form.dataset.wait) button.textContent = form.dataset.wait;
    fetch(to, { method: 'POST', body: data, headers: { Accept: 'application/json' } })
      .then(r => {
        if (!r.ok) throw r;
        for (const x of form.elements) if (x !== button) x.readOnly = true;
        button.style.minWidth = '';
        button.innerHTML = '<svg viewBox=""0 0 24 24"" aria-hidden=""true""><path pathLength=""1"" d=""m5 12.5 4.5 4.5L19 7""/></svg>';
        button.setAttribute('aria-label', form.dataset.done || '');
        say(form.dataset.done);
        form.classList.add('sent');
      })
      .catch(() => { button.textContent = word; say(form.dataset.failed); })
      .finally(() => { button.disabled = form.matches('.sent'); });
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
.tiles input { width: calc(var(--w) * 6.6); height: calc(var(--w) * 1.15); border: 0; outline: 0; background: none; color: transparent; caret-color: transparent; font-size: var(--t); }
.tiles span { position: absolute; top: 0; left: calc(var(--i) * var(--w) * 1.12); display: grid; place-items: center; width: var(--w); height: 100%; border-radius: var(--radius); background: var(--raised); box-shadow: 0 0 0 1px var(--line); font-size: var(--l); font-weight: 600; font-variant-numeric: tabular-nums; pointer-events: none; transition: box-shadow .15s; }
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
            new[] { "chart", "a chart from real figures: type line, bar, hbar or stacked, all of it in data-chart. show writes the values on the bars, mark stresses some of them, colours sets one for each series, goals: [{\"at\": 40, \"name\": \"Goal\"}] draws a line across, guess: 3 makes the last three points of a line a forecast. It stays a real chart in PowerPoint and Word. For ranges, notes in the picture and other forms use the chart tool and put its .svg in the page", @"<figure class=""chart"" data-chart='{""type"": ""bar"", ""labels"": [""Harbour"", ""Hill"", ""Market"", ""Station""], ""series"": [{""name"": ""Loss"", ""values"": [38, 35, 14, 12]}], ""unit"": "" %"", ""show"": true, ""mark"": [0, 1]}'></figure>
<style>
.chart { position: relative; font-variant-numeric: tabular-nums; }
.chart svg { display: block; width: 100%; height: auto; overflow: visible; }
.chart text { fill: var(--soft); }
.chart .grid { stroke: var(--line); }
.chart .foot { stroke: var(--soft); }
.chart .line { fill: none; stroke: var(--c); stroke-width: .16em; stroke-linejoin: round; stroke-linecap: round; }
.chart .last { fill: var(--c); font-weight: 600; }
.chart .value { fill: var(--ink); font-weight: 600; }
.chart .name { fill: var(--ink); }
.chart .bar { fill: var(--c); }
.chart .spot { fill: var(--c); stroke: var(--ground, #fff); stroke-width: 2; }
.chart .read { stroke: var(--soft); stroke-dasharray: 2 3; }
.chart .goal { stroke: var(--ink); stroke-dasharray: 5 4; }
.chart .value, .chart .name { paint-order: stroke; stroke: var(--ground, #fff); stroke-width: .28em; stroke-linejoin: round; }
.chart output { position: absolute; top: 0; left: 0; padding: .4em .65em; border-radius: .4em; background: var(--ink); color: var(--ground, #fff); font-size: .85em; line-height: 1.4; white-space: pre; pointer-events: none; opacity: 0; transition: opacity .12s; }
@media print { .chart output { display: none; } }
</style>
<script>
function chart(box, { type = 'line', labels, series, unit = '', show = false, mark = [], goals = [], guess = 0, colours = ['var(--accent)', 'var(--soft)', 'color-mix(in oklch, var(--accent) 45%, var(--ground, #fff))', 'var(--ink)'] }) {
  box.dataset.chart = JSON.stringify({ type, labels, series, unit, show, mark, goals, guess });
  const make = (name, attributes, text) => {
    const e = document.createElementNS('http://www.w3.org/2000/svg', name);
    for (const k in attributes) e.setAttribute(k, attributes[k]);
    if (text != null) e.textContent = text;
    return e;
  };
  const say = v => v.toLocaleString(document.documentElement.lang || undefined, { maximumFractionDigits: 2 }) + unit;
  const out = document.createElement('output'), pen = document.createElement('canvas').getContext('2d'), n = labels.length;
  const flat = type === 'hbar', stacked = type === 'stacked', bars = flat || stacked || type === 'bar', bare = show && bars && !stacked;
  const chosen = i => !mark.length || mark.includes(i) || mark.includes(labels[i]);
  const draw = () => {
    box.replaceChildren();
    const style = getComputedStyle(box), em = parseFloat(style.fontSize), W = Math.max(18 * em, box.clientWidth), given = box.clientHeight;
    pen.font = `${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
    const wide = t => pen.measureText(t).width * 1.04;
    const H = given > 9 * em ? given : Math.round(flat ? n * 2.5 * em * (series.length > 1 ? 1.4 : 1) + (bare ? 0 : 2 * em) : Math.min(26 * em, Math.max(14 * em, W * .46)));
    const sums = labels.map((l, i) => series.reduce((a, s) => a + s.values[i], 0)), all = [...(stacked ? sums : series.flatMap(s => s.values)), ...goals.map(g => g.at)];
    const top = Math.max(...all, ...(bars ? [0] : [])), bottom = Math.min(...all), low = bars || top === bottom || bottom < (top - bottom) * .6 ? Math.min(0, bottom) : bottom;
    const rough = (top - low || 1) / 4, power = 10 ** Math.floor(Math.log10(rough)), step = [1, 2, 2.5, 5, 10].find(m => m * power >= rough * .9999) * power;
    const from = Math.floor(low / step + 1e-9) * step, to = bare ? Math.max(top, from + 1e-9) : Math.max(from + step, Math.ceil(top / step - 1e-9) * step), key = bars && series.length > 1;
    const ticks = []; for (let v = from; v <= to + step / 2; v += step) ticks.push(v);
    const left = flat ? Math.min(W * .4, Math.max(...labels.map(wide)) + em) : bare ? 0 : Math.max(...ticks.map(v => wide(say(v)))) + .8 * em;
    const right = flat ? (bare ? Math.max(...all.map(v => wide(say(v)))) + .8 * em : 1.5 * em) : bars ? 0 : Math.min(W * .35, Math.max(...series.map(s => wide(s.name || say(s.values.at(-1))))) + 1.2 * em);
    const head = (key ? 2.2 * em : .6 * em) + (bare && !flat ? 1.3 * em : 0), foot = flat && bare ? 0 : 2 * em, w = W - left - right, h = H - head - foot;
    const at = v => (v - from) / (to - from), slot = (flat ? h : w) / (bars ? n : Math.max(1, n - 1));
    const x = i => flat ? left : left + slot * (bars ? i + .5 : i), y = v => head + h * (1 - at(v));
    const svg = make('svg', { viewBox: `0 0 ${W} ${H}`, role: 'img', 'aria-label': series.map(s => `${s.name || ''}: ${labels.map((l, i) => l + ' ' + say(s.values[i])).join(', ')}`).join('. ') });
    if (!bare) for (const v of ticks) flat
      ? svg.append(make('line', { class: 'grid', x1: left + w * at(v), x2: left + w * at(v), y1: head, y2: head + h }), make('text', { x: left + w * at(v), y: H - .4 * em, 'text-anchor': 'middle' }, say(v)))
      : svg.append(make('line', { class: 'grid', x1: left, x2: left + w, y1: y(v), y2: y(v) }), make('text', { x: left - .8 * em, y: y(v) + .35 * em, 'text-anchor': 'end' }, say(v)));
    const spot = i => { const c = x(i), t = wide(labels[i]); return bars || c >= t / 2 && c + t / 2 <= W ? ['middle', c - t / 2, c + t / 2] : c < t / 2 ? ['start', c, c + t] : ['end', c - t, c]; };
    let every = 1;
    while (!flat && every < n && labels.some((l, i) => i % every === 0 && i + every < n && spot(i)[2] + .8 * em > spot(i + every)[1])) every++;
    labels.forEach((l, i) => {
      if (flat) svg.append(make('text', { class: 'name', x: left - em * .8, y: head + slot * (i + .5) + .35 * em, 'text-anchor': 'end' }, l));
      else if (i % every === 0) svg.append(make('text', { x: x(i), y: H - .4 * em, 'text-anchor': spot(i)[0] }, l));
    });
    if (key) series.reduce((a, s, k) => {
      svg.append(make('rect', { x: a, y: .25 * em, width: .8 * em, height: .8 * em, style: `fill:${colours[k % colours.length]}` }), make('text', { class: 'name', x: a + 1.2 * em, y: em }, s.name));
      return a + 2.8 * em + wide(s.name);
    }, left);
    const lift = labels.map(() => 0), ends = series.map((s, k) => ({ k, y: y(s.values[n - 1]) })).sort((a, b) => a.y - b.y);
    for (let r = 0; r < 60 && !bars; r++) for (let i = 1; i < ends.length; i++) {
      const more = 1.25 * em - (ends[i].y - ends[i - 1].y);
      if (more > .01) { ends[i - 1].y -= more / 2; ends[i].y += more / 2; }
    }
    series.forEach((s, k) => {
      const g = make('g', { style: `--c:${colours[k % colours.length]}` }), each = stacked ? 1 : series.length, thick = Math.min(flat ? 2.4 * em : 7 * em, slot * (each > 1 ? .76 : .64)) / each;
      if (bars) s.values.forEach((v, i) => {
        const a = at(stacked ? lift[i] : Math.max(from, 0)), b = at(stacked ? lift[i] + v : v), side = (stacked ? -.5 : k - each / 2) * thick, near = Math.min(a, b), far = Math.abs(b - a), gap = each > 1 ? thick * .06 : 0;
        lift[i] += v;
        g.append(make('rect', { class: 'bar', ...(chosen(i) ? {} : { style: 'fill:color-mix(in oklch, var(--soft) 38%, var(--ground, #fff))' }), ...(flat ? { x: left + w * near, y: head + slot * (i + .5) + side, width: w * far, height: thick - gap } : { x: x(i) + side, y: head + h * (1 - near - far), width: thick - gap, height: h * far }) }));
        if (bare) g.append(flat ? make('text', { class: 'value', x: left + w * (near + far) + .4 * em, y: head + slot * (i + .5) + side + thick / 2 + .35 * em }, say(v)) : make('text', { class: 'value', x: x(i) + side + thick / 2, y: head + h * (1 - near - far) - .45 * em, 'text-anchor': 'middle' }, say(v)));
      });
      else g.append(...[s.values.slice(0, n - guess), guess ? s.values.slice(n - guess - 1) : []].map((part, half) => make('path', { class: 'line', ...(half ? { 'stroke-dasharray': `0 ${.45 * em}` } : {}), d: part.length > 1 ? 'M' + part.map((v, i) => `${x(half ? n - guess - 1 + i : i)} ${y(v)}`).join('L') : '' })), make('circle', { class: 'spot', cx: x(n - 1), cy: y(s.values[n - 1]), r: .32 * em }), make('text', { class: 'last', x: x(n - 1) + .75 * em, y: ends.find(e => e.k === k).y + .35 * em }, s.name || say(s.values[n - 1])));
      svg.append(g);
    });
    if (bars) svg.append(flat ? make('line', { class: 'foot', x1: left, x2: left, y1: head, y2: head + h }) : make('line', { class: 'foot', x1: left, x2: left + w, y1: y(Math.max(from, 0)), y2: y(Math.max(from, 0)) }));
    for (const goal of goals) {
      const tall = labels.map((l, i) => Math.max(...series.map(s => s.values[i]))), free = bars && !stacked ? tall.indexOf(Math.min(...tall)) : 0, p = at(goal.at);
      svg.append(flat ? make('line', { class: 'goal', x1: left + w * p, x2: left + w * p, y1: head, y2: head + h }) : make('line', { class: 'goal', x1: left, x2: left + w, y1: y(goal.at), y2: y(goal.at) }));
      if (goal.name) svg.append(flat ? make('text', { class: 'name', x: left + w * p + .4 * em, y: head + .8 * em }, goal.name) : make('text', { class: 'name', x: bars ? x(free) : left, y: y(goal.at) - .4 * em, 'text-anchor': bars ? 'middle' : 'start' }, goal.name));
    }
    if (goals.length) svg.append(...svg.querySelectorAll('.value'));
    const rule = make('line', { class: 'read', y1: head, y2: head + h, opacity: 0 });
    svg.append(rule);
    svg.onpointermove = e => {
      if (flat) return;
      const i = Math.max(0, Math.min(n - 1, Math.round((e.offsetX * W / svg.clientWidth - left) / slot - (bars ? .5 : 0)))), here = x(i) * svg.clientWidth / W;
      rule.setAttribute('x1', x(i));
      rule.setAttribute('x2', x(i));
      rule.setAttribute('opacity', bars ? 0 : 1);
      out.textContent = labels[i] + '\n' + series.map(s => (s.name ? s.name + '  ' : '') + say(s.values[i])).join('\n');
      out.style.opacity = 1;
      out.style.translate = `${here > svg.clientWidth / 2 ? here - out.offsetWidth - 12 : here + 12}px 0`;
    };
    svg.onpointerleave = () => { out.style.opacity = 0; rule.setAttribute('opacity', 0); };
    box.replaceChildren(svg, out);
  };
  let was = 0;
  new ResizeObserver(() => { if (Math.abs(box.clientWidth - was) > 1) { was = box.clientWidth; draw(); } }).observe(box);
  document.fonts.ready.then(draw);
}
document.querySelectorAll('.chart[data-chart]').forEach(box => {
  try { chart(box, JSON.parse(box.dataset.chart)); }
  catch (e) { box.textContent = 'data-chart can\u2019t be read: ' + e.message + '. An apostrophe inside it is written &#39;'; }
});
</script>" },
            new[] { "model", "an object people can turn with the mouse or a finger, from an .stl, .3mf or .step file (model_3d makes them). For where turning it answers something: what the back looks like, how the parts fit, how it opens. Not as decoration", @"<canvas class=""model"" data-model=""stand.3mf"" data-colour=""#c8462f"" role=""img"" tabindex=""0"" aria-label=""The stand. Drag to turn it""></canvas>
<style>
.model { display: block; width: 100%; aspect-ratio: 4 / 3; cursor: grab; touch-action: pan-y; }
.model:active { cursor: grabbing; }
.model:focus-visible { outline: 2px solid var(--accent); outline-offset: 4px; }
</style>
The file lies next to the page. When design checks the page it writes stand.3mf.js from it and links it in the page; nothing else is needed, no library either. data-colour is for parts without a colour of their own. data-view=""-32,18"" is the first view: degrees around, degrees from above. It turns slowly until somebody takes hold of it; data-turn=""0"" keeps it still. Buttons in the same section change it without a script: <button data-show-colour=""#17181a"">Black</button> and <button data-show-view=""90,10"">Side</button>, where 0 is the front, 90 a side and 180 the back; the chosen one gets aria-pressed. A script sets canvas.dataset.colour and canvas.dataset.view. A double-click or two fingers bring it closer; the mouse wheel goes on scrolling the page. On a page about this one object it belongs in the first screen: give the file to design as picture, then it is built in there. It has no ground of its own, so give the element around it one or let it stand on the page." },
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
html, body { background: #000; }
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
.slide .notes { display: none; }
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
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""TextBox""><Border x:Name=""Edge"" Background=""{TemplateBinding Background}"" BorderBrush=""{DynamicResource Line}"" BorderThickness=""1"" CornerRadius=""6""><ScrollViewer x:Name=""PART_ContentHost""/></Border>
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

C#, called once before the window is shown. As it stands it is black, white and plain greys. Give Accent and OnAccent one strong colour from the subject, the same in light and dark:
static class Look
{
    [DllImport(""dwmapi.dll"")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    public static bool Dark { get { return Equals(Registry.GetValue(@""HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"", ""AppsUseLightTheme"", 1), 0); } }
    public static void Apply(Window w)
    {
        string[] names = { ""Ground"", ""Raised"", ""Ink"", ""Soft"", ""Line"", ""Chosen"", ""Accent"", ""OnAccent"" };
        string[] light = { ""#FFFFFF"", ""#F1F1F1"", ""#000000"", ""#595959"", ""#D2D2D2"", ""#E2E2E2"", ""#000000"", ""#FFFFFF"" };
        string[] dark = { ""#141414"", ""#232323"", ""#FFFFFF"", ""#ADADAD"", ""#3D3D3D"", ""#363636"", ""#FFFFFF"", ""#000000"" };
        for (int i = 0; i < names.Length; i++) w.Resources[names[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString((Dark ? dark : light)[i]));
        w.SourceInitialized += delegate { int on = Dark ? 1 : 0; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref on, 4); };
    }
}
In the program's manifest (or by SetProcessDpiAwarenessContext(new IntPtr(-4)) before the first window) say that it is per-monitor DPI aware, or Windows blurs it. If it gets something from the web, set ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; before the first request, or https fails." },
            new[] { "winforms", "a program with Windows Forms: light and dark, buttons, fields", @"C#. Call Look.Start() first in Main, then Look.Apply(form) before showing it. If it gets something from the web, set ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; before the first request, or https fails. As it stands it is black, white and plain greys. Give Accent and OnAccent one strong colour from the subject, the same in light and dark:
static class Look
{
    [DllImport(""dwmapi.dll"")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    [DllImport(""uxtheme.dll"", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string list);
    [DllImport(""user32.dll"")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    public static bool Dark = Equals(Registry.GetValue(@""HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"", ""AppsUseLightTheme"", 1), 0);
    public static Color Ground = Dark ? Hex(""#141414"") : Color.White, Raised = Dark ? Hex(""#232323"") : Hex(""#F1F1F1""), Ink = Dark ? Color.White : Color.Black, Soft = Dark ? Hex(""#ADADAD"") : Hex(""#595959""),
        Line = Dark ? Hex(""#3D3D3D"") : Hex(""#D2D2D2""), Accent = Dark ? Color.White : Color.Black, OnAccent = Dark ? Color.Black : Color.White;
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
            new[] { "tkinter", "a Python program with tkinter: light and dark, buttons, fields", @"import ctypes, tkinter as tk, winreg
from tkinter import ttk

def dark():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r""Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"") as k:
            return winreg.QueryValueEx(k, ""AppsUseLightTheme"")[0] == 0
    except OSError:
        return False

DARK = dark()
C = dict(ground=""#141414"", raised=""#232323"", ink=""#FFFFFF"", soft=""#ADADAD"", line=""#3D3D3D"", chosen=""#363636"", accent=""#FFFFFF"", press=""#D9D9D9"", on=""#000000"") if DARK else \
    dict(ground=""#FFFFFF"", raised=""#F1F1F1"", ink=""#000000"", soft=""#595959"", line=""#D2D2D2"", chosen=""#E2E2E2"", accent=""#000000"", press=""#333333"", on=""#FFFFFF"")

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

        const string Sheets = "paper is the whole file: put the typefaces and colours into its first lines (:root and @page). The other parts go into its body in place of what stands there, their style after its own. Change order, sizes, words and measures so that the document fits its sender, and take out what isn't needed. [ ] marks what comes from the user.";
        const string Contract = "Ready blocks. They read variables that stand at the top of base: set --ground, --ink, --accent, --on-accent, --text and --head there to the colours and typefaces of this design, the rest follows from them. Keep how the blocks behave; change sizes, shapes, words and order so the design stays its own.";

        static readonly string[] Sections = { "prices", "words", "steps", "split", "wide", "catalogue", "hours", "contact", "booking" };

        static readonly Dictionary<string, string> Also = new Dictionary<string, string> { { "answers", "accordion" }, { "faq", "accordion" }, { "questions", "accordion" }, { "form", "contact" }, { "report", "paper" }, { "document", "paper" }, { "proposal", "paper" }, { "minutes", "paper" }, { "manual", "paper" }, { "toc", "contents" }, { "contract", "clauses" }, { "agreement", "clauses" }, { "terms", "clauses" }, { "signatures", "clauses" }, { "resume", "cv" }, { "quote", "invoice" }, { "offer", "invoice" }, { "reservation", "booking" }, { "reservations", "booking" }, { "calendar", "booking" }, { "appointment", "booking" }, { "tickets", "booking" }, { "pricing", "prices" }, { "packages", "plans" }, { "comparison", "plans" }, { "team", "people" }, { "staff", "people" }, { "services", "topics" }, { "opening", "hours" }, { "text", "words" } };

        static readonly string[] Alone = { "base", "sheet", "slides", "wpf", "winforms", "tkinter", "paper", "letter", "invoice", "cv", "clauses", "contents", "blanks" };

        public static string About(string name)
        {
            string[] p = Array.Find(All, delegate(string[] x) { return x[0] == name; });
            return p == null || p[1].Length < 150 ? "" : char.ToUpperInvariant(p[1][0]) + p[1].Substring(1) + ".\n";
        }

        public static string List()
        {
            StringBuilder sb = new StringBuilder();
            foreach (string[] p in All) sb.Append("\n- ").Append(p[0]).Append(": ").Append(p[1]);
            return sb.ToString();
        }

        static readonly Regex Style = new Regex(@"<style>\n?(.*?)</style>\n?", RegexOptions.Singleline | RegexOptions.CultureInvariant), Script = new Regex(@"<script>\n?(.*?)</script>\n?", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        internal static string Chart() { return Array.Find(All, delegate(string[] x) { return x[0] == "chart"; })[2]; }

        public static bool Piece(string name, out string html, out string css, out string js)
        {
            html = css = js = "";
            string[] p = Array.Find(All, delegate(string[] x) { return x[0] == name; }) ?? Array.Find(Papers, delegate(string[] x) { return x[0] == name; });
            if (p == null) return false;
            foreach (Match m in Style.Matches(p[2] + "\n")) css += m.Groups[1].Value;
            foreach (Match m in Script.Matches(p[2] + "\n")) js += m.Groups[1].Value;
            html = Script.Replace(Style.Replace(p[2] + "\n", ""), "").Trim();
            return true;
        }

        public static bool Stands(string name) { return Array.IndexOf(Alone, name) >= 0; }

        const int Long = 1500;

        public static List<string> Names(string wanted, out List<string> unknown)
        {
            List<string> got = new List<string>();
            unknown = new List<string>();
            foreach (string raw in (wanted ?? "").Split(new[] { ',', ' ', ';', '\n', '+' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string name = raw.Trim().Trim('"', '\'').ToLowerInvariant();
                if (name.Length == 0 || name == "and") continue;
                string known;
                if (Also.TryGetValue(name, out known)) name = known;
                Predicate<string[]> same = delegate(string[] x) { return x[0] == name || x[0] == name + "s" || x[0] + "s" == name; };
                string[] p = Array.Find(All, same) ?? Array.Find(Papers, same);
                if (p == null) unknown.Add(name);
                else if (!got.Contains(p[0])) got.Add(p[0]);
            }
            return got;
        }

        public static string Get(string wanted, bool based, out List<string> got, out List<string> unknown)
        {
            got = Names(wanted, out unknown);
            StringBuilder sb = new StringBuilder();
            bool page = false, needs = false, lines = false, paper = false;
            foreach (string name in got)
            {
                string[] p = Array.Find(All, delegate(string[] x) { return x[0] == name; });
                if (p == null) { p = Array.Find(Papers, delegate(string[] x) { return x[0] == name; }); paper = true; }
                else if (p[2].StartsWith("<", StringComparison.Ordinal)) page = true;
                if (Array.IndexOf(Alone, name) < 0) needs = true;
                if (Array.IndexOf(Sections, name) >= 0) lines = true;
                string html, css, js;
                bool much = Piece(name, out html, out css, out js) && js.Length > Long && Array.IndexOf(Alone, name) < 0;
                sb.Append("\n\n=== ").Append(name).Append(" ===\n").Append(About(name)).Append(much ? html + "\nIts styles and script (" + (css.Length + js.Length) + " characters) don't need typing: write the page with this markup, then send design with parts \"" + name + "\" and path, and they are put into the file" + (name == "chart" ? " (a page with data-chart gets them by itself when it is checked or exported)" : "") + "." : p[2]);
            }
            if (lines && !got.Contains("page")) sb.Append("\n\n=== page (the sections stand on it) ===\n").Append(Array.Find(All, delegate(string[] x) { return x[0] == "page"; })[2]);
            if (needs && !based && !got.Contains("base")) sb.Append("\n\n=== base (the other blocks stand on it) ===\n").Append(All[0][2]);
            if (paper && !got.Contains("paper") && !based) sb.Append("\n\n=== paper (the file they stand in) ===\n").Append(Papers[0][2]);
            return got.Count == 0 ? "" : (paper ? Sheets : page ? Contract : "") + sb.ToString().TrimEnd();
        }
    }
}
