// The main menu while Start joins a server (0.13.1; the owner's answers on the review page, 2026-12-14: "Join <server name>", and an
// "Other Worlds" button under it that does what Valheim's Start Game does). Both follow the servers file and the setting as they change:
// with nothing to join, the menu is exactly Valheim's again.
using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.MenuPack
{
    internal sealed class StartButtons : MonoBehaviour
    {
        internal const string OtherName = "VikingOS other worlds";

        private FejdStartup _fs;
        internal Button Start_, Other;
        internal TMP_Text Label;
        private string _token;              // Valheim's own words for the button (its token); null while the button is Valheim's
        private bool _autoSize;
        private float _size, _min, _max;
        private TextWrappingModes _wrap;
        private Selectable _below;          // what was under Start before Other Worlds came between
        private string _seen = "";          // what the menu was last made from: the file, the setting, the language
        private float _next;

        internal static StartButtons On(FejdStartup fs)
        {
            StartButtons b = fs.gameObject.GetComponent<StartButtons>();
            if (b == null) b = fs.gameObject.AddComponent<StartButtons>();
            b._fs = fs;
            b.Refresh();
            return b;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            Refresh();
        }

        internal void Refresh()
        {
            string now = null;
            try
            {
                now = StartJoin.Signature() + "|" + VosText.Language;
                if (now == _seen || (Label == null && !Find())) return;
                _seen = now;
                FastLinkServer server = StartJoin.Target();
                if (server == null) Restore();
                else Show(server);
            }
            catch (Exception e)
            {
                _seen = now ?? _seen;   // one warning for one state of the file, not one every half second
                Plugin.Log.LogWarning("[start join] the main menu's buttons: " + e.Message);
            }
        }

        // Valheim's Start Game button, told apart by its click, never by name or order
        private bool Find()
        {
            if (_fs == null || _fs.m_menuList == null) return false;
            Start_ = _fs.m_menuList.GetComponentsInChildren<Button>(true).FirstOrDefault(b => MainMenuPack.Click(b) == "OnStartGame");
            Label = Start_ != null ? Start_.GetComponentInChildren<TMP_Text>(true) : null;
            return Label != null;
        }

        private void Show(FastLinkServer server)
        {
            Localization loc = Localization.instance;
            if (_token == null)
            {
                // the first time: keep the button as Valheim had it
                if (!loc.textMeshStrings.TryGetValue(Label, out _token)) _token = Label.text;
                _autoSize = Label.enableAutoSizing; _size = Label.fontSize; _min = Label.fontSizeMin; _max = Label.fontSizeMax; _wrap = Label.textWrappingMode;
                // a long server name shrinks to fit on one line
                Label.fontSizeMax = _size; Label.fontSizeMin = _size * 0.6f; Label.enableAutoSizing = true; Label.textWrappingMode = TextWrappingModes.NoWrap;
            }
            loc.RemoveTextFromCache(Label);   // or Valheim writes its own words back every frame (Localization.ReLocalizeVisible)
            Label.text = VosText.L("vos_start_join", FastLinkFile.Label(server.Name));
            if (Other == null) AddOther();
            TMP_Text other = Other.GetComponentInChildren<TMP_Text>(true);
            loc.RemoveTextFromCache(other);
            other.text = VosText.L("vos_start_other");
        }

        private void Restore()
        {
            if (_token != null)
            {
                Label.enableAutoSizing = _autoSize; Label.fontSizeMin = _min; Label.fontSizeMax = _max; Label.fontSize = _size; Label.textWrappingMode = _wrap;
                Label.text = _token;
                Localization.instance.Localize(Label.transform);   // in the player's language, and Valheim's to keep so again
                _token = null;
            }
            RemoveOther();
        }

        private void AddOther()
        {
            GameObject go = Instantiate(Start_.gameObject, Start_.transform.parent);
            go.name = OtherName;
            go.transform.SetSiblingIndex(Start_.transform.GetSiblingIndex() + 1);
            Other = go.GetComponent<Button>();
            Other.onClick = new Button.ButtonClickedEvent();   // Start's own wiring stays on Start
            Other.onClick.AddListener(() => StartJoin.OtherWorlds(_fs));
            foreach (UIGamePad pad in go.GetComponentsInChildren<UIGamePad>(true))   // or one gamepad key would press both
            {
                if (pad.m_hint != null) Destroy(pad.m_hint);
                Destroy(pad);
            }
            // the keyboard walks FejdStartup.m_menuButtons; a gamepad follows the buttons' own navigation
            var order = _fs.m_menuButtons.ToList();
            int at = order.IndexOf(Start_);
            if (at >= 0) { order.Insert(at + 1, Other); _fs.m_menuButtons = order.ToArray(); }
            Navigation start = Start_.navigation;
            if (start.mode != Navigation.Mode.Explicit) return;   // any other mode finds the new button by where it is
            _below = start.selectOnDown;
            Navigation other = start;
            other.selectOnUp = Start_;
            Other.navigation = other;
            start.selectOnDown = Other;
            Start_.navigation = start;
            PointUp(_below, Start_, Other);
        }

        private void RemoveOther()
        {
            if (Other == null) return;
            Navigation start = Start_.navigation;
            if (start.mode == Navigation.Mode.Explicit && start.selectOnDown == Other)
            {
                start.selectOnDown = _below;
                Start_.navigation = start;
                PointUp(_below, Other, Start_);
            }
            _fs.m_menuButtons = _fs.m_menuButtons.Where(b => b != Other).ToArray();
            if (_fs.m_menuSelectedButton == Other) _fs.m_menuSelectedButton = Start_;
            Other.gameObject.SetActive(false);
            Destroy(Other.gameObject);
            Other = null;
        }

        private static void PointUp(Selectable of, Selectable from, Selectable to)
        {
            if (of == null) return;
            Navigation n = of.navigation;
            if (n.mode != Navigation.Mode.Explicit || n.selectOnUp != from) return;
            n.selectOnUp = to;
            of.navigation = n;
        }
    }
}
