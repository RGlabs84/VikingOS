using System;
using System.Collections.Generic;
using System.Reflection;
using BarrkUI.Configuration;
using BarrkUI.UI;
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
    //
    // MENUS SCHEMA V2 (0.11.4). The window is a UI.VosWindow, registered with UI.VosWindows as "VikingOS.Trade": modal, and
    // WITH the inventory (trading means having the inventory open - that is where the items are dragged from - so the registry
    // must not shut this window when the inventory is up). The frame, the drag by any empty part, the saved place, the screen
    // clamp, the Esc, the cursor and input claims, the pause-menu gate and the tooltips are the foundation's.
    //
    // CLOSING THIS WINDOW MID-TRADE IS CANCELLING THE TRADE, because the window is the trade: there is no trade without it, and
    // a window that closed while the session lived on would hold the partner waiting on a table nobody can see. So the registered
    // close, the Close button, Esc, a vanilla menu or the map opening, and rule 12 (the player died, a cutscene began) all end in
    // CloseAndCancel, which is what the old Cancel buttons did, and nothing else. The one exception is the settling screen: the
    // goods are with the server by then and there is nothing to cancel, so there it only hides the window (see CloseAndCancel).
    //
    // ANOTHER WINDOW OPENING NEVER CLOSES IT: it registers with holds: true, so the registry shuts the newcomer instead (rule 10
    // still holds - one at a time - and it is the trade that stays).
    internal static class TradeWindow
    {
        public const string WindowId = "VikingOS.Trade";

        // Where the window opens: the entries hold PIXELS (default 320, 180 - the place the window has always opened at), -1
        // would mean centred, so no legacyFractions.
        private static readonly VosWindow Win = new VosWindow(WindowId, DesignSize,
            () => ConfigManager.tradeWindowX, () => ConfigManager.tradeWindowY);

        static TradeWindow()
        {
            VosWindows.Register(WindowId, () => IsOpen, CloseAndCancel, modal: true, withInventory: true, holds: true);
        }

        // Only while the trade is in its settling phase: the player closed the window, the swap goes on without it.
        private static bool _hidden;

        // Where an item can be dropped to add it to the offer, in SCREEN space. Read from Update as well as
        // OnGUI - by the same drag-release detection the share box uses - so it is the rect measured during
        // the draw pass rather than one recomputed outside an IMGUI pass, where style metrics are not
        // reliable. It is measured inside the window's callback and must therefore be unclipped before it
        // is stored; see PublishDropZone for what happens when it is not.
        private static Rect _dropZone;

        public static bool IsOpen => Win.IsOpen && TradeRpc.Busy && !_hidden;
        public static Rect DropZone => _dropZone;
        public static bool DropZoneKnown { get; private set; }

        // The whole window, for ChatOverhaulWindow.OverOwnChrome - a click anywhere on it must be recognised
        // as VikingOS chrome or Chat.Update's blanket defocus takes the chat window down underneath it.
        public static Rect PanelRect => IsOpen ? Win.Rect : new Rect(0f, 0f, 0f, 0f);

        // For the test driver: the window object (its Rect, IsOpen) - the registry id is WindowId.
        internal static VosWindow Window => Win;

        public static void ResetSession()
        {
            DropZoneKnown = false;
            _dropZone = new Rect(0f, 0f, 0f, 0f);
            _hidden = false;
            Win.Close();
        }

        // From Plugin.Update, every frame on a client. The cursor and input claims this used to raise are the registry's now
        // (UI.VosWindows.Tick); what is left is keeping the window in step with the trade, and rule 12.
        public static void PumpInputClaim()
        {
            CheckTarget();
            Sync();
        }

        // Rule 12: the window closes when what it is about goes. The partner leaving is already the trade's own: TradeRpc's
        // heartbeat (the peer list, and six seconds of silence) resets the session, and the window follows the session. TRADES
        // HAVE NO DISTANCE RULE - two players can be anywhere in the world - so none is invented here. What was missing is the
        // local player: dead, gone, or in a cutscene, the table is not something they can be standing at.
        private static void CheckTarget()
        {
            if (!TradeRpc.Busy) return;

            Player me = Player.m_localPlayer;
            if (me == null || me.IsDead() || me.InCutscene()) CloseAndCancel();
        }

        // The window follows the trade: open while there is one (and it has not been hidden for its settling), closed otherwise.
        //
        // An invite that arrives while the pause menu or the map is up WAITS (the state stays Invited, nothing is sent) and the window
        // comes up when they go. Opened under them, the registry would shut it on the spot (rule 9), and a trade window shut is a trade
        // cancelled: the inviter would be told "declined" by a player who never saw the request.
        private static void Sync()
        {
            if (TradeRpc.State != TradeRpc.Phase.Settling) _hidden = false;

            bool want = SessionState.IsLive && TradeRpc.Busy && !_hidden;
            if (want && !Win.IsOpen)
            {
                if (!VanillaMenuUp()) Win.Open();
            }
            else if (!want && Win.IsOpen)
            {
                Win.Close();
            }
        }

        // The live state, as UI.VosWindows.Tick reads it: IsVisible() and IsOpen() stay true for a couple of frames after a menu or the map
        // closes (rule 9's note).
        private static bool VanillaMenuUp()
        {
            try
            {
                bool menu = Menu.instance != null && Menu.IsActive();
                bool map = Minimap.instance != null && Minimap.instance.m_mode == Minimap.MapMode.Large;
                return menu || map;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // THE WINDOW'S CLOSE, which is every way out of it: what each phase's old button did, and exactly once.
        //
        //   Invited    -> DeclineInvite   (the partner is told "no" rather than left waiting)
        //   Inviting   -> Cancel          (the request is withdrawn)
        //   Open       -> Cancel          (nothing has left either inventory yet: goods only move in TradeRpc.Settle, and
        //                                  Settle runs inside the same frame step that moves the state to Settling, so a close
        //                                  can never land between "items taken out" and "state says so")
        //   Settling   -> hide only       (Cancel refuses at this point by design; the escrow completes or refunds)
        //
        // Safe to call twice, or from the registry and a button in one frame: the first call leaves the state Idle (or the window
        // hidden) and the rest find nothing to do.
        internal static void CloseAndCancel()
        {
            switch (TradeRpc.State)
            {
                case TradeRpc.Phase.Invited:
                    TradeRpc.DeclineInvite();
                    break;

                case TradeRpc.Phase.Inviting:
                    TradeRpc.Cancel("vos_wire_trade_why_changed_mind");
                    break;

                case TradeRpc.Phase.Open:
                    TradeRpc.Cancel("vos_wire_trade_why_cancelled");
                    break;

                case TradeRpc.Phase.Settling:
                    _hidden = true;
                    break;
            }

            if (!TradeRpc.Busy || _hidden)
            {
                DropZoneKnown = false;
                Win.Close();
            }
        }

        // The window is dragged, remembered and kept on the screen, but it can still be sitting somewhere awkward. This is the way
        // back: centred, and the new place saved in place of the old one (-1 is "centred" for the entries).
        public static void BringToFront()
        {
            // Not under the pause menu or the map: the registry would shut it at once, and that is a cancelled trade (see Sync).
            if (!TradeRpc.Busy || VanillaMenuUp()) return;

            _hidden = false;
            Win.Close();

            if (ConfigManager.tradeWindowX != null) ConfigManager.tradeWindowX.Value = -1f;
            if (ConfigManager.tradeWindowY != null) ConfigManager.tradeWindowY.Value = -1f;

            if (SessionState.IsLive) Win.Open();
        }

        // ---- frame -------------------------------------------------------------------------------------

        private static readonly Action HeaderCallback = DrawHeader;
        private static readonly Action BodyCallback = DrawBody;
        private static readonly Action ButtonsCallback = DrawButtons;

        public static void Draw()
        {
            Sync();

            if (!Win.IsOpen)
            {
                DropZoneKnown = false;
                return;
            }

            Configuration.ConfigManager.ApplyTheme();

            TradeRpc.Phase phase = TradeRpc.State;

            string title = phase == TradeRpc.Phase.Invited
                ? VosText.L("vos_trade_title_request")
                : VosText.L("vos_trade_title", TradeRpc.PartnerName.ToUpperInvariant());

            // The bottom-right button is the window's own way out, so it says what leaving DOES in this phase.
            string closeKey;
            string closeTipKey;   // what closing does in this phase: the Close button's tooltip
            string footerKey;
            switch (phase)
            {
                case TradeRpc.Phase.Invited:
                    closeKey = "vos_trade_decline";
                    closeTipKey = "vos_trade_close_tip_decline";
                    footerKey = "vos_trade_footer_invite";
                    break;

                case TradeRpc.Phase.Inviting:
                    closeKey = "vos_trade_cancel";
                    closeTipKey = "vos_trade_close_tip_cancel";
                    footerKey = "vos_trade_footer_wait";
                    break;

                case TradeRpc.Phase.Settling:
                    closeKey = "vos_ui_close";
                    closeTipKey = "vos_trade_close_tip_settling";
                    footerKey = "vos_trade_footer_settling";
                    break;

                default:
                    closeKey = "vos_trade_cancel_trade";
                    closeTipKey = "vos_trade_close_tip_cancel_trade";
                    footerKey = "vos_trade_footer_live";
                    break;
            }

            // Close is read the pass AFTER it was clicked and acted on here, after Draw has returned (rule 10b).
            if (Win.Draw(title, HeaderCallback, BodyCallback, TradeRpc.Status, ButtonsCallback, closeKey, footerKey, closeTipKey))
            {
                CloseAndCancel();
            }
        }

        private static Vector2 DesignSize()
        {
            return new Vector2(
                Mathf.Min(GiltFrameTheme.S(620f), Screen.width * 0.6f),
                Mathf.Min(GiltFrameTheme.S(480f), Screen.height * 0.7f));
        }

        // The width the body's content may use: the body area inside the frame, less the gutter the scroll bar takes when the
        // body is taller than the window. Measured from the window's own size so the Layout pass (which cannot ask the layout
        // for a width) and the Repaint pass agree.
        private static float ContentWidth()
        {
            Rect body = GiltFrameTheme.Body(new Rect(0f, 0f, Win.Rect.width, Win.Rect.height));
            float gutter = Mathf.Max(GiltFrameTheme.S(18f), GUI.skin.verticalScrollbar.fixedWidth + 2f);
            return Mathf.Max(GiltFrameTheme.S(120f), body.width - gutter);
        }

        // ---- the header, the body and the buttons --------------------------------------------------------

        // The column headings stay where they are while the offers scroll under them, so who has confirmed is always in sight.
        private static void DrawHeader()
        {
            if (!TradeRpc.Busy || TradeRpc.State != TradeRpc.Phase.Open) return;

            float gap = GiltFrameTheme.S(10f);
            float half = Mathf.Floor((ContentWidth() - gap) * 0.5f);

            GUILayout.BeginHorizontal();
            GUILayout.Label(
                VosWindow.Tip(MyReadyMark() + VosText.L("vos_trade_you_offer"), VosText.L("vos_trade_you_offer_tip")),
                GiltFrameTheme.Header, GUILayout.Width(half));
            GUILayout.Space(gap);
            GUILayout.Label(
                VosWindow.Tip(TheirReadyMark() + VosText.L("vos_trade_they_offer", TradeRpc.PartnerName.ToUpperInvariant()), VosText.L("vos_trade_they_offer_tip")),
                GiltFrameTheme.Header, GUILayout.Width(half));
            GUILayout.EndHorizontal();
            GUILayout.Space(GiltFrameTheme.S(4f));
        }

        private static void DrawBody()
        {
            if (!TradeRpc.Busy || _hidden) return;

            bool repaint = Event.current.type == EventType.Repaint;

            switch (TradeRpc.State)
            {
                case TradeRpc.Phase.Invited:
                    // The invite and the waiting screens have no drop zone, and a rect left standing from the last frame that had
                    // one would go on claiming released items - intercepting vanilla's drop-outside to call an AddToOffer that
                    // refuses them, so the item neither joins the offer nor lands on the ground.
                    if (repaint) DropZoneKnown = false;
                    GUILayout.Label(VosText.L("vos_trade_invite_text", TradeRpc.PartnerName), WrappedHeader());
                    break;

                case TradeRpc.Phase.Inviting:
                    if (repaint) DropZoneKnown = false;
                    GUILayout.Label(VosText.L("vos_trade_waiting", TradeRpc.PartnerName), GiltFrameTheme.Note);
                    break;

                case TradeRpc.Phase.Settling:
                    if (repaint) DropZoneKnown = false;
                    GUILayout.Label(VosText.L("vos_trade_settling"), GiltFrameTheme.Note);
                    break;

                case TradeRpc.Phase.Open:
                    DrawTable(repaint);
                    break;
            }
        }

        // Accept and the confirmation live here; the way OUT (Decline, Cancel, Cancel trade) is the Close button at the right,
        // labelled for the phase (Draw's closeKey), so there are never two buttons that do the same thing.
        private static void DrawButtons()
        {
            if (!TradeRpc.Busy || _hidden) return;

            switch (TradeRpc.State)
            {
                case TradeRpc.Phase.Invited:
                    if (SizedButton(VosText.L("vos_trade_accept"), VosText.L("vos_trade_accept_tip"), GiltFrameTheme.Primary))
                    {
                        Win.Queue(TradeRpc.AcceptInvite);
                    }
                    break;

                case TradeRpc.Phase.Open:
                    bool ready = TradeRpc.MyReady;
                    string label = ready ? VosText.L("vos_trade_confirmed") : VosText.L("vos_trade_confirm");
                    string tip = ready ? VosText.L("vos_trade_confirmed_tip") : VosText.L("vos_trade_confirm_tip");

                    if (SizedButton(label, tip, ready ? GiltFrameTheme.Primary : GiltFrameTheme.Button))
                    {
                        Win.Queue(() => TradeRpc.SetReady(!ready));
                    }
                    break;
            }
        }

        // A button as wide as its own words need (a German or Russian label is longer), never narrower than the Close button.
        private static bool SizedButton(string text, string tip, GUIStyle style)
        {
            var content = new GUIContent(text, tip);
            float width = Mathf.Max(GiltFrameTheme.S(140f), style.CalcSize(content).x + 16f);
            return GUILayout.Button(content, style, GUILayout.Width(width));
        }

        // The invite line wraps (the theme's header style does not), so a long name or a longer language stays inside the window.
        private static GUIStyle _wrapHeader;
        private static GUIStyle _wrapHeaderFrom;

        private static GUIStyle WrappedHeader()
        {
            if (_wrapHeader == null || !ReferenceEquals(_wrapHeaderFrom, GiltFrameTheme.Header))
            {
                _wrapHeaderFrom = GiltFrameTheme.Header;
                _wrapHeader = new GUIStyle(GiltFrameTheme.Header) { wordWrap = true };
            }
            return _wrapHeader;
        }

        // ---- the table -----------------------------------------------------------------------------------

        // Both offers side by side in the scrolling body. Drawn in explicit rectangles inside ONE reserved layout rect, so the
        // control list is the same in every pass (rule 11) and a row can be added or taken away with no layout to fight; the
        // rows are a fixed height, so the reserved height is known before anything is drawn.
        private static void DrawTable(bool repaint)
        {
            float rowH = GiltFrameTheme.S(26f);
            float stride = rowH + 2f;
            float pad = 4f;
            float gap = GiltFrameTheme.S(10f);

            float contentW = ContentWidth();
            float half = Mathf.Floor((contentW - gap) * 0.5f);

            List<TradeItem> mine = TradeRpc.MyOffer;
            List<TradeItem> theirs = TradeRpc.TheirOffer;

            // As tall as the longer offer needs, and never smaller than a box that is easy to drop onto. A long offer makes the
            // body scroll; it can no longer push the buttons off the window.
            int rows = Mathf.Max(mine.Count, theirs.Count);
            float listH = Mathf.Max(GiltFrameTheme.S(200f), rows * stride + pad * 2f);

            Rect all = GUILayoutUtility.GetRect(contentW, listH);
            if (Event.current.type == EventType.Layout) return;   // nothing is drawn or clicked in a layout pass; the space is reserved

            var myList = new Rect(all.x, all.y, half, listH);
            var theirList = new Rect(all.x + half + gap, all.y, half, listH);

            // The drop zone is the whole of your column: anywhere in the box you are looking at while
            // holding an item is somewhere it is reasonable to let go.
            if (repaint) PublishDropZone(myList);

            GiltFrameTheme.DrawInset(myList);
            DrawMyOffer(myList, rowH, stride, pad);

            GiltFrameTheme.DrawInset(theirList);
            DrawTheirOffer(theirList, rowH, stride, pad, repaint);

            // Drawn last so it sits over the list, and only while something is actually in hand and the cursor is where a release
            // would be claimed: the same test, in the same space, the drop itself makes.
            if (repaint && DropZoneKnown && CarryingItem() && _dropZone.Contains(GuiMouse())) GiltFrameTheme.DrawSelection(myList);
        }

        private static void DrawMyOffer(Rect area, float rowH, float stride, float pad)
        {
            var inner = new Rect(area.x + pad, area.y + pad, area.width - pad * 2f, area.height - pad * 2f);
            List<TradeItem> offer = TradeRpc.MyOffer;

            if (offer.Count == 0)
            {
                string hint = CarryingItem() ? VosText.L("vos_trade_hint_release") : VosText.L("vos_trade_hint_drag");
                float h = GiltFrameTheme.Note.CalcHeight(new GUIContent(hint), inner.width);
                GUI.Label(new Rect(inner.x, inner.y, inner.width, h), hint, GiltFrameTheme.Note);
                return;
            }

            // Removing is blocked while you have confirmed, because a confirmation you can edit around
            // is not a confirmation. Withdraw first - the button above says so.
            bool ready = TradeRpc.MyReady;
            string removeTip = ready ? VosText.L("vos_trade_remove_locked_tip") : VosText.L("vos_trade_remove_tip");
            float button = GiltFrameTheme.S(26f);
            bool repaint = Event.current.type == EventType.Repaint;
            bool was = GUI.enabled;

            try
            {
                for (int i = 0; i < offer.Count; i++)
                {
                    float y = inner.y + i * stride;

                    if (repaint) GUI.Label(new Rect(inner.x, y, inner.width - button - 4f, rowH), offer[i].DisplayName(), GiltFrameTheme.Value);

                    GUI.enabled = was && !ready;
                    bool remove = GUI.Button(new Rect(inner.xMax - button, y, button, rowH), VosWindow.Tip("×", removeTip), GiltFrameTheme.Button);
                    GUI.enabled = was;

                    if (remove)
                    {
                        // Rule 11: the row goes after this pass's layout is over, never from inside the callback.
                        int index = i;
                        Win.Queue(() => TradeRpc.RemoveFromOffer(index));
                    }
                }
            }
            finally
            {
                GUI.enabled = was;
            }
        }

        private static void DrawTheirOffer(Rect area, float rowH, float stride, float pad, bool repaint)
        {
            var inner = new Rect(area.x + pad, area.y + pad, area.width - pad * 2f, area.height - pad * 2f);
            List<TradeItem> offer = TradeRpc.TheirOffer;

            if (offer.Count == 0)
            {
                string hint = VosText.L("vos_trade_nothing_yet");
                float h = GiltFrameTheme.Note.CalcHeight(new GUIContent(hint), inner.width);
                GUI.Label(new Rect(inner.x, inner.y, inner.width, h), hint, GiltFrameTheme.Note);
                return;
            }

            if (!repaint) return;

            for (int i = 0; i < offer.Count; i++)
            {
                GUI.Label(new Rect(inner.x, inner.y + i * stride, inner.width, rowH), offer[i].DisplayName(), GiltFrameTheme.Value);
            }
        }

        private static string MyReadyMark() => TradeRpc.MyReady ? "✔  " : "";
        private static string TheirReadyMark() => TradeRpc.TheirReady ? "✔  " : "";

        // ---- the drop zone -------------------------------------------------------------------------------

        // ⚠️ CONVERTED TO SCREEN SPACE, AND CLIPPED TO WHAT IS SHOWING; BOTH ARE THE WHOLE FEATURE.
        //
        // Everything in the table is measured inside the window's callback, inside the body's scroll view, so its origin is the
        // scroll content's, not the screen's. The only reader is ChatOverhaulWindow.ActionFor, which tests it against
        // GuiMousePosition() - a screen-space point - from a Harmony prefix on InventoryGui's OnDropOutside, i.e. outside the IMGUI
        // pass entirely, where no group offset is in effect. Stored raw, the rect claimed a patch of the SCREEN's top-left corner
        // instead of the column, so a drop onto "YOU OFFER" matched nothing, the prefix declined the click, and vanilla threw
        // the item on the ground - which is exactly the bug the share box had before 0.5.2.
        // GUIToScreenRect is the conversion rather than adding the window's x/y by hand because it unwinds the whole clip stack,
        // the scroll offset included.
        //
        // THE CLIP: the column can be taller than the window shows (the body scrolls), and a column that is scrolled out of view
        // must not claim a drop over the buttons or the header that sit where it would be. So the zone is cut to the visible part of the
        // scroll view first (GUIClip.visibleRect, read by reflection: the one place IMGUI says what is showing). Without it the
        // zone is cut to the window, which at least keeps it off everything outside the window.
        private static void PublishDropZone(Rect local)
        {
            Rect clipped = local;
            bool known = TryVisibleRect(out Rect visible);
            if (known) clipped = Intersect(local, visible);

            if (clipped.width < 1f || clipped.height < 1f)
            {
                DropZoneKnown = false;
                return;
            }

            Rect screen = GUIUtility.GUIToScreenRect(clipped);
            if (!known) screen = Intersect(screen, Win.Rect);

            if (screen.width < 1f || screen.height < 1f)
            {
                DropZoneKnown = false;
                return;
            }

            _dropZone = screen;
            DropZoneKnown = true;
        }

        private static readonly Func<Rect> VisibleRectGetter = BuildVisibleRectGetter();

        private static Func<Rect> BuildVisibleRectGetter()
        {
            try
            {
                Type clip = typeof(GUI).Assembly.GetType("UnityEngine.GUIClip");
                PropertyInfo property = clip?.GetProperty("visibleRect", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo getter = property?.GetGetMethod(true);
                return getter == null ? null : (Func<Rect>)Delegate.CreateDelegate(typeof(Func<Rect>), getter);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool TryVisibleRect(out Rect visible)
        {
            visible = default;
            if (VisibleRectGetter == null) return false;

            try
            {
                visible = VisibleRectGetter();
                return visible.width > 0f && visible.height > 0f;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static Rect Intersect(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin);
            float y0 = Mathf.Max(a.yMin, b.yMin);
            float x1 = Mathf.Min(a.xMax, b.xMax);
            float y1 = Mathf.Min(a.yMax, b.yMax);
            return x1 <= x0 || y1 <= y0 ? new Rect(0f, 0f, 0f, 0f) : new Rect(x0, y0, x1 - x0, y1 - y0);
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
