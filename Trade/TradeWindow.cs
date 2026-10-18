using System.Collections.Generic;
using BarrkUI.Configuration;
using SharedUI;
using UnityEngine;

namespace BarrkUI.Trading
{
    // The trade window: two columns, one per player, and two confirmations.
    //
    // ITEMS ARE ADDED BY DRAGGING, not by a picker. VikingOS already taught this gesture - the share box has
    // been "drag an item onto the gold box" since 0.4.1 - and a trade offer is the same physical act with a
    // different destination. A separate item-picker would be a second inventory UI, drawn over the real one,
    // listing the things already visible behind it.
    //
    // THE TWO SIDES ARE DRAWN DIFFERENTLY ON PURPOSE. Your column has remove buttons and theirs does not,
    // and neither column is editable once you have confirmed. What the partner's column shows is what THEY
    // told us they are offering; it is a claim, and it is only ever used to draw. What actually changes
    // hands is what the server received from them - see TradeRpc's header on why those are separate facts.
    //
    // THE CONFIRM BUTTON IS THE LOUD ONE. Everything about the layout is arranged so that the last thing
    // you do before goods move is read the other column and press a button that has changed colour.
    internal static class TradeWindow
    {
        public const string WindowId = "VikingOS_TradeWindow";

        private static readonly int GuiWindowId = "VikingOS_TradeWindow".GetStableHashCode();

        private static Rect _rect;
        private static bool _rectInitialised;
        private static Vector2 _committedPos = new Vector2(float.NaN, float.NaN);

        // Where an item can be dropped to add it to the offer, in SCREEN space. Read from Update as well as
        // OnGUI - by the same drag-release detection the share box uses - so it is the rect measured during
        // the draw pass rather than one recomputed outside an IMGUI pass, where style metrics are not
        // reliable. It is measured inside the GUI.Window callback and must therefore be unclipped before it
        // is stored; see the conversion in DrawTable for what happens when it is not.
        private static Rect _dropZone;

        public static bool IsOpen => TradeRpc.Busy;
        public static Rect DropZone => _dropZone;
        public static bool DropZoneKnown { get; private set; }

        // The whole window, for ChatOverhaulWindow.OverOwnChrome - a click anywhere on it must be recognised
        // as VikingOS chrome or Chat.Update's blanket defocus takes the chat window down underneath it.
        public static Rect PanelRect => IsOpen ? _rect : new Rect(0f, 0f, 0f, 0f);

        public static void ResetSession()
        {
            DropZoneKnown = false;
            _dropZone = new Rect(0f, 0f, 0f, 0f);
            UIFocus.SetWantsCursor(WindowId, false);
            UIFocus.SetBlocksGameInput(WindowId, false);
        }

        // ⚠️ THE SAME HOLE THE CHAT CHROME HAD, AND ON THE ONE WINDOW WHERE A STRAY CLICK COSTS MOST.
        //
        // Draw() claimed the cursor and nothing else, so every press on this window - including Confirm -
        // was also a press the game read: Player.TakeInput (decompile 17774) opens with Chat.HasFocus(),
        // this window never touched that gate, and unlike the chat strip it is routinely on screen with the
        // chat input not focused, so vanilla was not covering for it either. Swinging an axe while reading
        // a trade offer is the mild version; the loud one is a trade window that is over the world and a
        // player who is being hit while they read it.
        //
        // Raised from Update rather than from Draw for the reason ChatOverhaulWindow.PumpInputClaim gives
        // at length: Unity runs every Update before any OnGUI, so a token set while drawing is a token set
        // after the game has already asked. Unconditional while the window is up - it is never incidental,
        // it is only ever on screen because somebody opened it.
        public static void PumpInputClaim()
        {
            bool up = SessionState.IsLive && IsOpen;
            UIFocus.SetWantsCursor(WindowId, up);
            UIFocus.SetBlocksGameInput(WindowId, up);
        }

        // The window is dragged, remembered and clamped, which means it can legitimately be sitting behind
        // the inventory - and trading means having the inventory open, so that is where it usually is. This
        // is the way back: centre it, and write the new position through the same commit path a drag uses.
        public static void BringToFront()
        {
            Vector2 size = Size();

            _rectInitialised = true;
            _rect = new Rect((Screen.width - size.x) * 0.5f, (Screen.height - size.y) * 0.5f, size.x, size.y);

            ClampToScreen();
        }

