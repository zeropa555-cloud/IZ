// ============================================================================
// İZ · IZPresentation.cs
// Mekanik: Sunum modu: revizyonun hikâyesi (eski oyun → sorunlar → fikir → mekanikler → dünya →
//          üretim), son slaytta 2 denemelik hızlı maç.
// Neden:   Hocanın önünde sunumu oyunun içinden yapmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// SUNUM MODU: ana menüde SUNUM butonu → revizyonun hikâyesi (eski oyun → sorunlar → fikir → mekanikler → dünya → üretim)
    /// → son slaytta tek tuşla 2 denemelik hızlı maç. Hocanın önünde oyunun içinden sunmak için.
    /// Görseller Assets/IZ/Resources/Sunum içinde. Yazıları aşağıdaki Slides listesinden değiştirebilirsin.
    /// Klavye: → / Boşluk ileri, ← geri, Esc kapat.
    /// </summary>
    public class IZPresentation : MonoBehaviour
    {
        class Slide
        {
            public string eyebrow, title, sub;
            public string[] bullets;
            public string image;
            public bool cover, live;
        }

        static readonly List<Slide> Slides = new List<Slide>
        {
            new Slide { cover = true, eyebrow = "OYUN TASARIMI  ·  REVİZYON", title = "İZ", sub = "BLIND STEP'in yeniden tasarımı",
                bullets = new[] { "Her adım bir iz bırakır." }, image = "intro" },
            new Slide { eyebrow = "01  ·  BAŞLANGIÇ", title = "ESKİ OYUN: BLIND STEP", bullets = new[]
            {
                "İki oyuncu: biri odaya gizli tuzaklar kurar, diğeri tuzakları görmeden karşıya geçmeye çalışır.",
                "Tek oda, tuzaklar görünmez, kaçan tamamen kör.",
                "Fikir güzel: “görünmeyen tehlike”. Ama oyun bunu bir karara dönüştürmüyordu.",
            }, image = "eski_oda" },
            new Slide { eyebrow = "02  ·  ANALİZ", title = "ESKİ OYUNUN SORUNLARI", bullets = new[]
            {
                "Kaçanın elinde hiç bilgi yok → kazanmak tamamen şansa kalıyor.",
                "Tuzak kuranın kararı da tahmin değil; rastgele bir yere koyuyor.",
                "Turlar birbirine bağlanmıyor → oyuncu bir şey öğrenmiyor, oyun ilerledikçe derinleşmiyor.",
                "Joker eklemek (Amiral Battı gibi) düşünüldü; benzerini başka bir grup yapmıştı → özgün değildi.",
            }, image = "eski_oda" },
            new Slide { eyebrow = "03  ·  FİKİR", title = "İZ: RAKİBİNİ OKU", bullets = new[]
            {
                "Kaçanın her denemedeki yolu kaydediliyor.",
                "Gözetmen tuzak kurarken rakibinin önceki BÜTÜN yollarını yerde görüyor.",
                "Kaçan da bunu biliyor: alışkanlığına mı güvenecek, yoksa onu şaşırtacak mı?",
                "Roller her denemede değişiyor: iki taraf da hem okuyor hem okunuyor.",
                "Şans oyunu  →  akıl okuma oyunu.",
            }, image = "yeni_oda" },
            new Slide { eyebrow = "04  ·  MEKANİKLER", title = "NASIL OYNANIR", bullets = new[]
            {
                "Hazırlık: Gözetmen bütçesiyle tuzak kurar: diken (−1 can), alarm (−5 sn), yapışkan (yavaşlatır), karartma (ekranı karartır).",
                "Kaçış: Kaçan birinci şahıstan 2 kart alıp çıkışa koşar. F ile bir kez sahte iz: 5 sn gözetmen onu odanın aynasında görür.",
                "Nabız: tuzağa yaklaştıkça kalp atışı hızlanır — görmeden hissedersin.",
                "Gözetmen kaçış sırasında bir tuzağı bir kez taşıyabilir; kaçan sadece “bir şey değişti” der.",
                "OKUMA puanı: tuzaklar kaçanın yoluna ne kadar yakındı?",
                "4 oda: Deney Odası, Arşiv (dolap sıraları), Sunucu Odası (kabin adaları), Karantina (cam bölmeler).",
                "6 deneme sonunda puanı yüksek olana kapı açılır.",
            }, image = "objeler" },
            new Slide { eyebrow = "05  ·  DÜNYA", title = "ARGOS DENEY TESİSİ", bullets = new[]
            {
                "Yapay zekâ ARGOS iki deneği (07 ve 13) birbirini hiç görmeden yarıştırıyor.",
                "49 saniyelik intro filmi: Blender'da canlandırıldı, Türkçe altyazı ve seslendirme.",
                "Menüde ARŞİV: tesisin geçmişini anlatan kayıtlar.",
                "Ara sahneler: deneme başı, rol değişimi, kaçış anı, maç sonu (“Kapı kime açıldı?”).",
            }, image = "intro" },
            new Slide { eyebrow = "06  ·  ÜRETİM", title = "NASIL YAPILDI", bullets = new[]
            {
                "Blender: iskeletli Denek karakteri + 6 animasyon, oda, tuzaklar, kapı ve dekor modelleri.",
                "Unity 6.6 (URP) + Netcode for GameObjects: iki bilgisayarda gerçek zamanlı.",
                "Bağlantı: online oda kodu (Unity Relay) ya da aynı ağda LAN; arkadaş ekleme ve davet.",
                "Sahneler İZ menüsündeki kurulum araçlarıyla kodla kuruluyor.",
            }, image = "denek" },
            new Slide { live = true, eyebrow = "07  ·  CANLI DENEME", title = "ŞİMDİ OYNAYALIM", bullets = new[]
            {
                "Hızlı maç: 2 deneme — her oyuncu bir kez kaçar, bir kez izler (yaklaşık 3 dakika).",
                "Bir bilgisayar odayı kurar, diğeri kod ya da IP ile katılır.",
                "Tek kişi: ikinci bilgisayar ya da internet yoksa Denek 13'ü bot oynar.",
            }, image = "yeni_oda" },
        };

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f);
        static readonly Color Light = new Color(0.93f, 0.96f, 0.96f);
        static readonly Color Body = new Color(0.74f, 0.82f, 0.84f);
        static readonly Color Dim = new Color(0.45f, 0.55f, 0.58f);
        static readonly Color ButtonBg = new Color(0.09f, 0.15f, 0.17f, 1f);

        Font fTitle, fBody, fMono;
        Button openButton;
        Button soloButton;
        Button roomButton;
        Button settingsButton;
        Button profileButton;
        Text profileLabel;
        Text roomLabel;
        GameObject root;
        Text eyebrow, title, sub, bullets, counter, coverTitle, coverSub, coverTag;
        RawImage picture;
        AspectRatioFitter pictureFit;
        GameObject pictureFrame, liveButtons, textColumn, cover;
        readonly List<Image> dots = new List<Image>();
        int index;
        float shownAt;
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        void Start()
        {
            IZMenu menu = IZMenu.Instance;
            fTitle = menu != null && menu.titleText != null ? menu.titleText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            fBody = menu != null && menu.taglineText != null ? menu.taglineText.font : fTitle;
            fMono = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : fBody;
            Build();
        }

        // ───────────────────────── HER KARE ─────────────────────────
        void Update()
        {
            IZMenu menu = IZMenu.Instance;
            bool open = root.activeSelf;
            openButton.gameObject.SetActive(!open && menu != null && menu.SideButtonsVisible);
            if (soloButton != null) soloButton.gameObject.SetActive(openButton.gameObject.activeSelf);
            if (settingsButton != null) settingsButton.gameObject.SetActive(openButton.gameObject.activeSelf && !IZSettingsUI.IsOpen);
            if (profileButton != null)
            {
                profileButton.gameObject.SetActive(openButton.gameObject.activeSelf);
                string pl = "PROFİL  ·  " + IZProfile.RankTitle(IZProfile.Data.rating);
                if (profileLabel.text != pl) profileLabel.text = pl;
            }
            if (roomButton != null)
            {
                roomButton.gameObject.SetActive(openButton.gameObject.activeSelf);
                int room = IZNet.RoomChoice;
                string label = IZNet.RoomAvailable(room)
                    ? "ODA  ·  " + IZNet.RoomName(room) + "  ›"
                    : IZNet.RoomName(room) + " · KURULMADI  ›";
                if (roomLabel.text != label) roomLabel.text = label;
            }
            if (!open) return;

            // yazılar yavaşça belirsin
            float k = Mathf.Clamp01((Time.unscaledTime - shownAt) / 0.35f);
            textColumn.GetComponent<CanvasGroup>().alpha = k;
            cover.GetComponent<CanvasGroup>().alpha = k;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) Close();
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame) Go(index + 1);
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame) Go(index - 1);
        }

        void Open()
        {
            root.SetActive(true);
            IZMusic.PresentationOpen = true;
            SetMenuInteractable(false);
            Go(0);
        }

        void Close()
        {
            root.SetActive(false);
            IZMusic.PresentationOpen = false;
            SetMenuInteractable(true);
        }

        static void SetMenuInteractable(bool on)
        {
            IZMenu menu = IZMenu.Instance;
            if (menu != null && menu.menuGroup != null) menu.menuGroup.interactable = on;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(on && menu != null && menu.playButton != null ? menu.playButton.gameObject : null);
        }

        void Go(int i)
        {
            index = Mathf.Clamp(i, 0, Slides.Count - 1);
            Slide s = Slides[index];
            shownAt = Time.unscaledTime;
            if (IZSfx.Instance != null) IZSfx.Instance.Click();

            cover.SetActive(s.cover);
            textColumn.SetActive(!s.cover);
            if (s.cover)
            {
                coverTitle.text = s.title;
                coverSub.text = s.sub;
                coverTag.text = s.bullets != null && s.bullets.Length > 0 ? s.bullets[0] : "";
                eyebrow.text = s.eyebrow;
            }
            else
            {
                eyebrow.text = s.eyebrow;
                title.text = s.title;
                bullets.text = s.bullets != null ? "•  " + string.Join("\n\n•  ", s.bullets) : "";
            }
            liveButtons.SetActive(s.live);
            counter.text = $"{index + 1:00} / {Slides.Count:00}";
            for (int d = 0; d < dots.Count; d++) dots[d].color = d == index ? Teal : new Color(1, 1, 1, 0.18f);

            Texture2D tex = Load(s.image);
            pictureFrame.SetActive(tex != null && !s.cover);
            if (tex != null)
            {
                picture.texture = tex;
                pictureFit.aspectRatio = tex.width / (float)tex.height;
            }
            backdrop.texture = s.cover ? tex : null;
            backdrop.color = s.cover && tex != null ? new Color(0.55f, 0.6f, 0.62f, 1f) : Color.clear;
            if (s.cover && tex != null) backdropFit.aspectRatio = tex.width / (float)tex.height;
        }

        Texture2D Load(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (textures.TryGetValue(name, out Texture2D t)) return t;
            t = Resources.Load<Texture2D>("Sunum/" + name);
            textures[name] = t;
            return t;
        }

        void StartMatch(int rounds)
        {
            IZRound.PendingMatchRounds = rounds;
            Close();
            IZMenu menu = IZMenu.Instance;
            if (menu != null && menu.playButton != null) menu.playButton.onClick.Invoke();
        }

        /// <summary>Tek kişilik deneme: ikinci bilgisayar/internet yok, Denek 13'ü bot oynar.</summary>
        void StartSolo(int rounds)
        {
            if (IZNet.Instance == null) return;
            IZRound.PendingMatchRounds = rounds;
            Close();
            IZNet.Instance.HostSolo();
        }

        // ───────────────────────── KURULUM ─────────────────────────
        RawImage backdrop;
        AspectRatioFitter backdropFit;

        void Build()
        {
            GameObject canvasGo = new GameObject("IZ Sunum Canvas");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 85;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            RectTransform c = (RectTransform)canvasGo.transform;

            openButton = MakeButton(c, "SUNUM  ·  REVİZYON", new Vector2(1, 1), new Vector2(-70, -176), new Vector2(300, 48), Amber, new Vector2(1, 1), out _);
            openButton.onClick.AddListener(Open);
            soloButton = MakeButton(c, "TEK KİŞİ  ·  BOTA KARŞI", new Vector2(1, 1), new Vector2(-70, -234), new Vector2(300, 48), Teal, new Vector2(1, 1), out _);
            soloButton.onClick.AddListener(() => StartSolo(6));
            roomButton = MakeButton(c, "ODA", new Vector2(1, 1), new Vector2(-70, -292), new Vector2(300, 48), Body, new Vector2(1, 1), out roomLabel);
            roomButton.onClick.AddListener(IZNet.NextRoom);
            settingsButton = MakeButton(c, "AYARLAR", new Vector2(1, 1), new Vector2(-70, -350), new Vector2(300, 48), Body, new Vector2(1, 1), out _);
            settingsButton.onClick.AddListener(IZSettingsUI.Open);
            profileButton = MakeButton(c, "PROFİL", new Vector2(1, 1), new Vector2(-70, -408), new Vector2(300, 48), Amber, new Vector2(1, 1), out profileLabel);
            profileButton.onClick.AddListener(IZProfileUI.Open);

            RectTransform r = Rect("Sunum", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            r.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.035f, 0.045f, 1f); // tam kapalı: arkadaki menü görünmesin
            root = r.gameObject;

            // kapak için arka plan görseli
            RectTransform bd = Rect("Kapak Görsel", r, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920, 1080), new Vector2(0.5f, 0.5f));
            backdrop = bd.gameObject.AddComponent<RawImage>();
            backdrop.raycastTarget = false;
            backdropFit = bd.gameObject.AddComponent<AspectRatioFitter>();
            backdropFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            Image shade = Rect("Kapak Gölge", r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            shade.color = new Color(0.02f, 0.035f, 0.045f, 0.55f);
            shade.raycastTarget = false;

            // üst şerit
            Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), BL = new Vector2(0, 0), BR = new Vector2(1, 0);
            Txt(r, fMono, "ARGOS  ·  REVİZYON SUNUMU", 18, Teal, TextAnchor.MiddleLeft, TL, new Vector2(90, -60), new Vector2(700, 30), new Vector2(0, 0.5f));
            counter = Txt(r, fMono, "", 18, Dim, TextAnchor.MiddleRight, TR, new Vector2(-90, -60), new Vector2(300, 30), new Vector2(1, 0.5f));
            Image line = Rect("Çizgi", r, TL, TR, new Vector2(0, -84), new Vector2(-180, 1), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            line.color = new Color(1, 1, 1, 0.08f);
            line.raycastTarget = false;

            // metin sütunu
            RectTransform col = Rect("Metin", r, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(90, 20), new Vector2(860, 760), new Vector2(0, 0.5f));
            col.gameObject.AddComponent<CanvasGroup>();
            textColumn = col.gameObject;
            eyebrow = Txt(r, fMono, "", 20, Teal, TextAnchor.MiddleLeft, TL, new Vector2(90, -140), new Vector2(900, 30), new Vector2(0, 0.5f));
            title = Txt(col, fTitle, "", 64, Light, TextAnchor.UpperLeft, TL, new Vector2(0, -30), new Vector2(860, 170), new Vector2(0, 1));
            Image acc = Rect("Vurgu", col, TL, TL, new Vector2(0, -122), new Vector2(120, 5), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            acc.color = Teal;
            bullets = Txt(col, fBody, "", 28, Body, TextAnchor.UpperLeft, TL, new Vector2(0, -160), new Vector2(860, 600), new Vector2(0, 1));
            bullets.lineSpacing = 1.05f;

            // görsel
            RectTransform frame = Rect("Görsel Çerçeve", r, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-90, 10), new Vector2(820, 620), new Vector2(1, 0.5f));
            frame.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.06f);
            pictureFrame = frame.gameObject;
            RectTransform pic = Rect("Görsel", frame, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16, -16), new Vector2(0.5f, 0.5f));
            picture = pic.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            pictureFit = pic.gameObject.AddComponent<AspectRatioFitter>();
            pictureFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

            // kapak
            RectTransform cv = Rect("Kapak", r, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 700), new Vector2(0.5f, 0.5f));
            cv.gameObject.AddComponent<CanvasGroup>();
            cover = cv.gameObject;
            coverTitle = Txt(cv, fTitle, "", 260, Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(1600, 300), new Vector2(0.5f, 0.5f));
            coverSub = Txt(cv, fMono, "", 30, Teal, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(1600, 44), new Vector2(0.5f, 0.5f));
            coverTag = Txt(cv, fBody, "", 34, Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(1600, 50), new Vector2(0.5f, 0.5f));

            // canlı deneme butonları
            RectTransform lb = Rect("Canlı", col, TL, TL, new Vector2(0, -480), new Vector2(860, 230), new Vector2(0, 1));
            liveButtons = lb.gameObject;
            Button quick = MakeButton(lb, "HIZLI MAÇ  ·  2 DENEME  ›", TL, new Vector2(0, 0), new Vector2(520, 66), Teal, new Vector2(0, 1), out _);
            quick.onClick.AddListener(() => StartMatch(2));
            Button full = MakeButton(lb, "TAM MAÇ  ·  6 DENEME  ›", TL, new Vector2(0, -82), new Vector2(520, 56), Body, new Vector2(0, 1), out _);
            full.onClick.AddListener(() => StartMatch(6));
            Button solo = MakeButton(lb, "TEK KİŞİ  ·  BOTA KARŞI  ›", TL, new Vector2(0, -152), new Vector2(520, 56), Amber, new Vector2(0, 1), out _);
            solo.onClick.AddListener(() => StartSolo(2));

            // alt: noktalar, gezinme
            RectTransform dotRow = Rect("Noktalar", r, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(Slides.Count * 26, 10), new Vector2(0.5f, 0.5f));
            for (int i = 0; i < Slides.Count; i++)
            {
                Image d = Rect("Nokta", dotRow, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(i * 26 + 8, 0), new Vector2(10, 10), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
                d.raycastTarget = false;
                dots.Add(d);
            }
            Txt(r, fMono, "←  GERİ      →  /  BOŞLUK  İLERİ      ESC  KAPAT", 16, Dim, TextAnchor.MiddleLeft, BL, new Vector2(90, 70), new Vector2(900, 30), new Vector2(0, 0.5f));
            Button back = MakeButton(r, "‹  GERİ", BR, new Vector2(-330, 52), new Vector2(200, 52), Body, new Vector2(1, 0), out _);
            back.onClick.AddListener(() => Go(index - 1));
            Button next = MakeButton(r, "İLERİ  ›", BR, new Vector2(-90, 52), new Vector2(220, 52), Teal, new Vector2(1, 0), out _);
            next.onClick.AddListener(() => { if (index >= Slides.Count - 1) Close(); else Go(index + 1); });
            Button close = MakeButton(r, "×", TR, new Vector2(-30, -40), new Vector2(48, 48), Body, new Vector2(1, 1), out _);
            close.onClick.AddListener(Close);

            root.SetActive(false);
        }

        // ───────────────────────── YARDIMCILAR ─────────────────────────
        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = aMin;
            r.anchorMax = aMax;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        static Text Txt(Transform parent, Font font, string content, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2 pivot)
        {
            Text t = Rect("Yazı", parent, anchor, anchor, pos, box, pivot).gameObject.AddComponent<Text>();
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

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color labelColor, Vector2 pivot, out Text text)
        {
            RectTransform r = Rect("Buton", parent, anchor, anchor, pos, size, pivot);
            Image bg = r.gameObject.AddComponent<Image>();
            bg.color = ButtonBg;
            Button b = r.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            Image bar = Rect("Vurgu", r, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(4, 0), new Vector2(0, 0.5f)).gameObject.AddComponent<Image>();
            bar.color = labelColor;
            bar.raycastTarget = false;
            text = Txt(r, fMono, label, 18, labelColor, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            return b;
        }
    }
}
