using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        // The trade window (Trade/TradeWindow.cs), the status lines of a trade (Trade/TradeRpc.cs) and the trade item names.
        //
        // vos_trade_*       composed and shown on the same client: VosText.L.
        // vos_wire_trade_*  composed on one client and shown on ANOTHER (the reason a trade was cancelled): the sender puts the
        //                   ENGLISH sentence on the wire (VosText.En), the receiver shows VosText.FromWire of it. They read in the
        //                   voice of the player who cancelled ("your inventory has no room ...") and are shown as "<name> cancelled:
        //                   <reason>" on the partner's screen, so a translation should keep that voice. The server composes no text
        //                   (TradeEscrow has only log lines, which stay English).
        internal static readonly Dictionary<string, string> Trade = new Dictionary<string, string>
        {
            // window titles
            { "vos_trade_title_request", "TRADE REQUEST" },
            { "vos_trade_title", "TRADE — $1" },

            // the invite and the waiting screens
            { "vos_trade_invite_text", "$1 wants to trade with you." },
            { "vos_trade_waiting", "Waiting for $1 to answer..." },
            { "vos_trade_settling", "Both sides confirmed. The server is holding the goods and completing the swap." },

            // buttons (the Decline / Cancel / Cancel trade words are also the window's Close button, labelled for the phase)
            { "vos_trade_accept", "Accept" },
            { "vos_trade_accept_tip", "Accept the request. You both then put items on the table and confirm." },
            { "vos_trade_decline", "Decline" },
            { "vos_trade_cancel", "Cancel" },
            { "vos_trade_cancel_trade", "Cancel trade" },
            { "vos_trade_confirm", "Confirm this trade" },
            { "vos_trade_confirm_tip", "Say you are happy with both offers. The swap happens once you have both confirmed. Changing either offer clears both confirmations." },
            { "vos_trade_confirmed", "✔ Confirmed — click to withdraw" },
            { "vos_trade_confirmed_tip", "Take your confirmation back, so you can change your offer." },

            // the two columns
            { "vos_trade_you_offer", "YOU OFFER" },
            { "vos_trade_you_offer_tip", "What you are putting on the table. Drag items here from your inventory." },
            { "vos_trade_they_offer", "$1 OFFERS" },
            { "vos_trade_they_offer_tip", "What the other player says they are offering. You cannot change it." },
            { "vos_trade_hint_release", "Release here to offer it" },
            { "vos_trade_hint_drag", "Drag items here from your inventory" },
            { "vos_trade_nothing_yet", "Nothing offered yet." },
            { "vos_trade_remove_tip", "Take this item back out of your offer." },
            { "vos_trade_remove_locked_tip", "Withdraw your confirmation first, then you can change your offer." },
            { "vos_trade_unknown_here", "$1  (unknown here)" },

            // footers (what Esc does in each phase)
            { "vos_trade_footer_invite", "Esc declines · drag by any empty part to move" },
            { "vos_trade_footer_wait", "Esc cancels the request · drag by any empty part to move" },
            { "vos_trade_footer_live", "Esc cancels the trade · drag by any empty part to move" },
            { "vos_trade_footer_settling", "Esc hides this window; the swap carries on · drag by any empty part to move" },

            // status lines (the line under the offers)
            { "vos_trade_already", "You are already in a trade." },
            { "vos_trade_asked", "Asked $1 to trade..." },
            { "vos_trade_trading_with", "Trading with $1." },
            { "vos_trade_wants", "$1 wants to trade." },
            { "vos_trade_declined", "Declined." },
            { "vos_trade_they_declined", "$1 declined." },
            { "vos_trade_too_late", "Too late to cancel - the server has both sides and is completing the swap." },
            { "vos_trade_cancelled", "Trade cancelled." },
            { "vos_trade_cancelled_why", "Trade cancelled: $1" },
            { "vos_trade_partner_cancelled", "$1 cancelled: $2" },
            { "vos_trade_no_prefab", "That item cannot be traded - it has no prefab to identify it by." },
            { "vos_trade_full", "That is as much as one trade will carry." },
            { "vos_trade_already_on_table", "That one is already on the table." },
            { "vos_trade_they_changed", "They changed their offer - confirm again." },
            { "vos_trade_swapping", "Both confirmed - the server is completing the swap." },
            { "vos_trade_disconnected", "$1 disconnected - the trade was called off. Nothing left your inventory." },
            { "vos_trade_dropped", "$1 dropped just before the swap. Nothing left your inventory." },
            { "vos_trade_complete", "Trade complete." },
            { "vos_trade_left_world", "left the world" },
            { "vos_trade_damaged", "A trade delivery arrived damaged and was left with the server. Report this." },
            { "vos_trade_missing_held", "A trade contained \"$1\", which does not exist on your client. It is still held by the server." },
            { "vos_trade_returned_one", "Returned to you: $1 item from a trade that did not complete." },
            { "vos_trade_returned_many", "Returned to you: $1 items from a trade that did not complete." },
            { "vos_trade_received_one", "Received $1 item from $2." },
            { "vos_trade_received_many", "Received $1 items from $2." },
            { "vos_trade_someone", "someone" },

            // the reasons a trade was cancelled: composed on the cancelling player's client, shown on the partner's
            { "vos_wire_trade_why_cancelled", "cancelled" },
            { "vos_wire_trade_why_changed_mind", "changed their mind" },
            { "vos_wire_trade_why_no_inventory", "no inventory" },
            { "vos_wire_trade_why_item_gone", "one of your items is no longer in your inventory" },
            { "vos_wire_trade_why_missing_item", "\"$1\" does not exist on your client - you may be missing a mod they have" },
            { "vos_wire_trade_why_no_room", "your inventory has no room for what they are offering" },
            { "vos_wire_trade_why_unreadable", "their offer could not be read" },

            // what the bottom-right button does in each phase (its tooltip): closing a trade window is never only closing it
            { "vos_trade_close_tip_decline", "Turn the request down. Esc does the same." },
            { "vos_trade_close_tip_cancel", "Take your request back. Esc does the same." },
            { "vos_trade_close_tip_cancel_trade", "Call the trade off: nothing leaves either inventory. Esc does the same." },
            { "vos_trade_close_tip_settling", "Hide this window. The trade is already being settled and carries on without it." },
        };
    }
}
