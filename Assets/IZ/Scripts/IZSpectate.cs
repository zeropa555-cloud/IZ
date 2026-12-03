// ============================================================================
// İZ · IZSpectate.cs
// Mekanik: Seyirci koltuğu: oda koduyla seyirci olarak girilir; odayı yukarıdan, tuzakları ve
//          kaçanı canlı görür (en fazla 8 kişi).
// Neden:   Sınıf turnuvasında ve sunumda maçı herkesin izleyebilmesi için.
// ============================================================================

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Seyirci koltuğu: OYNA panelindeki "İZLE" ile oda koduna/IP'ye seyirci olarak girilir.
    /// Seyirci oynamaz, tuzak kuramaz, maç kaydına girmez; gözetmen gibi odayı yukarıdan, tuzakları ve
    /// kaçanı canlı görür. Maç başlamışken de girebilir (turnuva, sınıfta izleme). Odaya en fazla 8 kişi.
    /// Kendi kendine kurulur.
    /// </summary>
    public class IZSpectate : MonoBehaviour
    {
        const string MsgName = "IZ_SEYIRCI";
        static readonly HashSet<ulong> spectators = new HashSet<ulong>();

        /// <summary>Bu bilgisayar seyirci olarak bağlandı.</summary>
        public static bool Local { get; private set; }

        /// <summary>Sunucuda: bu istemci seyirci mi?</summary>
        public static bool IsSpectator(ulong id) => spectators.Contains(id);

        static IZSpectate instance;
        NetworkManager hooked;
        Button button;
        GameObject banner;
        Text bannerText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Local = false; spectators.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZSpectate");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZSpectate>();
        }

        void Awake() { BuildBanner(); }
        void OnDestroy() { Unhook(); }

        // ───────────── ağ ─────────────

        void HookNetwork()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == hooked) return;
            Unhook();
            hooked = nm;
            if (nm == null) return;
            nm.OnServerStarted += OnServerStarted;
            nm.OnClientConnectedCallback += OnConnected;
            nm.OnClientDisconnectCallback += OnDisconnected;
            nm.OnClientStopped += OnStopped;
        }

        void Unhook()
        {
            if (hooked == null) return;
            hooked.OnServerStarted -= OnServerStarted;
            hooked.OnClientConnectedCallback -= OnConnected;
            hooked.OnClientDisconnectCallback -= OnDisconnected;
            hooked.OnClientStopped -= OnStopped;
            hooked = null;
        }

        void OnServerStarted()
        {
            spectators.Clear();
            Local = false; // odayı kuran hep oyuncudur
            hooked.CustomMessagingManager.UnregisterNamedMessageHandler(MsgName);
            hooked.CustomMessagingManager.RegisterNamedMessageHandler(MsgName, (sender, reader) =>
            {
                spectators.Add(sender);
                if (IZLobby.Instance != null && IZLobby.Instance.IsSpawned) IZLobby.Instance.Recount();
            });
        }

        void OnConnected(ulong id)
        {
            if (hooked == null || hooked.IsServer || id != hooked.LocalClientId || !Local) return;
            using (FastBufferWriter w = new FastBufferWriter(4, Unity.Collections.Allocator.Temp))
                hooked.CustomMessagingManager.SendNamedMessage(MsgName, NetworkManager.ServerClientId, w, NetworkDelivery.Reliable);
        }

        void OnDisconnected(ulong id) { if (hooked != null && hooked.IsServer) spectators.Remove(id); }

        void OnStopped(bool wasHost) { spectators.Clear(); Local = false; }

        /// <summary>Sunucu: yeni gelen oyuncu mu seyirci mi, birkaç saniye bekleyip karar ver.</summary>
        public static void CheckLater(ulong id, bool gameRunning)
        {
            if (instance != null) instance.StartCoroutine(instance.Check(id, gameRunning));
        }

        IEnumerator Check(ulong id, bool gameRunning)
        {
            yield return new WaitForSecondsRealtime(3f);
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || !nm.ConnectedClientsIds.Contains(id) || spectators.Contains(id)) yield break;
            if (gameRunning) { nm.DisconnectClient(id, "Deneme başlamış. Maçı izlemek için İZLE ile gir."); yield break; }
            int players = 0;
            foreach (ulong c in nm.ConnectedClientsIds) if (!spectators.Contains(c)) players++;
            if (players > 4) nm.DisconnectClient(id, "Oda dolu (en fazla 4 oyuncu). İZLE ile seyirci olarak girebilirsin.");
        }

        // ───────────── menü butonu + gösterge ─────────────

        void Update()
        {
            HookNetwork();
            if (button == null) TryAddButton();
            // İZLE'ye basıldı ama bağlantı kurulamadı: seyirci bayrağı kalmasın
            if (Local && (hooked == null || !hooked.IsListening) && !(IZNet.Instance != null && IZNet.Instance.Busy)) Local = false;

            IZRound r = IZRound.Instance;
            bool show = Local && hooked != null && hooked.IsConnectedClient;
            if (banner.activeSelf != show) banner.SetActive(show);
            if (show)
                bannerText.text = r != null && r.IsSpawned
                    ? "<color=#B98CFF>SEYİRCİSİN</color>  ·  iki tarafı da izliyorsun, oyuna karışamazsın"
                    : "<color=#B98CFF>SEYİRCİSİN</color>  ·  maç başlayınca izlemeye geçeceksin";
        }

        void TryAddButton()
        {
            IZMenu menu = IZMenu.Instance;
            if (menu == null || menu.joinButton == null) return;
            Button src = menu.joinButton;
            GameObject go = Instantiate(src.gameObject, src.transform.parent);
            go.name = "Buton İZLE";
            button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() =>
            {
                Local = true;
                src.onClick.Invoke(); // KATIL ile aynı: yazılan koda / IP'ye bağlan
            });
            // OYNA panelinin alt satırı: GERİ ile RASTGELE RAKİP arasında
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(1, 0);
            rt.anchoredPosition = new Vector2(-444, 40);
            rt.sizeDelta = new Vector2(220, 56);
            IZButtonFx fx = go.GetComponent<IZButtonFx>();
            if (fx != null)
            {
                if (fx.label != null) { fx.label.text = "İZLE"; fx.label.fontSize = 22; }
                if (fx.number != null) fx.number.text = "S";
            }
        }

        void BuildBanner()
        {
            GameObject c = new GameObject("IZSpectateCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 88;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;

            banner = new GameObject("SeyirciYazisi");
            banner.transform.SetParent(c.transform, false);
            RectTransform r = banner.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0);
            r.anchoredPosition = new Vector2(0, 60);
            r.sizeDelta = new Vector2(1000, 40);
            bannerText = banner.AddComponent<Text>();
            bannerText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bannerText.fontSize = 20;
            bannerText.alignment = TextAnchor.MiddleCenter;
            bannerText.supportRichText = true;
            bannerText.raycastTarget = false;
            bannerText.color = new Color(0.74f, 0.82f, 0.84f);
            banner.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            banner.SetActive(false);
        }
    }
}
