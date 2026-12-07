using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        // The layout editor (F10): its window, the words of its overlay, the preset messages, and the main-menu prompt that offers a shipped layout.
        // Not here, because they are names and not words: an element's Id (the key a saved position is stored under) and Label, a preset's own name
        // (a file name the player typed), the file names layout.json and layout.backup.json.
        internal static readonly Dictionary<string, string> Layout = new Dictionary<string, string>
        {
            // ---- the F10 window (Layout/LayoutMenu.cs) ----
            { "vos_layout_title", "Viking OS v$1" },
            { "vos_layout_footer", "Esc also closes · drag by any empty part to move" },
            { "vos_layout_footer_small", "Esc also closes" },
            { "vos_layout_hint_whole", "Drag moves the whole panel  ·  Shift+drag the piece inside it  ·  gold corners resize  ·  Ctrl drags freehand  ·  click empty space to deselect  ·  $1 closes" },
            { "vos_layout_hint_piece", "Drag moves a piece  ·  Shift+drag the whole panel  ·  red borders too  ·  gold corners resize  ·  Ctrl drags freehand  ·  click empty space to deselect  ·  $1 closes" },
            { "vos_layout_rollup_tip", "Roll the window up to its title. Edit mode stays on." },
            { "vos_layout_rolldown_tip", "Open the window out again." },

            // search
            { "vos_layout_search", "Search" },
            { "vos_layout_search_tip", "Type part of an element's name or path to narrow the list." },
            { "vos_layout_changed_only", "Changed only" },
            { "vos_layout_changed_only_tip", "List only the elements you have moved, resized, scaled or turned." },

            // presets
            { "vos_layout_preset", "Preset" },
            { "vos_layout_preset_tip", "The name a preset is saved under. The arrows pick a saved one; change the name to save a copy." },
            { "vos_layout_preset_prev_tip", "The previous saved preset." },
            { "vos_layout_preset_next_tip", "The next saved preset." },
            { "vos_layout_save", "Save" },
            { "vos_layout_save_tip", "Save your screen as it is now under this name." },
            { "vos_layout_update", "Update" },
            { "vos_layout_update_tip", "Replace the saved preset of this name with your screen as it is now." },
            { "vos_layout_load", "Load" },
            { "vos_layout_load_tip", "Apply this saved preset. Every element it does not mention goes back to the game's own place. Your layout is backed up first." },
            { "vos_layout_delete", "Delete" },
            { "vos_layout_delete_tip", "Delete this saved preset's file." },
            { "vos_layout_default", "Default" },
            { "vos_layout_default_tip", "Put the shipped arrangement back, or your own preset called \"$1\" if you have saved one." },
            { "vos_layout_default_own", "Applying your saved \"$1\" preset." },
            { "vos_layout_default_shipped", "Applying the shipped arrangement. Save a preset named \"$1\" to use your own instead." },

            // the frame picker
            { "vos_layout_frame", "Frame" },
            { "vos_layout_frame_tip", "How the frames of the VikingOS windows are carved. Click the name to step through them; this window wears each one as you go." },
            { "vos_layout_frame_prev_tip", "The previous frame style." },
            { "vos_layout_frame_next_tip", "The next frame style." },
            { "vos_layout_frame_plate", "$1  -  $2" },
            { "vos_layout_frame_plate_tip", "Click to try the next frame style." },
            { "vos_layout_frame_gilt", "Gilt" },
            { "vos_layout_frame_runic", "Runic" },
            { "vos_layout_frame_serpent", "Serpent" },
            { "vos_layout_frame_ironbound", "Ironbound" },
            { "vos_layout_frame_gilt_blurb", "polished rails, acanthus corners" },
            { "vos_layout_frame_runic_blurb", "chiselled band, cut bind-runes" },
            { "vos_layout_frame_serpent_blurb", "braided strands, beast heads" },
            { "vos_layout_frame_ironbound_blurb", "riveted straps, shield boss" },

            // the list and the details
            { "vos_layout_nothing_changed", "Nothing changed yet. Move something, or clear the filter." },
            { "vos_layout_nothing_matches", "Nothing matches that search." },
            { "vos_layout_more", "...and $1 more. Narrow the search." },
            { "vos_layout_pick", "Pick an element from the list, or click one in the world." },
            { "vos_layout_not_on_screen", "$1 is not on screen right now. Open the panel it belongs to and it will come back - your settings for it are kept either way." },
            { "vos_layout_whole_panel", "Whole panel" },
            { "vos_layout_whole_panel_tip", "Select the whole panel this piece belongs to, so that dragging moves all of it." },
            { "vos_layout_deselect", "Deselect" },
            { "vos_layout_deselect_tip", "Let go of this element, so the arrow keys stop moving it." },
            { "vos_layout_x_tip", "How far it has been moved sideways from the game's own place. Positive is to the right." },
            { "vos_layout_y_tip", "How far it has been moved up or down from the game's own place. Positive is up." },
            { "vos_layout_w_tip", "How much wider than the game's own width it has been made. 0 is unchanged." },
            { "vos_layout_h_tip", "How much taller than the game's own height it has been made. 0 is unchanged." },
            { "vos_layout_scale", "Scale" },
            { "vos_layout_scale_tip", "How big it is, 1 being the game's own size." },
            { "vos_layout_turn", "Turn" },
            { "vos_layout_turn_tip", "How far it is turned, in degrees." },
            { "vos_layout_reset_this", "Reset this" },
            { "vos_layout_reset_this_tip", "Put this one element back where the game puts it." },
            { "vos_layout_turn90", "Turn 90°" },
            { "vos_layout_turn90_tip", "Turn this element a quarter turn." },
            { "vos_layout_reset_all", "Reset all $1" },
            { "vos_layout_reset_all_tip", "Put every element you have changed back where the game puts it. Your layout is backed up first." },

            // the names of the elements the editor knows by a friendly name (an element it has none for shows the game's own name for it)
            { "vos_layout_el_healthpanel", "Health panel" },
            { "vos_layout_el_staminapanel", "Stamina bar" },
            { "vos_layout_el_eitrpanel", "Eitr bar" },
            { "vos_layout_el_adrenalinepanel", "Adrenaline bar" },
            { "vos_layout_el_statuseffects", "Status effects" },
            { "vos_layout_el_hotkeybar", "Hotbar" },
            { "vos_layout_el_minimap", "Minimap (both)" },
            { "vos_layout_el_small", "Minimap (small)" },
            { "vos_layout_el_large", "Minimap (large)" },
            { "vos_layout_el_crosshair", "Crosshair group" },
            { "vos_layout_el_guardianpower", "Guardian power" },
            { "vos_layout_el_eventbar", "Event bar" },
            { "vos_layout_el_action_progress", "Action progress bar" },
            { "vos_layout_el_buildhud", "Build menu" },
            { "vos_layout_el_shiphud", "Ship HUD" },
            { "vos_layout_el_mounthud", "Mount panel" },
            { "vos_layout_el_player", "Inventory panel" },
            { "vos_layout_el_crafting", "Crafting panel" },
            { "vos_layout_el_info", "Item info panel" },
            { "vos_layout_el_container", "Container panel" },
            { "vos_layout_el_root", "Chat box" },

            // ---- the overlay drawn over the game's own screens in edit mode (Layout/LayoutEditor.cs) ----
            { "vos_layout_selected_note", "SELECTED · $1 · drag it here, nudge it with the arrow keys, or click empty space to let go" },

            // ---- what a Save, Load or Delete answers (Layout/LayoutPresets.cs) ----
            { "vos_layout_n_elements_one", "$1 element" },
            { "vos_layout_n_elements_many", "$1 elements" },
            { "vos_layout_n_settings_one", "$1 setting" },
            { "vos_layout_n_settings_many", "$1 settings" },
            { "vos_layout_saved", "Saved \"$1\" - $2 and $3." },
            { "vos_layout_save_failed", "Could not save \"$1\": $2" },
            { "vos_layout_no_preset", "There is no preset called \"$1\"." },
            { "vos_layout_empty_preset", "\"$1\" is empty or unreadable and was NOT applied." },
            { "vos_layout_loaded", "Loaded \"$1\" - $2 and $3." },
            { "vos_layout_load_failed", "\"$1\" could not be read, so nothing was changed: $2" },
            { "vos_layout_deleted", "Deleted \"$1\"." },
            { "vos_layout_delete_failed", "Could not delete \"$1\": $2" },
            { "vos_layout_need_name", "Give the preset a name first." },
            { "vos_layout_bad_chars", "A preset name cannot contain \\ / : * ? \" < > |" },
            { "vos_layout_name_long", "That name is too long - $1 characters at most." },

            // ---- the layouts VikingOS ships, and the main-menu prompt that offers them (Layout/ShippedLayout.cs, UI/ShippedLayoutPrompt.cs) ----
            { "vos_layout_ask_wonderland", "Keep your current layout, or try Wubarrk's Wonderland default layout?" },
            { "vos_layout_try_wonderland", "Try Wonderland" },
            { "vos_layout_ask_valtima", "Keep your current layout, or try the VALtima Online layout?" },
            { "vos_layout_try_valtima", "Try VALtima Online" },
            { "vos_layout_try_deferred", "The $1 layout will be put in place when you enter your next world, once VikingOS has measured your screen. Your screen is saved as the \"$2\" preset at that point." },
            { "vos_layout_try_missing", "The $1 layout is not in your presets folder, so nothing was changed." },
            { "vos_layout_try_failed", "That did not work, and nothing was changed: $1" },
            { "vos_layout_try_inplace", "The $1 layout is in place - it will greet you in the next world you enter." },
            { "vos_layout_try_saved", "The screen you had before is saved as the \"$1\" preset." },
            { "vos_layout_try_notsaved", "(The screen you had before could not be saved as a preset, but layout.backup.json was written.)" },
            { "vos_layout_try_kept", "An earlier preset called \"$1\" is kept as \"$2\"." },
            { "vos_layout_prompt_title", "VIKING OS" },
            { "vos_layout_prompt_saves", "Trying it saves your current screen first, as a preset called \"$1\" - you can switch back any time from the preset row of the in-game F10 menu." },
            { "vos_layout_prompt_keep", "Keep my layout" },
            { "vos_layout_prompt_keep_tip", "Leave every panel where it is. You will not be asked about this layout again." },
            { "vos_layout_prompt_try_tip", "Save your current screen as the \"$1\" preset, then put this layout in place." },
            { "vos_layout_prompt_not_now", "Not now" },
            { "vos_layout_prompt_done", "Done" },
            { "vos_layout_prompt_ask_again", "Not now (or Esc) puts the question off: you will be asked again the next time you reach the main menu." },
        };
    }
}
