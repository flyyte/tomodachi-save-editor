using System;

namespace TomodachiWindows
{
    /// <summary>
    /// Problem names ship with placeholders like {Mii}. Nobody should see braces, so they
    /// are replaced: with the real resident when the problem carries that target, and with
    /// a plain word when it does not.
    /// </summary>
    public static class ProblemText
    {
        public static string Resolve(string name, SaveFile save, MiiInfo mii)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOf('{') < 0) return name;

            string s = name;
            if (save != null && mii != null)
            {
                s = ReplaceFirst(s, "{Mii}", NameOf(save, mii.Target1) ?? "someone");
                s = ReplaceFirst(s, "{Mii}", NameOf(save, mii.Target2) ?? "someone");
            }
            s = ReplaceAll(s, "{Mii}", "someone");
            s = ReplaceAll(s, "{Baby}", "the baby");
            s = ReplaceAll(s, "{Cathphrase}", "a catchphrase");
            s = ReplaceAll(s, "{You}", "you");
            s = ReplaceAll(s, "{foods}", "food");
            s = ReplaceAll(s, "{clothes}", "clothes");
            s = ReplaceAll(s, "{hats}", "a hat");
            return s.Replace("{", "").Replace("}", "");
        }

        static string NameOf(SaveFile save, ushort slot)
        {
            if (slot == 0xFFFF || slot >= 100) return null;
            foreach (var m in save.Miis) if (m.Slot == slot) return m.Name;
            return null;
        }

        static string ReplaceFirst(string s, string token, string value)
        {
            int i = s.IndexOf(token, StringComparison.Ordinal);
            return i < 0 ? s : s.Substring(0, i) + value + s.Substring(i + token.Length);
        }

        static string ReplaceAll(string s, string token, string value)
        {
            while (s.IndexOf(token, StringComparison.Ordinal) >= 0)
                s = ReplaceFirst(s, token, value);
            return s;
        }
    }
}
