using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    sealed class PageIcon
    {
        public string Name, Path;
        public string[] Tags;
    }

    static class PageIcons
    {
        const RegexOptions O = RegexOptions.CultureInvariant;
        static readonly object gate = new object();
        static List<PageIcon> all;
        static readonly Regex Used = new Regex(@"(?:xlink:)?href\s*=\s*[""']#i-([A-Za-z0-9_-]+)[""']", O), There = new Regex(@"<symbol\b[^>]*\bid\s*=\s*[""']i-([A-Za-z0-9_-]+)[""']", O),
            Sprite = new Regex(@"<svg id=""icons""[^>]*>", O), Body = new Regex(@"<body\b[^>]*>", RegexOptions.IgnoreCase | O);
        public const string Look = ".i { flex: none; width: 1.3em; height: 1.3em; fill: none; stroke: currentColor; stroke-width: 1.8; stroke-linecap: round; stroke-linejoin: round; }";

        const string Plain = "clock:open hours opening time times when today duration auki aukiolo aukioloajat aika aikataulu kesto oppet tid nar offnungszeiten geoffnet zeit wann dauer horaires ouvert heure quand horario abierto hora cuando orari aperto;" +
            "map-pin:where address place location area find missa osoite paikka sijainti adress plats var wo ort adresse lieu direccion donde lugar indirizzo dove luogo;" +
            "phone:phone call telephone tel puhelin soita telefon ring anruf telephone appel telefono llamar;mail:email mail sahkoposti epost mejl correo courriel;" +
            "calendar:date day days season next dates booking bookings reservation reservations varaus varaukset bokning bestilling buchung reservierung reserva prenotazione paiva paivat paivamaara ajankohta kausi datum dag saison jour fecha dia data giorno;" +
            "coin-euro:price cost costs fee from membership rate hinta maksu jasenyys jasenmaksu pris avgift preis kosten prix tarif cout precio cuota prezzo costo;" +
            "parking:parking car pysakointi parkering parkplatz parkmoglichkeiten estacionamiento parcheggio;wheelchair:access accessible accessibility step-free entrance getting esteeton esteettomyys tillganglighet barrierefrei accessibilite accesible;" +
            "users:size group people players seats members capacity koko ryhma jasenet osallistujat pelaajat grupp gruppe groupe grupo gruppo;user:age ages for who contact ika ikaraja alter edad eta;" +
            "language:language languages kieli kielet sprak sprache langue idioma lingua;world:region locations countries;shield-check:safety security protection warranty guarantee takuu turvallisuus garanti garantie garantia;" +
            "refresh:cancel cancellation restart renew peruutus peruutusehdot;truck:delivery shipping toimitus leverans lieferung livraison envio consegna;bus:bus transport travel getting-there bussi matka;" +
            "server:server servers hosting;terminal-2:console terminal shell log logs;player-play:start run;player-stop:stop;database:backup backups storage disk;cpu:processor cpu hardware performance;credit-card:payment pay maksutavat betalning zahlung paiement pago;" +
            "book:lessons course language-course;headset:support help;settings:setup configuration;device-gamepad-2:game games player;wifi:network internet;clipboard-list:rules bring needed saannot mukaan;tools:service repair repairs huolto;info-circle:info about good-to-know;" +
            "home:home koti etusivu hem hjem start accueil inicio inizio;layout-dashboard:dashboard overview yleiskatsaus yhteenveto oversikt oversigt ubersicht overzicht apercu resumen panoramica przeglad;folder:files file documents tiedostot filer dateien bestanden fichiers archivos arquivos pliki;" +
            "message:messages chat viestit keskustelu meddelanden beskeder nachrichten berichten mensajes messaggi mensagens wiadomosci;inbox:inbox saapuneet inkorg posteingang;receipt:orders order tilaukset bestallningar bestillinger ordrer bestellungen commandes pedidos ordini zamowienia;" +
            "users-group:customers clients staff team asiakkaat henkilosto tiimi ihmiset kunder kunden klanten clientes clienti klienci personal personnel equipe;file-invoice:invoices invoice laskut fakturor fakturaer rechnungen facturen factures facturas fatture faktury;" +
            "package:products product inventory stock tuotteet varasto produkter lager produkte producten produits productos prodotti produtos produkty;chart-bar:reports statistics analytics insights raportit tilastot rapporter statistik berichte rapports informes report relatorios raporty;" +
            "list-check:tasks todo tehtavat uppgifter oppgaver opgaver aufgaben taken taches tareas attivita tarefas zadania;bell:notifications alerts ilmoitukset aviseringar varsler benachrichtigungen meldingen avvisi;search:search haku sok sog suche zoeken recherche buscar cerca pesquisa;" +
            "key:keys access-keys api avaimet;puzzle:plugins extensions addons mods lisaosat;notebook:notes muistiinpanot anteckningar notater notizen notities;photo:photos pictures gallery kuvat bilder fotos foto;history:history activity historia historik historikk verlauf historique;" +
            "adjustments-horizontal:settings preferences asetukset installningar innstillinger indstillinger einstellungen instellingen parametres reglages ajustes configuracion impostazioni configuracoes ustawienia;logout:logout log-out kirjaudu-ulos abmelden;archive:archive arkisto arkiv archiv";

        static List<PageIcon> All()
        {
            lock (gate)
            {
                if (all != null) return all;
                List<PageIcon> l = new List<PageIcon>();
                try
                {
                    using (Stream s = typeof(PageIcons).Assembly.GetManifestResourceStream("design.icons"))
                    using (StreamReader r = new StreamReader(new DeflateStream(s, CompressionMode.Decompress), Encoding.UTF8))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null)
                        {
                            string[] p = line.Split('|');
                            if (p.Length == 3) l.Add(new PageIcon { Name = p[0], Tags = p[1].Split(','), Path = p[2] });
                        }
                    }
                }
                catch (Exception) { }
                return all = l;
            }
        }

        static string Bare(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD)) if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
            return Regex.Replace(sb.ToString(), "[^a-z0-9]+", "-", O).Trim('-');
        }

        static string One(string w) { return w.Length > 4 && w.EndsWith("ies", StringComparison.Ordinal) ? w.Substring(0, w.Length - 3) + "y" : w.Length > 3 && w.EndsWith("s", StringComparison.Ordinal) && !w.EndsWith("ss", StringComparison.Ordinal) ? w.Substring(0, w.Length - 1) : w; }

        static int Fits(PageIcon s, string name, string[] words)
        {
            if (s.Name == name) return 1000;
            if (One(s.Name) == One(name)) return 900;
            string[] parts = s.Name.Split('-');
            int n = 0, hit = 0;
            foreach (string raw in words)
            {
                string w = One(raw);
                int at = Array.FindIndex(parts, delegate(string p) { return One(p) == w; }), tag = Array.FindIndex(s.Tags, delegate(string t) { return One(t.Trim()) == w; });
                if (at >= 0) { n += at == 0 ? 120 : 80; hit++; }
                else if (tag >= 0) { n += 60 - Math.Min(20, tag * 2); hit++; }
            }
            return hit == 0 ? 0 : n * (hit == words.Length ? 2 : 1) - parts.Length * 6;
        }

        public static List<PageIcon> Find(string wanted, int most)
        {
            string name = Bare(wanted);
            List<PageIcon> l = new List<PageIcon>();
            if (name.Length == 0) return l;
            if (name == "pin" || name == "location" || name == "marker" || name == "place") name = "map-pin";
            if (Regex.IsMatch(name, "^(?:tea|cup|tea-?cup|cup-of-tea|hot-?(?:drink|cup)s?|cup-hot|warm-drinks?|kahvi|tee|kaffe|kaffee|cafe)$", O)) name = "coffee";
            string[] words = Array.FindAll(name.Split('-'), delegate(string w) { return w.Length > 1 && w != "icon" && w != "the" && w != "of" && w != "and"; });
            if (words.Length == 0) words = new[] { name };
            List<KeyValuePair<int, PageIcon>> found = new List<KeyValuePair<int, PageIcon>>();
            PageIcon set = null;
            foreach (string w in new[] { name, words[0] })
                foreach (string row in Plain.Split(';'))
                    if (set == null && Array.IndexOf(row.Substring(row.IndexOf(':') + 1).Split(' '), w) >= 0) set = All().Find(delegate(PageIcon p) { return p.Name == row.Substring(0, row.IndexOf(':')); });
            foreach (PageIcon s in All()) { int n = Fits(s, name, words); if (n > 0) found.Add(new KeyValuePair<int, PageIcon>(n, s)); }
            found.Sort(delegate(KeyValuePair<int, PageIcon> a, KeyValuePair<int, PageIcon> b) { int c = b.Key.CompareTo(a.Key); return c != 0 ? c : a.Value.Name.Length != b.Value.Name.Length ? a.Value.Name.Length.CompareTo(b.Value.Name.Length) : string.CompareOrdinal(a.Value.Name, b.Value.Name); });
            if (set != null && (found.Count == 0 || found[0].Key < 900)) l.Add(set);
            foreach (KeyValuePair<int, PageIcon> f in found) if (l.Count < most && !l.Contains(f.Value)) l.Add(f.Value);
            return l;
        }

        public static string Draw(string wanted)
        {
            List<PageIcon> l = Find(wanted, 1);
            return l.Count == 0 ? "" : l[0].Path;
        }

        public static List<object> Menu(List<object> entries, string given)
        {
            string[] named = (given ?? "").Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<object> l = new List<object>();
            for (int i = 0; i < entries.Count; i++)
            {
                string word = Convert.ToString(entries[i], System.Globalization.CultureInfo.InvariantCulture), first = named.Length == entries.Count ? Draw(named[i]) : Fact(word);
                if (first.Length == 0 || l.Contains(first))
                {
                    PageIcon other = Find(named.Length == entries.Count ? named[i] : word, 8).Find(delegate(PageIcon p) { return !l.Contains(p.Path); });
                    first = other == null ? "" : other.Path;
                }
                if (first.Length == 0) return null;
                l.Add(first);
            }
            return l.Count > 1 ? l : null;
        }

        public static string Fact(string label)
        {
            foreach (string w in Bare(label).Split('-'))
                foreach (string row in Plain.Split(';'))
                    if (w.Length > 1 && Array.IndexOf(row.Substring(row.IndexOf(':') + 1).Split(' '), w) >= 0) return Draw(row.Substring(0, row.IndexOf(':')));
            return "";
        }

        static readonly Regex Money = new Regex(@"(?<sign>[\u20AC\u00A3$\u00A5\u20B9])\s?\d|\d\s?(?<sign>[\u20AC\u00A3$\u00A5\u20B9])|\b(?<sign>EUR|GBP|USD|JPY|INR)\b", O);
        static readonly Regex Coined = new Regex("^(?:coin|currency)(?:-|$)", O), Program = new Regex(@"<(script|style|svg)\b.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline | O);

        static PageIcon Coin(PageIcon p, string near)
        {
            if (p == null || !Coined.IsMatch(p.Name)) return p;
            Match m = Money.Match(near ?? "");
            string sign = m.Success ? m.Groups["sign"].Value : "", name = "tag";
            if (sign == "\u20AC" || sign == "EUR") name = "coin-euro";
            else if (sign == "\u00A3" || sign == "GBP") name = "coin-pound";
            else if (sign == "$" || sign == "USD") name = "coin";
            else if (sign == "\u00A5" || sign == "JPY") name = "coin-yen";
            else if (sign == "\u20B9" || sign == "INR") name = "coin-rupee";
            return All().Find(delegate(PageIcon x) { return x.Name == name; }) ?? p;
        }

        public static string Fact(string label, string value, string wanted)
        {
            string path = Draw(wanted);
            if (path.Length == 0) path = Fact(label);
            PageIcon p = path.Length == 0 ? null : Coin(All().Find(delegate(PageIcon x) { return x.Path == path; }), value);
            return p == null ? path : p.Path;
        }

        static string Symbol(string id, string path) { return "<symbol id=\"i-" + id + "\" viewBox=\"0 0 24 24\"><path d=\"" + path + "\"/></symbol>\n"; }

        public static string Fill(string html, List<string> more, List<string> added, List<string> unknown)
        {
            HashSet<string> have = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in There.Matches(html)) have.Add(m.Groups[1].Value);
            List<string> want = new List<string>();
            foreach (Match m in Used.Matches(html)) if (!have.Contains(m.Groups[1].Value) && !want.Contains(m.Groups[1].Value)) want.Add(m.Groups[1].Value);
            if (more != null) foreach (string m in more) { string id = Bare(m); if (id.Length > 0 && !have.Contains(id) && !want.Contains(id)) want.Add(id); }
            StringBuilder sb = new StringBuilder();
            foreach (string id in want)
            {
                List<PageIcon> l = Find(id, 1);
                if (l.Count == 0) { unknown.Add(id); continue; }
                if (Coined.IsMatch(l[0].Name) && html.Length > 0) l[0] = Coin(l[0], Program.Replace(html, " "));
                sb.Append(Symbol(id, l[0].Path));
                added.Add(l[0].Name == id ? id : id + " (" + l[0].Name + ")");
            }
            if (sb.Length == 0) return html;
            Match sprite = Sprite.Match(html);
            if (sprite.Success) return html.Insert(sprite.Index + sprite.Length, "\n" + sb.ToString().TrimEnd());
            string style = Regex.IsMatch(html, @"\.i\s*\{", O) ? "" : "<style>" + Look + "</style>\n", whole = "\n<svg id=\"icons\" width=\"0\" height=\"0\" style=\"position: absolute\" aria-hidden=\"true\">\n" + style + sb + "</svg>";
            Match body = Body.Match(html);
            return body.Success ? html.Insert(body.Index + body.Length, whole) : whole.TrimStart() + "\n" + html;
        }

        public static string Code(List<string> names, out List<string> unknown)
        {
            List<string> added = new List<string>();
            unknown = new List<string>();
            return Fill("", names, added, unknown);
        }

        public static string Near(string id)
        {
            string best = "";
            foreach (string w in Bare(id).Split('-')) foreach (PageIcon p in Find(w, 4)) if (best.Length < 60) best += (best.Length > 0 ? ", " : "") + p.Name;
            return best;
        }
    }
}
