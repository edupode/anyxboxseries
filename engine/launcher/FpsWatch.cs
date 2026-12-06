// Julia's Launcher, by edupode. While a game runs: was the player actually playing it?
//
// KeepFps (Hardware.cs) reads the game's FPS from its log, 5 seconds a line. Lines from time the player was not looking at
// the game measured something else: the game alt-tabbed or minimised (Windows gives a window in the background less of the
// PC) or a laptop on battery (its card held back to save power). Those lines pulled the median of a game, and so the players'
// averages, under what the same PC plays at. This keeps, every 2.5 seconds, whether the game's window was in front and the
// PC on mains power; KeepFps leaves out the lines of the time it was not. Nothing else changes: the same lines, the same
// median, of the time the game was played.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        // (UTC time, the game's window in front and the PC on mains power) for the game running now.
        readonly List<KeyValuePair<DateTime, bool>> playSamples = new List<KeyValuePair<DateTime, bool>>();

        // A new game: forget the last one's samples.
        void ClearPlay()
        {
            lock (playSamples) playSamples.Clear();
        }

        // Samples `game` until it ends (each start of a session, restarts included).
        void WatchPlay(Process game)
        {
            new Thread(() => {
                // Nothing here may throw: an unhandled exception on this thread ends the launcher.
                try
                {
                    int id = game.Id;
                    while (true)
                    {
                        try { if (game.HasExited) return; } catch (Exception) { return; }
                        bool front = false, mains = true;
                        try { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); front = pid == (uint)id; } catch (Exception) { front = true; }
                        try { mains = SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline; } catch (Exception) { }
                        lock (playSamples) playSamples.Add(new KeyValuePair<DateTime, bool>(DateTime.UtcNow, front && mains));
                        Thread.Sleep(2500);
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true }.Start();
        }

        // Whether the log line stamped `at` (UTC, the end of its 5 seconds) was of time the game was played: no sample in
        // those 5 seconds saw it in the background or on battery. Always true when nothing was sampled, or when no sample saw
        // the game played at all (the window never seen in front, or a whole game on battery): its lines count as before.
        Func<DateTime, bool> PlayedAt()
        {
            KeyValuePair<DateTime, bool>[] s;
            lock (playSamples) s = playSamples.ToArray();
            bool everIn = false;
            foreach (var x in s) if (x.Value) { everIn = true; break; }
            if (s.Length == 0 || !everIn) return at => true;
            return at => {
                var from = at.AddSeconds(-5.5);
                foreach (var x in s)
                    if (x.Key >= from && x.Key <= at && !x.Value) return false;
                return true;
            };
        }
    }
}
