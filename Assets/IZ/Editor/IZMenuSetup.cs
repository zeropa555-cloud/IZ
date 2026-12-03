// ============================================================================
// İZ · IZMenuSetup.cs
// Mekanik: Editör aracı: giriş sahnesine ana menüyü kurar; elle düzenlenmişse tekrar kurmadan önce
//          sorar.
// Neden:   Menüyü kodla kurup elle yapılan değişiklikleri yanlışlıkla ezmemek için.
// ============================================================================

using System.IO;
using IZ;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// İZ > 3. Menüyü Kur : Giriş sahnesine ana menüyü kurar (intro bittikten sonra açılır).
/// Sadece menü nesnelerini (IZ Menü, IZ Menu Canvas, IZ Arka Plan, IZ Ses) siler ve yeniden kurar;
/// odaya, kameraya ve intro'ya dokunmaz. Menü elle düzenlendiyse tekrar çalıştırmadan önce sorar.
/// </summary>
public static class IZMenuSetup
{
    const string Root = "Assets/IZ";
    const string MenuScenePath = Root + "/Scenes/IZ_Giris.unity";
    const string UiFolder = Root + "/UI";
    const string LineMaterialPath = Root + "/Materials/IZ_Cizgi.mat";
    const string FontTitle = Root + "/Fonts/Poppins-SemiBold.ttf";
    const string FontBody = Root + "/Fonts/Poppins-Medium.ttf";
    const string FontMono = Root + "/Fonts/JetBrainsMono-Medium.ttf";

    internal static readonly string[] Owned = { "IZ Menü", "IZ Menu Canvas", "IZ Arka Plan", "IZ Ses" };

    internal static Font fTitle, fBody, fMono;
    internal static Sprite sPanel, sButton, sGradient, sDot, sScan, sBand;

