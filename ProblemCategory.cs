using System.Drawing;

namespace TomodachiWindows
{
    /// <summary>
    /// Colour for the little problem dot, following the game's own problem classes.
    /// Classified from the problem text, since the id ranges beyond the named list are
    /// not mapped yet; unknown problems fall back to grey.
    /// </summary>
    public static class ProblemCategory
    {
        public static readonly Color Normal = Color.FromArgb(161, 161, 170);   // grey
        public static readonly Color Game = Color.FromArgb(74, 222, 128);      // green
        public static readonly Color Friend = Color.FromArgb(251, 146, 60);    // orange
        public static readonly Color Love = Color.FromArgb(244, 114, 182);     // pink
        public static readonly Color Sad = Color.FromArgb(96, 165, 250);       // blue

        static readonly string[] LoveWords =
        {
            "feelings", "propose", "on a date", "a baby", "divorce", "broke up", "rejected",
            "couple", "special someone", "go out with", "happy times", "heart", "someone new"
        };
        static readonly string[] FriendWords = { "friends", "friend", "fight", "make up", "conflict", "introduce" };
        static readonly string[] SadWords = { "not good enough", "tougher than", "meant to be", "lonely", "homesick" };
        static readonly string[] GameWords = { "cathphrase", "say when i", "what should i say" };

        public static Color For(string problemName)
        {
            if (string.IsNullOrEmpty(problemName) || problemName == "None") return Normal;
            string n = problemName.ToLowerInvariant();
            foreach (var w in LoveWords) if (n.Contains(w)) return Love;
            foreach (var w in FriendWords) if (n.Contains(w)) return Friend;
            foreach (var w in SadWords) if (n.Contains(w)) return Sad;
            foreach (var w in GameWords) if (n.Contains(w)) return Game;
            return Normal;
        }
    }
}
