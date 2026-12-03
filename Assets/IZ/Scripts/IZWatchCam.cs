// ============================================================================
// İZ · IZWatchCam.cs
// Mekanik: ARGOS güvenlik kamerası: kaçışta Denek'i takip eder, diğer zamanlarda tarar.
// Neden:   Deney tesisi atmosferini ve 'izleniyorsun' hissini dünyaya yerleştirmek için.
// ============================================================================

using UnityEngine;

namespace IZ
{
    /// <summary>
    /// ARGOS güvenlik kamerası: kaçış sırasında Denek'i takip eder, diğer zamanlarda yavaşça tarar.
    /// Modeldeki "Govde" parçasını döndürür; merceğin yönünü "IZ_Ileri" işaretinden öğrenir.
    /// </summary>
    public class IZWatchCam : MonoBehaviour
    {
        public Transform head;
        public float turnSpeed = 4f;
        public float scanAngle = 35f;
        public float scanSpeed = 0.25f;
        public float lookDown = 25f;

        Vector3 lensLocal = Vector3.forward;   // merceğin kafa uzayındaki yönü
        Quaternion restLocal;
        Vector3 restLensParent;                // dinlenme halinde merceğin ebeveyn uzayındaki yönü
        float seed;

        void Awake()
        {
            if (head == null) head = Find(transform, "Govde");
            if (head == null) { enabled = false; return; }
            restLocal = head.localRotation;
            Transform marker = Find(transform, "IZ_Ileri");
            Vector3 world = marker != null ? (marker.position - head.position) : transform.forward;
            world.y = 0f;
            if (world.sqrMagnitude < 0.0001f) world = transform.forward;
            world.Normalize();
            lensLocal = head.InverseTransformDirection(world);
            restLensParent = head.parent != null ? head.parent.InverseTransformDirection(world) : world;
            seed = Random.value * 10f;
        }

        void LateUpdate()
        {
            Transform parent = head.parent;
            Vector3 restWorld = parent != null ? parent.TransformDirection(restLensParent) : restLensParent;
            Vector3 target;

            IZRound round = IZRound.Instance;
            IZRunner runner = round != null ? round.Runner : null;
            if (runner != null && round.IsSpawned && round.CurrentPhase == IZPhase.Run)
                target = (runner.transform.position + Vector3.up * 1.1f - head.position).normalized;
            else
            {
                float yaw = Mathf.Sin((Time.time + seed) * scanSpeed * Mathf.PI * 2f) * scanAngle;
                target = Quaternion.AngleAxis(yaw, Vector3.up) * restWorld;
                Vector3 side = Vector3.Cross(Vector3.up, target).normalized;
                target = Quaternion.AngleAxis(lookDown, side) * target;
            }

            Quaternion restWorldRot = (parent != null ? parent.rotation : Quaternion.identity) * restLocal;
            Vector3 lensRest = restWorldRot * lensLocal;
            Quaternion wanted = Quaternion.FromToRotation(lensRest, target) * restWorldRot;
            head.rotation = Quaternion.Slerp(head.rotation, wanted, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }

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
    }
}
