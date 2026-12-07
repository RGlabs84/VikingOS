using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        // The quest dialog, the quest journal and the pinned-quest readout (Quests/*.cs): VikingOS's own words AROUND the quests only.
        // A quest's title, text, objectives, rewards' names, a giver's name and lines come from VALtimaOnline or a server admin and are
        // shown as sent, never put through here. Nothing in this area travels between machines.
        internal static readonly Dictionary<string, string> Quests = new Dictionary<string, string>
        {
            // window titles (drawn in capitals)
            { "vos_quest_title_quests", "Quests" },
            { "vos_quest_title_journal", "Journal" },

            // the giver's dialog
            { "vos_quest_greeting", "Well met, $1." },
            { "vos_quest_tag_progress", "In progress" },
            { "vos_quest_tag_locked", "Locked" },
            { "vos_quest_ready_to_hand_in", "Ready to hand in" },
            { "vos_quest_cooldown", "Available again in $1." },
            { "vos_quest_choose_reward", "Choose your reward:" },
            { "vos_quest_reward_pick_tip", "Choose this reward." },
            { "vos_quest_accept", "Accept" },
            { "vos_quest_accept_tip", "Take this quest." },
            { "vos_quest_decline", "Decline" },
            { "vos_quest_decline_tip", "Turn this quest down." },
            { "vos_quest_complete", "Complete" },
            { "vos_quest_complete_tip", "Hand the quest in and take your reward." },
            { "vos_quest_complete_wait_tip", "Finish every objective first, then hand the quest in." },

            // the journal
            { "vos_quest_tab_active", "Quests $1" },
            { "vos_quest_tab_active_tip", "The quests you have taken and not yet finished." },
            { "vos_quest_tab_finished", "Finished $1" },
            { "vos_quest_tab_finished_tip", "The quests you have finished." },
            { "vos_quest_pin_hint", "Tick a quest to pin it to your screen." },
            { "vos_quest_none_active", "No quests in progress." },
            { "vos_quest_none_finished", "Nothing finished yet." },
            { "vos_quest_done_times", "$1  x$2" },
            { "vos_quest_mark_ready", "ready" },
            { "vos_quest_mark_gone", "gone" },
            { "vos_quest_tick_pin_tip", "Pin this quest to your screen." },
            { "vos_quest_tick_unpin_tip", "Take this quest off your screen." },
            { "vos_quest_find_work", "Speak with the people of the land to find work." },
            { "vos_quest_pick", "Pick a quest to read it." },
            { "vos_quest_tag_gone", "No longer available" },
            { "vos_quest_tag_pinned", "Pinned" },
            { "vos_quest_given_by", "Given by $1" },
            { "vos_quest_given_by_town", "Given by $1 ($2)" },
            { "vos_quest_hand_in_to", "Hand in to $1" },
            { "vos_quest_hand_in_to_hint", "Hand in to $1 ($2)" },
            { "vos_quest_time_left", "Time left: $1" },
            { "vos_quest_reward_line", "Reward: $1" },
            { "vos_quest_pin", "Pin to screen" },
            { "vos_quest_pin_tip", "Show this quest on your screen." },
            { "vos_quest_unpin", "Unpin" },
            { "vos_quest_unpin_tip", "Take this quest off your screen." },
            { "vos_quest_abandon", "Abandon" },
            { "vos_quest_abandon_tip", "Give this quest up. You are asked to click again to be sure." },
            { "vos_quest_abandon_again", "Click again to abandon" },
            { "vos_quest_abandon_again_tip", "Click once more to give this quest up." },

            // the journal's footer: $1 is the keys that close it, from the player's settings ("J, L or Esc")
            { "vos_quest_journal_footer", "$1 closes · drag by any empty part to move" },
            { "vos_quest_keys_or", "$1 or $2" },

            // messages at the top left of the screen
            { "vos_quest_no_journal", "No quest journal yet - the world may have quests switched off." },
            { "vos_quest_trade_busy", "Finish or cancel your trade first." },

            // the pinned-quest readout on the HUD
            { "vos_quest_track_ready_to", "Ready - hand in to $1" },

            // lengths of time ("1 h 5 min")
            { "vos_quest_dur_h", "$1 h" },
            { "vos_quest_dur_h_min", "$1 h $2 min" },
            { "vos_quest_dur_min", "$1 min" },
            { "vos_quest_dur_min_s", "$1 min $2 s" },
            { "vos_quest_dur_s", "$1 s" },

            // a reward as a phrase (the item or skill name inside it is the quest's)
            { "vos_quest_reward_item", "$1 $2" },
            { "vos_quest_reward_an_item", "an item" },
            { "vos_quest_reward_skill_xp", "$1 experience" },
            { "vos_quest_reward_xp", "experience" },
            { "vos_quest_reward_random", "one of $1" },
            { "vos_quest_reward_surprise", "a surprise" },
            { "vos_quest_reward_choose", "your choice of $1" },
            { "vos_quest_reward_choice", "a choice" },
            { "vos_quest_reward_something", "something" },
            { "vos_quest_reward_chance", "$1 ($2%)" },
            { "vos_quest_credit", "Quest by $1" },
        };
    }
}
