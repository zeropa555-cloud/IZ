// ============================================================================
// İZ · IZQuickMatch.cs
// Mekanik: 'RASTGELE RAKİP BUL': açık rastgele oda varsa katılır, yoksa açıp bekler.
// Neden:   Kod paylaşmadan, tanımadığın biriyle hızlıca oynayabilmek için.
// ============================================================================

using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// OYNA panelinin sağ altına "RASTGELE RAKİP BUL" butonu ekler (ONLINE ODA KUR butonunun kopyası).
    /// Kod paylaşmadan eşleştirir: açık rastgele oda varsa katılır, yoksa açıp bekler.
    /// Menü sahnesine bir şey eklemek gerekmez; kendi kendine kurulur.
    /// </summary>
    public class IZQuickMatch : MonoBehaviour
    {
        static IZQuickMatch instance;
        Button button;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZQuickMatch");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZQuickMatch>();
        }

        void Update()
        {
            if (button != null) return;
            IZMenu menu = IZMenu.Instance;
            if (menu == null || menu.hostButton == null) return;

            Button src = menu.hostButton;
            GameObject go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Buton RASTGELE RAKİP";
            button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() =>
            {
                if (IZSfx.Instance != null) IZSfx.Instance.Click();
                if (IZNet.Instance != null) IZNet.Instance.QuickMatch();
            });
            // panelin sağ alt köşesi (GERİ butonuyla aynı satır)
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(1, 0);
            r.pivot = new Vector2(1, 0);
            r.anchoredPosition = new Vector2(-48, 40);
            r.sizeDelta = new Vector2(380, 56); // solunda İZLE butonu var

            IZButtonFx fx = go.GetComponent<IZButtonFx>();
            if (fx != null)
            {
                if (fx.label != null) { fx.label.text = "RASTGELE RAKİP BUL"; fx.label.fontSize = 22; }
                if (fx.number != null) fx.number.text = "?";
            }
            Navigation nav = new Navigation { mode = Navigation.Mode.Automatic };
            button.navigation = nav;
        }
    }
}
