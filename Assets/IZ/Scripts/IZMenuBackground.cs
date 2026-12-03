// ============================================================================
// İZ · IZMenuBackground.cs
// Mekanik: Menü arka planı: kamera odanın üstünde salınır, zemine iz kayıtları çizilir, bazı
//          izlerde kırmızı halka (Gözetmen okumuş) belirir.
// Neden:   Oyunun ana fikrini menüde hiç yazı okumadan göstermek için.
// ============================================================================

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Giriş ekranının arka planı: kamera odanın üstünde yavaşça salınır, zemine "iz kayıtları"
    /// çizilir. Bazı izlerin üstünde kırmızı halka belirir: Gözetmen o yolu okumuş demektir.
    /// Oyunun ana fikrini menüde, hiç yazı okumadan gösterir.
    /// </summary>
    public class IZMenuBackground : MonoBehaviour
    {
        [Header("Sahne (kurucu bağlar)")]
        public Transform roomRoot;
        public Camera cam;
        public Material lineMaterial;

        [Header("Modeller (kurucu bağlar; boşsa sadece çizgi)")]
        [Tooltip("İzi çizerken yürüyen Denek.")]
        public GameObject runnerPrefab;
        public RuntimeAnimatorController runnerController;
        [Tooltip("\"Okundu\" halkasında beliren tuzak.")]
        public GameObject trapPrefab;
        public Color color07 = new Color(0.24f, 0.83f, 0.75f);
        public Color color13 = new Color(1f, 0.55f, 0.22f);

        [Header("Kamera")]
        public float swayDegrees = 22f;
        public float swaySpeed = 0.07f;
        [Tooltip("Odayı ekranın sağına kaydırır, sol taraf menüye kalır.")]
        public float screenShift = 0.2f;

        [Header("İzler")]
        public int keepTrails = 4;
        public float drawSeconds = 5.5f;
        public float pauseSeconds = 1.1f;
        [Range(0f, 1f)] public float readChance = 0.55f;
        public float trailWidth = 0.05f;

        Bounds bounds;
        float floorY;
        float baseYaw = 0f;

        class Trail
        {
            public GameObject root;
            public LineRenderer line;
            public LineRenderer ring;
            public GameObject trap;
            public float ringBorn = -1f;
        }

        GameObject runner;
        IZRunnerLook runnerLook;
        bool team07 = true;

        readonly List<Trail> trails = new List<Trail>();

        bool running;
        bool paused;
        float beganAt;
        Vector3 startPos;
        Quaternion startRot;
        Coroutine loop;

        void Start()
        {
            ComputeRoom();
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                startPos = cam.transform.position;
                startRot = cam.transform.rotation;
            }
        }

        /// <summary>Menü açılınca çağrılır: kamera salınmaya, izler çizilmeye başlar.</summary>
        public void Begin()
        {
            paused = false;
            if (running) return;
            running = true;
            beganAt = Time.unscaledTime;
            if (cam != null)
            {
                startPos = cam.transform.position;
                startRot = cam.transform.rotation;
            }
            if (loop == null) loop = StartCoroutine(TrailLoop());
        }

        /// <summary>Intro tekrar oynarken izlerin sesi ve çizimi durur.</summary>
        public void Pause(bool value)
        {
            paused = value;
        }

        void ComputeRoom()
        {
            bounds = new Bounds(Vector3.zero, new Vector3(10f, 3f, 10f));
            floorY = 0f;
            // önce oda bilgisi (IZRoom); yoksa görünen oda modelinden ölç
            IZRoom info = IZRoom.Find();
            if (info != null && info.bounds.size.sqrMagnitude > 0.01f)
            {
                bounds = info.bounds;
                floorY = info.floorY;
                return;
            }
            if (roomRoot == null) return;
            List<Renderer> renderers = new List<Renderer>();
            foreach (Renderer r in roomRoot.GetComponentsInChildren<Renderer>(false))
                if (r.enabled) renderers.Add(r);
            if (renderers.Count == 0) return;
            bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            floorY = bounds.min.y;
            foreach (Renderer r in renderers)
                if (r.name.ToLowerInvariant().Contains("floor") || r.name == "Zemin") { floorY = r.bounds.max.y; break; }
        }

        void LateUpdate()
        {
            if (cam == null || !running) return;
            float yaw = baseYaw + Mathf.Sin(Time.unscaledTime * swaySpeed * Mathf.PI * 2f) * swayDegrees;
            Vector3 center = new Vector3(bounds.center.x, floorY, bounds.center.z);
            Vector3 offset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, bounds.size.z * 0.82f, -bounds.size.z * 0.34f);
            offset.y += Mathf.Sin(Time.unscaledTime * 0.21f) * 0.12f;
            cam.transform.position = center + offset;
            cam.transform.LookAt(center + Vector3.up * 0.4f);
            // Odayı ekranda sağa kaydır: bakış noktasını kameranın soluna al.
            Vector3 shiftedTarget = center + Vector3.up * 0.4f - cam.transform.right * bounds.size.x * screenShift;
            cam.transform.LookAt(shiftedTarget);
            // ilk 2.5 saniyede kurucunun koyduğu açıdan menü açısına yumuşak geçiş
            float k = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - beganAt) / 2.5f);
            if (k < 1f)
            {
                cam.transform.position = Vector3.Lerp(startPos, cam.transform.position, k);
                cam.transform.rotation = Quaternion.Slerp(startRot, cam.transform.rotation, k);
            }
        }

        IEnumerator TrailLoop()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            while (true)
            {
                while (paused) yield return null;
                Trail trail = CreateTrail();
                trails.Insert(0, trail);
                while (trails.Count > keepTrails)
                {
                    Trail old = trails[trails.Count - 1];
                    trails.RemoveAt(trails.Count - 1);
                    if (old.root != null) Destroy(old.root);
                }
                RefreshAges();

                List<Vector3> points = BuildPath();
                trail.line.positionCount = 0;
                ShowRunner(points);
                float t = 0f;
                while (t < drawSeconds)
                {
                    t += Time.unscaledDeltaTime;
                    float f = Mathf.Clamp01(t / drawSeconds) * (points.Count - 1);
                    int i0 = Mathf.Min(Mathf.FloorToInt(f), points.Count - 2);
                    Vector3 head = Vector3.Lerp(points[i0], points[i0 + 1], f - i0);
                    trail.line.positionCount = i0 + 2;
                    for (int i = 0; i <= i0; i++) trail.line.SetPosition(i, points[i]);
                    trail.line.SetPosition(i0 + 1, head);
                    MoveRunner(head, points[i0 + 1] - points[i0]);
                    yield return null;
                }
                if (runner != null) runner.SetActive(false);

                if (Random.value < readChance)
                {
                    int index = Mathf.RoundToInt(points.Count * Random.Range(0.35f, 0.8f));
                    Vector3 spot = points[Mathf.Clamp(index, 0, points.Count - 1)];
                    trail.ring = CreateRing(trail.root.transform, spot);
                    trail.ringBorn = Time.unscaledTime;
                    if (trapPrefab != null)
                    {
                        trail.trap = Instantiate(trapPrefab, new Vector3(spot.x, floorY + 0.005f, spot.z), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), trail.root.transform);
                        trail.trap.transform.localScale = Vector3.zero;
                    }
                    if (IZSfx.Instance != null && !paused) IZSfx.Instance.Hover();
                }

                yield return new WaitForSecondsRealtime(pauseSeconds);
            }
        }

        void Update()
        {
            // Kırmızı "okundu" halkalarının nabız efekti
            for (int i = 0; i < trails.Count; i++)
            {
                Trail trail = trails[i];
                if (trail.ring == null) continue;
                float age = Time.unscaledTime - trail.ringBorn;
                float pulse = 0.5f + 0.5f * Mathf.Sin(age * 6f);
                float fadeIn = Mathf.Clamp01(age * 3f);
                float ageAlpha = AgeAlpha(i);
                Color c = IZPalette.Red;
                c.a = (0.45f + 0.55f * pulse) * fadeIn * ageAlpha;
                trail.ring.startColor = c;
                trail.ring.endColor = c;
                float scale = 1f + (1f - fadeIn) * 0.8f;
                trail.ring.transform.localScale = new Vector3(scale, 1f, scale);
                if (trail.trap != null)
                {
                    trail.trap.SetActive(i < 2);
                    float pop = Mathf.Clamp01(age * 4f);
                    pop = pop < 1f ? Mathf.Sin(pop * Mathf.PI * 0.5f) * 1.15f : 1f;
                    trail.trap.transform.localScale = Vector3.one * pop * 0.85f;
                }
            }
            if (runner != null && paused && runner.activeSelf) runner.SetActive(false);
        }

        void ShowRunner(List<Vector3> points)
        {
            if (runnerPrefab == null || paused || points.Count < 2) return;
            if (runner == null)
            {
                runner = Instantiate(runnerPrefab, transform);
                runner.name = "Arka Plan Deneği";
                runnerLook = runner.GetComponent<IZRunnerLook>();
                if (runnerLook == null) runnerLook = runner.AddComponent<IZRunnerLook>();
                runnerLook.SetController(runnerController);
            }
            Vector3 dir = points[1] - points[0];
            dir.y = 0f;
            runner.transform.SetPositionAndRotation(new Vector3(points[0].x, floorY, points[0].z),
                dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity);
            runner.SetActive(true);
            runnerLook.SetTeamColor(team07 ? color07 : color13);
            team07 = !team07;
        }

        void MoveRunner(Vector3 head, Vector3 dir)
        {
            if (runner == null || !runner.activeSelf) return;
            runner.transform.position = new Vector3(head.x, floorY, head.z);
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                runner.transform.rotation = Quaternion.Slerp(runner.transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
        }

        float AgeAlpha(int index)
        {
            switch (index)
            {
                case 0: return 0.95f;
                case 1: return 0.45f;
                case 2: return 0.22f;
                default: return 0.1f;
            }
        }

        void RefreshAges()
        {
            for (int i = 0; i < trails.Count; i++)
            {
                Color c = IZPalette.Teal;
                c.a = AgeAlpha(i);
                Color start = c;
                start.a *= 0.35f;
                trails[i].line.startColor = start;
                trails[i].line.endColor = c;
            }
        }

        Trail CreateTrail()
        {
            GameObject root = new GameObject("İz Kaydı");
            root.transform.SetParent(transform, false);
            LineRenderer line = root.AddComponent<LineRenderer>();
            SetupLine(line, trailWidth);
            line.loop = false;
            return new Trail { root = root, line = line };
        }

        LineRenderer CreateRing(Transform parent, Vector3 position)
        {
            GameObject ringObject = new GameObject("Okundu");
            ringObject.transform.SetParent(parent, false);
            ringObject.transform.position = position + Vector3.up * 0.01f;
            LineRenderer ring = ringObject.AddComponent<LineRenderer>();
            SetupLine(ring, trailWidth * 0.8f);
            ring.useWorldSpace = false;
            ring.loop = true;
            const int segments = 28;
            const float radius = 0.38f;
            ring.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return ring;
        }

        void SetupLine(LineRenderer line, float width)
        {
            line.sharedMaterial = lineMaterial;
            line.widthMultiplier = width;
            line.numCapVertices = 4;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
        }

        List<Vector3> BuildPath()
        {
            const float margin = 0.9f;
            float minX = bounds.min.x + margin, maxX = bounds.max.x - margin;
            float minZ = bounds.min.z + margin, maxZ = bounds.max.z - margin;
            float y = floorY + 0.04f;

            List<Vector3> keys = new List<Vector3>
            {
                new Vector3(bounds.center.x + Random.Range(-0.15f, 0.15f) * bounds.size.x, y, minZ)
            };
            int middle = Random.Range(2, 4);
            for (int i = 0; i < middle; i++)
            {
                float z = Mathf.Lerp(minZ, maxZ, (i + 1f) / (middle + 1f)) + Random.Range(-0.4f, 0.4f);
                keys.Add(new Vector3(Random.Range(minX, maxX), y, z));
            }
            keys.Add(new Vector3(bounds.center.x + Random.Range(-0.1f, 0.1f) * bounds.size.x, y, maxZ));

            // Catmull-Rom ile yumuşat, biraz "insan" titremesi ekle
            List<Vector3> points = new List<Vector3>();
            for (int i = 0; i < keys.Count - 1; i++)
            {
                Vector3 p0 = keys[Mathf.Max(i - 1, 0)];
                Vector3 p1 = keys[i];
                Vector3 p2 = keys[i + 1];
                Vector3 p3 = keys[Mathf.Min(i + 2, keys.Count - 1)];
                const int steps = 18;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    Vector3 p = CatmullRom(p0, p1, p2, p3, t);
                    p += new Vector3(Random.Range(-0.025f, 0.025f), 0f, Random.Range(-0.025f, 0.025f));
                    p.y = y;
                    points.Add(p);
                }
            }
            points.Add(keys[keys.Count - 1]);
            return points;
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
