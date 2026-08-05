using UnityEngine;
using UnityEngine.Rendering;

namespace BarrkUI
{
    // Which half of VikingOS this process is.
    //
    //     CLIENT  - the whole mod. Layout engine, edit mode, BarrkChat's window, the gilt theme, and the
    //               receiving end of the item-link RPC.
    //     SERVER  - policy and plumbing only. It owns the chat rules (which is why the chat config is
    //               server-synced) and it routes the item-link RPC, and it draws nothing, because there is
    //               nothing to draw on.
    //
    // HOW THE DETECTION WORKS, and why it is not ZNet.IsDedicated().
    //
    // VikingOS compiles against the CLIENT reference assembly, where ZNet.IsDedicated() is hardcoded
    // `return false` (decompile L68818). Calling it from a mod would therefore report "client" on a
    // dedicated server, every time - the method is compiled into the game assembly, not resolved at
    // runtime. graphicsDeviceType is a Unity-level fact about the process and is compile-independent;
    // libs-Tools/VALHEIM-DEDICATED-SERVER-FACTS.md records it as measured working on a real headless boot.
    //
    // Note this is a PROCESS question, not a session one. A player hosting their own world is a CLIENT that
    // also runs a server - it has a screen, so it gets the full UI, and its ZNet.instance.IsServer() is what
    // answers "am I the authority here". Do not conflate the two.
    internal static class RunMode
    {
        // Evaluated once: the graphics device cannot change for the life of the process, and this is read
        // from paths that run every frame.
        private static readonly bool _isDedicatedServer =
            SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

        public static bool IsDedicatedServer => _isDedicatedServer;

        // Everything that draws, listens for a hotkey, or touches Hud/InventoryGui/Minimap is gated on this.
        // On a dedicated server those singletons never exist, so the gate is not an optimisation - it is the
        // difference between "does nothing" and "throws every frame".
        public static bool HasUI => !_isDedicatedServer;

        public static string Describe() => _isDedicatedServer
            ? "dedicated server (no UI; chat policy and item-link routing only)"
            : "client (full UI)";
    }
}
