// ============================================================================
// İZ · IZTrapField.cs
// Mekanik: Odadaki kart istasyonları (A, B, C), çıkış ve tuzaklar: Gözetmen hepsini görür, Denek
//          sadece bastıklarını; Gözetmen sol tıkla tuzak kurar, sağ tıkla kaldırır.
// Neden:   Bilgi asimetrisi: biri her şeyi görür, diğeri körlemesine ama kendi izlerini bilerek
//          oynar.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace IZ
{
    /// <summary>
    /// Odadaki görseller ve tuzak kurma:
    /// • kart istasyonları (A, B, C), çıkış kapısı, başlangıç
    /// • tuzakların görüntüsü: Gözetmen hepsini görür; Denek sadece bastıklarını görür; sonuçta herkes hepsini görür
    /// • Gözetmen hazırlıkta: sol tık tuzak kur, sağ tık kaldır (önizleme halkası yeşil = olur, kırmızı = olmaz)
    /// Noktaların yeri IZRoom'dan gelir (editörde taşınabilir).
    /// </summary>
    public class IZTrapField : MonoBehaviour
    {
        public static IZTrapType Selected = IZTrapType.Spike;
        /// <summary>Önizleme neden olmuyor (HUD'da gösterilir).</summary>
        public static string PreviewReason { get; private set; } = "";

        [Header("Kurucu bağlar")]
        public Material baseMaterial;
        public Font labelFont;
        public IZGameCamera gameCamera;

        [Header("Modeller (boşsa basit şekiller kullanılır)")]
        public GameObject cardStationPrefab;
        public GameObject exitPrefab;
        public GameObject startPadPrefab;
        public GameObject spikePrefab;
        public GameObject alarmPrefab;
        public GameObject slowPrefab;
        public GameObject blindPrefab;

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f);
        static readonly Color Red = new Color(1f, 0.30f, 0.26f);
        static readonly Color Dark = new Color(0.05f, 0.08f, 0.10f);
        static readonly Color Blue = new Color(0.36f, 0.62f, 1f);
        static readonly Color Purple = new Color(0.72f, 0.45f, 1f);

        public static Color TrapColor(IZTrapType t) => t == IZTrapType.Spike ? Red : t == IZTrapType.Alarm ? Amber : t == IZTrapType.Slow ? Blue : Purple;

        GameObject PrefabFor(IZTrapType t) => t == IZTrapType.Spike ? spikePrefab : t == IZTrapType.Alarm ? alarmPrefab : t == IZTrapType.Slow ? slowPrefab : blindPrefab;

        class CardView
        {
            public Transform card;
            public Renderer cardRenderer;
            public Renderer padRenderer;
            public Vector3 basePos;   // dünya konumu
            public bool model;
        }

        class TrapView
        {
            public GameObject root;
            public Renderer[] renderers;
            public Transform spikes;
            public Vector3 spikesRest;      // dikenlerin kök uzayındaki yeri
            public Renderer[] glow;         // modelde sadece ışık parçaları boyanır
            public bool model;
            public byte type;
        }

        readonly List<CardView> cards = new List<CardView>();
        readonly List<TrapView> traps = new List<TrapView>();
        Renderer exitGlow;
        Transform[] doorPanels;
        Vector3[] doorBase;
        Vector3[] doorDir;
        float[] doorSlide;
        float doorOpen;
        GameObject preview;
        Renderer previewRenderer;
        IZRoom room;

        void Start()
        {
            room = IZRoom.Find();
            if (gameCamera == null) gameCamera = FindAnyObjectByType<IZGameCamera>();
            if (GetComponent<IZTraceView>() == null) gameObject.AddComponent<IZTraceView>();
            if (GetComponent<IZCutscene>() == null) gameObject.AddComponent<IZCutscene>();
            if (room == null) return;
            BuildStations();
            BuildExit();
            BuildStart();
            preview = Disc("Önizleme", transform, Vector3.zero, 0.6f, Teal, 2f);
            previewRenderer = preview.GetComponent<Renderer>();
            preview.SetActive(false);
        }

        // ───────────────────────── KURULUM ─────────────────────────
        void BuildStations()
        {
            if (room.cardStations == null) return;
            for (int i = 0; i < room.cardStations.Length; i++)
            {
                Transform point = room.cardStations[i];
                if (point == null) { cards.Add(null); continue; }
                if (cardStationPrefab != null)
                {
                    GameObject inst = Instantiate(cardStationPrefab, point.position, point.rotation, transform);
                    inst.name = "Kart İstasyonu " + (char)('A' + i);
                    Transform cardT = Find(inst.transform, "Kart");
                    Transform ring = Find(inst.transform, "Halka");
                    Label(inst.transform, ((char)('A' + i)).ToString(), new Vector3(0, 1.55f, 0), Amber, 0.5f);
                    if (cardT != null)
                    {
                        cards.Add(new CardView
                        {
                            card = cardT,
                            cardRenderer = cardT.GetComponent<Renderer>(),
                            padRenderer = ring != null ? ring.GetComponent<Renderer>() : null,
                            basePos = cardT.position,
                            model = true
                        });
                        continue;
                    }
                    Destroy(inst);
                }
                GameObject root = new GameObject("Kart İstasyonu " + (char)('A' + i));
                root.transform.SetParent(transform, false);
                root.transform.position = point.position;
                GameObject pad = Box("Kaide", root.transform, new Vector3(0, 0.2f, 0), new Vector3(0.5f, 0.4f, 0.5f), Dark, 0f);
                GameObject card = Box("Kart", root.transform, new Vector3(0, 0.75f, 0), new Vector3(0.34f, 0.04f, 0.24f), Amber, 2.5f);
                Label(root.transform, ((char)('A' + i)).ToString(), new Vector3(0, 1.3f, 0), Amber, 0.5f);
                cards.Add(new CardView
                {
                    card = card.transform,
                    cardRenderer = card.GetComponent<Renderer>(),
                    padRenderer = pad.GetComponent<Renderer>(),
                    basePos = card.transform.position
                });
            }
        }

        void BuildExit()
        {
            if (room.exitPoint == null) return;
            if (exitPrefab != null)
            {
                GameObject inst = Instantiate(exitPrefab, room.exitPoint.position, room.exitPoint.rotation, transform);
                inst.name = "Çıkış";
                Transform glow = Find(inst.transform, "Isik");
                exitGlow = glow != null ? glow.GetComponent<Renderer>() : null;
                SetupDoor(inst.transform, Find(inst.transform, "KapiSol"), Find(inst.transform, "KapiSag"));
                Label(inst.transform, "ÇIKIŞ", new Vector3(0, 3.9f, 0), Teal, 0.6f);
                return;
            }
            GameObject root = new GameObject("Çıkış");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(room.exitPoint.position, room.exitPoint.rotation);
            Box("Sol", root.transform, new Vector3(-0.95f, 1.1f, 0), new Vector3(0.15f, 2.2f, 0.15f), Dark, 0f);
            Box("Sağ", root.transform, new Vector3(0.95f, 1.1f, 0), new Vector3(0.15f, 2.2f, 0.15f), Dark, 0f);
            Box("Üst", root.transform, new Vector3(0, 2.25f, 0), new Vector3(2.05f, 0.15f, 0.15f), Dark, 0f);
            exitGlow = Box("Işık", root.transform, new Vector3(0, 1.1f, 0), new Vector3(1.7f, 2.1f, 0.04f), Red, 1.5f).GetComponent<Renderer>();
            Label(root.transform, "ÇIKIŞ", new Vector3(0, 2.7f, 0), Teal, 0.5f);
        }

        void SetupDoor(Transform root, params Transform[] panels)
        {
            List<Transform> list = new List<Transform>();
            foreach (Transform t in panels) if (t != null) list.Add(t);
            doorPanels = list.ToArray();
            doorBase = new Vector3[doorPanels.Length];
            doorDir = new Vector3[doorPanels.Length];
            doorSlide = new float[doorPanels.Length];
            for (int i = 0; i < doorPanels.Length; i++)
            {
                Renderer r = doorPanels[i].GetComponent<Renderer>();
                Vector3 center = r != null ? r.bounds.center : doorPanels[i].position;
                Vector3 dir = center - root.position;
                dir.y = 0f;
                doorBase[i] = doorPanels[i].position;
                doorDir[i] = dir.sqrMagnitude > 0.0001f ? dir.normalized : root.right;
                float width = r != null ? Vector3.Scale(r.bounds.size, new Vector3(Mathf.Abs(doorDir[i].x), 0f, Mathf.Abs(doorDir[i].z))).magnitude : 0.8f;
                doorSlide[i] = width * 0.92f;
            }
        }

        void BuildStart()
        {
            if (room.spawnPoint == null) return;
            if (startPadPrefab != null)
            {
                GameObject pad = Instantiate(startPadPrefab, room.spawnPoint.position + Vector3.up * 0.005f, room.spawnPoint.rotation, transform);
                pad.name = "Başlangıç";
                return;
            }
            Disc("Başlangıç", transform, room.spawnPoint.position + Vector3.up * 0.01f, 0.7f, new Color(Teal.r * 0.4f, Teal.g * 0.4f, Teal.b * 0.4f), 0.6f);
        }

        // ───────────────────────── HER KARE ─────────────────────────
        void Update()
        {
            IZRound round = IZRound.Instance;
            if (round == null || !round.IsSpawned || room == null) return;
            IZPhase phase = round.CurrentPhase;

            // kartlar
            for (int i = 0; i < cards.Count; i++)
            {
                CardView view = cards[i];
                if (view == null) continue;
                bool taken = (round.CardsMask.Value & (1 << i)) != 0;
                view.card.gameObject.SetActive(!taken);
                view.card.position = view.basePos + Vector3.up * Mathf.Sin(Time.time * 2.4f + i) * 0.06f;
                view.card.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
                if (view.model) SetColor(view.padRenderer, taken ? Teal : Amber, taken ? 3f : 1.2f + Mathf.Sin(Time.time * 3f + i) * 0.4f);
                else SetColor(view.padRenderer, taken ? Teal : Dark, taken ? 1.5f : 0f);
            }

            // çıkış: kilitliyken kırmızı, 2 kart alınınca turkuaz
            if (exitGlow != null)
            {
                bool open = phase == IZPhase.Final ? round.Winner >= 0 : round.ExitOpen;
                float pulse = open ? 2.5f + Mathf.Sin(Time.time * 6f) * 1f : 1.2f;
                SetColor(exitGlow, open ? Teal : Red, pulse);
            }
            if (doorPanels != null)
            {
                bool openDoor = phase == IZPhase.Final ? round.Winner >= 0 : round.ExitOpen;
                doorOpen = Mathf.MoveTowards(doorOpen, openDoor ? 1f : 0f, Time.deltaTime * 1.1f);
                float k = Mathf.SmoothStep(0f, 1f, doorOpen);
                for (int i = 0; i < doorPanels.Length; i++)
                    doorPanels[i].position = doorBase[i] + doorDir[i] * doorSlide[i] * k;
            }

            SyncTraps(round, phase);
            HandlePlacement(round, phase);
        }

        void SyncTraps(IZRound round, IZPhase phase)
        {
            int count = round.Traps.Count;
            while (traps.Count < count) traps.Add(null);
            for (int i = 0; i < traps.Count; i++)
            {
                if (i >= count)
                {
                    if (traps[i] != null) traps[i].root.SetActive(false);
                    continue;
                }
                IZTrap data = round.Traps[i];
                TrapView view = traps[i];
                if (view == null || view.type != data.type)
                {
                    if (view != null) Destroy(view.root);
                    view = BuildTrap(data.Type);
                    traps[i] = view;
                }
                view.root.SetActive(true);
                view.root.transform.position = new Vector3(data.position.x, room.floorY + 0.01f, data.position.z);

                bool visible = round.LocalIsWatcher || data.Spent || phase == IZPhase.Result || phase == IZPhase.Final;
                foreach (Renderer r in view.renderers) r.enabled = visible;
                if (!visible) continue;

                Color baseColor = TrapColor(data.Type);
                float glow = data.Spent ? 0.4f : (phase == IZPhase.Run && round.LocalIsWatcher ? 1.6f + Mathf.Sin(Time.time * 5f + i) * 0.8f : 1.4f);
                Color c = data.Spent ? baseColor * 0.45f : baseColor;
                bool raised = data.Spent || phase == IZPhase.Result || phase == IZPhase.Final;
                if (view.model)
                {
                    foreach (Renderer r in view.glow) SetColor(r, c, glow * 1.6f);
                    if (view.spikes != null)
                    {
                        float sink = raised ? 0f : 0.2f * view.root.transform.lossyScale.y;
                        view.spikes.position = view.root.transform.TransformPoint(view.spikesRest) + Vector3.down * sink;
                    }
                    continue;
                }
                foreach (Renderer r in view.renderers) SetColor(r, c, glow);
                if (view.spikes != null)
                    view.spikes.localScale = new Vector3(1f, raised ? 1f : 0.35f, 1f);
            }
        }

        TrapView BuildTrap(IZTrapType type)
        {
            GameObject prefab = PrefabFor(type);
            if (prefab != null)
            {
                GameObject inst = Instantiate(prefab, transform);
                inst.name = "Tuzak " + IZRound.TrapName(type);
                Transform spikesT = Find(inst.transform, "Dikenler");
                List<Renderer> glow = new List<Renderer>();
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Isik") glow.Add(r);
                return new TrapView
                {
                    root = inst,
                    renderers = inst.GetComponentsInChildren<Renderer>(true),
                    glow = glow.ToArray(),
                    spikes = spikesT,
                    spikesRest = spikesT != null ? inst.transform.InverseTransformPoint(spikesT.position) : Vector3.zero,
                    model = true,
                    type = (byte)type
                };
            }
            GameObject root = new GameObject("Tuzak " + IZRound.TrapName(type));
            root.transform.SetParent(transform, false);
            Transform spikes = null;
            if (type == IZTrapType.Spike)
            {
                Disc("Taban", root.transform, root.transform.position, IZRound.Radius(type), Red, 1f);
                GameObject group = new GameObject("Dikenler");
                group.transform.SetParent(root.transform, false);
                spikes = group.transform;
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Destroy(spike.GetComponent<Collider>());
                        spike.transform.SetParent(group.transform, false);
                        spike.transform.localPosition = new Vector3(x * 0.22f, 0.18f, z * 0.22f);
                        spike.transform.localScale = new Vector3(0.07f, 0.18f, 0.07f);
                        Paint(spike.GetComponent<Renderer>(), Red, 1f);
                    }
            }
            else
            {
                Disc("Plaka", root.transform, root.transform.position, IZRound.Radius(type), TrapColor(type), 1f);
                GameObject ring = Disc("Halka", root.transform, root.transform.position + Vector3.up * 0.01f, IZRound.Radius(type) * 0.55f, Dark, 0f);
                ring.transform.localPosition = new Vector3(0, 0.012f, 0);
            }
            return new TrapView { root = root, renderers = root.GetComponentsInChildren<Renderer>(true), spikes = spikes, type = (byte)type };
        }

        // ───────────────────────── TUZAK KURMA (GÖZETMEN) ─────────────────────────
        int moveSelected = -1;

        /// <summary>Kaçış sırasında Gözetmen bir tuzağı taşır: önce tuzağa, sonra yeni yerine tıklar (denemede bir kez).</summary>
        void HandleMove(IZRound round)
        {
            Mouse mouse = Mouse.current;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool active = round.LocalIsWatcher && !IZSpectate.Local && round.MovesLeft.Value > 0 && !IZGameHud.Paused && gameCamera != null;
            if (!active || mouse == null || overUi || !gameCamera.ScreenToFloor(mouse.position.ReadValue(), room.floorY, out Vector3 point))
            {
                if (preview != null) preview.SetActive(false);
                PreviewReason = "";
                if (!active) moveSelected = -1;
                return;
            }
            if (moveSelected >= round.Traps.Count || (moveSelected >= 0 && round.Traps[moveSelected].Spent)) moveSelected = -1;

            if (moveSelected < 0)
            {
                int hover = NearestTrap(round, point, 0.75f);
                if (hover >= 0 && round.Traps[hover].Spent) hover = -1;
                PreviewReason = hover >= 0 ? "Tıkla: bu tuzağı taşı" : "Taşımak için bir tuzağa tıkla";
                if (hover >= 0)
                {
                    preview.SetActive(true);
                    Vector3 tp = round.Traps[hover].position;
                    preview.transform.position = new Vector3(tp.x, room.floorY + 0.02f, tp.z);
                    float r0 = IZRound.Radius(round.Traps[hover].Type) * 2.3f;
                    preview.transform.localScale = new Vector3(r0, 0.01f, r0);
                    SetColor(previewRenderer, Amber, 1.4f + Mathf.Sin(Time.time * 8f) * 0.4f);
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        moveSelected = hover;
                        if (IZSfx.Instance != null) IZSfx.Instance.Click();
                    }
                }
                else preview.SetActive(false);
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                moveSelected = -1;
                preview.SetActive(false);
                return;
            }
            bool ok = round.CanMove(moveSelected, point, out string reason);
            PreviewReason = ok ? "Tıkla: buraya taşı   ·   Sağ tık: vazgeç" : reason;
            preview.SetActive(true);
            preview.transform.position = new Vector3(point.x, room.floorY + 0.02f, point.z);
            float r = IZRound.Radius(round.Traps[moveSelected].Type) * 2f;
            preview.transform.localScale = new Vector3(r, 0.01f, r);
            SetColor(previewRenderer, ok ? Teal : Red, 1.2f + Mathf.Sin(Time.time * 8f) * 0.4f);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (ok)
                {
                    round.MoveTrap(moveSelected, point);
                    moveSelected = -1;
                    preview.SetActive(false);
                    if (IZSfx.Instance != null) IZSfx.Instance.Click();
                }
                else if (IZSfx.Instance != null) IZSfx.Instance.Type();
            }
        }

        void HandlePlacement(IZRound round, IZPhase phase)
        {
            if (IZCutscene.Playing)
            {
                if (preview != null) preview.SetActive(false);
                PreviewReason = "";
                return;
            }
            if (phase == IZPhase.Run)
            {
                HandleMove(round);
                return;
            }
            moveSelected = -1;
            bool active = phase == IZPhase.Prep && round.LocalIsWatcher && !IZSpectate.Local && !IZGameHud.Paused && gameCamera != null;
            Mouse mouse = Mouse.current;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!active || mouse == null || overUi || !gameCamera.ScreenToFloor(mouse.position.ReadValue(), room.floorY, out Vector3 point))
            {
                if (preview != null) preview.SetActive(false);
                PreviewReason = "";
                return;
            }

            // sağ tık: en yakın tuzağı kaldır
            int hover = NearestTrap(round, point, 0.75f);
            if (mouse.rightButton.wasPressedThisFrame && hover >= 0)
            {
                round.RemoveTrap(hover);
                if (IZSfx.Instance != null) IZSfx.Instance.Click();
                return;
            }

            bool ok = round.CanPlace(point, Selected, out string reason);
            PreviewReason = hover >= 0 ? "Sağ tık: bu tuzağı kaldır" : reason;
            preview.SetActive(true);
            preview.transform.position = new Vector3(point.x, room.floorY + 0.02f, point.z);
            float r = IZRound.Radius(Selected) * 2f;
            preview.transform.localScale = new Vector3(r, 0.01f, r);
            SetColor(previewRenderer, ok ? Teal : Red, 1.2f + Mathf.Sin(Time.time * 8f) * 0.4f);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (ok)
                {
                    round.PlaceTrap(point, Selected);
                    if (IZSfx.Instance != null) IZSfx.Instance.Click();
                }
                else if (IZSfx.Instance != null) IZSfx.Instance.Type();
            }
        }

        static int NearestTrap(IZRound round, Vector3 p, float maxDistance)
        {
            int best = -1;
            float bestD = maxDistance;
            for (int i = 0; i < round.Traps.Count; i++)
            {
                float d = IZRound.Flat(p, round.Traps[i].position);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        // ───────────────────────── YARDIMCILAR ─────────────────────────
        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform r = Find(c, name);
                if (r != null) return r;
            }
            return null;
        }

        GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color color, float glow)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            Paint(go.GetComponent<Renderer>(), color, glow);
            return go;
        }

        GameObject Disc(string name, Transform parent, Vector3 worldPos, float radius, Color color, float glow)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            Paint(go.GetComponent<Renderer>(), color, glow);
            return go;
        }

        void Label(Transform parent, string text, Vector3 localPos, Color color, float size)
        {
            GameObject go = new GameObject("Etiket " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
            TextMesh mesh = go.AddComponent<TextMesh>();
            Font font = labelFont != null ? labelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 64;
            mesh.characterSize = size * 0.1f;
            mesh.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        void Paint(Renderer renderer, Color color, float glow)
        {
            if (renderer == null) return;
            if (baseMaterial != null) renderer.material = new Material(baseMaterial);
            SetColor(renderer, color, glow);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void SetColor(Renderer renderer, Color color, float glow)
        {
            if (renderer == null) return;
            Material m = renderer.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else m.color = color;
            if (m.HasProperty("_EmissionColor"))
            {
                if (glow > 0f) m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * glow);
            }
        }
    }
}
