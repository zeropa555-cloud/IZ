// ============================================================================
// İZ · IZLobbyUI.cs
// Mekanik: 'Bağlantı Odası' ekranı: oda kodu, iki denek kartı, HAZIR butonu, mod seçimi (1v1 / 2v2
//          gözcülü), geri sayım.
// Neden:   Ağ durumunu oyuncuya anlaşılır göstermek; kendisi ağ nesnesi değil, sadece okur.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// "Bağlantı Odası" ekranı: oda kodu, iki denek kartı, HAZIR butonu, geri sayım.
    /// Ağ durumunu IZNet ve IZLobby'den okur; kendisi ağ nesnesi değildir.
    /// </summary>
    public class IZLobbyUI : MonoBehaviour
    {
        public static IZLobbyUI Instance { get; private set; }
        public static bool Visible => Instance != null && Instance.group != null && Instance.group.gameObject.activeSelf;

        [Header("Kurucu bağlar")]
        public CanvasGroup group;
        public Text codeTitle;
        public Text codeValue;
        public Button copyButton;
        public Text copyLabel;

        public Text status07;
        public Text you07;
        public Image dot07;
        public Text status13;
        public Text you13;
        public Image dot13;
        public Image link;
        public Text linkLabel;

        public Text countdown;
        public Text countdownSub;
        public Button readyButton;
        public Text readyLabel;
        public Button leaveButton;
        public Text info;

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f, 1f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f, 1f);
        static readonly Color Dim = new Color(0.50f, 0.60f, 0.63f, 1f);
        static readonly Color Ready = new Color(0.45f, 1f, 0.62f, 1f);

        float copiedUntil;
        int lastCount = -1;

        void Awake()
        {
            Instance = this;
            if (group != null) group.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (readyButton != null) readyButton.onClick.AddListener(ToggleReady);
            if (leaveButton != null) leaveButton.onClick.AddListener(Leave);
            if (copyButton != null) copyButton.onClick.AddListener(Copy);
        }

        public void Show()
        {
            if (group == null) return;
            group.gameObject.SetActive(true);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            lastCount = -1;
            if (EventSystem.current != null && readyButton != null)
                EventSystem.current.SetSelectedGameObject(readyButton.gameObject);
        }

        public void Hide()
        {
            if (group != null) group.gameObject.SetActive(false);
        }

        void ToggleReady()
        {
            IZLobby lobby = IZLobby.Instance;
            if (lobby == null || !lobby.IsSpawned) return;
            lobby.SetReady(!lobby.LocalReady);
        }

        void Leave()
        {
            if (IZNet.Instance != null) IZNet.Instance.Leave();
        }

        void Copy()
        {
            if (IZNet.Instance == null) return;
            GUIUtility.systemCopyBuffer = IZNet.Instance.RoomCode;
            copiedUntil = Time.unscaledTime + 1.5f;
        }

        void Update()
        {
            if (!Visible) return;
            NetworkManager nm = NetworkManager.Singleton;
            IZNet net = IZNet.Instance;
            if (nm == null || net == null || (!nm.IsListening && !net.Busy))
            {
                Hide();
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Leave();
                return;
            }

            bool isHost = nm.IsServer;
            bool connected = isHost || nm.IsConnectedClient;
            IZLobby lobby = IZLobby.Instance != null && IZLobby.Instance.IsSpawned ? IZLobby.Instance : null;
            bool joined13 = lobby != null && lobby.Joined13.Value;
            bool r07 = lobby != null && lobby.Ready07.Value;
            bool r13 = lobby != null && lobby.Ready13.Value;
            int count = lobby != null ? lobby.Countdown.Value : -1;
            float blink = (Time.unscaledTime * 1.6f) % 1f < 0.6f ? 1f : 0.35f;

            // oda kodu
            if (codeTitle != null) codeTitle.text = net.IsLan ? "LAN  ·  IP ADRESİ" : "ODA KODU";
            if (codeValue != null) codeValue.text = string.IsNullOrEmpty(net.RoomCode) ? "······" : net.RoomCode;
            if (copyLabel != null) copyLabel.text = Time.unscaledTime < copiedUntil ? "KOPYALANDI" : "KOPYALA";

            // kartlar
            if (!connected)
            {
                SetStatus(status07, dot07, "BAĞLANIYOR" + Dots(), Dim, blink);
                SetStatus(status13, dot13, "BAĞLANIYOR" + Dots(), Dim, blink);
            }
            else
            {
                SetStatus(status07, dot07, r07 ? "HAZIR" : "ÇEVRİMİÇİ", r07 ? Ready : Teal, 1f);
                if (joined13) SetStatus(status13, dot13, r13 ? "HAZIR" : "ÇEVRİMİÇİ", r13 ? Ready : Amber, 1f);
                else SetStatus(status13, dot13, "BEKLENİYOR" + Dots(), Dim, blink);
            }
            if (you07 != null) you07.enabled = isHost;
            if (you13 != null) you13.enabled = !isHost;

            // bağlantı çizgisi
            bool linked = connected && joined13;
            if (link != null) link.color = linked ? Teal : new Color(Dim.r, Dim.g, Dim.b, 0.35f * blink);
            if (linkLabel != null)
            {
                linkLabel.text = linked ? "BAĞLI" : "BEKLENİYOR";
                linkLabel.color = linked ? Teal : Dim;
            }

            // hazır butonu
            bool myReady = lobby != null && lobby.LocalReady;
            if (readyLabel != null) readyLabel.text = myReady ? "İPTAL" : "HAZIR";
            if (readyButton != null) readyButton.interactable = lobby != null && connected && count != 0;

            // mod (1v1 / 2v2 gözcülü)
            EnsureModeButton();
            bool team = lobby != null && lobby.TeamMode.Value;
            bool sab = lobby != null && lobby.SabotageMode.Value;
            bool coop = lobby != null && lobby.CoopMode.Value;
            int players = lobby != null ? lobby.Players.Value : 1;
            if (modeLabel != null)
                modeLabel.text = (team ? "MOD  ·  2v2 GÖZCÜLÜ" : sab ? "MOD  ·  3 KİŞİ SABOTAJ" : coop ? "MOD  ·  ORTAK KAÇIŞ" : "MOD  ·  1v1") + $"   ·   {players}/{(team ? 4 : sab ? 3 : 2)}";
            if (modeButton != null) modeButton.interactable = isHost && lobby != null && count < 0;

            // geri sayım
            bool counting = count >= 0;
            if (countdown != null)
            {
                countdown.enabled = counting;
                countdown.text = count > 0 ? count.ToString() : "";
            }
            if (countdownSub != null)
            {
                countdownSub.enabled = counting;
                countdownSub.text = count > 0 ? "ARGOS DENEMEYİ BAŞLATIYOR" : "DENEME 01 BAŞLIYOR";
            }
            if (count != lastCount)
            {
                if (count >= 0 && IZSfx.Instance != null) IZSfx.Instance.Click();
                lastCount = count;
            }

            // açıklama satırı
            if (info != null)
            {
                if (!connected) info.text = "Bağlantı kuruluyor...";
                else if (!joined13) info.text = isHost
                    ? (net.IsLan ? "Arkadaşın bu IP adresini yazıp KATIL desin. Aynı ağda olmalısınız." : "Bu kodu arkadaşına ver. Katıldığında sağdaki kart yanar.")
                    : "Denek 07 bekleniyor...";
                else if (sab && players < 3) info.text = $"Sabotaj: 3 kişi gerekli ({players}/3). Aynı kodla/IP ile bir kişi daha katılsın.";
                else if (team && players < 4) info.text = $"2v2: 4 kişi gerekli ({players}/4). Aynı kodla/IP ile iki kişi daha katılsın.";
                else if (counting) info.text = "Geri saymayı durdurmak için İPTAL.";
                else if (myReady) info.text = "Diğer denek bekleniyor.";
                else info.text = team ? "Herkes HAZIR deyince 2v2 başlar. Kaçanın takım arkadaşı GÖZCÜ olur."
                    : sab ? "Herkes HAZIR deyince başlar. Her denemede biriniz kaçar, biriniz izler, biriniz SABOTAJCI olur."
                    : "İkiniz de HAZIR deyince deneme başlar.";
            }

            UpdateCards(lobby, nm, connected, blink);
        }

        // ───────── moda göre kartlar: 1v1 = 2, sabotaj = 3, 2v2 = 4 ─────────
        RectTransform card07, card13;
        readonly System.Collections.Generic.List<RectTransform> cards = new System.Collections.Generic.List<RectTransform>();
        Vector2 card07Pos, card13Pos, cardSize;
        int laidOut = -1;
        static readonly Color Lime = new Color(0.75f, 0.92f, 0.3f);

        void UpdateCards(IZLobby lobby, NetworkManager nm, bool connected, float blink)
        {
            if (status07 == null || status13 == null) return;
            if (card07 == null)
            {
                card07 = (RectTransform)status07.transform.parent;
                card13 = (RectTransform)status13.transform.parent;
                card07Pos = card07.anchoredPosition;
                card13Pos = card13.anchoredPosition;
                cardSize = card07.sizeDelta;
                cards.Add(card07);
                cards.Add(card13);
            }
            int mode = lobby != null ? lobby.Mode : 0;
            int n = mode == 1 ? 4 : mode == 2 ? 3 : 2;
            while (cards.Count < n)
            {
                RectTransform c = Instantiate(card13.gameObject, card13.parent).GetComponent<RectTransform>();
                c.name = "Kart " + cards.Count;
                cards.Add(c);
            }
            if (laidOut != n) Layout(n);
            for (int i = 2; i < cards.Count; i++) cards[i].gameObject.SetActive(i < n);
            if (link != null) link.enabled = n == 2;
            if (linkLabel != null) linkLabel.enabled = n == 2;
            if (n == 2)
            {
                // 1v1: kartlar aynı; sadece seçilen denek kimliği rol satırına eklenir
                if (lobby != null && connected)
                    for (int i = 0; i < 2; i++)
                        SubPersona(cards[i], i < lobby.PlayerIds.Count ? lobby.PlayerIds[i] : ulong.MaxValue, null);
                return;
            }
            if (lobby == null || !connected) return;

            string[] titles = mode == 1 ? new[] { "DENEK 07-A", "DENEK 13-A", "DENEK 07-B", "DENEK 13-B" } : new[] { "DENEK 07", "DENEK 13", "DENEK 21" };
            for (int i = 0; i < n; i++)
            {
                RectTransform c = cards[i];
                ulong id = i < lobby.PlayerIds.Count ? lobby.PlayerIds[i] : ulong.MaxValue;
                bool here = id != ulong.MaxValue;
                bool ready = here && (i == 0 ? lobby.Ready07.Value : lobby.ReadyGuests.Contains(id));
                Color role = titles[i].StartsWith("DENEK 07") ? Teal : titles[i] == "DENEK 21" ? Lime : Amber;
                Text title = c.Find("Ad")?.GetComponent<Text>();
                Text sub = c.Find("Rol")?.GetComponent<Text>();
                Text you = c.Find("Sen")?.GetComponent<Text>();
                Text status = c.Find("Durum")?.GetComponent<Text>();
                Image dot = c.Find("Durum Işığı")?.GetComponent<Image>();
                Image bar = c.Find("Rol Çizgisi")?.GetComponent<Image>();
                if (title != null) title.text = titles[i];
                SubPersona(c, id, i == 0 ? "ODAYI KURAN  ·  SUNUCU" : "KATILAN  ·  İSTEMCİ");
                if (you != null) { you.enabled = here && id == nm.LocalClientId; you.color = role; }
                if (bar != null) bar.color = role;
                if (here) SetStatus(status, dot, ready ? "HAZIR" : "ÇEVRİMİÇİ", ready ? Ready : role, 1f);
                else SetStatus(status, dot, "BEKLENİYOR" + Dots(), Dim, blink);
            }
        }

        readonly Dictionary<Transform, string> subBase = new Dictionary<Transform, string>();

        /// <summary>Kartın rol satırı: temel yazı + oyuncunun seçtiği denek kimliği (IZCosmetics).</summary>
        void SubPersona(RectTransform card, ulong id, string baseText)
        {
            Text sub = card.Find("Rol")?.GetComponent<Text>();
            if (sub == null) return;
            if (baseText == null)
            {
                if (!subBase.TryGetValue(card, out baseText)) { baseText = sub.text; subBase[card] = baseText; }
            }
            string p = id != ulong.MaxValue ? IZCosmetics.PersonaName(id) : "";
            sub.text = p == "" ? baseText : baseText + "  ·  " + p;
        }

        void Layout(int n)
        {
            laidOut = n;
            if (n == 2)
            {
                // 1v1: kurulumdaki yerleşim
                Place(card07, card07Pos, cardSize.x, 52);
                Place(card13, card13Pos, cardSize.x, 52);
                Text t7 = card07.Find("Ad")?.GetComponent<Text>(), t13 = card13.Find("Ad")?.GetComponent<Text>();
                if (t7 != null) t7.text = "DENEK 07";
                if (t13 != null) t13.text = "DENEK 13";
                Image b13 = card13.Find("Rol Çizgisi")?.GetComponent<Image>();
                if (b13 != null) b13.color = Amber;
                return;
            }
            // kartlar pencerenin iki kenarı arasına eşit dağılır
            float left = card07Pos.x, right = card13Pos.x + cardSize.x, gap = 24f;
            float w = (right - left - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++) Place(cards[i], new Vector2(left + i * (w + gap), card07Pos.y), w, n == 4 ? 34 : 42);
        }

        static void Place(RectTransform card, Vector2 pos, float width, int titleSize)
        {
            card.anchoredPosition = pos;
            card.sizeDelta = new Vector2(width, card.sizeDelta.y);
            // içerideki yazı ve çizgiler kartın genişliğine sığsın
            foreach (RectTransform ch in card)
            {
                if (ch.anchorMin.x == ch.anchorMax.x && ch.anchorMin.x < 0.5f && ch.name != "Durum Işığı")
                    ch.sizeDelta = new Vector2(Mathf.Min(ch.sizeDelta.x, width - ch.anchoredPosition.x - 24f), ch.sizeDelta.y);
                if (ch.name == "Ayırıcı") ch.sizeDelta = new Vector2(width - 68f, ch.sizeDelta.y);
                if (ch.name == "Ad") { Text t = ch.GetComponent<Text>(); if (t != null) { t.fontSize = titleSize; ch.sizeDelta = new Vector2(width - 50f, ch.sizeDelta.y); } }
                if (ch.name == "Durum") { Text t = ch.GetComponent<Text>(); if (t != null) { t.fontSize = width < 320 ? 22 : 30; ch.sizeDelta = new Vector2(width - 80f, ch.sizeDelta.y); } }
            }
        }

        Button modeButton;
        Text modeLabel;

        /// <summary>HAZIR butonunun kopyası olarak (üstünde) 1v1 / 2v2 mod butonu kurar.</summary>
        void EnsureModeButton()
        {
            if (modeButton != null || readyButton == null) return;
            GameObject go = Instantiate(readyButton.gameObject, readyButton.transform.parent);
            go.name = "Mod Butonu";
            modeButton = go.GetComponent<Button>();
            modeButton.onClick = new Button.ButtonClickedEvent();
            RectTransform r = (RectTransform)go.transform;
            r.anchoredPosition += new Vector2(0, r.sizeDelta.y + 16);
            string path = readyLabel != null ? RelPath(readyLabel.transform, readyButton.transform) : null;
            Transform labelT = path != null ? go.transform.Find(path) : null;
            modeLabel = labelT != null ? labelT.GetComponent<Text>() : go.GetComponentInChildren<Text>();
            foreach (Text t in go.GetComponentsInChildren<Text>(true)) if (t != modeLabel) t.text = "";
            if (modeLabel != null)
            {
                // IZButtonFx kopyadaki yazıyı kaydırıyor; o yazıyı boşaltıp yerine kendi ortalı yazımızı koyuyoruz
                Text old = modeLabel;
                GameObject ng = Instantiate(old.gameObject, go.transform);
                ng.name = "Mod Yazısı";
                foreach (Component comp in ng.GetComponents<Component>()) if (!(comp is RectTransform) && !(comp is Text) && !(comp is CanvasRenderer)) Destroy(comp);
                old.text = "";
                old.enabled = false;
                modeLabel = ng.GetComponent<Text>();
                RectTransform lr = modeLabel.rectTransform;
                lr.anchorMin = Vector2.zero;
                lr.anchorMax = Vector2.one;
                lr.pivot = new Vector2(0.5f, 0.5f);
                lr.offsetMin = new Vector2(20, 0);
                lr.offsetMax = new Vector2(-44, 0);
                modeLabel.alignment = TextAnchor.MiddleCenter;
                modeLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
                int size = Mathf.Max(14, Mathf.RoundToInt(modeLabel.fontSize * 0.7f));
                modeLabel.fontSize = size;
                modeLabel.resizeTextForBestFit = true;
                modeLabel.resizeTextMinSize = 12;
                modeLabel.resizeTextMaxSize = size;
            }
            modeButton.onClick.AddListener(() =>
            {
                IZLobby l = IZLobby.Instance;
                if (l != null && l.IsSpawned && l.IsServer) l.SetMode((l.Mode + 1) % 4); // 1v1 → 2v2 → sabotaj → ortak kaçış
                if (IZSfx.Instance != null) IZSfx.Instance.Click();
            });
        }

        static string RelPath(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform c = t.parent; c != null && c != root; c = c.parent) p = c.name + "/" + p;
            return p;
        }

        static string Dots() => new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3);

        static void SetStatus(Text text, Image dot, string value, Color color, float alpha)
        {
            if (text != null)
            {
                text.text = value;
                Color c = color;
                c.a = alpha;
                text.color = c;
            }
            if (dot != null)
            {
                Color d = color;
                d.a = alpha;
                dot.color = d;
            }
        }
    }
}
