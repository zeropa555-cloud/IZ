// ============================================================================
// İZ · IZTournament.cs
// Mekanik: Turnuva ağacı: 4 ya da 8 oyuncu, tek eleme; kazanan tıklanınca üst tura geçer.
// Neden:   Sınıfta turnuva düzenlemek ve projeksiyonda göstermek için.
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Turnuva ağacı (sınıf turnuvası): 4 ya da 8 oyuncu, karışık eşleşme, tek eleme.
    /// Düzenleyen bilgisayarda (projeksiyonda) ağaç görünür; her maç oynanınca kazananın adına tıklanır,
    /// kazanan bir üst tura geçer. Maçlar normal oda kodu ile oynanır, diğerleri İZLE ile seyirci olur.
    /// Ana menüde AYARLAR'ın solundaki TURNUVA butonu. Durum bu bilgisayarda saklanır. Kendi kendine kurulur.
    /// </summary>
    public class IZTournament : MonoBehaviour
    {
        [Serializable]
        class State
        {
            public int size = 8;
            public List<string> names = new List<string>();
            /// <summary>Her turun maçlarının kazananı (-1 yok, 0 üstteki, 1 alttaki), sırayla: çeyrek, yarı, final.</summary>
            public List<int> winners = new List<int>();
            public bool started;
        }

        const string Pref = "IZ_Turnuva";
        static IZTournament instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;

        State st;
        GameObject menuButton, root, setup, bracket;
        readonly List<InputField> inputs = new List<InputField>();
        readonly List<GameObject> drawn = new List<GameObject>();
        Text sizeText, champion, hint;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZTournament");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZTournament>();
        }

        void Awake()
        {
            try { st = JsonUtility.FromJson<State>(PlayerPrefs.GetString(Pref, "")); } catch (Exception) { st = null; }
            if (st == null) st = new State();
            Build();
        }

        void Save() { PlayerPrefs.SetString(Pref, JsonUtility.ToJson(st)); PlayerPrefs.Save(); }

        void Update()
        {
            IZMenu menu = IZMenu.Instance;
            bool show = menu != null && menu.SideButtonsVisible && !IZStory.IsOpen && !IsOpen;
            if (menuButton.activeSelf != show) menuButton.SetActive(show);
            if (!root.activeSelf) return;
            if (menu == null) { root.SetActive(false); return; }
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            bool typing = false;
            foreach (InputField f in inputs) if (f.isFocused) typing = true;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !typing) root.SetActive(false);
            Font f2 = menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f2 != null && hint.font != f2) foreach (Text t in root.GetComponentsInChildren<Text>(true)) t.font = f2;
        }

        // ───────────── turnuva mantığı ─────────────

        int Rounds => st.size == 8 ? 3 : 2;
        int MatchesIn(int round) => st.size >> (round + 1); // 8: 4,2,1   4: 2,1
        int Index(int round, int match) { int idx = 0; for (int r = 0; r < round; r++) idx += MatchesIn(r); return idx + match; }

        /// <summary>Bir maçın iki oyuncusu (ilk turda kura, sonra önceki maçların kazananları).</summary>
        string Player(int round, int match, int side)
        {
            if (round == 0) { int i = match * 2 + side; return i < st.names.Count ? st.names[i] : "?"; }
            int prev = match * 2 + side;
            int w = st.winners[Index(round - 1, prev)];
            return w < 0 ? "" : Player(round - 1, prev, w);
        }

        void StartTournament()
        {
            List<string> names = new List<string>();
            for (int i = 0; i < st.size; i++)
            {
                string n = inputs[i].text.Trim();
                names.Add(string.IsNullOrEmpty(n) ? "Denek " + (i + 1) : n);
            }
            // kura
            System.Random rnd = new System.Random();
            for (int i = names.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (names[i], names[j]) = (names[j], names[i]); }
            st.names = names;
            st.winners = new List<int>();
            for (int i = 0; i < st.size - 1; i++) st.winners.Add(-1);
            st.started = true;
            Save();
            Show();
        }

        void Pick(int round, int match, int side)
        {
            if (string.IsNullOrEmpty(Player(round, match, 0)) || string.IsNullOrEmpty(Player(round, match, 1))) return;
            int idx = Index(round, match);
            st.winners[idx] = st.winners[idx] == side ? -1 : side;
            // sonraki turlarda bu dalın sonuçlarını sil (kazanan değişti)
            int m = match;
            for (int r = round + 1; r < Rounds; r++) { m /= 2; st.winners[Index(r, m)] = -1; }
            Save();
            Show();
        }

        // ───────────── arayüz ─────────────

        void Show()
        {
            setup.SetActive(!st.started);
            bracket.SetActive(st.started);
            sizeText.text = st.size + " KİŞİ  ›";
            for (int i = 0; i < inputs.Count; i++) inputs[i].transform.parent.gameObject.SetActive(i < st.size);
            if (st.started) DrawBracket();
        }

        void DrawBracket()
        {
            foreach (GameObject g in drawn) Destroy(g);
            drawn.Clear();
            string[] roundNames = st.size == 8 ? new[] { "ÇEYREK FİNAL", "YARI FİNAL", "FİNAL" } : new[] { "YARI FİNAL", "FİNAL" };
            float colW = 1200f / Rounds, boxW = Mathf.Min(320f, colW - 60f), boxH = 96f, top = -40f, height = 560f;
            for (int r = 0; r < Rounds; r++)
            {
                float x = r * colW;
                Text head = Txt(bracket.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(x, 0), new Vector2(boxW, 26), new Vector2(0, 1));
                head.text = "<color=#FFAD52>" + roundNames[r] + "</color>";
                drawn.Add(head.gameObject);
                int n = MatchesIn(r);
                for (int m = 0; m < n; m++)
                {
                    float slot = height / n;
                    float y = top - slot * m - (slot - boxH) / 2f;
                    int w = st.winners[Index(r, m)];
                    for (int side = 0; side < 2; side++)
                    {
                        string name = Player(r, m, side);
                        int rr = r, mm = m, ss = side;
                        bool won = w == side, lost = w >= 0 && w != side;
                        GameObject b = Btn(bracket.transform, new Vector2(0, 1), new Vector2(x, y - side * (boxH / 2f)), new Vector2(boxW, boxH / 2f - 4), new Vector2(0, 1),
                            string.IsNullOrEmpty(name) ? "<color=#4a5a5e>bekleniyor</color>" : won ? "<color=#3DD4BF>▶ " + name + "</color>" : lost ? "<color=#4a5a5e>" + name + "</color>" : name,
                            () => Pick(rr, mm, ss));
                        drawn.Add(b);
                    }
                }
            }
            int final = st.winners[st.size - 2];
            champion.text = final >= 0 ? "<color=#3DD4BF>KAPI AÇILDI:  " + Player(Rounds - 1, 0, final) + "</color>" : "";
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZTournamentCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 93;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // AYARLAR butonunun solu
            menuButton = Btn(c.transform, new Vector2(1, 1), new Vector2(-380, -350), new Vector2(200, 48), new Vector2(1, 1), "<color=#FFAD52>TURNUVA  ›</color>", () => { root.SetActive(true); Show(); });
            menuButton.SetActive(false);

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 900), new Color(0.03f, 0.055f, 0.065f, 1f), new Vector2(0.5f, 0.5f));
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(800, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>ARGOS  ·  ELEME PROTOKOLÜ</color>";
            Txt(root.transform, 40, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -82), new Vector2(800, 56), new Vector2(0, 0.5f)).text = "TURNUVA";
            Txt(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -40), new Vector2(400, 26), new Vector2(1, 0.5f)).text = "<color=#7d8a88>ESC  ·  KAPAT</color>";
            champion = Txt(root.transform, 30, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -88), new Vector2(800, 44), new Vector2(1, 0.5f));

            // kurulum: isimler
            setup = Panel(root.transform);
            Btn(setup.transform, new Vector2(0, 1), new Vector2(0, 0), new Vector2(200, 48), new Vector2(0, 1), "8 KİŞİ  ›", () => { st.size = st.size == 8 ? 4 : 8; Show(); });
            sizeText = setup.GetComponentsInChildren<Text>()[0];
            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                GameObject box = Box(setup.transform, new Vector2(0, 1), new Vector2(col * 620, -80 - row * 70), new Vector2(580, 52), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(0, 1));
                Text tx = Txt(box.transform, 22, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 52), new Vector2(0.5f, 0.5f));
                tx.supportRichText = false;
                Text ph = Txt(box.transform, 22, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 52), new Vector2(0.5f, 0.5f));
                ph.text = (i + 1) + ". oyuncunun adı";
                ph.color = new Color(0.45f, 0.53f, 0.55f);
                InputField f = box.AddComponent<InputField>();
                f.textComponent = tx;
                f.placeholder = ph;
                f.characterLimit = 20;
                if (i < st.names.Count && !st.started) f.text = st.names[i];
                // giriş kutusu kendi kutusunun içinde: Show() kutuyu gizler
                GameObject holder = new GameObject("Satır " + i, typeof(RectTransform));
                holder.transform.SetParent(setup.transform, false);
                box.transform.SetParent(holder.transform, true);
                inputs.Add(f);
            }
            Btn(setup.transform, new Vector2(0, 1), new Vector2(0, -380), new Vector2(380, 56), new Vector2(0, 1), "<color=#3DD4BF>KURAYI ÇEK VE BAŞLAT  ›</color>", StartTournament);

            // ağaç
            bracket = Panel(root.transform);
            Btn(root.transform, new Vector2(0, 0), new Vector2(50, 36), new Vector2(300, 52), new Vector2(0, 0), "YENİ TURNUVA", () => { st.started = false; Save(); Show(); });
            Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false));
            hint = Txt(root.transform, 15, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(700, 50), new Vector2(0.5f, 0.5f));
            hint.text = "<color=#7d8a88>Her maçı oda koduyla oynayın, diğerleri İZLE ile izlesin.\nMaç bitince kazananın adına tıkla, bir üst tura geçer.</color>";

            root.SetActive(false);
        }

        GameObject Panel(Transform parent)
        {
            GameObject g = new GameObject("İçerik", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)g.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(80, -150);
            r.sizeDelta = new Vector2(1240, 620);
            return g;
        }

        GameObject Box(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Vector2 pivot)
        {
            GameObject g = new GameObject("Kutu");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            g.AddComponent<Image>().color = color;
            return g;
        }

        GameObject Btn(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, Action click)
        {
            GameObject g = Box(parent, anchor, pos, size, new Color(0.09f, 0.15f, 0.17f, 1f), pivot);
            Button b = g.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            b.onClick.AddListener(() => click());
            Text t = Txt(g.transform, 19, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            t.text = label;
            if (IZMenu.Instance != null && IZMenu.Instance.eyebrowText != null) t.font = IZMenu.Instance.eyebrowText.font;
            return g;
        }

        Text Txt(Transform parent, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2 pivot)
        {
            GameObject g = new GameObject("Yazı");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = box;
            Text t = g.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = new Color(0.74f, 0.82f, 0.84f);
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
