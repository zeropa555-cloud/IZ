// ============================================================================
// İZ · IZStory.cs
// Mekanik: ARGOS hikâye modu: bota karşı 5 bölüm; her bölümün kendi odası, kuralı ve hedefi;
//          geçince tesisin geçmişinden bir kayıt açılır.
// Neden:   Mekanikleri sırayla öğretirken dünyanın hikâyesini anlatmak için.
// ============================================================================

using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// ARGOS hikâye modu: bota karşı 5 bölüm. Her bölümün kendi odası, kuralı ve hedefi var;
    /// geçince bir sonraki bölüm ve tesisin geçmişinden bir kayıt açılır.
    /// Menüde sağ üstte TEK KİŞİ butonunun solundaki HİKÂYE butonundan açılır. Kendi kendine kurulur.
    /// </summary>
    [DefaultExecutionOrder(100)] // kural paneli ve haftalık deneyden SONRA uygulansın
    public class IZStory : MonoBehaviour
    {
        class Chapter
        {
            public string title, brief, goal, record;
            public int room, rounds;
            public Action<IZRound> apply;
            public Func<IZRound, bool> won;
        }

        static readonly Chapter[] Chapters =
        {
            new Chapter {
                title = "1 · UYANIŞ", room = 0, rounds = 2,
                brief = "Uyanın, Denek 07. Bugün sadece kuralları öğreneceksiniz. Bir kez kaçın, bir kez izleyin.",
                goal = "İki denemeyi de bitir.",
                record = "KYT-0001 · Tesisin ilk deneği bir mühendisti. Kapıyı açmak yerine kilidin şemasını çizdi. ARGOS o gün tahmin etmenin, engellemekten daha ucuz olduğunu öğrendi.",
                apply = r => { r.runSeconds = 50f; r.startBudget = 6; },
                won = r => true },
            new Chapter {
                title = "2 · İLK OKUMA", room = 0, rounds = 2,
                brief = "Denek 13'ün izleri yerde. Onun alışkanlığını gör ve tuzağı yoluna koy.",
                goal = "Gözetmenken en az %60 okuma yap.",
                record = "KYT-0047 · Denekler aynı odada üç kez koşunca %71'i ilk rotasını tekrarladı. ARGOS bu sayıya 'alışkanlığın ağırlığı' adını verdi.",
                apply = r => { r.startBudget = 9; },
                won = r => { foreach (IZRoundRecord x in r.Records) if (x.runner == 1 && x.read >= 60) return true; return false; } },
            new Chapter {
                title = "3 · SESSİZ KOŞU", room = 2, rounds = 2,
                brief = "Sunucu odası. Tek canın var. Nabzını dinle; hata yaparsan deneme biter.",
                goal = "Tek canla en az bir kez kaç.",
                record = "KYT-0112 · Kabinlerin ısısı denekleri yavaşlatıyordu. ARGOS soğutmayı kapattı. Daha hızlı koşan denekler daha kolay okunuyordu.",
                apply = r => { r.startLives = 1; r.runSeconds = 45f; },
                won = r => { foreach (IZRoundRecord x in r.Records) if (x.runner == 0 && (IZResult)x.result == IZResult.Escaped) return true; return false; } },
            new Chapter {
                title = "4 · AYNA", room = 1, rounds = 4,
                brief = "Arşivde iki sahte iz hakkın var. Bot da öyle. Kim kimi kandıracak?",
                goal = "Maçı kazan.",
                record = "KYT-0280 · Bir denek, izlendiğini bildiği için bilerek yanlış yoldan yürüdü. ARGOS ilk kez bir yalanı kaydetti ve bunu 'öğrenme' olarak işaretledi.",
                apply = r => { r.fakesPerRound = 2; },
                won = r => r.Score07.Value > r.Score13.Value },
            new Chapter {
                title = "5 · KAPININ ARKASI", room = 3, rounds = 6,
                brief = "Karantina. Gözetmenin bütçesi 12. Altı deneme. Kapı yalnızca birinize açılacak.",
                goal = "Altı denemelik maçı kazan.",
                record = "KYT-0001-B · Kapının arkasında başka bir oda var. Duvarları aynı. Ortasında bir sandalye ve bir ekran. Ekranda iki denek koşuyor. ARGOS izlemiyor; o odada izleyen sensin.",
                apply = r => { r.startBudget = 12; },
                won = r => r.Score07.Value > r.Score13.Value },
        };

        const string PrefDone = "IZ_HikayeBitti";
        public static int Done { get => Mathf.Clamp(PlayerPrefs.GetInt(PrefDone, 0), 0, Chapters.Length); set { PlayerPrefs.SetInt(PrefDone, value); PlayerPrefs.Save(); } }

        /// <summary>Oynanan bölüm (-1 = hikâye modunda değil).</summary>
        public static int Current { get; private set; } = -1;

        static IZStory instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;

        IZRound appliedTo;
        int savedRoom = -1;
        bool judged;
        GameObject menuButton, root, banner;
        Text bannerText, list, detail, startText;
        int selected;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Current = -1; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZStory");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZStory>();
        }

        void Awake() { Build(); }

        // ───────────── bölüm başlat / bitir ─────────────

        void StartChapter(int i)
        {
            if (IZNet.Instance == null || i > Done) return;
            Chapter c = Chapters[i];
            Current = i;
            judged = false;
            appliedTo = null;
            if (IZNet.RoomAvailable(c.room)) { savedRoom = IZNet.RoomChoice; IZNet.RoomChoice = c.room; }
            IZRound.PendingMatchRounds = c.rounds;
            root.SetActive(false);
            IZNet.Instance.HostSolo();
        }

        void Update()
        {
            IZRound r = IZRound.Instance;
            NetworkManager nm = NetworkManager.Singleton;
            bool running = nm != null && nm.IsListening;

            if (Current >= 0 && !running && (r == null || !r.IsSpawned))
            {
                // menüye dönüldü: kurucunun oda seçimi geri gelsin
                if (savedRoom >= 0 && IZRound.Instance == null) { IZNet.RoomChoice = savedRoom; savedRoom = -1; }
                if (IZMenu.Instance != null) { Current = -1; banner.SetActive(false); }
            }

            if (Current >= 0 && r != null && r.IsSpawned)
            {
                Chapter c = Chapters[Current];
                if (r != appliedTo) { appliedTo = r; c.apply(r); ShowBanner($"<color=#B98CFF>ARGOS  ·  HİKÂYE  ·  {c.title}</color>\n<size=20>{c.brief}</size>\n<size=17><color=#FFAD52>HEDEF: {c.goal}</color></size>", 9f); }
                if (r.CurrentPhase == IZPhase.Final && !judged)
                {
                    judged = true;
                    bool ok = c.won(r);
                    if (ok && Current + 1 > Done) Done = Current + 1;
                    ShowBanner(ok
                        ? $"<color=#3DD4BF>BÖLÜM TAMAMLANDI  ·  {c.title}</color>\n<size=18>Hikâye panelinde yeni bir kayıt açıldı.</size>"
                        : $"<color=#FF6B5E>BÖLÜM GEÇİLEMEDİ  ·  {c.title}</color>\n<size=18>Hedef: {c.goal}  ·  Menüden tekrar dene.</size>", 12f);
                }
            }
            if (banner.activeSelf && Time.unscaledTime > bannerUntil) banner.SetActive(false);

            IZMenu menu = IZMenu.Instance;
            bool show = menu != null && menu.SideButtonsVisible;
            if (menuButton.activeSelf != show) menuButton.SetActive(show);
            if (root.activeSelf)
            {
                if (menu == null || !menu.MenuVisible) root.SetActive(false);
                UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame) root.SetActive(false);
            }
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && list.font != f) foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;
        }

        float bannerUntil;
        void ShowBanner(string text, float seconds)
        {
            bannerText.text = text;
            banner.SetActive(true);
            bannerUntil = Time.unscaledTime + seconds;
        }

        // ───────────── panel ─────────────

        void Refresh()
        {
            int done = Done;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < Chapters.Length; i++)
            {
                string mark = i < done ? "<color=#3DD4BF>✓</color>" : i == done ? "<color=#FFAD52>›</color>" : "<color=#4a5a5e>·</color>";
                string name = i <= done ? Chapters[i].title : "<color=#4a5a5e>" + Chapters[i].title + "  ·  KİLİTLİ</color>";
                sb.Append(i == selected ? "<b>" : "").Append(mark).Append("  ").Append(name).Append(i == selected ? "</b>" : "").Append("\n\n");
            }
            list.text = sb.ToString();
            Chapter c = Chapters[selected];
            bool open = selected <= done;
            detail.text = open
                ? $"<color=#B98CFF>{c.title}</color>\n\n{c.brief}\n\n<color=#FFAD52>HEDEF: {c.goal}</color>\n<color=#7d8a88>{IZNet.RoomName(c.room)}  ·  {c.rounds} deneme  ·  bota karşı</color>"
                  + (selected < done ? $"\n\n<color=#3DD4BF>AÇILAN KAYIT</color>\n<i>{c.record}</i>" : "")
                : "<color=#4a5a5e>Bu bölüm kilitli. Önceki bölümü geç.</color>";
            startText.text = open ? (selected < done ? "TEKRAR OYNA  ›" : "BAŞLA  ›") : "KİLİTLİ";
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZStoryCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 93;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // TEK KİŞİ butonunun solu
            menuButton = Btn(c.transform, new Vector2(1, 1), new Vector2(-380, -234), new Vector2(200, 48), new Vector2(1, 1), "<color=#B98CFF>HİKÂYE  ›</color>", () =>
            {
                selected = Mathf.Min(Done, Chapters.Length - 1);
                root.SetActive(true);
                Refresh();
            });

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 860), new Color(0.03f, 0.055f, 0.065f, 0.99f), new Vector2(0.5f, 0.5f));
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(800, 26), new Vector2(0, 0.5f)).text = "<color=#B98CFF>ARGOS  ·  DENEK 07 DOSYASI</color>";
            Txt(root.transform, 42, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -84), new Vector2(800, 56), new Vector2(0, 0.5f)).text = "HİKÂYE";
            Txt(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -40), new Vector2(400, 26), new Vector2(1, 0.5f)).text = "<color=#7d8a88>ESC  ·  KAPAT</color>";

            // bölüm listesi: tıklanabilir satırlar
            for (int i = 0; i < Chapters.Length; i++)
            {
                int k = i;
                GameObject row = Box(root.transform, new Vector2(0, 1), new Vector2(40, -150 - i * 52), new Vector2(440, 46), new Color(0, 0, 0, 0), new Vector2(0, 1));
                row.AddComponent<Button>().onClick.AddListener(() => { selected = k; Refresh(); });
            }
            list = Txt(root.transform, 22, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(50, -160), new Vector2(440, 560), new Vector2(0, 1));
            list.lineSpacing = 0.98f;
            detail = Txt(root.transform, 21, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(540, -150), new Vector2(810, 560), new Vector2(0, 1));
            detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            startText = Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(280, 56), new Vector2(1, 0), "BAŞLA  ›", () => StartChapter(selected)).GetComponentInChildren<Text>();
            Btn(root.transform, new Vector2(0, 0), new Vector2(50, 36), new Vector2(220, 56), new Vector2(0, 0), "KAPAT", () => root.SetActive(false));

            // oyun içi duyuru (üst orta)
            banner = Box(c.transform, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1200, 140), new Color(0.02f, 0.035f, 0.045f, 0.88f), new Vector2(0.5f, 1));
            banner.GetComponent<Image>().raycastTarget = false;
            bannerText = Txt(banner.transform, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160, 130), new Vector2(0.5f, 0.5f));
            bannerText.horizontalOverflow = HorizontalWrapMode.Wrap;

            root.SetActive(false);
            banner.SetActive(false);
            menuButton.SetActive(false);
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

        GameObject Btn(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, Action click)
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
