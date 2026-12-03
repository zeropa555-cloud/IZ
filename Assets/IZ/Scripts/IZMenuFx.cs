// ============================================================================
// İZ · IZMenuFx.cs
// Mekanik: Menünün 'canlı kamera kaydı' efektleri: sinyal bozulması, akan saat, tarama bandı, ARGOS
//          kayıt satırları.
// Neden:   İzlenen bir deney tesisi atmosferi için; sadece görsel.
// ============================================================================

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Menünün "canlı kamera kaydı" efektleri:
    /// • İZ yazısında renk gölgeleri ve arada bir sinyal bozulması
    /// • akan güvenlik saati
    /// • aşağı kayan tarama bandı
    /// • sağ altta ARGOS'un canlı kayıt satırları (daktilo efektiyle)
    /// Hepsi sadece görsel; menünün çalışmasına karışmaz.
    /// </summary>
    public class IZMenuFx : MonoBehaviour
    {
        [Header("Başlık gölgeleri")]
        public Text title;
        public Text ghostTeal;
        public Text ghostRed;
        public float ghostOffset = 4f;
        [Range(0f, 1f)] public float ghostTealAlpha = 0.35f;
        [Range(0f, 1f)] public float ghostRedAlpha = 0.22f;
        public Vector2 glitchEvery = new Vector2(3.5f, 7f);

        [Header("Saat")]
        public Text clock;
        public string clockSuffix = "   ·   KAM 00   ·   ANA MENÜ";

        [Header("Tarama bandı")]
        public RectTransform band;
        public float bandSeconds = 7f;

        [Header("ARGOS canlı kayıt")]
        public Text log;
        public CanvasGroup logGroup;
        public int logLines = 5;
        public float logEvery = 2.2f;
        public float charDelay = 0.022f;

        static readonly string[] Messages =
        {
            "DENEK 07  ·  NABIZ {0}",
            "DENEK 13  ·  NABIZ {0}",
            "İZ KAYDI 00{1} ARŞİVLENDİ",
            "İZLEME ODASI  ·  HAZIR",
            "TUZAK STOKU  ·  3 / 3",
            "ÇIKIŞ KAPISI  ·  KİLİTLİ",
            "KART İSTASYONU {2}  ·  ÇEVRİMİÇİ",
            "DENEME SAYACI  ·  0 / 6",
            "TAHMİN DOĞRULUĞU  ·  %{3}",
            "KAYIT KESİNTİSİZ",
            "DENEK 07 KAPIYA ELİNİ KOYDU",
            "DENEK 13 ADIMLARI SAYIYOR",
        };

        readonly List<string> shown = new List<string>();
        Vector2 titleBase;
        float nextGlitch;
        bool glitching;
        int clockBase;
        float clockStart;
        int lastMessage = -1;

        void Start()
        {
            if (title != null) titleBase = title.rectTransform.anchoredPosition;
            nextGlitch = Time.unscaledTime + Random.Range(glitchEvery.x, glitchEvery.y);
            clockBase = 3 * 3600 + 21 * 60 + Random.Range(0, 59);
            clockStart = Time.unscaledTime;
            if (log != null)
            {
                log.text = "";
                StartCoroutine(LogLoop());
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;

            // başlık gölgeleri başlığın görünürlüğünü takip eder
            if (title != null)
            {
                float a = title.color.a;
                if (!glitching)
                {
                    Place(ghostTeal, new Vector2(-ghostOffset, 0f), ghostTealAlpha * a);
                    Place(ghostRed, new Vector2(ghostOffset, 0f), ghostRedAlpha * a);
                }
                bool menuShown = IZMenu.Instance == null || IZMenu.Instance.menuGroup == null || IZMenu.Instance.menuGroup.alpha > 0.99f;
                if (!glitching && menuShown && a > 0.95f && now >= nextGlitch) StartCoroutine(Glitch());
            }

            if (clock != null)
            {
                int t = clockBase + (int)(now - clockStart);
                clock.text = $"{t / 3600 % 24:00}:{t / 60 % 60:00}:{t % 60:00}{clockSuffix}";
            }

            if (band != null)
            {
                RectTransform parent = band.parent as RectTransform;
                float h = parent != null ? parent.rect.height : 1080f;
                float k = (now % bandSeconds) / bandSeconds;
                band.anchoredPosition = new Vector2(0f, Mathf.Lerp(band.rect.height, -h, k));
            }
        }

        void Place(Text ghost, Vector2 offset, float alpha)
        {
            if (ghost == null) return;
            ghost.text = title.text;
            ghost.rectTransform.anchoredPosition = titleBase + offset;
            Color c = ghost.color;
            c.a = alpha;
            ghost.color = c;
        }

        IEnumerator Glitch()
        {
            glitching = true;
            RectTransform rect = title.rectTransform;
            Color baseColor = title.color;
            float t = 0f;
            float duration = Random.Range(0.18f, 0.35f);
            while (t < duration)
            {
                float jump = Random.Range(-14f, 14f);
                rect.anchoredPosition = titleBase + new Vector2(Random.Range(-5f, 5f), 0f);
                Place(ghostTeal, new Vector2(-ghostOffset + jump, Random.Range(-3f, 3f)), ghostTealAlpha * 2f);
                Place(ghostRed, new Vector2(ghostOffset - jump, Random.Range(-3f, 3f)), ghostRedAlpha * 2.5f);
                Color c = baseColor;
                c.a = Random.Range(0.55f, 1f);
                title.color = c;
                yield return new WaitForSecondsRealtime(0.04f);
                t += 0.04f;
            }
            rect.anchoredPosition = titleBase;
            title.color = baseColor;
            glitching = false;
            nextGlitch = Time.unscaledTime + Random.Range(glitchEvery.x, glitchEvery.y);
        }

        IEnumerator LogLoop()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            while (true)
            {
                int index;
                do index = Random.Range(0, Messages.Length); while (index == lastMessage && Messages.Length > 1);
                lastMessage = index;
                string line = "› " + string.Format(Messages[index], Random.Range(68, 96), Random.Range(1, 9),
                    "ABC"[Random.Range(0, 3)], Random.Range(54, 79));

                shown.Add("");
                if (shown.Count > logLines) shown.RemoveAt(0);
                for (int i = 1; i <= line.Length; i++)
                {
                    shown[shown.Count - 1] = line.Substring(0, i) + (i < line.Length ? "▌" : "");
                    Render();
                    yield return new WaitForSecondsRealtime(charDelay);
                }
                yield return new WaitForSecondsRealtime(logEvery);
            }
        }

        void Render()
        {
            // eski satırlar soluk, en yenisi parlak
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < shown.Count; i++)
            {
                bool newest = i == shown.Count - 1;
                float a = newest ? 1f : Mathf.Lerp(0.25f, 0.6f, i / (float)Mathf.Max(1, shown.Count - 1));
                string hex = ColorUtility.ToHtmlStringRGBA(newest ? new Color(0.24f, 0.83f, 0.75f, a) : new Color(0.65f, 0.74f, 0.77f, a));
                sb.Append("<color=#").Append(hex).Append('>').Append(shown[i]).Append("</color>");
                if (i < shown.Count - 1) sb.Append('\n');
            }
            log.text = sb.ToString();
        }
    }
}
