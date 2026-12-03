// ============================================================================
// İZ · IZDaily.cs
// Mekanik: Günlük meydan okuma: her gün herkese aynı oda ve tuzak düzeni; günde 3 hak, en iyi süre
//          sıralamaya gider.
// Neden:   Herkesin aynı bulmacada yarışması ve her gün geri dönmesi için.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Günlük meydan okuma: her gün (UTC) herkese aynı oda ve aynı tuzak düzeni (tarih tohumlu, IZBot.PlaceDaily).
    /// Tek koşu, sen kaçarsın; günde 3 hak, en iyi kaçış süren "iz_gunluk" sıralamasına gider (düşük süre önde).
    /// Özel kurallar, haftanın deneyi ve oda editörü bu modda kapalı. Profil puanını etkilemez.
    /// Menüde sol sütunda "GÜNLÜK" butonu. Kendi kendine kurulur.
    /// </summary>
    public class IZDaily : MonoBehaviour
    {
        public const string LeaderboardId = "iz_gunluk";
        const int AttemptsPerDay = 3;

        static IZDaily instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;

        static DateTime Today => DateTime.UtcNow.Date;
        static string DayKey => Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        /// <summary>Bugünün tohumu: herkeste aynı.</summary>
        public static int Seed => int.Parse(DayKey, CultureInfo.InvariantCulture);
        static int DayNumber => (int)(Today - new DateTime(2026, 1, 1)).TotalDays;

        static int Used { get => PlayerPrefs.GetInt("IZ_Gunluk_Hak_" + DayKey, 0); set { PlayerPrefs.SetInt("IZ_Gunluk_Hak_" + DayKey, value); PlayerPrefs.Save(); } }
        static int BestMs { get => PlayerPrefs.GetInt("IZ_Gunluk_En_" + DayKey, 0); set { PlayerPrefs.SetInt("IZ_Gunluk_En_" + DayKey, value); PlayerPrefs.Save(); } }

        /// <summary>Bugünün odası: kurulu odalar arasından güne göre döner.</summary>
        static int TodayRoom
        {
            get
            {
                List<int> rooms = new List<int>();
                for (int i = 0; i < IZNet.RoomScenes.Length; i++) if (IZNet.RoomAvailable(i)) rooms.Add(i);
                return rooms.Count == 0 ? 0 : rooms[DayNumber % rooms.Count];
            }
        }

        GameObject menuButton, root, startButton;
        Text header, info, status, list, startLabel, hud;
        Font font;
        IZPhase lastPhase = IZPhase.Waiting;
        float hudUntil;
        bool loading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZDaily");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZDaily>();
        }

        void Awake() { Build(); }

        void Update()
        {
            IZMenu menu = IZMenu.Instance;
            bool show = menu != null && menu.SideButtonsVisible;
            if (menuButton.activeSelf != show) menuButton.SetActive(show);
            if (root.activeSelf && (menu == null || !menu.MenuVisible)) root.SetActive(false);
            Keyboard kb = Keyboard.current;
            if (root.activeSelf && kb != null && kb.escapeKey.wasPressedThisFrame) root.SetActive(false);

            WatchRound();
            if (hud.enabled && Time.unscaledTime > hudUntil) hud.enabled = false;

            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && header.font != f) foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;
        }

        // ───────────── oyun içi: hak düş, süreyi kaydet ─────────────

        void WatchRound()
        {
            IZRound r = IZRound.Instance;
            IZPhase phase = r != null && r.IsSpawned && IZRound.DailyMode ? r.CurrentPhase : IZPhase.Waiting;
            if (phase == lastPhase) return;
            IZPhase was = lastPhase;
            lastPhase = phase;
            if (phase == IZPhase.Run) Used = Used + 1; // koşu başladıysa hak gitti (yarıda çıkmak geri vermez)
            if (phase == IZPhase.Result && was == IZPhase.Run)
            {
                if ((IZResult)r.Result.Value != IZResult.Escaped)
                {
                    Hud("<color=#FFAD52>GÜNLÜK</color>  ·  kaçamadın  ·  " + Left() + " hak kaldı", 6f);
                    return;
                }
                int ms = Mathf.RoundToInt(r.RunTime.Value * 1000f);
                int best = BestMs;
                if (best == 0 || ms < best)
                {
                    BestMs = ms;
                    Submit(ms);
                    Hud("<color=#FFAD52>GÜNLÜK</color>  ·  <color=#3DD4BF>bugünkü en iyin  " + Sec(ms) + "</color>  ·  sıralamaya gönderildi", 6f);
                }
                else Hud("<color=#FFAD52>GÜNLÜK</color>  ·  " + Sec(ms) + "  ·  bugünkü en iyin " + Sec(best), 6f);
            }
        }

        static int Left() => Mathf.Max(0, AttemptsPerDay - Used);
        static string Sec(int ms) => (ms / 1000f).ToString("0.00", CultureInfo.InvariantCulture) + " sn";

        void Hud(string text, float seconds)
        {
            hud.text = text;
            hud.enabled = true;
            hudUntil = Time.unscaledTime + seconds;
        }

        // ───────────── başlat ─────────────

        void StartDaily()
        {
            if (Left() <= 0 || IZNet.Instance == null) return;
            root.SetActive(false);
            IZRound.PendingMatchRounds = 1;
            IZRound.DailyMode = true;
            IZNet.ForcedRoom = TodayRoom;
            IZNet.Instance.HostSolo();
            if (!IZRound.SoloMode) { IZRound.DailyMode = false; IZNet.ForcedRoom = -1; } // başlatılamadı
        }

        // ───────────── sıralama ─────────────

        async void Submit(int ms)
        {
            try
            {
                await IZNet.EnsureServices();
                await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardId, ms);
            }
            catch (Exception e) { Debug.LogWarning("[İZ Günlük] Süre gönderilemedi: " + e.Message); }
        }

        async void Load()
        {
            if (loading) return;
            loading = true;
            list.text = "<color=#73878B>Sıralama yükleniyor...</color>";
            try
            {
                await IZNet.EnsureServices();
                LeaderboardScoresPage page = await LeaderboardsService.Instance.GetScoresAsync(LeaderboardId, new GetScoresOptions { Limit = 10 });
                LeaderboardEntry me = null;
                try { me = await LeaderboardsService.Instance.GetPlayerScoreAsync(LeaderboardId); } catch (Exception) { }
                string myId = AuthenticationService.Instance.PlayerId;
                StringBuilder sb = new StringBuilder();
                if (page.Results == null || page.Results.Count == 0) sb.Append("<color=#73878B>Bugün henüz kimse kaçmadı. İlk sen ol.</color>\n");
                else
                    foreach (LeaderboardEntry e in page.Results)
                    {
                        string line = $"{e.Rank + 1,3}.   {Short(e.PlayerName),-22}  {Sec((int)e.Score)}";
                        sb.Append(e.PlayerId == myId ? "<color=#3DD4BF>" + line + "   ‹ SEN</color>\n" : line + "\n");
                    }
                if (me != null) sb.Append("\n<color=#3DD4BF>SENİN SIRAN  #" + (me.Rank + 1) + "   ·   " + Sec((int)me.Score) + "</color>");
                list.text = sb.ToString();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[İZ Günlük] Liste alınamadı: " + e.Message);
                list.text = "<color=#73878B>Sıralamaya ulaşılamadı. İnternet ya da Unity Cloud'da \"" + LeaderboardId + "\" sıralaması açık mı?</color>";
            }
            finally { loading = false; }
        }

        static string Short(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Denek";
            int hash = name.LastIndexOf('#');
            if (hash > 0) name = name.Substring(0, hash);
            return name.Length > 20 ? name.Substring(0, 20) : name;
        }

        // ───────────── panel ─────────────

        void Refresh()
        {
            header.text = "<color=#FFAD52>ARGOS  ·  GÜNLÜK DENEY  ·  " + Today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) + "</color>";
            info.text =
                "Bugünün odası: <color=#3DD4BF>" + IZNet.RoomName(TodayRoom) + "</color>\n" +
                "Herkes aynı odada, aynı tuzak düzenine karşı tek koşu yapar. Tuzakları göremezsin; nabzını dinle.\n" +
                "Günde " + AttemptsPerDay + " hak. En iyi kaçış süren sıralamaya gider; düşük süre önde.\n" +
                "<color=#7d8a88>Özel kurallar, haftanın deneyi ve oda editörü bu modda kapalı. Profil puanını etkilemez. Gün UTC'ye göre döner.</color>";
            int best = BestMs;
            status.text = "Bugün  " + Used + " / " + AttemptsPerDay + " hak kullandın" + (best > 0 ? "   ·   en iyin  " + Sec(best) : "");
            bool can = Left() > 0;
            startButton.GetComponent<Button>().interactable = can;
            startLabel.text = can ? "KOŞUYA BAŞLA  ›" : "YARIN YENİ ODA";
            Load();
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZDailyCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 93;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // menü: sol sütun, TURNUVA'nın altı
            menuButton = Btn(c.transform, new Vector2(1, 1), new Vector2(-380, -408), new Vector2(200, 48), new Vector2(1, 1), "<color=#FFAD52>GÜNLÜK  ›</color>", () => { root.SetActive(true); Refresh(); }, out _);
            menuButton.SetActive(false);

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 900), new Color(0.03f, 0.055f, 0.065f, 1f), new Vector2(0.5f, 0.5f));
            header = Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(900, 26), new Vector2(0, 0.5f));
            Txt(root.transform, 42, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -84), new Vector2(900, 56), new Vector2(0, 0.5f)).text = "GÜNLÜK MEYDAN OKUMA";
            Txt(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -40), new Vector2(300, 26), new Vector2(1, 0.5f)).text = "<color=#7d8a88>ESC  ·  KAPAT</color>";

            // sol: bilgi + başlat
            info = Txt(root.transform, 20, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(50, -150), new Vector2(600, 300), new Vector2(0, 1));
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.lineSpacing = 1.3f;
            status = Txt(root.transform, 20, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -480), new Vector2(600, 30), new Vector2(0, 0.5f));
            status.color = new Color(0.24f, 0.83f, 0.75f);
            startButton = Btn(root.transform, new Vector2(0, 1), new Vector2(50, -530), new Vector2(360, 60), new Vector2(0, 1), "", StartDaily, out startLabel);

            // sağ: bugünün sıralaması
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(720, -150), new Vector2(630, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>BUGÜNÜN SIRALAMASI</color>";
            list = Txt(root.transform, 19, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(720, -180), new Vector2(630, 560), new Vector2(0, 1));
            list.lineSpacing = 1.35f;

            Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false), out _);
            root.SetActive(false);

            // oyun içi bilgi (süre/aşama/puan satırının altı)
            hud = Txt(c.transform, 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(1200, 40), new Vector2(0.5f, 1));
            hud.enabled = false;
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

        GameObject Btn(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, Action click, out Text text)
        {
            GameObject g = Box(parent, anchor, pos, size, new Color(0.09f, 0.15f, 0.17f, 1f), pivot);
            Button b = g.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            b.onClick.AddListener(() => click());
            text = Txt(g.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            text.text = label;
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
