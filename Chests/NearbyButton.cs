// VikingOS's NEARBY-CHESTS BAG, the button (0.13.0): a small "Nearby chests" button on the bag's own frame, under the bag (the owner's
// answer "frame", with the note "must factor in Backpacks by Smoothbrain"). Backpacks shows an open backpack in Valheim's container panel
// (InventoryGui.m_container), where a chest opens too, under the bag: so the button stands under the bag, and under that panel whenever it
// is up, never over it. Greyed with a tip while the server has the bag off or does not answer (the answer "greyed"). A copy of the bag
// screen's own Take all button, so it looks like Valheim's.
using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.Chests
{
    internal static class NearbyButton
    {
        internal const string Name = "VikingOS nearby chests";
        internal static Button Button;
        private static TMP_Text _label;
        private static UITooltip _tip;
        private static float _probedAt = -99f;
        private static readonly Vector3[] Corners = new Vector3[4];

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        internal static class UpdatePatch
        {
            private static void Postfix(InventoryGui __instance)
            {
                try { Keep(__instance); }
                catch (Exception e) { Plugin.Log.LogWarning("[nearby chests] the button: " + e.Message); }
            }
        }

        private static void Keep(InventoryGui gui)
        {
            if (gui == null || !InventoryGui.IsVisible() || !SessionState.IsLive) return;
            if (Button == null && !Make(gui)) return;
            // ask the server once when the bag opens (and again after 30 s), so the button knows whether the bag is on
            if (Time.realtimeSinceStartup - _probedAt > 30f && ZRoutedRpc.instance != null)
            {
                _probedAt = Time.realtimeSinceStartup;
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), NearbyClient.RpcList);
            }
            bool on = NearbyClient.Answered && NearbyClient.ServerOn;
            if (Button.interactable != on) Button.interactable = on;
            string tip = on ? VosText.L("vos_nc_button_tip") : NearbyClient.Answered ? VosText.L("vos_nc_button_off") : VosText.L("vos_nc_no_server");
            if (_tip != null && _tip.m_text != tip) { _tip.m_topic = VosText.L("vos_nc_title"); _tip.m_text = tip; }
            string label = VosText.L("vos_nc_button");
            if (_label != null && _label.text != label) _label.text = label;

            // under the bag, or under the container panel when a chest or a backpack is open there. Not under the panel's own rect: it does
            // not bound what is drawn (UI/PanelTheme.cs:500-503); under its visible background, and below VikingOS's gilt frame round it,
            // which is IMGUI drawn GiltFrameTheme.Band outside the background (UI/PanelFrame.cs:135-140) and over any uGUI (the
            // new-features runs' pictures, 20261213-215705 and -220059, showed the button faint under the frame's bottom rail)
            RectTransform under = gui.m_container != null && gui.m_container.gameObject.activeInHierarchy ? gui.m_container : gui.m_player;
            Vector3 bottomLeft = BottomLeftDrawn(gui, under);
            var rt = (RectTransform)Button.transform;
            rt.position = bottomLeft + new Vector3(0f, -(SharedUI.GiltFrameTheme.Band + 4f), 0f);   // the inventory's canvas is screen space: pixels
            if (rt.GetSiblingIndex() != rt.parent.childCount - 1) rt.SetAsLastSibling();
        }

        private static readonly System.Collections.Generic.List<RectTransform> Backgrounds = new System.Collections.Generic.List<RectTransform>();

        // the lowest bottom-left of the visible background boxes that belong to the panel (PanelTheme.CollectBackgrounds, the same set the
        // gilt frames are drawn round), else the panel's own rect
        private static Vector3 BottomLeftDrawn(InventoryGui gui, RectTransform panel)
        {
            UI.PanelTheme.CollectBackgrounds(gui, Backgrounds);
            bool found = false;
            Vector3 best = Vector3.zero;
            foreach (RectTransform bg in Backgrounds)
            {
                if (bg == null || !bg.gameObject.activeInHierarchy || !(bg == panel || bg.IsChildOf(panel))) continue;
                bg.GetWorldCorners(Corners);
                if (!found || Corners[0].y < best.y) { best = new Vector3(Corners[0].x, Corners[0].y, Corners[0].z); found = true; }
            }
            if (found) return best;
            panel.GetWorldCorners(Corners);
            return Corners[0];
        }

        private static bool Make(InventoryGui gui)
        {
            Button model = gui.m_takeAllButton;
            if (model == null || gui.m_inventoryRoot == null) return false;
            GameObject go = UnityEngine.Object.Instantiate(model.gameObject, gui.m_inventoryRoot, false);
            go.name = Name;
            go.SetActive(true);
            Button = go.GetComponent<Button>();
            Button.onClick = new Button.ButtonClickedEvent();
            Button.onClick.AddListener(NearbyWindow.Toggle);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 1f);   // its top-left stands just under the panel's bottom-left
            foreach (UITooltip old in go.GetComponentsInChildren<UITooltip>(true)) UnityEngine.Object.Destroy(old);
            _label = go.GetComponentInChildren<TMP_Text>(true);
            if (_label != null) { Localization.instance?.RemoveTextFromCache(_label); _label.text = VosText.L("vos_nc_button"); }
            HallOfArms.HallOfArmsPanel.Tooltip(go, VosText.L("vos_nc_title"), VosText.L("vos_nc_no_server"));
            _tip = go.GetComponent<UITooltip>();
            Plugin.Log.LogInfo("[nearby chests] the button is on the bag's frame");
            return true;
        }
    }
}
