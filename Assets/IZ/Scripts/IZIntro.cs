// ============================================================================
// İZ · IZIntro.cs
// Mekanik: Oyun açılışı: VARKHUN logosu → İZ tanıtım filmi → İZ yazısı; tuşla geçilir.
// Neden:   Takımın kimliğini ve oyunun tonunu ilk saniyede vermek için.
// ============================================================================

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace IZ
{
    /// <summary>
    /// Oyun açılışı: VARKHUN logosu → İZ tanıtım filmi → İZ yazısı.
    /// Herhangi bir tuş / tık o anki videoyu geçer, Esc hepsini atlar.
    /// Oyun açıkken bir kez oynar (menüye geri dönünce tekrar oynamaz).
    /// Başlayınca <see cref="Started"/>, bitince <see cref="Finished"/> olayı çağrılır; menü bunlara bağlı.
    /// Menüdeki "İntroyu İzle" butonu <see cref="Replay"/> ile filmi (logosuz) tekrar oynatır.
    /// </summary>
    public class IZIntro : MonoBehaviour
    {
        public static IZIntro Instance { get; private set; }
        public static bool Active { get; private set; }
        public static event System.Action Started;
        public static event System.Action Finished;
        static bool shownThisSession;

        // Editörde "Domain Reload" kapalıysa statik değerler Play'ler arasında kalır: her Play'de sıfırla.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            shownThisSession = false;
            Active = false;
            Started = null;
            Finished = null;
        }

        [Header("Videolar (kurucu bağlar)")]
        public VideoClip logoClip;
        public VideoClip introClip;
        public Camera targetCamera;

        [Header("Arayüz (kurucu bağlar)")]
        public CanvasGroup blackout;
        public CanvasGroup titleGroup;
        public Text titleText;
        public Image titleAccent;
        public Text taglineText;
        public Text skipHint;

        [Header("Ayarlar")]
        public bool playOncePerSession = true;
        [Tooltip("Video başladıktan sonra bu süre geçmeden tuşla atlanamaz (kazara geçmesin).")]
        public float skipGrace = 0.4f;
        [Range(0f, 1f)] public float videoVolume = 1f;

        VideoPlayer player;
        bool skipCurrent;
        bool skipAll;
        bool clipDone;
        float clipStartedAt;
        bool playingVideo;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        IEnumerator Start()
        {
            SetAlpha(titleGroup, 0f);
            SetAlpha(skipHint, 0f);

            if (playOncePerSession && shownThisSession)
            {
                SetAlpha(blackout, 0f);
                ShowTitleInstant();
                yield return null; // menü abone olsun
                Finish();
                yield break;
            }

            shownThisSession = true;
            yield return Sequence(true);
        }

        /// <summary>Filmi (logosuz) baştan oynatır. Menüdeki "İntroyu İzle" butonu kullanır.</summary>
        public void Replay()
        {
            if (Active) return;
            StartCoroutine(Sequence(false));
        }

        IEnumerator Sequence(bool withLogo)
        {
            Active = true;
            skipAll = false;
            Started?.Invoke();
            SetAlpha(blackout, 1f);
            SetAlpha(titleGroup, 0f);
            yield return null;

            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.skipOnDrop = true;
            // Video kendi tuvalinde: siyah zemin + oranı korunan görüntü (pencere hangi boyda olursa olsun)
            player.renderMode = VideoRenderMode.RenderTexture;
            EnsureVideoCanvas();
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            player.loopPointReached += _ => clipDone = true;

            if (withLogo && logoClip != null && !skipAll) yield return Play(logoClip);
            if (introClip != null && !skipAll) yield return Play(introClip);

            player.Stop();
            Destroy(player);
            player = null;
            if (videoCanvas != null) videoCanvas.SetActive(false);
            if (videoTexture != null) { videoTexture.Release(); Destroy(videoTexture); videoTexture = null; }
            SetAlpha(skipHint, 0f);

            yield return Title();
            Finish();
        }

        void Update()
        {
            if (!playingVideo) return;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                skipAll = true;
                return;
            }
            if (Time.unscaledTime - clipStartedAt < skipGrace) return;
            bool key = keyboard != null && keyboard.anyKey.wasPressedThisFrame;
            bool click = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
            if (key || click) skipCurrent = true;
        }

        GameObject videoCanvas;
        RawImage videoImage;
        AspectRatioFitter videoFit;
        RenderTexture videoTexture;

        void EnsureVideoCanvas()
        {
            if (videoCanvas != null) return;
            videoCanvas = new GameObject("IZ Video Canvas");
            videoCanvas.transform.SetParent(transform, false);
            Canvas c = videoCanvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            // intro tuvalinin (geç yazısı, karartma) hemen altında, menünün üstünde
            Canvas intro = blackout != null ? blackout.GetComponentInParent<Canvas>() : null;
            c.sortingOrder = intro != null ? intro.rootCanvas.sortingOrder - 1 : 90;
            RectTransform root = (RectTransform)videoCanvas.transform;
            Image bg = new GameObject("Siyah", typeof(RectTransform)).AddComponent<Image>();
            bg.transform.SetParent(root, false);
            Stretch(bg.rectTransform);
            bg.color = Color.black;
            bg.raycastTarget = false;
            videoImage = new GameObject("Video", typeof(RectTransform)).AddComponent<RawImage>();
            videoImage.transform.SetParent(root, false);
            Stretch(videoImage.rectTransform);
            videoImage.raycastTarget = false;
            videoFit = videoImage.gameObject.AddComponent<AspectRatioFitter>();
            videoFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            videoFit.aspectRatio = 16f / 9f;
            videoCanvas.SetActive(false);
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        IEnumerator Play(VideoClip clip)
        {
            skipCurrent = false;
            clipDone = false;
            player.clip = clip;
            player.Prepare();

            float timeout = Time.unscaledTime + 6f;
            while (!player.isPrepared && Time.unscaledTime < timeout) yield return null;
            if (!player.isPrepared)
            {
                Debug.LogWarning($"İZ intro: '{clip.name}' videosu hazırlanamadı, atlanıyor.");
                yield break;
            }

            int w = (int)Mathf.Max(16, clip.width), h = (int)Mathf.Max(16, clip.height);
            if (videoTexture == null || videoTexture.width != w || videoTexture.height != h)
            {
                if (videoTexture != null) { videoTexture.Release(); Destroy(videoTexture); }
                videoTexture = new RenderTexture(w, h, 0);
            }
            player.targetTexture = videoTexture;
            videoImage.texture = videoTexture;
            videoFit.aspectRatio = w / (float)h;
            videoCanvas.SetActive(true);

            for (ushort i = 0; i < player.audioTrackCount; i++) player.SetDirectAudioVolume(i, videoVolume * IZSettings.Master * IZSettings.Music);
            player.Play();
            clipStartedAt = Time.unscaledTime;
            playingVideo = true;

            // ilk kare ekrana gelene kadar siyah kalsın
            while (player.frame < 1 && !clipDone && Time.unscaledTime - clipStartedAt < 1.5f) yield return null;
            SetAlpha(blackout, 0f);
            SetAlpha(skipHint, 0.55f);

            while (!clipDone && !skipCurrent && !skipAll) yield return null;

            playingVideo = false;
            SetAlpha(blackout, 1f);
            player.Stop();
            yield return null;
        }

        IEnumerator Title()
        {
            // siyahtan odaya yavaşça açıl
            float t = 0f;
            const float reveal = 1.2f;
            while (t < reveal)
            {
                t += Time.unscaledDeltaTime;
                SetAlpha(blackout, 1f - Mathf.SmoothStep(0f, 1f, t / reveal));
                yield return null;
            }
            SetAlpha(blackout, 0f);

            SetAlpha(titleGroup, 1f);
            if (taglineText != null) taglineText.text = "";
            if (titleAccent != null) titleAccent.rectTransform.localScale = new Vector3(0f, 1f, 1f);

            // "İZ" bozuk bir sinyal gibi titreyerek belirir
            if (titleText != null)
            {
                RectTransform rect = titleText.rectTransform;
                Vector2 basePos = rect.anchoredPosition;
                Color baseColor = titleText.color;
                string[] variants = { "İZ", "I Z", "İ_", "_Z", "|Z", "İZ" };
                float g = 0f;
                while (g < 0.7f)
                {
                    titleText.text = variants[Random.Range(0, variants.Length)];
                    Color c = baseColor;
                    c.a = Random.Range(0.15f, 1f);
                    titleText.color = c;
                    rect.anchoredPosition = basePos + new Vector2(Random.Range(-10f, 10f), Random.Range(-3f, 3f));
                    yield return new WaitForSecondsRealtime(0.045f);
                    g += 0.045f;
                }
                titleText.text = "İZ";
                titleText.color = baseColor;
                rect.anchoredPosition = basePos;
            }

            if (titleAccent != null)
            {
                float a = 0f;
                while (a < 0.35f)
                {
                    a += Time.unscaledDeltaTime;
                    titleAccent.rectTransform.localScale = new Vector3(Mathf.SmoothStep(0f, 1f, a / 0.35f), 1f, 1f);
                    yield return null;
                }
                titleAccent.rectTransform.localScale = Vector3.one;
            }

            if (taglineText != null)
            {
                const string tagline = "Her adım bir iz bırakır.";
                for (int i = 1; i <= tagline.Length; i++)
                {
                    taglineText.text = tagline.Substring(0, i);
                    yield return new WaitForSecondsRealtime(0.03f);
                }
            }
        }

        void ShowTitleInstant()
        {
            SetAlpha(titleGroup, 1f);
            if (titleText != null) titleText.text = "İZ";
            if (titleAccent != null) titleAccent.rectTransform.localScale = Vector3.one;
            if (taglineText != null) taglineText.text = "Her adım bir iz bırakır.";
        }

        void Finish()
        {
            Active = false;
            Finished?.Invoke();
        }

        static void SetAlpha(CanvasGroup group, float alpha)
        {
            if (group != null) group.alpha = alpha;
        }

        static void SetAlpha(Text text, float alpha)
        {
            if (text == null) return;
            Color c = text.color;
            c.a = alpha;
            text.color = c;
        }
    }
}
