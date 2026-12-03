// ============================================================================
// İZ · IZSabotage.cs
// Mekanik: Sabotaj modu: sabotajcı Gözetmen'in ekranına sahte 'eski iz' çizer ya da kaçana sahte
//          nabız yollar.
// Neden:   Okuma oyununa blöf katmanı eklemek: gördüğün iz gerçekten onun mu?
// ============================================================================

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Sabotaj modunda sabotajcının girişi ve göstergesi.
    ///  • Hazırlıkta yere SOL TIK: gözetmenin ekranına sahte bir "eski iz" çizer (tıklanan yerden en yakın karta).
    ///  • Kaçışta SOL TIK: kaçana bir kez sahte nabız yollar (yakında tuzak varmış gibi atar).
    /// Sabotajcı tuzakları görmez; puanı, o denemede kaçan ile gözetmenin düşük puanı kadardır.
    /// Kendi kendine kurulur.
    /// </summary>
    public class IZSabotage : MonoBehaviour
    {
        static IZSabotage instance;
        GameObject panel;
        Text text;
        float nextClick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZSabotage");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZSabotage>();
        }

        void Awake() { Build(); }

        void Update()
        {
            IZRound r = IZRound.Instance;
            bool me = r != null && r.IsSpawned && r.LocalIsSaboteur && !IZGameHud.Paused;
            IZPhase phase = r != null && r.IsSpawned ? r.CurrentPhase : IZPhase.Waiting;
            bool active = me && (phase == IZPhase.Prep || phase == IZPhase.Run);
            if (panel.activeSelf != active) panel.SetActive(active);
            if (!active) return;

            string runner = IZRound.SubjectName(r.RunnerId.Value), watcher = IZRound.SubjectName(r.WatcherId.Value);
            if (phase == IZPhase.Prep)
                text.text = $"<color=#B98CFF>SABOTAJCISIN</color>   ·   Yere SOL TIK: {watcher} için sahte bir eski iz çiz   ·   kalan {r.DecoysLeft.Value}\n" +
                            $"<size=16><color=#7d8a88>Tuzakları göremezsin. Puanın: {runner} ile {watcher} arasındaki düşük puan. İkisi de kötü oynarsa sen kazanırsın.</color></size>";
            else
                text.text = $"<color=#B98CFF>SABOTAJCISIN</color>   ·   SOL TIK: {runner}'e sahte nabız yolla   ·   kalan {r.FalsePulsesLeft.Value}\n" +
                            "<size=16><color=#7d8a88>Kaçan, yakınında tuzak var sanıp yolunu değiştirebilir.</color></size>";

            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || Time.unscaledTime < nextClick) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            nextClick = Time.unscaledTime + 0.3f;

            if (phase == IZPhase.Run)
            {
                if (r.FalsePulsesLeft.Value > 0) r.RequestFalsePulse();
                return;
            }
            if (r.DecoysLeft.Value <= 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            float floor = r.Room != null ? r.Room.floorY : 0f;
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            Plane plane = new Plane(Vector3.up, new Vector3(0, floor, 0));
            if (!plane.Raycast(ray, out float d)) return;
            Vector3 p = ray.GetPoint(d);
            if (r.Room != null && !r.Room.bounds.Contains(new Vector3(p.x, r.Room.bounds.center.y, p.z))) return;
            r.RequestDecoy(p);
        }

        void Build()
        {
            GameObject c = new GameObject("IZSabotageCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 88;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;

            panel = new GameObject("SabotajciYazisi");
            panel.transform.SetParent(c.transform, false);
            RectTransform r = panel.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0);
            r.anchoredPosition = new Vector2(0, 110);
            r.sizeDelta = new Vector2(1500, 80);
            text = panel.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 22;
            text.alignment = TextAnchor.MiddleCenter;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.color = new Color(0.88f, 0.93f, 0.94f);
            panel.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            panel.SetActive(false);
        }
    }
}
