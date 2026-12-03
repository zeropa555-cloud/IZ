// ============================================================================
// İZ · IZSettings.cs
// Mekanik: Oyuncu ayarları: ses, fare hassasiyeti, ekran, grafik (PlayerPrefs); menüde ve
//          duraklatmada açılır.
// Neden:   Farklı bilgisayarlarda rahat oynanabilmesi için.
// ============================================================================

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Oyuncu ayarları (kalıcı, PlayerPrefs): ses, fare hassasiyeti, ekran, grafik.
    /// Oyun açılırken kendiliğinden uygulanır; menüde ve duraklatma ekranında AYARLAR butonuyla açılır.
    /// </summary>
    public static class IZSettings
    {
        const string P = "IZ_Ayar_";

        public static float Master { get => PlayerPrefs.GetFloat(P + "Ana", 1f); set { PlayerPrefs.SetFloat(P + "Ana", value); AudioListener.volume = value; } }
        public static float Music { get => PlayerPrefs.GetFloat(P + "Muzik", 0.8f); set => PlayerPrefs.SetFloat(P + "Muzik", value); }
        public static float Sfx { get => PlayerPrefs.GetFloat(P + "Efekt", 1f); set => PlayerPrefs.SetFloat(P + "Efekt", value); }
        /// <summary>0 = Türkçe, 1 = English. İlk açılışta sistem dili Türkçe değilse İngilizce.</summary>
        public static int Language { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "Dil", Application.systemLanguage == SystemLanguage.Turkish ? 0 : 1), 0, 1); set => PlayerPrefs.SetInt(P + "Dil", value); }
        /// <summary>Renk körü filtresi: 0 kapalı, 1 protanopi, 2 döteranopi, 3 tritanopi.</summary>
        public static int ColorBlind { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "RenkKoru", 0), 0, 3); set => PlayerPrefs.SetInt(P + "RenkKoru", value); }
        /// <summary>Nabzı sesin yanında ekranda da göster (işitme engelli oyuncular için).</summary>
        public static bool PulseMeter { get => PlayerPrefs.GetInt(P + "NabizGosterge", 0) == 1; set => PlayerPrefs.SetInt(P + "NabizGosterge", value ? 1 : 0); }
        public static float Voice { get => PlayerPrefs.GetFloat(P + "Sesli", 0.8f); set => PlayerPrefs.SetFloat(P + "Sesli", value); }
        /// <summary>0 = bas-konuş (V), 1 = açık mikrofon, 2 = sesli sohbet kapalı.</summary>
        public static int VoiceMode { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "SesliMod", 0), 0, 2); set => PlayerPrefs.SetInt(P + "SesliMod", value); }
        /// <summary>Fare hassasiyeti çarpanı (1 = varsayılan).</summary>
        public static float Sensitivity { get => PlayerPrefs.GetFloat(P + "Fare", 1f); set => PlayerPrefs.SetFloat(P + "Fare", value); }
        public static bool InvertY { get => PlayerPrefs.GetInt(P + "TersY", 0) == 1; set => PlayerPrefs.SetInt(P + "TersY", value ? 1 : 0); }
        public static bool VSync { get => PlayerPrefs.GetInt(P + "VSync", 1) == 1; set { PlayerPrefs.SetInt(P + "VSync", value ? 1 : 0); QualitySettings.vSyncCount = value ? 1 : 0; } }
        public static int Quality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(P + "Kalite", QualitySettings.GetQualityLevel()), 0, QualitySettings.names.Length - 1);
            set { PlayerPrefs.SetInt(P + "Kalite", value); QualitySettings.SetQualityLevel(value, true); QualitySettings.vSyncCount = VSync ? 1 : 0; }
        }
        public static bool FullScreen { get => PlayerPrefs.GetInt(P + "Tam", 1) == 1; set => PlayerPrefs.SetInt(P + "Tam", value ? 1 : 0); }

        /// <summary>Ekranın desteklediği çözünürlükler (büyükten küçüğe, tekrarsız).</summary>
        public static List<Vector2Int> Resolutions()
        {
            List<Vector2Int> list = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height))
                .Where(v => v.x >= 1024).Distinct().OrderByDescending(v => v.x * v.y).ToList();
            if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
            return list;
        }

        public static Vector2Int Resolution
        {
            get
            {
                int w = PlayerPrefs.GetInt(P + "En", 0), h = PlayerPrefs.GetInt(P + "Boy", 0);
                return w > 0 && h > 0 ? new Vector2Int(w, h) : new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            }
            set { PlayerPrefs.SetInt(P + "En", value.x); PlayerPrefs.SetInt(P + "Boy", value.y); }
        }

        public static void ApplyScreen()
        {
#if !UNITY_EDITOR
            Vector2Int r = Resolution;
            Screen.SetResolution(r.x, r.y, FullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
        }

        public static void Save() => PlayerPrefs.Save();

        public static void ResetAll()
        {
            foreach (string k in new[] { "Ana", "Muzik", "Efekt", "Fare", "TersY", "VSync", "Kalite", "Tam", "En", "Boy", "Sesli", "SesliMod", "Dil", "RenkKoru", "NabizGosterge" }) PlayerPrefs.DeleteKey(P + k);
            ApplyAll();
            Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyAll()
        {
            AudioListener.volume = Master;
            if (PlayerPrefs.HasKey(P + "Kalite")) QualitySettings.SetQualityLevel(Quality, true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            if (PlayerPrefs.HasKey(P + "En") || PlayerPrefs.HasKey(P + "Tam")) ApplyScreen();
        }
    }

    /// <summary>Ayarlar penceresi (kodla kurulur, sahneler arası kalır). IZSettingsUI.Open() ile açılır.</summary>
    public class IZSettingsUI : MonoBehaviour
    {
        static IZSettingsUI instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;
        /// <summary>Kapandığı kare (aynı karedeki ESC'yi başkası yakalamasın diye).</summary>
        public static int ClosedFrame = -1;
        /// <summary>Bu karedeki ESC ayarlar penceresine ait mi?</summary>
        public static bool EatsEscape => IsOpen || ClosedFrame == Time.frameCount;

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f);
        static readonly Color Light = new Color(0.93f, 0.96f, 0.96f);
        static readonly Color Body = new Color(0.74f, 0.82f, 0.84f);
        static readonly Color Dim = new Color(0.45f, 0.55f, 0.58f);
        static readonly Color PanelBg = new Color(0.02f, 0.05f, 0.065f, 0.97f);
        static readonly Color ButtonBg = new Color(0.07f, 0.13f, 0.16f, 1f);

        GameObject root;
        Font fTitle, fBody, fMono;
        Text resText, screenText, qualityText, vsyncText, invertText, voiceText, langText, colorBlindText, pulseText;
        float cx; // sütun kaydırması
        readonly List<System.Action> refreshers = new List<System.Action>();
        GameObject previousSelected;

        public static void Open()
        {
            if (instance == null)
            {
                GameObject go = new GameObject("IZ Ayarlar");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<IZSettingsUI>();
                instance.Build();
            }
            instance.Show();
        }

        void Show()
        {
            previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            foreach (System.Action r in refreshers) r();
            RefreshTexts();
            root.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close()
        {
            IZSettings.Save();
            root.SetActive(false);
            ClosedFrame = Time.frameCount;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(previousSelected);
        }

        void Update()
        {
            if (!IsOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        // ───────────────────────── KURULUM ─────────────────────────
        void Build()
        {
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            IZMenu menu = IZMenu.Instance;
            fTitle = menu != null && menu.titleText != null ? menu.titleText.font : builtin;
            fBody = menu != null && menu.taglineText != null ? menu.taglineText.font : fTitle;
            fMono = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : fBody;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            RectTransform r = Rect("Ayarlar", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            r.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
            root = r.gameObject;

            Vector2 C = new Vector2(0.5f, 0.5f);
            RectTransform panel = Rect("Panel", r, C, C, Vector2.zero, new Vector2(1720, 780), C);
            panel.gameObject.AddComponent<Image>().color = PanelBg;
            Image edge = Rect("Çizgi", panel, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 4), new Vector2(0.5f, 1)).gameObject.AddComponent<Image>();
            edge.color = Teal;

            Vector2 TL = new Vector2(0, 1);
            Txt(panel, fMono, "ARGOS  ·  DENEK TERCİHLERİ", 18, Teal, TextAnchor.MiddleLeft, TL, new Vector2(60, -50), new Vector2(860, 26));
            Txt(panel, fTitle, "AYARLAR", 54, Light, TextAnchor.MiddleLeft, TL, new Vector2(58, -100), new Vector2(860, 70));

            // sol sütun: SES + KONTROL
            cx = 0f;
            float y = -170;
            Section(panel, "SES", y); y -= 44;
            SliderRow(panel, "Ana ses", y, 0f, 1f, () => IZSettings.Master, v => IZSettings.Master = v, v => Mathf.RoundToInt(v * 100) + "%"); y -= 56;
            SliderRow(panel, "Müzik", y, 0f, 1f, () => IZSettings.Music, v => IZSettings.Music = v, v => Mathf.RoundToInt(v * 100) + "%"); y -= 56;
            SliderRow(panel, "Efektler", y, 0f, 1f, () => IZSettings.Sfx, v => IZSettings.Sfx = v, v => Mathf.RoundToInt(v * 100) + "%"); y -= 56;
            SliderRow(panel, "Sesli sohbet", y, 0f, 1f, () => IZSettings.Voice, v => IZSettings.Voice = v, v => Mathf.RoundToInt(v * 100) + "%"); y -= 56;
            voiceText = CycleRow(panel, "Mikrofon", y, () => { IZSettings.VoiceMode = (IZSettings.VoiceMode + 1) % 3; }, () => { IZSettings.VoiceMode = (IZSettings.VoiceMode + 2) % 3; }); y -= 64;

            Section(panel, "KONTROL", y); y -= 44;
            SliderRow(panel, "Fare hassasiyeti", y, 0.3f, 2.5f, () => IZSettings.Sensitivity, v => IZSettings.Sensitivity = v, v => v.ToString("0.0") + "×"); y -= 56;
            invertText = CycleRow(panel, "Fareyi ters çevir (Y)", y, () => { IZSettings.InvertY = !IZSettings.InvertY; }, null);

            // sağ sütun: GÖRÜNTÜ + ERİŞİLEBİLİRLİK
            cx = 830f;
            y = -170;
            Section(panel, "GÖRÜNTÜ", y); y -= 44;
            screenText = CycleRow(panel, "Ekran", y, () => { IZSettings.FullScreen = !IZSettings.FullScreen; IZSettings.ApplyScreen(); }, null); y -= 56;
            resText = CycleRow(panel, "Çözünürlük", y, () => StepResolution(1), () => StepResolution(-1)); y -= 56;
            qualityText = CycleRow(panel, "Grafik kalitesi", y, () => StepQuality(1), () => StepQuality(-1)); y -= 56;
            vsyncText = CycleRow(panel, "Dikey senkron (V-Sync)", y, () => { IZSettings.VSync = !IZSettings.VSync; }, null); y -= 56;
            langText = CycleRow(panel, "Dil / Language", y, () => { IZSettings.Language = 1 - IZSettings.Language; }, null); y -= 64;

            Section(panel, "ERİŞİLEBİLİRLİK", y); y -= 44;
            colorBlindText = CycleRow(panel, "Renk körü filtresi", y, () => { IZSettings.ColorBlind = (IZSettings.ColorBlind + 1) % 4; }, () => { IZSettings.ColorBlind = (IZSettings.ColorBlind + 3) % 4; }); y -= 56;
            pulseText = CycleRow(panel, "Nabız göstergesi", y, () => { IZSettings.PulseMeter = !IZSettings.PulseMeter; }, null);
            cx = 0f;

            Vector2 BL = new Vector2(0, 0), BR = new Vector2(1, 0);
            Button reset = MakeButton(panel, "VARSAYILAN", BL, new Vector2(60, 40), new Vector2(240, 54), Dim, new Vector2(0, 0), out _);
            reset.onClick.AddListener(() => { IZSettings.ResetAll(); foreach (System.Action a in refreshers) a(); RefreshTexts(); });
            Button close = MakeButton(panel, "KAPAT  ›", BR, new Vector2(-60, 40), new Vector2(240, 54), Teal, new Vector2(1, 0), out _);
            close.onClick.AddListener(Close);
            Txt(panel, fMono, "ESC  ·  KAPAT", 16, Dim, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-60, -50), new Vector2(300, 26), new Vector2(1, 0.5f));

            root.SetActive(false);
        }

        void StepResolution(int dir)
        {
            List<Vector2Int> list = IZSettings.Resolutions();
            int i = list.IndexOf(IZSettings.Resolution);
            i = i < 0 ? 0 : (i + dir + list.Count) % list.Count;
            IZSettings.Resolution = list[i];
            IZSettings.ApplyScreen();
        }

        void StepQuality(int dir)
        {
            int n = QualitySettings.names.Length;
            IZSettings.Quality = (IZSettings.Quality + dir + n) % n;
        }

        void RefreshTexts()
        {
            Vector2Int res = IZSettings.Resolution;
            resText.text = $"‹  {res.x} × {res.y}  ›";
            screenText.text = IZSettings.FullScreen ? "TAM EKRAN" : "PENCERE";
            qualityText.text = "‹  " + QualitySettings.names[IZSettings.Quality].ToUpperInvariant() + "  ›";
            vsyncText.text = IZSettings.VSync ? "AÇIK" : "KAPALI";
            invertText.text = IZSettings.InvertY ? "AÇIK" : "KAPALI";
            langText.text = IZSettings.Language == 0 ? "TÜRKÇE" : "ENGLISH";
            string[] cb = { "KAPALI", "PROTANOPİ", "DÖTERANOPİ", "TRİTANOPİ" };
            colorBlindText.text = "‹  " + cb[IZSettings.ColorBlind] + "  ›";
            pulseText.text = IZSettings.PulseMeter ? "AÇIK" : "KAPALI";
            voiceText.text = "‹  " + (IZSettings.VoiceMode == 0 ? "BAS KONUŞ (V)" : IZSettings.VoiceMode == 1 ? "HEP AÇIK" : "KAPALI") + "  ›";
        }

        void Section(Transform parent, string label, float y)
        {
            Txt(parent, fMono, label, 18, Amber, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(cx + 60, y), new Vector2(400, 26));
            Image line = Rect("Çizgi", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(cx + 260, y), new Vector2(570, 1), new Vector2(0, 0.5f)).gameObject.AddComponent<Image>();
            line.color = new Color(0.2f, 0.28f, 0.3f);
            line.raycastTarget = false;
        }

        void SliderRow(Transform parent, string label, float y, float min, float max, System.Func<float> get, System.Action<float> set, System.Func<float, string> fmt)
        {
            Vector2 TL = new Vector2(0, 1);
            Txt(parent, fBody, label, 24, Body, TextAnchor.MiddleLeft, TL, new Vector2(cx + 60, y), new Vector2(330, 40));
            Text value = Txt(parent, fMono, "", 22, Light, TextAnchor.MiddleRight, TL, new Vector2(cx + 830, y), new Vector2(100, 34), new Vector2(1, 0.5f));

            RectTransform s = Rect("Kaydırıcı " + label, parent, TL, TL, new Vector2(cx + 400, y), new Vector2(310, 28), new Vector2(0, 0.5f));
            Slider slider = s.gameObject.AddComponent<Slider>();
            Image bg = Rect("Arka", s, new Vector2(0, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(0, 8), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.18f, 0.21f);
            RectTransform fillArea = Rect("Dolu Alan", s, new Vector2(0, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(0, 8), new Vector2(0.5f, 0.5f));
            RectTransform fill = Rect("Dolu", fillArea, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f));
            fill.gameObject.AddComponent<Image>().color = Teal;
            RectTransform handleArea = Rect("Tutamak Alanı", s, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20, 0), new Vector2(0.5f, 0.5f));
            RectTransform handle = Rect("Tutamak", handleArea, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(20, 0), new Vector2(0.5f, 0.5f));
            Image hImg = handle.gameObject.AddComponent<Image>();
            hImg.color = Light;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = hImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.direction = Slider.Direction.LeftToRight;
            slider.onValueChanged.AddListener(v => { set(v); value.text = fmt(v); });
            refreshers.Add(() => { slider.SetValueWithoutNotify(get()); value.text = fmt(get()); });
        }

        Text CycleRow(Transform parent, string label, float y, System.Action next, System.Action prev)
        {
            Vector2 TL = new Vector2(0, 1);
            Txt(parent, fBody, label, 24, Body, TextAnchor.MiddleLeft, TL, new Vector2(cx + 60, y), new Vector2(330, 40));
            Button b = MakeButton(parent, "", TL, new Vector2(cx + 400, y), new Vector2(430, 46), Teal, new Vector2(0, 0.5f), out Text t);
            b.onClick.AddListener(() => { next(); RefreshTexts(); });
            if (prev != null)
            {
                // sağ tık / sol yarı: geri
                EventTrigger trig = b.gameObject.AddComponent<EventTrigger>();
                EventTrigger.Entry e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                e.callback.AddListener(d =>
                {
                    PointerEventData p = (PointerEventData)d;
                    if (p.button == PointerEventData.InputButton.Right) { prev(); RefreshTexts(); }
                });
                trig.triggers.Add(e);
            }
            return t;
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color accent, Vector2 pivot, out Text text)
        {
            RectTransform r = Rect("Buton", parent, anchor, anchor, pos, size, pivot);
            Image bg = r.gameObject.AddComponent<Image>();
            bg.color = ButtonBg;
            Button b = r.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.5f, 1.5f, 1.5f, 1f);
            cb.selectedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            Image bar = Rect("Vurgu", r, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(4, 0), new Vector2(0, 0.5f)).gameObject.AddComponent<Image>();
            bar.color = accent;
            bar.raycastTarget = false;
            text = Txt(r, fMono, label, 20, Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            return b;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Text Txt(Transform parent, Font font, string content, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2? pivot = null)
        {
            RectTransform rt = Rect("Yazı", parent, anchor, anchor, pos, box, pivot ?? new Vector2(0, 0.5f));
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }
    }
}
