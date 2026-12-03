// ============================================================================
// İZ · IZRoomGallery.cs
// Mekanik: Topluluk oda galerisi: düzenler paylaşılır, yüklenir, beğenilir; her hafta 'HAFTANIN
//          ODASI' seçilir.
// Neden:   Sunucu kodu yazmadan (Leaderboards metadata ile) topluluk içeriği sunmak için.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Topluluk oda galerisi: oyuncular oda editöründeki düzenlerini paylaşır, diğerleri listeden seçip yükler
    /// ve beğenir. Her hafta galeriden bir oda "HAFTANIN ODASI" seçilir (en çok beğenilen, eşitse en yeni).
    /// Sunucu kodu gerekmez: Unity Leaderboards'ın not alanı (metadata) taşıyıcı olarak kullanılır.
    ///  • Galeri:   Unity Cloud › Leaderboards › "iz_oda_galeri"  (Descending, Keep latest, sıfırlama yok)
    ///  • Beğeni:   Unity Cloud › Leaderboards › "iz_oda_begeni"  (Descending, Keep latest, sıfırlama yok)
    /// Oda editöründeki "TOPLULUK GALERİSİ" butonundan açılır. Kendi kendine kurulur.
    /// </summary>
    public class IZRoomGallery : MonoBehaviour
    {
        public const string GalleryId = "iz_oda_galeri";
        public const string LikesId = "iz_oda_begeni";

        [Serializable] class Meta { public string c; public string n; public string d; }
        [Serializable] class LikeMeta { public string p; }

        class Room { public string playerId, author, code, date; public double time; public int likes; }

        static IZRoomGallery instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;
        public static void Open() { if (instance != null) { instance.root.SetActive(true); instance.Load(); } }

        readonly List<Room> rooms = new List<Room>();
        GameObject root, menuButton;
        Text status, weekly;
        readonly List<GameObject> rows = new List<GameObject>();
        Transform listParent;
        Font font;
        bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZRoomGallery");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZRoomGallery>();
        }

        void Awake() { Build(); }

        void Update()
        {
            // ana menüde: ODA butonunun solunda GALERİ
            IZMenu m0 = IZMenu.Instance;
            bool showBtn = m0 != null && m0.SideButtonsVisible && !IZStory.IsOpen;
            if (menuButton.activeSelf != showBtn) menuButton.SetActive(showBtn);
            if (showBtn && m0.eyebrowText != null)
            {
                Text bt = menuButton.GetComponentInChildren<Text>();
                if (bt != null && bt.font != m0.eyebrowText.font) bt.font = m0.eyebrowText.font;
            }
            if (!root.activeSelf) return;
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) root.SetActive(false);
            if (IZMenu.Instance == null) root.SetActive(false);
            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && status.font != f) foreach (Text t in root.GetComponentsInChildren<Text>(true)) t.font = f;
        }

        // ───────────── sunucu ─────────────

        async void Publish()
        {
            string code = IZRoomEditor.CurrentCode;
            if (busy) return;
            if (string.IsNullOrEmpty(code) || IZRoomEditor.Decode(code) == null) { status.text = "Önce editörde bir düzen kur."; return; }
            busy = true;
            status.text = "Galeriye gönderiliyor...";
            try
            {
                await IZNet.EnsureServices();
                string name = AuthenticationService.Instance.PlayerName;
                if (string.IsNullOrEmpty(name)) name = "Denek";
                Meta m = new Meta { c = code, n = name, d = DateTime.Now.ToString("dd.MM.yyyy") };
                double minutes = Math.Floor((DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalMinutes);
                await LeaderboardsService.Instance.AddPlayerScoreAsync(GalleryId, minutes,
                    new AddPlayerScoreOptions { Metadata = new Dictionary<string, string> { { "c", m.c }, { "n", m.n }, { "d", m.d } } });
                status.text = "Odan galeride. Her oyuncunun bir odası olur; yenisini gönderirsen eskisinin yerine geçer.";
                busy = false;
                Load();
                return;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[İZ Galeri] Gönderilemedi: " + e.Message);
                status.text = "Gönderilemedi. İnternet ya da Unity Cloud'daki \"" + GalleryId + "\" sıralaması açık mı?";
            }
            busy = false;
        }

        async void Like(Room r)
        {
            if (busy) return;
            busy = true;
            try
            {
                await IZNet.EnsureServices();
                if (r.playerId == AuthenticationService.Instance.PlayerId) { status.text = "Kendi odanı beğenemezsin."; busy = false; return; }
                // her oyuncunun tek beğenisi var (son beğendiği oda sayılır)
                await LeaderboardsService.Instance.AddPlayerScoreAsync(LikesId, 1,
                    new AddPlayerScoreOptions { Metadata = new Dictionary<string, string> { { "p", r.playerId } } });
                status.text = r.author + " adlı oyuncunun odasını beğendin. Her oyuncunun tek beğeni hakkı var.";
                busy = false;
                Load();
                return;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[İZ Galeri] Beğenilemedi: " + e.Message);
                status.text = "Beğenilemedi. Unity Cloud'daki \"" + LikesId + "\" sıralaması açık mı?";
            }
            busy = false;
        }

        async void Load()
        {
            if (busy) return;
            busy = true;
            status.text = "Galeri yükleniyor...";
            rooms.Clear();
            try
            {
                await IZNet.EnsureServices();
                LeaderboardScoresPage page = await LeaderboardsService.Instance.GetScoresAsync(GalleryId, new GetScoresOptions { Limit = 30, IncludeMetadata = true });
                foreach (LeaderboardEntry e in page.Results)
                {
                    Meta m = Parse<Meta>(e.Metadata);
                    if (m == null || string.IsNullOrEmpty(m.c)) continue;
                    rooms.Add(new Room { playerId = e.PlayerId, author = string.IsNullOrEmpty(m.n) ? "Denek" : m.n, code = m.c, date = m.d, time = e.Score });
                }
                // beğeniler (galeri yoksa bile liste gösterilsin)
                try
                {
                    LeaderboardScoresPage likes = await LeaderboardsService.Instance.GetScoresAsync(LikesId, new GetScoresOptions { Limit = 200, IncludeMetadata = true });
                    Dictionary<string, int> count = new Dictionary<string, int>();
                    foreach (LeaderboardEntry e in likes.Results)
                    {
                        LikeMeta lm = Parse<LikeMeta>(e.Metadata);
                        if (lm != null && !string.IsNullOrEmpty(lm.p)) count[lm.p] = count.TryGetValue(lm.p, out int n) ? n + 1 : 1;
                    }
                    foreach (Room r in rooms) r.likes = count.TryGetValue(r.playerId, out int n) ? n : 0;
                }
                catch (Exception) { }
                status.text = rooms.Count == 0 ? "Galeri boş. İlk odayı sen gönder." : "Bir odaya tıkla: editöre yüklenir. ♥ ile beğen.";
            }
            catch (Exception e)
            {
                Debug.LogWarning("[İZ Galeri] Yüklenemedi: " + e.Message);
                status.text = "Galeriye ulaşılamadı. İnternet ya da Unity Cloud'daki \"" + GalleryId + "\" sıralaması açık mı?";
            }
            busy = false;
            Draw();
        }

        static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); } catch (Exception) { return null; }
        }

        /// <summary>Haftanın odası: en çok beğenilen (eşitse en yeni).</summary>
        Room WeeklyPick()
        {
            Room best = null;
            foreach (Room r in rooms)
                if (best == null || r.likes > best.likes || (r.likes == best.likes && r.time > best.time)) best = r;
            return best;
        }

        // ───────────── arayüz ─────────────

        void Draw()
        {
            foreach (GameObject g in rows) Destroy(g);
            rows.Clear();
            Room pick = WeeklyPick();
            weekly.text = pick != null
                ? $"<color=#FFAD52>HAFTANIN ODASI</color>   {pick.author}   ·   ♥ {pick.likes}"
                : "<color=#FFAD52>HAFTANIN ODASI</color>   —";
            rooms.Sort((a, b) => b.likes != a.likes ? b.likes.CompareTo(a.likes) : b.time.CompareTo(a.time));
            for (int i = 0; i < rooms.Count && i < 10; i++)
            {
                Room r = rooms[i];
                float y = -i * 52;
                GameObject row = Btn(listParent, new Vector2(0, 1), new Vector2(0, y), new Vector2(980, 46), new Vector2(0, 1),
                    $"{(r == pick ? "<color=#FFAD52>★</color> " : "   ")}{r.author}   <color=#7d8a88>·  {r.date}</color>", () =>
                    {
                        if (IZRoomEditor.LoadCode(r.code))
                        {
                            root.SetActive(false);
                            if (!IZRoomEditor.IsOpen) IZRoomEditor.Open(); // menüden açıldıysa editörü göster: oradan "kullan" denir
                        }
                    }, TextAnchor.MiddleLeft);
                rows.Add(row);
                GameObject like = Btn(listParent, new Vector2(0, 1), new Vector2(1000, y), new Vector2(160, 46), new Vector2(0, 1), $"♥ {r.likes}", () => Like(r), TextAnchor.MiddleCenter);
                rows.Add(like);
            }
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZRoomGalleryCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 98; // oda editörünün (97) üstünde
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            menuButton = Btn(c.transform, new Vector2(1, 1), new Vector2(-380, -292), new Vector2(200, 48), new Vector2(1, 1), "<color=#B98CFF>GALERİ  ›</color>", Open, TextAnchor.MiddleCenter);
            menuButton.SetActive(false);

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 900), new Color(0.03f, 0.055f, 0.065f, 1f), new Vector2(0.5f, 0.5f));
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(800, 26), new Vector2(0, 0.5f)).text = "<color=#B98CFF>ARGOS  ·  DENEKLERİN TASARLADIĞI ODALAR</color>";
            Txt(root.transform, 40, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -82), new Vector2(800, 56), new Vector2(0, 0.5f)).text = "TOPLULUK GALERİSİ";
            Txt(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -40), new Vector2(400, 26), new Vector2(1, 0.5f)).text = "<color=#7d8a88>ESC  ·  KAPAT</color>";
            weekly = Txt(root.transform, 22, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -140), new Vector2(1200, 30), new Vector2(0, 0.5f));

            GameObject lp = new GameObject("Liste", typeof(RectTransform));
            lp.transform.SetParent(root.transform, false);
            RectTransform lr = (RectTransform)lp.transform;
            lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0, 1);
            lr.anchoredPosition = new Vector2(50, -180);
            lr.sizeDelta = new Vector2(1200, 540);
            listParent = lp.transform;

            status = Txt(root.transform, 17, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(50, 110), new Vector2(1200, 40), new Vector2(0, 0.5f));
            status.color = new Color(1f, 0.68f, 0.32f);
            Btn(root.transform, new Vector2(0, 0), new Vector2(50, 36), new Vector2(360, 52), new Vector2(0, 0), "ODAMI GALERİYE GÖNDER", Publish, TextAnchor.MiddleCenter);
            Btn(root.transform, new Vector2(0, 0), new Vector2(430, 36), new Vector2(200, 52), new Vector2(0, 0), "YENİLE", Load, TextAnchor.MiddleCenter);
            Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false), TextAnchor.MiddleCenter);
            root.SetActive(false);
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

        GameObject Btn(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, Action click, TextAnchor align)
        {
            GameObject g = Box(parent, anchor, pos, size, new Color(0.09f, 0.15f, 0.17f, 1f), pivot);
            Button b = g.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            b.onClick.AddListener(() => click());
            Text t = Txt(g.transform, 19, align, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(40, 0), new Vector2(0.5f, 0.5f));
            t.text = label;
            if (font != null && IZMenu.Instance != null && IZMenu.Instance.eyebrowText != null) t.font = IZMenu.Instance.eyebrowText.font;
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
