// FastLink 1.5.3's hook on the start screen (FejdStartup.SetupGui) can throw on a plain reload of it (ServerTooltip.Build, seen twice on
// 2026-12-14, one of them with its server list unchanged). Harmony then skips every later hook, and the error ends FejdStartup.Start right
// after SetupGui: no item database, no menu scene, no connect error, and none of a menu pack. VikingOS's hook there is a finalizer, which
// runs all the same, and it ends that one error so Start goes on. What FastLink had left to do after it, starting Steam matchmaking,
// Start does itself (1.0.32 FejdStartup.cs:436). No game types here: tools/fastlink-test runs it under the game's Harmony.
using System;

namespace BarrkUI.MenuPack
{
    internal static class StartScreenGuard
    {
        // what the finalizer hands Harmony: null ends the error; the error itself lets it travel on. Only one thrown in FastLink is ended.
        internal static Exception Contain(Exception error, Action<string> log)
        {
            if (error == null || error.StackTrace == null || !error.StackTrace.Contains(" FastLink.")) return error;
            log?.Invoke("FastLink's hook on the start screen failed; the rest of the start screen goes on. FastLink's error: " + error);
            return null;
        }
    }
}
