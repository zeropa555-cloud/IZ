// ============================================================================
// İZ · IZRules.cs
// Mekanik: Kural paneli: Standart / Haftanın Deneyi / Özel; özel modda süre, bütçe, can, kart,
//          deneme sayısı, tuzak taşıma ve sahte iz hakkı ayarlanır.
// Neden:   Aynı odada farklı oyun hissi; sınıf içi turnuvalarda kuralları değiştirebilmek için.
// ============================================================================

using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Kural paneli: STANDART / HAFTANIN DENEYİ / ÖZEL. Özel modda odayı kuran süre, bütçe, can,
    /// kart, deneme sayısı, tuzak taşıma ve sahte iz hakkını kendisi ayarlar; bağlanan herkese gönderilir.
    /// Menüde sağ üstteki KURALLAR butonundan açılır (eski "Haftanın deneyi" butonu).
    /// Kendi kendine kurulur.
    /// </summary>
    public class IZRules : MonoBehaviour
    {
        public class Rule
        {
            public string label, key; public int min, max, step, def;
            public Action<IZRound, int> apply;
            public string unit;
            public int Value { get => Mathf.Clamp(PlayerPrefs.GetInt("IZ_Kural_" + key, def), min, max); set => PlayerPrefs.SetInt("IZ_Kural_" + key, Mathf.Clamp(value, min, max)); }
        }

        public static readonly Rule[] All =
        {
            new Rule { label = "Kaçış süresi", key = "Kacis", min = 20, max = 90, step = 5, def = 40, unit = " sn", apply = (r, v) => r.runSeconds = v },
            new Rule { label = "Hazırlık süresi", key = "Hazirlik", min = 15, max = 60, step = 5, def = 30, unit = " sn", apply = (r, v) => r.prepSeconds = v },
            new Rule { label = "Gözetmen bütçesi", key = "Butce", min = 4, max = 16, step = 1, def = 8, unit = "", apply = (r, v) => r.startBudget = v },
            new Rule { label = "Kaçanın canı", key = "Can", min = 1, max = 5, step = 1, def = 3, unit = "", apply = (r, v) => r.startLives = v },
            new Rule { label = "Gereken kart", key = "Kart", min = 1, max = 3, step = 1, def = 2, unit = "", apply = (r, v) => r.cardsNeeded = v },
            new Rule { label = "Deneme sayısı", key = "Deneme", min = 2, max = 10, step = 2, def = 6, unit = "", apply = (r, v) => r.matchRounds = v },
            new Rule { label = "Tuzak taşıma hakkı", key = "Tasima", min = 0, max = 3, step = 1, def = 1, unit = "", apply = (r, v) => r.movesPerRound = v },
            new Rule { label = "Sahte iz hakkı", key = "Sahte", min = 0, max = 3, step = 1, def = 1, unit = "", apply = (r, v) => r.fakesPerRound = v },
        };

        /// <summary>0 = standart, 1 = haftanın deneyi, 2 = özel.</summary>
        public static int Mode
        {
            get => IZWeekly.Enabled ? 1 : PlayerPrefs.GetInt("IZ_KuralModu", 0) == 2 ? 2 : 0;
            set
            {
                IZWeekly.Enabled = value == 1;
                PlayerPrefs.SetInt("IZ_KuralModu", value);
                PlayerPrefs.Save();
            }
        }

        const string MsgName = "IZ_OZEL_KURAL";

        /// <summary>Bu maçta geçerli özel kurallar (null = yok). Odayı kuran belirler.</summary>
        public static int[] Active { get; private set; }

        static IZRules instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;

        NetworkManager hooked;
        IZRound appliedTo;
        GameObject root;
        Text modeText, corner;
        readonly Text[] valueTexts = new Text[All.Length];
        GameObject rowsGo;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Active = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZRules");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZRules>();
        }

        public static void Toggle() { if (instance != null) instance.root.SetActive(!instance.root.activeSelf); }

        void Awake() { Build(); }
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

        static int[] Current()
        {
            int[] v = new int[All.Length];
            for (int i = 0; i < v.Length; i++) v[i] = All[i].Value;
            return v;
        }

        void OnServerStarted() { Active = Mode == 2 && !IZRound.DailyMode ? Current() : null; }

        void OnClientStarted()
        {
            if (hooked == null || hooked.IsServer || hooked.CustomMessagingManager == null) return;
            Active = null;
            hooked.CustomMessagingManager.UnregisterNamedMessageHandler(MsgName);
            hooked.CustomMessagingManager.RegisterNamedMessageHandler(MsgName, (sender, reader) =>
            {
                reader.ReadValueSafe(out int n);
                if (n <= 0) { Active = null; return; }
                int[] v = new int[n];
                for (int i = 0; i < n; i++) reader.ReadValueSafe(out v[i]);
                Active = v;
                appliedTo = null; // maç zaten açıksa yeniden uygula
            });
        }

        void OnClientConnected(ulong id)
        {
            if (hooked == null || !hooked.IsServer || id == NetworkManager.ServerClientId) return;
            Send(id);
        }

        void Send(ulong id)
        {
            using (FastBufferWriter w = new FastBufferWriter(8 + 4 * All.Length, Unity.Collections.Allocator.Temp))
            {
                int n = Active != null ? Active.Length : 0;
                w.WriteValueSafe(n);
                for (int i = 0; i < n; i++) w.WriteValueSafe(Active[i]);
                hooked.CustomMessagingManager.SendNamedMessage(MsgName, id, w, NetworkDelivery.Reliable);
            }
        }

        /// <summary>Kurucu lobideyken kuralları değiştirirse herkese yeniden gönder (maç başlamadan).</summary>
        void Resend()
        {
            if (hooked == null || !hooked.IsServer || !hooked.IsListening) return;
            if (IZRound.Instance != null && IZRound.Instance.IsSpawned) return; // maç sırasında kural değişmez
            Active = Mode == 2 ? Current() : null;
            foreach (ulong id in hooked.ConnectedClientsIds) if (id != NetworkManager.ServerClientId) Send(id);
        }

        void OnStopped(bool wasHost) { Active = null; appliedTo = null; }

        void Update()
        {
            HookNetwork();
            IZRound r = IZRound.Instance;
            if (r != null && r.IsSpawned && r != appliedTo)
            {
                appliedTo = r;
                if (Active != null)
                    for (int i = 0; i < All.Length && i < Active.Length; i++) All[i].apply(r, Active[i]);
            }

            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && modeText.font != f) foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;

            bool canOpen = menu != null && (menu.MenuVisible || IsOpen) && !IZSettingsUI.IsOpen && !IZProfileUI.IsOpen;
            if (!canOpen && root.activeSelf) root.SetActive(false);
            if (root.activeSelf && Keyboard() ) root.SetActive(false);

            bool inGame = r != null && r.IsSpawned && Active != null;
            string c = inGame ? "ÖZEL KURALLAR" : "";
            if (corner.text != c) corner.text = c;
        }

        static bool Keyboard()
        {
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }

        // ───────────── arayüz ─────────────

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZRulesCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 93;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            corner = MakeText(c.transform, 16, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-28, 24), new Vector2(620, 40), new Vector2(1, 0));
            corner.color = new Color(0.72f, 0.55f, 1f, 0.85f);

            root = Box(c.transform, "KuralPaneli", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 820), new Color(0.03f, 0.055f, 0.065f, 0.98f));
            Box(root.transform, "Çizgi", new Vector2(0.5f, 1), Vector2.zero, new Vector2(860, 4), new Color(0.72f, 0.55f, 1f), new Vector2(0.5f, 1));
            MakeText(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -46), new Vector2(760, 26), new Vector2(0, 0.5f)).text = "<color=#B98CFF>ARGOS  ·  DENEY PROTOKOLÜ</color>";
            MakeText(root.transform, 44, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -92), new Vector2(760, 60), new Vector2(0, 0.5f)).text = "KURALLAR";
            MakeText(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -46), new Vector2(300, 26), new Vector2(1, 0.5f)).text = "<color=#7d8a88>ESC  ·  KAPAT</color>";

            // mod seçimi
            Button mb = RowButton(root.transform, "Mod", -160, out modeText);
            mb.onClick.AddListener(() => { Mode = (Mode + 1) % 3; Resend(); });
            AddRight(mb, () => { Mode = (Mode + 2) % 3; Resend(); });

            rowsGo = new GameObject("Satırlar", typeof(RectTransform));
            rowsGo.transform.SetParent(root.transform, false);
            RectTransform rr = (RectTransform)rowsGo.transform;
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            for (int i = 0; i < All.Length; i++)
            {
                int k = i;
                Button b = RowButton(rowsGo.transform, All[i].label, -230 - i * 58, out valueTexts[i]);
                b.onClick.AddListener(() => { Step(k, +1); });
                AddRight(b, () => Step(k, -1));
            }

            Button reset = Box(root.transform, "Varsayilan", new Vector2(0, 0), new Vector2(50, 36), new Vector2(230, 52), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(0, 0)).AddComponent<Button>();
            MakeText(reset.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230, 52), new Vector2(0.5f, 0.5f)).text = "VARSAYILAN";
            reset.onClick.AddListener(() => { foreach (Rule r in All) r.Value = r.def; PlayerPrefs.Save(); Refresh(); Resend(); });
            Button close = Box(root.transform, "Kapat", new Vector2(1, 0), new Vector2(-50, 36), new Vector2(230, 52), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(1, 0)).AddComponent<Button>();
            MakeText(close.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230, 52), new Vector2(0.5f, 0.5f)).text = "<color=#B98CFF>KAPAT  ›</color>";
            close.onClick.AddListener(() => root.SetActive(false));
            Button ed = Box(root.transform, "OdaEditoru", new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(260, 52), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(0.5f, 0)).AddComponent<Button>();
            MakeText(ed.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 52), new Vector2(0.5f, 0.5f)).text = "<color=#FFAD52>ODA EDİTÖRÜ  ›</color>";
            ed.onClick.AddListener(() => { root.SetActive(false); IZRoomEditor.Open(); });
            MakeText(root.transform, 14, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(340, 40), new Vector2(0.5f, 0.5f)).text =
                "<color=#7d8a88>Sol tık artır · sağ tık azalt\nOdayı kuranın kuralları geçerli</color>";

            root.SetActive(false);
            Refresh();
        }

        void Step(int i, int dir)
        {
            Rule r = All[i];
            int v = r.Value + dir * r.step;
            if (v > r.max) v = r.min; else if (v < r.min) v = r.max;
            r.Value = v;
            PlayerPrefs.Save();
            if (Mode != 2) Mode = 2; // bir değeri değiştirmek özel moda geçirir
            Refresh();
            Resend();
        }

        void Refresh()
        {
            int m = Mode;
            string w = IZWeekly.Week + ". HAFTA: " + IZWeekly.ThisWeek.name;
            modeText.text = "‹  " + (m == 0 ? "STANDART" : m == 1 ? "HAFTANIN DENEYİ" : "ÖZEL") + "  ›";
            if (m == 1) modeText.text += "\n<size=13><color=#B98CFF>" + w + "</color></size>";
            for (int i = 0; i < All.Length; i++)
            {
                Rule r = All[i];
                valueTexts[i].text = "‹  " + (m == 2 ? r.Value : r.def) + r.unit + "  ›";
                valueTexts[i].color = m == 2 ? new Color(0.88f, 0.93f, 0.94f) : new Color(0.45f, 0.53f, 0.55f);
            }
        }

        void LateUpdate() { if (root.activeSelf) Refresh(); }

        Button RowButton(Transform parent, string label, float y, out Text value)
        {
            MakeText(parent, 24, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, y), new Vector2(380, 40), new Vector2(0, 0.5f)).text = label;
            GameObject g = Box(parent, "Satır " + label, new Vector2(0, 1), new Vector2(430, y), new Vector2(380, 48), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(0, 0.5f));
            Box(g.transform, "Vurgu", new Vector2(0, 0.5f), Vector2.zero, new Vector2(4, 48), new Color(0.72f, 0.55f, 1f), new Vector2(0, 0.5f)).GetComponent<Image>().raycastTarget = false;
            Button b = g.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            value = MakeText(g.transform, 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380, 48), new Vector2(0.5f, 0.5f));
            return b;
        }

        static void AddRight(Button b, Action act)
        {
            EventTrigger trig = b.gameObject.AddComponent<EventTrigger>();
            EventTrigger.Entry e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            e.callback.AddListener(d => { if (((PointerEventData)d).button == PointerEventData.InputButton.Right) act(); });
            trig.triggers.Add(e);
        }

        GameObject Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Vector2? pivot = null)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            g.AddComponent<Image>().color = color;
            return g;
        }

        Text MakeText(Transform parent, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2 pivot)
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
