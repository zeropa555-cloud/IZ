// ============================================================================
// İZ · IZMenu.cs
// Mekanik: Ana menü: intro bitince soldan gelir; Oyna, Nasıl Oynanır, Arşiv, İntroyu İzle, Çıkış;
//          klavyeyle de kullanılır.
// Neden:   Menüyü oyunun güvenlik kamerası temasıyla tutarlı ve hızlı yapmak için.
// ============================================================================

using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Ana menü. Intro (IZIntro) bitince açılır: ortadaki İZ yazısı kaybolur, menü soldan gelir.
    /// Butonlar: Oyna, Nasıl Oynanır, Arşiv, İntroyu İzle, Çıkış. Metinler IZLore.cs'ten gelir.
    /// Klavye: ↑↓ seç, Enter onayla, Esc paneli kapat.
    /// </summary>
    public class IZMenu : MonoBehaviour
    {
        /// <summary>Bağlantı sistemi (IZNet) bu olaylara bağlı. true = LAN, false = online.</summary>
        public static System.Action<bool> OnHostRequested;
        /// <summary>Oda kodu ya da IP adresi.</summary>
        public static System.Action<string> OnJoinRequested;
        public static IZMenu Instance { get; private set; }

        [Header("Ana menü")]
        public CanvasGroup menuGroup;
        public RectTransform menuContent;
        public Text eyebrowText;
        public Text titleText;
        public Image titleAccent;
        public Text taglineText;
        public Button playButton;
        public Button howButton;
        public Button archiveButton;
        public Button introButton;
        public Button quitButton;
        public Image recDot;
        [Tooltip("Menüye dönünce gelen mesaj (ör. bağlantı koptu)")]
        public Text notice;
        [Tooltip("Seçili butonun ne yaptığını anlatan tek satır")]
        public Text menuHint;

        static readonly string[] Hints =
        {
            "Bir oda kur ya da arkadaşının odasına IP adresiyle katıl.",
            "Denek ve Gözetmen'in kuralları, bir denemenin akışı.",
            "ARGOS'un kayıtları: tesis, denekler ve kapının arkası.",
            "Tanıtım filmini tekrar oynat.",
            "Tesisten ayrıl. ARGOS bunu da kaydedecek.",
        };
        Coroutine hintRoutine;

        [Header("Oyna paneli")]
        public CanvasGroup playPanel;
        public Text playInfo;
        public Button hostButton;
        public Button lanHostButton;
        public InputField ipInput;
        public Button joinButton;
        public Text playStatus;

        [Header("Nasıl Oynanır paneli")]
        public CanvasGroup howPanel;

        [Header("Arşiv paneli")]
        public CanvasGroup archivePanel;
        public Button[] archiveEntries;
        public Text archiveCode;
        public Text archiveTitle;
        public Text archiveBody;

        [Header("Ortak")]
        public Button[] backButtons;
        public IZMenuBackground background;
        public IZSfx sfx;

        const string LastIpKey = "IZ_SonIP";

        Button[] menuButtons;
        CanvasGroup openPanel;
        Button lastMenuButton;
        bool menuVisible;
        Coroutine revealRoutine;
        Vector2 contentBasePos;

        void Awake()
        {
            Instance = this;
            menuButtons = new[] { playButton, howButton, archiveButton, introButton, quitButton };
            if (menuContent != null) contentBasePos = menuContent.anchoredPosition;
        }

        void OnEnable()
        {
            IZIntro.Started += OnIntroStarted;
            IZIntro.Finished += OnIntroFinished;
        }

        void OnDisable()
        {
            IZIntro.Started -= OnIntroStarted;
            IZIntro.Finished -= OnIntroFinished;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Ana menü görünür ve üstünde panel açık değil mi? (arkadaş butonu buna göre görünür)</summary>
        /// <summary>Ana menü ekranda ve üstünde panel/lobi yok (sağ üst butonlar buna göre görünür).</summary>
        /// <summary>Sağ üstteki yan butonlar (sunum, ayarlar, kurallar…): menü açık ve üstte başka panel yokken.</summary>
        public bool SideButtonsVisible => MenuVisible && !IZFriendsUI.PanelOpen && !IZRules.IsOpen && !IZRoomEditor.IsOpen && !IZRoomGallery.IsOpen && !IZTournament.IsOpen && !IZStory.IsOpen && !IZDaily.IsOpen;
        public bool MenuVisible => menuVisible && openPanel == null && !(IZNet.Instance != null && IZNet.Instance.Running) && !IZSettingsUI.IsOpen && !IZProfileUI.IsOpen;

        void Start()
        {
            if (GetComponent<IZFriendsUI>() == null) gameObject.AddComponent<IZFriendsUI>();
            if (GetComponent<IZPresentation>() == null) gameObject.AddComponent<IZPresentation>();
            if (GetComponent<IZMusic>() == null) gameObject.AddComponent<IZMusic>();
            FillTexts();
            WireButtons();
            foreach (CanvasGroup panel in new[] { playPanel, howPanel, archivePanel })
                if (panel != null) panel.gameObject.SetActive(false);
            HideMenuInstant();

            // Sahnede intro yoksa menü hemen açılsın
            if (IZIntro.Instance == null) Reveal(false);
        }

        // ───────────────────────── INTRO BAĞLANTISI ─────────────────────────
        void OnIntroStarted()
        {
            if (openPanel != null)
            {
                openPanel.gameObject.SetActive(false);
                openPanel = null;
            }
            HideMenuInstant();
            if (background != null) background.Pause(true);
        }

        void OnIntroFinished()
        {
            Reveal(true);
        }

        void HideMenuInstant()
        {
            menuVisible = false;
            if (revealRoutine != null) StopCoroutine(revealRoutine);
            if (menuGroup != null)
            {
                menuGroup.alpha = 0f;
                menuGroup.interactable = false;
                menuGroup.blocksRaycasts = false;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Reveal(bool afterIntro)
        {
            if (revealRoutine != null) StopCoroutine(revealRoutine);
            revealRoutine = StartCoroutine(RevealRoutine(afterIntro));
        }

        IEnumerator RevealRoutine(bool afterIntro)
        {
            if (afterIntro)
            {
                // intronun ortadaki İZ yazısı bir an kalsın, sonra kaybolsun
                yield return Wait(0.9f);
                CanvasGroup introTitle = IZIntro.Instance != null ? IZIntro.Instance.titleGroup : null;
                if (introTitle != null) yield return Fade(introTitle, 0f, 0.45f);
            }

            if (background != null) background.Begin();
            if (sfx != null) sfx.PlayAmbient();

            menuGroup.alpha = 1f;
            menuGroup.blocksRaycasts = true;
            menuGroup.interactable = false;

            foreach (Button b in menuButtons) SetButtonAlpha(b, 0f);
            SetTextAlpha(eyebrowText, 0f);
            SetTextAlpha(titleText, 0f);
            SetTextAlpha(taglineText, 0f);
            if (menuHint != null) menuHint.text = "";
            if (titleAccent != null) titleAccent.rectTransform.localScale = new Vector3(0f, 1f, 1f);

            // başlık bloğu soldan kayarak gelir
            StartCoroutine(SlideContent(0.6f));
            StartCoroutine(FadeText(titleText, 1f, 0.5f));
            yield return Wait(0.15f);
            StartCoroutine(FadeText(eyebrowText, 1f, 0.5f));
            yield return GrowAccent(0.35f);
            StartCoroutine(FadeText(taglineText, 1f, 0.4f));
            yield return Wait(0.1f);
            for (int i = 0; i < menuButtons.Length; i++)
            {
                StartCoroutine(FadeButton(menuButtons[i], 0.3f));
                yield return Wait(0.06f);
            }
            yield return Wait(0.25f);

            menuGroup.interactable = true;
            menuVisible = true;
            Select(playButton);
            revealRoutine = null;
            if (!string.IsNullOrEmpty(IZNet.PendingMessage))
            {
                StartCoroutine(ShowNotice(IZNet.PendingMessage));
                IZNet.PendingMessage = null;
            }
        }

        IEnumerator ShowNotice(string message)
        {
            if (notice == null) yield break;
            notice.text = message;
            SetTextAlpha(notice, 1f);
            yield return Wait(6f);
            yield return FadeText(notice, 0f, 0.8f);
        }

        /// <summary>Bağlantı odası açılınca menü panellerini hemen kapatır.</summary>
        public void CloseAllPanels()
        {
            if (openPanel != null)
            {
                openPanel.gameObject.SetActive(false);
                openPanel = null;
            }
            if (menuGroup != null) menuGroup.interactable = false;
        }

        IEnumerator SlideContent(float duration)
        {
            if (menuContent == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / duration), 3f);
                menuContent.anchoredPosition = contentBasePos + new Vector2((1f - k) * -60f, 0f);
                yield return null;
            }
            menuContent.anchoredPosition = contentBasePos;
        }

        // ───────────────────────── KURULUM ─────────────────────────
        void FillTexts()
        {
            if (eyebrowText != null) eyebrowText.text = Spaced(IZLore.Eyebrow);
            if (titleText != null) titleText.text = IZLore.GameTitle;
            if (taglineText != null) taglineText.text = IZLore.Tagline;
            if (playInfo != null) playInfo.text = IZLore.PlayInfo;
            if (playStatus != null) playStatus.text = "";
            // Sadece IP adresi hatırlanır; oda kodları her seferinde yenidir (eski kod "oda yok" hatası verir)
            string last = PlayerPrefs.GetString(LastIpKey, "");
            if (ipInput != null) ipInput.text = last.Contains(".") ? last : "";
            ShowArchive(0);
        }

        static string Spaced(string s) => s; // harf aralığı kurucuda ayarlı

        void WireButtons()
        {
            if (playButton != null) playButton.onClick.AddListener(() => OpenPanel(playPanel, playButton, hostButton));
            if (howButton != null) howButton.onClick.AddListener(() => OpenPanel(howPanel, howButton, FirstBack(howPanel)));
            if (archiveButton != null) archiveButton.onClick.AddListener(() =>
                OpenPanel(archivePanel, archiveButton, archiveEntries != null && archiveEntries.Length > 0 ? archiveEntries[0] : null));
            if (introButton != null) introButton.onClick.AddListener(ReplayIntro);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            if (hostButton != null) hostButton.onClick.AddListener(() => Host(false));
            if (lanHostButton != null) lanHostButton.onClick.AddListener(() => Host(true));
            if (joinButton != null) joinButton.onClick.AddListener(Join);

            if (backButtons != null)
                foreach (Button back in backButtons)
                    if (back != null) back.onClick.AddListener(ClosePanel);

            for (int i = 0; i < menuButtons.Length; i++)
            {
                int index = i;
                if (menuButtons[i] == null) continue;
                IZButtonFx fx = menuButtons[i].GetComponent<IZButtonFx>();
                if (fx != null) fx.Selected = () => ShowHint(index);
            }

            if (archiveEntries == null) return;
            for (int i = 0; i < archiveEntries.Length; i++)
            {
                int index = i;
                if (archiveEntries[i] == null) continue;
                archiveEntries[i].onClick.AddListener(() => ShowArchive(index));
                IZButtonFx fx = archiveEntries[i].GetComponent<IZButtonFx>();
                if (fx != null) fx.Selected = () => ShowArchive(index);
            }
        }

        void ShowHint(int index)
        {
            if (menuHint == null || index < 0 || index >= Hints.Length) return;
            if (hintRoutine != null) StopCoroutine(hintRoutine);
            hintRoutine = StartCoroutine(TypeHint(Hints[index]));
        }

        IEnumerator TypeHint(string text)
        {
            for (int i = 0; i <= text.Length; i += 2)
            {
                menuHint.text = text.Substring(0, Mathf.Min(i, text.Length));
                yield return null;
            }
            menuHint.text = text;
            hintRoutine = null;
        }

        Button FirstBack(CanvasGroup panel)
        {
            if (panel == null || backButtons == null) return null;
            foreach (Button back in backButtons)
                if (back != null && back.transform.IsChildOf(panel.transform)) return back;
            return null;
        }

        void Update()
        {
            if (recDot != null) recDot.enabled = (Time.unscaledTime * 1.4f) % 1f < 0.6f;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && openPanel != null && !IZIntro.Active && !IZSettingsUI.EatsEscape && !IZProfileUI.EatsEscape)
                ClosePanel();

            // Fare boşluğa tıklayınca seçim kaybolmasın (klavye ile devam edilebilsin)
            if (IZLobbyUI.Visible) return;
            if (menuVisible && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            {
                if (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame
                    || keyboard.wKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame))
                    Select(openPanel == null ? (lastMenuButton != null ? lastMenuButton : playButton) : FirstSelectable(openPanel));
            }
        }

        Button FirstSelectable(CanvasGroup panel)
        {
            if (panel == playPanel) return hostButton;
            if (panel == archivePanel && archiveEntries != null && archiveEntries.Length > 0) return archiveEntries[0];
            return FirstBack(panel);
        }

        // ───────────────────────── BUTONLAR ─────────────────────────
        void ReplayIntro()
        {
            if (IZIntro.Instance == null || openPanel != null) return;
            lastMenuButton = introButton;
            IZIntro.Instance.Replay();
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OpenPanel(CanvasGroup panel, Button from, Button firstSelected)
        {
            if (panel == null || openPanel != null || !menuVisible) return;
            openPanel = panel;
            lastMenuButton = from;
            menuGroup.interactable = false;
            panel.gameObject.SetActive(true);
            panel.alpha = 0f;
            panel.interactable = true;
            panel.blocksRaycasts = true;
            StartCoroutine(Fade(panel, 1f, 0.2f));
            if (panel == playPanel && playStatus != null) playStatus.text = "";
            if (panel == archivePanel) ShowArchive(0);
            Select(firstSelected);
        }

        public void ClosePanel()
        {
            if (openPanel == null) return;
            CanvasGroup panel = openPanel;
            openPanel = null;
            StartCoroutine(ClosePanelRoutine(panel));
        }

        IEnumerator ClosePanelRoutine(CanvasGroup panel)
        {
            panel.interactable = false;
            yield return Fade(panel, 0f, 0.15f);
            panel.gameObject.SetActive(false);
            menuGroup.interactable = true;
            Select(lastMenuButton != null ? lastMenuButton : playButton);
        }

        void ShowArchive(int index)
        {
            if (index < 0 || index >= IZLore.Archive.Length) return;
            if (archiveCode != null) archiveCode.text = $"ARGOS ARŞİVİ  ·  KYT-{index + 1:00}";
            if (archiveTitle != null)
                archiveTitle.text = IZLore.Archive[index].title.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            if (archiveBody != null) archiveBody.text = IZLore.Archive[index].body;
        }

        void Host(bool lan)
        {
            if (OnHostRequested != null) OnHostRequested.Invoke(lan);
            else SetStatus("Bağlantı sistemi kurulu değil (İZ > 4. Bağlantıyı Kur).", IZPalette.Amber);
        }

        void Join()
        {
            string text = ipInput != null ? ipInput.text.Trim() : "";
            if (string.IsNullOrEmpty(text))
            {
                SetStatus("Önce oda kodunu ya da IP adresini yaz.", IZPalette.Amber);
                return;
            }
            if (text.Contains(".")) PlayerPrefs.SetString(LastIpKey, text);
            if (OnJoinRequested != null) OnJoinRequested.Invoke(text);
            else SetStatus("Bağlantı sistemi kurulu değil (İZ > 4. Bağlantıyı Kur).", IZPalette.Amber);
        }

        public void SetStatus(string message, Color color)
        {
            if (playStatus == null) return;
            playStatus.text = message;
            playStatus.color = color;
        }

        // ───────────────────────── YARDIMCILAR ─────────────────────────
        static void Select(Button button)
        {
            if (EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
        }

        static void SetButtonAlpha(Button button, float alpha)
        {
            if (button == null) return;
            CanvasGroup group = button.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = alpha;
        }

        static void SetTextAlpha(Text text, float alpha)
        {
            if (text == null) return;
            Color c = text.color;
            c.a = alpha;
            text.color = c;
        }

        IEnumerator GrowAccent(float duration)
        {
            if (titleAccent == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                titleAccent.rectTransform.localScale = new Vector3(Mathf.SmoothStep(0f, 1f, t / duration), 1f, 1f);
                yield return null;
            }
            titleAccent.rectTransform.localScale = Vector3.one;
        }

        static IEnumerator FadeButton(Button button, float duration)
        {
            if (button == null) yield break;
            CanvasGroup group = button.GetComponent<CanvasGroup>();
            RectTransform rect = (RectTransform)button.transform;
            Vector2 basePos = rect.anchoredPosition;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (group != null) group.alpha = k;
                rect.anchoredPosition = basePos + new Vector2((1f - k) * -24f, 0f);
                yield return null;
            }
            if (group != null) group.alpha = 1f;
            rect.anchoredPosition = basePos;
        }

        static IEnumerator FadeText(Text text, float to, float duration)
        {
            if (text == null) yield break;
            Color c = text.color;
            float from = c.a;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                c.a = Mathf.Lerp(from, to, t / duration);
                text.color = c;
                yield return null;
            }
            c.a = to;
            text.color = c;
        }

        static IEnumerator Fade(CanvasGroup group, float to, float duration)
        {
            if (group == null) yield break;
            float from = group.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            group.alpha = to;
        }

        static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);
    }
}
