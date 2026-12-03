// ============================================================================
// İZ · IZRoomEditor.cs
// Mekanik: Oda editörü: oyuncu kuşbakışı ızgaraya dolap, cam bölme, kabin yerleştirir; düzeni kısa
//          bir kodla paylaşır.
// Neden:   Oyunculara kendi odalarını tasarlatarak tekrar oynanabilirliği artırmak; engeller bot ve
//          kurallarca da tanınır.
// ============================================================================

using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Oda editörü: oyuncu odanın kuşbakışı ızgarasına dolap, cam bölme ve kabin yerleştirir, düzeni
    /// kısa bir kodla paylaşır. "Bu düzeni kullan" açıkken odayı kuranın düzeni maçta herkeste aynı kurulur
    /// (engeller kaçanı durdurur, tuzak kuralları ve bot da onları tanır).
    /// KURALLAR panelindeki "ODA EDİTÖRÜ" butonundan açılır. Kendi kendine kurulur.
    /// </summary>
    public class IZRoomEditor : MonoBehaviour
    {
        public const int W = 14, H = 9;
        static readonly string[] PieceNames = { "BOŞ", "DOLAP", "CAM", "KABİN" };
        static readonly Color[] PieceCols = { new Color(0.1f, 0.14f, 0.16f), new Color(0.55f, 0.42f, 0.28f), new Color(0.45f, 0.75f, 0.85f), new Color(0.35f, 0.4f, 0.45f) };
        const string PrefCode = "IZ_OdaDuzeni", PrefOn = "IZ_OdaDuzeniAcik", MsgName = "IZ_ODA_DUZENI";

        public static bool Enabled { get => PlayerPrefs.GetInt(PrefOn, 0) == 1; set { PlayerPrefs.SetInt(PrefOn, value ? 1 : 0); PlayerPrefs.Save(); } }
        public static string SavedCode { get => PlayerPrefs.GetString(PrefCode, ""); set { PlayerPrefs.SetString(PrefCode, value); PlayerPrefs.Save(); } }

        /// <summary>Bu maçta kurulacak düzen (null = yok). Odayı kuran belirler.</summary>
        public static byte[] Active { get; private set; }

        static IZRoomEditor instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;
        public static void Open() { if (instance != null) { instance.root.SetActive(true); instance.Refresh(); } }
        /// <summary>Editördeki düzenin kodu (galeriye göndermek için).</summary>
        public static string CurrentCode => instance != null ? Encode(instance.cells) : "";
        /// <summary>Galeriden seçilen düzeni editöre yükle.</summary>
        public static bool LoadCode(string code)
        {
            byte[] d = Decode(code);
            if (instance == null || d == null) return false;
            Array.Copy(d, instance.cells, instance.cells.Length);
            SavedCode = Encode(instance.cells);
            instance.status.text = "Galeriden düzen yüklendi.";
            instance.Refresh();
            return true;
        }

        readonly byte[] cells = new byte[W * H];
        int brush = 1;
        GameObject root;
        readonly Image[] cellImgs = new Image[W * H];
        readonly Text[] cellTxt = new Text[W * H];
        readonly Image[] brushImgs = new Image[4];
        Text useText, status;
        Font font;
        NetworkManager hooked;
        IZRound builtFor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Active = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZRoomEditor");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZRoomEditor>();
        }

        void Awake()
        {
            byte[] saved = Decode(SavedCode);
            if (saved != null) Array.Copy(saved, cells, cells.Length);
            Build();
        }

        void OnDestroy() { Unhook(); }

        // ───────────── kod ─────────────

        public static string Encode(byte[] c)
        {
            byte[] packed = new byte[(c.Length + 3) / 4];
            for (int i = 0; i < c.Length; i++) packed[i / 4] |= (byte)((c[i] & 3) << ((i % 4) * 2));
            return Convert.ToBase64String(packed).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static byte[] Decode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            try
            {
                string s = code.Trim().Replace('-', '+').Replace('_', '/');
                while (s.Length % 4 != 0) s += "=";
                byte[] packed = Convert.FromBase64String(s);
                if (packed.Length != (W * H + 3) / 4) return null;
                byte[] c = new byte[W * H];
                for (int i = 0; i < c.Length; i++) c[i] = (byte)((packed[i / 4] >> ((i % 4) * 2)) & 3);
                return c;
            }
            catch (Exception) { return null; }
        }

        static bool Empty(byte[] c) { foreach (byte b in c) if (b != 0) return false; return true; }

        // ───────────── ağ ─────────────

        void HookNetwork()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == hooked) return;
            Unhook();
            hooked = nm;
            if (nm == null) return;
            nm.OnServerStarted += OnServerStarted;
            nm.OnClientStarted += OnClientStarted;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientStopped += OnStopped;
        }

        void Unhook()
        {
            if (hooked == null) return;
            hooked.OnServerStarted -= OnServerStarted;
            hooked.OnClientStarted -= OnClientStarted;
            hooked.OnClientConnectedCallback -= OnClientConnected;
            hooked.OnClientStopped -= OnStopped;
            hooked = null;
        }

        void OnServerStarted() { Active = Enabled && !IZRound.DailyMode && !Empty(cells) ? (byte[])cells.Clone() : null; }

        void OnClientStarted()
        {
            if (hooked == null || hooked.IsServer || hooked.CustomMessagingManager == null) return;
            Active = null;
            hooked.CustomMessagingManager.UnregisterNamedMessageHandler(MsgName);
            hooked.CustomMessagingManager.RegisterNamedMessageHandler(MsgName, (sender, reader) =>
            {
                reader.ReadValueSafe(out string code);
                Active = Decode(code);
            });
        }

        void OnClientConnected(ulong id)
        {
            if (hooked == null || !hooked.IsServer || id == NetworkManager.ServerClientId) return;
            string code = Active != null ? Encode(Active) : "";
            using (FastBufferWriter w = new FastBufferWriter(256, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(code);
                hooked.CustomMessagingManager.SendNamedMessage(MsgName, id, w, NetworkDelivery.Reliable);
            }
        }

        void OnStopped(bool wasHost) { Active = null; builtFor = null; }

        // ───────────── oyunda kur ─────────────

        void Update()
        {
            HookNetwork();
            IZRound r = IZRound.Instance;
            if (r != null && r.IsSpawned && r != builtFor && r.Room != null)
            {
                builtFor = r;
                if (Active != null) BuildInGame(r.Room, Active);
            }
            if (root.activeSelf)
            {
                UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame) root.SetActive(false);
                IZMenu menu = IZMenu.Instance;
                if (menu == null) root.SetActive(false);
                Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
                if (f != null && status.font != f) foreach (Text t in root.GetComponentsInChildren<Text>(true)) t.font = f;
            }
        }

        static void BuildInGame(IZRoom room, byte[] c)
        {
            Bounds b = room.bounds;
            float cw = b.size.x / W, ch = b.size.z / H;
            Material mat = null;
            foreach (Renderer rend in room.GetComponentsInChildren<Renderer>())
                if (rend.sharedMaterial != null && !(rend is ParticleSystemRenderer)) { mat = rend.sharedMaterial; break; }

            Transform parent = new GameObject("IZ Oyuncu Düzeni").transform;
            System.Collections.Generic.List<Collider> list = new System.Collections.Generic.List<Collider>();
            if (room.blockers != null) list.AddRange(room.blockers);

            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    int v = c[j * W + i];
                    if (v == 0) continue;
                    Vector3 p = new Vector3(b.min.x + (i + 0.5f) * cw, room.floorY, b.min.z + (j + 0.5f) * ch);
                    if (TooClose(room, p)) continue; // başlangıç, çıkış ve kartların önü hep açık kalır
                    Vector3 size = v == 1 ? new Vector3(cw * 0.9f, 2.0f, ch * 0.45f)
                                 : v == 2 ? new Vector3(cw * 0.98f, 2.2f, 0.1f)
                                 : new Vector3(cw * 0.8f, 1.6f, ch * 0.8f);
                    GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = PieceNames[v];
                    g.transform.SetParent(parent, false);
                    g.transform.position = p + Vector3.up * size.y * 0.5f;
                    g.transform.localScale = size;
                    Renderer rr = g.GetComponent<Renderer>();
                    if (mat != null) rr.sharedMaterial = mat;
                    MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_BaseColor", PieceCols[v]);
                    mpb.SetColor("_Color", PieceCols[v]);
                    rr.SetPropertyBlock(mpb);
                    list.Add(g.GetComponent<Collider>());
                }
            room.blockers = list.ToArray();
        }

        static bool TooClose(IZRoom room, Vector3 p)
        {
            const float r = 1.4f;
            if (room.spawnPoint != null && Flat(room.spawnPoint.position, p) < r) return true;
            if (room.exitPoint != null && Flat(room.exitPoint.position, p) < r) return true;
            if (room.cardStations != null)
                foreach (Transform t in room.cardStations) if (t != null && Flat(t.position, p) < r) return true;
            return false;
        }

        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        // ───────────── editör arayüzü ─────────────

        void Paint(int k)
        {
            cells[k] = (byte)(cells[k] == brush ? 0 : brush);
            SavedCode = Encode(cells);
            Refresh();
        }

        void Refresh()
        {
            for (int k = 0; k < cells.Length; k++)
            {
                cellImgs[k].color = PieceCols[cells[k]];
                cellTxt[k].text = cells[k] == 0 ? "" : PieceNames[cells[k]].Substring(0, 1);
            }
            for (int i = 0; i < 4; i++) brushImgs[i].color = i == brush ? new Color(0.72f, 0.55f, 1f) : new Color(0.09f, 0.15f, 0.17f, 1f);
            useText.text = "BU DÜZENİ KULLAN  ·  " + (Enabled ? "AÇIK" : "KAPALI");
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZRoomEditorCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 97;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 960), new Color(0.03f, 0.055f, 0.065f, 0.99f), new Vector2(0.5f, 0.5f));
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(900, 26), new Vector2(0, 0.5f)).text = "<color=#B98CFF>ARGOS  ·  ODA PLANI</color>";
            Txt(root.transform, 40, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -82), new Vector2(900, 56), new Vector2(0, 0.5f)).text = "ODA EDİTÖRÜ";
            Txt(root.transform, 15, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-50, -40), new Vector2(500, 26), new Vector2(1, 0.5f)).text = "<color=#7d8a88>ESC  ·  KAPAT</color>";

            // ızgara (kuşbakışı, üst = odanın uzak duvarı)
            const float cell = 62f;
            GameObject grid = Box(root.transform, new Vector2(0, 1), new Vector2(50, -130), new Vector2(W * cell + 4, H * cell + 4), new Color(0.2f, 0.27f, 0.3f), new Vector2(0, 1));
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    int k = j * W + i;
                    GameObject g = Box(grid.transform, new Vector2(0, 0), new Vector2(2 + i * cell, 2 + j * cell), new Vector2(cell - 3, cell - 3), PieceCols[0], new Vector2(0, 0));
                    cellImgs[k] = g.GetComponent<Image>();
                    Button b = g.AddComponent<Button>();
                    b.transition = Selectable.Transition.None;
                    b.onClick.AddListener(() => Paint(k));
                    cellTxt[k] = Txt(g.transform, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cell, cell), new Vector2(0.5f, 0.5f));
                    cellTxt[k].color = new Color(0.05f, 0.07f, 0.08f);
                }

            // sağ sütun: fırça, kod, kullan
            float x = 50 + W * cell + 40;
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(x, -140), new Vector2(400, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>PARÇA</color>";
            for (int i = 0; i < 4; i++)
            {
                int bi = i;
                GameObject g = Btn(root.transform, new Vector2(0, 1), new Vector2(x, -170 - i * 58), new Vector2(380, 50), new Vector2(0, 1), PieceNames[i], () => { brush = bi; Refresh(); });
                brushImgs[i] = g.GetComponent<Image>();
            }
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(x, -420), new Vector2(400, 26), new Vector2(0, 0.5f)).text = "<color=#FFAD52>PAYLAŞ</color>";
            Btn(root.transform, new Vector2(0, 1), new Vector2(x, -450), new Vector2(380, 50), new Vector2(0, 1), "KODU KOPYALA", () =>
            {
                GUIUtility.systemCopyBuffer = Encode(cells);
                status.text = "Kod kopyalandı. Arkadaşın YAPIŞTIR'a bassın.";
            });
            Btn(root.transform, new Vector2(0, 1), new Vector2(x, -508), new Vector2(380, 50), new Vector2(0, 1), "KODU YAPIŞTIR", () =>
            {
                byte[] d = Decode(GUIUtility.systemCopyBuffer);
                if (d == null) { status.text = "Panodaki yazı bir oda kodu değil."; return; }
                Array.Copy(d, cells, cells.Length);
                SavedCode = Encode(cells);
                status.text = "Düzen yüklendi.";
                Refresh();
            });
            Btn(root.transform, new Vector2(0, 1), new Vector2(x, -566), new Vector2(380, 50), new Vector2(0, 1), "TEMİZLE", () =>
            {
                Array.Clear(cells, 0, cells.Length);
                SavedCode = "";
                Refresh();
            });
            useText = Btn(root.transform, new Vector2(0, 1), new Vector2(x, -650), new Vector2(380, 56), new Vector2(0, 1), "", () => { Enabled = !Enabled; Refresh(); }).GetComponentInChildren<Text>();
            Btn(root.transform, new Vector2(0, 1), new Vector2(x, -726), new Vector2(380, 50), new Vector2(0, 1), "<color=#B98CFF>TOPLULUK GALERİSİ  ›</color>", () => IZRoomGallery.Open());
            status = Txt(root.transform, 16, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(x, -786), new Vector2(390, 60), new Vector2(0, 1));
            status.color = new Color(1f, 0.68f, 0.32f);
            status.horizontalOverflow = HorizontalWrapMode.Wrap;

            Txt(root.transform, 15, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(50, 120), new Vector2(W * cell, 60), new Vector2(0, 0)).text =
                "<color=#7d8a88>Önce parçayı seç, sonra kareye tıkla (aynı parçaya tekrar tıklamak siler). Üst kenar odanın uzak duvarı.\n" +
                "Başlangıç, çıkış ve kart istasyonlarının dibine konan parçalar oyunda kendiliğinden kalkar. Odayı kuranın düzeni geçerli; boş Deney Odası ile en iyi çalışır.</color>";
            Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false));

            root.SetActive(false);
            Refresh();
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
