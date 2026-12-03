// ============================================================================
// İZ · IZSfx.cs
// Mekanik: Menü sesleri: ses alanları boşsa kodla basit yer tutucu sesler üretir.
// Neden:   Ses tasarımcısı kendi seslerini sürükleyene kadar oyunun sessiz kalmaması için.
// ============================================================================

using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Menü sesleri. Inspector'daki ses alanları boşsa basit yer tutucu sesler kodla üretilir.
    /// Ses tasarımcısı kendi seslerini bu alanlara sürükleyince otomatik olarak onlar çalar.
    /// </summary>
    public class IZSfx : MonoBehaviour
    {
        public static IZSfx Instance { get; private set; }

        [Header("Kaynaklar (sahne kurucu bağlar)")]
        public AudioSource sfxSource;
        public AudioSource ambientSource;

        [Header("Sesler (boş bırakılırsa yer tutucu üretilir)")]
        public AudioClip typeClip;
        public AudioClip hoverClip;
        public AudioClip clickClip;
        public AudioClip heartbeatClip;
        public AudioClip ambientClip;

        [Header("Ses seviyeleri")]
        [Range(0f, 1f)] public float typeVolume = 0.18f;
        [Range(0f, 1f)] public float hoverVolume = 0.25f;
        [Range(0f, 1f)] public float clickVolume = 0.4f;
        [Range(0f, 1f)] public float heartbeatVolume = 0.7f;
        [Range(0f, 1f)] public float ambientVolume = 0.22f;

        const int Rate = 44100;

        void Awake()
        {
            Instance = this;
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
            if (ambientSource == null) ambientSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            ambientSource.playOnAwake = false;
            ambientSource.loop = true;

            if (typeClip == null) typeClip = Make("iz_type", 0.03f, t => Square(t, 1700f) * Decay(t, 120f) * 0.6f);
            if (hoverClip == null) hoverClip = Make("iz_hover", 0.05f, t => Mathf.Sin(2f * Mathf.PI * 920f * t) * Decay(t, 70f));
            if (clickClip == null) clickClip = Make("iz_click", 0.12f, t => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(640f, 260f, t / 0.12f) * t) * Decay(t, 30f));
            if (heartbeatClip == null) heartbeatClip = Make("iz_heartbeat", 0.75f, HeartbeatWave);
            if (ambientClip == null) ambientClip = Make("iz_ambient", 4f, Ambient);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Type() => Play(typeClip, typeVolume, Random.Range(0.9f, 1.1f));
        public void Hover() { if (!IZIntro.Active) Play(hoverClip, hoverVolume, 1f); }
        public void Click() => Play(clickClip, clickVolume, 1f);
        public void Heartbeat() => Play(heartbeatClip, heartbeatVolume, 1f);
        public void Heartbeat(float volumeScale) => Play(heartbeatClip, heartbeatVolume * volumeScale, Random.Range(0.97f, 1.03f));

        public void PlayAmbient()
        {
            ambientWanted = true;
            if (ambientSource == null || ambientClip == null || ambientSource.isPlaying) return;
            ambientSource.clip = ambientClip;
            ambientSource.volume = 0f;
            ambientSource.Play();
        }

        bool ambientWanted;

        void Update()
        {
            // Intro (video) oynarken menü ambiyansı susar, menüye dönünce yavaşça geri gelir
            if (ambientSource == null || !ambientSource.isPlaying) return;
            float target = ambientWanted && !IZIntro.Active ? ambientVolume * IZSettings.Sfx : 0f;
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, target, Time.unscaledDeltaTime * (target > 0f ? 0.15f : 1.5f));
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, volume * IZSettings.Sfx);
        }

        // ───────── yer tutucu ses üretimi ─────────
        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            int count = Mathf.CeilToInt(seconds * Rate);
            float[] data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Decay(float t, float speed) => Mathf.Exp(-t * speed);
        static float Square(float t, float freq) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t));

        static float HeartbeatWave(float t)
        {
            float Thump(float start)
            {
                float local = t - start;
                if (local < 0f) return 0f;
                return Mathf.Sin(2f * Mathf.PI * 52f * local) * Decay(local, 14f);
            }
            return (Thump(0f) + Thump(0.27f) * 0.75f) * 0.9f;
        }

        static float Ambient(float t)
        {
            // 4 saniyede tam döngü yapan frekanslar: döngü dikişsiz olur.
            float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
            float drone = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.25f
                        + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.12f;
            return drone * swell * 0.5f;
        }
    }
}
