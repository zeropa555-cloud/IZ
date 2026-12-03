// ============================================================================
// İZ · IZTraceView.cs
// Mekanik: İz kaydı, oyunun kalbi ('Her adım bir iz bırakır'): hazırlıkta kaçacak deneğin önceki
//          bütün yolları yere çizilir; kaçışta Gözetmen canlı yolu görür.
// Neden:   Gözetmen'in tuzakları rastgele değil, rakibin alışkanlıklarını okuyarak kurması için.
//          Oyun bir 'birbirini okuma' oyunu.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace IZ
{
    /// <summary>
    /// İz kaydını yere çizer — oyunun kalbi: "Her adım bir iz bırakır."
    /// • Hazırlıkta: şu an kaçacak deneğin ÖNCEKİ bütün yolları (iki oyuncu da görür; yeni olan parlak, eskiler soluk)
    /// • Kaçışta: Gözetmen kaçanın şu anki yolunu canlı görür; kaçan kendi eski izlerini soluk görür
    /// • Sonuçta: bu denemenin yolu parlak, eskiler soluk
    /// Denek 07'nin izleri turkuaz, Denek 13'ünkiler turuncu.
    /// IZTrapField açılınca kendiliğinden eklenir, kurulum gerekmez.
    /// </summary>
    public class IZTraceView : MonoBehaviour
    {
        public Color color07 = new Color(0.24f, 0.83f, 0.75f);
        public Color color13 = new Color(1f, 0.55f, 0.22f);
        public Color color21 = new Color(0.75f, 0.92f, 0.3f); // sabotaj modunda Denek 21
        public float width = 0.07f;
        public float height = 0.035f;
        [Tooltip("Yeni (son) eski izin parlaklığı; daha eskiler gittikçe solar.")]
        public float pastAlpha = 0.75f;
        public float minAlpha = 0.18f;

        readonly List<LineRenderer> pool = new List<LineRenderer>();
        Material material;
        [Tooltip("Sonuçta bu denemenin yolu kaç saniyede baştan çizilir (açıklama).")]
        public float revealSeconds = 3f;
        /// <summary>Açıklama çizimi sürüyor mu? (HUD sonucu bundan sonra gösterir)</summary>
        public static bool Revealing { get; private set; }
        /// <summary>Açıklamanın ilerleyişi 0-1.</summary>
        public static float RevealProgress { get; private set; }

        readonly List<LineRenderer> revealLines = new List<LineRenderer>();
        readonly List<Vector3[]> revealPoints = new List<Vector3[]>();
        float revealStart;
        int lastCount = -1;
        int lastPhase = -1;
        int lastRound = -1;
        ulong lastRunner = ulong.MaxValue;
        bool lastWatcher;
        float pulse;

        struct Segment
        {
            public List<Vector3> points;
            public byte round;
            public byte who;
            public bool fake;
            public bool loud;
        }

        [Tooltip("Sahte izin rengi (sadece izi bırakan kişi ve maç sonu görür).")]
        public Color fakeColor = new Color(0.72f, 0.45f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Revealing = false;
            RevealProgress = 0f;
        }

        void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default");
            material = new Material(shader) { name = "İz Çizgisi" };
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        void Update()
        {
            IZRound round = IZRound.Instance;
            if (round == null || !round.IsSpawned || round.Trace == null)
            {
                Show(0);
                return;
            }

            bool watcher = round.LocalIsWatcher;
            if (round.Phase.Value != lastPhase && round.CurrentPhase == IZPhase.Result) revealStart = Time.time;
            if (IZCutscene.Playing) revealStart = Time.time; // açıklama ara sahneden sonra başlar
            bool changed = round.Trace.Count != lastCount || round.Phase.Value != lastPhase || round.RoundNumber.Value != lastRound
                           || round.RunnerId.Value != lastRunner || watcher != lastWatcher;
            if (changed)
            {
                lastCount = round.Trace.Count;
                lastPhase = round.Phase.Value;
                lastRound = round.RoundNumber.Value;
                lastRunner = round.RunnerId.Value;
                lastWatcher = watcher;
                Rebuild(round, watcher);
            }

            UpdateReveal(round);

            // hazırlıkta eski izler hafifçe nabız gibi atar: "onu oku"
            if (round.CurrentPhase == IZPhase.Prep)
            {
                pulse += Time.deltaTime;
                float k = 0.85f + 0.15f * Mathf.Sin(pulse * 2.6f);
                foreach (LineRenderer l in pool)
                    if (l.gameObject.activeSelf) l.widthMultiplier = width * k;
            }
        }

        void UpdateReveal(IZRound round)
        {
            if (round.CurrentPhase != IZPhase.Result || revealLines.Count == 0)
            {
                Revealing = false;
                RevealProgress = 1f;
                return;
            }
            float k = Mathf.Clamp01((Time.time - revealStart) / Mathf.Max(0.1f, revealSeconds));
            Revealing = k < 1f;
            RevealProgress = k;
            int total = 0;
            foreach (Vector3[] pts in revealPoints) total += pts.Length;
            int shown = Mathf.CeilToInt(total * k);
            for (int i = 0; i < revealLines.Count; i++)
            {
                Vector3[] pts = revealPoints[i];
                int n = Mathf.Clamp(shown, 0, pts.Length);
                shown -= pts.Length;
                LineRenderer l = revealLines[i];
                l.positionCount = n;
                if (n > 0) l.SetPositions(pts);
            }
        }

        void Rebuild(IZRound round, bool watcher)
        {
            revealLines.Clear();
            revealPoints.Clear();
            IZPhase phase = round.CurrentPhase;
            int current = round.RoundNumber.Value;
            byte runnerTag = round.RunnerTag;
            float floorY = round.Room != null ? round.Room.floorY : 0f;

            List<Segment> segments = Split(round, floorY + height);

            // hangi denemeler görünecek, ne parlaklıkta
            List<int> pastRounds = new List<int>();
            foreach (Segment s in segments)
                if (s.who == runnerTag && s.round != current && !pastRounds.Contains(s.round)) pastRounds.Add(s.round);
            pastRounds.Sort();

            int used = 0;
            foreach (Segment s in segments)
            {
                if (s.points.Count < 2) continue;
                float alpha;
                bool live = s.round == current;
                if (phase == IZPhase.Final)
                {
                    // maç sonu: iki deneğin bütün izleri üst üste — kim nereden kaçtı
                    alpha = 0.5f;
                }
                else if (live)
                {
                    // bu denemenin yolu: kaçışta sadece gözetmen görür, sonuçta herkes
                    if (phase == IZPhase.Run && watcher) alpha = 0.95f;
                    else if (phase == IZPhase.Result) alpha = 1f;
                    else continue;
                }
                else
                {
                    // eski yollar: sadece şu anki kaçanınkiler
                    if (s.who != runnerTag) continue;
                    int age = pastRounds.Count - 1 - pastRounds.IndexOf(s.round); // 0 = en yeni
                    alpha = Mathf.Max(minAlpha, pastAlpha * Mathf.Pow(0.6f, age));
                    if (phase == IZPhase.Run && !watcher) alpha *= 0.55f; // kaçan kendi izini soluk görür
                    if (phase == IZPhase.Result) alpha *= 0.5f;
                }
                Color c = s.who == 0 ? color07 : s.who == 2 ? color21 : color13;
                // sahte iz: gözetmen gerçeğinden ayıramaz; izi bırakan kendi blöfünü mor görür, maç sonunda herkes
                byte myTag = (byte)round.TeamOf(round.NetworkManager.LocalClientId);
                if (s.fake && (phase == IZPhase.Final || s.who == myTag)) c = fakeColor;
                LineRenderer line = Get(used++);
                Color end = c; end.a = alpha;
                Color start = c; start.a = alpha * 0.35f;
                line.startColor = start;
                line.endColor = end;
                line.widthMultiplier = width * (live ? 1.15f : 1f) * (s.loud ? 2.4f : 1f); // koşarak geçilen yer: ses izi, kalın
                Vector3[] arr = s.points.ToArray();
                line.positionCount = arr.Length;
                line.SetPositions(arr);
                if (live && phase == IZPhase.Result)
                {
                    revealLines.Add(line);
                    revealPoints.Add(arr);
                }
            }
            Show(used);
        }

        static List<Segment> Split(IZRound round, float y)
        {
            List<Segment> result = new List<Segment>();
            Segment cur = default;
            bool open = false;
            for (int i = 0; i < round.Trace.Count; i++)
            {
                IZTracePoint p = round.Trace[i];
                bool newSeg = !open || p.brk != 0 || p.round != cur.round || p.who != cur.who || (p.fake != 0) != cur.fake || (p.loud != 0) != cur.loud;
                if (newSeg)
                {
                    // sadece yürüme/koşma değiştiyse çizgi kopmasın: önceki parçanın son noktasından devam
                    bool joinPrev = open && p.brk == 0 && p.round == cur.round && p.who == cur.who && (p.fake != 0) == cur.fake && cur.points.Count > 0;
                    Vector3 last = joinPrev ? cur.points[cur.points.Count - 1] : Vector3.zero;
                    if (open) result.Add(cur);
                    cur = new Segment { points = new List<Vector3>(), round = p.round, who = p.who, fake = p.fake != 0, loud = p.loud != 0 };
                    if (joinPrev) cur.points.Add(last);
                    open = true;
                }
                cur.points.Add(new Vector3(p.x, y, p.z));
            }
            if (open) result.Add(cur);
            return result;
        }

        LineRenderer Get(int index)
        {
            while (pool.Count <= index)
            {
                GameObject go = new GameObject("İz " + pool.Count);
                go.transform.SetParent(transform, false);
                LineRenderer l = go.AddComponent<LineRenderer>();
                l.sharedMaterial = material;
                l.useWorldSpace = true;
                l.numCapVertices = 4;
                l.numCornerVertices = 3;
                l.alignment = LineAlignment.TransformZ;
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // yere yatık şerit
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.receiveShadows = false;
                l.textureMode = LineTextureMode.Stretch;
                pool.Add(l);
            }
            pool[index].gameObject.SetActive(true);
            return pool[index];
        }

        void Show(int count)
        {
            for (int i = count; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }
    }
}