        // ---- frame -------------------------------------------------------------------------------------

        public static void Draw()
        {
            if (!SessionState.IsLive || !IsOpen)
            {
                DropZoneKnown = false;
                UIFocus.SetWantsCursor(WindowId, false);
                UIFocus.SetBlocksGameInput(WindowId, false);
                return;
            }

            Configuration.ConfigManager.ApplyTheme();

            // A trade cannot be conducted with the mouse locked to the camera, and unlike the chat strip
            // this window is never incidental - it is only ever on screen because somebody asked for it.
            // Re-asserted here as well as in PumpInputClaim so the window's first painted frame already
            // has it, without waiting for the next Update.
            UIFocus.SetWantsCursor(WindowId, true);
            UIFocus.SetBlocksGameInput(WindowId, true);

            Vector2 size = Size();

            if (!_rectInitialised)
            {
                _rectInitialised = true;
                _rect = new Rect(ConfigManager.tradeWindowX.Value, ConfigManager.tradeWindowY.Value, size.x, size.y);
            }

            _rect.width = size.x;
            _rect.height = size.y;

            _rect = GUI.Window(GuiWindowId, _rect, DrawWindow, GUIContent.none, GUIStyle.none);

            ClampToScreen();
            CommitPositionIfSettled();
        }

        private static Vector2 Size()
        {
            return new Vector2(
                Mathf.Min(GiltFrameTheme.S(620f), Screen.width * 0.6f),
                Mathf.Min(GiltFrameTheme.S(480f), Screen.height * 0.7f));
        }

        // ⚠️ Same guard as LayoutMenu.ClampToScreen, for the same reason: a minimised screen reports 0,
        // Mathf.Clamp with min > max ALTERNATES rather than settling, and the settle gate below then
        // serialises the .cfg on every OnGUI pass. CHECK-ON-THIS.md §3 (2026-08-14).
        private static void ClampToScreen()
        {
            if (Screen.width < 1 || Screen.height < 1) return;

            float margin = GiltFrameTheme.S(28f);

            _rect.x = Mathf.Clamp(_rect.x, -_rect.width + margin, Screen.width - margin);
            _rect.y = Mathf.Clamp(_rect.y, 0f, Mathf.Max(0f, Screen.height - margin));
        }

        // Written once the mouse is released, never during the drag: ConfigEntry's setter rewrites the whole
        // .cfg on every assignment, which during a drag is a file write per frame.
        private static void CommitPositionIfSettled()
        {
            if (Input.GetMouseButton(0)) return;
            if (_committedPos.x == _rect.x && _committedPos.y == _rect.y) return;

            _committedPos = new Vector2(_rect.x, _rect.y);
            ConfigManager.tradeWindowX.Value = _rect.x;
            ConfigManager.tradeWindowY.Value = _rect.y;
        }

        private static void DrawWindow(int id)
        {
            // Cleared every pass and re-asserted only by DrawTable. The invite prompt and the settling
            // screen have no drop zone, and a rect left standing from the last frame that had one would go
            // on claiming released items - intercepting vanilla's drop-outside to call an AddToOffer that
            // refuses them, so the item neither joins the offer nor lands on the ground.
            DropZoneKnown = false;

            var win = new Rect(0f, 0f, _rect.width, _rect.height);

            GiltFrameTheme.DrawPanelFill(win);
            Skin.ValtimaTrim.DrawFrame(win);

            string title = TradeRpc.State == TradeRpc.Phase.Invited
                ? "TRADE REQUEST"
                : "TRADE — " + TradeRpc.PartnerName.ToUpperInvariant();

            GiltFrameTheme.DrawShadowed(
                new Rect(GiltFrameTheme.Band + 14f, GiltFrameTheme.Band + 8f,
                    win.width - GiltFrameTheme.Band * 2f - 28f, GiltFrameTheme.TitleHeight - 20f),
                title, GiltFrameTheme.Title);

            GUI.DragWindow(new Rect(0f, 0f, win.width, GiltFrameTheme.Band + GiltFrameTheme.TitleHeight));

            GiltFrameTheme.DrawRule(new Rect(GiltFrameTheme.Band + GiltFrameTheme.Pad,
                GiltFrameTheme.Band + GiltFrameTheme.TitleHeight - 12f,
                win.width - 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad), 1f));

