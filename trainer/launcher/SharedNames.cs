// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save names everyone shares: names/save-names.txt in the trainer's repository, read when the Everything window
// opens (the copy kept from the last time first, then the repository's in the background), and "Suggest a name": a
// line for that file from what a player found, ready to send as an issue.

using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace XboxGameTrainer
{
    static class SharedNames
    {
        public const string Url = "https://raw.githubusercontent.com/" + App.Repo + "/main/names/save-names.txt";
        const int MaxBytes = 1 << 20;
        static int fetched;

        static string CacheFile { get { return Path.Combine(App.Home, "save-names.txt"); } }

        /// The copy kept from the last download, if any.
        public static void LoadKept()
        {
            try { if (File.Exists(CacheFile)) SaveTree.AddShared(File.ReadAllText(CacheFile, Encoding.UTF8)); }
            catch (Exception) { }
        }

        /// The repository's file, once per run, in the background; `got` gets the text (read only as names, nothing
        /// in it runs) when it came, on the download's thread: hand it to the window's own thread.
        public static void Fetch(Action<string> got)
        {
            if (Interlocked.Exchange(ref fetched, 1) == 1) return;
            new Thread(() =>
            {
                try
                {
                    string text;
                    using (var w = new WebClient())
                    {
                        w.Headers[HttpRequestHeader.UserAgent] = "XboxGameTrainer/" + App.Version;
                        var b = w.DownloadData(Url);
                        if (b.Length > MaxBytes) return;
                        text = Encoding.UTF8.GetString(b);
                    }
                    try { Directory.CreateDirectory(App.Home); File.WriteAllText(CacheFile, text, Encoding.UTF8); } catch (Exception) { }
                    got(text);
                }
                catch (Exception) { }
            }) { IsBackground = true, Name = "shared names" }.Start();
        }

        /// The issue page for a suggestion, with its title and text filled in.
        public static string IssueUrl(string line, string details)
        {
            return "https://github.com/" + App.Repo + "/issues/new?labels=names&title=" + Uri.EscapeDataString("Save name: " + line)
                + "&body=" + Uri.EscapeDataString("Suggested line for names/save-names.txt:\n\n```\n" + line + "\n```\n\n" + details);
        }
    }
}
