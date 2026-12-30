using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;

namespace MinGent
{
    static class PageManners
    {
        const string Deep = @"
var roots = [document], every = document.getElementsByTagName('*');
for (var q = 0; q < every.length && q < 12000; q++) if (every[q].shadowRoot) roots.push(every[q].shadowRoot);
for (q = 1; q < roots.length && q < 60; q++) { var kids = roots[q].querySelectorAll('*'); for (var w = 0; w < kids.length && w < 3000; w++) if (kids[w].shadowRoot) roots.push(kids[w].shadowRoot); }
var seen = function (e) { var r = e.getBoundingClientRect(); if (r.width < 6 || r.height < 6) return false; var c = getComputedStyle(e); return c.visibility !== 'hidden' && c.display !== 'none' && +c.opacity > .05; };
var up = function (e) { return e.parentElement || (e.getRootNode && e.getRootNode().host) || null; };
var said = function (e) { return ((e.innerText || e.value || '') + '').replace(/\s+/g, ' ').trim(); };
var named = function (e) { return (e.getAttribute('aria-label') || e.getAttribute('title') || '').replace(/\s+/g, ' ').trim(); };
";

        public const string Decline = @"(async function () {
var sleep = function (ms) { return new Promise(function (r) { setTimeout(r, ms); }); };" + Deep + @"
var ids = '#onetrust-reject-all-handler,#CybotCookiebotDialogBodyButtonDecline,#CybotCookiebotDialogBodyLevelButtonLevelOptinDeclineAll,[data-testid=uc-deny-all-button],#uc-main-dialog #deny,#didomi-notice-disagree-button,.didomi-continue-without-agreeing,.cky-btn-reject,.cmplz-deny,[data-cookie-refuse],.iubenda-cs-reject-btn,.osano-cm-denyAll,#declineButton,.coi-banner__decline,#tarteaucitronAllDenied2,[data-cookiefirst-action=reject],.cc-deny,#truste-consent-required,.cookie-consent__decline,[data-cc=reject-all],[data-role=necessary]';
var no = /^(?:i )?(?:reject|decline|refuse|deny|disagree)(?: (?:all|optional|additional|non-essential|unnecessary|these|the|cookies?|and close|to all)){0,4}$|^(?:i )?do not (?:accept|agree|consent)|^(?:use |allow |accept |keep |only |continue with )*(?:strictly |only )?(?:necessary|essential|required)(?: cookies?)?(?: only)?$|^(?:continue|proceed) without (?:accepting|agreeing|consent|cookies)|^no,? thanks$|^(?:hylk\u00e4\u00e4|est\u00e4|kiell\u00e4|en hyv\u00e4ksy)(?: (?:kaikki|valinnaiset|ei-v\u00e4ltt\u00e4m\u00e4tt\u00f6m\u00e4t|ev\u00e4steet|muut))*$|^(?:salli |hyv\u00e4ksy |k\u00e4yt\u00e4 |jatka )?vain (?:v\u00e4ltt\u00e4m\u00e4tt|pakolli|tarpeelli)|^(?:avvisa|neka)(?: (?:alla|alla cookies|valfria|kakor))*$|^(?:till\u00e5t |acceptera |godk\u00e4nn )?(?:endast|bara) n\u00f6dv\u00e4ndig|^(?:avvis|afvis)(?: alle| valgfrie)?$|^(?:tillad |godta |bruk )?(?:kun|bare) n\u00f8dvendig|^(?:alle )?(?:optionalen )?(?:cookies )?ablehnen(?: und schlie\u00dfen)?$|^nur (?:notwendige|erforderliche|essenzielle|technisch)|^(?:weiter )?ohne (?:einwilligung|zustimmung)|^(?:tout refuser|refuser(?: tout)?|continuer sans accepter|uniquement (?:les cookies )?n\u00e9cessaires)|^(?:rechazar|continuar sin aceptar|solo (?:las )?necesarias)|^(?:rifiuta|continua senza accettare|solo (?:i )?necessari)|^(?:rejeitar|recusar|apenas (?:os )?necess\u00e1rios)|^(?:alles )?(?:afwijzen|weigeren)$|^alleen (?:noodzakelijk|functioneel)|^(?:odrzu\u0107|tylko niezb\u0119dne)|^(?:odm\u00edtnout|pouze nezbytn\u00e9)|^(?:keeldu|ainult vajalik)|^elutas|^respinge|^(?:t\u00fcm\u00fcn\u00fc )?reddet|^(?:\u043e\u0442\u043a\u043b\u043e\u043d\u0438\u0442\u044c|\u0442\u043e\u043b\u044c\u043a\u043e \u043d\u0435\u043e\u0431\u0445\u043e\u0434\u0438\u043c)|^\u0432\u0456\u0434\u0445\u0438\u043b\u0438\u0442\u0438|^(?:\u3059\u3079\u3066)?\u62d2\u5426|^(?:\u5168\u90e8)?\u62d2\u7edd|^\ubaa8\ub450 \uac70\ubd80/i;
var about = /cookie|ev\u00e4ste|kakor|informasjonskaps|samtykke|consent|datenschutz|gdpr|privacy|tietosuoja|privacidad|confidentialit|riservatezza|ciasteczk|\u30af\u30c3\u30ad\u30fc|\u0444\u0430\u0439\u043b/i;
var box = function (b) {
var last = null;
for (var e = b, n = 0; e && n < 24; e = up(e), n++) {
if (e === document.body || e === document.documentElement) break;
last = e;
var c = getComputedStyle(e);
if (e.tagName === 'DIALOG' || /dialog/.test(e.getAttribute('role') || '') || e.getAttribute('aria-modal') === 'true' || ((c.position === 'fixed' || c.position === 'sticky') && about.test(said(e)))) return e;
}
return last;
};
var b = null, i, k, list;
for (i = 0; i < roots.length && !b; i++) { list = roots[i].querySelectorAll(ids); for (k = 0; k < list.length && !b; k++) if (seen(list[k])) b = list[k]; }
for (i = 0; i < roots.length && !b; i++) {
list = roots[i].querySelectorAll('button,[role=button],a,input[type=button],input[type=submit]');
for (k = 0; k < list.length && k < 4000; k++) {
var t = said(list[k]);
if (t.length > 70 || !(no.test(t) || no.test(named(list[k]))) || !seen(list[k])) continue;
var d = box(list[k]);
if (!d || !about.test(said(d) + ' ' + (d.id || '') + ' ' + (typeof d.className === 'string' ? d.className : ''))) continue;
b = list[k];
break;
}
}
if (!b) return '';
var home = box(b), label = said(b) || named(b);
b.click();
for (i = 0; i < 30; i++) { await sleep(50); if (!home || !home.isConnected || !seen(home) || !seen(b)) return label || 'ok'; }
return '';
})()";

        public const string Unfold = @"(function () {" + Deep + @"
