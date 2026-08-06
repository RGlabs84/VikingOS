using BepInEx.Logging;

namespace BarrkUI
{
    // The PASS/FAIL sheet the vikingos_*test commands print.
    //
    // Shared rather than duplicated because the two harnesses that use it are testing the two features that
    // reach other players, and the one thing worse than an untested feature is two harnesses that report
    // their results in two different shapes - a tester should not have to learn how to read each one.
    //
    // Every line goes to the console AND to the BepInEx log. The console scrolls and cannot be copied out;
    // the log file is what actually gets pasted into a bug report.
    internal sealed class TestReport
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.SelfTest");

        private readonly Terminal _terminal;

        public int Failures { get; private set; }
        public int Passes { get; private set; }

        public TestReport(Terminal terminal)
        {
            _terminal = terminal;
        }

        public void Line(string text)
        {
            _terminal?.AddString(text);
            Log.LogInfo(text);
        }

        public void Check(bool ok, string what)
        {
            if (ok)
            {
                Passes++;
                Line("  PASS  " + what);
                return;
            }

            Failures++;
            Line("  FAIL  " + what);
        }

        public void Fail(string what)
        {
            Failures++;
            Line("  FAIL  " + what);
        }

        public void Summary()
        {
            if (Passes == 0 && Failures == 0) return;

            Line(Failures == 0
                ? $"  ---- {Passes} check(s) passed, none failed."
                : $"  ---- {Passes} passed, {Failures} FAILED. Do not ship this until they are understood.");
        }
    }
}
