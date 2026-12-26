using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace MinGent
{
    static class ChatWindows
    {
        sealed class One { public Form Window; public string Chat; public Action Rest; }

        static readonly List<One> all = new List<One>();
        static string now = "";

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        public static void Add(Form window, Action rest)
        {
            One o = new One { Window = window, Chat = now, Rest = rest };
            all.Add(o);
            window.FormClosed += delegate { all.Remove(o); };
        }

        public static void Follow(string chat)
        {
            now = chat ?? "";
            foreach (One o in all.ToArray())
            {
                bool mine = Same(o.Chat, now);
                if (!mine && o.Chat.StartsWith("~", StringComparison.Ordinal)) { o.Window.Close(); continue; }
                if (o.Window.Visible == mine) continue;
                if (!mine && o.Rest != null) o.Rest();
                o.Window.Visible = mine;
            }
        }

        public static void Rename(string from, string to)
        {
            foreach (One o in all) if (Same(o.Chat, from)) o.Chat = to;
            if (Same(now, from)) now = to;
        }

        public static void Close(string chat)
        {
            foreach (One o in all.ToArray()) if (chat == null || Same(o.Chat, chat)) o.Window.Close();
        }
    }
}
