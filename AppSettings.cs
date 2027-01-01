using System;
using System.IO;

namespace TomodachiWindows
{
    /// <summary>Small preferences file so a second launch opens the save you used last.</summary>
    public static class AppSettings
    {
        static string Dir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TomodachiSaveEditor");

        static string FilePath => Path.Combine(Dir, "settings.ini");

        public static string LastSavePath
        {
            get
            {
                try
                {
                    if (!File.Exists(FilePath)) return null;
                    foreach (var line in File.ReadAllLines(FilePath))
                        if (line.StartsWith("last=", StringComparison.Ordinal))
                        {
                            var v = line.Substring(5).Trim();
                            return v.Length > 0 ? v : null;
                        }
                }
                catch { }
                return null;
            }
            set
            {
                try
                {
                    Directory.CreateDirectory(Dir);
                    File.WriteAllText(FilePath, "last=" + (value ?? "") + Environment.NewLine);
                }
                catch { }
            }
        }
    }
}
