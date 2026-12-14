using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        // The nearby-chests bag (Chests/): the window, its button and the lines of a move. All shown on the client that composes them
        // (VosText.L); the server composes no text.
        internal static readonly Dictionary<string, string> Chests = new Dictionary<string, string>
        {
            { "vos_nc_title", "NEARBY CHESTS" },
            { "vos_nc_button", "Nearby chests" },
            { "vos_nc_button_tip", "Every stack in the chests near you, in one bag: take from it, or drop a stack on it to put it back." },
            { "vos_nc_button_off", "The server has the nearby-chests bag switched off." },
            { "vos_nc_no_server", "The server does not answer: the nearby-chests bag needs VikingOS on the server." },
            { "vos_nc_search", "Search:" },
            { "vos_nc_asking", "Asking the server which chests you may use..." },
            { "vos_nc_off", "The server has the nearby-chests bag switched off." },
            { "vos_nc_summary", "$1 chests within $2 m, $3 kinds of item" },
            { "vos_nc_empty", "The chests you may use here are empty, or there are none in range." },
            { "vos_nc_nothing_found", "Nothing in the nearby chests matches the search." },
            { "vos_nc_cell_tip", "$1: $2 in the chests near you. Click to take a stack from the nearest chest; right-click to take one." },
            { "vos_nc_put_hint", "Drop a stack from your bag on this window to put it back in the nearest chest with room." },
            { "vos_nc_group_materials", "Materials" },
            { "vos_nc_group_food", "Food and potions" },
            { "vos_nc_group_weapons", "Weapons" },
            { "vos_nc_group_armour", "Armour" },
            { "vos_nc_group_ammo", "Ammunition" },
            { "vos_nc_group_tools", "Tools" },
            { "vos_nc_group_trophies", "Trophies" },
            { "vos_nc_group_other", "Other" },
            { "vos_nc_opening", "Opening the chest..." },
            { "vos_nc_took", "Took $1 x $2." },
            { "vos_nc_put", "Put back $1 x $2." },
            { "vos_nc_gone", "That is no longer in the chest." },
            { "vos_nc_full_you", "Your bag has no room for it." },
            { "vos_nc_full_chests", "No nearby chest has room for it." },
            { "vos_nc_equipped", "Take it off first." },
            { "vos_nc_failed", "The move did not go through." },
            { "vos_nc_no_answer", "The chest did not answer in time; nothing was moved." },
            { "vos_nc_refused_denied", "You may not use that chest: its owner or a ward says no." },
            { "vos_nc_refused_busy", "Someone else is using that chest." },
            { "vos_nc_refused_far", "That chest is out of range now." },
            { "vos_nc_refused_off", "The server has the nearby-chests bag switched off." },
            { "vos_nc_refused_gone", "That chest is gone." },
        };
    }
}
