// ============================================================================
// İZ · IZReplay.cs
// Mekanik: Maç tekrarı: kuşbakışı haritada her denemenin kaçış yolu, tuzaklar, kartlar ve sahte
//          izler yeniden oynatılır.
// Neden:   Maç sonunda iki oyuncunun birbirini nasıl okuduğunu birlikte görmesi için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Maç tekrarı: maç bitince (KAPI KİME AÇILDI ekranı) sağ üstte "MAÇ TEKRARI" butonu.
    /// Odanın kuşbakışı haritasında her denemenin kaçış yolu baştan oynatılır; o denemenin tuzakları
    /// (basılanlar çarpılı), kartlar, başlangıç, çıkış ve sahte izler görünür. Denemeler arasında gezilir.
    /// Veri: tur boyunca eşitlenen iz kaydı + her kaçışın sonunda bu bilgisayarda alınan tuzak fotoğrafı.
    /// Kendi kendine kurulur.
    /// </summary>
    public class IZReplay : MonoBehaviour
    {
        struct TrapShot { public Vector2 p; public int type; public bool spent; }
        class RoundShot { public List<TrapShot> traps = new List<TrapShot>(); public int result, read; public int runner; }

        static IZReplay instance;
        readonly Dictionary<int, RoundShot> shots = new Dictionary<int, RoundShot>();
        IZRound round, lastRound;
        int lastPhase = -1;

        // arayüz
        GameObject openButton, root, mapGo;
        RectTransform map;
        Text info, playText;
        readonly List<Image> dots = new List<Image>();
        readonly List<GameObject> statics = new List<GameObject>();
        Image runnerDot;
        Font font;

        // oynatma
        readonly List<IZTracePoint> path = new List<IZTracePoint>();
        int viewRound = 1;
        float shown;          // gösterilen nokta sayısı (kesirli)
        bool playing = true;
        float speed = 1f;
        Bounds area;

        static readonly Color TrapCol = new Color(1f, 0.42f, 0.37f);
        static readonly Color PathCol = new Color(0.24f, 0.83f, 0.75f);
        static readonly Color FakeCol = new Color(0.72f, 0.55f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZReplay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZReplay>();
        }

        void Awake() { Build(); }

        // ───────────── kayıt ─────────────

        void Update()
        {
            round = IZRound.Instance != null && IZRound.Instance.IsSpawned ? IZRound.Instance : null;
            if (round != lastRound) { lastRound = round; shots.Clear(); lastPhase = -1; if (root.activeSelf) root.SetActive(false); }
            if (round == null) { if (openButton.activeSelf) openButton.SetActive(false); return; }

            int phase = (int)round.CurrentPhase;
            if (phase != lastPhase)
            {
                // kaçış bitti: bu denemenin tuzaklarını sakla (bir sonraki denemede silinecekler)
                if (lastPhase == (int)IZPhase.Run) Snapshot();
                if (phase == (int)IZPhase.Prep && lastPhase == (int)IZPhase.Final) shots.Clear(); // yeni maç
                lastPhase = phase;
            }

            bool final = phase == (int)IZPhase.Final && !IZGameHud.Paused;
            if (!final && root.activeSelf) root.SetActive(false);
            bool showBtn = final && !root.activeSelf;
            if (openButton.activeSelf != showBtn) openButton.SetActive(showBtn);

            if (root.activeSelf) Tick();

        }

        void Snapshot()
        {
            RoundShot s = new RoundShot
            {
                result = round.Result.Value,
                read = round.ReadScore.Value,
                runner = round.RunnerTag
            };
            foreach (IZTrap t in round.Traps)
                s.traps.Add(new TrapShot { p = new Vector2(t.position.x, t.position.z), type = t.type, spent = t.Spent });
            shots[round.RoundNumber.Value] = s;
        }

        // ───────────── oynatma ─────────────

        void Open()
        {
            root.SetActive(true);
            viewRound = 1;
            Load(viewRound);
        }

        int MaxRound()
        {
            int m = 0;
            foreach (IZTracePoint p in round.Trace) if (p.round > m) m = p.round;
            foreach (int k in shots.Keys) if (k > m) m = k;
            return Mathf.Max(1, m);
        }

        void Load(int r)
        {
            viewRound = Mathf.Clamp(r, 1, MaxRound());
            path.Clear();
            foreach (IZTracePoint p in round.Trace) if (p.round == viewRound) path.Add(p);
            shown = 0f;
            playing = true;

            // harita sınırları: oda + bütün noktalar
            IZRoom room = round.Room;
            area = room != null ? room.bounds : new Bounds(Vector3.zero, Vector3.one * 10f);
            foreach (IZTracePoint p in path) area.Encapsulate(new Vector3(p.x, area.center.y, p.z));

            foreach (GameObject g in statics) Destroy(g);
            statics.Clear();
            if (room != null)
            {
                if (room.blockers != null)
                    foreach (Collider c in room.blockers)
                        if (c != null) Rect2(c.bounds, new Color(0.2f, 0.27f, 0.3f, 1f));
                if (room.cardStations != null)
                    for (int i = 0; i < room.cardStations.Length; i++)
                        if (room.cardStations[i] != null) Marker(room.cardStations[i].position, ((char)('A' + i)).ToString(), new Color(1f, 0.68f, 0.32f), 30);
                if (room.spawnPoint != null) Marker(room.spawnPoint.position, "BAŞ", new Color(0.74f, 0.82f, 0.84f), 48);
                if (room.exitPoint != null) Marker(room.exitPoint.position, "ÇIKIŞ", new Color(0.74f, 0.82f, 0.84f), 64);
            }
            if (shots.TryGetValue(viewRound, out RoundShot s))
                foreach (TrapShot t in s.traps)
                {
                    string[] letters = { "D", "A", "Y", "K" };
                    string l = t.type >= 0 && t.type < letters.Length ? letters[t.type] : "?";
                    Marker(new Vector3(t.p.x, 0, t.p.y), t.spent ? l + "×" : l, t.spent ? TrapCol : new Color(TrapCol.r, TrapCol.g, TrapCol.b, 0.7f), 34);
                }

            // nokta havuzu
            while (dots.Count < path.Count)
            {
                Image d = Img(mapGo.transform, new Vector2(7, 7), PathCol);
                dots.Add(d);
            }
            for (int i = 0; i < dots.Count; i++)
            {
                bool use = i < path.Count;
                dots[i].gameObject.SetActive(false);
                if (!use) continue;
                dots[i].rectTransform.anchoredPosition = ToMap(new Vector3(path[i].x, 0, path[i].z));
                dots[i].color = path[i].fake != 0 ? FakeCol : PathCol;
                dots[i].rectTransform.sizeDelta = path[i].loud != 0 ? new Vector2(13, 13) : new Vector2(7, 7); // ses izi
            }
            runnerDot.transform.SetAsLastSibling();
            UpdateInfo();
        }

        void Tick()
        {
            if (playing && path.Count > 0)
            {
                // iz noktaları yaklaşık 0,2 sn arayla kaydediliyor: 1× ≈ gerçek hız
                shown = Mathf.Min(path.Count, shown + Time.unscaledDeltaTime / 0.2f * speed);
                if (shown >= path.Count) playing = false;
            }
            int n = Mathf.FloorToInt(shown);
            for (int i = 0; i < path.Count && i < dots.Count; i++)
            {
                bool on = i < n;
                if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
            }
            bool any = n > 0 && path.Count > 0;
            runnerDot.gameObject.SetActive(any);
            if (any) runnerDot.rectTransform.anchoredPosition = dots[Mathf.Min(n, path.Count) - 1].rectTransform.anchoredPosition;
            playText.text = playing ? "||  DURAKLAT" : (shown >= path.Count ? "BAŞTAN  ›" : "OYNAT  ›");

            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.rightArrowKey.wasPressedThisFrame) Load(viewRound + 1);
                else if (kb.leftArrowKey.wasPressedThisFrame) Load(viewRound - 1);
                else if (kb.spaceKey.wasPressedThisFrame) TogglePlay();
            }
        }

        void TogglePlay()
        {
            if (shown >= path.Count) shown = 0f;
            playing = !playing;
        }

        void UpdateInfo()
        {
            string runner = "?", res = "", read = "";
            foreach (IZRoundRecord r in round.Records)
                if (r.round == viewRound)
                {
                    runner = r.runner == 0 ? "DENEK 07" : r.runner == 2 ? "DENEK 21" : "DENEK 13";
                    res = (IZResult)r.result == IZResult.Escaped ? "KAÇTI" : (IZResult)r.result == IZResult.Caught ? "YAKALANDI" : "SÜRE BİTTİ";
                    read = "OKUMA %" + r.read;
                }
            info.text = $"DENEME {viewRound} / {MaxRound()}   ·   KAÇAN {runner}   ·   {res}   ·   {read}";
        }

        Vector2 ToMap(Vector3 w)
        {
            Vector2 size = map.rect.size;
            float sx = size.x / Mathf.Max(0.01f, area.size.x), sz = size.y / Mathf.Max(0.01f, area.size.z);
            float s = Mathf.Min(sx, sz) * 0.92f;
            return new Vector2((w.x - area.center.x) * s, (w.z - area.center.z) * s);
        }

        void Rect2(Bounds b, Color c)
        {
            Vector2 a = ToMap(b.min), z = ToMap(b.max);
            Image i = Img(mapGo.transform, new Vector2(Mathf.Abs(z.x - a.x), Mathf.Abs(z.y - a.y)), c);
            i.rectTransform.anchoredPosition = (a + z) * 0.5f;
            statics.Add(i.gameObject);
        }

        void Marker(Vector3 w, string label, Color c, float width)
        {
            Text t = MakeText(mapGo.transform, 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), ToMap(w), new Vector2(width, 30));
            t.text = "<b>" + label + "</b>";
            t.color = c;
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            statics.Add(t.gameObject);
        }

        // ───────────── kurulum ─────────────

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZReplayCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 92;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            openButton = ButtonBox(c.transform, new Vector2(1, 1), new Vector2(-28, -28), new Vector2(300, 52), new Vector2(1, 1), "MAÇ TEKRARI  ›", Open);

            root = Panel(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 960), new Color(0.03f, 0.055f, 0.065f, 0.98f));
            MakeText(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(900, 26), new Vector2(0, 0.5f)).text = "<color=#3DD4BF>ARGOS  ·  KAYIT ARŞİVİ</color>";
            MakeText(root.transform, 40, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -82), new Vector2(900, 56), new Vector2(0, 0.5f)).text = "MAÇ TEKRARI";
            MakeText(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -40), new Vector2(520, 26), new Vector2(1, 0.5f)).text =
                "<color=#7d8a88>←  →  DENEME   ·   BOŞLUK  OYNAT</color>";
            info = MakeText(root.transform, 20, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -82), new Vector2(900, 30), new Vector2(1, 0.5f));
            info.color = new Color(1f, 0.68f, 0.32f);

            mapGo = Panel(root.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1400, 690), new Color(0.06f, 0.09f, 0.1f, 1f));
            map = (RectTransform)mapGo.transform;
            runnerDot = Img(mapGo.transform, new Vector2(18, 18), Color.white);

            ButtonBox(root.transform, new Vector2(0, 0), new Vector2(50, 36), new Vector2(200, 52), new Vector2(0, 0), "‹  ÖNCEKİ", () => Load(viewRound - 1));
            ButtonBox(root.transform, new Vector2(0, 0), new Vector2(270, 36), new Vector2(200, 52), new Vector2(0, 0), "SONRAKİ  ›", () => Load(viewRound + 1));
            playText = ButtonBox(root.transform, new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(260, 52), new Vector2(0.5f, 0), "OYNAT  ›", TogglePlay).GetComponentInChildren<Text>();
            Text sp = null;
            sp = ButtonBox(root.transform, new Vector2(0.5f, 0), new Vector2(200, 36), new Vector2(120, 52), new Vector2(0, 0), "1×", () =>
            {
                speed = speed >= 4f ? 1f : speed * 2f;
                sp.text = speed + "×";
            }).GetComponentInChildren<Text>();
            ButtonBox(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false));
            MakeText(root.transform, 14, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 104), new Vector2(1300, 24), new Vector2(0.5f, 0.5f)).text =
                "<color=#3DD4BF>●</color> kaçışın yolu   <color=#B98CFF>●</color> sahte iz   <color=#FF6B5E>D A Y K</color> diken · alarm · yapışkan · karartma (× basıldı)   <color=#FFAD52>A B C</color> kartlar";

            root.SetActive(false);
            openButton.SetActive(false);
        }

        GameObject Panel(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            GameObject g = new GameObject("Panel");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            g.AddComponent<Image>().color = color;
            return g;
        }

        Image Img(Transform parent, Vector2 size, Color color)
        {
            GameObject g = new GameObject("Nokta");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            Image i = g.AddComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        GameObject ButtonBox(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, System.Action click)
        {
            GameObject g = new GameObject("Buton");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            g.AddComponent<Image>().color = new Color(0.09f, 0.15f, 0.17f, 1f);
            Button b = g.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            b.onClick.AddListener(() => click());
            Text t = MakeText(g.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            t.text = label;
            t.color = new Color(0.24f, 0.83f, 0.75f);
            return g;
        }

        Text MakeText(Transform parent, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2? pivot = null)
        {
            GameObject g = new GameObject("Yazı");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = box;
            Text t = g.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = new Color(0.74f, 0.82f, 0.84f);
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }
    }
}
