// ============================================================================
// İZ · IZMusic.cs
// Mekanik: Menü ve sunum müziği: intro sırasında sessiz, sunum açılınca yumuşak geçiş.
// Neden:   Müziğin intro filmiyle çakışmaması için.
// ============================================================================

using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Menü müziği ve sunum müziği (Assets/IZ/Resources/Muzik/menu, sunum). Intro oynarken sessiz,
    /// sunum açılınca sunum müziğine yumuşakça geçer. IZMenu kendiliğinden ekler.
    /// </summary>
    public class IZMusic : MonoBehaviour
    {
        /// <summary>Sunum modu açık mı (IZPresentation söyler).</summary>
        public static bool PresentationOpen;

        [Range(0f, 1f)] public float menuVolume = 0.5f;
        [Range(0f, 1f)] public float presentationVolume = 0.45f;
        public float fadeSeconds = 1.6f;

        AudioClip menuClip, presentationClip;
        AudioSource[] sources;
        int active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => PresentationOpen = false;

        void Awake()
        {
            menuClip = Resources.Load<AudioClip>("Muzik/menu");
            presentationClip = Resources.Load<AudioClip>("Muzik/sunum");
            sources = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                AudioSource s = gameObject.AddComponent<AudioSource>();
                s.loop = true;
                s.playOnAwake = false;
                s.volume = 0f;
                s.spatialBlend = 0f;
                s.ignoreListenerPause = true;
                sources[i] = s;
            }
        }

        void Start()
        {
            // eski kısa uğultu müziğin altında kalsın
            if (IZSfx.Instance != null) IZSfx.Instance.ambientVolume = Mathf.Min(IZSfx.Instance.ambientVolume, 0.06f);
        }

        void OnDestroy() => PresentationOpen = false;

        void Update()
        {
            AudioClip want = null;
            float vol = 0f;
            if (!IZIntro.Active)
            {
                if (PresentationOpen) { want = presentationClip; vol = presentationVolume; }
                else { want = menuClip; vol = menuVolume; }
                vol *= IZSettings.Music;
            }

            AudioSource cur = sources[active];
            if (want != null && cur.clip != want)
            {
                // yeni parçayı öbür kaynakta başlat, eskisi sönsün
                active = 1 - active;
                cur = sources[active];
                cur.clip = want;
                cur.volume = 0f;
                cur.Play();
            }
            float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeSeconds);
            for (int i = 0; i < 2; i++)
            {
                AudioSource s = sources[i];
                float target = i == active && want != null && s.clip == want ? vol : 0f;
                s.volume = Mathf.MoveTowards(s.volume, target, step * Mathf.Max(vol, 0.3f));
                if (s.volume <= 0.001f && target <= 0f && s.isPlaying && i != active) s.Stop();
            }
            if (want == null && cur.volume <= 0.001f && cur.isPlaying) cur.Pause();
            if (want != null && !cur.isPlaying) cur.UnPause();
        }
    }
}
