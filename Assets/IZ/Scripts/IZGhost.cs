// ============================================================================
// İZ · IZGhost.cs
// Mekanik: Hayalet yarışı: sen kaçarsın, bot tuzak kurar, kendi en hızlı kaçışının hayaleti yanında
//          koşar; her oda için ayrı rekor.
// Neden:   Tek başına pratik yapmak ve kendi rotanı geliştirmek için.
// ============================================================================

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Hayalet yarışı (ayrı tek kişilik mod, menüde "HAYALET YARIŞI"): her denemede sen kaçarsın, bot tuzak kurar,
    /// kendi en hızlı kaçışının hayaleti yanında koşar. Profil puanını etkilemez.
    /// Her oda (ve oda editörü düzeni) için ayrı rekor. Kaçış yolu 0.1 sn'de bir kaydedilir; daha hızlı kaçarsan
    /// yeni hayalet olur. Sadece yerel: diğer oyuncu yok, ağ yok, oynanışa etkisi yok (hayalet tuzaklara takılmaz).
    /// Kayıtlar: persistentDataPath/IZ_Hayalet/*.txt. Kendi kendine kurulur.
    /// </summary>
    public class IZGhost : MonoBehaviour
    {
        const float Step = 0.1f;

        static IZGhost instance;

        IZPhase lastPhase = IZPhase.Waiting;
        bool recording;
        float runStart, nextSample;
        readonly List<Vector3> rec = new List<Vector3>();

        List<Vector3> best;     // yüklü hayalet yolu
        float bestTime;         // sn
        string bestKey;

        GameObject ghost;
        Material ghostMat;
        Text hud;
        GameObject menuButton;
        float hudUntil;
        bool hudSticky;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZGhost");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZGhost>();
        }

        void Awake() { BuildHud(); }

        const int GhostRuns = 5;

        /// <summary>Menüdeki HAYALET YARIŞI butonu: bota karşı tek kişilik oda, ama roller değişmez.</summary>
        static void StartGhostRace()
        {
            if (IZNet.Instance == null) return;
            IZRound.PendingMatchRounds = GhostRuns;
            IZRound.GhostMode = true;
            IZNet.Instance.HostSolo();
            if (!IZRound.SoloMode) IZRound.GhostMode = false; // başlatılamadı
        }

        void Update()
        {
            IZRound r = IZRound.Instance;
            bool solo = r != null && r.IsSpawned && IZRound.SoloMode && IZRound.GhostMode;
            IZPhase phase = solo ? r.CurrentPhase : IZPhase.Waiting;
            bool mine = solo && r.LocalIsRunner && r.Runner != null;

            if (phase != lastPhase)
            {
                if (phase == IZPhase.Run && mine) BeginRun();
                if (lastPhase == IZPhase.Run && recording) EndRun(r);
                if (phase != IZPhase.Run) { recording = false; ShowGhost(false); }
                lastPhase = phase;
            }

            if (recording && mine)
            {
                float t = Time.time - runStart;
                if (Time.time >= nextSample)
                {
                    rec.Add(r.Runner.transform.position);
                    nextSample += Step;
                }
                MoveGhost(t);
                if (best != null)
                    SetHud("<color=#B48CFF>HAYALET</color>  ·  rekor " + Sec(bestTime) + "  ·  şimdi " + Sec(t), true);
            }

            IZMenu menu = IZMenu.Instance;
            bool showBtn = menu != null && menu.SideButtonsVisible;
            if (menuButton.activeSelf != showBtn) menuButton.SetActive(showBtn);

            if (hud.enabled && !hudSticky && Time.unscaledTime > hudUntil) hud.enabled = false;
            if (!solo && hud.enabled) hud.enabled = false;
        }

        // ───────────── kayıt ─────────────

        void BeginRun()
        {
            recording = true;
            runStart = Time.time;
            nextSample = Time.time;
            rec.Clear();
            string key = Key();
            if (key != bestKey) { bestKey = key; Load(key); }
            if (best != null) ShowGhost(true);
            else SetHud("<color=#B48CFF>HAYALET</color>  ·  bu odadaki ilk kaçışın hayalet olarak kaydedilecek", false, 5f);
        }

        void EndRun(IZRound r)
        {
            recording = false;
            ShowGhost(false);
            if ((IZResult)r.Result.Value != IZResult.Escaped || rec.Count < 5) { hudSticky = false; hud.enabled = false; return; }
            float time = rec.Count * Step;
            if (best == null || time < bestTime)
            {
                string diff = best == null ? "" : "  (" + "−" + Sec(bestTime - time) + ")";
                best = new List<Vector3>(rec);
                bestTime = time;
                Save(bestKey);
                SetHud("<color=#B48CFF>HAYALET</color>  ·  <color=#3DD4BF>YENİ REKOR  " + Sec(time) + "</color>" + diff, false, 5f);
            }
            else SetHud("<color=#B48CFF>HAYALET</color>  ·  rekor " + Sec(bestTime) + "  ·  " + Sec(time - bestTime) + " geride kaldın", false, 5f);
        }

        static string Sec(float s) => s.ToString("0.0", CultureInfo.InvariantCulture) + " sn";

        // oda sahnesi + (varsa) oda editörü düzeni
        static string Key()
        {
            string k = SceneManager.GetActiveScene().name;
            byte[] a = IZRoomEditor.Active;
            if (a != null)
            {
                uint h = 2166136261;
                foreach (byte b in a) { h ^= b; h *= 16777619; }
                k += "_" + h.ToString("x8");
            }
            return k;
        }

        static string PathOf(string key) => Path.Combine(Application.persistentDataPath, "IZ_Hayalet", key + ".txt");

        void Load(string key)
        {
            best = null;
            try
            {
                string p = PathOf(key);
                if (!File.Exists(p)) return;
                string[] lines = File.ReadAllLines(p);
                var list = new List<Vector3>(lines.Length);
                foreach (string line in lines)
                {
                    string[] v = line.Split(';');
                    if (v.Length < 3) continue;
                    list.Add(new Vector3(F(v[0]), F(v[1]), F(v[2])));
                }
                if (list.Count >= 5) { best = list; bestTime = list.Count * Step; }
            }
            catch (System.Exception e) { Debug.LogWarning("[IZGhost] okunamadı: " + e.Message); }
        }

        void Save(string key)
        {
            try
            {
                string p = PathOf(key);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                StringBuilder sb = new StringBuilder();
                foreach (Vector3 v in best)
                    sb.Append(v.x.ToString("0.00", CultureInfo.InvariantCulture)).Append(';')
                      .Append(v.y.ToString("0.00", CultureInfo.InvariantCulture)).Append(';')
                      .Append(v.z.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
                File.WriteAllText(p, sb.ToString());
            }
            catch (System.Exception e) { Debug.LogWarning("[IZGhost] kaydedilemedi: " + e.Message); }
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        // ───────────── görünüm ─────────────

        void MoveGhost(float t)
        {
            if (best == null || ghost == null) return;
            float f = t / Step;
            int i = Mathf.FloorToInt(f);
            if (i >= best.Count - 1)
            {
                ghost.transform.position = best[best.Count - 1];
                // hayalet çıkışa ulaştı: yavaşça kaybolur
                SetAlpha(Mathf.Clamp01(1f - (t - bestTime) / 1.5f) * 0.35f);
                return;
            }
            Vector3 a = best[i], b = best[i + 1];
            ghost.transform.position = Vector3.Lerp(a, b, f - i);
            Vector3 dir = b - a; dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) ghost.transform.rotation = Quaternion.LookRotation(dir);
            SetAlpha(0.35f);
        }

        void ShowGhost(bool on)
        {
            if (on && ghost == null) BuildGhost();
            if (ghost != null) ghost.SetActive(on);
            if (on) MoveGhost(0f);
        }

        void SetAlpha(float a)
        {
            if (ghostMat == null) return;
            Color c = new Color(0.72f, 0.55f, 1f, a);
            if (ghostMat.HasProperty("_BaseColor")) ghostMat.SetColor("_BaseColor", c);
            if (ghostMat.HasProperty("_Color")) ghostMat.SetColor("_Color", c);
        }

        void BuildGhost()
        {
            ghost = new GameObject("IZ Hayalet");
            DontDestroyOnLoad(ghost);
            ghostMat = MakeMaterial();

            // gövde (kapsül, ayak tabanı = kayıtlı konum) + vizör
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(ghost.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            body.GetComponent<Renderer>().sharedMaterial = ghostMat;

            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(visor.GetComponent<Collider>());
            visor.transform.SetParent(ghost.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.55f, 0.26f);
            visor.transform.localScale = new Vector3(0.42f, 0.14f, 0.1f);
            visor.GetComponent<Renderer>().sharedMaterial = ghostMat;

            foreach (Renderer rend in ghost.GetComponentsInChildren<Renderer>())
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            SetAlpha(0.35f);
            ghost.SetActive(false);
        }

        static Material MakeMaterial()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null)
            {
                Material m = new Material(sh);
                m.SetFloat("_Surface", 1f); // saydam
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                return m;
            }
            return new Material(Shader.Find("Sprites/Default")); // yedek: her zaman build'de olan saydam shader
        }

        // ───────────── yazı ─────────────

        void SetHud(string text, bool sticky, float seconds = 0f)
        {
            hud.text = text;
            hud.enabled = true;
            hudSticky = sticky;
            if (!sticky) hudUntil = Time.unscaledTime + seconds;
        }

        void BuildHud()
        {
            GameObject c = new GameObject("IZGhostCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 84; // menü butonu diğer yan butonlarla aynı katmanda
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;

            c.AddComponent<GraphicRaycaster>();

            // menü: sol sütun, HİKÂYE'nin üstü (sağ sütunda SUNUM'un solu)
            menuButton = new GameObject("Hayalet Butonu");
            menuButton.transform.SetParent(c.transform, false);
            RectTransform br = menuButton.AddComponent<RectTransform>();
            br.anchorMin = br.anchorMax = br.pivot = new Vector2(1f, 1f);
            br.anchoredPosition = new Vector2(-380f, -176f);
            br.sizeDelta = new Vector2(200f, 48f);
            menuButton.AddComponent<Image>().color = new Color(0.09f, 0.15f, 0.17f, 1f);
            Button btn = menuButton.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            btn.colors = cb;
            btn.onClick.AddListener(StartGhostRace);
            GameObject bl = new GameObject("Yazı");
            bl.transform.SetParent(menuButton.transform, false);
            RectTransform blr = bl.AddComponent<RectTransform>();
            blr.anchorMin = Vector2.zero; blr.anchorMax = Vector2.one; blr.offsetMin = blr.offsetMax = Vector2.zero;
            Text bt = bl.AddComponent<Text>();
            bt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bt.fontSize = 18;
            bt.alignment = TextAnchor.MiddleCenter;
            bt.supportRichText = true;
            bt.raycastTarget = false;
            bt.text = "<color=#B48CFF>HAYALET YARIŞI  ›</color>";
            menuButton.SetActive(false);

            GameObject g = new GameObject("Hayalet Yazısı");
            g.transform.SetParent(c.transform, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -200f); // süre, aşama ve puan satırının altı
            r.sizeDelta = new Vector2(1200f, 40f);
            hud = g.AddComponent<Text>();
            hud.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hud.fontSize = 22;
            hud.alignment = TextAnchor.MiddleCenter;
            hud.color = new Color(0.74f, 0.82f, 0.84f);
            hud.supportRichText = true;
            hud.raycastTarget = false;
            hud.enabled = false;
        }

        void LateUpdate()
        {
            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && hud.font != f) foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;
        }
    }
}
