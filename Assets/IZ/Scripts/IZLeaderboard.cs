// ============================================================================
// İZ · IZLeaderboard.cs
// Mekanik: Küresel okuma sıralaması ve 8 haftalık sezonlar (Unity Leaderboards).
// Neden:   Oyuncuların birbirine karşı ilerlemesini görmesi için.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Küresel okuma sıralaması ve sezonlar (Unity Leaderboards).
    ///  • Okuma puanın değişince (maç bitince) kendiliğinden sunucuya gönderilir.
    ///  • Profil panelinin sağ üstünde "KÜRESEL SIRALAMA" butonu: ilk 10 + senin sıran.
    ///  • Sezon 8 haftadır. Sıfırlama Unity Cloud panelinde ayarlanır (aşağıdaki LeaderboardId).
    /// Kendi kendine kurulur.
    /// </summary>
    public class IZLeaderboard : MonoBehaviour
    {
        /// <summary>Unity Cloud › Leaderboards'ta bu kimlikle bir sıralama açılmalı.</summary>
        public const string LeaderboardId = "iz_okuma";
        static readonly DateTime SeasonEpoch = new DateTime(2026, 1, 5); // pazartesi
        const int SeasonWeeks = 8;

        public static int Season => (int)((DateTime.Now.Date - SeasonEpoch).TotalDays / (SeasonWeeks * 7)) + 1;
        public static DateTime SeasonEnd => SeasonEpoch.AddDays(Season * SeasonWeeks * 7);

        static IZLeaderboard instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;
        int lastSent = -1;
        bool sending, loading;
        float nextTry;

        GameObject openButton, root;
        Text list, status, title;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZLeaderboard");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZLeaderboard>();
        }

        void Awake()
        {
            lastSent = PlayerPrefs.GetInt("IZ_SiralamaGonderilen", -1);
            Build();
        }

        // ───────────── puan gönder ─────────────

        void Update()
        {
            IZProfileData d = IZProfile.Data;
            if (d != null && d.matches > 0 && d.rating != lastSent && !sending && Time.unscaledTime >= nextTry) Submit(d.rating);

            bool profile = IZProfileUI.IsOpen;
            bool showBtn = profile && !root.activeSelf && !IZCosmetics.IsOpen && !IZSeason.IsOpen;
            if (openButton.activeSelf != showBtn) openButton.SetActive(showBtn);
            if (root.activeSelf && !profile) root.SetActive(false);
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (root.activeSelf && kb != null && kb.escapeKey.wasPressedThisFrame) root.SetActive(false);

            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && title.font != f) foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;
        }

        async void Submit(int rating)
        {
            sending = true;
            try
            {
                await IZNet.EnsureServices();
                await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardId, rating);
                lastSent = rating;
                PlayerPrefs.SetInt("IZ_SiralamaGonderilen", rating);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                // internet yok / sıralama panelde açılmamış: sonra yeniden dener, oyun etkilenmez
                Debug.LogWarning("[İZ Sıralama] Puan gönderilemedi: " + e.Message);
                nextTry = Time.unscaledTime + 60f;
            }
            finally { sending = false; }
        }

        // ───────────── listeyi getir ─────────────

        async void Load()
        {
            if (loading) return;
            loading = true;
            list.text = "";
            status.text = "Sıralama yükleniyor...";
            try
            {
                await IZNet.EnsureServices();
                LeaderboardScoresPage page = await LeaderboardsService.Instance.GetScoresAsync(LeaderboardId, new GetScoresOptions { Limit = 10 });
                LeaderboardEntry me = null;
                try { me = await LeaderboardsService.Instance.GetPlayerScoreAsync(LeaderboardId); }
                catch (Exception) { } // henüz puanı yok

                string myId = AuthenticationService.Instance.PlayerId;
                StringBuilder sb = new StringBuilder();
                List<LeaderboardEntry> rows = page.Results;
                if (rows == null || rows.Count == 0) sb.Append("<color=#73878B>Bu sezon henüz kimse yok. İlk maçını bitir, listenin başına geç.</color>\n");
                else
                    foreach (LeaderboardEntry e in rows)
                    {
                        bool mine = e.PlayerId == myId;
                        string line = $"{e.Rank + 1,3}.   {Short(e.PlayerName),-22}  {(int)e.Score,5}   {IZProfile.RankTitle((int)e.Score)}";
                        sb.Append(mine ? "<color=#3DD4BF>" + line + "   ‹ SEN</color>\n" : line + "\n");
                    }
                status.text = me != null
                    ? $"SENİN SIRAN  #{me.Rank + 1}   ·   {(int)me.Score} puan   ·   {IZProfile.RankTitle((int)me.Score)}"
                    : "Bu sezon henüz puanın yok. Bir maç bitirince eklenir.";
                list.text = sb.ToString();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[İZ Sıralama] Liste alınamadı: " + e.Message);
                status.text = "Sıralamaya ulaşılamadı. İnternet ya da Unity Cloud bağlantısını kontrol et.";
            }
            finally { loading = false; }
        }

        static string Short(string name)
        {
            if (string.IsNullOrEmpty(name)) return "(adsız)";
            return name.Length > 22 ? name.Substring(0, 21) + "…" : name;
        }

        // ───────────── arayüz ─────────────

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZLeaderboardCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 96; // profilin (94) ve ayarların (95) üstünde
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // profil panelinin sağ altı, KAPAT'ın üstünde (panel 1500×900, ortada)
            openButton = Box(c.transform, "SiralamaButonu", new Vector2(0.5f, 0.5f), new Vector2(190, -300), new Vector2(240, 52), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(1, 0.5f));
            Bar(openButton.transform, new Color(0.24f, 0.83f, 0.75f));
            Button ob = openButton.AddComponent<Button>();
            Tint(ob);
            ob.onClick.AddListener(() => { root.SetActive(true); Load(); });
            Label(openButton.transform, 17, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero).text = "<color=#3DD4BF>KÜRESEL SIRALAMA  ›</color>";

            root = Box(c.transform, "SiralamaPaneli", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 900), new Color(0.03f, 0.055f, 0.065f, 1f)); // profil panelini tamamen örter
            Box(root.transform, "Çizgi", new Vector2(0.5f, 1), Vector2.zero, new Vector2(1500, 4), new Color(0.24f, 0.83f, 0.75f), new Vector2(0.5f, 1));
            title = Label(root.transform, 18, TextAnchor.UpperLeft, new Vector2(50, 30), new Vector2(-50, 0));
            Text big = Label(root.transform, 44, TextAnchor.UpperLeft, new Vector2(48, 66), new Vector2(-50, 0));
            big.text = "KÜRESEL SIRALAMA";
            Text right = Label(root.transform, 15, TextAnchor.UpperRight, new Vector2(50, 34), new Vector2(-50, 0));
            right.text = "<color=#7d8a88>ESC  ·  KAPAT</color>";
            list = Label(root.transform, 22, TextAnchor.UpperLeft, new Vector2(50, 150), new Vector2(-50, 200));
            status = Label(root.transform, 20, TextAnchor.LowerLeft, new Vector2(50, 0), new Vector2(-50, 130));
            status.color = new Color(1f, 0.68f, 0.32f);

            GameObject cl = Box(root.transform, "Kapat", new Vector2(1, 0), new Vector2(-50, 40), new Vector2(220, 52), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(1, 0));
            Button cb = cl.AddComponent<Button>();
            Tint(cb);
            cb.onClick.AddListener(() => root.SetActive(false));
            Label(cl.transform, 18, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero).text = "KAPAT  ›";
            GameObject rf = Box(root.transform, "Yenile", new Vector2(0, 0), new Vector2(50, 40), new Vector2(200, 52), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(0, 0));
            Button rb = rf.AddComponent<Button>();
            Tint(rb);
            rb.onClick.AddListener(Load);
            Label(rf.transform, 18, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero).text = "YENİLE";

            root.SetActive(false);
            openButton.SetActive(false);
        }

        void LateUpdate()
        {
            if (!root.activeSelf) return;
            title.text = $"<color=#3DD4BF>ARGOS  ·  SEZON {Season}  ·  bitiş {SeasonEnd:dd.MM.yyyy}</color>";
        }

        GameObject Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Vector2? pivot = null)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            g.AddComponent<Image>().color = color;
            return g;
        }

        static void Bar(Transform parent, Color c)
        {
            GameObject g = new GameObject("Vurgu");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f);
            r.sizeDelta = new Vector2(4, 0);
            Image i = g.AddComponent<Image>();
            i.color = c;
            i.raycastTarget = false;
        }

        static void Tint(Button b)
        {
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
        }

        /// <summary>Ebeveyni dolduran yazı; offMin = (sol, alt), offMax = (−sağ, −üst) yerine kolaylık: (sol, üst) / (−sağ, alt).</summary>
        Text Label(Transform parent, int size, TextAnchor align, Vector2 leftTop, Vector2 rightBottom)
        {
            GameObject g = new GameObject("Yazı");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(leftTop.x, rightBottom.y);
            r.offsetMax = new Vector2(rightBottom.x, -leftTop.y);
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
