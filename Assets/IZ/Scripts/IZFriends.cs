// ============================================================================
// İZ · IZFriends.cs
// Mekanik: Arkadaş sistemi (Unity Friends): ad#kod ile ekleme, istek, durum (Menüde / Odada /
//          Oyunda), davet.
// Neden:   Arkadaşlarla kod paylaşmadan hızlıca aynı odaya girmek için.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Friends;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Notifications;
using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Arkadaş sistemi (Unity Friends servisi). Sahneler arası yaşar.
    /// • Her oyuncunun bir adı var (örn. MUHAMMED#4821); arkadaş bu adla eklenir
    /// • İstek gönder / kabul et / reddet / sil
    /// • Durum: Menüde / Odada / Oyunda; oda kurduysan arkadaşların "KATIL" görür
    /// • Davet: arkadaşına oda kodunu yollar, onun ekranında "KATIL" çıkar
    /// İnternet Unity sunucularına ulaşamazsa sadece hata yazar, oyunun geri kalanı etkilenmez.
    /// </summary>
    public class IZFriends : MonoBehaviour
    {
        public static IZFriends Instance { get; private set; }

        [Serializable]
        public class Activity
        {
            public string status = "";
            public string code = "";
        }

        [Serializable]
        public class Invite
        {
            public string code = "";
            public string from = "";
        }

        public struct Entry
        {
            public string id;
            public string name;
            public bool online;
            public string status;
            public string code;
            public bool incoming;
            public bool outgoing;
        }

        public bool Ready { get; private set; }
        public bool Busy { get; private set; }
        public string Error { get; private set; } = "";
        public string Info { get; private set; } = "";
        public string MyName { get; private set; } = "";
        /// <summary>Liste değişti (UI yenilensin).</summary>
        public event Action Changed;
        /// <summary>Davet geldi: (gönderenin adı, oda kodu)</summary>
        public event Action<string, string> InviteReceived;

        string pendingInviteTo;
        float nextPresenceCheck;
        string lastStatus = "", lastCode = "";
        bool initStarted;

        public static IZFriends Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("IZ Arkadaşlar");
            DontDestroyOnLoad(go);
            return go.AddComponent<IZFriends>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (!Ready) return;
            try
            {
                FriendsService.Instance.RelationshipAdded -= OnRelationshipAdded;
                FriendsService.Instance.RelationshipDeleted -= OnRelationshipDeleted;
                FriendsService.Instance.PresenceUpdated -= OnPresenceUpdated;
                FriendsService.Instance.MessageReceived -= OnMessage;
            }
            catch { }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        // ───────────────────────── BAŞLAT ─────────────────────────
        public async void Init()
        {
            if (initStarted && (Ready || Busy)) return;
            initStarted = true;
            Busy = true;
            Error = "";
            Info = "Unity sunucularına bağlanılıyor...";
            Changed?.Invoke();
            try
            {
                Task work = InitCore();
                Task done = await Task.WhenAny(work, Task.Delay(15000));
                if (done != work) throw new TimeoutException("timeout");
                await work;
                Ready = true;
                Info = "";
            }
            catch (Exception e)
            {
                // internet / Unity servisleri yoksa beklenen durum: kırmızı hata değil, uyarı
                if (e is TimeoutException) Debug.LogWarning("İZ Arkadaşlar: Unity sunucularına ulaşılamadı (zaman aşımı).");
                else Debug.LogWarning("İZ Arkadaşlar: " + e.Message);
                Error = Explain(e, "Arkadaşlar açılamadı.");
                Info = "";
            }
            Busy = false;
            Changed?.Invoke();
        }

        async Task InitCore()
        {
            await IZNet.EnsureServices();
            await FriendsService.Instance.InitializeAsync();
            FriendsService.Instance.RelationshipAdded += OnRelationshipAdded;
            FriendsService.Instance.RelationshipDeleted += OnRelationshipDeleted;
            FriendsService.Instance.PresenceUpdated += OnPresenceUpdated;
            FriendsService.Instance.MessageReceived += OnMessage;
            MyName = await AuthenticationService.Instance.GetPlayerNameAsync();
            await PushPresence(true);
        }

        void OnRelationshipAdded(IRelationshipAddedEvent e) => Changed?.Invoke();
        void OnRelationshipDeleted(IRelationshipDeletedEvent e) => Changed?.Invoke();
        void OnPresenceUpdated(IPresenceUpdatedEvent e) => Changed?.Invoke();

        void OnMessage(IMessageReceivedEvent e)
        {
            Invite invite = e.GetAs<Invite>();
            if (invite == null || string.IsNullOrEmpty(invite.code)) return;
            string from = string.IsNullOrEmpty(invite.from) ? NameOf(e.UserId) : invite.from;
            InviteReceived?.Invoke(from, invite.code);
        }

        // ───────────────────────── DURUM (PRESENCE) ─────────────────────────
        void Update()
        {
            if (!Ready || Time.unscaledTime < nextPresenceCheck) return;
            nextPresenceCheck = Time.unscaledTime + 2f;
            _ = PushPresence(false);

            // davet bekleyen var ve oda hazırsa gönder
            if (!string.IsNullOrEmpty(pendingInviteTo) && MyRoomCode() != "")
            {
                string to = pendingInviteTo;
                pendingInviteTo = null;
                SendInvite(to);
            }
        }

        static string MyRoomCode()
        {
            IZNet net = IZNet.Instance;
            NetworkManager nm = NetworkManager.Singleton;
            if (net == null || nm == null || !nm.IsServer || !net.Running) return "";
            return net.RoomCode ?? "";
        }

        async Task PushPresence(bool force)
        {
            NetworkManager nm = NetworkManager.Singleton;
            bool inGame = IZRound.Instance != null;
            bool inRoom = nm != null && nm.IsListening;
            string status = inGame ? "Oyunda" : inRoom ? "Odada" : "Menüde";
            string code = inGame ? "" : MyRoomCode();
            // oda dolduysa (2 kişi) davet kodu yayınlama
            if (nm != null && nm.IsServer && IZLobby.Instance != null && IZLobby.Instance.IsSpawned && nm.ConnectedClientsIds.Count >= IZLobby.Instance.RequiredPlayers) code = "";
            if (!force && status == lastStatus && code == lastCode) return;
            lastStatus = status;
            lastCode = code;
            try
            {
                await FriendsService.Instance.SetPresenceAsync(Availability.Online, new Activity { status = status, code = code });
            }
            catch (Exception e) { Debug.LogWarning("İZ arkadaşlar: durum gönderilemedi. " + e.Message); }
        }

        // ───────────────────────── LİSTE ─────────────────────────
        public List<Entry> Entries()
        {
            List<Entry> list = new List<Entry>();
            if (!Ready) return list;
            try
            {
                foreach (Relationship r in FriendsService.Instance.IncomingFriendRequests)
                    list.Add(new Entry { id = r.Member.Id, name = NameOf(r), incoming = true, status = "seni eklemek istiyor" });
                foreach (Relationship r in FriendsService.Instance.Friends)
                {
                    Presence p = r.Member.Presence;
                    bool online = p != null && p.Availability != Availability.Offline && p.Availability != Availability.Invisible && p.Availability != Availability.Unknown;
                    Activity a = null;
                    try { a = p != null ? p.GetActivity<Activity>() : null; } catch { }
                    list.Add(new Entry
                    {
                        id = r.Member.Id,
                        name = NameOf(r),
                        online = online,
                        status = online ? (a != null && !string.IsNullOrEmpty(a.status) ? a.status : "Çevrimiçi") : "Çevrimdışı",
                        code = online && a != null ? a.code : ""
                    });
                }
                foreach (Relationship r in FriendsService.Instance.OutgoingFriendRequests)
                    list.Add(new Entry { id = r.Member.Id, name = NameOf(r), outgoing = true, status = "istek gönderildi" });
            }
            catch (Exception e) { Debug.LogWarning("İZ arkadaşlar: liste okunamadı. " + e.Message); }
            list.Sort((x, y) =>
            {
                int rx = x.incoming ? 0 : x.online ? 1 : x.outgoing ? 3 : 2;
                int ry = y.incoming ? 0 : y.online ? 1 : y.outgoing ? 3 : 2;
                return rx != ry ? rx.CompareTo(ry) : string.Compare(x.name, y.name, StringComparison.Ordinal);
            });
            return list;
        }

        public int OnlineCount()
        {
            int n = 0;
            foreach (Entry e in Entries()) if (e.online) n++;
            return n;
        }

        public int RequestCount()
        {
            if (!Ready) return 0;
            try { return FriendsService.Instance.IncomingFriendRequests.Count; } catch { return 0; }
        }

        static string NameOf(Relationship r)
        {
            string n = r.Member.Profile != null ? r.Member.Profile.Name : null;
            return string.IsNullOrEmpty(n) ? "Denek " + Short(r.Member.Id) : n;
        }

        static string NameOf(string memberId)
        {
            try
            {
                foreach (Relationship r in FriendsService.Instance.Relationships)
                    if (r.Member.Id == memberId) return NameOf(r);
            }
            catch { }
            return "Denek " + Short(memberId);
        }

        static string Short(string id) => string.IsNullOrEmpty(id) ? "?" : id.Substring(0, Math.Min(4, id.Length)).ToUpperInvariant();

        // ───────────────────────── İŞLEMLER ─────────────────────────
        public void AddByName(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) { Say("Arkadaşının adını yaz (örn. ADI#1234)."); return; }
            if (!name.Contains("#")) { Say("Adın sonundaki # ve 4 rakamı da yaz (örn. ADI#1234). Kendi adın panelin üstünde."); return; }
            Run(async () => { await FriendsService.Instance.AddFriendByNameAsync(name); }, $"{name} için istek gönderildi.", "İstek gönderilemedi.");
        }

        public void Accept(string id) => Run(async () => { await FriendsService.Instance.AddFriendAsync(id); }, "Arkadaş eklendi.", "Kabul edilemedi.");
        public void Decline(string id) => Run(async () => { await FriendsService.Instance.DeleteIncomingFriendRequestAsync(id); }, "İstek reddedildi.", "Reddedilemedi.");
        public void Cancel(string id) => Run(async () => { await FriendsService.Instance.DeleteOutgoingFriendRequestAsync(id); }, "İstek geri çekildi.", "Geri çekilemedi.");
        public void Remove(string id) => Run(async () => { await FriendsService.Instance.DeleteFriendAsync(id); }, "Arkadaş silindi.", "Silinemedi.");

        public void Rename(string name)
        {
            name = (name ?? "").Trim().Replace(" ", "_");
            if (name.Contains("#")) name = name.Substring(0, name.IndexOf('#'));
            if (name.Length < 3) { Say("Ad en az 3 harf olmalı."); return; }
            if (name.Length > 20) name = name.Substring(0, 20);
            Run(async () => { MyName = await AuthenticationService.Instance.UpdatePlayerNameAsync(name); }, "Adın değişti.", "Ad değiştirilemedi.");
        }

        /// <summary>Arkadaşı odana davet et. Oda yoksa önce online oda kurulur, kod hazır olunca davet gider.</summary>
        public void InviteFriend(string id)
        {
            if (MyRoomCode() != "") { SendInvite(id); return; }
            pendingInviteTo = id;
            Say("Oda kuruluyor, hazır olunca davet gidecek...");
            IZMenu.OnHostRequested?.Invoke(false);
        }

        void SendInvite(string id)
        {
            string code = MyRoomCode();
            if (code == "") { Say("Davet için önce bir oda kur."); return; }
            Run(async () => { await FriendsService.Instance.MessageAsync(id, new Invite { code = code, from = MyName }); },
                $"Davet gönderildi ({code}).", "Davet gönderilemedi.");
        }

        public void RefreshNow() => Run(async () => { await FriendsService.Instance.ForceRelationshipsRefreshAsync(); }, "", "Yenilenemedi.");

        async void Run(Func<Task> work, string ok, string failPrefix)
        {
            if (!Ready) { Init(); return; }
            Busy = true;
            Error = "";
            Changed?.Invoke();
            try
            {
                await work();
                Info = ok;
            }
            catch (Exception e)
            {
                Debug.LogWarning("İZ arkadaşlar: " + e);
                Error = Explain(e, failPrefix);
                Info = "";
            }
            Busy = false;
            Changed?.Invoke();
        }

        void Say(string message)
        {
            Info = message;
            Error = "";
            Changed?.Invoke();
        }

        static string Explain(Exception e, string prefix)
        {
            string all = e.ToString().ToLowerInvariant();
            if (all.Contains("not found") || all.Contains("404")) return prefix + " Bu adla bir oyuncu bulunamadı.";
            if (all.Contains("already") || all.Contains("conflict") || all.Contains("409")) return prefix + " Zaten ekli ya da istek zaten gönderilmiş.";
            if (all.Contains("timeout") || all.Contains("timed out") || all.Contains("could not connect") || all.Contains("curl"))
                return prefix + " Unity sunucularına ulaşılamadı (internet yavaş ya da kesik).";
            if (all.Contains("403") || all.Contains("forbidden") || all.Contains("not enabled"))
                return prefix + " Friends servisi Unity Cloud projesinde açık değil.";
            if (all.Contains("project") || all.Contains("401") || all.Contains("unauthorized"))
                return prefix + " Proje Unity Cloud'a bağlı değil.";
            return prefix + " Ayrıntı Console'da.";
        }
    }
}
