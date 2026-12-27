using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MinGent
{
    static class CommandFacts
    {
        const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        static readonly Regex Assigns = new Regex(@"(?:^|[\n;{(])\s*\$(?:script:|global:|env:)?(\w+)\s*=\s*(?:""([^""\r\n]*)""|'([^'\r\n]*)')\s*(?=[;\r\n)}]|$)", Any);
        static readonly Regex Uses = new Regex(@"\$\{(\w+)\}|\$(\w+)(?![\w.:(\[])|\$\((?:\$)(\w+)\)|\$(\w+)(?=\.(?:zip|exe|msi|7z|tar|gz|ps1|bat|cmd|msix|whl|jar|vsix)\b)", Any);
        static readonly Regex Address = new Regex(@"\b(?:https?|ftp)://[^\s""'`<>|;,)\]}]+", Any);
        static readonly Regex FileUrl = new Regex(@"\.(exe|com|msi|msix|msixbundle|appx|appxbundle|msu|zip|7z|rar|tar|tgz|gz|xz|bz2|zst|cab|whl|nupkg|vsix|jar|ps1|psm1|bat|cmd|vbs|js|sh|py|dmg|pkg|deb|rpm|appimage|iso|img|vhdx?)$", Any);

        sealed class Link { public string Name = "", From = "", Kind = ""; }

        static string Fill(string command)
        {
            string c = command ?? "";
            Dictionary<string, string> vars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int round = 0; round < 3; round++)
            {
                foreach (Match m in Assigns.Matches(c))
                {
                    string v = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                    if (v.Length > 0 && v.Length < 400) vars[m.Groups[1].Value] = v;
                }
                if (vars.Count == 0) return c;
                string next = Uses.Replace(c, delegate(Match m)
                {
                    int at = m.Index + m.Length;
                    while (at < c.Length && c[at] == ' ') at++;
                    if (at < c.Length && c[at] == '=' && (at + 1 >= c.Length || c[at + 1] != '=')) return m.Value;
                    string v, name = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value;
                    return vars.TryGetValue(name, out v) ? v : m.Value;
                });
                if (next == c || next.Length > 60000) break;
                c = next;
            }
            return c;
        }

        static string Clean(string s) { return Regex.Replace(Regex.Replace(s ?? "", @"\$\{?[\w:]+\}?(\([^)]*\))?|\$\([^)]*\)|%\w+%", "\u2026"), @"[\x00-\x1F\u200B-\u200F\u202A-\u202E\u2066-\u2069]", ""); }

        static string Tidy(string s, int most)
        {
            s = Clean(s).Trim().Trim('"', '\'');
            return s.Length <= most ? s : s.Substring(0, most * 2 / 3) + "\u2026" + s.Substring(s.Length - most / 4);
        }

        static string Leaf(string path)
        {
            string p = (path ?? "").Trim().Trim('"', '\'').TrimEnd('\\', '/');
            int slash = Math.Max(p.LastIndexOf('\\'), p.LastIndexOf('/'));
            return Tidy(slash >= 0 ? p.Substring(slash + 1) : p, 60);
        }

        static string Where(string path)
        {
            string p = Regex.Replace((path ?? "").Trim().Trim('"', '\''), @"^\$\{?env:(\w+)\}?", "%$1%", Any).TrimEnd('\\', '/');
            if (p.Length == 0) return "";
            if (p == "." || p == "./") return "this folder";
            return p.Length <= 60 ? p.Replace("$", "") : Tidy(p, 60);
        }

        static string KindOf(string name)
        {
            Match m = FileUrl.Match(name);
            switch (m.Success ? m.Groups[1].Value.ToLowerInvariant() : "")
            {
                case "exe": case "com": case "appimage": return "program";
                case "msi": case "msix": case "msixbundle": case "appx": case "appxbundle": case "msu": case "pkg": case "deb": case "rpm": return "installer";
                case "zip": case "7z": case "rar": case "tar": case "tgz": case "gz": case "xz": case "bz2": case "zst": case "cab": return "archive";
                case "whl": case "nupkg": case "vsix": case "jar": return "package";
                case "ps1": case "psm1": case "bat": case "cmd": case "vbs": case "js": case "sh": case "py": return "script";
                case "dmg": case "iso": case "img": case "vhd": case "vhdx": return "disk image";
            }
            return "";
        }

        static Link LinkOf(string url)
        {
            Link l = new Link();
            Match m = Regex.Match(url, @"^\w+://([^/?#]*)([^?#]*)", Any);
            string host = m.Groups[1].Value, path = m.Groups[2].Value;
            int user = host.LastIndexOf('@');
            if (user >= 0) host = host.Substring(user + 1);
            host = Regex.Replace(host, @"^www\.|:(80|443)$", "", Any).ToLowerInvariant();
            string[] parts = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            string name = parts.Length > 0 ? parts[parts.Length - 1] : "";
            try { name = Uri.UnescapeDataString(name); } catch (Exception) { }
            if (name == "download" && parts.Length > 1 && FileUrl.IsMatch(parts[parts.Length - 2])) name = parts[parts.Length - 2];
            l.Name = Tidy(name, 60);
            l.Kind = KindOf(l.Name);
            l.From = Tidy(host, 60);
            if (parts.Length > 1 && (host == "github.com" || host == "gitlab.com" || host == "huggingface.co" || host == "codeberg.org" || host == "bitbucket.org"))
                l.From += "/" + Tidy(parts[0], 40) + "/" + Tidy(parts[1], 40);
            else if (parts.Length > 2 && host == "api.github.com" && parts[0] == "repos") l.From = "github.com/" + Tidy(parts[1], 40) + "/" + Tidy(parts[2], 40);
            else if (parts.Length > 1 && (host == "raw.githubusercontent.com" || host == "codeload.github.com")) l.From = "github.com/" + Tidy(parts[0], 40) + "/" + Tidy(parts[1], 40);
            else if (parts.Length > 0 && host == "gist.githubusercontent.com") l.From = "a gist of " + Tidy(parts[0], 40) + " on github.com";
            return l;
        }

        static readonly Regex Bare = new Regex(@"\b(irm|iwr|invoke-restmethod|invoke-webrequest|curl(?:\.exe)?|wget)\s+((?:-(?:uri|l|fssl|ssl|s|sl|usebasicparsing|useb)\s+)*)[""']?(?!https?:|ftp:|-|\$)((?:[\w-]+\.)+[a-z]{2,}(?:/[^\s""'`|;)]*)?)", Any);

        static List<Link> Links(string filled, bool all)
        {
            List<Link> files = new List<Link>(), rest = new List<Link>();
            filled = Bare.Replace(filled, "$1 $2https://$3");
            foreach (Match m in Address.Matches(filled))
            {
                Link l = LinkOf(m.Value.TrimEnd('.', ':'));
                List<Link> to = l.Kind.Length > 0 ? files : rest;
                if (!to.Exists(delegate(Link o) { return o.Name == l.Name && o.From == l.From; })) to.Add(l);
            }
            return files.Count > 0 && !all ? files : files.Count > 0 ? files : rest;
        }

        static string List(List<string> l, int most)
        {
            if (l.Count == 0) return "";
            if (l.Count == 1) return l[0];
            if (l.Count <= most) return string.Join(", ", l.GetRange(0, l.Count - 1).ToArray()) + " and " + l[l.Count - 1];
            return string.Join(", ", l.GetRange(0, most - 1).ToArray()) + " and " + (l.Count - most + 1) + " more";
        }

        static string Saved(string filled)
        {
            Match m = Regex.Match(filled, @"(?:-outfile|-destination|--output|(?<=\s)-o)[\s:=]+(""[^""]+""|'[^']+'|[^\s;|&)]+)|downloadfile(?:taskasync)?\s*\([^,\n]+,\s*(""[^""]+""|'[^']+'|[^\s;|&)]+)", Any);
            return m.Success ? Leaf(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value) : "";
        }

        static bool Runs(string filled, string file)
        {
            if (string.IsNullOrEmpty(file) || file.IndexOf('\u2026') >= 0) return false;
            string f = Regex.Escape(file);
            return Regex.IsMatch(filled, @"(?:^|[\n;|&{(])\s*(?:\$\w+\s*=\s*)?(?:start-process|saps|start|msiexec(?:\.exe)?|cmd(?:\.exe)?|powershell(?:\.exe)?|pwsh|python\d?|py|node|bash|sh|java|&|\.|call|iex|invoke-expression)\b?[^\n;]*" + f, Any) ||
                   Regex.IsMatch(filled, @"(?:^|[\n;|&{(])\s*[""']?[^\s""';|&]*[\\/]" + f + @"[""']?(?=\s|$)", Any);
        }

        static string Download(string filled, bool running)
        {
            List<Link> l = Links(filled, false);
            string saved = Saved(filled);
            if (l.Count == 0) return "downloads " + (saved.Length > 0 ? saved : "something") + " from an address that is only worked out while the command runs, so Mingent can't tell what it is";
            if (l.Count == 1)
            {
                Link a = l[0];
                string name = a.Kind.Length > 0 || saved.Length == 0 ? a.Name : saved, kind = KindOf(name);
                if (name.Length == 0) return "downloads a file from " + a.From;
                bool run = running || Runs(filled, name) || Runs(filled, saved);
                return "downloads the " + (kind.Length > 0 ? kind + " " : "file ") + name + " from " + a.From + (run ? " and runs it" : "");
            }
            List<string> froms = new List<string>(), names = new List<string>();
            foreach (Link a in l) { if (!froms.Contains(a.From)) froms.Add(a.From); names.Add(a.Name.Length > 0 ? a.Name : "a file"); }
            if (froms.Count == 1) return "downloads " + List(names, 4) + " from " + froms[0] + (running ? " and runs them" : "");
            for (int i = 0; i < l.Count; i++) names[i] += " from " + l[i].From;
            return "downloads " + List(names, 3) + (running ? ", and runs them" : "");
        }

        static readonly HashSet<string> NameFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "--id", "-id", "--with", "--from", "--package", "-p:npx", "--install-extension", "-name", "-packagefamilyname", "-featurename" };
        static readonly HashSet<string> SkipFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "-r", "--requirement", "-c", "--constraint", "-i", "--index-url", "--extra-index-url", "-t", "--target", "--prefix", "--platform", "-f", "--find-links", "--python-version", "--python",
            "--registry", "--workspace", "-w", "--version", "-v", "--source", "-s", "--scope", "-l", "--location", "--override", "--custom", "--params", "--package-parameters", "--install-arguments", "--features",
            "--git", "--path", "--branch", "--tag", "--root", "--framework", "--channel", "-n", "--name", "--tool-path", "--group", "--timeout", "--cache-dir", "--architecture", "-a", "--locale", "--header", "--log", "-o",
            "-repository", "-requiredversion", "-minimumversion", "-maximumversion", "-destinationpath", "-providername", "-credential"
        };
        static readonly HashSet<string> DockerFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "-p", "--publish", "-v", "--volume", "-e", "--env", "--env-file", "--name", "--network", "--net", "-w", "--workdir", "-u", "--user", "--entrypoint", "--mount", "--restart", "-h", "--hostname", "--platform", "-m", "--memory",
            "--cpus", "--gpus", "-l", "--label", "--add-host", "--device", "--shm-size", "--ulimit", "--log-driver", "--log-opt", "--pull", "--ip", "--dns", "--cap-add", "--cap-drop", "--security-opt", "--tmpfs", "-t", "--tag", "-f", "--file", "--build-arg", "--target"
        };

        static string Package(string t)
        {
            t = Regex.Replace(t, @"\[[^\]]*\]", "");
            Match m = Regex.Match(t, @"^(@?[^@=<>~!\s]+?)(@|==?|>=|~=|<=|<|>)\s*([\w.*+-]+)$");
            if (!m.Success) return Tidy(t, 60);
            string name = Tidy(m.Groups[1].Value, 50), op = m.Groups[2].Value, v = m.Groups[3].Value;
            if (v == "latest") return name;
            return name + " " + v + (op == ">=" || op == "~=" || op == ">" ? " or newer" : op.StartsWith("<") ? " or older" : "");
        }

        static readonly Dictionary<string, string> Called = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "docker", "Docker" }, { "podman", "Podman" }, { "docker-compose", "Docker" }, { "code", "VS Code" }, { "cursor", "Cursor" }, { "cinst", "Chocolatey" }, { "choco", "Chocolatey" }, { "scoop", "Scoop" }, { "dotnet", ".NET" }, { "go", "Go" },
            { "cargo", "Cargo" }, { "conda", "conda" }, { "rscript", "R" }, { "r", "R" }, { "julia", "Julia" }, { "gem", "RubyGems" }, { "bundle", "Bundler" }, { "composer", "Composer" }, { "gh", "the GitHub CLI" }, { "wsl", "WSL" }, { "vcpkg", "vcpkg" }
        };

        static List<List<string>> Steps(string filled)
        {
            List<List<string>> l = new List<List<string>>();
            StringBuilder cur = new StringBuilder();
            char q = '\0';
            foreach (char ch in filled + "\n")
            {
                if (q != '\0') { cur.Append(ch); if (ch == q || ch == '\n') q = '\0'; continue; }
                if (ch == '"' || ch == '\'') { q = ch; cur.Append(ch); continue; }
                if (ch != '\n' && ch != ';' && ch != '|' && ch != '&' && ch != '(' && ch != ')' && ch != '{' && ch != '}') { cur.Append(ch); continue; }
                List<string> w = new List<string>();
                foreach (Match m in Regex.Matches(Regex.Replace(cur.ToString(), @"^\s*\$[\w:]+\s*=(?!=)\s*", ""), @"""([^""]*)""|'([^']*)'|(\S+)"))
                    w.Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
                if (w.Count > 0) l.Add(w);
                cur.Length = 0;
            }
            return l;
        }

        static string ToolName(string token)
        {
            string n = Leaf(token).ToLowerInvariant();
            return Regex.Replace(n, @"\.(exe|cmd|bat|ps1|com)$", "");
        }

        static string After(List<string> w, params string[] flags)
        {
            for (int i = 0; i < w.Count; i++)
                foreach (string f in flags)
                {
                    if (i + 1 < w.Count && w[i].Equals(f, StringComparison.OrdinalIgnoreCase)) return w[i + 1];
                    if (w[i].Length > f.Length + 1 && w[i].StartsWith(f, StringComparison.OrdinalIgnoreCase) && (w[i][f.Length] == ':' || w[i][f.Length] == '=')) return w[i].Substring(f.Length + 1).Trim('"', '\'');
                }
            return null;
        }

        static bool Has(List<string> w, params string[] flags)
        {
            foreach (string x in w) foreach (string f in flags) if (x.Equals(f, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static string Installs(string filled, bool runs)
        {
            foreach (List<string> all in Steps(filled))
            {
                List<string> w = new List<string>(all);
                bool shell = false;
                while (w.Count > 1 && (Regex.IsMatch(ToolName(w[0]), @"^(cmd|powershell|pwsh)$") || shell && Regex.IsMatch(w[0], @"^(/[a-z]|-(noprofile|nop|noninteractive|c|command|nologo))$", Any))) { shell = true; w.RemoveAt(0); }
                if (shell && w.Count == 1 && w[0].IndexOf(' ') > 0) { string inner = Installs(w[0], runs); if (inner != null) return inner; continue; }
                string tool = ToolName(w[0]);
                StringBuilder rest = new StringBuilder();
                for (int i = 1; i < w.Count; i++) rest.Append(i > 1 ? " " : "").Append(w[i].IndexOf(' ') >= 0 ? "\"" + w[i] + "\"" : w[i]);
                if (CommandSafety.PackageInstall(tool, rest.ToString()) == null) continue;
                int at = 1;
                if (Regex.IsMatch(tool, @"^(python|pythonw|py)[\d.]*$"))
                {
                    int m = w.FindIndex(delegate(string x) { return x == "-m"; });
                    if (m < 0 || m + 1 >= w.Count) continue;
                    tool = w[m + 1].ToLowerInvariant();
                    at = m + 2;
                    if (tool == "ensurepip") return "installs pip, Python's package tool";
                }
                if (Regex.IsMatch(tool, @"^pip[\d.]*$")) tool = "pip";
                string said = Installs(tool, w, at, runs);
                if (said != null) return said;
            }
            return null;
        }

        static string Installs(string tool, List<string> w, int at, bool runs)
        {
            if (Regex.IsMatch(tool, @"^(install|update|save|enable|add)-(module|package|script|psresource|packageprovider|windowsfeature|windowsoptionalfeature|windowscapability|windowspackage|appxpackage|apppackage|appxprovisionedpackage|windowsdriver)$"))
            {
                string n = After(w, "-name", "-featurename", "-path", "-packagepath", "-online") ?? (w.Count > 1 && !w[1].StartsWith("-") ? w[1] : null);
                return n == null || n.StartsWith("-") ? null : (tool.StartsWith("update") ? "updates " : tool.StartsWith("save") ? "downloads " : tool.StartsWith("enable") ? "turns on " : "installs ") +
                    (tool.EndsWith("module") ? "the PowerShell module " : tool.IndexOf("windows", StringComparison.Ordinal) > 0 ? "the Windows feature " : tool.EndsWith("script") ? "the PowerShell script " : "") + Leaf(n);
            }
            if (tool == "msiexec")
            {
                string f = After(w, "/i", "/package", "/a", "/p", "/x", "/uninstall");
                if (f == null) return null;
                return (Has(w, "/x", "/uninstall") ? "uninstalls " : "runs the installer ") + Leaf(f);
            }
            bool docker = tool == "docker" || tool == "podman";
            HashSet<string> verbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "install", "i", "add", "in", "ci", "clean-install", "update", "up", "upgrade", "download", "wheel", "sync", "restore", "get", "fetch", "tool", "global", "require", "package", "extension", "bucket", "plugin", "run", "exec", "x", "dlx",
                "create", "pull", "compose", "build", "buildx", "pip", "mod", "tidy", "vendor", "env", "pub", "tap", "inject", "reinstall", "binstall", "workload", "new", "init", "self", "toolchain", "target", "component", "install-all", "upgrade-all", "import", "configure", "use"
            };
            List<string> said = new List<string>(), names = new List<string>();
            string listed = null, index = null;
            bool done = false, first = tool == "npx" || tool == "pnpx" || tool == "bunx" || tool == "uvx" || tool == "dnx" || docker;
            for (int i = at; i < w.Count; i++)
            {
                string x = w[i], low = x.ToLowerInvariant();
                if (x.Length == 0 || x == "`") continue;
                if (x[0] == '-' && x.Length > 1)
                {
                    int eq = x.IndexOf('=');
                    string flag = eq > 0 ? x.Substring(0, eq) : x, v = eq > 0 ? x.Substring(eq + 1) : null;
                    bool takes = docker ? DockerFlags.Contains(flag) && !(low == "-t" && said.Contains("run")) : SkipFlags.Contains(flag) && !(low == "-i" && tool != "pip") && !(low == "-r" && tool != "pip") && !(low == "-f" && tool != "pip");
                    bool names1 = !docker && (NameFlags.Contains(flag) || (tool == "npx" && low == "-p"));
                    if (names1 && tool == "uvx" && flag == "--from") { first = false; names.Clear(); done = true; }
                    if ((takes || names1) && v == null && i + 1 < w.Count) v = w[++i];
                    if (v == null) continue;
                    if (names1) names.Add(Package(v));
                    else if (flag == "-r" || flag == "--requirement" || (flag == "--file" || flag == "-f") && tool != "docker") listed = Leaf(v);
                    else if (flag == "-i" || flag == "--index-url" || flag == "--extra-index-url" || flag == "--registry" || flag == "--source" || flag == "-s") { Match h = Regex.Match(v, @"^\w+://([^/]+)", Any); if (h.Success) index = Tidy(h.Groups[1].Value, 60); }
                    else if ((flag == "--git") && Regex.IsMatch(v, @"^\w+://", Any)) names.Add(LinkOf(v).From);
                    continue;
                }
                if (done) continue;
                if (names.Count == 0 && verbs.Contains(low) && said.Count < 3 && !(said.Count > 0 && (said[said.Count - 1] == "install" || said[said.Count - 1] == "add") && low != "package")) { said.Add(low); continue; }
                if (x[0] == '/' && x.Length < 4) continue;
                if (x == "." || x == "./" || x == ".\\" || Regex.IsMatch(x, @"^\.\[")) { names.Add("the project in this folder"); continue; }
                Match git = Regex.Match(x, @"^(?:git\+)?(https?|ssh|git)://", Any);
                names.Add(git.Success ? LinkOf(Regex.Replace(x, @"^git\+", "", Any)).From : x.IndexOf('\\') >= 0 || Regex.IsMatch(x, @"\.(whl|tgz|nupkg|vsix|zip|msi|exe)$", Any) ? Leaf(x) : Package(x));
                if (first) done = true;
            }
            if (Regex.IsMatch(tool, @"^(rscript|r|julia|wsl|dism)$") && names.Count > 0) names.Clear();
            string v0 = said.Count > 0 ? said[said.Count - 1] : "", nice, with = " with " + (Called.TryGetValue(tool, out nice) ? nice : tool);
            if (index != null && index.IndexOf("pypi.org", StringComparison.Ordinal) < 0 && index.IndexOf("npmjs.org", StringComparison.Ordinal) < 0) with += " from " + index;
            bool up = (said.Exists(delegate(string s) { return s == "update" || s == "up" || s == "upgrade"; }) || tool == "pip" && Has(w, "--upgrade", "-U")) && !docker && tool != "docker-compose";
            if (docker && v0 == "build" || tool == "docker-compose" || said.Contains("compose")) return "builds or starts the containers this project describes" + with + ", and downloads what they need";
            if (tool == "pip" && names.Count == 1 && names[0] == "pip") return "updates pip, Python's package tool";
            if (Has(w, "-g", "--global") && (tool == "npm" || tool == "pnpm" || tool == "bun") || said.Contains("global")) with += ", for every project on this PC";
            string what = List(names, 4);
            if (what.Length == 0)
            {
                if (up && Has(w, "--all", "-all", "all", "-r", "--recurse", "*")) return "updates everything that was installed" + with;
                string file = listed ?? (tool == "npm" || tool == "pnpm" || tool == "yarn" || tool == "bun" ? "package.json" : tool == "composer" ? "composer.json" : tool == "go" ? "go.mod" : tool == "cargo" ? "Cargo.toml" : tool == "bundle" || tool == "bundler" ? "the Gemfile" : null);
                if (tool == "pip" && listed == null) return null;
                if (tool == "wsl") return "installs Linux for Windows (WSL)";
                if (Regex.IsMatch(tool, @"^(rscript|r|julia|dism|scoop|winget|choco|cpan|cpanm)$")) return null;
                return (up ? "updates" : v0 == "download" || v0 == "fetch" || v0 == "restore" ? "downloads" : "installs") + (file != null ? " the packages listed in " + file : " the packages this project needs") + with;
            }
            if (runs && v0 != "pull") return "downloads and runs " + what + with;
            return (up ? "updates " : v0 == "download" || v0 == "pull" || v0 == "fetch" ? "downloads " : v0 == "use" ? "switches to " : "installs ") + what + (tool == "code" || tool == "cursor" ? " in " + nice : with);
        }

        static string Registry(string filled)
        {
            Match key = Regex.Match(filled, @"[""']?(?:registry::)?\b((?:HKLM|HKCU|HKCR|HKU|HKCC|HKEY_[A-Z_]+):?\\(?:(?<=[""'][^""']*)[^""'\r\n]+|[^\s""';|&)]+))", Any);
            if (!key.Success) return null;
            string k = key.Groups[1].Value.Replace(":\\", "\\").TrimEnd('\\');
            k = Regex.Replace(Regex.Replace(k, @"^HKEY_LOCAL_MACHINE", "HKLM", Any), @"^HKEY_CURRENT_USER", "HKCU", Any);
            string[] p = k.Split('\\');
            string shown = p.Length > 4 ? p[0] + "\\\u2026\\" + p[p.Length - 2] + "\\" + p[p.Length - 1] : k;
            Match name = Regex.Match(filled, @"(?:^|\s)(?:/v|-name)[\s:]+(?:""([^""]+)""|'([^']+)'|(\S+))", Any), data = Regex.Match(filled, @"(?:^|\s)(?:/d|-value)[\s:]+(?:""([^""]*)""|'([^']*)'|(\S+))", Any);
            string n = name.Success ? Tidy(name.Groups[1].Value + name.Groups[2].Value + name.Groups[3].Value, 50) : null, v = data.Success ? Tidy(data.Groups[1].Value + data.Groups[2].Value + data.Groups[3].Value, 60) : null;
            bool gone = Regex.IsMatch(filled, @"\breg(\.exe)?\s+delete\b|\bremove-item(property)?\b", Any);
            if (n != null && Regex.IsMatch(k, @"\\CurrentVersion\\Run(Once)?$", Any)) return gone ? "stops " + n + " from starting with Windows" : "makes " + n + " start with Windows" + (string.IsNullOrEmpty(v) ? "" : " (" + v + ")");
            if (gone) return n != null ? "deletes the setting " + n + " from the Windows registry (" + shown + ")" : "deletes the key " + shown + " from the Windows registry";
            if (n != null && v != null) return "sets " + n + " to " + (v.Length == 0 ? "nothing" : v) + " in the Windows registry (" + shown + ")";
            return "changes " + (n ?? "the key " + shown) + " in the Windows registry" + (n != null ? " (" + shown + ")" : "");
        }

        static string Named(string filled, string flags)
        {
            Match m = Regex.Match(filled, @"(?:^|\s)(?:" + flags + @")[\s:]+(?:""([^""]+)""|'([^']+)'|([^\s;|&)]+))", Any);
            return m.Success ? Tidy(m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value, 60) : null;
        }

        static string Hidden(string filled)
        {
            Match m = Regex.Match(filled, @"(?:^|\s)[-/]e(?:c|nc|ncodedcommand)?\s+[""']?([A-Za-z0-9+/=]{20,})", Any);
            string b = m.Success ? m.Groups[1].Value : null;
            bool wide = m.Success;
            if (b == null) { m = Regex.Match(filled, @"frombase64string\s*\(\s*[""']([A-Za-z0-9+/=]{12,})[""']", Any); if (m.Success) b = m.Groups[1].Value; }
            if (b == null) return null;
            try
            {
                byte[] d = Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '='));
                if (!wide && d.Length > 3 && d[1] == 0 && d[3] == 0) wide = true;
                string s = Regex.Replace((wide ? Encoding.Unicode : Encoding.UTF8).GetString(d), @"\s+", " ").Trim();
                int odd = 0;
                foreach (char ch in s) if (ch < ' ' || ch == '\uFFFD') odd++;
                if (s.Length == 0 || odd > s.Length / 20) return null;
                return "runs code that was hidden in an encoded text. Decoded, it starts with: " + (s.Length > 160 ? s.Substring(0, 160).TrimEnd() + "\u2026" : s);
            }
            catch (Exception) { return null; }
        }

        static string First(string filled, string pattern, string say)
        {
            Match m = Regex.Match(filled, pattern, Any);
            if (!m.Success) return null;
            string v = "";
            for (int i = 1; i < m.Groups.Count && v.Length == 0; i++) v = m.Groups[i].Value;
            v = Where(v);
            return v.Length == 0 ? null : string.Format(say, v);
        }

        public static string Say(string why, string command)
        {
            if (string.IsNullOrEmpty(why)) return why;
            string said = null;
            try { said = Exact(why, Fill(command)); } catch (Exception) { }
            return string.IsNullOrEmpty(said) ? why : said.TrimEnd('.', ' ');
        }

        const string Word = @"(?:""([^""]+)""|'([^']+)'|([^\s;|&)]+))";

        static string Exact(string why, string c)
        {
            if (why.StartsWith("downloads a program", StringComparison.Ordinal) || why.StartsWith("downloads or decodes", StringComparison.Ordinal))
            {
                if (Regex.IsMatch(c, @"certutil(\.exe)?\b[^\n]*-(decode|encode)", Any) && !Address.IsMatch(c)) return First(c, @"-(?:decode|encode)\w*\s+" + Word, "turns {0} into another file with certutil, a way to hide what a file is");
                return Download(c, false);
            }
            if (why.StartsWith("runs hidden", StringComparison.Ordinal))
            {
                string open = Hidden(c);
                if (open != null) return open;
                if (!Regex.IsMatch(c, @"\b(irm|iwr|invoke-restmethod|invoke-webrequest|curl|wget|downloadstring)\b", Any) || !Regex.IsMatch(c, @"\b(iex|invoke-expression)\b", Any)) return null;
                why = "downloads and runs a script";
            }
            if (why.StartsWith("downloads and runs a script", StringComparison.Ordinal))
            {
                List<Link> l = Links(c, true);
                return l.Count == 0 ? null : "downloads " + (l[0].Kind == "script" ? "the script " + l[0].Name : "a script") + " from " + l[0].From + " and runs it right away, without keeping a copy you could look at";
            }
            if (why.StartsWith("downloads and runs a package", StringComparison.Ordinal)) return Installs(c, true);
            if (why.StartsWith("installs or updates", StringComparison.Ordinal) || why.StartsWith("installs software", StringComparison.Ordinal)) return Installs(c, false);
            if (why.StartsWith("uninstalls", StringComparison.Ordinal))
            {
                string p = First(c, @"\buninstall-(?:package|module)\s+(?:-name\s+)?" + Word, "uninstalls {0}") ?? First(c, @"\bmsiexec(?:\.exe)?\s+/x\s+" + Word, "uninstalls {0}") ?? First(c, @"\b(?:winget|choco)\s+uninstall\s+(?:--id\s+|--name\s+|-e\s+)*" + Word, "uninstalls {0}");
                return p;
            }
            if (why == "runs an installer")
            {
                Match m = Regex.Match(c, @"([^\s\\/""'=;|&()]+\.(?:exe|msi|msix|msixbundle|appx|appxbundle|msu))\b", Any);
                string f = null;
                foreach (Match x in Regex.Matches(c, @"([^\s\\/""'=;|&()]+(?: [^\s\\/""'=;|&()]+)*\.(?:exe|msi|msix|msixbundle|appx|appxbundle|msu))(?=[\s""';|&)]|$)", Any))
                    if (Regex.IsMatch(x.Value, @"setup|install|bootstrapper|redist|\.(msi|msix\w*|appx\w*|msu)$", Any)) f = x.Value;
                if (f == null && m.Success) f = m.Value;
                if (f == null) return null;
                return Address.IsMatch(c) ? Download(c, true) : "runs the installer " + Tidy(f, 60);
            }
            if (why.StartsWith("changes the Windows registry", StringComparison.Ordinal) || why.StartsWith("changes Windows policies", StringComparison.Ordinal)) return Registry(c);
            if (why.StartsWith("formats or repartitions", StringComparison.Ordinal))
                return First(c, @"\bformat(?:\.com)?\s+([a-z]:)", "erases everything on drive {0} (format)") ?? First(c, @"\bformat-volume\b[^\n;]*-driveletter\s+([a-z])\b", "erases everything on drive {0}: (format)") ??
                       First(c, @"\b(clear-disk|initialize-disk|remove-partition|diskpart)\b", "changes or erases partitions on a disk ({0})") ?? First(c, @"\b(bcdedit|bootrec|bcdboot|mountvol)\b", "changes how Windows starts or finds its drives ({0})");
            if (why.StartsWith("shuts down", StringComparison.Ordinal))
                return Regex.IsMatch(c, @"shutdown(\.exe)?\s[^\n;]*/a\b", Any) ? "stops a planned shutdown" : Regex.IsMatch(c, @"restart-computer|shutdown(\.exe)?\s[^\n;]*[/-]r\b", Any) ? "restarts the PC" :
                       Regex.IsMatch(c, @"\blogoff\b|shutdown(\.exe)?\s[^\n;]*[/-]l\b", Any) ? "signs you out of Windows, which closes everything that is open" : Regex.IsMatch(c, @"shutdown(\.exe)?\s[^\n;]*[/-]h\b", Any) ? "puts the PC into hibernation" : "shuts down the PC";
            if (why.StartsWith("changes user accounts", StringComparison.Ordinal))
                return First(c, @"\bnet(?:\.exe)?\s+user\s+" + Word + @"[^\n;]*/add", "adds the Windows user {0}") ?? First(c, @"\bnet(?:\.exe)?\s+user\s+" + Word + @"[^\n;]*/delete", "deletes the Windows user {0}") ?? First(c, @"\bnet(?:\.exe)?\s+localgroup\s+" + Word + @"[^\n;]*/add", "adds someone to the Windows group {0}") ??
                       First(c, @"\bnet(?:\.exe)?\s+share\s+" + Word, "shares the folder {0} on the network, or stops sharing it") ?? First(c, @"\bnew-localuser\b[^\n;]*?(?:-name\s+)" + Word, "adds the Windows user {0}") ?? First(c, @"\bremove-localuser\b[^\n;]*?(?:-name\s+)?" + Word, "deletes the Windows user {0}") ??
                       First(c, @"\bnet(?:\.exe)?\s+user\s+" + Word, "looks at or changes the Windows user {0}");
            if (why.StartsWith("changes file ownership", StringComparison.Ordinal))
                return First(c, @"\btakeown(?:\.exe)?\b[^\n;]*/f\s+" + Word, "makes you the owner of {0}") ?? First(c, @"\bi?cacls(?:\.exe)?\s+" + Word, "changes who may open or change {0}") ?? First(c, @"\bset-acl\b[^\n;]*?(?:-path\s+)?" + Word, "changes who may open or change {0}");
            if (why.StartsWith("creates or changes scheduled", StringComparison.Ordinal))
            {
                string n = Named(c, "/tn|-taskname");
                return n == null ? null : (Regex.IsMatch(c, @"/delete\b|unregister-", Any) ? "deletes" : Regex.IsMatch(c, @"/change\b", Any) ? "changes" : "creates") + " the scheduled task " + n;
            }
            if (why.StartsWith("creates or changes Windows services", StringComparison.Ordinal))
            {
                Match m = Regex.Match(c, @"\bsc(?:\.exe)?\s+(create|config|delete|failure)\s+" + Word, Any);
                if (m.Success) return (m.Groups[1].Value.ToLowerInvariant() == "create" ? "creates" : m.Groups[1].Value.ToLowerInvariant() == "delete" ? "deletes" : "changes") + " the Windows service " + Tidy(m.Groups[2].Value + m.Groups[3].Value + m.Groups[4].Value, 60);
                string n = Named(c, "-name") ?? "";
                return n.Length == 0 ? null : (Regex.IsMatch(c, @"\bnew-service\b", Any) ? "creates" : Regex.IsMatch(c, @"\bremove-service\b", Any) ? "deletes" : "changes") + " the Windows service " + n;
            }
            if (why.StartsWith("changes antivirus", StringComparison.Ordinal))
            {
                if (Regex.IsMatch(c, @"disable\w+\s+(\$true|1)\b", Any)) return "turns off protection in Windows Defender (" + Tidy(Regex.Match(c, @"disable\w+", Any).Value, 50) + ")";
                return First(c, @"-exclusion(?:path|process|extension)\s+" + Word, "tells Windows Defender to stop checking {0}") ?? First(c, @"\bset-netfirewallprofile\b[^\n;]*(-enabled\s+false)", "turns off the Windows firewall") ??
                       (Regex.IsMatch(c, @"advfirewall\s+set\s+\w+\s+state\s+off", Any) ? "turns off the Windows firewall" : null) ?? First(c, @"\badd\s+rule\b[^\n;]*?name=" + Word, "adds the firewall rule {0}") ?? First(c, @"\bdelete\s+rule\b[^\n;]*?name=" + Word, "deletes the firewall rule {0}") ??
                       First(c, @"\bnew-netfirewallrule\b[^\n;]*?-displayname\s+" + Word, "adds the firewall rule {0}") ?? First(c, @"\bremove-netfirewallrule\b[^\n;]*?-(?:display)?name\s+" + Word, "deletes the firewall rule {0}");
            }
            if (why.StartsWith("changes the PowerShell execution", StringComparison.Ordinal))
            {
                string p = Named(c, "set-executionpolicy(?:\\s+-executionpolicy)?"), s = Named(c, "-scope");
                return p == null || p.StartsWith("-") ? null : "changes which PowerShell scripts may run to " + p + (s == null ? " for the whole PC" : s.Equals("process", StringComparison.OrdinalIgnoreCase) ? " for this command only" : s.Equals("currentuser", StringComparison.OrdinalIgnoreCase) ? " for your Windows account" : " (" + s + ")");
            }
            if (why.StartsWith("creates a link", StringComparison.Ordinal))
            {
                Match m = Regex.Match(c, @"\bmklink\b(?:\s+/\w)*\s+" + Word + @"\s+" + Word, Any);
                string from = m.Success ? m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value : Named(c, "-path"), to = m.Success ? m.Groups[4].Value + m.Groups[5].Value + m.Groups[6].Value : Named(c, "-target|-value");
                return string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) ? null : "creates a link " + Where(from) + " that leads to " + Where(to) + ", so later steps could reach outside the work folder";
            }
            if (why.StartsWith("mirrors folders", StringComparison.Ordinal))
            {
                Match m = Regex.Match(c, @"\brobocopy(?:\.exe)?\s+" + Word + @"\s+" + Word, Any);
                return !m.Success ? null : "makes " + Where(m.Groups[4].Value + m.Groups[5].Value + m.Groups[6].Value) + " the same as " + Where(m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value) + ", which deletes everything else in it";
            }
            if (why.StartsWith("uses a Windows tool often", StringComparison.Ordinal)) return First(c, @"\b(mshta|rundll32|regsvr32|installutil|regasm|regsvcs|msxsl|cmstp|odbcconf)\b", "uses {0}, a Windows tool that is often abused to run hidden code");
            if (why.StartsWith("uploads files", StringComparison.Ordinal))
            {
                List<string> files = new List<string>();
                foreach (Match m in Regex.Matches(c, @"(?:-infile|--upload-file|(?-i:-T))[\s:=]+" + Word + @"|(?:--data-binary|-d|--data|-F|--form)[\s=]+[""']?(?:[\w-]+=)?@([^\s""';|&]+)", Any))
                { string f = Leaf(m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value + m.Groups[4].Value); if (f.Length > 0 && !files.Contains(f)) files.Add(f); }
                List<Link> l = Links(c, true);
                return files.Count == 0 && l.Count == 0 ? null : "uploads " + (files.Count > 0 ? List(files, 4) : "a file from your PC") + " to " + (l.Count > 0 ? l[0].From : "the internet");
            }
            if (why.StartsWith("copies files from your PC", StringComparison.Ordinal))
            {
                Match m = Regex.Match(c, @"(?<![\w.$-])(?:scp|pscp|rsync)(?:\.exe)?\s([^\n;|&]*)\s[""']?((?:[\w.-]+@)?[\w.-]+):", Any);
                if (!m.Success) return null;
                List<string> files = new List<string>();
                foreach (Match x in Regex.Matches(m.Groups[1].Value, @"""([^""]+)""|'([^']+)'|(\S+)")) { string f = x.Groups[1].Value + x.Groups[2].Value + x.Groups[3].Value; if (!f.StartsWith("-") && !Regex.IsMatch(f, @"^\d+$")) files.Add(Leaf(f)); }
                return "copies " + (files.Count > 0 ? List(files, 3) : "files") + " from your PC to " + Tidy(m.Groups[2].Value, 60);
            }
            if (why.StartsWith("puts a site", StringComparison.Ordinal)) return First(c, @"(?<![\w.$/\\-])(vercel|netlify|firebase|wrangler|gh-pages)\b", "puts this site or app online with {0}");
            if (why.StartsWith("rewrites or discards git", StringComparison.Ordinal))
            {
                Match push = Regex.Match(c, @"\bgit\s+push\b([^\n;|&]*)", Any);
                if (push.Success)
                {
                    List<string> to = new List<string>();
                    foreach (string x in push.Groups[1].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (x[0] != '-') to.Add(Tidy(x, 40));
                    return "replaces " + (to.Count > 1 ? "the branch " + to[1] + " on " + to[0] : "the branch online") + " with the version on this PC, and commits that are only online are lost (force push)";
                }
                return Regex.IsMatch(c, @"\bgit\s+clean\b", Any) ? "deletes the files in this project that git doesn't track (git clean)" : "throws away every change in this project that isn't committed" + (First(c, @"\bgit\s+reset\s+--hard\s+(?!HEAD(?:\s|$|[;|&]))" + Word, " and goes back to {0}") ?? "") + " (git reset --hard)";
            }
            if (why.StartsWith("publishes or deletes something", StringComparison.Ordinal))
                return First(c, @"\bgh\s+repo\s+delete\s+" + Word, "deletes the GitHub repository {0}") ?? First(c, @"\bgh\s+release\s+create\s+" + Word, "publishes the release {0} on GitHub") ?? First(c, @"\bgh\s+release\s+delete\s+" + Word, "deletes the release {0} on GitHub") ??
                       First(c, @"\bdocker\s+push\s+" + Word, "publishes the image {0}") ?? First(c, @"\b(npm|pnpm|yarn)\s+publish\b", "publishes this package on npm, where everyone can get it") ?? First(c, @"\b(twine)\s+upload\b", "publishes this package on PyPI, where everyone can get it") ??
                       First(c, @"\b(cargo)\s+publish\b", "publishes this package on crates.io, where everyone can get it") ?? First(c, @"\bnuget\s+push\s+" + Word, "publishes {0} on NuGet, where everyone can get it");
            if (why.StartsWith("touches credential", StringComparison.Ordinal) || why.StartsWith("reads stored", StringComparison.Ordinal))
            {
                Match m = Regex.Match(c, @"[^\s""';|&()=]*(?:[~\\/]\.(?:ssh|aws|azure|kube|gnupg|docker|cargo)[\\/][^\s""';|&()]*|\.(?:git-credentials|npmrc|pypirc|netrc)|\bid_(?:rsa|ed25519|ecdsa)(?:\.pub)?|\bpasswords?\.(?:txt|csv)|login data)", Any);
                return m.Success ? "opens " + Where(m.Value) + ", which can hold passwords or keys" : First(c, @"\b(cmdkey|vaultcmd)\b", "looks at or changes the passwords Windows has saved ({0})");
            }
            if (why.StartsWith("sets something to run", StringComparison.Ordinal))
            {
                string n = Named(c, "/v|-name");
                return n != null && !n.StartsWith("-") ? "makes " + n + " start with Windows" : First(c, @"startup\\([^\s""';|&)]+)", "makes {0} start with Windows") ?? (Regex.IsMatch(c, @"\$profile\b|profile\.ps1", Any) ? "changes what PowerShell runs each time it starts (your profile)" : null);
            }
            if (why.StartsWith("kills an essential", StringComparison.Ordinal)) return First(c, @"\b(explorer|lsass|csrss|winlogon|svchost|services|smss|wininit|msmpeng)\b", "ends {0}, which Windows needs to run");
            if (why.StartsWith("runs something with administrator", StringComparison.Ordinal))
                return First(c, @"\b(?:start-process|saps|start)\s+(?:-filepath\s+)?" + Word, "runs {0} with administrator rights") ?? First(c, @"(?:^|[\r\n;&|(]\s*)(?:g?sudo)(?:\.exe)?\s+" + Word, "runs {0} with administrator rights");
            if (why.StartsWith("throws away changes in the work folder", StringComparison.Ordinal))
            {
                if (Regex.IsMatch(c, @"\bgit\s+stash\s+clear\b", Any)) return "deletes all changes you put aside with git stash";
                if (Regex.IsMatch(c, @"\bgit\s+stash\s+drop\b", Any)) return "deletes changes you put aside with git stash";
                Match m = Regex.Match(c, @"\bgit\s+(?:checkout|restore)\b([^\n;|&]*)", Any);
                List<string> files = new List<string>();
                bool past = !m.Value.Contains(" -- ");
                foreach (Match x in Regex.Matches(m.Groups[1].Value, @"""([^""]+)""|'([^']+)'|(\S+)"))
                {
                    string f = x.Groups[1].Value + x.Groups[2].Value + x.Groups[3].Value;
                    if (f == "--") { past = true; files.Clear(); continue; }
                    if (f.StartsWith("-")) continue;
                    files.Add(f == "." || f == "*" ? "every file in this folder" : Leaf(f));
                }
                return files.Count == 0 || !past ? null : "throws away the changes in " + List(files, 4) + " that git hasn't saved";
            }
            if (why == "starts other programs") return First(c, @"Process\s*\.\s*Start\s*\(\s*(?:new\s+ProcessStartInfo\s*\(\s*)?@?""([^""]+)""", "starts {0}") ?? First(c, @"FileName\s*=\s*@?""([^""]+)""", "starts {0}");
            if (why == "deletes files or folders")
            {
                List<string> l = new List<string>();
                foreach (Match m in Regex.Matches(c, @"\b(?:File|Directory|FileSystem)\s*\.\s*Delete\w*\s*\(\s*(?:Path\s*\.\s*Combine\s*\([^)""]*)?@?""([^""]+)""", Any)) { string f = Leaf(m.Groups[1].Value.Replace("\\\\", "\\")); if (f.Length > 0 && !l.Contains(f)) l.Add(f); }
                return l.Count == 0 ? null : "deletes " + List(l, 4);
            }
            return null;
        }
    }
}
