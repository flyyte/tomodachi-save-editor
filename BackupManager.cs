using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TomodachiWindows
{
    public class BackupInfo
    {
        public string Path;
        public DateTime When;
        public long Size;
        public string Reason;

        public string WhenText => When.ToString("yyyy-MM-dd  HH:mm:ss");
        public string SizeText => (Size / 1024.0).ToString("0.#") + " KB";
        public string ReasonText => string.IsNullOrEmpty(Reason) ? "manual" : Reason;
    }

    /// <summary>
    /// Timestamped copies of a save file, kept outside the emulator folder so nothing
    /// the game or the emulator scans ever changes shape.
    /// </summary>
    public static class BackupManager
    {
        public static string Root =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         "TomodachiSaveEditor", "backups");

        public static string FolderFor(string savePath)
        {
            string key;
            using (var sha = SHA1.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(savePath).ToLowerInvariant()));
                key = BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
            }
            string name = Path.GetFileNameWithoutExtension(savePath);
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return Path.Combine(Root, name + "-" + key);
        }

        /// <summary>Copy the save aside. Returns the backup path, or null if there was nothing to copy.</summary>
        public static string Create(string savePath, string reason)
        {
            if (string.IsNullOrEmpty(savePath) || !File.Exists(savePath)) return null;

            string dir = FolderFor(savePath);
            Directory.CreateDirectory(dir);

            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            string label = string.IsNullOrEmpty(reason) ? "manual" : reason;
            foreach (var c in Path.GetInvalidFileNameChars()) label = label.Replace(c, '_');

            string target = Path.Combine(dir, stamp + "_" + label + ".bak");
            int n = 1;
            while (File.Exists(target))
                target = Path.Combine(dir, stamp + "_" + label + "-" + (n++) + ".bak");

            File.Copy(savePath, target, false);
            return target;
        }

        public static List<BackupInfo> List(string savePath)
        {
            var result = new List<BackupInfo>();
            if (string.IsNullOrEmpty(savePath)) return result;
            string dir = FolderFor(savePath);
            if (!Directory.Exists(dir)) return result;

            foreach (var file in Directory.GetFiles(dir, "*.bak"))
            {
                var info = new FileInfo(file);
                string reason = "manual";
                string stem = Path.GetFileNameWithoutExtension(info.Name);
                int us = stem.IndexOf('_');
                if (us >= 0 && us + 1 < stem.Length)
                {
                    int us2 = stem.IndexOf('_', us + 1);
                    if (us2 >= 0 && us2 + 1 < stem.Length) reason = stem.Substring(us2 + 1);
                }
                result.Add(new BackupInfo
                {
                    Path = info.FullName,
                    When = info.LastWriteTime,
                    Size = info.Length,
                    Reason = reason
                });
            }
            return result.OrderByDescending(b => b.When).ToList();
        }

        /// <summary>Put a backup back over the save. The current save is copied aside first.</summary>
        public static void Restore(string backupPath, string savePath)
        {
            if (!File.Exists(backupPath)) throw new FileNotFoundException("That backup is gone.", backupPath);
            Create(savePath, "before-restore");
            File.Copy(backupPath, savePath, true);
        }

        public static void Delete(string backupPath)
        {
            if (File.Exists(backupPath)) File.Delete(backupPath);
        }
    }
}
