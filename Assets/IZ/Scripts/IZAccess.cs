// ============================================================================
// İZ · IZAccess.cs
// Mekanik: Erişilebilirlik: renk körü filtresi (protanopi, döteranopi, tritanopi) ve nabız
//          göstergesi gibi seçenekler.
// Neden:   İzler, tuzaklar ve takım renkleri renge dayalı; renk körü oyuncuların da ayırt
//          edebilmesi için.
// ============================================================================

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Erişilebilirlik (Ayarlar › ERİŞİLEBİLİRLİK):
    ///  • Renk körü filtresi: tüm 3D görüntüye URP Channel Mixer ile renk düzeltmesi (daltonizasyon).
    ///    Protanopi / döteranopi / tritanopi. İzler, tuzaklar ve takım renkleri birbirinden ayrılır.
    ///  • Nabız göstergesi: kalp atışı sesini görmek için alt ortada atan bir gösterge
    ///    (işitme engelli ya da sessiz oynayan kaçan için). Renge değil boyuta ve çubuk sayısına dayanır.
    /// Kendi kendine kurulur, sahneye eklemek gerekmez.
    /// </summary>
    public class IZAccess : MonoBehaviour
    {
        // daltonizasyon matrisleri (yüzde): satır = çıkış kanalı R,G,B; sütun = giriş R,G,B
        static readonly int[][,] Mix =
        {
            null,
            new int[,] { { 100, 0, 0 }, { -25, 125, 0 }, { 30, -55, 124 } },   // protanopi
            new int[,] { { 100, 0, 0 }, { -44, 144, 0 }, { 26, -56, 130 } },   // döteranopi
            new int[,] { { 100, 0, 0 }, { 4, 153, -57 }, { 4, -51, 148 } },    // tritanopi
        };

        static IZAccess instance;
        Volume volume;
        ChannelMixer mixer;
        int applied = -1;

        Text meter;
        GameObject meterGo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZAccess");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZAccess>();
        }

        void Awake()
        {
            // renk filtresi: her sahnede geçerli, diğer efektlerin üstünde
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            mixer = profile.Add<ChannelMixer>(true);
            volume.sharedProfile = profile;
            volume.weight = 0f;
            BuildMeter();
        }

        void Update()
        {
            int mode = IZSettings.ColorBlind;
            if (mode != applied) Apply(mode);
            if (mode > 0)
            {
                // filtre sadece post-processing açık kamerada çalışır
                Camera cam = Camera.main;
                if (cam != null && cam.TryGetComponent(out UniversalAdditionalCameraData data) && !data.renderPostProcessing)
                    data.renderPostProcessing = true;
            }
            UpdateMeter();
        }

        void Apply(int mode)
        {
            applied = mode;
            int[,] m = Mix[mode];
            volume.weight = m == null ? 0f : 1f;
            if (m == null) return;
            mixer.redOutRedIn.Override(m[0, 0]); mixer.redOutGreenIn.Override(m[0, 1]); mixer.redOutBlueIn.Override(m[0, 2]);
            mixer.greenOutRedIn.Override(m[1, 0]); mixer.greenOutGreenIn.Override(m[1, 1]); mixer.greenOutBlueIn.Override(m[1, 2]);
            mixer.blueOutRedIn.Override(m[2, 0]); mixer.blueOutGreenIn.Override(m[2, 1]); mixer.blueOutBlueIn.Override(m[2, 2]);
        }

        // ───────────── nabız göstergesi ─────────────

        void BuildMeter()
        {
            GameObject c = new GameObject("IZAccessCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 89;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;

            meterGo = new GameObject("NabizGostergesi");
            meterGo.transform.SetParent(c.transform, false);
            RectTransform r = meterGo.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(0, 120);
            r.sizeDelta = new Vector2(700, 90);
            meter = meterGo.AddComponent<Text>();
            meter.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // ■ □ işaretleri bu yazı tipinde var
            meter.fontSize = 30;
            meter.alignment = TextAnchor.MiddleCenter;
            meter.supportRichText = true;
            meter.raycastTarget = false;
            meter.color = Color.white;
            meterGo.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            meterGo.SetActive(false);
        }

        void UpdateMeter()
        {
            IZRound r = IZRound.Instance;
            bool show = IZSettings.PulseMeter && r != null && r.IsSpawned && r.LocalIsRunner
                        && r.CurrentPhase == IZPhase.Run && !IZGameHud.Paused;
            if (meterGo.activeSelf != show) meterGo.SetActive(show);
            if (!show) return;

            float k = IZHeartbeat.Intensity;
            int bars = Mathf.Clamp(Mathf.CeilToInt(k * 5f - 0.01f), 0, 5);
            float beat = Mathf.Clamp01(1f - IZHeartbeat.SinceBeat / 0.3f);
            System.Text.StringBuilder sb = new System.Text.StringBuilder("NABIZ  ");
            for (int i = 0; i < 5; i++) sb.Append(i < bars ? "■ " : "□ ");
            if (bars >= 4) sb.Append(" <b>TUZAK ÇOK YAKIN</b>");
            else if (bars >= 2) sb.Append(" TUZAK YAKIN");
            meter.text = sb.ToString();
            meterGo.transform.localScale = Vector3.one * (1f + 0.18f * beat * (bars > 0 ? 1f : 0f));
            meter.color = bars >= 4 ? new Color(1f, 0.92f, 0.3f) : Color.white;
        }
    }
}
