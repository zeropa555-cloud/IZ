// ============================================================================
// İZ · TrapRunnerController.cs
// Mekanik: İlk prototip: kaçan oyuncunun hareketi.
// Neden:   Eski sürümün parçası; İZ'de yerini IZRunner aldı.
// ============================================================================

using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class TrapRunnerController : MonoBehaviour
{
    [SerializeField] float moveSpeed = 4.5f;
    [SerializeField] float jumpHeight = 1.4f;
    [SerializeField] float gravity = -22f;
    [SerializeField] float lookSensitivity = 0.16f;

    CharacterController characterController;
    Vector3 verticalVelocity;
    Vector3 spawnPosition;
    Quaternion spawnRotation;
    bool canMove;
    bool firstPersonView;
    float viewYaw;
    float viewPitch;
    Renderer[] bodyRenderers;
    bool[] rendererWasEnabled;

    public bool CanMove => canMove;
    public Quaternion ViewRotation => Quaternion.Euler(viewPitch, viewYaw, 0f);

    void Awake()
    {
        characterController = GetComponent<CharacterController>();
        bodyRenderers = GetComponentsInChildren<Renderer>(true);
        rendererWasEnabled = new bool[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++) rendererWasEnabled[i] = bodyRenderers[i].enabled;
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
    }

    void Update()
    {
        if (!canMove || Keyboard.current == null || characterController == null) return;

        if (Mouse.current != null)
        {
            Vector2 look = Mouse.current.delta.ReadValue();
            viewYaw += look.x * lookSensitivity;
            viewPitch = Mathf.Clamp(viewPitch - look.y * lookSensitivity, -70f, 70f);
        }

        float x = (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed ? 1f : 0f)
                - (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed ? 1f : 0f);
        float z = (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed ? 1f : 0f)
                - (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed ? 1f : 0f);
        Vector3 horizontal = Quaternion.Euler(0f, viewYaw, 0f) * new Vector3(x, 0f, z);
        if (horizontal.sqrMagnitude > 1f) horizontal.Normalize();
        transform.rotation = Quaternion.Euler(0f, viewYaw, 0f);

        if (characterController.isGrounded && verticalVelocity.y < 0f) verticalVelocity.y = -2f;
        if (characterController.isGrounded && Keyboard.current.spaceKey.wasPressedThisFrame)
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity.y += gravity * Time.deltaTime;
        characterController.Move((horizontal * moveSpeed + verticalVelocity) * Time.deltaTime);

    }

    public void SetFirstPersonView(bool enabled)
    {
        firstPersonView = enabled;
        if (enabled)
        {
            viewYaw = transform.eulerAngles.y;
            viewPitch = 0f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        for (int i = 0; i < bodyRenderers.Length; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].enabled = rendererWasEnabled[i] && !firstPersonView;
    }

    public void SetMovementEnabled(bool enabled)
    {
        canMove = enabled;
        verticalVelocity = Vector3.zero;
    }

    public void SetSpawn(Vector3 position, Quaternion rotation)
    {
        spawnPosition = position;
        spawnRotation = rotation;
        TeleportToSpawn();
    }

    public void TeleportToSpawn()
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        bool wasEnabled = characterController.enabled;
        characterController.enabled = false;
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        verticalVelocity = Vector3.zero;
        characterController.enabled = wasEnabled;
    }
}