            Rect body = GiltFrameTheme.Body(win);

            switch (TradeRpc.State)
            {
                case TradeRpc.Phase.Invited:
                    DrawInvitePrompt(body);
                    break;

                case TradeRpc.Phase.Inviting:
                    DrawWaiting(body, $"Waiting for {TradeRpc.PartnerName} to answer...");
                    break;

                case TradeRpc.Phase.Settling:
                    DrawWaiting(body, "Both sides confirmed. The server is holding the goods and completing the swap.");
                    break;

                default:
                    DrawTable(body, win);
                    break;
            }

            GiltFrameTheme.DrawShadowed(GiltFrameTheme.FooterLine(win), TradeRpc.Status, GiltFrameTheme.Footer);
        }

        // ---- the states ---------------------------------------------------------------------------------

        private static void DrawInvitePrompt(Rect body)
        {
            float rowH = GiltFrameTheme.S(30f);
            float gap = GiltFrameTheme.S(10f);

            GUI.Label(new Rect(body.x, body.y, body.width, rowH * 2f),
                $"{TradeRpc.PartnerName} wants to trade with you.", GiltFrameTheme.Header);

            float half = (body.width - gap) * 0.5f;
            float y = body.y + rowH * 2f + gap;

            if (GUI.Button(new Rect(body.x, y, half, rowH), "Accept", GiltFrameTheme.Primary))
            {
                TradeRpc.AcceptInvite();
            }

            if (GUI.Button(new Rect(body.x + half + gap, y, half, rowH), "Decline", GiltFrameTheme.Button))
            {
                TradeRpc.DeclineInvite();
            }
        }

        private static void DrawWaiting(Rect body, string message)
        {
            float rowH = GiltFrameTheme.S(30f);

            GUI.Label(new Rect(body.x, body.y, body.width, body.height - rowH * 2f), message, GiltFrameTheme.Note);

            // No cancel button while settling: TradeRpc.Cancel refuses at that point anyway, and a button
            // that visibly does nothing is worse than no button.
            if (TradeRpc.State != TradeRpc.Phase.Inviting) return;

            if (GUI.Button(new Rect(body.x, body.yMax - rowH, body.width, rowH), "Cancel", GiltFrameTheme.Button))
            {
                TradeRpc.Cancel("changed their mind");
            }
        }

        private static void DrawTable(Rect body, Rect win)
        {
            float rowH = GiltFrameTheme.S(26f);
            float gap = GiltFrameTheme.S(10f);
            float headerH = GiltFrameTheme.S(22f);
            float buttonRowH = GiltFrameTheme.S(30f);

            float half = (body.width - gap) * 0.5f;
            float listTop = body.y + headerH + GiltFrameTheme.S(4f);
            float listH = body.height - headerH - buttonRowH * 2f - gap * 3f;

            // ---- your side -----------------------------------------------------------------------------
            var mine = new Rect(body.x, body.y, half, headerH);
            GiltFrameTheme.DrawShadowed(mine, MyReadyMark() + "YOU OFFER", GiltFrameTheme.Header);

            var myList = new Rect(body.x, listTop, half, listH);
            GiltFrameTheme.DrawInset(myList);
            DrawMyOffer(myList, rowH);

            // The drop zone is the whole of your column: anywhere in the box you are looking at while
            // holding an item is somewhere it is reasonable to let go.
            //
            // ⚠️ CONVERTED TO SCREEN SPACE, AND THAT CONVERSION IS THE WHOLE FEATURE. Everything in this
            // method is measured inside the GUI.Window callback, so its origin is the WINDOW's top-left,
            // not the screen's. The only reader is ChatOverhaulWindow.ActionFor, which tests it against
            // GuiMousePosition() - a screen-space point - from a Harmony prefix on InventoryGui's
            // OnDropOutside, i.e. outside the IMGUI pass entirely, where no group offset is in effect.
            // Stored raw, the rect claimed a patch of the SCREEN's top-left corner instead of the column,
            // so a drop onto "YOU OFFER" matched nothing, the prefix declined the click, and vanilla threw
            // the item on the ground - which is exactly the bug the share box had before 0.5.2.
            // GUIToScreenRect is the conversion rather than adding _rect.x/_rect.y by hand because it
            // unwinds the whole clip stack, so it stays correct if this window ever nests a group.
            _dropZone = GUIUtility.GUIToScreenRect(myList);
            DropZoneKnown = true;

            // ---- their side ----------------------------------------------------------------------------
            var theirs = new Rect(body.x + half + gap, body.y, half, headerH);
            GiltFrameTheme.DrawShadowed(theirs, TheirReadyMark() + TradeRpc.PartnerName.ToUpperInvariant() + " OFFERS",
                GiltFrameTheme.Header);

            var theirList = new Rect(body.x + half + gap, listTop, half, listH);
            GiltFrameTheme.DrawInset(theirList);
            DrawTheirOffer(theirList, rowH);

            // ---- confirmations -------------------------------------------------------------------------
            float y = listTop + listH + gap;

            string confirmLabel = TradeRpc.MyReady ? "✔ Confirmed — click to withdraw" : "Confirm this trade";
            GUIStyle confirmStyle = TradeRpc.MyReady ? GiltFrameTheme.Primary : GiltFrameTheme.Button;

            if (GUI.Button(new Rect(body.x, y, body.width, buttonRowH), confirmLabel, confirmStyle))
            {
                TradeRpc.SetReady(!TradeRpc.MyReady);
            }

            y += buttonRowH + gap;

            if (GUI.Button(new Rect(body.x, y, body.width, buttonRowH), "Cancel trade", GiltFrameTheme.Button))
            {
                TradeRpc.Cancel("cancelled");
            }
        }

