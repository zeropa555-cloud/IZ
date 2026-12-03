// ============================================================================
// İZ · IZRound.cs
// Mekanik: Bir denemenin kuralları: Hazırlıkta Gözetmen tuzak kurar, Kaçışta Denek 2 kart alıp
//          çıkışa koşar, Sonuç gösterilir; roller her denemede değişir.
// Neden:   Oyunun çekirdek döngüsü. Tuzağa basma, kart alma ve çıkış kontrolü sunucuda yapılır ki
//          iki ekranda sonuç hep aynı olsun.
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IZ
{
    public enum IZPhase { Waiting = 0, Prep = 1, Run = 2, Result = 3, Final = 4 }
    public enum IZResult { None = 0, Escaped = 1, Caught = 2, TimeUp = 3 }
    public enum IZTrapType { Spike = 0, Alarm = 1, Slow = 2, Blind = 3 }
    public enum IZEvent { SpikeHit = 0, AlarmHit = 1, Card = 2, ExitOpen = 3, RoundStart = 4, RunStart = 5, TrapMoved = 6, MatchEnd = 7, SlowHit = 8, BlindHit = 9 }

    /// <summary>Bir denemenin kaydı (maç sonu tablosu için).</summary>
    public struct IZRoundRecord : INetworkSerializeByMemcpy, IEquatable<IZRoundRecord>
    {
        public byte round;
        /// <summary>0 = Denek 07 kaçtı, 1 = Denek 13.</summary>
        public byte runner;
        public byte result;
        public byte read;
        public short points07;
        public short points13;
        /// <summary>Sabotaj modunda Denek 21'in puanı.</summary>
        public short points21;

        public bool Equals(IZRoundRecord o) => round == o.round && runner == o.runner && result == o.result && read == o.read && points07 == o.points07 && points13 == o.points13;
        public override bool Equals(object obj) => obj is IZRoundRecord o && Equals(o);
        public override int GetHashCode() => round | (runner << 8) | (result << 10) | (read << 13);
    }

    /// <summary>İz kaydının bir noktası: kaçanın yeri, hangi denemede, kim kaçıyordu, yeni parça mı başlıyor.</summary>
    public struct IZTracePoint : INetworkSerializeByMemcpy, IEquatable<IZTracePoint>
    {
        public float x;
        public float z;
        public byte round;
        /// <summary>0 = Denek 07 kaçıyordu, 1 = Denek 13.</summary>
        public byte who;
        /// <summary>1 = burada çizgi kopar (başlangıç ya da dikenden sonra başa dönüş).</summary>
        public byte brk;
        /// <summary>1 = sahte iz (kaçan blöf yaptı: gerçek yolun aynası).</summary>
        public byte fake;
        /// <summary>1 = koşarak (Shift) geçildi: ses izi, haritada kalın çizilir.</summary>
        public byte loud;

        public bool Equals(IZTracePoint o) => x == o.x && z == o.z && round == o.round && who == o.who && brk == o.brk && fake == o.fake && loud == o.loud;
        public override bool Equals(object obj) => obj is IZTracePoint o && Equals(o);
        public override int GetHashCode() => x.GetHashCode() ^ (z.GetHashCode() << 2) ^ (round << 16) ^ (who << 24) ^ brk;
    }

    /// <summary>Bir tuzak: yeri, türü, basıldı mı.</summary>
    public struct IZTrap : INetworkSerializeByMemcpy, IEquatable<IZTrap>
    {
        public Vector3 position;
        public byte type;
        public byte spent;

        public bool Spent => spent != 0;
        public IZTrapType Type => (IZTrapType)type;

        public bool Equals(IZTrap other) => position == other.position && type == other.type && spent == other.spent;
        public override bool Equals(object obj) => obj is IZTrap other && Equals(other);
        public override int GetHashCode() => position.GetHashCode() ^ (type << 8) ^ spent;
    }

    /// <summary>
    /// Bir denemenin (turun) kuralları ve ortak durumu. Oyun sahnesinde, sahneye yerleşik ağ nesnesi.
    /// Hazırlık: Gözetmen tuzak kurar. Kaçış: Denek 2 kart alıp çıkışa koşar. Sonuç: ne olduğu gösterilir.
    /// Tuzağa basma, kart alma ve çıkış kontrolünü SUNUCU yapar (iki ekranda hep aynı sonuç).
    /// </summary>
    public class IZRound : NetworkBehaviour
    {
        public static IZRound Instance { get; private set; }
        /// <summary>Olaylar (tuzak, kart, alarm...) — HUD ve sesler dinler. (olay, ek bilgi)</summary>
        public static event Action<IZEvent, int> OnEvent;

        [Header("Kurallar")]
        public float prepSeconds = 30f;
        public float runSeconds = 40f;
        public int startBudget = 8;
        public int startLives = 3;
        public int cardsNeeded = 2;
        public float alarmPenalty = 5f;

        [Header("Mesafeler")]
        public float spikeRadius = 0.6f;
        public float alarmRadius = 0.65f;
        public float cardRadius = 0.9f;
        public float exitRadius = 1.2f;
        public float invulnerableAfterHit = 1.0f;

        [Header("Maç")]
        [Tooltip("Maç kaç deneme sürer (çift sayı: herkes eşit sayıda kaçar). Sunum için 2 yapabilirsin.")]
        public int matchRounds = 6;
        [Tooltip("Kaçan çıkışa ulaşırsa ek puan.")]
        public int escapeBonus = 30;

        [Header("İz kaydı ve tuzak taşıma")]
        [Tooltip("Kaçış sırasında kaç saniyede bir iz noktası alınır.")]
        public float traceStep = 0.2f;
        [Tooltip("Kaçan bu kadar yürümeden yeni nokta alınmaz.")]
        public float traceMinDistance = 0.3f;
        [Tooltip("Ses izi: kaçan bu hızın (m/sn) üstünde gidiyorsa (koşuyorsa) iz kalın ve 'sesli' kaydedilir.")]
        public float loudSpeed = 4.6f;
        float lastTraceTime;
        [Tooltip("Gözetmen kaçış sırasında her denemede kaç kez tuzak taşıyabilir.")]
        public int movesPerRound = 1;
        [Tooltip("Taşınan tuzak kaçana en az bu kadar uzak olmalı (haksız olmasın).")]
        public float moveMinDistance = 2.5f;

        public static int Cost(IZTrapType type) => type == IZTrapType.Spike ? 3 : 2;
        public static float Radius(IZTrapType type) => type == IZTrapType.Spike ? 0.6f : type == IZTrapType.Slow ? 0.8f : 0.65f;
        public static string TrapName(IZTrapType type) => type switch
        {
            IZTrapType.Spike => "DİKEN",
            IZTrapType.Alarm => "ALARM",
            IZTrapType.Slow => "YAPIŞKAN",
            _ => "KARARTMA"
        };

        [Header("Yeni tuzaklar")]
        [Tooltip("Yapışkan zemin: kaçan bu kadar saniye yavaşlar.")]
        public float slowSeconds = 3f;
        [Range(0.1f, 1f)] public float slowFactor = 0.45f;
        [Tooltip("Karartma: kaçanın ekranı bu kadar saniye kararır.")]
        public float blindSeconds = 3f;

        /// <summary>Kaçan yapışkan zeminde mi? (sunucu zamanına göre)</summary>
        public NetworkVariable<double> SlowUntil = new NetworkVariable<double>(0);
        public bool Slowed => NetworkManager != null && IsSpawned && NetworkManager.ServerTime.Time < SlowUntil.Value;

        float TrapRadius(IZTrapType type) => type == IZTrapType.Spike ? spikeRadius : type == IZTrapType.Alarm ? alarmRadius : Radius(type);

        public NetworkVariable<int> Phase = new NetworkVariable<int>((int)IZPhase.Waiting);
        public NetworkVariable<double> PhaseEnd = new NetworkVariable<double>();
        public NetworkVariable<ulong> RunnerId = new NetworkVariable<ulong>();
        public NetworkVariable<int> Lives = new NetworkVariable<int>(3);
        public NetworkVariable<int> CardsMask = new NetworkVariable<int>();
        public NetworkVariable<int> Budget = new NetworkVariable<int>(8);
        public NetworkVariable<int> Result = new NetworkVariable<int>();
        public NetworkVariable<int> RoundNumber = new NetworkVariable<int>(0);
        public NetworkVariable<float> RunTime = new NetworkVariable<float>();
        public NetworkList<IZTrap> Traps;
        /// <summary>Bütün denemelerin iz kaydı (maç boyunca birikir).</summary>
        public NetworkList<IZTracePoint> Trace;
        public NetworkVariable<int> MovesLeft = new NetworkVariable<int>(1);

        [Header("Sahte iz (kaçanın blöfü)")]
        [Tooltip("Kaçan her denemede kaç kez sahte iz bırakabilir.")]
        public int fakesPerRound = 1;
        [Tooltip("Sahte izin süresi (saniye). Bu sürede gözetmen kaçanı odanın aynasında görür, iz de oraya yazılır.")]
        public float fakeSeconds = 5f;
        public NetworkVariable<int> FakesLeft = new NetworkVariable<int>(1);
        public NetworkVariable<double> FakeUntil = new NetworkVariable<double>(0);

        /// <summary>Şu an sahte iz açık mı (kaçış sırasında)?</summary>
        public bool FakeActive => IsSpawned && CurrentPhase == IZPhase.Run && NetworkManager.ServerTime.Time < FakeUntil.Value;
        public float FakeRemaining => IsSpawned ? Mathf.Max(0f, (float)(FakeUntil.Value - NetworkManager.ServerTime.Time)) : 0f;

        /// <summary>Bir noktanın odanın orta eksenine (x) göre aynası.</summary>
        public Vector3 Mirror(Vector3 p)
        {
            float cx = room != null ? room.bounds.center.x : 0f;
            p.x = 2f * cx - p.x;
            return p;
        }

        // sahte iz sırasında gerçek yol (okuma puanı gerçek yola göre hesaplanır; sadece sunucuda)
        readonly List<List<Vector2>> realDuringFake = new List<List<Vector2>>();
        bool lastWasFake;
        public NetworkVariable<int> MatchRounds = new NetworkVariable<int>(6);
        public NetworkVariable<int> Score07 = new NetworkVariable<int>(0);
        public NetworkVariable<int> Score13 = new NetworkVariable<int>(0);
        public NetworkList<IZRoundRecord> Records;
        /// <summary>Bu denemede kazanılan puanlar (07, 13) — sonuç ekranında gösterilir.</summary>
        public NetworkVariable<int> LastPoints07 = new NetworkVariable<int>(0);
        public NetworkVariable<int> LastPoints13 = new NetworkVariable<int>(0);
        public bool LastRound => RoundNumber.Value >= MatchRounds.Value;
        /// <summary>Sunum modunun seçtiği deneme sayısı (0 = Inspector'daki matchRounds). Ev sahibinde okunur.</summary>
        public static int PendingMatchRounds;
        /// <summary>Tek kişilik sunum modu: Denek 13'ü bot (IZBot) oynar.</summary>
        public static bool SoloMode;
        /// <summary>Hayalet yarışı (tek kişilik): oyuncu her denemede kaçar, bot hep tuzak kurar; IZGhost hayaleti gösterir.</summary>
        public static bool GhostMode;
        /// <summary>Günlük meydan okuma (IZDaily): tek koşu, herkese aynı oda ve tarih tohumlu aynı tuzaklar.</summary>
        public static bool DailyMode;
        /// <summary>Lobiden gelen ortak kaçış isteği (IZLobby).</summary>
        public static bool PendingCoop;
        /// <summary>Ortak kaçış: iki oyuncu sırayla kaçar, diğeri gözcü; tuzakları ARGOS (IZBot) kurar. Puan: SİZ vs ARGOS.</summary>
        public NetworkVariable<bool> CoopMode = new NetworkVariable<bool>(false);
        public NetworkVariable<ulong> CoopA = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> CoopB = new NetworkVariable<ulong>(ulong.MaxValue);
        /// <summary>Tek kişilik modda botun "istemci" numarası (gerçek bir bağlantı değil).</summary>
        public const ulong BotId = 9999;
        /// <summary>Şu an kaçan bot mu?</summary>
        public bool BotRunning => SoloMode && RunnerId.Value == BotId;
        /// <summary>OKUMA puanı (0-100): Gözetmen kaçanın yolunu ne kadar doğru tahmin etti. -1 = henüz yok.</summary>
        public NetworkVariable<int> ReadScore = new NetworkVariable<int>(-1);
        /// <summary>Kaçanın basmadığı bir tuzağa en yakın geçişi (metre, tuzağın kenarından).</summary>
        public NetworkVariable<float> ClosestCall = new NetworkVariable<float>(-1f);

        [Header("Okuma puanı")]
        [Tooltip("Tuzak yoldan bu kadar (metre) uzaktaysa okuma puanı 0 olur.")]
        public float readFalloff = 2.5f;
        [Tooltip("Yakalanırsa okuma puanı en az bu olur.")]
        public int caughtMinRead = 85;

        /// <summary>Kaçan için iz etiketi (takım): 0 = Denek 07, 1 = Denek 13.</summary>
        public byte RunnerTag => (byte)TeamOf(RunnerId.Value);

        // ───────── 2v2 (Gözcülü takım modu) ─────────
        /// <summary>Lobide seçilen mod (sunucu, sahne yüklenmeden önce yazar).</summary>
        public static bool PendingTeamMode;
        /// <summary>2v2: her takımda 2 kişi. Kaçan takımda biri koşar, diğeri GÖZCÜ; gözetmen takımında ikisi ortak bütçeyle tuzak kurar.</summary>
        public NetworkVariable<bool> TeamMode = new NetworkVariable<bool>(false);
        public NetworkVariable<ulong> Team07A = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> Team07B = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> Team13A = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> Team13B = new NetworkVariable<ulong>(ulong.MaxValue);

        // ───────── Sabotaj (3 kişi) ─────────
        /// <summary>Lobide seçilen 3 kişilik sabotaj modu (sunucu, sahne yüklenmeden önce yazar).</summary>
        public static bool PendingSabotage;
        /// <summary>3 kişi: her denemede biri kaçar, biri gözetmen, biri SABOTAJCI (roller sırayla döner).</summary>
        public NetworkVariable<bool> SabotageMode = new NetworkVariable<bool>(false);
        public NetworkVariable<ulong> P07 = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> P13 = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> P21 = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> WatcherId = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<ulong> SaboteurId = new NetworkVariable<ulong>(ulong.MaxValue);
        public NetworkVariable<int> Score21 = new NetworkVariable<int>(0);
        public NetworkVariable<int> LastPoints21 = new NetworkVariable<int>(0);
        public NetworkVariable<int> DecoysLeft = new NetworkVariable<int>(0);
        public NetworkVariable<int> FalsePulsesLeft = new NetworkVariable<int>(0);
        [Header("Sabotaj modu")]
        [Tooltip("Sabotajcı hazırlıkta gözetmenin ekranına kaç sahte iz çizebilir.")]
        public int decoysPerRound = 2;
        [Tooltip("Sabotajcı kaçışta kaçana kaç kez sahte nabız yollayabilir.")]
        public int falsePulsesPerRound = 1;
        public bool LocalIsSaboteur => IsSpawned && SabotageMode.Value && NetworkManager.LocalClientId == SaboteurId.Value;

        /// <summary>Etikete göre toplam puan: 0 = Denek 07, 1 = Denek 13, 2 = Denek 21.</summary>
        public int ScoreOf(int tag) => tag == 0 ? Score07.Value : tag == 2 ? Score21.Value : Score13.Value;

        /// <summary>Sabotaj modunda sıradaki oyuncu: 07 → 13 → 21 → 07.</summary>
        ulong NextIn(ulong id) => id == P07.Value ? P13.Value : id == P13.Value ? P21.Value : P07.Value;
        readonly int[] teamTurns = new int[2];

        /// <summary>Bir istemcinin takımı: 0 = Denek 07, 1 = Denek 13.</summary>
        public int TeamOf(ulong id)
        {
            if (SabotageMode.Value) return id == P07.Value ? 0 : id == P21.Value ? 2 : 1;
            if (!TeamMode.Value) return id == NetworkManager.ServerClientId ? 0 : 1;
            return id == Team07A.Value || id == Team07B.Value ? 0 : 1;
        }

        /// <summary>Takım arkadaşı (2v2), yoksa ulong.MaxValue.</summary>
        public ulong Mate(ulong id)
        {
            if (!TeamMode.Value) return ulong.MaxValue;
            if (id == Team07A.Value) return Team07B.Value;
            if (id == Team07B.Value) return Team07A.Value;
            if (id == Team13A.Value) return Team13B.Value;
            if (id == Team13B.Value) return Team13A.Value;
            return ulong.MaxValue;
        }

        /// <summary>Kaçanın gözcüsü (2v2'de kaçanın takım arkadaşı).</summary>
        public ulong SpotterId => TeamMode.Value ? Mate(RunnerId.Value)
            : CoopMode.Value ? (RunnerId.Value == CoopA.Value ? CoopB.Value : CoopA.Value)
            : ulong.MaxValue;
        public bool LocalIsSpotter => IsSpawned && (TeamMode.Value || CoopMode.Value) && NetworkManager.LocalClientId == SpotterId;

        /// <summary>Bu istemci şu an gözetmen mi (tuzak kurabilir mi)?</summary>
        public bool IsWatcherClient(ulong id) => SabotageMode.Value ? id == WatcherId.Value
            : id != RunnerId.Value && !((TeamMode.Value || CoopMode.Value) && id == SpotterId) && !IZSpectate.IsSpectator(id);

        /// <summary>2v2 kurulumu: sırayla 07-A, 13-A, 07-B, 13-B (sunucu).</summary>
        void SetupTeams()
        {
            List<ulong> ids = new List<ulong>(NetworkManager.ConnectedClientsIds);
            ids.RemoveAll(IZSpectate.IsSpectator); // seyirciler oynamaz
            ids.Sort();
            bool team = PendingTeamMode && !SoloMode && ids.Count >= 4;
            PendingTeamMode = false;
            TeamMode.Value = team;
            teamTurns[0] = teamTurns[1] = 0;
            bool sab = PendingSabotage && !SoloMode && !team && ids.Count >= 3;
            PendingSabotage = false;
            SabotageMode.Value = sab;
            if (sab) { P07.Value = ids[0]; P13.Value = ids[1]; P21.Value = ids[2]; } // ids[0] = ev sahibi
            bool coop = PendingCoop && !SoloMode && !team && !sab && ids.Count >= 2;
            PendingCoop = false;
            CoopMode.Value = coop;
            if (coop) { CoopA.Value = ids[0]; CoopB.Value = ids[1]; if (GetComponent<IZBot>() == null) gameObject.AddComponent<IZBot>(); }
            if (!team) return;
            Team07A.Value = ids[0]; // ev sahibi
            Team13A.Value = ids[1];
            Team07B.Value = ids[2];
            Team13B.Value = ids[3];
        }

        /// <summary>Takımın sıradaki koşucusu (takım içinde sırayla).</summary>
        ulong NextRunnerOf(int team)
        {
            ulong a = team == 0 ? Team07A.Value : Team13A.Value;
            ulong b = team == 0 ? Team07B.Value : Team13B.Value;
            ulong pick = teamTurns[team] % 2 == 0 ? a : b;
            teamTurns[team]++;
            return pick;
        }
        float nextTraceAt;
        Vector3 lastTrace;
        bool traceBreak = true;
        const int MaxTracePoints = 4000;

        IZRoom room;
        IZRunner runner;
        float invulnerableUntil;
        double runStartedAt;
        bool started;
        int chosenRounds;

        public IZPhase CurrentPhase => (IZPhase)Phase.Value;
        public IZResult CurrentResult => (IZResult)Result.Value;
        public bool LocalIsRunner => NetworkManager != null && NetworkManager.LocalClientId == RunnerId.Value;
        public bool LocalIsWatcher => IsSpawned && (SabotageMode.Value
            ? NetworkManager.LocalClientId == WatcherId.Value || IZSpectate.Local
            : !LocalIsRunner && !LocalIsSpotter);
        public int CardsTaken => CountBits(CardsMask.Value);
        public bool ExitOpen => CardsTaken >= cardsNeeded;
        public IZRoom Room => room;
        public IZRunner Runner => runner;

        public float Remaining
        {
            get
            {
                if (NetworkManager == null || (CurrentPhase != IZPhase.Prep && CurrentPhase != IZPhase.Run)) return 0f;
                return Mathf.Max(0f, (float)(PhaseEnd.Value - NetworkManager.ServerTime.Time));
            }
        }

        /// <summary>"DENEK 07" (odayı kuran) ya da "DENEK 13".</summary>
        public static string SubjectName(ulong clientId)
        {
            IZRound r = Instance;
            if (r != null && r.IsSpawned && r.TeamMode.Value)
            {
                string team = r.TeamOf(clientId) == 0 ? "DENEK 07" : "DENEK 13";
                bool a = clientId == r.Team07A.Value || clientId == r.Team13A.Value;
                return team + (a ? "-A" : "-B");
            }
            if (r != null && r.IsSpawned && r.SabotageMode.Value) { int t = r.TeamOf(clientId); return t == 0 ? "DENEK 07" : t == 2 ? "DENEK 21" : "DENEK 13"; }
            return clientId == NetworkManager.ServerClientId ? "DENEK 07" : "DENEK 13";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PendingMatchRounds = 0;
            SoloMode = false;
            GhostMode = false;
            DailyMode = false;
            PendingCoop = false;
            PendingTeamMode = false;
            PendingSabotage = false;
            OnEvent = null; // önceki Play'den kalan dinleyiciler
        }

        void Awake()
        {
            Traps = new NetworkList<IZTrap>();
            Trace = new NetworkList<IZTracePoint>();
            Records = new NetworkList<IZRoundRecord>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (GetComponent<IZPing>() == null) gameObject.AddComponent<IZPing>();
            room = IZRoom.Find();
            runner = FindAnyObjectByType<IZRunner>();
            if (!IsServer) return;
            if (SoloMode && GetComponent<IZBot>() == null) gameObject.AddComponent<IZBot>();
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
            StartCoroutine(StartFallback());
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null && NetworkManager.SceneManager != null)
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadCompleted;
            if (Instance == this) Instance = null;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnLoadCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (IZNet.IsGameScene(sceneName)) BeginFirstRound();
        }

        IEnumerator StartFallback()
        {
            // İki taraf da sahneyi yükledi haberi gelmezse bile oyun başlasın
            yield return new WaitForSecondsRealtime(6f);
            BeginFirstRound();
        }

        void BeginFirstRound()
        {
            if (started) return;
            started = true;
            // Sunumdan seçilen kısa maç sadece O maç için geçerli; sonraki maçlar yine Inspector'daki deneme sayısıyla
            chosenRounds = PendingMatchRounds > 0 ? PendingMatchRounds : matchRounds;
            PendingMatchRounds = 0;
            SetupTeams();
            ResetMatch();
            // İlk denemede kaçan: odayı kuran (Denek 07)
            StartRound(TeamMode.Value ? NextRunnerOf(0) : NetworkManager.ServerClientId);
        }

        void ResetMatch()
        {
            Trace.Clear();
            Records.Clear();
            Score07.Value = 0;
            Score13.Value = 0;
            Score21.Value = 0;
            RoundNumber.Value = 0;
            MatchRounds.Value = Mathf.Max(1, chosenRounds > 0 ? chosenRounds : matchRounds);
        }

        // ───────────────────────── SUNUCU: TUR AKIŞI ─────────────────────────
        void StartRound(ulong runnerClientId)
        {
            Traps.Clear();
            RunnerId.Value = runnerClientId;
            if (SabotageMode.Value)
            {
                WatcherId.Value = NextIn(runnerClientId);
                SaboteurId.Value = NextIn(WatcherId.Value);
                DecoysLeft.Value = decoysPerRound;
                FalsePulsesLeft.Value = falsePulsesPerRound;
            }
            Lives.Value = startLives;
            CardsMask.Value = 0;
            Budget.Value = startBudget;
            Result.Value = (int)IZResult.None;
            RunTime.Value = 0f;
            RoundNumber.Value = RoundNumber.Value + 1;
            MovesLeft.Value = movesPerRound;
            FakesLeft.Value = fakesPerRound;
            FakeUntil.Value = 0;
            realDuringFake.Clear();
            lastWasFake = false;
            ReadScore.Value = -1;
            ClosestCall.Value = -1f;
            SlowUntil.Value = 0;

            if (runner != null)
            {
                // botun gerçek bağlantısı yok: bot kaçarken gövdeyi ev sahibi yönetir
                ulong owner = runnerClientId == BotId ? NetworkManager.ServerClientId : runnerClientId;
                if (runner.NetworkObject.OwnerClientId != owner)
                    runner.NetworkObject.ChangeOwnership(owner);
                SendRunnerToStart();
            }
            SetPhase(IZPhase.Prep, prepSeconds);
            EventRpc((int)IZEvent.RoundStart, RoundNumber.Value);
        }

        void SetPhase(IZPhase phase, float seconds)
        {
            Phase.Value = (int)phase;
            PhaseEnd.Value = NetworkManager.ServerTime.Time + seconds;
        }

        void BeginRun()
        {
            if (CurrentPhase != IZPhase.Prep) return;
            SendRunnerToStart();
            invulnerableUntil = 0f;
            traceBreak = true;
            nextTraceAt = Time.time + 0.3f; // ışınlanma otursun
            runStartedAt = NetworkManager.ServerTime.Time;
            SetPhase(IZPhase.Run, runSeconds);
            EventRpc((int)IZEvent.RunStart, 0);
        }

        void EndRun(IZResult result)
        {
            if (CurrentPhase != IZPhase.Run) return;
            Result.Value = (int)result;
            RunTime.Value = (float)(NetworkManager.ServerTime.Time - runStartedAt);
            ComputeRead(result);
            ScoreRound(result);
            Phase.Value = (int)IZPhase.Result;
        }

        void SendRunnerToStart()
        {
            if (runner == null || room == null || room.spawnPoint == null) return;
            runner.RespawnRpc(room.spawnPoint.position, room.spawnPoint.eulerAngles.y);
        }

        void FixedUpdate()
        {
            if (!IsServer || !IsSpawned) return;
            IZPhase phase = CurrentPhase;
            double now = NetworkManager.ServerTime.Time;

            if (phase == IZPhase.Prep && now >= PhaseEnd.Value)
            {
                BeginRun();
                return;
            }
            if (phase != IZPhase.Run) return;
            if (now >= PhaseEnd.Value)
            {
                EndRun(IZResult.TimeUp);
                return;
            }
            if (runner == null || room == null) return;

            Vector3 p = runner.transform.position;
            RecordTrace(p);

            // tuzaklar
            if (Time.time >= invulnerableUntil)
            {
                for (int i = 0; i < Traps.Count; i++)
                {
                    IZTrap trap = Traps[i];
                    if (trap.Spent) continue;
                    if (Flat(p, trap.position) > TrapRadius(trap.Type)) continue;
                    trap.spent = 1;
                    Traps[i] = trap;
                    if (trap.Type == IZTrapType.Spike)
                    {
                        Lives.Value = Lives.Value - 1;
                        EventRpc((int)IZEvent.SpikeHit, Lives.Value);
                        if (Lives.Value <= 0)
                        {
                            EndRun(IZResult.Caught);
                            return;
                        }
                        invulnerableUntil = Time.time + invulnerableAfterHit;
                        traceBreak = true;
                        nextTraceAt = Time.time + 0.5f; // başa ışınlanma ağdan gelene kadar bekle
                        SendRunnerToStart();
                        return;
                    }
                    if (trap.Type == IZTrapType.Slow)
                    {
                        SlowUntil.Value = now + slowSeconds;
                        EventRpc((int)IZEvent.SlowHit, Mathf.RoundToInt(slowSeconds));
                        continue;
                    }
                    if (trap.Type == IZTrapType.Blind)
                    {
                        EventRpc((int)IZEvent.BlindHit, Mathf.RoundToInt(blindSeconds));
                        continue;
                    }
                    PhaseEnd.Value = PhaseEnd.Value - alarmPenalty;
                    EventRpc((int)IZEvent.AlarmHit, (int)alarmPenalty);
                }
            }

            // kartlar
            if (room.cardStations != null)
            {
                for (int i = 0; i < room.cardStations.Length; i++)
                {
                    int bit = 1 << i;
                    if ((CardsMask.Value & bit) != 0 || room.cardStations[i] == null) continue;
                    if (Flat(p, room.cardStations[i].position) > cardRadius) continue;
                    if (CardsTaken >= cardsNeeded) continue; // 2 kart yeter, üçüncüye gerek yok
                    CardsMask.Value = CardsMask.Value | bit;
                    EventRpc((int)IZEvent.Card, i);
                    if (ExitOpen) EventRpc((int)IZEvent.ExitOpen, 0);
                }
            }

            // çıkış
            if (ExitOpen && room.exitPoint != null && Flat(p, room.exitPoint.position) <= exitRadius)
                EndRun(IZResult.Escaped);
        }

        /// <summary>
        /// OKUMA puanı: her tuzak için kaçanın bu denemedeki yoluna uzaklığı ölçülür.
        /// Yolun tam üstündeki (ya da basılan) tuzak 1, readFalloff metreden uzaktaki 0 puan. Ortalaması × 100.
        /// </summary>
        void ComputeRead(IZResult result)
        {
            List<List<Vector2>> pieces = new List<List<Vector2>>();
            List<Vector2> cur = null;
            int roundNo = RoundNumber.Value;
            for (int i = 0; i < Trace.Count; i++)
            {
                IZTracePoint t = Trace[i];
                if (t.round != roundNo) continue;
                if (t.fake != 0) { cur = null; continue; } // sahte iz okumayı etkilemez
                if (cur == null || t.brk != 0) { cur = new List<Vector2>(); pieces.Add(cur); }
                cur.Add(new Vector2(t.x, t.z));
            }
            foreach (List<Vector2> realPiece in realDuringFake) if (realPiece.Count > 0) pieces.Add(new List<Vector2>(realPiece));
            if (runner != null) // son konum (kayıt aralığına denk gelmemiş olabilir)
            {
                Vector3 rp = runner.transform.position;
                if (cur == null) { cur = new List<Vector2>(); pieces.Add(cur); }
                cur.Add(new Vector2(rp.x, rp.z));
            }

            float sum = 0f;
            float closest = -1f;
            for (int i = 0; i < Traps.Count; i++)
            {
                IZTrap trap = Traps[i];
                float r = TrapRadius(trap.Type);
                Vector2 tp = new Vector2(trap.position.x, trap.position.z);
                float d = DistanceToPath(tp, pieces);
                float score = trap.Spent ? 1f : Mathf.Clamp01(1f - Mathf.Max(0f, d - r) / Mathf.Max(0.1f, readFalloff));
                sum += score;
                if (!trap.Spent)
                {
                    float edge = Mathf.Max(0f, d - r);
                    if (closest < 0f || edge < closest) closest = edge;
                }
            }
            int read = Traps.Count > 0 ? Mathf.RoundToInt(sum / Traps.Count * 100f) : 0;
            if (result == IZResult.Caught) read = Mathf.Max(read, caughtMinRead);
            ReadScore.Value = Mathf.Clamp(read, 0, 100);
            ClosestCall.Value = closest;
        }

        /// <summary>
        /// Puan: Gözetmen okuma puanı kadar alır; kaçan (100 − okuma) alır, çıkarsa + escapeBonus.
        /// Maç sonunda puanı yüksek olana kapı açılır.
        /// </summary>
        void ScoreRound(IZResult result)
        {
            int read = Mathf.Clamp(ReadScore.Value, 0, 100);
            int runnerPts = 100 - read + (result == IZResult.Escaped ? escapeBonus : 0);
            int watcherPts = read;
            bool runner07 = RunnerTag == 0;
            int p07 = runner07 ? runnerPts : watcherPts;
            int p13 = runner07 ? watcherPts : runnerPts;
            int p21 = 0;
            if (CoopMode.Value) { p07 = runnerPts; p13 = watcherPts; } // ortak: 07 = SİZ (takım), 13 = ARGOS
            if (SabotageMode.Value)
            {
                // sabotajcı: iki oyuncunun bu denemedeki düşük puanı kadar alır (ikisi de kötü oynarsa kazanır)
                int[] pts = new int[3];
                pts[RunnerTag] = runnerPts;
                pts[TeamOf(WatcherId.Value)] = watcherPts;
                pts[TeamOf(SaboteurId.Value)] = Mathf.Min(runnerPts, watcherPts);
                p07 = pts[0]; p13 = pts[1]; p21 = pts[2];
                Score21.Value = Score21.Value + p21;
                LastPoints21.Value = p21;
            }
            Score07.Value = Score07.Value + p07;
            Score13.Value = Score13.Value + p13;
            LastPoints07.Value = p07;
            LastPoints13.Value = p13;
            Records.Add(new IZRoundRecord
            {
                round = (byte)Mathf.Clamp(RoundNumber.Value, 0, 255),
                runner = RunnerTag,
                result = (byte)result,
                read = (byte)read,
                points07 = (short)p07,
                points13 = (short)p13,
                points21 = (short)p21
            });
        }

        static float DistanceToPath(Vector2 p, List<List<Vector2>> pieces)
        {
            float best = float.MaxValue;
            foreach (List<Vector2> piece in pieces)
            {
                if (piece.Count == 1) best = Mathf.Min(best, Vector2.Distance(p, piece[0]));
                for (int i = 1; i < piece.Count; i++)
                {
                    Vector2 a = piece[i - 1], b = piece[i];
                    Vector2 ab = b - a;
                    float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                    best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
                }
            }
            return best;
        }

        void RecordTrace(Vector3 real)
        {
            if (Time.time < nextTraceAt || Trace.Count >= MaxTracePoints) return;
            bool fake = FakeActive;
            if (fake != lastWasFake) traceBreak = true; // sahte iz ayrı parça
            if (fake && !lastWasFake) realDuringFake.Add(new List<Vector2>());
            lastWasFake = fake;
            Vector3 p = fake ? Mirror(real) : real;
            if (!traceBreak && Flat(p, lastTrace) < traceMinDistance) return;
            nextTraceAt = Time.time + traceStep;
            float dt = Time.time - lastTraceTime;
            bool loud = !traceBreak && dt > 0.05f && Flat(p, lastTrace) / dt > loudSpeed;
            if (fake && realDuringFake.Count > 0) realDuringFake[realDuringFake.Count - 1].Add(new Vector2(real.x, real.z));
            Trace.Add(new IZTracePoint
            {
                x = p.x,
                z = p.z,
                round = (byte)Mathf.Clamp(RoundNumber.Value, 0, 255),
                who = RunnerTag,
                brk = (byte)(traceBreak ? 1 : 0),
                fake = (byte)(fake ? 1 : 0),
                loud = (byte)(loud ? 1 : 0)
            });
            lastTrace = p;
            lastTraceTime = Time.time;
            traceBreak = false;
        }

        // ───────────────────────── İSTEKLER (RPC) ─────────────────────────
        /// <summary>2v2: gözcü yere işaret koyar (sadece kaçan ve gözcü görür).</summary>
        public void Ping(Vector3 position) => PingRpc(position);

        [Rpc(SendTo.Server)]
        void PingRpc(Vector3 position, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!(TeamMode.Value || CoopMode.Value) || sender != SpotterId) return;
            IZPhase p = CurrentPhase;
            if (p != IZPhase.Prep && p != IZPhase.Run) return;
            if (room != null) position.y = room.floorY;
            ShowPingRpc(position);
        }

        [Rpc(SendTo.Everyone)]
        void ShowPingRpc(Vector3 position)
        {
            if (LocalIsRunner || LocalIsSpotter) IZPing.Show(position);
        }

        /// <summary>Kaçan sahte iz bırakır (F).</summary>
        public void RequestFakeTrace() => FakeTraceRpc();

        [Rpc(SendTo.Server)]
        void FakeTraceRpc(RpcParams rpcParams = default) => ServerFakeTrace(rpcParams.Receive.SenderClientId);

        /// <summary>Sunucuda sahte izi başlat (oyuncu isteği ya da bot). Başladıysa true.</summary>
        public bool ServerFakeTrace(ulong sender)
        {
            if (!IsServer || CurrentPhase != IZPhase.Run || sender != RunnerId.Value || FakesLeft.Value <= 0 || FakeActive) return false;
            FakesLeft.Value = FakesLeft.Value - 1;
            FakeUntil.Value = NetworkManager.ServerTime.Time + fakeSeconds;
            return true;
        }

        // ───────── sabotajcının araçları ─────────
        /// <summary>Sabotajcı hazırlıkta gözetmenin ekranına sahte bir eski iz çizer (tıklanan yerden en yakın karta).</summary>
        public void RequestDecoy(Vector3 position) => DecoyRpc(position);

        [Rpc(SendTo.Server)]
        void DecoyRpc(Vector3 position, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!SabotageMode.Value || sender != SaboteurId.Value || CurrentPhase != IZPhase.Prep || DecoysLeft.Value <= 0 || room == null) return;
            Vector3 target = room.exitPoint != null ? room.exitPoint.position : room.bounds.center;
            float best = float.MaxValue;
            if (room.cardStations != null)
                foreach (Transform t in room.cardStations)
                    if (t != null && Flat(position, t.position) < best) { best = Flat(position, t.position); target = t.position; }
            DecoysLeft.Value = DecoysLeft.Value - 1;
            // gözetmen bunu kaçanın önceki denemesinden kalma bir iz sanır; okuma puanını etkilemez
            byte pastRound = (byte)Mathf.Clamp(RoundNumber.Value - 1, 0, 255);
            const int steps = 10;
            for (int i = 0; i <= steps && Trace.Count < MaxTracePoints; i++)
            {
                Vector3 p = Vector3.Lerp(position, target, i / (float)steps);
                Trace.Add(new IZTracePoint { x = p.x, z = p.z, round = pastRound, who = RunnerTag, brk = (byte)(i == 0 ? 1 : 0), fake = 2 });
            }
        }

        /// <summary>Sabotajcı kaçışta kaçana sahte nabız yollar (yakında tuzak varmış gibi).</summary>
        public void RequestFalsePulse() => FalsePulseRpc();

        [Rpc(SendTo.Server)]
        void FalsePulseRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!SabotageMode.Value || sender != SaboteurId.Value || CurrentPhase != IZPhase.Run || FalsePulsesLeft.Value <= 0) return;
            FalsePulsesLeft.Value = FalsePulsesLeft.Value - 1;
            ShowFalsePulseRpc();
        }

        [Rpc(SendTo.Everyone)]
        void ShowFalsePulseRpc()
        {
            if (LocalIsRunner) IZHeartbeat.Fake(3.5f);
        }

        /// <summary>Gözetmen bir tuzak kurar (sunucu kontrol eder).</summary>
        public void PlaceTrap(Vector3 position, IZTrapType type) => PlaceTrapRpc(position, (int)type);

        [Rpc(SendTo.Server)]
        void PlaceTrapRpc(Vector3 position, int type, RpcParams rpcParams = default)
            => ServerPlaceTrap(rpcParams.Receive.SenderClientId, position, (IZTrapType)Mathf.Clamp(type, 0, 3));

        /// <summary>Sunucuda tuzak kur (oyuncu isteği ya da bot). Kurulduysa true.</summary>
        public bool ServerPlaceTrap(ulong sender, Vector3 position, IZTrapType t)
        {
            if (!IsServer || CurrentPhase != IZPhase.Prep || !IsWatcherClient(sender)) return false;
            if (!CanPlace(position, t, out _)) return false;
            position.y = room != null ? room.floorY : position.y;
            Traps.Add(new IZTrap { position = position, type = (byte)t });
            Budget.Value = Budget.Value - Cost(t);
            return true;
        }

        /// <summary>Gözetmen kurduğu bir tuzağı kaldırır (puanı geri gelir).</summary>
        public void RemoveTrap(int index) => RemoveTrapRpc(index);

        [Rpc(SendTo.Server)]
        void RemoveTrapRpc(int index, RpcParams rpcParams = default)
        {
            if (CurrentPhase != IZPhase.Prep || !IsWatcherClient(rpcParams.Receive.SenderClientId)) return;
            if (index < 0 || index >= Traps.Count) return;
            Budget.Value = Budget.Value + Cost(Traps[index].Type);
            Traps.RemoveAt(index);
        }

        /// <summary>Gözetmen kaçış sırasında bir tuzağı yeni yere taşır (denemede bir kez).</summary>
        public void MoveTrap(int index, Vector3 position) => MoveTrapRpc(index, position);

        [Rpc(SendTo.Server)]
        void MoveTrapRpc(int index, Vector3 position, RpcParams rpcParams = default)
            => ServerMoveTrap(rpcParams.Receive.SenderClientId, index, position);

        /// <summary>Sunucuda tuzak taşı (oyuncu isteği ya da bot). Taşındıysa true.</summary>
        public bool ServerMoveTrap(ulong sender, int index, Vector3 position)
        {
            if (!IsServer || CurrentPhase != IZPhase.Run || !IsWatcherClient(sender) || MovesLeft.Value <= 0) return false;
            if (index < 0 || index >= Traps.Count || Traps[index].Spent) return false;
            if (!CanMove(index, position, out _)) return false;
            IZTrap trap = Traps[index];
            trap.position = new Vector3(position.x, room != null ? room.floorY : position.y, position.z);
            Traps[index] = trap;
            MovesLeft.Value = MovesLeft.Value - 1;
            EventRpc((int)IZEvent.TrapMoved, index);
            return true;
        }

        /// <summary>Gözetmen "HAZIRIM" der: hazırlık erken biter.</summary>
        public void WatcherReady() => WatcherReadyRpc();

        [Rpc(SendTo.Server)]
        void WatcherReadyRpc(RpcParams rpcParams = default) => ServerWatcherReady(rpcParams.Receive.SenderClientId);

        /// <summary>Gözetmen hazır (oyuncu isteği ya da bot).</summary>
        public void ServerWatcherReady(ulong sender)
        {
            if (!IsServer || !IsWatcherClient(sender) || Traps.Count == 0) return;
            BeginRun();
        }

        /// <summary>Ev sahibi sonraki denemeyi başlatır: roller değişir.</summary>
        public void NextRound()
        {
            if (!IsServer || CurrentPhase != IZPhase.Result) return;
            if (LastRound)
            {
                Phase.Value = (int)IZPhase.Final;
                EventRpc((int)IZEvent.MatchEnd, Score07.Value - Score13.Value);
                return;
            }
            ulong next = GhostMode || DailyMode ? NetworkManager.ServerClientId // hayalet / günlük: hep sen kaçarsın
                : CoopMode.Value ? SpotterId // ortak kaçış: gözcü sıradaki kaçan olur
                : SabotageMode.Value ? NextIn(RunnerId.Value)
                : TeamMode.Value
                ? NextRunnerOf(1 - RunnerTag)
                : (RunnerId.Value == NetworkManager.ServerClientId ? OtherClient() : NetworkManager.ServerClientId);
            StartRound(next);
        }

        /// <summary>Ev sahibi maçı baştan başlatır (maç sonu ekranında).</summary>
        public void Rematch()
        {
            if (!IsServer || CurrentPhase != IZPhase.Final) return;
            ResetMatch();
            teamTurns[0] = teamTurns[1] = 0;
            StartRound(TeamMode.Value ? NextRunnerOf(0) : NetworkManager.ServerClientId);
        }

        /// <summary>Maç sonunda kapı kime açıldı: 0 = Denek 07, 1 = Denek 13, -1 = berabere.</summary>
        public int Winner
        {
            get
            {
                if (!SabotageMode.Value) return Score07.Value > Score13.Value ? 0 : Score13.Value > Score07.Value ? 1 : -1;
                int a = Score07.Value, b = Score13.Value, c = Score21.Value;
                int top = Mathf.Max(a, Mathf.Max(b, c));
                int n = (a == top ? 1 : 0) + (b == top ? 1 : 0) + (c == top ? 1 : 0);
                if (n > 1) return -1;
                return a == top ? 0 : b == top ? 1 : 2;
            }
        }

        ulong OtherClient()
        {
            if (SoloMode) return BotId;
            foreach (ulong id in NetworkManager.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId && !IZSpectate.IsSpectator(id)) return id;
            return NetworkManager.ServerClientId;
        }

        /// <summary>Herkesi menüye döndürür.</summary>
        public void ReturnToMenu() => ReturnToMenuRpc();

        [Rpc(SendTo.Everyone)]
        void ReturnToMenuRpc()
        {
            IZNet.PendingMessage = null;
            IZNet.QuietLeave = true;
            // ev sahibi biraz bekler ki diğer taraf mesajı alıp kendi isteğiyle ayrılsın
            if (IsServer) StartCoroutine(LeaveLater(0.4f));
            else if (IZNet.Instance != null) IZNet.Instance.Leave();
        }

        IEnumerator LeaveLater(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            IZNet.PendingMessage = null;
            if (IZNet.Instance != null) IZNet.Instance.Leave();
        }

        [Rpc(SendTo.Everyone)]
        void EventRpc(int code, int arg)
        {
            OnEvent?.Invoke((IZEvent)code, arg);
        }

        // ───────────────────────── KURAL KONTROLÜ ─────────────────────────
        /// <summary>Bu noktaya bu tuzak kurulabilir mi? (istemci önizleme ve sunucu aynı kuralı kullanır)</summary>
        public bool CanPlace(Vector3 p, IZTrapType type, out string reason) => CanPlaceCore(p, type, -1, true, out reason);

        /// <summary>Bu tuzak bu noktaya taşınabilir mi? (kaçış sırasında)</summary>
        public bool CanMove(int index, Vector3 p, out string reason)
        {
            reason = "";
            if (index < 0 || index >= Traps.Count) { reason = "Tuzak yok"; return false; }
            if (!CanPlaceCore(p, Traps[index].Type, index, false, out reason)) return false;
            if (runner != null && Flat(p, runner.transform.position) < moveMinDistance) { reason = "Kaçana çok yakın"; return false; }
            return true;
        }

        bool CanPlaceCore(Vector3 p, IZTrapType type, int ignoreIndex, bool checkBudget, out string reason)
        {
            reason = "";
            if (room == null) { reason = "Oda yok"; return false; }
            if (checkBudget && Budget.Value < Cost(type)) { reason = "Bütçe yetmiyor"; return false; }
            Bounds b = room.bounds;
            const float margin = 0.6f;
            if (p.x < b.min.x + margin || p.x > b.max.x - margin || p.z < b.min.z + margin || p.z > b.max.z - margin)
            {
                reason = "Odanın dışı";
                return false;
            }
            if (room.spawnPoint != null && Flat(p, room.spawnPoint.position) < 1.3f) { reason = "Başlangıca çok yakın"; return false; }
            if (room.exitPoint != null && Flat(p, room.exitPoint.position) < 1.3f) { reason = "Çıkışa çok yakın"; return false; }
            if (room.cardStations != null)
                foreach (Transform card in room.cardStations)
                    if (card != null && Flat(p, card.position) < 1.0f) { reason = "Kart istasyonuna çok yakın"; return false; }
            for (int i = 0; i < Traps.Count; i++)
                if (i != ignoreIndex && Flat(p, Traps[i].position) < 0.95f) { reason = "Başka tuzağa çok yakın"; return false; }
            if (room.blockers != null)
            {
                Vector3 probe = new Vector3(p.x, room.floorY + 0.5f, p.z);
                foreach (Collider c in room.blockers)
                    if (c != null && c.enabled && Flat(c.ClosestPoint(probe), probe) < 0.4f) { reason = "Rafa çok yakın"; return false; }
            }
            return true;
        }

        public static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static int CountBits(int v)
        {
            int c = 0;
            while (v != 0) { c += v & 1; v >>= 1; }
            return c;
        }
    }
}
