// ============================================================================
// İZ · IZPing.cs
// Mekanik: 2v2 gözcü işareti: gözcü (kaçanın takım arkadaşı) yere tıklayınca sadece kaçan ve
//          gözcünün gördüğü ışık sütunu belirir.
// Neden:   2v2'de gözcünün de tuzakları görmeden iletişimle katkı vermesi için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace IZ
{
    /// <summary>
    /// 2v2 gözcü işareti. Gözcü (kaçanın takım arkadaşı) yere sol tıklayınca orada ışık sütunu belirir;
    /// sadece kaçan ve gözcü görür. Gözcü tuzakları göremez: "buradan git", "orası şüpheli" demek için.
    /// IZRound kendiliğinden ekler.
    /// </summary>
    public class IZPing : MonoBehaviour
    {
        public float lifetime = 4f;
        public int maxPings = 3;
        public float cooldown = 0.5f;
        public Color color = new Color(0.72f, 0.45f, 1f);

        static IZPing instance;
        readonly List<(GameObject go, float born, Renderer[] rends)> pings = new List<(GameObject, float, Renderer[])>();
        Material material;
        float nextAllowed;

        void Awake()
        {
            instance = this;
            material = new Material(Shader.Find("Sprites/Default")) { name = "İşaret" };
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (var p in pings) if (p.go != null) Destroy(p.go);
            if (material != null) Destroy(material);
        }

        public static void Show(Vector3 position)
        {
            if (instance != null) instance.Spawn(position);
        }

        void Spawn(Vector3 pos)
        {
            while (pings.Count >= maxPings) { if (pings[0].go != null) Destroy(pings[0].go); pings.RemoveAt(0); }
            GameObject root = new GameObject("Gözcü İşareti");
            root.transform.position = pos;
            GameObject beam = Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 1.6f, 0), new Vector3(0.12f, 1.6f, 0.12f));
            GameObject ring = Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.02f, 0), new Vector3(0.9f, 0.01f, 0.9f));
            GameObject top = Prim(PrimitiveType.Sphere, root.transform, new Vector3(0, 3.25f, 0), Vector3.one * 0.28f);
            pings.Add((root, Time.time, new[] { beam.GetComponent<Renderer>(), ring.GetComponent<Renderer>(), top.GetComponent<Renderer>() }));
            if (IZSfx.Instance != null) IZSfx.Instance.Click();
        }

        GameObject Prim(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            g.transform.localScale = scale;
            Renderer r = g.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        void Update()
        {
            // solma
            for (int i = pings.Count - 1; i >= 0; i--)
            {
                var p = pings[i];
                float age = Time.time - p.born;
                if (p.go == null || age > lifetime) { if (p.go != null) Destroy(p.go); pings.RemoveAt(i); continue; }
                float a = Mathf.Clamp01(1f - Mathf.Max(0f, age - lifetime * 0.6f) / (lifetime * 0.4f));
                float pulse = 1f + 0.12f * Mathf.Sin(age * 8f);
                p.go.transform.localScale = new Vector3(pulse, 1f, pulse);
                for (int k = 0; k < p.rends.Length; k++)
                {
                    Color c = color;
                    c.a = a * (k == 0 ? 0.55f : 0.95f);
                    p.rends[k].material.color = c;
                }
            }

            // gözcü girişi
            IZRound round = IZRound.Instance;
            if (round == null || !round.IsSpawned || !round.LocalIsSpotter || IZGameHud.Paused || IZCutscene.Playing) return;
            IZPhase phase = round.CurrentPhase;
            if (phase != IZPhase.Prep && phase != IZPhase.Run) return;
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || Time.time < nextAllowed) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            float floor = round.Room != null ? round.Room.floorY : 0f;
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            Plane plane = new Plane(Vector3.up, new Vector3(0, floor, 0));
            if (!plane.Raycast(ray, out float d)) return;
            Vector3 hit = ray.GetPoint(d);
            if (round.Room != null && !round.Room.bounds.Contains(new Vector3(hit.x, round.Room.bounds.center.y, hit.z))) return;
            nextAllowed = Time.time + cooldown;
            round.Ping(hit);
        }
    }
}
