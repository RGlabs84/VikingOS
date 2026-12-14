using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        internal static readonly Dictionary<string, string> Common = new Dictionary<string, string>
        {
            // every VikingOS window (UI/VosWindow.cs)
            { "vos_ui_close", "Close" },
            { "vos_ui_close_tip", "Close this window. Esc does the same." },
            { "vos_ui_footer", "Esc closes · drag by any empty part to move" },

            // the main menu while Start joins your server (Menu/StartButtons.cs); $1 is the server's name from its file
            { "vos_start_join", "Join $1" },
            { "vos_start_other", "Other Worlds" },
        };
    }
}
