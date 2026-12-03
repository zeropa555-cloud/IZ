// ============================================================================
// İZ · IZGameHud.cs
// Mekanik: Oyun ekranı: süre, can, kartlar, rol, olay yazıları, Gözetmen'in tuzak paneli, nabız
//          kızarması, sonuç ekranı, Esc duraklatma.
// Neden:   Arayüzü kendisi kurar; iki rolün farklı bilgisini tek HUD'da yönetmek için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Oyun ekranı: süre, can, kartlar, rolün, olay yazıları; Gözetmen'in tuzak paneli; kenar kızarması (nabız);
    /// sonuç ekranı; Esc ile duraklatma. Arayüzü kendisi kurar (yazı tipi ve görselleri kurucu bağlar).
    /// </summary>
    public class IZGameHud : MonoBehaviour
    {
        public static bool Paused { get; private set; }

        [Header("Kurucu bağlar")]
        public Font titleFont;
        public Font bodyFont;
        public Font monoFont;
        public Sprite panelSprite;
        public Sprite buttonSprite;
        public Sprite dotSprite;

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f, 1f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f, 1f);
        static readonly Color Red = new Color(1f, 0.32f, 0.28f, 1f);
        static readonly Color Light = new Color(0.91f, 0.95f, 0.93f, 1f);
        static readonly Color Body = new Color(0.78f, 0.85f, 0.86f, 1f);
        static readonly Color Dim = new Color(0.50f, 0.60f, 0.63f, 1f);
        static readonly Color ButtonBg = new Color(0.035f, 0.10f, 0.13f, 0.92f);
        static readonly Color SlowCol = new Color(0.36f, 0.62f, 1f, 1f);
        static readonly Color BlindCol = new Color(0.72f, 0.45f, 1f, 1f);

        Transform canvas;
        Image recDot, vignette;
        Text roundLine, roleLine, timer, phaseLabel, livesLabel, cardsLabel, toast, hint;
        Image[] lifeDots = new Image[3];
        CanvasGroup toastGroup;
        float toastUntil;

        // gözetmen paneli
        GameObject watcherPanel;
        Text budgetLabel, reasonLabel;
        Image budgetFill;
        Button spikeButton, alarmButton, slowButton, blindButton, readyButton;
        Image spikeBg, alarmBg, slowBg, blindBg;
        Image blackout;
        float blindUntil;

        // kaçan hazırlık mesajı
        GameObject runnerPrep;

        // sonuç
        GameObject resultPanel;
        Text resultTitle, resultSub, resultStats, resultWait, readVerdict, readValue, revealLabel;
        Canvas hudCanvas;
        Text scoreLine, nextLabel;
        GameObject finalPanel;
        Text finalWinner, finalScore, finalTable, finalWait, finalProfile;
        bool profileRecorded;
        int profileDelta;
        Button rematchButton, finalMenuButton;
        Image readFill;
        float readShown;
        float resultSince;
        Button nextButton, menuButton, clipButton;
        Text clipLabel;
        int clipRound = -1;

        // duraklat
        GameObject pausePanel;

        int lastPhase = -1;

        void Awake()
        {
            Paused = false;
        }

        void OnEnable() => IZRound.OnEvent += OnRoundEvent;
        void OnDisable() => IZRound.OnEvent -= OnRoundEvent;

        void Start()
        {
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (titleFont == null) titleFont = fallback;
            if (bodyFont == null) bodyFont = fallback;
            if (monoFont == null) monoFont = fallback;
            Build();
        }

        // ───────────────────────── ARAYÜZ KURULUMU ─────────────────────────
        void Build()
        {
            GameObject canvasObject = new GameObject("Oyun HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas c = canvasObject.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 20;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvas = canvasObject.transform;
            hudCanvas = c;

            // nabız: kenar kızarması
            vignette = Img("Nabız", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, MakeVignette(), new Color(1f, 0.1f, 0.08f, 0f));
            // karartma tuzağı: kaçanın ekranı kararır (HUD yazıları üstte kalır)
            blackout = Img("Karartma", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, null, new Color(0.01f, 0.0f, 0.02f, 0f));

            // sol üst: kayıt, deneme, rol
            Vector2 TL = new Vector2(0, 1);
            recDot = Img("Kayıt", canvas, TL, TL, new Vector2(78, -66), new Vector2(14, 14), dotSprite, Red);
            Txt("Kayıt Yazı", canvas, monoFont, "KAYIT", 22, Red, TextAnchor.MiddleLeft, TL, new Vector2(96, -66), new Vector2(300, 30), new Vector2(0, 0.5f));
            roundLine = Txt("Deneme", canvas, monoFont, "", 20, Dim, TextAnchor.MiddleLeft, TL, new Vector2(70, -100), new Vector2(700, 30), new Vector2(0, 0.5f));
            roleLine = Txt("Rol", canvas, titleFont, "", 26, Teal, TextAnchor.MiddleLeft, TL, new Vector2(70, -138), new Vector2(800, 40), new Vector2(0, 0.5f));

            // üst orta: süre
            Vector2 TC = new Vector2(0.5f, 1);
            timer = Txt("Süre", canvas, titleFont, "", 72, Light, TextAnchor.MiddleCenter, TC, new Vector2(0, -78), new Vector2(400, 90), new Vector2(0.5f, 0.5f));
            phaseLabel = Txt("Aşama", canvas, monoFont, "", 20, Teal, TextAnchor.MiddleCenter, TC, new Vector2(0, -132), new Vector2(600, 30), new Vector2(0.5f, 0.5f));

            // sağ üst: can ve kart
            Vector2 TR = new Vector2(1, 1);
            livesLabel = Txt("Can Yazı", canvas, monoFont, "CAN", 20, Dim, TextAnchor.MiddleRight, TR, new Vector2(-170, -66), new Vector2(200, 30), new Vector2(1, 0.5f));
            for (int i = 0; i < 3; i++)
                lifeDots[i] = Img("Can " + (i + 1), canvas, TR, TR, new Vector2(-140 + i * 34, -66), new Vector2(22, 22), dotSprite, Red);
            cardsLabel = Txt("Kart", canvas, monoFont, "", 22, Amber, TextAnchor.MiddleRight, TR, new Vector2(-70, -104), new Vector2(500, 30), new Vector2(1, 0.5f));

            // orta: olay yazısı
            toast = Txt("Olay", canvas, titleFont, "", 54, Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1600, 80), new Vector2(0.5f, 0.5f));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;

            // alt: ipucu
            hint = Txt("İpucu", canvas, monoFont, "", 19, Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(1600, 30), new Vector2(0.5f, 0.5f));

            BuildWatcherPanel();
            BuildRunnerPrep();
            BuildResult();
            BuildFinal();
            BuildPause();
            scoreLine = Txt("Puan Satırı", canvas, monoFont, "", 19, Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -170), new Vector2(1100, 30), new Vector2(0.5f, 0.5f));
        }

        void BuildWatcherPanel()
        {
            Vector2 ML = new Vector2(0, 0.5f);
            RectTransform panel = Rect("Tuzak Paneli", canvas, ML, ML, new Vector2(40, -20), new Vector2(380, 690), new Vector2(0, 0.5f));
            Image bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = panelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = panelSprite != null ? Color.white : new Color(0.02f, 0.05f, 0.065f, 0.95f);
            watcherPanel = panel.gameObject;
            Vector2 TL = new Vector2(0, 1);
            Txt("Kod", panel, monoFont, "GÖZETMEN  ·  HAZIRLIK", 16, Amber, TextAnchor.MiddleLeft, TL, new Vector2(28, -32), new Vector2(330, 24), new Vector2(0, 0.5f));
            Txt("Başlık", panel, titleFont, "TUZAK KUR", 36, Light, TextAnchor.MiddleLeft, TL, new Vector2(26, -72), new Vector2(330, 50), new Vector2(0, 0.5f));

            spikeButton = TrapButton(panel, "DİKEN", "3 P", "Can götürür, başa döndürür.", new Vector2(28, -108), out spikeBg);
            alarmButton = TrapButton(panel, "ALARM", "2 P", "Süreden 5 saniye düşer.", new Vector2(28, -184), out alarmBg);
            slowButton = TrapButton(panel, "YAPIŞKAN", "2 P", "Kaçanı 3 saniye yavaşlatır.", new Vector2(28, -260), out slowBg);
            blindButton = TrapButton(panel, "KARARTMA", "2 P", "Kaçanın ekranı 3 saniye kararır.", new Vector2(28, -336), out blindBg);
            spikeButton.onClick.AddListener(() => { IZTrapField.Selected = IZTrapType.Spike; Click(); });
            alarmButton.onClick.AddListener(() => { IZTrapField.Selected = IZTrapType.Alarm; Click(); });
            slowButton.onClick.AddListener(() => { IZTrapField.Selected = IZTrapType.Slow; Click(); });
            blindButton.onClick.AddListener(() => { IZTrapField.Selected = IZTrapType.Blind; Click(); });

            budgetLabel = Txt("Bütçe", panel, monoFont, "BÜTÇE", 18, Body, TextAnchor.MiddleLeft, TL, new Vector2(28, -442), new Vector2(330, 26), new Vector2(0, 0.5f));
            Img("Bütçe Arka", panel, TL, TL, new Vector2(28, -470), new Vector2(324, 8), null, new Color(0.12f, 0.16f, 0.2f, 1f), new Vector2(0, 0.5f));
            budgetFill = Img("Bütçe Dolu", panel, TL, TL, new Vector2(28, -470), new Vector2(324, 8), null, Amber, new Vector2(0, 0.5f));
            Txt("Kontroller", panel, monoFont, "SOL TIK  kur\nSAĞ TIK  kaldır", 17, Dim, TextAnchor.UpperLeft, TL, new Vector2(28, -498), new Vector2(330, 50), new Vector2(0, 1));
            reasonLabel = Txt("Neden", panel, bodyFont, "", 17, Amber, TextAnchor.UpperLeft, TL, new Vector2(28, -552), new Vector2(330, 30), new Vector2(0, 1));
            readyButton = Button(panel, "HAZIRIM  ›", new Vector2(28, -600), new Vector2(324, 58), TL, Teal);
            readyButton.onClick.AddListener(() => { if (IZRound.Instance != null) IZRound.Instance.WatcherReady(); Click(); });
        }

        Button TrapButton(Transform parent, string name, string cost, string desc, Vector2 pos, out Image bg)
        {
            Vector2 TL = new Vector2(0, 1);
            RectTransform rect = Rect("Tuzak " + name, parent, TL, TL, pos, new Vector2(324, 70), new Vector2(0, 1));
            bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = buttonSprite;
            bg.type = Image.Type.Sliced;
            bg.color = ButtonBg;
            Button b = rect.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            Txt("Ad", rect, titleFont, name, 24, Light, TextAnchor.MiddleLeft, TL, new Vector2(18, -22), new Vector2(220, 32), new Vector2(0, 0.5f));
            Txt("Bedel", rect, monoFont, cost, 18, Amber, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-18, -22), new Vector2(100, 30), new Vector2(1, 0.5f));
            Txt("Açıklama", rect, bodyFont, desc, 16, Body, TextAnchor.MiddleLeft, TL, new Vector2(18, -50), new Vector2(300, 24), new Vector2(0, 0.5f));
            return b;
        }

        void BuildRunnerPrep()
        {
            Vector2 BC = new Vector2(0.5f, 0);
            RectTransform box = Rect("Kaçan Hazırlık", canvas, BC, BC, new Vector2(0, 110), new Vector2(980, 120), new Vector2(0.5f, 0));
            Image bg = box.gameObject.AddComponent<Image>();
            bg.sprite = panelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = panelSprite != null ? Color.white : new Color(0.02f, 0.05f, 0.065f, 0.95f);
            Txt("Başlık", box, titleFont, "GÖZETMEN TUZAK KURUYOR", 32, Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(940, 44), new Vector2(0.5f, 0.5f));
            Txt("Açıklama", box, bodyFont, "Tuzakları göremezsin. Odaya bak: hangi iki kartı alacaksın? Kaçışta tuzağa yaklaşınca nabzın hızlanır.", 20, Body,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(940, 30), new Vector2(0.5f, 0.5f));
            runnerPrep = box.gameObject;
        }

        void BuildResult()
        {
            RectTransform root = Rect("Sonuç", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.55f);
            resultPanel = root.gameObject;
            Vector2 C = new Vector2(0.5f, 0.5f);
            Txt("Kod", root, monoFont, "ARGOS  ·  DENEME SONUCU", 18, Teal, TextAnchor.MiddleCenter, C, new Vector2(0, 230), new Vector2(900, 30), C);
            resultTitle = Txt("Başlık", root, titleFont, "", 104, Light, TextAnchor.MiddleCenter, C, new Vector2(0, 160), new Vector2(1400, 130), C);
            resultSub = Txt("Alt", root, bodyFont, "", 26, Body, TextAnchor.MiddleCenter, C, new Vector2(0, 82), new Vector2(1400, 40), C);
            // OKUMA: Gözetmen kaçanı ne kadar okudu
            Txt("Okuma Kod", root, monoFont, "OKUMA", 18, Dim, TextAnchor.MiddleRight, C, new Vector2(-280, 26), new Vector2(200, 30), new Vector2(1f, 0.5f));
            Img("Okuma Zemin", root, C, C, new Vector2(-260, 26), new Vector2(420, 10), null, new Color(1f, 1f, 1f, 0.12f), new Vector2(0f, 0.5f));
            readFill = Img("Okuma Dolgu", root, C, C, new Vector2(-260, 26), new Vector2(0, 10), null, Red, new Vector2(0f, 0.5f));
            readValue = Txt("Okuma Değer", root, monoFont, "", 30, Light, TextAnchor.MiddleLeft, C, new Vector2(180, 26), new Vector2(160, 40), new Vector2(0f, 0.5f));
            readVerdict = Txt("Okuma Hüküm", root, titleFont, "", 46, Light, TextAnchor.MiddleCenter, C, new Vector2(0, -28), new Vector2(1400, 60), C);
            resultStats = Txt("İstatistik", root, monoFont, "", 20, Dim, TextAnchor.MiddleCenter, C, new Vector2(0, -78), new Vector2(1500, 32), C);
            nextButton = Button(root, "SONRAKİ DENEME  ·  ROLLER DEĞİŞİR  ›", new Vector2(0, -150), new Vector2(620, 66), C, Teal);
            nextButton.onClick.AddListener(() => { if (IZRound.Instance != null) IZRound.Instance.NextRound(); Click(); });
            menuButton = Button(root, "MENÜYE DÖN", new Vector2(0, -228), new Vector2(320, 56), C, Body);
            menuButton.onClick.AddListener(() => { if (IZRound.Instance != null) IZRound.Instance.ReturnToMenu(); });
            clipButton = Button(root, "KLİBİ KAYDET  ·  GIF", new Vector2(0, -296), new Vector2(320, 50), C, Amber);
            clipLabel = clipButton.GetComponentInChildren<Text>();
            clipButton.onClick.AddListener(SaveClip);
            resultWait = Txt("Bekle", root, monoFont, "Ev sahibi (Denek 07) sonraki denemeyi başlatabilir.", 18, Dim, TextAnchor.MiddleCenter, C, new Vector2(0, -150), new Vector2(900, 30), C);
            // açıklama sırasında ekranın üstünde
            revealLabel = Txt("Açıklama Yazısı", canvas, monoFont, "", 24, Teal, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(1400, 40), C);
            // butonların pivotu orta olsun
            foreach (Button b in new[] { nextButton, menuButton, clipButton }) ((RectTransform)b.transform).pivot = new Vector2(0.5f, 0.5f);
            resultPanel.SetActive(false);
        }

        void BuildFinal()
        {
            RectTransform root = Rect("Maç Sonu", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.62f);
            finalPanel = root.gameObject;
            Vector2 C = new Vector2(0.5f, 0.5f);
            Txt("Kod", root, monoFont, "ARGOS  ·  MAÇ SONU", 18, Teal, TextAnchor.MiddleCenter, C, new Vector2(0, 330), new Vector2(900, 30), C);
            Txt("Soru", root, titleFont, "KAPI KİME AÇILDI", 54, Light, TextAnchor.MiddleCenter, C, new Vector2(0, 268), new Vector2(1400, 70), C);
            finalWinner = Txt("Kazanan", root, titleFont, "", 112, Teal, TextAnchor.MiddleCenter, C, new Vector2(0, 160), new Vector2(1600, 140), C);
            finalScore = Txt("Skor", root, monoFont, "", 30, Light, TextAnchor.MiddleCenter, C, new Vector2(0, 64), new Vector2(1400, 44), C);
            finalTable = Txt("Tablo", root, monoFont, "", 20, Body, TextAnchor.UpperCenter, C, new Vector2(0, 16), new Vector2(1400, 200), new Vector2(0.5f, 1f));
            finalTable.supportRichText = true;
            finalProfile = Txt("Profil", root, monoFont, "", 22, Amber, TextAnchor.MiddleCenter, C, new Vector2(0, -186), new Vector2(1400, 32), C);
            finalProfile.supportRichText = true;
            rematchButton = Button(root, "TEKRAR OYNA  ·  YENİ MAÇ  ›", new Vector2(0, -236), new Vector2(560, 64), C, Teal);
            rematchButton.onClick.AddListener(() => { if (IZRound.Instance != null) IZRound.Instance.Rematch(); Click(); });
            finalMenuButton = Button(root, "MENÜYE DÖN", new Vector2(0, -306), new Vector2(320, 56), C, Body);
            finalMenuButton.onClick.AddListener(() => { if (IZRound.Instance != null) IZRound.Instance.ReturnToMenu(); });
            finalWait = Txt("Bekle", root, monoFont, "Ev sahibi (Denek 07) yeni maç başlatabilir.", 18, Dim, TextAnchor.MiddleCenter, C, new Vector2(0, -230), new Vector2(900, 30), C);
            foreach (Button b in new[] { rematchButton, finalMenuButton }) ((RectTransform)b.transform).pivot = new Vector2(0.5f, 0.5f);
            finalPanel.SetActive(false);
        }

        void UpdateFinal(IZRound round)
        {
            int w = round.Winner;
            finalWinner.text = round.CoopMode.Value ? (w == 0 ? "SİZE" : w == 1 ? "ARGOS KAZANDI" : "KİMSEYE")
                : w == 0 ? "DENEK 07" : w == 1 ? "DENEK 13" : w == 2 ? "DENEK 21" : "KİMSEYE";
            finalWinner.color = w == 0 ? Teal : w == 1 ? Amber : w == 2 ? new Color(0.75f, 0.92f, 0.3f) : Dim;
            finalScore.text = round.CoopMode.Value ? $"SİZ   {round.Score07.Value}      —      {round.Score13.Value}   ARGOS"
                : round.SabotageMode.Value
                ? $"DENEK 07  {round.Score07.Value}    —    DENEK 13  {round.Score13.Value}    —    DENEK 21  {round.Score21.Value}"
                : $"DENEK 07   {round.Score07.Value}      —      {round.Score13.Value}   DENEK 13";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            bool sab3 = round.SabotageMode.Value;
            sb.Append(round.CoopMode.Value ? "<color=#7A8C90>DENEME   KAÇAN      SONUÇ       OKUMA     SİZ     ARGOS</color>\n"
                    : sab3 ? "<color=#7A8C90>DENEME   KAÇAN      SONUÇ       OKUMA     07      13      21</color>\n"
                           : "<color=#7A8C90>DENEME   KAÇAN      SONUÇ       OKUMA     07      13</color>\n");
            for (int i = 0; i < round.Records.Count; i++)
            {
                IZRoundRecord r = round.Records[i];
                string res = r.result == (byte)IZResult.Escaped ? "KAÇTI    " : r.result == (byte)IZResult.Caught ? "YAKALANDI" : "SÜRE     ";
                sb.Append($"  {r.round:00}     DENEK {(r.runner == 0 ? "07" : r.runner == 2 ? "21" : "13")}   {res}   %{r.read,3}     +{r.points07,-4}  +{r.points13,-4}" + (sab3 ? $"  +{r.points21,-4}" : "") + "\n");
            }
            finalTable.text = sb.ToString();

            // profil: maç bitince bir kez kaydet (tablo tamamlanınca)
            if (!profileRecorded && round.Records.Count >= round.MatchRounds.Value)
            {
                profileRecorded = true;
                profileDelta = IZProfile.RecordMatch(round);
            }
            if (profileRecorded)
            {
                IZProfileData pd = IZProfile.Data;
                string d = profileDelta >= 0 ? $"<color=#3DD4BF>+{profileDelta}</color>" : $"<color=#FF6B5E>{profileDelta}</color>";
                finalProfile.text = $"{pd.name}  ·  {IZProfile.RankTitle(pd.rating)}  ·  OKUMA PUANI {pd.rating}  ({d})";
            }
            else finalProfile.text = "";
            rematchButton.gameObject.SetActive(round.IsServer);
            finalWait.enabled = !round.IsServer;
        }

        void BuildPause()
        {
            RectTransform root = Rect("Duraklat", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.7f);
            pausePanel = root.gameObject;
            Vector2 C = new Vector2(0.5f, 0.5f);
            Txt("Başlık", root, titleFont, "DURAKLATILDI", 60, Light, TextAnchor.MiddleCenter, C, new Vector2(0, 110), new Vector2(900, 80), C);
            Txt("Not", root, bodyFont, "Oyun diğer bilgisayarda devam ediyor.", 22, Dim, TextAnchor.MiddleCenter, C, new Vector2(0, 50), new Vector2(900, 34), C);
            Button resume = Button(root, "DEVAM", new Vector2(0, -30), new Vector2(320, 60), C, Teal);
            Button settings = Button(root, "AYARLAR", new Vector2(0, -104), new Vector2(320, 60), C, Amber);
            Button leave = Button(root, "ODADAN AYRIL", new Vector2(0, -178), new Vector2(320, 60), C, Red);
            foreach (Button b in new[] { resume, settings, leave }) ((RectTransform)b.transform).pivot = new Vector2(0.5f, 0.5f);
            settings.onClick.AddListener(IZSettingsUI.Open);
            resume.onClick.AddListener(() => SetPaused(false));
            leave.onClick.AddListener(() => { SetPaused(false); if (IZNet.Instance != null) IZNet.Instance.Leave(); });
            pausePanel.SetActive(false);
        }

        // ───────────────────────── HER KARE ─────────────────────────
        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !IZSettingsUI.EatsEscape) SetPaused(!Paused);
            if (recDot != null) recDot.enabled = (Time.unscaledTime * 1.4f) % 1f < 0.6f;
            if (hudCanvas != null && hudCanvas.enabled == IZCutscene.Playing) hudCanvas.enabled = !IZCutscene.Playing; // ara sahnede HUD gizli

            IZRound round = IZRound.Instance;
            bool live = round != null && round.IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (!live)
            {
                SetAll(false);
                hint.text = NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening
                    ? "Bu sahne menüden, iki denek bağlandıktan sonra açılır.  (Editörde IZ_Giris'ten Play'e bas.)"
                    : "Bağlanılıyor...";
                timer.text = "";
                return;
            }

            IZPhase phase = round.CurrentPhase;
            bool runner = round.LocalIsRunner;
            bool spotter = round.LocalIsSpotter;
            bool watcher = round.LocalIsWatcher;
            string me = IZRound.SubjectName(NetworkManager.Singleton.LocalClientId);

            roundLine.text = $"DENEME {round.RoundNumber.Value:00} / {round.MatchRounds.Value:00}   ·   {PhaseName(phase)}";
            bool sab = round.SabotageMode.Value;
            bool saboteur = round.LocalIsSaboteur;
            bool coop = round.CoopMode.Value;
            scoreLine.text = phase == IZPhase.Waiting ? "" : coop
                ? $"PUAN     SİZ  {round.Score07.Value}     ·     ARGOS  {round.Score13.Value}"
                : sab
                ? $"PUAN     DENEK 07  {round.Score07.Value}     ·     DENEK 13  {round.Score13.Value}     ·     DENEK 21  {round.Score21.Value}"
                : $"PUAN     DENEK 07  {round.Score07.Value}     ·     DENEK 13  {round.Score13.Value}";
            roleLine.text = runner ? $"SEN: KAÇAN  ·  {me}" : spotter ? $"SEN: GÖZCÜ  ·  {me}" : saboteur ? $"SEN: SABOTAJCI  ·  {me}"
                : IZSpectate.Local ? "SEYİRCİ" : $"SEN: GÖZETMEN  ·  {me}";
            roleLine.color = runner ? Teal : spotter || saboteur ? new Color(0.72f, 0.45f, 1f) : Amber;

            float remaining = round.Remaining;
            bool timed = phase == IZPhase.Prep || phase == IZPhase.Run;
            timer.text = timed ? $"{Mathf.CeilToInt(remaining) / 60}:{Mathf.CeilToInt(remaining) % 60:00}" : "";
            timer.color = phase == IZPhase.Run && remaining <= 10f ? Red : Light;
            phaseLabel.text = phase == IZPhase.Prep ? "HAZIRLIK" : phase == IZPhase.Run ? "KAÇIŞ" : "";

            int lives = round.Lives.Value;
            for (int i = 0; i < lifeDots.Length; i++)
            {
                lifeDots[i].color = i < lives ? Red : new Color(Dim.r, Dim.g, Dim.b, 0.3f);
                lifeDots[i].enabled = phase != IZPhase.Waiting;
            }
            livesLabel.enabled = phase != IZPhase.Waiting;
            cardsLabel.text = phase == IZPhase.Waiting ? "" : $"KART  {round.CardsTaken} / {round.cardsNeeded}" + (round.ExitOpen ? "   ·   ÇIKIŞ AÇIK" : "");
            cardsLabel.color = round.ExitOpen ? Teal : Amber;

            // gözetmen paneli
            bool showWatcher = watcher && phase == IZPhase.Prep;
            watcherPanel.SetActive(showWatcher && !Paused);
            if (showWatcher)
            {
                budgetLabel.text = $"BÜTÇE  {round.Budget.Value} / {round.startBudget}";
                RectTransform fill = budgetFill.rectTransform;
                fill.sizeDelta = new Vector2(324f * Mathf.Clamp01(round.Budget.Value / (float)Mathf.Max(1, round.startBudget)), 8f);
                spikeBg.color = IZTrapField.Selected == IZTrapType.Spike ? new Color(0.30f, 0.07f, 0.06f, 0.95f) : ButtonBg;
                alarmBg.color = IZTrapField.Selected == IZTrapType.Alarm ? new Color(0.30f, 0.18f, 0.05f, 0.95f) : ButtonBg;
                slowBg.color = IZTrapField.Selected == IZTrapType.Slow ? new Color(0.07f, 0.15f, 0.32f, 0.95f) : ButtonBg;
                blindBg.color = IZTrapField.Selected == IZTrapType.Blind ? new Color(0.20f, 0.09f, 0.32f, 0.95f) : ButtonBg;
                spikeButton.interactable = round.Budget.Value >= IZRound.Cost(IZTrapType.Spike);
                alarmButton.interactable = round.Budget.Value >= IZRound.Cost(IZTrapType.Alarm);
                slowButton.interactable = round.Budget.Value >= IZRound.Cost(IZTrapType.Slow);
                blindButton.interactable = round.Budget.Value >= IZRound.Cost(IZTrapType.Blind);
                readyButton.interactable = round.Traps.Count > 0;
                reasonLabel.text = IZTrapField.PreviewReason;
            }
            runnerPrep.SetActive((runner || spotter) && phase == IZPhase.Prep && !Paused);

            // ipucu satırı
            bool hasPast = HasPastTrace(round);
            if (spotter && (phase == IZPhase.Prep || phase == IZPhase.Run))
                hint.text = $"<color=#B98CFF>GÖZCÜSÜN</color>   ·   Tuzakları göremezsin   ·   Yere SOL TIK: {IZRound.SubjectName(round.RunnerId.Value)} için işaret koy   ·   Sesli konuşun";
            else if (phase == IZPhase.Prep)
                hint.text = watcher
                    ? (hasPast ? "Yerdeki çizgiler kaçanın önceki yolları. Onu oku, tuzağı oraya kur." : "Kaçanın yolunu tahmin et. Süre bitince ya da HAZIRIM deyince kaçış başlar.")
                    : (hasPast ? "Yerdeki çizgiler senin önceki kaçışların. Gözetmen de onları görüyor." : "");
            else if (phase == IZPhase.Run)
            {
                if (runner)
                {
                    if (round.FakeActive)
                        hint.text = $"<color=#B98CFF>SAHTE İZ AÇIK  ·  {Mathf.CeilToInt(round.FakeRemaining)} sn  ·  Gözetmen seni odanın aynasında görüyor, izin de orada</color>";
                    else
                        hint.text = "WASD yürü   ·   Shift koş (ses izi bırakır)   ·   Boşluk zıpla   ·   2 kart al, çıkışa koş" +
                                    (round.FakesLeft.Value > 0 ? "   ·   <color=#B98CFF>F  sahte iz</color>" : "");
                }
                else if (round.MovesLeft.Value > 0)
                    hint.text = "TUZAK TAŞIMA HAKKI: 1   ·   " + (string.IsNullOrEmpty(IZTrapField.PreviewReason) ? "Taşımak için bir tuzağa tıkla" : IZTrapField.PreviewReason);
                else hint.text = "Kaçışı izle. Tuzaklarına yaklaştıkça onun nabzı hızlanıyor.";
            }
            else hint.text = "";

            // nabız kızarması
            float beat = Mathf.Clamp01(1f - IZHeartbeat.SinceBeat / 0.35f);
            Color v = vignette.color;
            v.a = runner && phase == IZPhase.Run ? IZHeartbeat.Intensity * (0.25f + 0.45f * beat) : 0f;
            vignette.color = v;

            // karartma: kaçan için 3 sn neredeyse siyah, sonra açılır
            float bl = runner && phase == IZPhase.Run ? Mathf.Clamp01((blindUntil - Time.unscaledTime) / 0.6f) : 0f;
            Color bc = blackout.color;
            bc.a = bl * 0.96f;
            blackout.color = bc;

            // olay yazısı
            toastGroup.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.4f);

            // sonuç
            // sonuç: önce açıklama (yol baştan çizilir, tuzaklar görünür), sonra puan ekranı
            if (phase == IZPhase.Result && (int)phase != lastPhase) { resultSince = Time.unscaledTime; readShown = 0f; }
            bool revealing = phase == IZPhase.Result && (IZTraceView.Revealing || Time.unscaledTime - resultSince < 0.4f);
            revealLabel.text = revealing ? "AÇIKLAMA  ·  TUZAKLAR VE KAÇIŞIN İZİ" : "";
            bool showResult = phase == IZPhase.Result && !revealing;
            resultPanel.SetActive(showResult && !Paused);
            if (showResult)
            {
                UpdateResult(round, runner || spotter);
                if (clipRound != round.RoundNumber.Value && !IZClip.Busy)
                {
                    clipRound = round.RoundNumber.Value;
                    clipButton.interactable = true;
                    if (clipLabel != null) clipLabel.text = "KLİBİ KAYDET  ·  GIF";
                }
            }
            bool showFinal = phase == IZPhase.Final && !IZCutscene.Playing;
            finalPanel.SetActive(showFinal && !Paused);
            if (phase != IZPhase.Final) profileRecorded = false;
            if (showFinal) UpdateFinal(round);

            if ((int)phase != lastPhase)
            {
                lastPhase = (int)phase;
                if (phase == IZPhase.Result && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(round.IsServer ? nextButton.gameObject : menuButton.gameObject);
                if (phase == IZPhase.Final && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(round.IsServer ? rematchButton.gameObject : finalMenuButton.gameObject);
            }
        }

        void UpdateResult(IZRound round, bool localRunner)
        {
            IZResult result = round.CurrentResult;
            string runnerName = IZRound.SubjectName(round.RunnerId.Value);
            switch (result)
            {
                case IZResult.Escaped:
                    resultTitle.text = "KAÇTI";
                    resultTitle.color = Teal;
                    resultSub.text = localRunner ? "Gözetmen'i atlattın." : $"{runnerName} seni atlattı.";
                    break;
                case IZResult.Caught:
                    resultTitle.text = "YAKALANDI";
                    resultTitle.color = Red;
                    resultSub.text = localRunner ? "Gözetmen seni okudu." : $"{runnerName}'i okudun.";
                    break;
                default:
                    resultTitle.text = "SÜRE BİTTİ";
                    resultTitle.color = Amber;
                    resultSub.text = localRunner ? "Çıkışa yetişemedin." : $"{runnerName} çıkışa yetişemedi.";
                    break;
            }
            int spent = 0;
            for (int i = 0; i < round.Traps.Count; i++) if (round.Traps[i].Spent) spent++;
            string closest = round.ClosestCall.Value >= 0f ? $"   ·   EN YAKIN GEÇİŞ {round.ClosestCall.Value:0.0} m" : "";
            resultStats.text = $"SÜRE {round.RunTime.Value:0.0} sn   ·   KALAN CAN {round.Lives.Value}   ·   KART {round.CardsTaken}/{round.cardsNeeded}   ·   BASILAN TUZAK {spent}/{round.Traps.Count}{closest}";

            // OKUMA puanı: çubuk dolarak gelir
            int read = Mathf.Max(0, round.ReadScore.Value);
            readShown = Mathf.MoveTowards(readShown, read, Time.unscaledDeltaTime * 90f);
            bool readHim = read >= 50;
            Color readColor = readHim ? Red : Teal;
            readFill.rectTransform.sizeDelta = new Vector2(420f * readShown / 100f, 10f);
            readFill.color = readColor;
            readValue.text = $"%{Mathf.RoundToInt(readShown)}";
            readValue.color = readColor;
            if (round.ReadScore.Value < 0) readVerdict.text = "";
            else if (localRunner)
            {
                readVerdict.text = readHim ? "SENİ OKUDU" : "ONU ATLATTIN";
                readVerdict.color = readHim ? Red : Teal;
            }
            else
            {
                readVerdict.text = readHim ? "ONU OKUDUN" : "SENİ ATLATTI";
                readVerdict.color = readHim ? Amber : Red;
            }
            nextButton.gameObject.SetActive(round.IsServer);
            if (nextLabel == null) nextLabel = nextButton.GetComponentInChildren<Text>();
            if (nextLabel != null) nextLabel.text = round.LastRound ? "MAÇ SONUCU  ·  KAPI KİME AÇILDI  ›" : IZRound.GhostMode ? "SONRAKİ KOŞU  ·  HAYALETE KARŞI  ›" : round.CoopMode.Value ? "SONRAKİ DENEME  ·  GÖZCÜ KAÇAR  ›" : "SONRAKİ DENEME  ·  ROLLER DEĞİŞİR  ›";
            resultWait.enabled = !round.IsServer;
            resultStats.text += round.SabotageMode.Value
                ? $"\nBU DENEME:   DENEK 07  +{round.LastPoints07.Value}     ·     DENEK 13  +{round.LastPoints13.Value}     ·     DENEK 21  +{round.LastPoints21.Value}"
                : $"\nBU DENEME:   DENEK 07  +{round.LastPoints07.Value}     ·     DENEK 13  +{round.LastPoints13.Value}";
        }

        static bool HasPastTrace(IZRound round)
        {
            if (round.Trace == null) return false;
            byte tag = round.RunnerTag;
            int current = round.RoundNumber.Value;
            for (int i = 0; i < round.Trace.Count; i++)
                if (round.Trace[i].who == tag && round.Trace[i].round != current) return true;
            return false;
        }

        void OnRoundEvent(IZEvent e, int arg)
        {
            IZRound round = IZRound.Instance;
            bool runner = round != null && round.LocalIsRunner;
            switch (e)
            {
                case IZEvent.SpikeHit:
                    Toast(runner ? "DİKEN!  ·  BAŞA DÖNDÜN" : "YAKALADIN  ·  −1 CAN", Red);
                    if (IZSfx.Instance != null) IZSfx.Instance.Heartbeat(1.3f);
                    break;
                case IZEvent.AlarmHit:
                    Toast($"ALARM  ·  −{arg} SANİYE", Amber);
                    if (IZSfx.Instance != null) IZSfx.Instance.Click();
                    break;
                case IZEvent.Card:
                    Toast($"KART {(char)('A' + arg)} ALINDI", Amber);
                    if (IZSfx.Instance != null) IZSfx.Instance.Hover();
                    break;
                case IZEvent.ExitOpen:
                    Toast(runner ? "ÇIKIŞ AÇIK  ·  KOŞ!" : "ÇIKIŞ AÇILDI", Teal);
                    break;
                case IZEvent.RoundStart:
                    Toast($"DENEME {arg:00}", Light);
                    break;
                case IZEvent.SlowHit:
                    Toast(runner ? "YAPIŞKAN ZEMİN  ·  YAVAŞLADIN" : "YAPIŞTI  ·  YAVAŞLADI", SlowCol);
                    if (IZSfx.Instance != null) IZSfx.Instance.Click();
                    break;
                case IZEvent.BlindHit:
                    if (runner) blindUntil = Time.unscaledTime + Mathf.Max(1, arg);
                    Toast(runner ? "KARARTMA" : "KARARTTIN  ·  ŞU AN KÖR", BlindCol);
                    if (IZSfx.Instance != null) IZSfx.Instance.Heartbeat(1.1f);
                    break;
                case IZEvent.TrapMoved:
                    Toast(runner ? "ODADA BİR ŞEY DEĞİŞTİ..." : "TUZAK TAŞINDI", Amber);
                    if (IZSfx.Instance != null) IZSfx.Instance.Hover();
                    break;
                case IZEvent.RunStart:
                    Toast(runner ? "KAÇ!" : "KAÇIŞ BAŞLADI", Teal);
                    if (IZSfx.Instance != null) IZSfx.Instance.Click();
                    break;
            }
        }

        /// <summary>Bu denemenin izini GIF klip olarak kaydet (Resimler/İZ Klipleri) ve klasörü aç.</summary>
        void SaveClip()
        {
            if (IZClip.Busy) return;
            Click();
            if (clipLabel != null) clipLabel.text = "KAYDEDİLİYOR...";
            clipButton.interactable = false;
            IZClip.SaveRound(this, (ok, info) =>
            {
                if (this == null) return;
                if (clipLabel != null) clipLabel.text = ok ? "KLİP KAYDEDİLDİ" : "KLİBİ KAYDET  ·  GIF";
                clipButton.interactable = !ok;
                Toast(ok ? "KLİP KAYDEDİLDİ  ·  Resimler / İZ Klipleri" : "KLİP KAYDEDİLEMEDİ", ok ? Teal : Red);
                if (ok)
                {
                    try { Application.OpenURL(new System.Uri(System.IO.Path.GetDirectoryName(info)).AbsoluteUri); }
                    catch (System.Exception e) { Debug.LogWarning("İZ klip: klasör açılamadı: " + e.Message); }
                }
            });
        }

        void Toast(string message, Color color)
        {
            if (this == null || toast == null) return; // arayüz henüz kurulmadı ya da bu HUD yok edildi
            toast.text = message;
            toast.color = color;
            toastUntil = Time.unscaledTime + 2.2f;
        }

        void SetPaused(bool value)
        {
            Paused = value;
            if (pausePanel != null) pausePanel.SetActive(value);
        }

        void SetAll(bool on)
        {
            if (watcherPanel != null) watcherPanel.SetActive(on);
            if (runnerPrep != null) runnerPrep.SetActive(on);
            if (resultPanel != null) resultPanel.SetActive(on);
            if (finalPanel != null) finalPanel.SetActive(on);
            if (scoreLine != null) scoreLine.text = "";
            foreach (Image d in lifeDots) if (d != null) d.enabled = on;
            if (livesLabel != null) livesLabel.enabled = on;
            if (cardsLabel != null) cardsLabel.text = "";
            if (roundLine != null) roundLine.text = "";
            if (roleLine != null) roleLine.text = "";
            if (phaseLabel != null) phaseLabel.text = "";
        }

        static string PhaseName(IZPhase phase)
        {
            switch (phase)
            {
                case IZPhase.Prep: return "HAZIRLIK";
                case IZPhase.Run: return "KAÇIŞ";
                case IZPhase.Result: return "SONUÇ";
                case IZPhase.Final: return "MAÇ SONU";
                default: return "BEKLENİYOR";
            }
        }

        static void Click()
        {
            if (IZSfx.Instance != null) IZSfx.Instance.Click();
        }

        // ───────────────────────── YARDIMCILAR ─────────────────────────
        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        static Image Img(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Sprite sprite, Color color, Vector2? pivot = null)
        {
            RectTransform rect = Rect(name, parent, anchorMin, anchorMax, pos, size, pivot ?? new Vector2(0.5f, 0.5f));
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text Txt(string name, Transform parent, Font font, string content, int size, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pos, Vector2 box, Vector2 pivot)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, pos, box, pivot);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        Button Button(Transform parent, string label, Vector2 pos, Vector2 size, Vector2 anchor, Color accent)
        {
            RectTransform rect = Rect("Buton " + label, parent, anchor, anchor, pos, size, new Vector2(0, 1));
            Image bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = buttonSprite;
            bg.type = Image.Type.Sliced;
            bg.color = ButtonBg;
            Button b = rect.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            ColorBlock colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.6f, 1.6f, 1.6f, 1f);
            colors.selectedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            colors.colorMultiplier = 2f;
            b.colors = colors;
            RectTransform bar = Rect("Vurgu", rect, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(5, 0), new Vector2(0, 0.5f));
            Image barImg = bar.gameObject.AddComponent<Image>();
            barImg.color = accent;
            barImg.raycastTarget = false;
            Txt("Yazı", rect, titleFont, label, 22, Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            return b;
        }

        static Sprite MakeVignette()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                    float a = Mathf.Clamp01((d - 0.55f) / 0.6f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
