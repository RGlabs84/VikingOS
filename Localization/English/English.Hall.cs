using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        // The Hall of Arms: the slots' names and hover texts, the panel, the rune stones, the Stats / Wardrobe / Loadouts pages, the
        // window on P and the messages. The text is exactly what the Hall said before 9L. The GameObject names the layout engine and
        // the test driver find things by ("Socket Helm", "Hall of Arms Compact", ...) are NOT here: they stay English everywhere.
        internal static readonly Dictionary<string, string> Hall = new Dictionary<string, string>
        {
            // ---- the slots' names (SlotDef.DisplayLabel): the heading of a socket's hover text and the name in messages ----
            { "vos_hall_slot_helm", "Helm" },
            { "vos_hall_slot_chest", "Chest" },
            { "vos_hall_slot_legs", "Legs" },
            { "vos_hall_slot_cape", "Cape" },
            { "vos_hall_slot_utility", "Utility" },
            { "vos_hall_slot_trinket", "Trinket" },
            { "vos_hall_slot_wishbone", "Wishbone" },
            { "vos_hall_slot_demister", "Demister" },
            { "vos_hall_slot_arrows", "Arrows $1" },
            { "vos_hall_slot_quick", "Quick $1" },
            { "vos_hall_slot_neck", "Neck" },
            { "vos_hall_slot_finger", "Finger" },
            { "vos_hall_slot_backpack", "Backpack" },
            { "vos_hall_slot_quiver", "Quiver" },
            { "vos_hall_slot_wings", "Wings" },

            // ---- what goes in a slot: the hover text on a socket (Engine/SlotHints.cs) ----
            { "vos_hall_hint_helm", "Your helmet goes here." },
            { "vos_hall_hint_chest", "Your chest armour goes here." },
            { "vos_hall_hint_legs", "Your leg armour goes here." },
            { "vos_hall_hint_cape", "Your cape goes here." },
            { "vos_hall_hint_utility", "A belt or another utility item goes here (a Megingjord, say)." },
            { "vos_hall_hint_trinket", "A trinket goes here." },
            { "vos_hall_hint_wishbone", "The Wishbone goes here, worn beside whatever is in Utility." },
            { "vos_hall_hint_demister", "The Wisplight goes here, worn beside whatever is in Utility." },
            { "vos_hall_hint_neck", "A Jewelcrafting necklace goes here." },
            { "vos_hall_hint_finger", "A Jewelcrafting ring goes here." },
            { "vos_hall_hint_backpack", "A backpack goes here." },
            { "vos_hall_hint_quiver", "A BowsBeforeHoes quiver goes here." },
            { "vos_hall_hint_wings", "Your Wings of the Valkyrie go here." },
            { "vos_hall_hint_quick", "Anything you want at hand goes here: a mead, food, a torch. Its key uses it." },
            // $1 is the key that uses the slot ("Alt Z")
            { "vos_hall_hint_quick_key", "Anything you want at hand goes here: a mead, food, a torch. $1 uses it." },
            { "vos_hall_hint_arrows", "Arrows and bolts go here. Your bow shoots from this slot; right-click a stack to make it the one in use." },
            // a slot another mod registered: $1 is that mod's name
            { "vos_hall_hint_other_worn", "What goes here is worn while it is here. A slot from $1." },
            { "vos_hall_hint_other_holds", "Only its own items go here. A slot from $1." },
            { "vos_hall_hint_other_worn_bare", "What goes here is worn while it is here." },
            { "vos_hall_hint_other_holds_bare", "Only its own items go here." },

            // ---- the panel ----
            // the eye on the helm's socket
            { "vos_hall_helm_hide", "Hide helmet" },
            { "vos_hall_helm_show", "Show helmet" },
            { "vos_hall_helm_hide_tip", "Only the look changes: your helmet stays on and keeps its armour. Everyone sees it this way." },
            { "vos_hall_satchel", "SATCHEL" },
            { "vos_hall_pouch", "POUCH" },
            // the strip under the figure: $1 armour, $2 weight carried, $3 most you can carry, $4 movement with its sign and percent
            { "vos_hall_strip", "Armour <b>$1</b>   Weight <b>$2</b> / $3\nMovement <b>$4</b>" },
            { "vos_hall_hand_main", "Main hand" },
            { "vos_hall_hand_off", "Off hand" },
            { "vos_hall_hand_tip", "What you hold. Weapons stay in your bag, as always; click to put away, or drop one here to take it up." },

            // ---- the five rune stones: the name (heading of the hover text), the letter cut on a full-size stone, the hover text ----
            { "vos_hall_rune_journal", "Journal" },
            { "vos_hall_rune_skills", "Skills" },
            { "vos_hall_rune_stats", "Stats" },
            { "vos_hall_rune_wardrobe", "Wardrobe" },
            { "vos_hall_rune_loadouts", "Loadouts" },
            { "vos_hall_rune_key_journal", "J" },
            { "vos_hall_rune_key_skills", "K" },
            { "vos_hall_rune_key_stats", "S" },
            { "vos_hall_rune_key_wardrobe", "W" },
            { "vos_hall_rune_key_loadouts", "L" },
            { "vos_hall_rune_journal_tip", "Your quest journal (VALtima's quests, where VALtimaOnline runs)." },
            { "vos_hall_rune_skills_tip", "Valheim's skills page." },
            { "vos_hall_rune_stats_tip", "Everything your gear gives you: armour, resistances, eitr, movement." },
            { "vos_hall_rune_wardrobe_tip", "Give a slot another item's look. Your real gear and its stats stay; other VikingOS players see the look." },
            { "vos_hall_rune_loadouts_tip", "Save what you wear as a named set, and put a set back on in one click." },

            // ---- messages to the player ----
            // $1 is an item's name
            { "vos_hall_msg_nothing_takes", "Nothing in the Hall of Arms takes $1" },
            { "vos_hall_msg_bag_full", "Your bag is full" },
            // $1 an item's name, $2 a slot's name
            { "vos_hall_msg_no_slot", "$1 does not go in $2" },
            { "vos_hall_msg_no_cell", "$1 does not go in that cell" },
            // $1 is the key that opens the Hall of Arms on its own ("P")
            { "vos_hall_msg_open_first", "Open your inventory or the Hall of Arms ($1) first" },
            { "vos_hall_msg_no_journal", "No quest journal here (VALtimaOnline's quests are not running)" },

            // ---- the Hall of Arms on its own (P): the footer under the panel; its Close button uses vos_ui_close ----
            // $1 is the key that opens it ("P")
            { "vos_hall_footer", "$1 or Esc closes" },

            // ---- the pages (Stats, Wardrobe, Loadouts) ----
            { "vos_hall_page_close", "Close" },
            { "vos_hall_page_close_tip", "Close this page. The rune stone that opened it does the same." },
            { "vos_hall_clear", "Clear" },

            { "vos_hall_page_stats", "What you wear gives" },
            // $1 is the armour value
            { "vos_hall_stats_armour", "Armour  <b>$1</b>" },
            // $1 is the weight carried, $2 the most you can carry
            { "vos_hall_stats_carry", "Carry  <b>$1</b> of $2" },
            // $1 is a percent with its sign ("+5%")
            { "vos_hall_stats_movement", "Movement  <b>$1</b>" },
            { "vos_hall_stats_eitr", "Eitr regeneration  <b>$1</b>" },
            // $1 is a damage type's name (the game's own word), $2 how the gear stands against it (vos_hall_mod_*)
            { "vos_hall_stats_resist", "$1  <b>$2</b>" },
            { "vos_hall_stats_none", "No resistances or weaknesses." },
            { "vos_hall_mod_resistant", "resistant" },
            { "vos_hall_mod_weak", "weak" },
            { "vos_hall_mod_immune", "immune" },
            { "vos_hall_mod_ignore", "ignore" },
            { "vos_hall_mod_veryresistant", "very resistant" },
            { "vos_hall_mod_veryweak", "very weak" },
            { "vos_hall_mod_slightlyresistant", "slightly resistant" },
            { "vos_hall_mod_slightlyweak", "slightly weak" },

            { "vos_hall_page_wardrobe", "Wardrobe" },
            { "vos_hall_wardrobe_intro", "Carry an item, then take its look. Your real gear and its stats stay." },
            { "vos_hall_wardrobe_take", "Take the look" },
            { "vos_hall_wardrobe_hide", "Hide" },
            { "vos_hall_wardrobe_as_worn", "as worn" },
            { "vos_hall_wardrobe_hidden", "hidden" },

            { "vos_hall_page_loadouts", "Loadouts" },
            { "vos_hall_loadouts_intro", "Keep what you wear as a set. Wear puts it back on from your inventory." },
            { "vos_hall_loadouts_keep", "Keep" },
            { "vos_hall_loadouts_wear", "Wear" },
            { "vos_hall_loadout_raid", "Raid" },
            { "vos_hall_loadout_hunt", "Hunt" },
            { "vos_hall_loadout_forge", "Forge" },
            { "vos_hall_loadout_voyage", "Voyage" },
            { "vos_hall_loadout_feast", "Feast" },
            { "vos_hall_loadouts_empty", "empty" },
            // a set's summary: $1 is how many items it holds (English says "item(s)" for any count, as it always did)
            { "vos_hall_loadouts_items_one", "$1 item(s)" },
            { "vos_hall_loadouts_items_many", "$1 item(s)" },
            // $1 how many items, $2 the set's name
            { "vos_hall_loadouts_kept_one", "$2: kept $1 item(s)" },
            { "vos_hall_loadouts_kept_many", "$2: kept $1 item(s)" },
            // $1 the set's name
            { "vos_hall_loadouts_isempty", "$1 is empty" },
            // $1 how many items were put on, $2 the set's name
            { "vos_hall_loadouts_worn_one", "$2: $1 item(s) put on" },
            { "vos_hall_loadouts_worn_many", "$2: $1 item(s) put on" },
            // $1 how many were put on, $2 how many were not found, $3 the set's name, $4 the missing items' names (up to four, then "...")
            { "vos_hall_loadouts_worn_missing", "$3: $1 item(s) put on, $2 not found ($4)" },
        };
    }
}
