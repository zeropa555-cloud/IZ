// ============================================================================
// İZ · IZSeason.cs
// Mekanik: Ücretsiz sezon yolu: oynadıkça XP, 10 kademe; her kademe bir kozmetik açar. Ödeme yok,
//          oynanışa etki yok.
// Neden:   Uzun vadeli hedef vermek; adil kalması için sadece kozmetik.
// ============================================================================

using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Ücretsiz sezon yolu: maç oynadıkça XP, XP ile 10 kademe; her kademe bir kozmetik açar (IZCosmetics).
    /// Ödeme yok, oynanışa etkisi yok. Sezon, sıralama sezonuyla aynı (8 hafta, IZLeaderboard.Season).
    /// XP her sezon sıfırlanır; açılan ödüller kalıcıdır. XP, profil istatistiklerindeki artıştan sayılır.
    /// Profil panelinde "SEZON YOLU" butonu. Kendi kendine kurulur.
    /// </summary>
    public class IZSeason : MonoBehaviour
    {
        public const int Tiers = 10, XpPerTier = 300;
        const int XpMatch = 100, XpWin = 60, XpDaily = 80; // bota karşı maç yarım XP

        static IZSeason instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;

        public static int Xp { get => PlayerPrefs.GetInt("IZ_SezonXP_" + IZLeaderboard.Season, 0); private set { PlayerPrefs.SetInt("IZ_SezonXP_" + IZLeaderboard.Season, value); PlayerPrefs.Save(); } }
        public static int Tier => Mathf.Min(Tiers, Xp / XpPerTier);
        /// <summary>Bugüne kadar herhangi bir sezonda ulaşılan en yüksek kademe (ödüller kalıcı).</summary>
        public static int BestTier => Mathf.Max(Tier, PlayerPrefs.GetInt("IZ_SezonEnIyi", 0));

        GameObject openButton, root;
        Text header, xpText, info, toast;
        Image xpFill;
        readonly Image[] tierBox = new Image[Tiers];
        readonly Text[] tierText = new Text[Tiers];
        Font font;
        float toastUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZSeason");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZSeason>();
        }

        void Awake()
        {
            Build();
            // ilk açılışta geçmiş maçlar sayılmasın: başlangıç noktası bugünkü istatistik
            if (!PlayerPrefs.HasKey("IZ_SezonBazM")) SaveBase();
        }

        static void SaveBase()
        {
            IZProfileData d = IZProfile.Data;
            PlayerPrefs.SetInt("IZ_SezonBazM", d.matches);
            PlayerPrefs.SetInt("IZ_SezonBazW", d.wins);
            PlayerPrefs.SetInt("IZ_SezonBazB", d.botMatches);
            PlayerPrefs.Save();
        }

        void Update()
        {
            CountNewMatches();

            bool profile = IZProfileUI.IsOpen;
            bool showBtn = profile && !root.activeSelf && !IZLeaderboard.IsOpen && !IZCosmetics.IsOpen;
            if (openButton.activeSelf != showBtn) openButton.SetActive(showBtn);
            if (root.activeSelf && !profile) root.SetActive(false);
            Keyboard kb = Keyboard.current;
            if (root.activeSelf && kb != null && kb.escapeKey.wasPressedThisFrame) root.SetActive(false);

            if (toast.enabled && Time.unscaledTime > toastUntil) toast.enabled = false;

            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && header.font != f) foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;
        }

        // profil istatistiği arttıysa XP ver (maç sonu IZProfile kaydeder)
        void CountNewMatches()
        {
            IZProfileData d = IZProfile.Data;
            int m0 = PlayerPrefs.GetInt("IZ_SezonBazM", d.matches);
            if (d.matches <= m0) { if (d.matches < m0) SaveBase(); return; }
            int matches = d.matches - m0;
            int wins = Mathf.Max(0, d.wins - PlayerPrefs.GetInt("IZ_SezonBazW", d.wins));
            int bots = Mathf.Clamp(d.botMatches - PlayerPrefs.GetInt("IZ_SezonBazB", d.botMatches), 0, matches);
            int online = matches - bots;
            int gain = online * XpMatch + bots * XpMatch / 2 + wins * XpWin;
            string today = DateTime.Now.ToString("yyyyMMdd");
            bool daily = PlayerPrefs.GetString("IZ_SezonGun", "") != today;
            if (daily) { gain += XpDaily; PlayerPrefs.SetString("IZ_SezonGun", today); }
            SaveBase();
            Give(gain, daily);
        }

        void Give(int gain, bool daily)
        {
            int before = Tier;
            Xp = Xp + gain;
            int after = Tier;
            if (after > PlayerPrefs.GetInt("IZ_SezonEnIyi", 0)) { PlayerPrefs.SetInt("IZ_SezonEnIyi", after); PlayerPrefs.Save(); }

            string msg = "SEZON YOLU  +" + gain + " XP" + (daily ? "  <color=#7d8a88>(günün ilk maçı bonusu dahil)</color>" : "");
            if (after > before && IZCosmetics.RewardOf(after, out string n, out Color c, out bool v))
                msg += "\n<color=#FFAD52>" + after + ". KADEME</color>  ·  yeni " + (v ? "vizör" : "tulum") + ": <color=#" + ColorUtility.ToHtmlStringRGB(c) + ">■</color> " + n;
            toast.text = msg;
            toast.enabled = true;
            toastUntil = Time.unscaledTime + 6f;
            if (root.activeSelf) Refresh();
        }

        void Refresh()
        {
            int xp = Xp, tier = Tier;
            int left = Mathf.Max(0, (int)Math.Ceiling((IZLeaderboard.SeasonEnd - DateTime.Now).TotalDays));
            header.text = "<color=#FFAD52>ARGOS  ·  SEZON " + IZLeaderboard.Season + "</color>  <color=#7d8a88>·  bitmesine " + left + " gün</color>";
            int inTier = tier >= Tiers ? XpPerTier : xp - tier * XpPerTier;
            xpFill.fillAmount = tier >= Tiers ? 1f : inTier / (float)XpPerTier;
            xpText.text = tier >= Tiers
                ? "<color=#3DD4BF>SEZON TAMAMLANDI</color>  ·  " + xp + " XP"
                : "KADEME " + tier + " / " + Tiers + "   ·   sonraki kademeye " + (XpPerTier - inTier) + " XP";
            int best = BestTier;
            for (int i = 0; i < Tiers; i++)
            {
                int t = i + 1;
                bool got = t <= best;
                IZCosmetics.RewardOf(t, out string n, out Color c, out bool v);
                tierBox[i].color = got ? new Color(0.09f, 0.2f, 0.2f, 1f) : new Color(0.06f, 0.09f, 0.1f, 1f);
                string hex = ColorUtility.ToHtmlStringRGB(c);
                tierText[i].text =
                    (t <= tier ? "<color=#3DD4BF>" : "<color=#7d8a88>") + t + "</color>\n\n" +
                    "<size=44><color=#" + hex + ">■</color></size>\n\n" +
                    (got ? n : "<color=#4a5a5e>" + n + "</color>") + "\n" +
                    "<size=14><color=#7d8a88>" + (v ? "VİZÖR" : "TULUM") + (got ? "  ·  AÇIK" : "") + "</color></size>";
            }
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZSeasonCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 96;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // profil panelinde KOZMETİK butonunun altı
            openButton = Btn(c.transform, new Vector2(0.5f, 0.5f), new Vector2(690, -300), new Vector2(240, 52), new Vector2(1, 0.5f), "<color=#FFAD52>SEZON YOLU  ›</color>", () => { root.SetActive(true); Refresh(); });

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 900), new Color(0.03f, 0.055f, 0.065f, 1f), new Vector2(0.5f, 0.5f));
            header = Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(1000, 26), new Vector2(0, 0.5f));
            Txt(root.transform, 42, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -84), new Vector2(800, 56), new Vector2(0, 0.5f)).text = "SEZON YOLU";
            Txt(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -40), new Vector2(300, 26), new Vector2(1, 0.5f)).text = "<color=#7d8a88>ESC  ·  KAPAT</color>";

            // XP çubuğu
            Box(root.transform, new Vector2(0, 1), new Vector2(50, -170), new Vector2(1400, 18), new Color(0.06f, 0.09f, 0.1f, 1f), new Vector2(0, 0.5f));
            GameObject fill = Box(root.transform, new Vector2(0, 1), new Vector2(50, -170), new Vector2(1400, 18), new Color(0.24f, 0.83f, 0.75f, 1f), new Vector2(0, 0.5f));
            xpFill = fill.GetComponent<Image>();
            xpFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            xpFill.type = Image.Type.Filled;
            xpFill.fillMethod = Image.FillMethod.Horizontal;
            xpText = Txt(root.transform, 20, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -210), new Vector2(1400, 30), new Vector2(0, 0.5f));

            // 10 kademe kutusu
            float w = 128f, gap = (1400f - 10 * 128f) / 9f;
            for (int i = 0; i < Tiers; i++)
            {
                Vector2 pos = new Vector2(50 + i * (w + gap), -260);
                tierBox[i] = Box(root.transform, new Vector2(0, 1), pos, new Vector2(w, 300), new Color(0.06f, 0.09f, 0.1f, 1f), new Vector2(0, 1)).GetComponent<Image>();
                tierText[i] = Txt(tierBox[i].transform, 17, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(w - 12, 270), new Vector2(0.5f, 1));
                tierText[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            info = Txt(root.transform, 20, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(50, -600), new Vector2(1400, 160), new Vector2(0, 1));
            info.lineSpacing = 1.3f;
            info.text =
                "<color=#FFAD52>XP NASIL KAZANILIR</color>\n" +
                "Maç oynamak  +" + XpMatch + "     Kazanmak  +" + XpWin + "     Günün ilk maçı  +" + XpDaily + "     Bota karşı maç  yarım XP\n" +
                "<color=#7d8a88>Ödeme yok, oynanışa etkisi yok. XP her sezon (8 hafta) sıfırlanır; açtığın ödüller kalıcıdır. Ödülleri KOZMETİK panelinden giy.</color>";

            Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false));

            // maç sonu bildirimi (ekranın üstü)
            toast = Txt(c.transform, 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(1200, 80), new Vector2(0.5f, 0.5f));
            toast.color = new Color(0.24f, 0.83f, 0.75f);
            toast.enabled = false;

            root.SetActive(false);
            openButton.SetActive(false);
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
            Txt(g.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f)).text = label;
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