    internal static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f, 1f);
    internal static readonly Color Light = new Color(0.91f, 0.95f, 0.93f, 1f);
    internal static readonly Color Body = new Color(0.78f, 0.85f, 0.86f, 1f);
    internal static readonly Color Dim = new Color(0.50f, 0.60f, 0.63f, 1f);
    internal static readonly Color Red = new Color(1f, 0.32f, 0.28f, 1f);
    internal static readonly Color Amber = new Color(1f, 0.68f, 0.32f, 1f);

    [MenuItem("İZ/3. Menüyü Kur", priority = 23)]
    public static void BuildMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) == null)
        {
            EditorUtility.DisplayDialog("İZ", "Giriş sahnesi yok. Önce \"İZ > 1. Sahneleri Kur\" menüsünü çalıştır.", "Tamam");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.OpenScene(MenuScenePath);
        bool exists = false;
        foreach (string name in Owned) exists |= GameObject.Find(name) != null;
        if (exists && IZBatch.Active && !IZBatch.Overwrite)
        {
            IZBatch.Log.Add("Menü zaten vardı, dokunulmadı.");
            return;
        }
        if (exists && !IZBatch.Active && !EditorUtility.DisplayDialog("İZ", "Menü zaten kurulu. Baştan kurulsun mu?\nMenüde elle yaptığın değişiklikler silinir " +
                "(oda, kamera ve intro'ya dokunulmaz).", "Baştan kur", "Vazgeç"))
            return;
        foreach (string name in Owned)
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        LoadAssets();
        if (Object.FindAnyObjectByType<IZIntro>() == null)
            Debug.LogWarning("İZ: Giriş sahnesinde intro yok. Menü intro beklemeden açılacak. (İZ > 2. Introyu Kur)");

        // ── arka plan ve ses ──
        GameObject bgObject = new GameObject("IZ Arka Plan");
        IZMenuBackground background = bgObject.AddComponent<IZMenuBackground>();
        GameObject room = GameObject.Find("IZ Oda");
        if (room == null) room = GameObject.Find("TrapRoom");
        background.roomRoot = room != null ? room.transform : null;
        background.runnerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/IZ_P_Denek.prefab");
        background.trapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/IZ_P_TuzakDiken.prefab");
        background.cam = Camera.main;
        background.lineMaterial = EnsureLineMaterial();

        GameObject sfxObject = new GameObject("IZ Ses");
        IZSfx sfx = sfxObject.AddComponent<IZSfx>();
        sfx.sfxSource = sfxObject.AddComponent<AudioSource>();
        sfx.ambientSource = sfxObject.AddComponent<AudioSource>();
        sfx.sfxSource.playOnAwake = false;
        sfx.ambientSource.playOnAwake = false;
        sfx.ambientSource.loop = true;

        // ── canvas ──
        GameObject canvasObject = new GameObject("IZ Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.layer = 5;
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50; // intro (100) bunun üstünde kalır
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        Transform c = canvasObject.transform;

        GameObject menuObject = new GameObject("IZ Menü");
        IZMenu menu = menuObject.AddComponent<IZMenu>();
        menu.background = background;
        menu.sfx = sfx;

        // ── ana menü grubu ──
        RectTransform menuRoot = Stretch("Ana Menü", c);
        CanvasGroup menuGroup = menuRoot.gameObject.AddComponent<CanvasGroup>();
        menu.menuGroup = menuGroup;

        RectTransform shade = Rect("Sol Gölge", menuRoot, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(1150, 0));
        Img(shade, sGradient, new Color(0, 0, 0, 0.95f), false);

        // vizör köşeleri (filmle aynı)
        Color corner = new Color(1, 1, 1, 0.35f);
        Corner(menuRoot, new Vector2(0, 1), new Vector2(40, -40), 1, -1, corner);
        Corner(menuRoot, new Vector2(1, 1), new Vector2(-40, -40), -1, -1, corner);
        Corner(menuRoot, new Vector2(0, 0), new Vector2(40, 40), 1, 1, corner);
        Corner(menuRoot, new Vector2(1, 0), new Vector2(-40, 40), -1, 1, corner);

        // ● KAYIT ve kamera adı
        RectTransform dot = Rect("Kayıt Işığı", menuRoot, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(78, -66), new Vector2(14, 14));
        menu.recDot = Img(dot, sDot, Red, false);
        Txt("Kayıt", menuRoot, fMono, "KAYIT", 22, Red, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(96, -66), new Vector2(300, 30));
        Text clock = Txt("Saat", menuRoot, fMono, "03:21:00   ·   KAM 00   ·   ANA MENÜ", 20, Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(70, -100), new Vector2(700, 30));
        Txt("Denekler", menuRoot, fMono, "DENEK 07  ·  DENEK 13", 20, Dim, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-70, -66), new Vector2(500, 30));

        // başlık bloğu
        RectTransform content = Rect("İçerik", menuRoot, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(150, 0), new Vector2(700, 900));
        menu.menuContent = content;
        menu.eyebrowText = Txt("Üst Yazı", content, fMono, IZLore.Eyebrow, 19, Teal, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 385), new Vector2(700, 30));
        Text ghostTeal = Txt("Başlık Gölge Turkuaz", content, fTitle, IZLore.GameTitle, 220, new Color(Teal.r, Teal.g, Teal.b, 0f), TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-14, 215), new Vector2(700, 240));
        Text ghostRed = Txt("Başlık Gölge Kırmızı", content, fTitle, IZLore.GameTitle, 220, new Color(Red.r, Red.g, Red.b, 0f), TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-6, 215), new Vector2(700, 240));
        menu.titleText = Txt("Başlık", content, fTitle, IZLore.GameTitle, 220, Light, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-10, 215), new Vector2(700, 240));
        RectTransform accent = Rect("Çizgi", content, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 92), new Vector2(150, 5));
        menu.titleAccent = Img(accent, null, Teal, false);
        menu.taglineText = Txt("Slogan", content, fBody, IZLore.Tagline, 30, Body, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 48), new Vector2(700, 44));

        string[] labels = { "OYNA", "NASIL OYNANIR", "ARŞİV", "İNTROYU İZLE", "ÇIKIŞ" };
        Button[] buttons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
            buttons[i] = MakeButton(content, labels[i], $"{i + 1:00}", new Vector2(0, 0.5f), new Vector2(4, -52 - i * 74), new Vector2(500, 62), 26);
        Chain(buttons);
        menu.menuHint = Txt("Buton Açıklaması", content, fBody, "", 21, Dim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -418), new Vector2(760, 34));
        menu.playButton = buttons[0];
        menu.howButton = buttons[1];
        menu.archiveButton = buttons[2];
        menu.introButton = buttons[3];
        menu.quitButton = buttons[4];

        Txt("Künye", menuRoot, fMono, "VARKHUN  ·  2026", 17, Dim, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0, 0.5f), new Vector2(154, 72), new Vector2(600, 30));
        Txt("Tuşlar", menuRoot, fMono, "↑↓  SEÇ      ENTER  ONAYLA      ESC  GERİ", 17, Dim, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(-80, 72), new Vector2(900, 30));

        // menüye dönünce gelen mesaj (ör. bağlantı koptu)
        menu.notice = Txt("Bildirim", menuRoot, fBody, "", 24, new Color(Amber.r, Amber.g, Amber.b, 0f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(1400, 40));

        // ARGOS canlı kayıt kutusu (sağ alt)
        RectTransform logBox = Rect("ARGOS Canlı Kayıt", menuRoot, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-80, 118), new Vector2(560, 196));
        Img(logBox, sButton, new Color(0.02f, 0.05f, 0.065f, 0.62f), true);
        RectTransform logLine = Rect("Çizgi", logBox, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(3, 0));
        Img(logLine, null, new Color(Teal.r, Teal.g, Teal.b, 0.8f), false);
        Txt("Başlık", logBox, fMono, "ARGOS  ·  CANLI KAYIT", 16, Teal, TextAnchor.MiddleLeft, TL, TL, new Vector2(24, -14), new Vector2(500, 24));
        Text logText = Txt("Satırlar", logBox, fMono, "", 17, Body, TextAnchor.UpperLeft, TL, TL, new Vector2(24, -46), new Vector2(520, 140), true);
        logText.lineSpacing = 1.1f;

        // kamera monitörü dokusu: tarama çizgileri + kayan parlak bant
        RectTransform scan = Stretch("Tarama Çizgileri", menuRoot);
        Image scanImage = Img(scan, sScan, new Color(1, 1, 1, 0.28f), false);
        scanImage.type = Image.Type.Tiled;
        RectTransform band = Rect("Tarama Bandı", menuRoot, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 260), new Vector2(0, 260));
        Img(band, sBand, Color.white, false);

        IZMenuFx fx = menuObject.AddComponent<IZMenuFx>();
        fx.title = menu.titleText;
        fx.ghostTeal = ghostTeal;
        fx.ghostRed = ghostRed;
        fx.clock = clock;
        fx.band = band;
        fx.log = logText;

        // ── paneller ──
        var backs = new System.Collections.Generic.List<Button>();

        // OYNA: online (oda kodu) ana yol, LAN (IP) yedek
        RectTransform playWin = Modal(c, "Panel Oyna", "BAĞLANTI  ·  ONLINE / LAN", "OYNA", new Vector2(980, 620), out CanvasGroup playPanel, out Text _, backs);
        menu.playPanel = playPanel;
        menu.playInfo = Txt("Bilgi", playWin, fBody, IZLore.PlayInfo, 22, Body, TextAnchor.UpperLeft, TL, TL, new Vector2(48, -150), new Vector2(884, 64), true);
        menu.hostButton = MakeButton(playWin, "ONLINE ODA KUR", "07", TL, new Vector2(48, -236), new Vector2(600, 70), 26);
        menu.lanHostButton = MakeButton(playWin, "LAN ODA KUR", "IP", TL, new Vector2(668, -236), new Vector2(264, 70), 22);
        Txt("Ev Sahibi Notu", playWin, fMono, "ODAYI KURAN DENEK 07 OLUR", 16, Dim, TextAnchor.MiddleLeft, TL, TL, new Vector2(48, -318), new Vector2(884, 24));
        Txt("Kod Başlık", playWin, fMono, "ODA KODU YA DA IP ADRESİ  ·  KATILAN DENEK 13 OLUR", 16, Dim, TextAnchor.MiddleLeft, TL, TL, new Vector2(48, -372), new Vector2(884, 24));
        menu.ipInput = MakeInput(playWin, new Vector2(48, -404), new Vector2(600, 66));
        menu.joinButton = MakeButton(playWin, "KATIL", "13", TL, new Vector2(668, -404), new Vector2(264, 66), 26);
        menu.playStatus = Txt("Durum", playWin, fBody, "", 20, Amber, TextAnchor.UpperLeft, TL, TL, new Vector2(48, -488), new Vector2(884, 50), true);

        // NASIL OYNANIR: okunan değil bakılan ekran — iki rol kartı + 3 adımlık akış
        RectTransform howWin = Modal(c, "Panel Nasıl Oynanır", "PROTOKOL  ·  KURALLAR", "NASIL OYNANIR", new Vector2(1300, 720), out CanvasGroup howPanel, out Text _, backs);
        menu.howPanel = howPanel;
        RoleCard(howWin, new Vector2(48, -140), Teal, IZLore.DenekRole, IZLore.DenekGoal, IZLore.DenekKeys, IZLore.DenekKeyLabels, IZLore.DenekLines);
        RoleCard(howWin, new Vector2(672, -140), Amber, IZLore.GozetmenRole, IZLore.GozetmenGoal, IZLore.GozetmenKeys, IZLore.GozetmenKeyLabels, IZLore.GozetmenLines);
        FlowStrip(howWin, new Vector2(48, -478));

        // ARŞİV
        RectTransform archWin = Modal(c, "Panel Arşiv", "ARGOS ARŞİVİ  ·  KYT-01", "ARŞİV", new Vector2(1300, 780), out CanvasGroup archivePanel, out Text archCode, backs);
        menu.archivePanel = archivePanel;
        menu.archiveCode = archCode;
        Button[] entries = new Button[IZLore.Archive.Length];
        for (int i = 0; i < entries.Length; i++)
            entries[i] = MakeButton(archWin, IZLore.Archive[i].title, $"{i + 1:00}", TL, new Vector2(48, -152 - i * 54), new Vector2(390, 48), 19);
        Chain(entries);
        menu.archiveEntries = entries;
        menu.archiveTitle = Txt("Kayıt Başlık", archWin, fTitle, "", 32, Light, TextAnchor.MiddleLeft, TL, TL, new Vector2(486, -152), new Vector2(766, 50));
        RectTransform archLine = Rect("Kayıt Çizgi", archWin, TL, TL, new Vector2(0, 0.5f), new Vector2(486, -194), new Vector2(90, 3));
        Img(archLine, null, Teal, false);
        menu.archiveBody = Txt("Kayıt Metin", archWin, fBody, "", 22, Body, TextAnchor.UpperLeft, TL, TL, new Vector2(486, -222), new Vector2(766, 430), true);
        menu.archiveBody.lineSpacing = 1.15f;

        menu.backButtons = backs.ToArray();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = menuObject;
        IZBatch.Log.Add("Menü kuruldu.");
        if (IZBatch.Active) return;
        EditorUtility.DisplayDialog("İZ menüsü kuruldu",
            "Giriş sahnesine ana menü eklendi. Play'e bas: intro bitince İZ yazısı kaybolur, menü soldan gelir.\n\n" +
            "Yazıların ve butonların yerini \"IZ Menu Canvas\" altından elle ayarlayabilirsin.", "Tamam");
    }

    internal static readonly Vector2 TL = new Vector2(0, 1);

    internal static void RoleCard(RectTransform parent, Vector2 pos, Color role, string roleName, string goal,
        string[] keys, string[] keyLabels, string[] lines)
    {
        RectTransform card = Rect("Kart " + roleName, parent, TL, TL, new Vector2(0, 1), pos, new Vector2(580, 310));
        Img(card, sButton, new Color(0.03f, 0.075f, 0.095f, 0.92f), true);
        RectTransform bar = Rect("Rol Çizgisi", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 5));
        Img(bar, null, role, false);
        Txt("Rol", card, fMono, roleName, 18, role, TextAnchor.MiddleLeft, TL, TL, new Vector2(30, -34), new Vector2(520, 26));
        Txt("Hedef", card, fTitle, goal, 32, Light, TextAnchor.MiddleLeft, TL, TL, new Vector2(28, -80), new Vector2(530, 48));

        // tuşlar: klavye tuşu görünümünde
        float x = 30f;
        for (int i = 0; i < keys.Length; i++)
        {
            float w = 30f + keys[i].Length * 13f;
            RectTransform cap = Rect("Tuş " + keys[i], card, TL, TL, new Vector2(0, 1), new Vector2(x, -132), new Vector2(w, 42));
            Img(cap, sButton, new Color(role.r * 0.22f, role.g * 0.22f, role.b * 0.22f, 1f), true);
            Txt("Yazı", cap, fMono, keys[i], 18, Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, 42));
            x += w + 10f;
            float lw = 14f + keyLabels[i].Length * 11f;
            Txt("Tuş Açıklama", card, fBody, keyLabels[i], 20, Body, TextAnchor.MiddleLeft, TL, TL, new Vector2(x, -153), new Vector2(lw, 30)).rectTransform.pivot = new Vector2(0, 0.5f);
            x += lw + 18f;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            float y = -210 - i * 44;
            RectTransform bullet = Rect("İşaret", card, TL, TL, new Vector2(0.5f, 0.5f), new Vector2(36, y), new Vector2(8, 8));
            Img(bullet, null, role, false);
            Txt("Satır", card, fBody, lines[i], 22, Body, TextAnchor.MiddleLeft, TL, new Vector2(0, 0.5f), new Vector2(54, y), new Vector2(500, 36));
        }
    }

    internal static void FlowStrip(RectTransform parent, Vector2 pos)
    {
        const float w = 340f, h = 84f, gap = 92f;
        for (int i = 0; i < IZLore.FlowSteps.Length; i++)
        {
            Vector2 p = pos + new Vector2(i * (w + gap), 0);
            RectTransform step = Rect("Adım " + IZLore.FlowSteps[i], parent, TL, TL, new Vector2(0, 1), p, new Vector2(w, h));
            Img(step, sButton, new Color(0.03f, 0.075f, 0.095f, 0.92f), true);
            Txt("No", step, fMono, $"{i + 1:00}", 18, Teal, TextAnchor.MiddleLeft, TL, new Vector2(0, 0.5f), new Vector2(24, -42), new Vector2(40, 30));
            Txt("Ad", step, fTitle, IZLore.FlowSteps[i], 26, Light, TextAnchor.MiddleLeft, TL, new Vector2(0, 0.5f), new Vector2(70, -30), new Vector2(260, 36));
            Txt("Süre", step, fMono, IZLore.FlowTimes[i], 17, Dim, TextAnchor.MiddleLeft, TL, new Vector2(0, 0.5f), new Vector2(70, -60), new Vector2(260, 26));
            if (i < IZLore.FlowSteps.Length - 1)
                Txt("Ok", parent, fTitle, "→", 40, new Color(Teal.r, Teal.g, Teal.b, 0.8f), TextAnchor.MiddleCenter, TL, new Vector2(0.5f, 0.5f),
                    p + new Vector2(w + gap / 2f, -h / 2f), new Vector2(gap, h));
        }
        Txt("Not", parent, fMono, IZLore.FlowNote, 18, Dim, TextAnchor.MiddleLeft, TL, new Vector2(0, 0.5f), pos + new Vector2(2, -h - 30), new Vector2(1204, 30));
    }

    // ───────────────────────── VARLIKLAR ─────────────────────────
    internal static void LoadAssets()
    {
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fTitle = AssetDatabase.LoadAssetAtPath<Font>(FontTitle) ?? fallback;
        fBody = AssetDatabase.LoadAssetAtPath<Font>(FontBody) ?? fallback;
        fMono = AssetDatabase.LoadAssetAtPath<Font>(FontMono) ?? fallback;
        if (!AssetDatabase.IsValidFolder(UiFolder)) AssetDatabase.CreateFolder(Root, "UI");

        sPanel = MakeSprite("Panel.png", 32, 32, (x, y) =>
        {
            bool edge = x < 2 || y < 2 || x > 29 || y > 29;
            return edge ? new Color(0.16f, 0.48f, 0.47f, 0.9f) : new Color(0.02f, 0.05f, 0.065f, 0.97f);
        }, new Vector4(4, 4, 4, 4));
        sButton = MakeSprite("Buton.png", 32, 32, (x, y) =>
        {
            bool edge = x < 1 || y < 1 || x > 30 || y > 30;
            return edge ? new Color(1, 1, 1, 1f) : new Color(1, 1, 1, 0.82f);
        }, new Vector4(3, 3, 3, 3));
        sGradient = MakeSprite("Gradyan.png", 512, 4, (x, y) =>
            new Color(0, 0, 0, Mathf.Pow(1f - x / 511f, 1.6f)), Vector4.zero);
        sScan = MakeSprite("Tarama.png", 4, 4, (x, y) => y == 3 ? new Color(0, 0, 0, 0.55f) : new Color(0, 0, 0, 0f), Vector4.zero, true);
        sBand = MakeSprite("Bant.png", 4, 128, (x, y) =>
            new Color(1, 1, 1, 0.045f * Mathf.Pow(Mathf.Sin(Mathf.PI * y / 127f), 2f)), Vector4.zero);
        sDot = MakeSprite("Nokta.png", 32, 32, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16, 16));
            return new Color(1, 1, 1, Mathf.Clamp01(15f - d));
        }, Vector4.zero);
    }

    internal static Sprite MakeSprite(string file, int w, int h, System.Func<int, int, Color> pixel, Vector4 border, bool tile = false)
    {
        string path = $"{UiFolder}/{file}";
        if (!File.Exists(path))
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixel(x, y));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = tile ? FilterMode.Point : FilterMode.Bilinear;
            importer.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spriteBorder = border;
            if (tile)
            {
                // döşeme (tiled) için sprite tam dikdörtgen olmalı; bu ayar TextureImporterSettings içinde
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    internal static Material EnsureLineMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(LineMaterialPath);
        if (material != null) return material;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        material = new Material(shader) { name = "IZ_Cizgi" };
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        AssetDatabase.CreateAsset(material, LineMaterialPath);
        return material;
    }

    // ───────────────────────── ARAYÜZ PARÇALARI ─────────────────────────
    internal static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return rect;
    }

    internal static RectTransform Stretch(string name, Transform parent) =>
        Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

    internal static Image Img(RectTransform rect, Sprite sprite, Color color, bool sliced)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        image.raycastTarget = false;
        return image;
    }

    internal static Text Txt(string name, Transform parent, Font font, string content, int size, Color color, TextAnchor align,
        Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, bool wrap = false)
    {
        RectTransform rect = Rect(name, parent, anchor, anchor, pivot, pos, box);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = true;
        text.raycastTarget = false;
        return text;
    }

    internal static void Corner(RectTransform parent, Vector2 anchor, Vector2 pos, int dirX, int dirY, Color color)
    {
        const float length = 80f, thick = 3f;
        RectTransform h = Rect("Köşe", parent, anchor, anchor, new Vector2(dirX > 0 ? 0 : 1, dirY > 0 ? 0 : 1), pos, new Vector2(length, thick));
        Img(h, null, color, false);
        RectTransform v = Rect("Köşe", parent, anchor, anchor, new Vector2(dirX > 0 ? 0 : 1, dirY > 0 ? 0 : 1), pos, new Vector2(thick, length));
        Img(v, null, color, false);
    }

    internal static Button MakeButton(Transform parent, string label, string number, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize)
    {
        RectTransform rect = Rect("Buton " + label, parent, anchor, anchor, new Vector2(0, anchor.y >= 1f ? 1 : 0.5f), pos, size);
        Image bg = Img(rect, sButton, new Color(0.035f, 0.10f, 0.13f, 0.78f), true);
        bg.raycastTarget = true;
        Button button = rect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = bg;
        rect.gameObject.AddComponent<CanvasGroup>();

        RectTransform accentRect = Rect("Vurgu", rect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(5, 0));
        Image accent = Img(accentRect, null, new Color(Teal.r, Teal.g, Teal.b, 0f), false);
        Text num = Txt("Numara", rect, fMono, number, Mathf.RoundToInt(fontSize * 0.68f), Dim, TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(60, size.y));
        Text text = Txt("Yazı", rect, fTitle, label, fontSize, Body, TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24 + fontSize * 2.1f, 0), new Vector2(size.x - 100, size.y));

        Text arrow = Txt("Ok", rect, fTitle, "›", Mathf.RoundToInt(fontSize * 1.3f), new Color(Teal.r, Teal.g, Teal.b, 0f), TextAnchor.MiddleRight,
            new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-34, 0), new Vector2(40, size.y));

        IZButtonFx fx = rect.gameObject.AddComponent<IZButtonFx>();
        fx.arrow = arrow;
        fx.accent = accent;
        fx.label = text;
        fx.number = num;
        fx.background = bg;
        fx.normalColor = Body;
        fx.hoverColor = Teal;
        return button;
    }

    internal static InputField MakeInput(Transform parent, Vector2 pos, Vector2 size)
    {
        RectTransform rect = Rect("IP Kutusu", parent, TL, TL, new Vector2(0, 1), pos, size);
        Image bg = Img(rect, sButton, new Color(0.02f, 0.06f, 0.08f, 0.95f), true);
        bg.raycastTarget = true;
        InputField input = rect.gameObject.AddComponent<InputField>();
        input.targetGraphic = bg;

        RectTransform textRect = Rect("Yazı", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        textRect.offsetMin = new Vector2(22, 4);
        textRect.offsetMax = new Vector2(-22, -4);
        Text text = textRect.gameObject.AddComponent<Text>();
        text.font = fMono;
        text.fontSize = 26;
        text.color = Light;
        text.alignment = TextAnchor.MiddleLeft;
        text.supportRichText = false;

        RectTransform phRect = Rect("İpucu", rect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        phRect.offsetMin = new Vector2(22, 4);
        phRect.offsetMax = new Vector2(-22, -4);
        Text placeholder = phRect.gameObject.AddComponent<Text>();
        placeholder.font = fMono;
        placeholder.fontSize = 24;
        placeholder.color = new Color(Dim.r, Dim.g, Dim.b, 0.6f);
        placeholder.alignment = TextAnchor.MiddleLeft;
        placeholder.text = "örn. K7XQ2P  ya da  192.168.1.20";

        input.textComponent = text;
        input.placeholder = placeholder;
        input.caretColor = Teal;
        input.selectionColor = new Color(Teal.r, Teal.g, Teal.b, 0.35f);
        input.characterLimit = 64;
        input.text = "";
        return input;
    }

    internal static RectTransform Modal(Transform canvas, string name, string code, string title, Vector2 size,
        out CanvasGroup group, out Text codeText, System.Collections.Generic.List<Button> backs)
    {
        RectTransform root = Stretch(name, canvas);
        Image dim = Img(root, null, new Color(0, 0, 0, 0.82f), false);
        dim.raycastTarget = true;
        group = root.gameObject.AddComponent<CanvasGroup>();

        RectTransform window = Rect("Pencere", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        Img(window, sPanel, Color.white, true).raycastTarget = true;
        RectTransform bar = Rect("Üst Çizgi", window, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 4));
        Img(bar, null, Teal, false);

        codeText = Txt("Kod", window, fMono, code, 18, Teal, TextAnchor.MiddleLeft, TL, TL, new Vector2(48, -36), new Vector2(size.x - 96, 28));
        Txt("Başlık", window, fTitle, title, 42, Light, TextAnchor.MiddleLeft, TL, TL, new Vector2(46, -70), new Vector2(size.x - 96, 60));

        Button back = MakeButton(window, "GERİ", "ESC", new Vector2(0, 0), new Vector2(48, 40), new Vector2(240, 56), 22);
        RectTransform backRect = (RectTransform)back.transform;
        backRect.pivot = new Vector2(0, 0);
        backRect.anchoredPosition = new Vector2(48, 40);
        backs.Add(back);

        root.gameObject.SetActive(false);
        return window;
    }

    internal static void Chain(Button[] buttons)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = buttons[(i - 1 + buttons.Length) % buttons.Length];
            nav.selectOnDown = buttons[(i + 1) % buttons.Length];
            buttons[i].navigation = nav;
        }
    }
}
