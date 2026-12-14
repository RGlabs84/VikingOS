using System;
using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace BarrkUI
{
    // WHERE VIKINGOS SPENDS A FRAME (0.13.0, for the hitch when the inventory opens and closes; NOT a fix, a measurement).
    //
    // VikingOS patches nothing on InventoryGui.Show / Hide / Update, so any cost there is per-frame code of ours that wakes with
    // InventoryGui.IsVisible(). This times each per-frame entry point of the plugin (Plugin.Update, LateUpdate, OnGUI) in named
    // sections, adds them up per Unity frame, and keeps the worst frame since the last Reset with its breakdown. Off unless VikingOS's
    // debug logging (Diagnostics.Enabled, "Debug Logging") is on: then a frame of ours over SlowMs is written to the log as one Trace
    // line, and the client rig's phase I reads WorstMs / WorstBreakdown over twenty open-and-close cycles.
    //
    // OnGUI runs several times a frame (one Layout and one Repaint pass at least, plus input events): all of them land in the same
    // frame's sums, which is the cost the frame actually paid.
    //
    // BYTES (0.13.0, to name what makes the collector run): beside the time, each section is charged the growth of the managed heap
    // (GC.GetTotalMemory(false), no collection forced) since the last Mark or Lap, summed since Reset. A shared mark, so a detail
    // section (HallSurvey ... HallRefresh) is charged its own bytes and the section around it only the rest; a collection in between
    // shrinks the heap and is counted as 0, not as a negative. Unity's Mono collector has one generation in practice, so every
    // collection shows in GC.CollectionCount(0) and (2) alike: the bytes are the cause to look at.
    //
    // EXACT BYTES WHERE THE RUNTIME HAS THEM (0.13.0, D3.6): the game's mscorlib has GC.GetAllocatedBytesForCurrentThread (an icall the
    // .NET 4.8 reference VikingOS builds against does not show, so it is reached through a delegate). It counts this thread's own
    // allocations, byte for byte; the heap figure above moves in whole heap blocks and counts every thread. The counter is used only
    // after a self-test (a 256 KB array must move it by at least that); otherwise the heap figure stays. ByteSource says which.
    internal static class FrameProfiler
    {
        public enum Section
        {
            Update, StatusEffectNames, LayoutEngine, PaperdollSkin, HallOfArmsPanel, AzuNorseSkin, QuickBarLate,
            PanelFrame, HudWidgets, QuickBarGui, MinimapSkin, ChatWindow, TradeWindow, QuestWindows, LayoutEditor, OtherGui,
            // DETAIL sections, inside HallOfArmsPanel above: shown in the breakdown, NOT added to a frame's total (they are part of it).
            HallSurvey, HallRedock, HallAdopt, HallRefresh,
            // Detail sections inside HudWidgets (0.13.0, to name its per-frame allocation), likewise left out of the total.
            HudClock, HudWeight, HudCompass, HudTracker,
            // Detail sections inside HallRefresh (0.13.0, the first opening's 12.69 ms), likewise left out of the total.
            RefreshSockets, RefreshFigure, RefreshDoll, RefreshPage,
            // Detail sections inside RefreshDoll (0.13.0, D3.7: the figure's 13 ms on a cold first opening), likewise left out.
            DollTexture, DollCamera,
            Count
        }

        private const double SlowMs = 8.0;
        private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

        private static readonly double[] _frame = new double[(int)Section.Count];
        private static readonly double[] _worst = new double[(int)Section.Count];
        private static readonly long[] _bytes = new long[(int)Section.Count];
        private static long _lastHeap, _frameBytes;

        // Bytes per frame split by whether the inventory was open (since Reset): the steady-state figures phase I reports.
        public static long ShutBytes { get; private set; }
        public static long OpenBytes { get; private set; }
        public static int ShutFrames { get; private set; }
        public static int OpenFrames { get; private set; }
        private static int _frameNo = -1;

        public static double WorstMs { get; private set; }
        public static int WorstFrame { get; private set; }
        public static int FramesSeen { get; private set; }
        public static int SlowFrames { get; private set; }
        public static double LastMs { get; private set; }

        // Read once per call: a toggle mid-frame costs one partial frame, nothing else.
        public static bool On => Diagnostics.Enabled || ForceOn;

        // Set by the client rig so a run measures without turning on every Trace line.
        public static bool ForceOn { get; set; }

        private static Func<long> _allocated;
        private static bool _sourceChosen;

        // "per thread" or "heap" (see above); null until the profiler first ran.
        public static string ByteSource { get; private set; }

        private static long Allocated()
        {
            if (!_sourceChosen) ChooseSource();
            return _allocated != null ? _allocated() : GC.GetTotalMemory(false);
        }

        private static void ChooseSource()
        {
            _sourceChosen = true;
            ByteSource = "heap";
            try
            {
                var m = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static, null, Type.EmptyTypes, null);
                if (m == null) return;
                var f = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), m);
                // A large probe: under the game's Boehm collector the counter may move only in whole blocks, so a 1,000-byte array did
                // not move it (run 20261213-233504); 256 KB is allocated straight from the heap and must show.
                long a = f();
                var probe = new byte[256 * 1024];
                long b = f();
                GC.KeepAlive(probe);
                if (b - a < 256 * 1024) return;
                _allocated = f;
                ByteSource = "per thread";
            }
            catch (Exception) { _allocated = null; }
        }

        // A start mark, or 0 when off (then Lap does nothing).
        public static long Mark()
        {
            if (!On) return 0;
            Roll();
            _lastHeap = Allocated();
            return Stopwatch.GetTimestamp();
        }

        // A mark for a detail section INSIDE one already marked: the time only (the bytes run from the last Lap, as for any section).
        public static long Now() => On ? Stopwatch.GetTimestamp() : 0;

        // Adds the time since `mark` to the section and moves the mark on, so consecutive sections need one Mark between them.
        public static void Lap(Section s, ref long mark)
        {
            if (mark == 0) return;
            long now = Stopwatch.GetTimestamp();
            _frame[(int)s] += (now - mark) * TicksToMs;
            mark = now;
            long heap = Allocated();
            if (heap > _lastHeap) { _bytes[(int)s] += heap - _lastHeap; _frameBytes += heap - _lastHeap; }
            _lastHeap = heap;
        }

        public static void Reset()
        {
            Array.Clear(_worst, 0, _worst.Length);
            Array.Clear(_bytes, 0, _bytes.Length);
            ShutBytes = OpenBytes = 0;
            ShutFrames = OpenFrames = 0;
            _frameBytes = 0;
            WorstMs = 0;
            WorstFrame = 0;
            FramesSeen = 0;
            SlowFrames = 0;
        }

        public static string WorstBreakdown => Describe(_worst);

        // The bytes one section allocated since Reset (for the client rig's per-take costs).
        public static long BytesOf(Section s) => _bytes[(int)s];

        // The bytes each section allocated since Reset, largest first, in KB: "HallOfArmsPanel 812.4 KB, ChatWindow 40.1 KB, ...".
        public static string AllocBreakdown
        {
            get
            {
                var order = new int[_bytes.Length];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                Array.Sort(order, (a, b) => _bytes[b].CompareTo(_bytes[a]));
                var sb = new StringBuilder();
                foreach (int i in order)
                {
                    if (_bytes[i] < 1024) break;
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(((Section)i).ToString()).Append(' ').Append((_bytes[i] / 1024.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(" KB");
                }
                return sb.Length == 0 ? "(no section allocated 1 KB)" : sb.ToString();
            }
        }

        // A new Unity frame closes the last one's sums.
        private static void Roll()
        {
            int f = Time.frameCount;
            if (f == _frameNo) return;

            if (_frameNo >= 0)
            {
                double total = 0;
                for (int i = 0; i < (int)Section.HallSurvey; i++) total += _frame[i];
                LastMs = total;
                FramesSeen++;
                if (InventoryGui.IsVisible()) { OpenBytes += _frameBytes; OpenFrames++; }
                else { ShutBytes += _frameBytes; ShutFrames++; }

                if (total > WorstMs)
                {
                    WorstMs = total;
                    WorstFrame = _frameNo;
                    Array.Copy(_frame, _worst, _frame.Length);
                }

                if (total > SlowMs)
                {
                    SlowFrames++;
                    if (Diagnostics.Enabled) TraceSlow(_frameNo, total);   // cold, so no closure is made on the frames that are not slow
                }
            }

            Array.Clear(_frame, 0, _frame.Length);
            _frameBytes = 0;
            _frameNo = f;
        }

        private static void TraceSlow(int frame, double total)
        {
            string line = Describe(_frame);
            bool inv = InventoryGui.IsVisible();
            Diagnostics.Trace(() => $"slow VikingOS frame {frame}: {total:0.00} ms (inventory {(inv ? "open" : "closed")}): {line}");
        }

        // The sections that cost anything, largest first: "HallOfArmsPanel 6.10, PanelFrame 1.20, ...".
        private static string Describe(double[] sums)
        {
            var order = new int[sums.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => sums[b].CompareTo(sums[a]));

            var sb = new StringBuilder();
            foreach (int i in order)
            {
                if (sums[i] < 0.05) break;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(((Section)i).ToString()).Append(' ').Append(sums[i].ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.Length == 0 ? "(nothing over 0.05 ms)" : sb.ToString();
        }
    }
}
