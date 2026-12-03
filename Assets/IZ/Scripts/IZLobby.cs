// ============================================================================
// İZ · IZLobby.cs
// Mekanik: Bağlantı odasının ortak durumu: kim bağlı, kim hazır, geri sayım; ikisi hazır olunca iki
//          bilgisayarı birlikte oyun sahnesine geçirir.
// Neden:   İki oyuncunun sahneye aynı anda ve senkron girmesi için.
// ============================================================================

using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IZ
{
    /// <summary>
    /// Bağlantı odasının ortak durumu (giriş sahnesinde, sahneye yerleşik ağ nesnesi).
    /// Sunucu yazar, iki taraf okur: Denek 13 bağlı mı, kim hazır, geri sayım kaçta.
    /// İkisi de hazır olunca 3-2-1 sayar ve iki bilgisayarı birlikte oyun sahnesine geçirir.
    /// </summary>
    public class IZLobby : NetworkBehaviour
    {
        public static IZLobby Instance { get; private set; }

        public NetworkVariable<bool> Joined13 = new NetworkVariable<bool>();
        public NetworkVariable<bool> Ready07 = new NetworkVariable<bool>();
        public NetworkVariable<bool> Ready13 = new NetworkVariable<bool>();
        /// <summary>-1: sayım yok, 3..1: sayıyor, 0: geçiliyor</summary>
        public NetworkVariable<int> Countdown = new NetworkVariable<int>(-1);
        /// <summary>2v2 gözcülü mod (ev sahibi seçer).</summary>
        public NetworkVariable<bool> TeamMode = new NetworkVariable<bool>(false);
        /// <summary>3 kişilik sabotaj modu (Denek 07, 13, 21; roller sırayla döner).</summary>
        public NetworkVariable<bool> SabotageMode = new NetworkVariable<bool>(false);
        /// <summary>Ortak kaçış: 2 oyuncu birlikte ARGOS'a (bot gözetmen) karşı.</summary>
        public NetworkVariable<bool> CoopMode = new NetworkVariable<bool>(false);
        /// <summary>Bağlı oyuncu sayısı (ev sahibi dahil).</summary>
        public NetworkVariable<int> Players = new NetworkVariable<int>(1);
        /// <summary>Hazır olan misafirler.</summary>
        public NetworkList<ulong> ReadyGuests;

        Coroutine countdownRoutine;

        public int RequiredPlayers => TeamMode.Value ? 4 : SabotageMode.Value ? 3 : 2;
        public int GuestCount => Mathf.Max(0, Players.Value - 1);

        public bool LocalReady => IsServer ? Ready07.Value : (ReadyGuests != null && ReadyGuests.Contains(NetworkManager.LocalClientId));

        /// <summary>Oyuncuların sırası (seyirciler hariç, küçükten büyüğe). Lobi kartları buna göre dolar.</summary>
        public NetworkList<ulong> PlayerIds;

        void Awake()
        {
            ReadyGuests = new NetworkList<ulong>();
            PlayerIds = new NetworkList<ulong>();
        }

        /// <summary>Ev sahibi modu değiştirir (1v1 ↔ 2v2). Hazırlar sıfırlanır.</summary>
        /// <summary>Mod: 0 = 1v1, 1 = 2v2 gözcülü, 2 = 3 kişilik sabotaj (sunucu).</summary>
        public void SetMode(int mode)
        {
            if (!IsServer || Countdown.Value == 0) return;
            SabotageMode.Value = mode == 2;
            CoopMode.Value = mode == 3;
            SetTeamMode(mode == 1);
        }

        /// <summary>0 = 1v1, 1 = 2v2, 2 = sabotaj, 3 = ortak kaçış.</summary>
        public int Mode => TeamMode.Value ? 1 : SabotageMode.Value ? 2 : CoopMode.Value ? 3 : 0;

        public void SetTeamMode(bool value)
        {
            if (!IsServer || Countdown.Value == 0) return;
            TeamMode.Value = value;
            Ready07.Value = false;
            ReadyGuests.Clear();
            Ready13.Value = false;
            StopCountdown();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (!IsServer) return;
            NetworkManager.OnClientConnectedCallback += OnConnected;
            NetworkManager.OnClientDisconnectCallback += OnDisconnected;
            Joined13.Value = PlayerCount() > 1;
            Players.Value = PlayerCount();
            Ready07.Value = false;
            Ready13.Value = false;
            ReadyGuests.Clear();
            Countdown.Value = -1;
            Recount();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnConnected;
                NetworkManager.OnClientDisconnectCallback -= OnDisconnected;
            }
            if (Instance == this) Instance = null;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnConnected(ulong id)
        {
            Recount();
        }

        void OnDisconnected(ulong id)
        {
            if (id == NetworkManager.ServerClientId) return;
            int count = 0;
            foreach (ulong c in NetworkManager.ConnectedClientsIds) if (c != id && !IZSpectate.IsSpectator(c)) count++;
            Players.Value = count;
            Joined13.Value = count > 1;
            ReadyGuests.Remove(id);
            Ready13.Value = AllGuestsReady();
            PlayerIds.Remove(id);
            if (!IZSpectate.IsSpectator(id)) StopCountdown(); // seyirci çıkınca geri sayım durmasın
        }

        /// <summary>Oyuncu sayısı (seyirciler hariç).</summary>
        int PlayerCount()
        {
            int n = 0;
            foreach (ulong c in NetworkManager.ConnectedClientsIds) if (!IZSpectate.IsSpectator(c)) n++;
            return n;
        }

        /// <summary>Bağlanan biri oyuncu mu seyirci mi belli olunca sayıları yenile (sunucu).</summary>
        public void Recount()
        {
            if (!IsServer) return;
            System.Collections.Generic.List<ulong> ids = new System.Collections.Generic.List<ulong>();
            foreach (ulong c in NetworkManager.ConnectedClientsIds) if (!IZSpectate.IsSpectator(c)) ids.Add(c);
            ids.Sort();
            PlayerIds.Clear();
            foreach (ulong c in ids) PlayerIds.Add(c);
            Players.Value = PlayerCount();
            Joined13.Value = Players.Value > 1;
            Ready13.Value = AllGuestsReady();
            Evaluate();
        }

        bool AllGuestsReady()
        {
            int guests = 0, ready = 0;
            foreach (ulong c in NetworkManager.ConnectedClientsIds)
            {
                if (c == NetworkManager.ServerClientId || IZSpectate.IsSpectator(c)) continue;
                guests++;
                if (ReadyGuests.Contains(c)) ready++;
            }
            return guests > 0 && ready == guests;
        }

        /// <summary>Hazır / iptal (her iki taraf çağırabilir).</summary>
        public void SetReady(bool value) => SetReadyRpc(value);

        [Rpc(SendTo.Server)]
        void SetReadyRpc(bool value, RpcParams rpcParams = default)
        {
            if (Countdown.Value == 0) return; // geçiş başladı, artık geri alınamaz
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender == NetworkManager.ServerClientId) Ready07.Value = value;
            else
            {
                if (value && !ReadyGuests.Contains(sender)) ReadyGuests.Add(sender);
                if (!value) ReadyGuests.Remove(sender);
                Ready13.Value = AllGuestsReady();
            }
            Evaluate();
        }

        void Evaluate()
        {
            bool all = Joined13.Value && Ready07.Value && Ready13.Value && Players.Value == RequiredPlayers;
            if (all && countdownRoutine == null) countdownRoutine = StartCoroutine(CountdownRoutine());
            else if (!all) StopCountdown();
        }

        void StopCountdown()
        {
            if (countdownRoutine != null) StopCoroutine(countdownRoutine);
            countdownRoutine = null;
            if (IsServer && Countdown.Value > 0) Countdown.Value = -1;
        }

        IEnumerator CountdownRoutine()
        {
            for (int i = 3; i >= 1; i--)
            {
                Countdown.Value = i;
                yield return new WaitForSecondsRealtime(1f);
            }
            Countdown.Value = 0;
            countdownRoutine = null;
            IZRound.PendingTeamMode = TeamMode.Value;
            IZRound.PendingSabotage = SabotageMode.Value;
            IZRound.PendingCoop = CoopMode.Value;
            yield return new WaitForSecondsRealtime(0.4f);
            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(IZNet.ChosenGameScene, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogWarning("İZ: oyun sahnesi yüklenemedi: " + status + " (Build Settings'te IZ_Oyun var mı?)");
                Countdown.Value = -1;
                Ready07.Value = false;
                Ready13.Value = false;
                ReadyGuests.Clear();
            }
        }
    }
}
