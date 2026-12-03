// ============================================================================
// İZ · IZRunner.cs
// Mekanik: Denek'in gövdesi: kaçan oyuncunun bilgisayarı yönetir (WASD, fare, Boşluk, Shift), konum
//          diğer tarafa ağdan gider.
// Neden:   Her denemede sahiplik değişiyor; hareketi sadece sahibinin hesaplaması gecikmeyi kaçana
//          hissettirmez.
// ============================================================================

using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IZ
{
    /// <summary>
    /// Denek'in gövdesi (oyun sahnesinde, sahneye yerleşik ağ nesnesi). Her denemede sahibi değişir:
    /// kaçan oyuncunun bilgisayarı onu yönetir, konumu diğer tarafa IZOwnerTransform ile gider.
    /// Kontroller: WASD yürü, fare bak, Boşluk zıpla, Shift koş.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class IZRunner : NetworkBehaviour
    {
        [Header("Hareket")]
        public float walkSpeed = 3.6f;
        public float runSpeed = 5.6f;
        public float jumpHeight = 1.1f;
        public float gravity = -22f;
        public float lookSensitivity = 0.12f;
        public float eyeHeight = 1.6f;

        CharacterController controller;
        IZOwnerTransform netTransform;
        Renderer[] bodyRenderers;
        float yaw;
        float pitch;
        float verticalVelocity;

        public Quaternion View => Quaternion.Euler(pitch, yaw, 0f);
        public Vector3 EyePosition => transform.position + Vector3.up * eyeHeight;
        public bool Sprinting { get; private set; }

        /// <summary>Tek kişilik modda bot kaçarken: gideceği yön (dünya, y=0) ve koşma.</summary>
        [System.NonSerialized] public Vector3 BotMove;
        [System.NonSerialized] public bool BotSprint;
        bool BotControlled => IZRound.Instance != null && IZRound.Instance.BotRunning;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            netTransform = GetComponent<IZOwnerTransform>();
            bodyRenderers = GetComponentsInChildren<Renderer>(true);
        }

        public override void OnNetworkSpawn() => RefreshAuthority();
        public override void OnGainedOwnership() => RefreshAuthority();
        public override void OnLostOwnership() => RefreshAuthority();

        void RefreshAuthority()
        {
            // Hareketi sadece sahibi hesaplar; diğer tarafta konum ağdan gelir
            if (controller != null) controller.enabled = IsOwner;
            yaw = transform.eulerAngles.y;
            pitch = 0f;
            verticalVelocity = 0f;
        }

        /// <summary>Sunucu → sahip: başlangıç noktasına ışınlan.</summary>
        [Rpc(SendTo.Owner)]
        public void RespawnRpc(Vector3 position, float facingYaw)
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            Quaternion rotation = Quaternion.Euler(0f, facingYaw, 0f);
            if (netTransform != null && netTransform.CanCommitToTransform) netTransform.Teleport(position, rotation, transform.localScale);
            else transform.SetPositionAndRotation(position, rotation);
            yaw = facingYaw;
            pitch = 0f;
            verticalVelocity = 0f;
            controller.enabled = wasEnabled || IsOwner;
        }

        void Update()
        {
            IZRound round = IZRound.Instance;
            bool running = round != null && round.CurrentPhase == IZPhase.Run;

            // birinci şahısta kendi gövdeni görme
            bool bot = BotControlled;
            bool hideBody = IsOwner && running && !bot;
            foreach (Renderer r in bodyRenderers)
                if (r != null && r.enabled == hideBody) r.enabled = !hideBody;

            if (!IsSpawned || !IsOwner || controller == null || !controller.enabled) return;

            bool canMove = running && !IZGameHud.Paused;
            Keyboard keyboard = bot ? null : Keyboard.current;
            Mouse mouse = bot ? null : Mouse.current;

            if (canMove && mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue();
                float sens = lookSensitivity * IZSettings.Sensitivity;
                yaw += look.x * sens;
                pitch = Mathf.Clamp(pitch - look.y * sens * (IZSettings.InvertY ? -1f : 1f), -75f, 75f);
            }

            Vector3 move = Vector3.zero;
            Sprinting = false;
            if (canMove && keyboard != null)
            {
                float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
                float z = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
                move = Quaternion.Euler(0f, yaw, 0f) * new Vector3(x, 0f, z);
                if (move.sqrMagnitude > 1f) move.Normalize();
                Sprinting = keyboard.leftShiftKey.isPressed && move.sqrMagnitude > 0.01f;
                if (controller.isGrounded && keyboard.spaceKey.wasPressedThisFrame)
                    verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                if (keyboard.fKey.wasPressedThisFrame && round != null && round.FakesLeft.Value > 0 && !round.FakeActive)
                    round.RequestFakeTrace(); // sahte iz
            }

            if (bot && canMove)
            {
                move = BotMove;
                move.y = 0f;
                if (move.sqrMagnitude > 1f) move.Normalize();
                Sprinting = BotSprint && move.sqrMagnitude > 0.01f;
                if (move.sqrMagnitude > 0.01f)
                    yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg, 540f * Time.deltaTime);
            }

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
            float speed = Sprinting ? runSpeed : walkSpeed;
            if (round != null && round.Slowed) speed *= round.slowFactor; // yapışkan zemin
            controller.Move((move * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
