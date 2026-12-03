// ============================================================================
// İZ · IZGameCamera.cs
// Mekanik: Oyun kamerası: kaçan kaçış sırasında birinci şahıs görür; diğer her durumda kuşbakışı.
// Neden:   Kaçanın kör ve gergin, Gözetmen'in her şeyi gören bakışını kamerayla ayırmak için.
// ============================================================================

using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Oyun kamerası. Kaçan oyuncu, kaçış sırasında birinci şahıs görür.
    /// Diğer her durumda (hazırlık, gözetmen, sonuç) kamera sahnedeki kuşbakışı açıda durur.
    /// Kuşbakışı açıyı editörde kamerayı taşıyarak ayarlayabilirsin.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IZGameCamera : MonoBehaviour
    {
        public float topFov = 50f;
        public float firstPersonFov = 72f;
        public float blendSeconds = 0.45f;

        Camera cam;
        Vector3 topPos;
        Quaternion topRot;
        float blend; // 0 = kuşbakışı, 1 = birinci şahıs

        public bool FirstPerson { get; private set; }
        /// <summary>Ara sahne kamerayı devraldı (bu script kamerayı oynatmaz).</summary>
        public static bool Overridden;
        public Vector3 TopPosition => topPos;
        public Quaternion TopRotation => topRot;

        void Awake()
        {
            cam = GetComponent<Camera>();
            topPos = transform.position;
            topRot = transform.rotation;
        }

        void LateUpdate()
        {
            if (Overridden) { FirstPerson = false; blend = 0f; return; }
            IZRound round = IZRound.Instance;
            IZRunner runner = round != null ? round.Runner : null;
            FirstPerson = round != null && runner != null && round.LocalIsRunner && round.CurrentPhase == IZPhase.Run;

            float target = FirstPerson ? 1f : 0f;
            blend = Mathf.MoveTowards(blend, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, blendSeconds));
            float k = Mathf.SmoothStep(0f, 1f, blend);

            if (runner != null && k > 0f)
            {
                transform.SetPositionAndRotation(Vector3.Lerp(topPos, runner.EyePosition, k), Quaternion.Slerp(topRot, runner.View, k));
                cam.nearClipPlane = Mathf.Lerp(0.05f, 0.03f, k);
            }
            else transform.SetPositionAndRotation(topPos, topRot);
            cam.fieldOfView = Mathf.Lerp(topFov, firstPersonFov, k);

            bool lockCursor = FirstPerson && !IZGameHud.Paused;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Ekrandaki bir noktadan zemine ışın (tuzak kurarken).</summary>
        public bool ScreenToFloor(Vector2 screen, float floorY, out Vector3 point)
        {
            point = Vector3.zero;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screen);
            Plane floor = new Plane(Vector3.up, new Vector3(0f, floorY, 0f));
            if (!floor.Raycast(ray, out float distance)) return false;
            point = ray.GetPoint(distance);
            return true;
        }
    }
}
