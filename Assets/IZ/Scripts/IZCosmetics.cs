// ============================================================================
// İZ · IZCosmetics.cs
// Mekanik: Kozmetikler: denek tulumu ve vizör rengi; rütbe ve hikâye bölümleriyle açılır.
// Neden:   Oyuncunun kendini ifade etmesi için; oynanışa etkisi yok.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Kozmetikler: denek tulumu ve vizör rengi. Oynanışa etkisi yok; kaçarken rakibin (gözetmen) gördüğü
    /// gövde senin seçtiğin renkte olur. Tulumlar okuma rütbesiyle, vizörler hikâye bölümleriyle açılır.
    /// Profil panelinde "KOZMETİK" butonu. Seçimler odadaki herkese gönderilir. Kendi kendine kurulur.
    /// </summary>
    public class IZCosmetics : MonoBehaviour
    {
        struct Item { public string name; public Color color; public int need, season; } // season > 0: sezon yolunun o kademesiyle açılır

        // tulum: need = gereken rütbe sırası (IZProfile.Ranks)
        static readonly Item[] Suits =
        {
            new Item { name = "TAKIM RENGİ", color = new Color(0.24f, 0.83f, 0.75f), need = 0 }, // orijinal görünüm (07 turkuaz / 13 turuncu)
            new Item { name = "GECE MAVİSİ", color = new Color(0.16f, 0.22f, 0.38f), need = 1 },
            new Item { name = "KUM", color = new Color(0.76f, 0.66f, 0.48f), need = 2 },
            new Item { name = "KIZIL", color = new Color(0.62f, 0.16f, 0.14f), need = 3 },
            new Item { name = "ALTIN", color = new Color(0.85f, 0.66f, 0.2f), need = 4 },
            new Item { name = "ARGOS BEYAZI", color = new Color(0.95f, 0.96f, 0.97f), need = 5 },
            // sezon yolu ödülleri (IZSeason)
            new Item { name = "SİS GRİSİ", color = new Color(0.5f, 0.54f, 0.56f), season = 1 },
            new Item { name = "ZEYTİN", color = new Color(0.36f, 0.4f, 0.22f), season = 3 },
            new Item { name = "LAB TURUNCUSU", color = new Color(0.95f, 0.45f, 0.12f), season = 5 },
            new Item { name = "KARBON", color = new Color(0.12f, 0.13f, 0.14f), season = 8 },
            new Item { name = "ARGOS SİYAHI", color = new Color(0.03f, 0.03f, 0.04f), season = 10 },
        };
        // vizör: need = bitirilmesi gereken hikâye bölümü sayısı
        static readonly Item[] Visors =
        {
            new Item { name = "STANDART", color = new Color(0.74f, 0.82f, 0.84f), need = 0 }, // orijinal vizör
            new Item { name = "AMBER", color = new Color(1f, 0.68f, 0.32f), need = 1 },
            new Item { name = "MOR", color = new Color(0.72f, 0.55f, 1f), need = 3 },
            new Item { name = "KAPI KIRMIZISI", color = new Color(1f, 0.25f, 0.2f), need = 5 },
            // sezon yolu ödülleri (IZSeason)
            new Item { name = "BUZ", color = new Color(0.6f, 0.9f, 1f), season = 2 },
            new Item { name = "ZÜMRÜT", color = new Color(0.15f, 0.85f, 0.45f), season = 4 },
            new Item { name = "SAF BEYAZ", color = new Color(1f, 1f, 1f), season = 6 },
            new Item { name = "PEMBE", color = new Color(1f, 0.45f, 0.7f), season = 7 },
            new Item { name = "GÜNEŞ", color = new Color(1f, 0.82f, 0.3f), season = 9 },
        };

        static bool SuitOpen(int i) => Suits[i].season > 0 ? IZSeason.BestTier >= Suits[i].season : Suits[i].need <= IZProfile.RankIndex(IZProfile.Data.bestRating);
        static bool VisorOpen(int i) => Visors[i].season > 0 ? IZSeason.BestTier >= Visors[i].season : Visors[i].need <= IZStory.Done;

        /// <summary>Sezon yolunun bir kademesinin ödülü (IZSeason paneli için): ad + renk.</summary>
        public static bool RewardOf(int tier, out string name, out Color color, out bool isVisor)
        {
            for (int i = 0; i < Suits.Length; i++) if (Suits[i].season == tier) { name = Suits[i].name; color = Suits[i].color; isVisor = false; return true; }
            for (int i = 0; i < Visors.Length; i++) if (Visors[i].season == tier) { name = Visors[i].name; color = Visors[i].color; isVisor = true; return true; }
            name = ""; color = Color.white; isVisor = false; return false;
        }

        // denek kimliği (persona): oynanışa etkisi yok; lobide ve rakibin ekranında adın yanında görünür.
        // need = oynanması gereken maç sayısı
        public struct Persona { public string name, file, bio; public int need; }
        public static readonly Persona[] Personas =
        {
            new Persona { name = "STANDART", file = "", need = 0, bio = "Sadece numaran var. ARGOS için bu yeterli." },
            new Persona { name = "MİRA", file = "DENEK 04", need = 1, bio = "Eski bir haritacı. Girdiği her odanın krokisini kafasında çizer; ARGOS onun çizdiği yolları kopyalayıp tuzak kurmayı öğrendi." },
            new Persona { name = "BORA", file = "DENEK 19", need = 3, bio = "Kurye. En kısa yolu bulmadan duramaz. Bu yüzden okunması en kolay denek; bunu bildiği için bazen bilerek uzun yoldan gider." },
            new Persona { name = "LALE", file = "DENEK 26", need = 6, bio = "Hiç koşmaz. Kayıtlarında tek bir ses izi yok. ARGOS onu yalnızca adımlarının sayısından tanıyor." },
            new Persona { name = "KAAN", file = "DENEK 31", need = 10, bio = "Kartları hep aynı sırayla alır: A, sonra C. Bunun bir alışkanlık değil bir tuzak olduğunu ARGOS 40. denemede anladı." },
            new Persona { name = "ECE", file = "DENEK 42", need = 15, bio = "ARGOS'un kayıtlarını okuyabilen tek denek. Kapının arkasını gördüğünü söylüyor. Kimse ona inanmıyor; ARGOS dışında." },
        };
        public static int PersonaIdx { get => Mathf.Clamp(PlayerPrefs.GetInt("IZ_Persona", 0), 0, Personas.Length - 1); set { PlayerPrefs.SetInt("IZ_Persona", value); PlayerPrefs.Save(); } }

        /// <summary>Bir oyuncunun seçtiği denek kimliği (0 = yok). Lobide ve oyunda gösterilir.</summary>
        public static int PersonaOf(ulong clientId) =>
            instance != null && instance.table.TryGetValue(clientId, out int code) ? Mathf.Clamp(code / 256, 0, Personas.Length - 1) : 0;
        /// <summary>"MİRA" gibi kısa ad; seçilmediyse boş.</summary>
        public static string PersonaName(ulong clientId) { int p = PersonaOf(clientId); return p == 0 ? "" : Personas[p].name; }

        const string MsgUp = "IZ_KOZ", MsgAll = "IZ_KOZ_ALL";
        public static int Suit { get => Mathf.Clamp(PlayerPrefs.GetInt("IZ_Tulum", 0), 0, Suits.Length - 1); set { PlayerPrefs.SetInt("IZ_Tulum", value); PlayerPrefs.Save(); } }
        public static int Visor { get => Mathf.Clamp(PlayerPrefs.GetInt("IZ_Vizor", 0), 0, Visors.Length - 1); set { PlayerPrefs.SetInt("IZ_Vizor", value); PlayerPrefs.Save(); } }

        static IZCosmetics instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;
        readonly Dictionary<ulong, int> table = new Dictionary<ulong, int>(); // clientId → suit*16 + visor
        NetworkManager hooked;
        ulong paintedRunner = ulong.MaxValue - 1;
        int paintedCode = -1;
        IZRunner paintedObj;
        bool dirtySend;

        GameObject openButton, root;
        Text suitList, visorList, personaList, personaBio;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZCosmetics");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZCosmetics>();
        }

        void Awake() { Build(); }
        void OnDestroy() { Unhook(); }

        static int MyCode()
        {
            int suit = Suit, visor = Visor;
            if (!SuitOpen(suit)) suit = 0;
            if (!VisorOpen(visor)) visor = 0;
            int persona = PersonaIdx;
            if (Personas[persona].need > IZProfile.Data.matches) persona = 0;
            return persona * 256 + suit * 16 + visor;
        }

        // ───────────── ağ ─────────────

        void HookNetwork()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == hooked) return;
            Unhook();
            hooked = nm;
            if (nm == null) return;
            nm.OnClientStarted += OnStarted;
            nm.OnServerStarted += OnServerStarted;
            nm.OnClientConnectedCallback += OnConnected;
            nm.OnClientStopped += OnStopped;
        }

        void Unhook()
        {
            if (hooked == null) return;
            hooked.OnClientStarted -= OnStarted;
            hooked.OnServerStarted -= OnServerStarted;
            hooked.OnClientConnectedCallback -= OnConnected;
            hooked.OnClientStopped -= OnStopped;
            hooked = null;
        }

        void OnServerStarted()
        {
            hooked.CustomMessagingManager.UnregisterNamedMessageHandler(MsgUp);
            hooked.CustomMessagingManager.RegisterNamedMessageHandler(MsgUp, (sender, reader) =>
            {
                reader.ReadValueSafe(out int code);
                table[sender] = code;
                Broadcast();
            });
            table[NetworkManager.ServerClientId] = MyCode();
        }

        void OnStarted()
        {
            table.Clear();
            hooked.CustomMessagingManager.UnregisterNamedMessageHandler(MsgAll);
            hooked.CustomMessagingManager.RegisterNamedMessageHandler(MsgAll, (sender, reader) =>
            {
                reader.ReadValueSafe(out int n);
                table.Clear();
                for (int i = 0; i < n; i++) { reader.ReadValueSafe(out ulong id); reader.ReadValueSafe(out int code); table[id] = code; }
                paintedCode = -1;
            });
        }

        void OnConnected(ulong id)
        {
            if (hooked == null) return;
            if (hooked.IsServer) Broadcast();
            else if (id == hooked.LocalClientId) dirtySend = true;
        }

        void OnStopped(bool wasHost) { table.Clear(); paintedObj = null; }

        void SendMine()
        {
            if (hooked == null || !hooked.IsListening) return;
            if (hooked.IsServer) { table[NetworkManager.ServerClientId] = MyCode(); Broadcast(); return; }
            using (FastBufferWriter w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(MyCode());
                hooked.CustomMessagingManager.SendNamedMessage(MsgUp, NetworkManager.ServerClientId, w, NetworkDelivery.Reliable);
            }
        }

        void Broadcast()
        {
            if (hooked == null || !hooked.IsServer) return;
            using (FastBufferWriter w = new FastBufferWriter(8 + table.Count * 16, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(table.Count);
                foreach (KeyValuePair<ulong, int> kv in table) { w.WriteValueSafe(kv.Key); w.WriteValueSafe(kv.Value); }
                hooked.CustomMessagingManager.SendNamedMessageToAll(MsgAll, w, NetworkDelivery.Reliable);
            }
            paintedCode = -1;
        }

        // ───────────── boya ─────────────

        void Update()
        {
            HookNetwork();
            if (dirtySend) { dirtySend = false; SendMine(); }

            IZRound r = IZRound.Instance;
            if (r != null && r.IsSpawned && r.Runner != null)
            {
                ulong id = r.RunnerId.Value;
                int code = table.TryGetValue(id, out int c) ? c : 0;
                if (id != paintedRunner || code != paintedCode || r.Runner != paintedObj)
                {
                    paintedRunner = id; paintedCode = code; paintedObj = r.Runner;
                    Paint(r.Runner, code);
                }
            }

            bool profile = IZProfileUI.IsOpen;
            bool showBtn = profile && !root.activeSelf && !IZLeaderboard.IsOpen && !IZSeason.IsOpen;
            if (openButton.activeSelf != showBtn) openButton.SetActive(showBtn);
            if (root.activeSelf && !profile) root.SetActive(false);
            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && suitList.font != f) foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;
        }

        static void Paint(IZRunner runner, int code)
        {
            int si = Mathf.Clamp((code / 16) % 16, 0, Suits.Length - 1), vi = Mathf.Clamp(code % 16, 0, Visors.Length - 1);
            Color suit = Suits[si].color, visor = Visors[vi].color;
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            foreach (Renderer rend in runner.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = rend.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = (mats[i].name + " " + rend.name).ToLowerInvariant();
                    bool isVisor = n.Contains("viz") || n.Contains("visor") || n.Contains("cam") || n.Contains("glass");
                    mpb.Clear();
                    if (isVisor ? vi == 0 : si == 0) { rend.SetPropertyBlock(mpb, i); continue; } // standart: orijinal malzeme
                    Color col = isVisor ? visor : suit;
                    mpb.SetColor("_BaseColor", col);
                    mpb.SetColor("_Color", col);
                    if (isVisor) mpb.SetColor("_EmissionColor", visor * 1.5f);
                    rend.SetPropertyBlock(mpb, i);
                }
            }
        }

        // ───────────── panel ─────────────

        void Refresh()
        {
            suitList.text = List(Suits, Suit, SuitOpen, it => it.season > 0 ? "sezon " + it.season + ". kademe" : "rütbe: " + IZProfile.Ranks[it.need].title);
            visorList.text = List(Visors, Visor, VisorOpen, it => it.season > 0 ? "sezon " + it.season + ". kademe" : it.need + ". hikâye bölümü");
            int played = IZProfile.Data.matches;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < Personas.Length; i++)
            {
                Persona p = Personas[i];
                bool open = p.need <= played;
                string label = i == 0 ? p.name : p.name + "  <color=#7d8a88>" + p.file + "</color>";
                sb.Append(i == PersonaIdx ? "<color=#3DD4BF>›</color> " : "   ")
                  .Append(open ? label : "<color=#4a5a5e>" + p.name + "  ·  " + p.need + " maç</color>").Append("\n");
            }
            personaList.text = sb.ToString();
            Persona cur = Personas[PersonaIdx];
            personaBio.text = "<i>" + cur.bio + "</i>";
        }

        static string List(Item[] items, int sel, System.Func<int, bool> isOpen, System.Func<Item, string> lockText)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < items.Length; i++)
            {
                string hex = ColorUtility.ToHtmlStringRGB(items[i].color);
                bool open = isOpen(i);
                sb.Append(i == sel ? "<color=#3DD4BF>›</color> " : "   ")
                  .Append("<color=#").Append(hex).Append(">■</color>  ")
                  .Append(open ? items[i].name : "<color=#4a5a5e>" + items[i].name + "  ·  " + lockText(items[i]) + "</color>")
                  .Append("\n");
            }
            return sb.ToString();
        }

        void Pick(bool suit, int i)
        {
            if (suit) { if (!SuitOpen(i)) return; Suit = i; }
            else { if (!VisorOpen(i)) return; Visor = i; }
            Refresh();
            dirtySend = true;
        }

        void PickPersona(int i)
        {
            if (Personas[i].need > IZProfile.Data.matches) return;
            PersonaIdx = i;
            Refresh();
            dirtySend = true;
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZCosmeticsCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 96;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // profil panelinde KÜRESEL SIRALAMA butonunun altı
            openButton = Btn(c.transform, new Vector2(0.5f, 0.5f), new Vector2(440, -300), new Vector2(240, 52), new Vector2(1, 0.5f), "<color=#FFAD52>KOZMETİK  ›</color>", () => { root.SetActive(true); Refresh(); });

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 900), new Color(0.03f, 0.055f, 0.065f, 1f), new Vector2(0.5f, 0.5f)); // profil panelini tamamen örter
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(800, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>ARGOS  ·  DENEK GÖRÜNÜMÜ</color>";
            Txt(root.transform, 42, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -84), new Vector2(800, 56), new Vector2(0, 0.5f)).text = "KOZMETİK";

            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -150), new Vector2(480, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>TULUM</color>  <color=#7d8a88>· rütbeyle açılır</color>";
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(580, -150), new Vector2(480, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>VİZÖR</color>  <color=#7d8a88>· hikâyeyle açılır</color>";
            suitList = Txt(root.transform, 22, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(50, -180), new Vector2(500, 520), new Vector2(0, 1));
            suitList.lineSpacing = 1.3f;
            visorList = Txt(root.transform, 22, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(580, -180), new Vector2(500, 520), new Vector2(0, 1));
            visorList.lineSpacing = 1.3f;
            // tıklanabilir satırlar (yazının üstünde görünmez)
            float rowH = 22 * 1.3f * 1.15f;
            for (int i = 0; i < Suits.Length; i++) { int k = i; Hit(new Vector2(40, -180 - i * rowH), () => Pick(true, k)); }
            for (int i = 0; i < Visors.Length; i++) { int k = i; Hit(new Vector2(570, -180 - i * rowH), () => Pick(false, k)); }

            // üçüncü sütun: denek kimliği
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1080, -150), new Vector2(380, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>DENEK</color>  <color=#7d8a88>· maç oynadıkça açılır</color>";
            personaList = Txt(root.transform, 22, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1080, -180), new Vector2(380, 420), new Vector2(0, 1));
            personaList.lineSpacing = 1.3f;
            for (int i = 0; i < Personas.Length; i++) { int k = i; GameObject h = Box(root.transform, new Vector2(0, 1), new Vector2(1070, -180 - i * rowH), new Vector2(390, 32), new Color(0, 0, 0, 0), new Vector2(0, 1)); h.AddComponent<Button>().onClick.AddListener(() => PickPersona(k)); }
            personaBio = Txt(root.transform, 18, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1080, -180 - Personas.Length * rowH - 20), new Vector2(380, 220), new Vector2(0, 1));
            personaBio.horizontalOverflow = HorizontalWrapMode.Wrap;
            personaBio.color = new Color(0.72f, 0.55f, 1f);

            Txt(root.transform, 15, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(50, 110), new Vector2(1000, 50), new Vector2(0, 0)).text =
                "<color=#7d8a88>Kozmetiklerin oyuna etkisi yok. Kaçarken gözetmen seni bu renkte görür. Tulum için en yüksek okuma puanın sayılır. Sezon yolu ödülleri bir kez açılınca kalıcıdır.</color>";
            Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false));

            root.SetActive(false);
            openButton.SetActive(false);
        }

        void Hit(Vector2 pos, System.Action click)
        {
            GameObject g = Box(root.transform, new Vector2(0, 1), pos, new Vector2(500, 32), new Color(0, 0, 0, 0), new Vector2(0, 1));
            g.AddComponent<Button>().onClick.AddListener(() => click());
        }

        GameObject Box(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Vector2 pivot)
        {
            GameObject g = new GameObject("Kutu");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            g.AddComponent<Image>().color = color;
            return g;
        }

        GameObject Btn(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, System.Action click)
        {
            GameObject g = Box(parent, anchor, pos, size, new Color(0.09f, 0.15f, 0.17f, 1f), pivot);
            Button b = g.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            b.onClick.AddListener(() => click());
            Txt(g.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f)).text = label;
            return g;
        }

        Text Txt(Transform parent, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2 pivot)
        {
            GameObject g = new GameObject("Yazı");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = box;
            Text t = g.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = new Color(0.74f, 0.82f, 0.84f);
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
