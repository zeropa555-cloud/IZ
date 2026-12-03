// ============================================================================
// İZ · IZPad.cs
// Mekanik: Kumanda ve Steam Deck desteği: kumandayı klavye + fareye çevirip Input System'e verir.
// Neden:   Oyunun kodlarına dokunmadan tüm menü ve oynanışı kumandayla çalıştırmak için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace IZ
{
    /// <summary>
    /// Kumanda ve Steam Deck desteği. Oyunun kodlarına dokunmaz: kumandayı klavye + fareye çevirip
    /// Input System'e "sanki tuşa basılmış" gibi verir. Böylece menüler, tuzak kurma, gözcü işareti,
    /// ayarlar ve sunum da kendiliğinden kumandayla çalışır. Kendi kendine kurulur.
    ///
    /// KAÇAN (fare kilitli):  sol çubuk yürü · sağ çubuk bak · A zıpla · LT / L3 koş · Y sahte iz
    /// İMLEÇ (menü, gözetmen, gözcü): iki çubuk da imleci sürer · A tıkla · B sağ tık (tuzak kaldır / vazgeç)
    /// Her yerde: Start / View = Esc · D-pad = ok tuşları · LB basılı = bas-konuş (V)
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class IZPad : MonoBehaviour
    {
        const float Dead = 0.2f;
        const float CursorSpeed = 1400f;   // 1080p'de piksel/sn
        const float LookSpeed = 900f;      // sanal fare piksel/sn (hassasiyet ayarı ayrıca çarpılır)

        static IZPad instance;
        public static bool Active { get; private set; }   // son kullanılan kumanda mı

        readonly HashSet<Key> sentKeys = new HashSet<Key>();
        readonly List<Key> wantKeys = new List<Key>();
        bool sentLeft, sentRight;
        Vector2 cursor;
        bool cursorInit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Active = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZPad");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZPad>();
        }

        void Update()
        {
            Gamepad pad = Gamepad.current;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (pad == null) { Release(kb, mouse); Active = false; return; }

            bool locked = Cursor.lockState == CursorLockMode.Locked;
            Vector2 ls = Stick(pad.leftStick.ReadValue());
            Vector2 rs = Stick(pad.rightStick.ReadValue());
            bool any = ls != Vector2.zero || rs != Vector2.zero || AnyButton(pad);
            if (any) Active = true;
            else if (Active && mouse != null && mouse.delta.ReadValue().sqrMagnitude > 4f && sentKeys.Count == 0 && !sentLeft && !sentRight) Active = false;
            if (!Active) { cursorInit = false; Release(kb, mouse); return; }

            // ── klavye tuşları ──
            wantKeys.Clear();
            if (pad.startButton.isPressed || pad.selectButton.isPressed) wantKeys.Add(Key.Escape);
            if (pad.dpad.up.isPressed) wantKeys.Add(Key.UpArrow);
            if (pad.dpad.down.isPressed) wantKeys.Add(Key.DownArrow);
            if (pad.dpad.left.isPressed) wantKeys.Add(Key.LeftArrow);
            if (pad.dpad.right.isPressed) wantKeys.Add(Key.RightArrow);
            if (pad.leftShoulder.isPressed) wantKeys.Add(Key.V);
            if (locked)
            {
                if (ls.y > 0.35f) wantKeys.Add(Key.W);
                if (ls.y < -0.35f) wantKeys.Add(Key.S);
                if (ls.x > 0.35f) wantKeys.Add(Key.D);
                if (ls.x < -0.35f) wantKeys.Add(Key.A);
                if (pad.buttonSouth.isPressed) wantKeys.Add(Key.Space);
                if (pad.leftTrigger.ReadValue() > 0.4f || pad.leftStickButton.isPressed) wantKeys.Add(Key.LeftShift);
                if (pad.buttonNorth.isPressed) wantKeys.Add(Key.F);
            }
            SendKeys(kb);

            // ── fare ──
            if (mouse == null) return;
            if (locked)
            {
                cursorInit = false;
                if (rs != Vector2.zero)
                {
                    MouseState st = new MouseState { position = mouse.position.ReadValue(), delta = rs * LookSpeed * Time.unscaledDeltaTime };
                    InputSystem.QueueStateEvent(mouse, st);
                }
                if (sentLeft || sentRight) SendMouse(mouse, mouse.position.ReadValue(), false, false);
                return;
            }

            Vector2 stick = ls + rs;
            if (stick.sqrMagnitude > 1f) stick.Normalize();
            bool moved = stick != Vector2.zero;
            // gerçek fare de oynatıldıysa imleç oradan devam etsin
            if (!cursorInit || (!moved && !sentLeft && !sentRight)) { cursor = mouse.position.ReadValue(); cursorInit = true; }
            if (moved)
            {
                float scale = Screen.height / 1080f;
                cursor += stick * CursorSpeed * scale * Time.unscaledDeltaTime;
                cursor.x = Mathf.Clamp(cursor.x, 0f, Screen.width - 1);
                cursor.y = Mathf.Clamp(cursor.y, 0f, Screen.height - 1);
                mouse.WarpCursorPosition(cursor);   // görünen imleç de gelsin
            }
            bool left = pad.buttonSouth.isPressed, right = pad.buttonEast.isPressed;
            if (moved || left != sentLeft || right != sentRight) SendMouse(mouse, cursor, left, right);
        }

        static Vector2 Stick(Vector2 v) => v.magnitude < Dead ? Vector2.zero : v * ((v.magnitude - Dead) / (1f - Dead) / v.magnitude);

        static bool AnyButton(Gamepad p) =>
            p.buttonSouth.isPressed || p.buttonEast.isPressed || p.buttonNorth.isPressed || p.buttonWest.isPressed ||
            p.startButton.isPressed || p.selectButton.isPressed || p.leftShoulder.isPressed || p.rightShoulder.isPressed ||
            p.dpad.ReadValue() != Vector2.zero || p.leftTrigger.ReadValue() > 0.4f || p.rightTrigger.ReadValue() > 0.4f;

        void SendKeys(Keyboard kb)
        {
            if (kb == null) return;
            bool same = wantKeys.Count == sentKeys.Count;
            if (same) foreach (Key k in wantKeys) if (!sentKeys.Contains(k)) { same = false; break; }
            if (same) return;
            sentKeys.Clear();
            foreach (Key k in wantKeys) sentKeys.Add(k);
            InputSystem.QueueStateEvent(kb, new KeyboardState(wantKeys.ToArray()));
        }

        void SendMouse(Mouse mouse, Vector2 pos, bool left, bool right)
        {
            MouseState st = new MouseState { position = pos };
            if (left) st = st.WithButton(MouseButton.Left);
            if (right) st = st.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(mouse, st);
            sentLeft = left;
            sentRight = right;
        }

        void Release(Keyboard kb, Mouse mouse)
        {
            if (sentKeys.Count > 0 && kb != null) { sentKeys.Clear(); InputSystem.QueueStateEvent(kb, new KeyboardState()); }
            if ((sentLeft || sentRight) && mouse != null) SendMouse(mouse, mouse.position.ReadValue(), false, false);
        }
    }
}
