// ============================================================================
// İZ · IZNet.cs
// Mekanik: İki bilgisayarı bağlar: online'da Relay ile 6 harfli oda kodu, LAN'da IP ile bağlantı
//          (yedek yol).
// Neden:   Farklı internetlerden port açmadan oynanabilsin; okul ağında sorun çıkarsa LAN yedek
//          olsun diye.
// ============================================================================

using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IZ
{
    /// <summary>
    /// İki bilgisayarı birbirine bağlar.
    /// • Online (ana yol): Relay ile oturum. Kuran oyuncu 6 harfli bir oda kodu alır, diğeri o kodla katılır.
    ///   Proje bir kez Unity Cloud'a bağlanmalı (Edit > Project Settings > Services).
    /// • LAN (yedek): aynı ağdaki bilgisayarlar IP adresiyle bağlanır, hesap gerekmez.
    /// Odayı kuran Denek 07 (sunucu), katılan Denek 13 olur.
    /// Bağlantı koparsa herkes menüye döner ve menüde nedeni yazar.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class IZNet : MonoBehaviour
    {
        public const string MenuScene = "IZ_Giris";
        public const string GameScene = "IZ_Oyun";
        /// <summary>Odalar (sahne adları). 0: Deney Odası, 1: Arşiv, 2: Sunucu Odası, 3: Karantina.
        /// Ek odalar "İZ/7. Ek Odaları Kur" ile oluşur.</summary>
        public static readonly string[] RoomScenes = { GameScene, "IZ_Oyun_Arsiv", "IZ_Oyun_Sunucu", "IZ_Oyun_Karantina" };
        static readonly string[] RoomNames = { "DENEY ODASI", "ARŞİV", "SUNUCU ODASI", "KARANTİNA" };
        const string RoomPref = "IZ_Oda";

        /// <summary>Odayı kuranın seçtiği oda. Kalıcı.</summary>
        public static int RoomChoice
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(RoomPref, 0), 0, RoomScenes.Length - 1);
            set { PlayerPrefs.SetInt(RoomPref, Mathf.Clamp(value, 0, RoomScenes.Length - 1)); PlayerPrefs.Save(); }
        }

        /// <summary>Bu oda build'e eklenmiş mi?</summary>
        public static bool RoomAvailable(int i) => i == 0 || (i > 0 && i < RoomScenes.Length && Application.CanStreamedLevelBeLoaded(RoomScenes[i]));

        /// <summary>Sıradaki odaya geç (menüdeki ODA butonu). Kurulmamış oda da seçilir ama "KURULMADI" yazar.</summary>
        public static void NextRoom() => RoomChoice = (RoomChoice + 1) % RoomScenes.Length;

        /// <summary>Maçın açılacağı sahne (seçilen oda kurulmamışsa Deney Odası).</summary>
        public static string ChosenGameScene => ForcedRoom >= 0 && RoomAvailable(ForcedRoom) ? RoomScenes[ForcedRoom] : RoomAvailable(RoomChoice) ? RoomScenes[RoomChoice] : GameScene;

        /// <summary>Oyuncunun seçiminden bağımsız açılacak oda (günlük meydan okuma). -1 = yok. Odadan çıkınca sıfırlanır.</summary>
        public static int ForcedRoom = -1;

        public static string RoomName(int choice) => RoomNames[Mathf.Clamp(choice, 0, RoomNames.Length - 1)];

        public static bool IsGameScene(string sceneName) => System.Array.IndexOf(RoomScenes, sceneName) >= 0;

        public static IZNet Instance { get; private set; }
        /// <summary>Menüye dönünce gösterilecek mesaj (ör. "Bağlantı koptu.").</summary>
        public static string PendingMessage;
        /// <summary>Herkes isteyerek menüye dönüyorsa "bağlantı koptu" mesajı gösterilmez.</summary>
        public static bool QuietLeave;

        [Tooltip("LAN bağlantısı için port")]
        public ushort lanPort = 7787;
        [Tooltip("LAN'da katılırken bu süre içinde bağlanamazsa vazgeçer")]
        public float lanJoinTimeout = 8f;
        [Tooltip("Unity sunucularından bu kadar saniyede cevap gelmezse vazgeçilir.")]
        public float onlineTimeout = 15f;

        public bool Busy { get; private set; }
        public bool IsLan { get; private set; }
        /// <summary>Online'da oda kodu, LAN'da ev sahibinin IP adresi.</summary>
        public string RoomCode { get; private set; } = "";

        NetworkManager nm;
        ISession session;
        bool leaving;

        void Awake()
        {
            Instance = this;
            QuietLeave = false;
            nm = GetComponent<NetworkManager>();
        }

        void OnEnable()
        {
            IZMenu.OnHostRequested += Host;
            IZMenu.OnJoinRequested += Join;
        }

        void OnDisable()
        {
            IZMenu.OnHostRequested -= Host;
            IZMenu.OnJoinRequested -= Join;
        }

        void Start()
        {
            nm.OnClientDisconnectCallback += OnClientDisconnect;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnServerStopped += OnNetworkStopped;
            nm.OnClientStopped += OnNetworkStopped;
            nm.OnTransportFailure += OnTransportFailure;
            // pencere arka plana geçince (alt-tab, Mac'te başka uygulama) oyun ve ağ durmasın
            Application.runInBackground = true;
        }

        void OnTransportFailure() => Debug.LogWarning("İZ: ağ aktarımı hata verdi (bağlantı kapanacak).");

        /// <summary>Ağ beklenmedik şekilde kapanırsa oyun sahnesinde donup kalma: menüye dön.</summary>
        void OnNetworkStopped(bool wasHost)
        {
            if (leaving || !Application.isPlaying) return;
            if (!IsGameScene(SceneManager.GetActiveScene().name)) return;
            string reason = nm != null ? nm.DisconnectReason : "";
            Debug.LogWarning("İZ: bağlantı beklenmedik şekilde kapandı. " + reason);
            PendingMessage = string.IsNullOrEmpty(reason) ? "Bağlantı kapandı, menüye dönüldü." : reason;
            Leave();
        }

        void OnDestroy()
        {
            if (nm != null)
            {
                nm.OnClientDisconnectCallback -= OnClientDisconnect;
                nm.OnClientConnectedCallback -= OnClientConnected;
                nm.OnServerStopped -= OnNetworkStopped;
                nm.OnClientStopped -= OnNetworkStopped;
                nm.OnTransportFailure -= OnTransportFailure;
            }
            if (Instance == this) Instance = null;
        }

        UnityTransport Transport => nm.GetComponent<UnityTransport>();
        public bool Running => nm != null && nm.IsListening;

        // ───────────────────────── ODA KUR ─────────────────────────
        async void Host(bool lan)
        {
            if (Busy || Running) return;
            Busy = true;
            if (lan)
            {
                IsLan = true;
                session = null;
                UseDirectTransport("127.0.0.1", lanPort, "0.0.0.0");
                if (nm.StartHost())
                {
                    RoomCode = LocalIp();
                    Started();
                }
                else Fail("LAN odası kurulamadı. Port kullanımda olabilir.");
                Busy = false;
                return;
            }

            IsLan = false;
            Status("Oda kuruluyor...", true);
            try
            {
                Task<ISession> create = CreateOnline();
                if (!await Finishes(create, onlineTimeout))
                {
                    Abandon(create);
                    Fail(TimeoutText("Online oda kurulamadı."));
                    Busy = false;
                    return;
                }
                IHostSession host = (IHostSession)create.Result;
                session = host;
                RoomCode = host.Code;
                Started();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(Explain(e, "Online oda kurulamadı."));
            }
            Busy = false;
        }

        // ───────────────────────── RASTGELE RAKİP ─────────────────────────
        /// <summary>
        /// Kodsuz eşleştirme: açık bir rastgele oda varsa ona katılır (Denek 13), yoksa yenisini açıp
        /// rakip bekler (Denek 07). Unity Multiplayer Services "quick join".
        /// </summary>
        public async void QuickMatch()
        {
            if (Busy || Running) return;
            Busy = true;
            IsLan = false;
            Status("Rastgele rakip aranıyor...", true);
            try
            {
                Task<ISession> find = MatchOnline();
                if (!await Finishes(find, onlineTimeout + 10f))
                {
                    Abandon(find);
                    Fail(TimeoutText("Eşleştirme yapılamadı."));
                    Busy = false;
                    return;
                }
                session = find.Result;
                RoomCode = session.Code ?? "";
                Started();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(Explain(e, "Eşleştirme yapılamadı."));
            }
            Busy = false;
        }

        static async Task<ISession> MatchOnline()
        {
            await EnsureServices();
            QuickJoinOptions quick = new QuickJoinOptions { Timeout = TimeSpan.FromSeconds(6), CreateSession = true };
            // rastgele odalar herkese açık ve 1v1 (2 kişi); kod ile kurulan özel odalara karışmaz
            SessionOptions options = new SessionOptions { MaxPlayers = 2, IsPrivate = false }.WithRelayNetwork();
            return await MultiplayerService.Instance.MatchmakeSessionAsync(quick, options);
        }

        // ───────────────────────── TEK KİŞİ (SUNUM) ─────────────────────────
        /// <summary>
        /// Tek kişilik deneme: bu bilgisayarda oda kurulur, lobi atlanır, Denek 13'ü bot (IZBot) oynar.
        /// İnternet ya da ikinci bilgisayar gerekmez.
        /// </summary>
        public void HostSolo()
        {
            if (Busy || Running) return;
            IZRound.SoloMode = true;
            IsLan = true;
            // dışarıdan kimse bağlanamasın: sadece bu bilgisayar
            session = null;
            UseDirectTransport("127.0.0.1", (ushort)(lanPort + 1), "127.0.0.1");
            if (!nm.StartHost())
            {
                IZRound.SoloMode = false;
                IZRound.GhostMode = false;
                IZRound.DailyMode = false;
                ForcedRoom = -1;
                Fail("Tek kişilik deneme başlatılamadı.");
                return;
            }
            RoomCode = "TEK KİŞİ";
            if (IZMenu.Instance != null) IZMenu.Instance.CloseAllPanels();
            SceneEventProgressStatus status = nm.SceneManager.LoadScene(ChosenGameScene, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogWarning("İZ: tek kişilik oyun sahnesi yüklenemedi: " + status);
                Fail("Oyun sahnesi açılamadı (Build Settings'te IZ_Oyun var mı?).");
                Leave();
            }
        }

        // ───────────────────────── KATIL ─────────────────────────
        async void Join(string text)
        {
            if (Busy || Running) return;
            text = (text ?? "").Trim();
            if (text.Length == 0)
            {
                Status("Önce oda kodunu ya da IP adresini yaz.", false);
                return;
            }
            Busy = true;

            if (LooksLikeIp(text))
            {
                IsLan = true;
                RoomCode = text;
                Status($"{text} adresine bağlanılıyor...", true);
                session = null;
                UseDirectTransport(text, lanPort, null);
                if (!nm.StartClient())
                {
                    Fail("Bağlantı başlatılamadı.");
                    Busy = false;
                    return;
                }
                Started();
                float until = Time.unscaledTime + lanJoinTimeout;
                while (nm != null && nm.IsListening && !nm.IsConnectedClient && Time.unscaledTime < until) await Task.Yield();
                Busy = false;
                if (nm != null && !nm.IsConnectedClient && !leaving)
                {
                    PendingMessage = $"{text} adresine bağlanılamadı. İki bilgisayar aynı ağda mı, IP doğru mu?";
                    Leave();
                }
                return;
            }

            IsLan = false;
            string code = text.ToUpperInvariant();
            Status("Odaya bağlanılıyor...", true);
            try
            {
                Task<ISession> join = JoinOnline(code);
                if (!await Finishes(join, onlineTimeout))
                {
                    Abandon(join);
                    Fail(TimeoutText("Odaya girilemedi."));
                    Busy = false;
                    return;
                }
                session = join.Result;
                RoomCode = code;
                Started();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(Explain(e, "Odaya girilemedi."));
            }
            Busy = false;
        }

        static async Task<ISession> CreateOnline()
        {
            await EnsureServices();
            SessionOptions options = new SessionOptions { MaxPlayers = 8, IsPrivate = true }.WithRelayNetwork(); // 4 oyuncu + seyirciler
            return await MultiplayerService.Instance.CreateSessionAsync(options);
        }

        static async Task<ISession> JoinOnline(string code)
        {
            await EnsureServices();
            return await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
        }

        /// <summary>İş süresinde biterse true (hata varsa fırlatır), süre dolarsa false.</summary>
        static async Task<bool> Finishes(Task work, float seconds)
        {
            Task done = await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(seconds)));
            if (done != work) return false;
            await work;
            return true;
        }

        /// <summary>Süresi dolan istek sonradan biterse açılan odayı kapatır, ortada oda kalmasın.</summary>
        static async void Abandon(Task<ISession> work)
        {
            try
            {
                ISession late = await work;
                if (late != null) await late.LeaveAsync();
            }
            catch { }
        }

        string TimeoutText(string prefix) =>
            prefix + " Unity sunucularına ulaşılamadı. LAN ile bağlanın.";

        /// <summary>Hata mesajını oyuncunun anlayacağı dile çevirir.</summary>
        static string Explain(Exception e, string prefix)
        {
            string all = e.ToString().ToLowerInvariant();
            if (all.Contains("not found"))
                return prefix + " Bu kodla açık bir oda yok. Kodu kontrol et.";
            if (all.Contains("timeout") || all.Contains("timed out") || all.Contains("could not connect") || all.Contains("curl"))
                return prefix + " Unity sunucularına ulaşılamadı. LAN ile bağlanın.";
            if (all.Contains("project") || all.Contains("401") || all.Contains("unauthorized"))
                return prefix + " Proje Unity Cloud'a bağlı değil. LAN ile bağlanın.";
            return prefix + " Ayrıntı Console'da. LAN ile deneyin.";
        }

        static bool LooksLikeIp(string s) => s.Contains(".") || s.Contains(":") || s.Equals("localhost", StringComparison.OrdinalIgnoreCase);

        // ───────────────────────── SERVİSLER ─────────────────────────
        static Task servicesTask;

        /// <summary>Unity servislerine giriş (online oda ve arkadaşlar ortak kullanır).</summary>
        public static Task EnsureServices()
        {
            if (servicesTask == null || servicesTask.IsFaulted || servicesTask.IsCanceled) servicesTask = InitServices();
            return servicesTask;
        }

        static async Task InitServices()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // Her oyun kopyası kendi KALICI kimliğiyle girer: arkadaş listesi kaybolmasın,
                // Multiplayer Play Mode'daki Player 2 de farklı klasörde olduğu için ayrı kişi sayılır.
                InitializationOptions options = new InitializationOptions();
                options.SetProfile(ProfileName());
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        static string ProfileName()
        {
            string path = Application.dataPath.Replace('\\', '/').ToLowerInvariant();
            uint h = 2166136261;
            foreach (char c in path) { h ^= c; h *= 16777619; }
            // Aynı build bilgisayarda iki kez açılırsa ikisi aynı kişi sayılır ve birbirinin odasına giremez:
            // ikinci kopya ayrı bir kimlik (…_2) alır. İlk kopya hep aynı kimliği kullanır (arkadaş listesi korunur).
            int n = InstanceNumber();
            return "iz" + h.ToString("x8") + (n > 1 ? "_" + n : "");
        }

        static System.IO.FileStream instanceLock;
        static int instanceNumber;

        /// <summary>Bu bilgisayarda kaçıncı açık kopya olduğumuz (1, 2, 3...). Kilit dosyasıyla bulunur.</summary>
        static int InstanceNumber()
        {
            if (instanceNumber > 0) return instanceNumber;
            for (int i = 1; i <= 8; i++)
            {
                try
                {
                    string file = System.IO.Path.Combine(Application.persistentDataPath, $"iz_kopya_{i}.lock");
                    instanceLock = new System.IO.FileStream(file, System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None);
                    instanceNumber = i;
                    return i;
                }
                catch (System.IO.IOException) { }
                catch (Exception) { break; }
            }
            instanceNumber = 1;
            return 1;
        }

        /// <summary>LAN için aktarımı düz UDP'ye döndür (önceki online denemesi Relay'e çevirmiş olabilir).</summary>
        void UseDirectTransport(string address, ushort port, string listen)
        {
            UnityTransport t = Transport;
            try
            {
                System.Reflection.MethodInfo m = typeof(UnityTransport).GetMethod("SetProtocol",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                m?.Invoke(t, new object[] { UnityTransport.ProtocolType.UnityTransport });
            }
            catch (Exception e) { Debug.LogWarning("İZ: aktarım türü sıfırlanamadı: " + e.Message); }
            if (listen != null) t.SetConnectionData(address, port, listen);
            else t.SetConnectionData(address, port);
            Debug.Log($"İZ LAN: {address}:{port}" + (listen != null ? $" (dinleme {listen})" : ""));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            servicesTask = null;
            PendingMessage = null;
            QuietLeave = false;
            Instance = null;
        }

        // ───────────────────────── OLAYLAR ─────────────────────────
        void Started()
        {
            if (IZMenu.Instance != null) IZMenu.Instance.CloseAllPanels();
            if (IZLobbyUI.Instance != null) IZLobbyUI.Instance.Show();
        }

        void Fail(string message)
        {
            Status(message, false);
        }

        static void Status(string message, bool ok)
        {
            if (IZMenu.Instance != null) IZMenu.Instance.SetStatus(message, ok ? IZPalette.Teal : IZPalette.Amber);
        }

        void OnClientConnected(ulong id)
        {
            // En fazla 4 oyuncu (2v2) + seyirciler; deneme başladıysa sadece seyirci girebilir.
            // Seyirci olduğunu bağlandıktan hemen sonra bildirir, karar birkaç saniye sonra verilir.
            if (!nm.IsServer || id == NetworkManager.ServerClientId) return;
            if (nm.ConnectedClientsIds.Count > 8) { nm.DisconnectClient(id, "Oda dolu."); return; }
            IZSpectate.CheckLater(id, IsGameScene(SceneManager.GetActiveScene().name));
        }

        void OnClientDisconnect(ulong id)
        {
            if (leaving || nm == null) return;
            if (QuietLeave)
            {
                PendingMessage = null;
                if (!nm.IsServer || id != NetworkManager.ServerClientId) Leave();
                return;
            }
            if (!nm.IsServer)
            {
                if (id == nm.LocalClientId || id == NetworkManager.ServerClientId)
                {
                    PendingMessage = string.IsNullOrEmpty(nm.DisconnectReason) ? "Denek 07 bağlantıyı kapattı." : nm.DisconnectReason;
                    Leave();
                }
                return;
            }
            // Sunucu: oyun sırasında Denek 13 giderse oyun biter; lobideyse IZLobby kartı "bekleniyor"a çevirir
            if (id != NetworkManager.ServerClientId && IsGameScene(SceneManager.GetActiveScene().name))
            {
                PendingMessage = "Denek 13 bağlantıyı kopardı.";
                Leave();
            }
        }

        /// <summary>Odadan ayrıl ve menüye dön (bağlantı kapanır, menü sahnesi yeniden yüklenir).</summary>
        public async void Leave()
        {
            if (leaving) return;
            leaving = true;
            IZRound.SoloMode = false;
            IZRound.GhostMode = false;
            IZRound.DailyMode = false;
            ForcedRoom = -1;
            try
            {
                // Online oturumda ağı oturum kapatır; NetworkManager'ı ayrıca kapatma
                if (session != null) await session.LeaveAsync();
                else if (nm != null && nm.IsListening) nm.Shutdown();
            }
            catch (Exception e)
            {
                Debug.LogWarning("İZ ayrılma: " + e.Message);
            }
            session = null;
            if (!Application.isPlaying) return;

            Instance = null;
            if (nm != null && nm.IsListening) nm.Shutdown();
            Destroy(gameObject); // menü sahnesinde yenisi gelir
            SceneManager.LoadScene(MenuScene);
        }

        void OnApplicationQuit()
        {
            leaving = true;
            try { session?.LeaveAsync(); } catch { }
        }

        public static string LocalIp()
        {
            try
            {
                IPAddress[] all = Dns.GetHostEntry(Dns.GetHostName()).AddressList
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)).ToArray();
                IPAddress best = all.FirstOrDefault(a => a.ToString().StartsWith("192.168."))
                                 ?? all.FirstOrDefault(a => a.ToString().StartsWith("10."))
                                 ?? all.FirstOrDefault();
                return best != null ? best.ToString() : "127.0.0.1";
            }
            catch
            {
                return "127.0.0.1";
            }
        }
    }
}