var words = /^(?:open |show |toggle |avaa |n\u00e4yt\u00e4 |\u00f6ffne |ouvrir |abrir |apri )?(?:the )?(?:site )?(?:search|hae|haku|etsi|hakukentt\u00e4|s\u00f6k|suchen?|suche \u00f6ffnen|rechercher?|recherche|buscar|b\u00fasqueda|cerca|ricerca|zoeken|zoek|s\u00f8g|s\u00f8k|szukaj|hledat|otsi|pesquisar|\u043f\u043e\u0438\u0441\u043a|\u043f\u043e\u0448\u0443\u043a|\u691c\u7d22|\u641c\u7d22)( .{0,24})?$/i;
var kind = /(?:^|[-_ ])search(?:[-_ ]?(?:toggle|open|opener|icon|btn|button|trigger|link))|(?:toggle|open|show)[-_ ]?search/i;
var best = null;
for (var i = 0; i < roots.length; i++) {
var list = roots[i].querySelectorAll('button,[role=button],a,summary,label');
for (var k = 0; k < list.length && k < 4000; k++) {
var e = list[k], t = named(e) || said(e);
if (t.length > 45 || e.disabled || e.getAttribute('aria-disabled') === 'true' || !seen(e)) continue;
var m = words.exec(t) || words.exec(said(e));
var n = (m ? m[1] ? 1 : 3 : 0) + (kind.test((e.id || '') + ' ' + (typeof e.className === 'string' ? e.className : '')) ? 1 : 0) + (m && e.closest('header,nav,[role=search],[role=banner]') ? 1 : 0);
if (n > 1 && (!best || n > best.n)) best = { n: n, e: e, t: t };
}
}
if (!best) return '';
best.e.click();
return best.t || 'Search';
})()";

        public const string Menu = @"(function () {" + Deep + @"
var words = /^(?:open |toggle |show |avaa |n\u00e4yt\u00e4 |\u00f6ffne |ouvrir |abrir |apri )?(?:the )?(?:main |site |global |mobile |primary )?(?:menu|navigation(?: menu)?|nav|valikko|p\u00e4\u00e4valikko|valikkovaihtoehdot|kategoriat|meny|huvudmeny|men\u00fc|hauptmen\u00fc|men\u00fa|\u043c\u0435\u043d\u044e|\u30e1\u30cb\u30e5\u30fc|\u83dc\u5355)$/i;
var kind = /hamburger|burger|menu-?(?:toggle|button|btn|trigger|icon|opener)|(?:toggle|open)-?(?:menu|nav)|nav-?(?:toggle|btn|button)|navbar-toggle/i;
for (var i = 0; i < roots.length; i++) {
var list = roots[i].querySelectorAll('button,[role=button],a,summary,label');
for (var k = 0; k < list.length && k < 1500; k++) {
var e = list[k], t = named(e) || said(e);
if (t.length > 40 || e.disabled || e.getAttribute('aria-expanded') === 'true' || !seen(e) || e.getBoundingClientRect().top > 240) continue;
if (!words.test(t) && !(t.length < 12 && kind.test((e.id || '') + ' ' + (typeof e.className === 'string' ? e.className : '')))) continue;
e.click();
return t || 'Menu';
}
}
return '';
})()";

        public static readonly Regex Cookies = new Regex(@"cookie|ev\u00e4ste|kakor|informasjonskaps|necessary|essential|reject|decline|v\u00e4ltt\u00e4m\u00e4tt|hylk\u00e4|kiell\u00e4|pakolli|n\u00f6dv\u00e4ndig|n\u00f8dvendig|avvis|ablehnen|notwendig|erforderlich|refuser|rechazar|rifiuta|rejeitar|weiger|afwijzen|odrzu", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static readonly Regex Searching = new Regex(@"search|\bhae\b|haku|etsi|s\u00f6k|such|recherch|buscar|b\u00fasqueda|cerca|ricerca|zoek|s\u00f8g|s\u00f8k|szuka|hled|otsi|pesquis|\u043f\u043e\u0438\u0441\u043a|\u043f\u043e\u0448\u0443\u043a|\u691c\u7d22|\u641c\u7d22", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
