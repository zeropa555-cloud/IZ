// ============================================================================
// İZ · IZRunnerLook.cs
// Mekanik: Denek modelinin görünüşü: yürüme/koşma animasyonu, diken darbesi, kaçış/yakalanma
//          pozları, takım rengi (07 turkuaz, 13 turuncu).
// Neden:   Animasyon hızını konumdan ölçmek, iki bilgisayarda da ek ağ verisi olmadan doğru
//          görünmesini sağlıyor.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Denek modelinin görünüşü: yürüme/koşma animasyonu (hızı konumdan ölçer, iki bilgisayarda da çalışır),
    /// diken darbesi, kaçış/yakalanma pozları ve takım rengi (Denek 07 turkuaz, Denek 13 turuncu).
    /// </summary>
    public class IZRunnerLook : MonoBehaviour
    {
        public Animator animator;
        [Tooltip("Modelin Animator'ünde kontrolcü yoksa bu takılır (kurucu bağlar).")]
        public RuntimeAnimatorController controller;
        [Tooltip("Ara sahne kopyası: renk ve pozlar tur sistemine göre değişmez.")]
        public bool manual;
        public Color color07 = new Color(0.24f, 0.83f, 0.75f);
        public Color color13 = new Color(1f, 0.55f, 0.22f);
        [Tooltip("Hız ölçümünün yumuşaklığı (büyük = daha hızlı tepki).")]
        public float speedSmoothing = 10f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int WinId = Animator.StringToHash("Win");
        static readonly int CaughtId = Animator.StringToHash("Caught");
        static readonly int ResetId = Animator.StringToHash("Reset");

        Renderer[] renderers;
        MaterialPropertyBlock block;
        Vector3 lastPos;
        float speed;
        bool ended;
        ulong coloredFor = ulong.MaxValue;

        Vector3 homeLocalPos;
        Quaternion homeLocalRot;
        bool ghosted;

        void Awake()
        {
            homeLocalPos = transform.localPosition;
            homeLocalRot = transform.localRotation;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            EnsureController();
            renderers = GetComponentsInChildren<Renderer>(true);
            if (block == null) block = new MaterialPropertyBlock();
            lastPos = transform.position;
            ApplyColor(color07);
        }

        /// <summary>
        /// Sahte iz: kaçan dışındaki herkes (gözetmen) modeli odanın aynasında görür; kaçan kendini gerçek yerinde görür.
        /// </summary>
        void LateUpdate()
        {
            if (manual) return;
            IZRound round = IZRound.Instance;
            bool ghost = round != null && round.IsSpawned && round.FakeActive && round.LocalIsWatcher && transform.parent != null;
            if (ghost)
            {
                Vector3 home = transform.parent.TransformPoint(homeLocalPos);
                transform.position = round.Mirror(home);
                Quaternion homeRot = transform.parent.rotation * homeLocalRot;
                Vector3 e = homeRot.eulerAngles;
                transform.rotation = Quaternion.Euler(e.x, -e.y, -e.z);
                ghosted = true;
            }
            else if (ghosted)
            {
                transform.localPosition = homeLocalPos;
                transform.localRotation = homeLocalRot;
                ghosted = false;
            }
        }

        void OnEnable() => IZRound.OnEvent += OnRoundEvent;
        void OnDisable() => IZRound.OnEvent -= OnRoundEvent;

        void OnRoundEvent(IZEvent e, int arg)
        {
            if (manual) return;
            if (animator == null || animator.runtimeAnimatorController == null || !animator.isActiveAndEnabled) return;
            if (e == IZEvent.SpikeHit) animator.SetTrigger(HitId);
            else if (e == IZEvent.RoundStart || e == IZEvent.RunStart)
            {
                ended = false;
                animator.ResetTrigger(WinId);
                animator.ResetTrigger(CaughtId);
                animator.SetTrigger(ResetId);
            }
        }

        void Update()
        {
            Vector3 p = transform.position;
            Vector3 d = p - lastPos;
            d.y = 0f;
            lastPos = p;
            float instant = Time.deltaTime > 0f ? d.magnitude / Time.deltaTime : 0f;
            if (instant > 20f) instant = 0f; // ışınlanma
            speed = Mathf.Lerp(speed, instant, 1f - Mathf.Exp(-speedSmoothing * Time.deltaTime));
            bool canAnimate = animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled;
            if (canAnimate) animator.SetFloat(SpeedId, speed);

            IZRound round = IZRound.Instance;
            if (manual || round == null || !round.IsSpawned) return;

            if (canAnimate)
            {
                bool over = round.CurrentPhase == IZPhase.Result || round.CurrentPhase == IZPhase.Final;
                if (over && !ended)
                {
                    ended = true;
                    animator.SetTrigger(round.CurrentResult == IZResult.Escaped ? WinId : CaughtId);
                }
                else if (!over && ended)
                {
                    ended = false;
                    animator.SetTrigger(ResetId);
                }
            }

            ulong runner = round.RunnerId.Value;
            if (runner != coloredFor)
            {
                coloredFor = runner;
                ApplyColor(runner == NetworkManager.ServerClientId ? color07 : color13);
            }
        }

        float diagAt = -1f;
        bool diagDone;

        /// <summary>Animasyon oynamıyorsa nedenini Console'a bir kez yazar.</summary>
        void Diagnose()
        {
            if (diagDone) return;
            if (diagAt < 0f) { diagAt = Time.unscaledTime + 3f; return; }
            if (Time.unscaledTime < diagAt) return;
            diagDone = true;
            if (animator == null) { Debug.LogWarning($"[İZ animasyon] {name}: Animator bulunamadı.", this); return; }
            string clip = "-";
            if (animator.runtimeAnimatorController != null && animator.isActiveAndEnabled)
            {
                AnimatorClipInfo[] infos = animator.GetCurrentAnimatorClipInfo(0);
                clip = infos.Length == 0 ? "yok" : string.Join(", ", System.Array.ConvertAll(infos, i => $"{i.clip.name}({i.weight:0.00})"));
            }
            Debug.Log($"[İZ animasyon] {name}: kontrolcü={(animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "YOK")}, " +
                      $"avatar={(animator.avatar != null ? (animator.avatar.isValid ? "geçerli" : "GEÇERSİZ") : "YOK")}, açık={animator.isActiveAndEnabled}, " +
                      $"hız={speed:0.00}, timeScale={Time.timeScale}, klip={clip}, animator nesnesi={animator.gameObject.name}", this);
        }

        /// <summary>Kontrolcüyü dışarıdan ver (menü arka planı).</summary>
        public void SetController(RuntimeAnimatorController c)
        {
            if (c != null) controller = c;
            EnsureController();
        }

        void EnsureController()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null || controller == null || animator.runtimeAnimatorController != null) return;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        /// <summary>Tur sistemi olmayan yerlerde (menü arka planı) rengi elle ver.</summary>
        public void SetTeamColor(Color c) => ApplyColor(c);

        void ApplyColor(Color c)
        {
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            if (block == null) block = new MaterialPropertyBlock();
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    bool team = mats[i].name.StartsWith("IZ_Takim");
                    bool visor = mats[i].name.StartsWith("IZ_Vizor");
                    if (!team && !visor) continue;
                    r.GetPropertyBlock(block, i);
                    block.SetColor("_BaseColor", c);
                    block.SetColor("_EmissionColor", visor ? c * 4f : c * 0.35f);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}
