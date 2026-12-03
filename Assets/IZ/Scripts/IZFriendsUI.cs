// ============================================================================
// İZ · IZFriendsUI.cs
// Mekanik: Arkadaşlar paneli: adın, arkadaş ekle, gelen istekler, liste (DAVET ET / KATIL / SİL),
//          davet kutusu.
// Neden:   Arkadaş sistemini menüden tek panelle kullanmak için; kodla kurulur.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Ana menüde ARKADAŞLAR butonu ve paneli (kodla kurulur, kurulum tuşu gerekmez).
    /// Senin adın · arkadaş ekle · gelen istekler · arkadaş listesi (durum, DAVET ET / KATIL / SİL) · gelen davet kutusu.
    /// </summary>
    public class IZFriendsUI : MonoBehaviour
    {
        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f);
        static readonly Color Red = new Color(1f, 0.36f, 0.32f);
        static readonly Color Light = new Color(0.92f, 0.96f, 0.96f);
        static readonly Color Body = new Color(0.72f, 0.80f, 0.82f);
        static readonly Color Dim = new Color(0.45f, 0.55f, 0.58f);
        static readonly Color PanelBg = new Color(0.035f, 0.06f, 0.075f, 0.97f);
        static readonly Color RowBg = new Color(0.07f, 0.11f, 0.13f, 0.95f);
        static readonly Color ButtonBg = new Color(0.09f, 0.15f, 0.17f, 1f);

        const int MaxRows = 7;

        Font fTitle, fBody, fMono;
        RectTransform canvasRect;
        Button toggleButton;
        Text toggleLabel;
        GameObject panel;
        static IZFriendsUI current;
        /// <summary>Arkadaşlar paneli açık mı (sağ üstteki menü butonları o sırada gizlenir).</summary>
        public static bool PanelOpen => current != null && current.panel != null && current.panel.activeSelf;
        Text myName, status;
        InputField addInput, nameInput;
        readonly List<Row> rows = new List<Row>();
        Text emptyText;
        GameObject inviteBox;
        Text inviteText;
        string inviteCode;
        float inviteUntil;
        bool dirty = true;
        float nextRefresh;

        class Row
        {
            public GameObject root;
            public Text name, state;
            public Image dot;
            public Button a, b;
            public Text aLabel, bLabel;
        }

        void Start()
        {
            current = this;
            IZMenu menu = IZMenu.Instance;
            fTitle = menu != null && menu.titleText != null ? menu.titleText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fBody = menu != null && menu.taglineText != null ? menu.taglineText.font : fTitle;
            fMono = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : fBody;
            Build();
            IZFriends friends = IZFriends.Ensure();
            friends.Changed += MarkDirty;
            friends.InviteReceived += OnInvite;
            if (!friends.Ready && !friends.Busy) friends.Init(); // durum ve davetler için menü açılınca bağlan
        }

        void OnDestroy()
        {
            if (IZFriends.Instance == null) return;
            IZFriends.Instance.Changed -= MarkDirty;
            IZFriends.Instance.InviteReceived -= OnInvite;
        }

        void MarkDirty() => dirty = true;

        // ───────────────────────── KURULUM ─────────────────────────
        void Build()
        {
            GameObject canvasGo = new GameObject("IZ Arkadaşlar Canvas");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasRect = (RectTransform)canvasGo.transform;

            // menüdeki buton (sağ üst)
            toggleButton = MakeButton(canvasRect, "ARKADAŞLAR", new Vector2(1, 1), new Vector2(-70, -118), new Vector2(300, 48), Teal, out toggleLabel, new Vector2(1, 1));
            toggleButton.onClick.AddListener(TogglePanel);

            // panel
            RectTransform p = Rect("Panel", canvasRect, new Vector2(1, 0.5f), new Vector2(-70, -20), new Vector2(600, 760), new Vector2(1, 0.5f));
            Image bg = p.gameObject.AddComponent<Image>();
            bg.color = PanelBg;
            panel = p.gameObject;
            Img(p, new Vector2(0, 1), new Vector2(0, 0), new Vector2(600, 3), Teal, new Vector2(0, 1));
            Txt(p, fMono, "ARGOS  ·  DENEK AĞI", 16, Teal, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -22), new Vector2(400, 24));
            Txt(p, fTitle, "ARKADAŞLAR", 36, Light, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -46), new Vector2(400, 48));
            Button close = MakeButton(p, "×", new Vector2(1, 1), new Vector2(-18, -18), new Vector2(48, 48), Body, out _, new Vector2(1, 1));
            close.onClick.AddListener(() => panel.SetActive(false));

            // benim adım
            Txt(p, fMono, "SENİN ADIN  (arkadaşın bunu yazar)", 15, Dim, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -110), new Vector2(540, 22));
            myName = Txt(p, fMono, "...", 24, Amber, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(28, -134), new Vector2(380, 36));
            Button copy = MakeButton(p, "KOPYALA", new Vector2(1, 1), new Vector2(-28, -134), new Vector2(140, 36), Body, out _, new Vector2(1, 1));
            copy.onClick.AddListener(() =>
            {
                if (IZFriends.Instance != null && !string.IsNullOrEmpty(IZFriends.Instance.MyName)) GUIUtility.systemCopyBuffer = IZFriends.Instance.MyName;
            });
            nameInput = MakeInput(p, "Yeni ad (ör. MUHAMMED)", new Vector2(28, -178), new Vector2(380, 40));
            Button rename = MakeButton(p, "ADI DEĞİŞTİR", new Vector2(1, 1), new Vector2(-28, -178), new Vector2(140, 40), Body, out _, new Vector2(1, 1));
            rename.onClick.AddListener(() => { IZFriends.Instance?.Rename(nameInput.text); nameInput.text = ""; });

            // arkadaş ekle
            Img(p, new Vector2(0, 1), new Vector2(28, -234), new Vector2(544, 1), new Color(1, 1, 1, 0.08f), new Vector2(0, 1));
            Txt(p, fMono, "ARKADAŞ EKLE", 15, Dim, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -248), new Vector2(540, 22));
            addInput = MakeInput(p, "ADI#1234", new Vector2(28, -272), new Vector2(380, 44));
            Button add = MakeButton(p, "EKLE  +", new Vector2(1, 1), new Vector2(-28, -272), new Vector2(140, 44), Teal, out _, new Vector2(1, 1));
            add.onClick.AddListener(() => { IZFriends.Instance?.AddByName(addInput.text); addInput.text = ""; });

            // liste
            Txt(p, fMono, "LİSTE", 15, Dim, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -334), new Vector2(300, 22));
            Button refresh = MakeButton(p, "YENİLE", new Vector2(1, 1), new Vector2(-28, -330), new Vector2(110, 30), Dim, out _, new Vector2(1, 1));
            refresh.onClick.AddListener(() => IZFriends.Instance?.RefreshNow());
            for (int i = 0; i < MaxRows; i++) rows.Add(MakeRow(p, -364 - i * 52));
            emptyText = Txt(p, fBody, "Henüz arkadaşın yok. Arkadaşının adını (ADI#1234) yukarıya yazıp EKLE'ye bas.", 18, Dim,
                TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(28, -372), new Vector2(540, 60));

            status = Txt(p, fBody, "", 17, Body, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(28, 20), new Vector2(544, 44), new Vector2(0, 0));
            panel.SetActive(false);

            // gelen davet kutusu (alt orta)
            RectTransform ib = Rect("Davet", canvasRect, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(760, 92), new Vector2(0.5f, 0));
            ib.gameObject.AddComponent<Image>().color = PanelBg;
            Img(ib, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(4, 92), Amber, new Vector2(0, 0.5f));
            inviteText = Txt(ib, fBody, "", 22, Light, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(430, 80), new Vector2(0, 0.5f));
            Button join = MakeButton(ib, "KATIL", new Vector2(1, 0.5f), new Vector2(-150, 0), new Vector2(130, 50), Teal, out _, new Vector2(1, 0.5f));
            join.onClick.AddListener(() => { inviteBox.SetActive(false); Join(inviteCode); });
            Button ignore = MakeButton(ib, "YOKSAY", new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(124, 50), Dim, out _, new Vector2(1, 0.5f));
            ignore.onClick.AddListener(() => inviteBox.SetActive(false));
            inviteBox = ib.gameObject;
            inviteBox.SetActive(false);
        }

        Row MakeRow(RectTransform parent, float y)
        {
            Row r = new Row();
            RectTransform rt = Rect("Satır", parent, new Vector2(0, 1), new Vector2(28, y), new Vector2(544, 46), new Vector2(0, 1));
            rt.gameObject.AddComponent<Image>().color = RowBg;
            r.root = rt.gameObject;
            r.dot = Img(rt, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(10, 10), Dim, new Vector2(0, 0.5f));
            r.name = Txt(rt, fMono, "", 18, Light, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(34, 8), new Vector2(250, 24), new Vector2(0, 0.5f));
            r.state = Txt(rt, fBody, "", 14, Dim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(34, -11), new Vector2(250, 20), new Vector2(0, 0.5f));
            r.a = MakeButton(rt, "", new Vector2(1, 0.5f), new Vector2(-106, 0), new Vector2(110, 34), Teal, out r.aLabel, new Vector2(1, 0.5f));
            r.b = MakeButton(rt, "", new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(94, 34), Dim, out r.bLabel, new Vector2(1, 0.5f));
            r.root.SetActive(false);
            return r;
        }

        // ───────────────────────── HER KARE ─────────────────────────
        void Update()
        {
            IZMenu menu = IZMenu.Instance;
            bool menuOn = menu != null && menu.MenuVisible && !IZTournament.IsOpen && !IZStory.IsOpen && !IZDaily.IsOpen;
            toggleButton.gameObject.SetActive(menuOn);
            if (!menuOn && panel.activeSelf) panel.SetActive(false);

            IZFriends f = IZFriends.Instance;
            if (f != null)
            {
                int req = f.RequestCount();
                int on = f.Ready ? f.OnlineCount() : 0;
                toggleLabel.text = "ARKADAŞLAR" + (on > 0 ? $"  ·  {on} ÇEVRİMİÇİ" : "") + (req > 0 ? $"  ·  {req} İSTEK" : "");
                toggleLabel.color = req > 0 ? Amber : Teal;
            }

            if (panel.activeSelf && (dirty || Time.unscaledTime >= nextRefresh))
            {
                dirty = false;
                nextRefresh = Time.unscaledTime + 1.5f;
                Refresh();
            }

            if (inviteBox.activeSelf && Time.unscaledTime > inviteUntil) inviteBox.SetActive(false);
        }

        void TogglePanel()
        {
            bool on = !panel.activeSelf;
            panel.SetActive(on);
            if (on)
            {
                IZFriends f = IZFriends.Ensure();
                if (!f.Ready && !f.Busy) f.Init();
                dirty = true;
            }
        }

        void Refresh()
        {
            IZFriends f = IZFriends.Instance;
            if (f == null) return;
            myName.text = f.Ready ? (string.IsNullOrEmpty(f.MyName) ? "(ad yok)" : f.MyName) : (f.Busy ? "bağlanılıyor..." : "—");
            status.text = !string.IsNullOrEmpty(f.Error) ? f.Error : f.Info;
            status.color = !string.IsNullOrEmpty(f.Error) ? Red : Body;

            List<IZFriends.Entry> list = f.Entries();
            emptyText.gameObject.SetActive(f.Ready && list.Count == 0);
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                if (i >= list.Count) { r.root.SetActive(false); continue; }
                IZFriends.Entry e = list[i];
                r.root.SetActive(true);
                r.name.text = e.name;
                r.state.text = e.status + (!string.IsNullOrEmpty(e.code) ? "  ·  oda açık" : "");
                r.dot.color = e.incoming ? Amber : e.online ? Teal : Dim;
                r.a.onClick.RemoveAllListeners();
                r.b.onClick.RemoveAllListeners();
                string id = e.id;
                if (e.incoming)
                {
                    Set(r, "KABUL", Teal, () => f.Accept(id), "RED", Red, () => f.Decline(id));
                }
                else if (e.outgoing)
                {
                    Set(r, null, Teal, null, "GERİ AL", Dim, () => f.Cancel(id));
                }
                else if (!string.IsNullOrEmpty(e.code))
                {
                    string code = e.code;
                    Set(r, "KATIL", Teal, () => { panel.SetActive(false); Join(code); }, "SİL", Dim, () => f.Remove(id));
                }
                else if (e.online && e.status == "Menüde")
                {
                    Set(r, "DAVET ET", Amber, () => f.InviteFriend(id), "SİL", Dim, () => f.Remove(id));
                }
                else
                {
                    Set(r, null, Teal, null, "SİL", Dim, () => f.Remove(id));
                }
            }
        }

        static void Set(Row r, string aText, Color aColor, UnityEngine.Events.UnityAction aAct, string bText, Color bColor, UnityEngine.Events.UnityAction bAct)
        {
            r.a.gameObject.SetActive(aText != null);
            if (aText != null) { r.aLabel.text = aText; r.aLabel.color = aColor; r.a.onClick.AddListener(aAct); }
            r.b.gameObject.SetActive(bText != null);
            if (bText != null) { r.bLabel.text = bText; r.bLabel.color = bColor; r.b.onClick.AddListener(bAct); }
        }

        void OnInvite(string from, string code)
        {
            IZMenu menu = IZMenu.Instance;
            if (menu == null || !menu.MenuVisible) return; // odadayken ya da oyundayken gösterme
            inviteCode = code;
            inviteText.text = $"<b>{from}</b> seni odasına davet ediyor.";
            inviteBox.SetActive(true);
            inviteUntil = Time.unscaledTime + 20f;
            if (IZSfx.Instance != null) IZSfx.Instance.Hover();
        }

        static void Join(string code)
        {
            if (string.IsNullOrEmpty(code)) return;
            IZMenu.OnJoinRequested?.Invoke(code);
        }

        // ───────────────────────── YARDIMCILAR ─────────────────────────
        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        static Image Img(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Vector2 pivot)
        {
            Image i = Rect("Görsel", parent, anchor, pos, size, pivot).gameObject.AddComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        static Text Txt(Transform parent, Font font, string content, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2? pivot = null)
        {
            Text t = Rect("Yazı", parent, anchor, pos, box, pivot ?? new Vector2(0, 1)).gameObject.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color labelColor, out Text text, Vector2 pivot)
        {
            RectTransform r = Rect("Buton", parent, anchor, pos, size, pivot);
            Image bg = r.gameObject.AddComponent<Image>();
            bg.color = ButtonBg;
            Button b = r.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = cb;
            text = Txt(r, fMono, label, 16, labelColor, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            return b;
        }

        InputField MakeInput(Transform parent, string placeholder, Vector2 pos, Vector2 size)
        {
            RectTransform r = Rect("Giriş", parent, new Vector2(0, 1), pos, size, new Vector2(0, 1));
            Image bg = r.gameObject.AddComponent<Image>();
            bg.color = RowBg;
            InputField input = r.gameObject.AddComponent<InputField>();
            Text ph = Txt(r, fMono, placeholder, 17, Dim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(size.x - 28, size.y), new Vector2(0, 0.5f));
            Text tx = Txt(r, fMono, "", 18, Light, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(size.x - 28, size.y), new Vector2(0, 0.5f));
            tx.supportRichText = false;
            tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            input.textComponent = tx;
            input.placeholder = ph;
            input.characterLimit = 32;
            return input;
        }
    }
}