        private static string MyReadyMark() => TradeRpc.MyReady ? "✔  " : "";
        private static string TheirReadyMark() => TradeRpc.TheirReady ? "✔  " : "";

        private static void DrawMyOffer(Rect area, float rowH)
        {
            var inner = new Rect(area.x + 4f, area.y + 4f, area.width - 8f, area.height - 8f);

            GUILayout.BeginArea(inner);

            if (TradeRpc.MyOffer.Count == 0)
            {
                GUILayout.Label(CarryingItem()
                        ? "Release here to offer it"
                        : "Drag items here from your inventory",
                    GiltFrameTheme.Note);
            }

            for (int i = 0; i < TradeRpc.MyOffer.Count; i++)
            {
                GUILayout.BeginHorizontal();

                GUILayout.Label(TradeRpc.MyOffer[i].DisplayName(), GiltFrameTheme.Value, GUILayout.Height(rowH));

                // Removing is blocked while you have confirmed, because a confirmation you can edit around
                // is not a confirmation. Withdraw first - the button above says so.
                GUI.enabled = !TradeRpc.MyReady;

                if (GUILayout.Button("×", GiltFrameTheme.Button, GUILayout.Width(GiltFrameTheme.S(26f)), GUILayout.Height(rowH)))
                {
                    TradeRpc.RemoveFromOffer(i);
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                    break;
                }

                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            GUILayout.EndArea();

            // Drawn last so it sits over the list, and only while something is actually in hand.
            if (CarryingItem() && area.Contains(GuiMouse())) GiltFrameTheme.DrawSelection(area);
        }

        private static void DrawTheirOffer(Rect area, float rowH)
        {
            var inner = new Rect(area.x + 4f, area.y + 4f, area.width - 8f, area.height - 8f);

            GUILayout.BeginArea(inner);

            List<TradeItem> offer = TradeRpc.TheirOffer;

            if (offer.Count == 0)
            {
                GUILayout.Label("Nothing offered yet.", GiltFrameTheme.Note);
            }

            for (int i = 0; i < offer.Count; i++)
            {
                GUILayout.Label(offer[i].DisplayName(), GiltFrameTheme.Value, GUILayout.Height(rowH));
            }

            GUILayout.EndArea();
        }

        private static bool CarryingItem()
        {
            InventoryGui gui = InventoryGui.instance;
            return gui != null && gui.m_dragGo != null;
        }

        // IMGUI's y axis grows downward and Input.mousePosition's grows upward.
        private static Vector2 GuiMouse()
        {
            return new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        }
    }
}
