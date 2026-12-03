// ============================================================================
// İZ · IZWeekly.cs
// Mekanik: Haftalık ARGOS deneyi: her hafta değişen bir kural + oda (hafta numarasından
//          hesaplanır).
// Neden:   Sunucu gerekmeden oyunculara her hafta yeni bir sebep vermek için.
// ============================================================================

using System;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Haftalık ARGOS deneyi: her hafta (ISO hafta numarası) değişen bir kural + oda.
    /// Menüde sağ üstteki "HAFTANIN DENEYİ" butonuyla açılır/kapanır; odayı kuranın seçimi geçerlidir
    /// ve bağlanan herkese gönderilir. Sunucu gerekmez: hafta tarihten hesaplanır.
    /// Kendi kendine kurulur, sahneye eklemek gerekmez.
    /// </summary>
    public class IZWeekly : MonoBehaviour
    {
        public struct Experiment
        {
            public string name, desc;
            public int room;                 // IZNet.RoomScenes sırası
            public Action<IZRound> apply;
        }

        public static readonly Experiment[] All =
        {
            new Experiment { name = "ZAMAN DARALIYOR", room = 0, desc = "Kaçış 30 sn, hazırlık 25 sn. Düşünmeye vakit yok.",
                apply = r => { r.runSeconds = 30f; r.prepSeconds = 25f; } },
            new Experiment { name = "ZENGİN GÖZETMEN", room = 1, desc = "Gözetmenin bütçesi 12, ama kaçanın 4 canı var.",
                apply = r => { r.startBudget = 12; r.startLives = 4; } },
            new Experiment { name = "TEK CAN", room = 2, desc = "Kaçanın tek canı var. Bir diken, deneme biter.",
                apply = r => { r.startLives = 1; r.runSeconds = 45f; } },
            new Experiment { name = "ÜÇ KART", room = 3, desc = "Çıkış 3 kartla açılır. Her istasyona uğramak zorundasın.",
                apply = r => { r.cardsNeeded = 3; r.runSeconds = 50f; } },
            new Experiment { name = "SİS PERDESİ", room = 1, desc = "Kaçanın 3 sahte iz hakkı var. Gözetmen neye inanacak?",
                apply = r => { r.fakesPerRound = 3; } },
            new Experiment { name = "HAREKETLİ ODA", room = 2, desc = "Gözetmen kaçış sırasında 3 tuzak taşıyabilir.",
                apply = r => { r.movesPerRound = 3; } },
            new Experiment { name = "ÇAMUR", room = 3, desc = "Yapışkan zemin daha güçlü ve uzun sürer. Bütçe 10.",
                apply = r => { r.slowFactor = 0.3f; r.slowSeconds = 4.5f; r.startBudget = 10; } },
            new Experiment { name = "KARANLIK ÇAĞ", room = 0, desc = "Karartma 5 sn sürer, alarm 8 sn götürür.",
                apply = r => { r.blindSeconds = 5f; r.alarmPenalty = 8f; } },
        };

        const string Pref = "IZ_HaftaDeneyi";
        const string MsgName = "IZ_DENEY";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(Pref, 0) == 1;
            set { PlayerPrefs.SetInt(Pref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static int Week => CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(DateTime.Now, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
        public static int ThisWeekIndex => (DateTime.Now.Year * 53 + Week) % All.Length;
        public static Experiment ThisWeek => All[ThisWeekIndex];

        /// <summary>Bu maçta geçerli deney (-1 = yok). Odayı kuran belirler.</summary>
        public static int Active { get; private set; } = -1;

        static IZWeekly instance;
        NetworkManager hooked;
        IZRound appliedTo;
        int savedRoom = -1;

        Button button;
        Text buttonText;
        GameObject buttonGo;
        Text banner, corner;
        float bannerUntil;
        int lastPhase = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Active = -1; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZWeekly");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZWeekly>();
        }

        void Awake() { BuildUi(); }

        void OnDestroy() { Unhook(); }

        // ───────────── ağ ─────────────

        void HookNetwork()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == hooked) return;
            Unhook();
            hooked = nm;
            if (nm == null) return;
            nm.OnServerStarted += OnServerStarted;
            nm.OnClientStarted += OnClientStarted;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientStopped += OnStopped;
        }

        void Unhook()
        {
            if (hooked == null) return;
            hooked.OnServerStarted -= OnServerStarted;
            hooked.OnClientStarted -= OnClientStarted;
            hooked.OnClientConnectedCallback -= OnClientConnected;
            hooked.OnClientStopped -= OnStopped;
            hooked = null;
        }

        void OnServerStarted()
        {
            Active = Enabled && !IZRound.DailyMode ? ThisWeekIndex : -1; // günlük meydan okuma herkes için standart kurallarla
            if (Active < 0) return;
            // haftanın odası (kurulmuşsa); kurucunun kendi seçimi maç bitince geri gelir
            int room = All[Active].room;
            if (IZNet.RoomAvailable(room) && IZNet.RoomChoice != room)
            {
                savedRoom = IZNet.RoomChoice;
                IZNet.RoomChoice = room;
            }
        }

        void OnClientStarted()
        {
            if (hooked == null || hooked.IsServer || hooked.CustomMessagingManager == null) return;
            Active = -1;
            hooked.CustomMessagingManager.UnregisterNamedMessageHandler(MsgName);
            hooked.CustomMessagingManager.RegisterNamedMessageHandler(MsgName, (sender, reader) =>
            {
                reader.ReadValueSafe(out int id);
                Active = id >= 0 && id < All.Length ? id : -1;
            });
        }

        void OnClientConnected(ulong id)
        {
            if (hooked == null || !hooked.IsServer || id == NetworkManager.ServerClientId) return;
            using (FastBufferWriter w = new FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(Active);
                hooked.CustomMessagingManager.SendNamedMessage(MsgName, id, w, NetworkDelivery.Reliable);
            }
        }

        void OnStopped(bool wasHost)
        {
            Active = -1;
            appliedTo = null;
            if (savedRoom >= 0) { IZNet.RoomChoice = savedRoom; savedRoom = -1; }
        }

        // ───────────── kuralı uygula ─────────────

        void Update()
        {
            HookNetwork();
            IZRound r = IZRound.Instance;
            if (r != null && r != appliedTo && r.IsSpawned)
            {
                appliedTo = r;
                // tek kişilik modda da geçerli (odayı kuran sensin), kural ilk deneme başlamadan uygulanır
                if (Active >= 0) All[Active].apply(r);
                lastPhase = -1;
                bannerUntil = 0f;
            }
            UpdateUi(r);
        }

        // ───────────── arayüz ─────────────

        void BuildUi()
        {
            GameObject c = new GameObject("IZWeeklyCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 84; // sunum (85), profil (94), ayarlar (95) bunun üstünde
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // menü butonu: sağ üstteki diğer butonların altında
            buttonGo = new GameObject("HaftaninDeneyi");
            buttonGo.transform.SetParent(c.transform, false);
            RectTransform br = buttonGo.AddComponent<RectTransform>();
            br.anchorMin = br.anchorMax = br.pivot = new Vector2(1, 1);
            br.anchoredPosition = new Vector2(-70, -466);
            br.sizeDelta = new Vector2(300, 64);
            buttonGo.AddComponent<Image>().color = new Color(0.09f, 0.15f, 0.17f, 1f);
            button = buttonGo.AddComponent<Button>();
            ColorBlock cb = button.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            button.colors = cb;
            button.onClick.AddListener(IZRules.Toggle); // standart / haftalık / özel kurallar paneli
            GameObject bar = new GameObject("Vurgu");
            bar.transform.SetParent(buttonGo.transform, false);
            RectTransform barR = bar.AddComponent<RectTransform>();
            barR.anchorMin = new Vector2(0, 0); barR.anchorMax = new Vector2(0, 1); barR.pivot = new Vector2(0, 0.5f);
            barR.sizeDelta = new Vector2(4, 0);
            Image barI = bar.AddComponent<Image>();
            barI.color = new Color(0.72f, 0.55f, 1f);
            barI.raycastTarget = false;
            buttonText = MakeText(buttonGo.transform, 15, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // oyun içi: ilk hazırlıkta ortada büyük duyuru, sonra sağ altta küçük etiket
            banner = MakeText(c.transform, 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(1100, 90));
            banner.color = new Color(0.82f, 0.72f, 1f);
            corner = MakeText(c.transform, 16, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 24), new Vector2(620, 40));
            corner.color = new Color(0.72f, 0.55f, 1f, 0.85f);
            banner.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            corner.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
        }

        Text MakeText(Transform parent, int size, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 box)
        {
            GameObject g = new GameObject("Yazı");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = aMin; r.anchorMax = aMax;
            r.pivot = new Vector2((aMin.x + aMax.x) * 0.5f, (aMin.y + aMax.y) * 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = box;
            Text t = g.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.alignment = align;
            t.color = new Color(0.74f, 0.82f, 0.84f);
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        void UpdateUi(IZRound r)
        {
            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && buttonText.font != f) { buttonText.font = f; banner.font = f; corner.font = f; }

            bool showButton = menu != null && menu.SideButtonsVisible;
            if (buttonGo.activeSelf != showButton) buttonGo.SetActive(showButton);
            if (showButton)
            {
                Experiment e = ThisWeek;
                int m = IZRules.Mode;
                buttonText.text = (m != 0 ? "<color=#B98CFF>● </color>" : "") + "KURALLAR  ·  " + (m == 0 ? "STANDART" : m == 1 ? "HAFTALIK" : "ÖZEL")
                    + "\n<color=#B98CFF>" + (m == 2 ? "Kurucunun ayarları" : Week + ". HAFTA  ·  " + e.name) + "</color>";
            }

            bool inGame = r != null && r.IsSpawned && Active >= 0;
            if (!inGame)
            {
                if (banner.text.Length > 0) banner.text = "";
                if (corner.text.Length > 0) corner.text = "";
                return;
            }
            Experiment a = All[Active];
            corner.text = "HAFTANIN DENEYİ  ·  " + a.name;
            int phase = (int)r.CurrentPhase;
            if (phase != lastPhase)
            {
                if (phase == (int)IZPhase.Prep && lastPhase != (int)IZPhase.Prep && bannerUntil <= 0f) bannerUntil = Time.unscaledTime + 7f;
                lastPhase = phase;
            }
            bool showBanner = bannerUntil > 0f && Time.unscaledTime < bannerUntil;
            banner.text = showBanner ? "ARGOS  ·  HAFTANIN DENEYİ: " + a.name + "\n<size=20>" + a.desc + "</size>" : "";
        }
    }
}
