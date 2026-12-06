// Julia's Launcher: a short test of this PC's processor and memory (about 3 seconds, once per PC and again
// when its parts change), for the automatic settings to pick the preset and options that fit it.
//
// Why the processor and not the card: in the players' reports the game is held back by the CPU, not the card
// (an RTX 5070 Ti laptop's card waits ~0 ms a frame; on RTX x60 cards the 540p presets gave 10.2 FPS against
// 11.2 at 720p, 29/11/2026). The engine's frame is mostly preparing work and copying memory, so the test
// measures that: one core's integer work, all cores' integer work, and how fast memory copies.
// The score is against edupode's PC (Core Ultra 9 275HX, 32 GB DDR5): 100 there, the PC the presets were tuned on.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace VIctoryLauncher
{
    static class PcTest
    {
        // edupode's PC (Core Ultra 9 275HX, 24 threads, 32 GB DDR5-5600), measured with this same code three times
        // (29/11/2026): 550-572 single, 9782-10063 multi, 33.1-34.7 GB/s.
        public const double RefSingle = 560, RefMulti = 9900, RefCopy = 34;

        public class Result
        {
            public double Single, Multi, Copy;   // millions of steps a second; GB a second
            public int Score;                    // 100 = edupode's PC
            public string Save() { return string.Format(CultureInfo.InvariantCulture, "{0:0.###}|{1:0.###}|{2:0.###}|{3}", Single, Multi, Copy, Score); }
            public static Result Load(string s)
            {
                if (string.IsNullOrEmpty(s)) return null;
                var p = s.Split('|'); if (p.Length != 4) return null;
                var r = new Result(); int n;
                if (!double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r.Single)) return null;
                if (!double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out r.Multi)) return null;
                if (!double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out r.Copy)) return null;
                if (!int.TryParse(p[3], out n)) return null;
                r.Score = n; return r;
            }
        }

        // A step: a few dependent integer operations and a read from a table larger than the L1 cache, as the
        // engine's preparing work (hashing, looking up and patching what the game wrote) does.
        static long Work(uint[] table, long steps, uint seed)
        {
            uint x = seed | 1, acc = 0;
            int mask = table.Length - 1;
            for (long i = 0; i < steps; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                acc += table[(int)(x & mask)] ^ (x >> 7);
                table[(int)((x >> 11) & mask)] = acc;
            }
            return acc;
        }

        // Steps a second on `threads` threads, each with its own 1 MB table, for about `ms` milliseconds.
        static double Steps(int threads, int ms)
        {
            const long chunk = 2000000;
            long total = 0; var stop = DateTime.UtcNow.AddMilliseconds(ms);
            var sw = Stopwatch.StartNew();
            var list = new Thread[threads];
            for (int t = 0; t < threads; t++)
            {
                uint seed = (uint)(t * 2654435761u + 12345);
                list[t] = new Thread(() =>
                {
                    var table = new uint[1 << 18];
                    for (int i = 0; i < table.Length; i++) table[i] = (uint)i * 2246822519u;
                    Work(table, 200000, seed);   // warm
                    long mine = 0;
                    while (DateTime.UtcNow < stop) { Work(table, chunk, seed + (uint)mine); mine += chunk; }
                    Interlocked.Add(ref total, mine);
                }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
                list[t].Start();
            }
            foreach (var th in list) th.Join();
            return total / sw.Elapsed.TotalSeconds / 1e6;
        }

        // GB a second copied, 64 MB blocks on up to 4 threads (the engine's copy helpers), about `ms` milliseconds.
        static double CopyRate(int ms)
        {
            int threads = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2));
            const int size = 64 << 20;
            long bytes = 0; var stop = DateTime.UtcNow.AddMilliseconds(ms);
            var sw = Stopwatch.StartNew();
            var list = new Thread[threads];
            for (int t = 0; t < threads; t++)
            {
                list[t] = new Thread(() =>
                {
                    var a = new byte[size]; var b = new byte[size];
                    for (int i = 0; i < size; i += 4096) a[i] = 1;
                    Buffer.BlockCopy(a, 0, b, 0, size);   // warm (touches every page)
                    long mine = 0;
                    while (DateTime.UtcNow < stop) { Buffer.BlockCopy(a, 0, b, 0, size); Buffer.BlockCopy(b, 0, a, 0, size); mine += 2L * size; }
                    Interlocked.Add(ref bytes, mine);
                }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
                list[t].Start();
            }
            foreach (var th in list) th.Join();
            return bytes / sw.Elapsed.TotalSeconds / 1e9;
        }

        public static Result Run()
        {
            var r = new Result();
            r.Single = Steps(1, 800);
            r.Multi = Steps(Environment.ProcessorCount, 1000);
            r.Copy = CopyRate(800);
            // One core counts most (the game's own render thread waits on the preparing work), then all cores
            // (the copy and refresh helpers), then memory.
            double s = 0.45 * r.Single / RefSingle + 0.30 * r.Multi / RefMulti + 0.25 * r.Copy / RefCopy;
            r.Score = (int)Math.Round(100 * s);
            GC.Collect();
            return r;
        }
    }
}
