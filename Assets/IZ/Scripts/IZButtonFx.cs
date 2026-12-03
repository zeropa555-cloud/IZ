// ============================================================================
// İZ · IZButtonFx.cs
// Mekanik: Menü butonu efekti: seçilince turkuaz çizgi yanar, yazı kayar; fare ve klavye aynı
//          seçimi kullanır.
// Neden:   Menüyü klavyeyle de rahat kullanılabilir yapmak için.
// ============================================================================

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Menü butonu efekti: üstüne gelince/seçilince soldaki turkuaz çizgi yanar, yazı hafifçe sağa kayar
    /// ve rengi değişir. Fare ve klavye aynı seçimi kullanır.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class IZButtonFx : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        public Image accent;
        public Text label;
        public Text number;
        public Text arrow;
        public Image background;
        public Color backgroundNormal = new Color(0.035f, 0.10f, 0.13f, 0.78f);
        public Color backgroundHover = new Color(0.05f, 0.20f, 0.21f, 0.95f);
        public Color numberNormal = new Color(0.40f, 0.50f, 0.53f, 1f);
        public float shift = 12f;
        public Color normalColor = new Color(0.78f, 0.85f, 0.86f, 1f);
        public Color hoverColor = new Color(0.24f, 0.83f, 0.75f, 1f);

        /// <summary>Buton seçildiğinde çağrılır (arşiv listesi kullanıyor).</summary>
        public System.Action Selected;

        bool active;
        float blend;
        Vector2 labelBase;
        Button button;

        void Awake()
        {
            button = GetComponent<Button>();
            if (label != null) labelBase = label.rectTransform.anchoredPosition;
            button.onClick.AddListener(() => { if (IZSfx.Instance != null) IZSfx.Instance.Click(); });
            Apply(0f);
        }

        void OnEnable()
        {
            active = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (button != null && button.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!active && IZSfx.Instance != null) IZSfx.Instance.Hover();
            active = true;
            Selected?.Invoke();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            active = false;
        }

        void Update()
        {
            float target = active ? 1f : 0f;
            if (Mathf.Approximately(blend, target)) return;
            blend = Mathf.MoveTowards(blend, target, Time.unscaledDeltaTime * 8f);
            Apply(blend);
        }

        void Apply(float t)
        {
            float eased = t * t * (3f - 2f * t);
            if (accent != null)
            {
                Color c = accent.color;
                c.a = eased;
                accent.color = c;
            }
            if (label != null)
            {
                label.color = Color.Lerp(normalColor, hoverColor, eased);
                label.rectTransform.anchoredPosition = labelBase + new Vector2(shift * eased, 0f);
            }
            if (number != null) number.color = Color.Lerp(numberNormal, hoverColor, eased);
            if (arrow != null)
            {
                Color ac = hoverColor;
                ac.a = eased;
                arrow.color = ac;
                arrow.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-34f, -22f, eased), 0f);
            }
            if (background != null) background.color = Color.Lerp(backgroundNormal, backgroundHover, eased);
        }
    }
}
