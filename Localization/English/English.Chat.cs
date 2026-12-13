using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        // The chat: the button strip, the share box, the emoji / GIF / player lists, the hover cards, the whisper and share lines
        // (Chat\*.cs, Compat\KgChatOverride.cs). Keys vos_chat_*; the two vos_wire_chat_* keys are English on the wire.
        // Left in English on purpose (see the report): the emoji shortcodes, the transcript and outbox files, the console
        // commands and developer checks, KLIPY's required placeholder "Search KLIPY" (a literal in GifKlipy.cs), and every
        // log line.
        internal static readonly Dictionary<string, string> Chat = new Dictionary<string, string>
        {
            // ---- the button strip docked to the chat box (ChatOverhaulWindow) ----
            { "vos_chat_strip_title", "BARRKCHAT" },
            { "vos_chat_shout_on", "Shout: ON" },
            { "vos_chat_shout_off", "Shout: OFF" },
            { "vos_chat_emoji", "☺ Emoji" },
            { "vos_chat_emoji_shown", "☺ Emoji: shown" },
            { "vos_chat_gif", "GIF" },
            { "vos_chat_gif_shown", "GIF: shown" },
            { "vos_chat_whisper", "Whisper" },
            { "vos_chat_reply", "↩ Reply" },
            { "vos_chat_trade", "⇄ Trade" },
            { "vos_chat_trading", "⇄ Trading: $1" },
            { "vos_chat_move_hint", "Drag the gold frame to move\nMouse wheel here to scale" },
            { "vos_chat_picker_whisper", "WHISPER TO" },
            { "vos_chat_picker_trade", "TRADE WITH" },

            // tooltips of the strip's buttons
            // the Guilds / Groups lock (only drawn when one of those mods is installed)
            { "vos_chat_lock", "Lock" },
            { "vos_chat_lock_guild", "Guild" },
            { "vos_chat_lock_group", "Group" },
            { "vos_chat_lock_tip", "Keep what you type going to your guild or group chat. Click again for the next one, then back to normal chat." },
            { "vos_chat_lock_tip_guild", "Locked to guild chat: everything you type goes to your guild. Click for the next channel, or back to normal chat." },
            { "vos_chat_lock_tip_group", "Locked to group chat: everything you type goes to your group. Click to go back to normal chat." },
            { "vos_chat_lock_tip_none", "Join a guild or a group to lock your chat to it." },
            { "vos_chat_shout_tip", "When on, everything you type goes out as a shout that every player hears. Click to switch it on or off." },

            // the hidden shout beside Shout (HiddenShout): a short pair for the button, three tips
            { "vos_chat_hide_off", "Hide Pin" },
            { "vos_chat_hide_on", "Pin Hidden" },
            { "vos_chat_hide_tip", "Shout without a pin: other players read your shouts in chat, but their map does not show where you are. Click to switch it on." },
            { "vos_chat_hide_tip_on", "Your shouts carry no position: no pin on anyone's map. Sharing your position on the map still shows you. Click to switch it off." },
            { "vos_chat_hide_tip_refused", "This server does not allow hidden shouts: your shouts show where you are on the map." },
            { "vos_chat_emoji_tip", "Open the emoji list and click one to add it to your message. You can also type :name: yourself." },
            { "vos_chat_gif_tip", "Search for a GIF and send it to chat. You can also type /gif and some words." },
            { "vos_chat_whisper_tip", "Pick a player and send them a private message. You can also type /w and their name." },
            { "vos_chat_reply_tip", "Answer the last player who whispered to you. It works once someone has." },
            { "vos_chat_trade_tip", "Pick a player to start a trade with. You can also type /trade and their name." },
            { "vos_chat_trading_tip", "A trade is under way. Click to bring its window back to the middle of the screen." },
            { "vos_chat_grip_tip", "Drag to move the chat window. Roll the mouse wheel over the buttons to make it bigger or smaller." },

            // ---- the share box that opens with the inventory ----
            { "vos_chat_share_title", "SHARE ITEM" },
            { "vos_chat_share_release", "Release to share" },
            { "vos_chat_share_drag", "Drag an item\nhere to share" },

            // ---- the three lists (emoji, GIF, player): shared words ----
            { "vos_chat_picker_close_tip", "Close this list. Esc does the same." },
            { "vos_chat_picker_footer", "Esc closes" },

            // ---- the emoji list ----
            { "vos_chat_emoji_header", "$1 EMOJI - CLICK TO CHAT ONE" },
            { "vos_chat_emoji_hint", "type  :name:  in chat by hand, or click" },
            { "vos_chat_emoji_named_animated", ":$1:   (animated)" },

            // ---- the player list ----
            { "vos_chat_players_header", "$1  ($2)" },
            { "vos_chat_players_none", "Nobody else is on this server right now." },

            // ---- the GIF list ----
            { "vos_chat_gif_title", "GIF SEARCH" },
            { "vos_chat_gif_title_loading", "GIF SEARCH - searching..." },
            { "vos_chat_gif_title_trending", "TRENDING GIFS" },
            { "vos_chat_gif_title_for", "GIFS FOR \"$1\"" },
            { "vos_chat_gif_searching", "searching..." },
            { "vos_chat_gif_none", "No GIFs found - try other words." },
            { "vos_chat_gif_hint", "type after /gif to search  -  click a GIF to send it" },
            { "vos_chat_gif_powered", "Powered by $1" },
            { "vos_chat_gif_more", "More" },
            { "vos_chat_gif_more_tip", "Load more GIFs." },
            { "vos_chat_gif_field_tip", "This shows what you type after /gif in the chat box. Type there to search." },
            { "vos_chat_gif_setup", "GIF search needs a free KLIPY API key.\n\n1.  Sign up at partner.klipy.com and create an app (Partner Panel > API Keys).\n2.  Paste the key into  Configuration Manager > VikingOS > 5 - Chat > GIF Search API Key.\n\nThe key stays on your machine and is only used to search KLIPY. Other players see the GIFs you send without needing a key of their own." },
            { "vos_chat_gif_open_site", "Open $1" },
            { "vos_chat_gif_open_site_tip", "Opens $1 in your web browser." },

            // the GIF list's status line when a search fails ($1 is KLIPY's own words, an HTTP status, or a technical detail)
            { "vos_chat_gif_err_nokey", "No KLIPY API key is set." },
            { "vos_chat_gif_err_unexpected", "KLIPY sent something unexpected ($1)." },
            { "vos_chat_gif_err_builtin_key", "KLIPY did not accept the GIF key that comes with VikingOS. Put your own free key in GIF Search API Key (see the README)." },
            { "vos_chat_gif_err_key", "KLIPY did not accept the API key. Check GIF Search API Key in the settings." },
            { "vos_chat_gif_err_allowance", "The shared GIF allowance for this hour is used up - try again later, or put your own free key in GIF Search API Key." },
            { "vos_chat_gif_err_rate", "Too many searches just now - wait a moment and try again." },
            { "vos_chat_gif_err_says", "KLIPY says: $1" },
            { "vos_chat_gif_err_notfound", "KLIPY could not find that." },
            { "vos_chat_gif_err_server", "KLIPY is having trouble right now." },
            { "vos_chat_gif_err_reach", "Could not reach KLIPY ($1)." },

            // sending a GIF (the refusal shows in the GIF list's status line; the server-off line is also a chat line)
            { "vos_chat_gif_server_off", "This server has turned GIF sharing off." },
            { "vos_chat_gif_no_address", "That GIF has no usable address." },
            { "vos_chat_gif_no_world", "Not in a world yet." },
            { "vos_chat_gif_cooldown", "Easy - one GIF every couple of seconds." },
            { "vos_chat_gif_send_failed", "Something went wrong sending that." },

            // ---- hover cards (the GIF / emote picture popup) ----
            { "vos_chat_media_unavailable", "GIF unavailable" },
            { "vos_chat_media_loading", "loading..." },
            { "vos_chat_media_via", "via $1" },

            // ---- chat lines the mod writes for this player only ----
            { "vos_chat_whisper_tag_out", "[you → $1]" },
            { "vos_chat_whisper_tag_in", "[$1 → you]" },
            { "vos_chat_someone", "someone" },
            { "vos_chat_whisper_usage", "Usage: /w <player> <message>   ·   /r <message> replies to the last whisper you got." },
            { "vos_chat_whisper_no_player", "No player called \"$1\" is online. Whisper reaches players on this server only." },
            { "vos_chat_whisper_say_something", "Say something to $1." },
            { "vos_chat_whisper_unreachable", "That player cannot be reached." },
            { "vos_chat_whisper_failed", "That whisper could not be sent." },
            { "vos_chat_reply_nobody", "Nobody has whispered you yet, so there is nobody to reply to." },
            { "vos_chat_reply_usage", "Usage: /r <message>   ·   replies to $1." },
            { "vos_chat_no_player_online", "No player called \"$1\" is online." },
            { "vos_chat_trade_needs_chat", "Type /trade <player name> - the player list needs VikingOS chat, which this server has switched off." },
            { "vos_chat_shared_item", "[shared item]" },

            // ---- text that travels to other players: English on the wire, shown in the receiver's language ----
            // "shared <link>": sent by ItemShareRpc.Send (VosText.En), shown by ItemShareRpc.RPC_ChatItem (VosText.FromWire).
            // "sent a GIF <link>": sent by GifShareRpc.Send (VosText.En); the receiver ignores what was sent and builds the
            // line itself in its own language (GifShareRpc.RPC_ChatGif, VosText.L).
            { "vos_wire_chat_shared", "shared $1" },
            { "vos_wire_chat_gif_sent", "sent a GIF $1" },
        };
    }
}
