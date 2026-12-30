using System;

namespace ARO.NetCore
{
    /// <summary>Titles for the songs of the car's player (docs/CAR_SCREEN.md). Pure.</summary>
    public static class SongNames
    {
        /// <summary>"03 - Ade_Ola - Sweet Road (Official Audio).mp3" is the song "Sweet Road" by "Ade Ola". The artist is empty when the name does not say it. The signs &lt; and &gt; are taken out, because the game's labels read them as commands.</summary>
        public static void Split(string file, out string title, out string artist)
        {
            artist = ""; string n = (file ?? "").Replace('\\', '/'); n = n.Substring(n.LastIndexOf('/') + 1); int dot = n.LastIndexOf('.'); if (dot > 0 && n.Length - dot <= 6) n = n.Substring(0, dot); n = n.Replace('_', ' ').Replace("<", "").Replace(">", "");
            foreach (var pair in new[] { "()", "[]" })
            {
                int from = 0; while (true)
                {
                    int a = n.IndexOf(pair[0], from), b = a < 0 ? -1 : n.IndexOf(pair[1], a); if (b < 0) break; string inside = n.Substring(a + 1, b - a - 1).ToLowerInvariant(); bool noise = false; foreach (var w in new[] { "official", "lyric", "audio", "video", "visualizer", "kbps", "mp3" }) if (inside.Contains(w)) noise = true;
                    if (noise) n = n.Remove(a, b - a + 1); else from = b + 1;
                }
            }
            n = Tidy(n); int k = 0; while (k < n.Length && k < 3 && char.IsDigit(n[k])) k++; if (k > 0 && k < n.Length && (n[k] == ' ' || n[k] == '.' || n[k] == '-')) { string rest = n.Substring(k).TrimStart(' ', '.', '-'); bool numbered = n[k] != ' ' || n.Length > k + 1 && n[k + 1] == '-' || n[0] == '0'; if (rest.Length > 0 && numbered) n = rest; }
            int dash = n.IndexOf(" - ", StringComparison.Ordinal); if (dash > 0 && dash + 3 < n.Length) { artist = Cut(Tidy(n.Substring(0, dash)), 40); n = Tidy(n.Substring(dash + 3)); } title = n.Length > 0 ? Cut(n, 60) : "Song";
        }
        static string Tidy(string s) { s = s.Trim(); while (s.Contains("  ")) s = s.Replace("  ", " "); return s; }
        static string Cut(string s, int most) => s.Length <= most ? s : s.Substring(0, most - 1).TrimEnd() + "\u2026";

        /// <summary>A file name of the game's own song list: letters, digits, "-", "_" and one ending, never a path.</summary>
        public static bool SafeFile(string f)
        {
            if (string.IsNullOrEmpty(f) || f.Length > 80) return false; int dots = 0; foreach (char c in f) { if (c == '.') dots++; else if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return false; } return dots == 1 && (f.EndsWith(".mp3", StringComparison.Ordinal) || f.EndsWith(".m4a", StringComparison.Ordinal));
        }

        /// <summary>"3:07".</summary>
        public static string Time(float seconds) { int s = float.IsNaN(seconds) || seconds < 0f ? 0 : (int)seconds; return s / 60 + ":" + (s % 60).ToString("00"); }
    }
}
