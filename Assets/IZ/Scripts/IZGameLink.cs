// ============================================================================
// İZ · IZGameLink.cs
// Mekanik: Geçici bağlantı testi ekranı: iki bilgisayarın aynı odaya geçtiğini gösterir.
// Neden:   Ağ bağlantısını oyun gelmeden önce adım adım test etmek için yazıldı.
// ============================================================================

using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Oyun sahnesinde geçici bağlantı testi ekranı (7. adımda oyunun kendisi gelince kaldırılacak).
    /// İki bilgisayarın aynı odaya geçtiğini gösterir. Esc: odadan ayrıl, menüye dön.
    /// Arayüzü kendisi kurar; yazı tiplerini kurucu bağlar.
    /// </summary>
    public class IZGameLink : MonoBehaviour
    {
        public Font titleFont;
        public Font bodyFont;
        public Font monoFont;

        Text headline, line07, line13, sub, hint;
        Image recDot;

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f, 1f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f, 1f);
        static readonly Color Light = new Color(0.91f, 0.95f, 0.93f, 1f);
        static readonly Color Body = new Color(0.78f, 0.85f, 0.86f, 1f);
        static readonly Color Dim = new Color(0.50f, 0.60f, 0.63f, 1f);
        static readonly Color Red = new Color(1f, 0.32f, 0.28f, 1f);

        void Start()
        {
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (titleFont == null) titleFont = fallback;
            if (bodyFont == null) bodyFont = fallback;
            if (monoFont == null) monoFont = fallback;

            GameObject canvasObject = new GameObject("Bağlantı Testi Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            Transform c = canvasObject.transform;

            Image shade = NewRect("Karartma", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            shade.color = new Color(0, 0, 0, 0.55f);
            shade.raycastTarget = false;

            recDot = NewRect("Kayıt", c, new Vector2(0, 1), new Vector2(0, 1), new Vector2(78, -66), new Vector2(14, 14)).gameObject.AddComponent<Image>();
            recDot.color = Red;
            Label(c, monoFont, "KAYIT", 22, Red, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(96, -66), new Vector2(300, 30));
            Label(c, monoFont, "İZLEME ODASI   ·   BAĞLANTI TESTİ", 20, Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(70, -100), new Vector2(800, 30));

            Vector2 mid = new Vector2(0.5f, 0.5f);
            headline = Label(c, titleFont, "BAĞLANTI KURULDU", 64, Light, TextAnchor.MiddleCenter, mid, new Vector2(0, 150), new Vector2(1400, 90));
            line07 = Label(c, monoFont, "", 28, Teal, TextAnchor.MiddleCenter, mid, new Vector2(0, 40), new Vector2(1200, 40));
            line13 = Label(c, monoFont, "", 28, Amber, TextAnchor.MiddleCenter, mid, new Vector2(0, -6), new Vector2(1200, 40));
            sub = Label(c, bodyFont, "İki denek aynı odada. Oyunun kendisi (tuzaklar, kaçış, izler) bir sonraki adımda gelecek.", 24, Body,
                TextAnchor.MiddleCenter, mid, new Vector2(0, -90), new Vector2(1300, 40));
            hint = Label(c, monoFont, "ESC   ·   ODADAN AYRIL", 20, Dim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(800, 30));
        }

        void Update()
        {
            if (recDot != null) recDot.enabled = (Time.unscaledTime * 1.4f) % 1f < 0.6f;
            NetworkManager nm = NetworkManager.Singleton;
            bool online = nm != null && nm.IsListening;

            if (headline != null)
            {
                if (!online)
                {
                    headline.text = "BAĞLANTI YOK";
                    line07.text = "Bu sahne menüden, iki denek bağlandıktan sonra açılır.";
                    line13.text = "";
                    sub.text = "Editörde denemek için IZ_Giris sahnesinden Play'e bas.";
                    hint.text = "";
                }
                else
                {
                    bool host = nm.IsServer;
                    int count = host ? nm.ConnectedClientsIds.Count : (nm.IsConnectedClient ? 2 : 1);
                    headline.text = "BAĞLANTI KURULDU";
                    line07.text = "DENEK 07   ·   ÇEVRİMİÇİ" + (host ? "   (SEN)" : "");
                    line13.text = "DENEK 13   ·   " + (count > 1 ? "ÇEVRİMİÇİ" : "BAĞLANTI YOK") + (host ? "" : "   (SEN)");
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (online && keyboard != null && keyboard.escapeKey.wasPressedThisFrame && IZNet.Instance != null)
                IZNet.Instance.Leave();
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        static Text Label(Transform parent, Font font, string content, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            RectTransform rect = NewRect("Yazı", parent, anchor, anchor, pos, box);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
