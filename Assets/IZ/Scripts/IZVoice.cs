// ============================================================================
// İZ · IZVoice.cs
// Mekanik: Oyun içi sesli sohbet (Unity Vivox): lobide herkes aynı kanalda, 2v2'de takım kanalları,
//          1v1'de ortak kanal.
// Neden:   Blöf ve iletişim oyunun parçası; 2v2'de takımın kendi arasında konuşabilmesi için.
// ============================================================================

using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Oyun içi sesli sohbet (Unity Vivox). Kendi kendine kurulur, sahneye eklemek gerekmez.
    /// Lobi ve sonuç ekranı: herkes aynı kanalda. Gözcülü 2v2 maç boyunca: her takım kendi kanalında
    /// (kaçan + gözcü / iki gözetmen). 1v1'de kanal ortak: blöf sesle de yapılır.
    /// Tek kişilik (bota karşı) modda kapalı. Varsayılan bas-konuş: V.
    /// </summary>
    public class IZVoice : MonoBehaviour
    {
        const string MsgName = "IZ_SES_KANAL";

        public static IZVoice Instance { get; private set; }

        static string roomKey;       // host üretir, bağlanan herkese yollar
        static bool vivoxInitDone;

        NetworkManager hooked;
        string curChannel;
        bool loggedIn, busy, micOpen = true, eventsHooked;
        float nextTry, lastVolume = -1f;
        readonly Dictionary<VivoxParticipant, Action> watchers = new Dictionary<VivoxParticipant, Action>();
        readonly List<VivoxParticipant> participants = new List<VivoxParticipant>();

        Text hudText;
        GameObject hud;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; roomKey = null; vivoxInitDone = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("IZVoice");
            DontDestroyOnLoad(go);
            go.AddComponent<IZVoice>();
        }

        void Awake() { Instance = this; BuildHud(); }

        void OnDestroy()
        {
            Unhook();
            UnhookVivox();
            if (Instance == this) Instance = null;
        }

        // ───────────── ağ: kanal anahtarını paylaş ─────────────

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

        void OnServerStarted() { roomKey = "iz" + Guid.NewGuid().ToString("N").Substring(0, 12); }

        void OnClientStarted()
        {
            if (hooked == null || hooked.CustomMessagingManager == null) return;
            hooked.CustomMessagingManager.UnregisterNamedMessageHandler(MsgName);
            hooked.CustomMessagingManager.RegisterNamedMessageHandler(MsgName, (sender, reader) =>
            {
                reader.ReadValueSafe(out FixedString64Bytes key);
                roomKey = key.ToString();
            });
        }

        void OnClientConnected(ulong id)
        {
            if (hooked == null || !hooked.IsServer || id == NetworkManager.ServerClientId || string.IsNullOrEmpty(roomKey)) return;
            using (FastBufferWriter w = new FastBufferWriter(80, Allocator.Temp))
            {
                w.WriteValueSafe(new FixedString64Bytes(roomKey));
                hooked.CustomMessagingManager.SendNamedMessage(MsgName, id, w, NetworkDelivery.Reliable);
            }
        }

        void OnStopped(bool wasHost)
        {
            roomKey = null;
            Disconnect();
        }

        // ───────────── hangi kanalda olmalıyım ─────────────

        string Desired()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || string.IsNullOrEmpty(roomKey)) return null;
            if (IZRound.SoloMode || IZSettings.VoiceMode == 2) return null;
            IZRound r = IZRound.Instance;
            if (r != null && r.IsSpawned && r.TeamMode.Value && r.CurrentPhase != IZPhase.Final && !IZSpectate.Local)
                return roomKey + "_t" + r.TeamOf(nm.LocalClientId);
            return roomKey + "_all";
        }

        void Update()
        {
            HookNetwork();
            string want = Desired();
            if (!busy && want != curChannel && Time.unscaledTime >= nextTry) Sync(want);
            UpdateMic();
            UpdateVolume();
            UpdateHud();
        }

        async void Sync(string want)
        {
            busy = true;
            try
            {
                if (want != null && !loggedIn) await Login();
                if (!loggedIn) return;
                if (curChannel != null && curChannel != want)
                {
                    string old = curChannel;
                    curChannel = null;
                    ClearParticipants();
                    await VivoxService.Instance.LeaveChannelAsync(old);
                }
                if (want != null && curChannel == null)
                {
                    await VivoxService.Instance.JoinGroupChannelAsync(want, ChatCapability.AudioOnly);
                    curChannel = want;
                    micOpen = true;   // UpdateMic doğru duruma çeker
                }
                if (want == null) await Logout();
            }
            catch (Exception e)
            {
                // internet yok / Vivox panelde açılmamış: oyun sesli sohbetsiz devam eder, 15 sn sonra yeniden dener
                Debug.LogWarning("[İZ Ses] Sesli sohbet bağlanamadı: " + e.Message);
                nextTry = Time.unscaledTime + 15f;
            }
            finally { busy = false; }
        }

        async System.Threading.Tasks.Task Login()
        {
            await IZNet.EnsureServices();
            if (!vivoxInitDone)
            {
                try { await VivoxService.Instance.InitializeAsync(); }
                catch (Exception e) { if (!e.Message.ToLowerInvariant().Contains("already")) throw; }
                vivoxInitDone = true;
            }
            HookVivox();
            if (!VivoxService.Instance.IsLoggedIn)
            {
                ulong id = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
                await VivoxService.Instance.LoginAsync(new LoginOptions
                {
                    DisplayName = id.ToString(),
                    ParticipantUpdateFrequency = ParticipantPropertyUpdateFrequency.FivePerSecond
                });
            }
            loggedIn = true;
            lastVolume = -1f;
        }

        async System.Threading.Tasks.Task Logout()
        {
            if (!loggedIn) return;
            loggedIn = false;
            ClearParticipants();
            await VivoxService.Instance.LogoutAsync();
        }

        async void Disconnect()
        {
            if (!loggedIn) { curChannel = null; return; }
            busy = true;
            try
            {
                curChannel = null;
                ClearParticipants();
                await VivoxService.Instance.LeaveAllChannelsAsync();
                await Logout();
            }
            catch (Exception e) { Debug.LogWarning("[İZ Ses] Çıkış: " + e.Message); loggedIn = false; }
            finally { busy = false; }
        }

        // ───────────── mikrofon ve ses ─────────────

        void UpdateMic()
        {
            if (!loggedIn || curChannel == null) return;
            bool talk;
            if (IZSettings.VoiceMode == 1) talk = true;
            else
            {
                Keyboard kb = Keyboard.current;
                talk = kb != null && kb.vKey.isPressed && !Typing();
            }
            if (talk == micOpen) return;
            micOpen = talk;
            if (talk) VivoxService.Instance.UnmuteInputDevice();
            else VivoxService.Instance.MuteInputDevice();
        }

        static bool Typing()
        {
            EventSystem es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return false;
            InputField f = es.currentSelectedGameObject.GetComponent<InputField>();
            return f != null && f.isFocused;
        }

        void UpdateVolume()
        {
            if (!loggedIn) return;
            float v = IZSettings.Voice * IZSettings.Master;
            if (Mathf.Abs(v - lastVolume) < 0.01f) return;
            lastVolume = v;
            if (v < 0.01f) { VivoxService.Instance.MuteOutputDevice(); return; }
            VivoxService.Instance.UnmuteOutputDevice();
            // Vivox aralığı -50…+50 (0 = normal). %100 hafif yükseltir.
            VivoxService.Instance.SetOutputDeviceVolume(Mathf.RoundToInt(Mathf.Lerp(-40f, 8f, v)));
        }

        // ───────────── katılımcılar (kim konuşuyor) ─────────────

        void HookVivox()
        {
            if (eventsHooked) return;
            eventsHooked = true;
            VivoxService.Instance.ParticipantAddedToChannel += OnParticipantAdded;
            VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipantRemoved;
        }

        void UnhookVivox()
        {
            if (!eventsHooked) return;
            eventsHooked = false;
            ClearParticipants();
            try
            {
                VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantAdded;
                VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantRemoved;
            }
            catch (Exception) { }
        }

        void OnParticipantAdded(VivoxParticipant p)
        {
            if (p == null || watchers.ContainsKey(p)) return;
            Action a = () => { };
            p.ParticipantSpeechDetected += a;
            watchers[p] = a;
            participants.Add(p);
        }

        void OnParticipantRemoved(VivoxParticipant p)
        {
            if (p == null) return;
            if (watchers.TryGetValue(p, out Action a)) p.ParticipantSpeechDetected -= a;
            watchers.Remove(p);
            participants.Remove(p);
        }

        void ClearParticipants()
        {
            foreach (KeyValuePair<VivoxParticipant, Action> kv in watchers)
                if (kv.Key != null) kv.Key.ParticipantSpeechDetected -= kv.Value;
            watchers.Clear();
            participants.Clear();
        }

        static string NameOf(VivoxParticipant p)
        {
            if (ulong.TryParse(p.DisplayName, out ulong id))
            {
                if (IZRound.Instance != null && IZRound.Instance.IsSpawned) return IZRound.SubjectName(id);
                return id == NetworkManager.ServerClientId ? "KURUCU" : "DENEK " + id;
            }
            return p.DisplayName;
        }

        // ───────────── küçük gösterge (sol alt) ─────────────

        void BuildHud()
        {
            GameObject c = new GameObject("IZVoiceHud");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;

            GameObject t = new GameObject("Metin");
            t.transform.SetParent(c.transform, false);
            RectTransform r = t.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 0);
            r.anchoredPosition = new Vector2(28, 24);
            r.sizeDelta = new Vector2(620, 90);
            hudText = t.AddComponent<Text>();
            hudText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hudText.fontSize = 18;
            hudText.alignment = TextAnchor.LowerLeft;
            hudText.raycastTarget = false;
            hudText.supportRichText = true;
            Outline o = t.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.8f);
            hud = c;
            hud.SetActive(false);
        }

        void UpdateHud()
        {
            bool show = loggedIn && curChannel != null;
            if (hud.activeSelf != show) hud.SetActive(show);
            if (!show) return;
            if (IZMenu.Instance != null && IZMenu.Instance.eyebrowText != null && hudText.font != IZMenu.Instance.eyebrowText.font)
                hudText.font = IZMenu.Instance.eyebrowText.font;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (VivoxParticipant p in participants)
                if (p != null && !p.IsSelf && p.SpeechDetected)
                    sb.Append("<color=#2ec4b6>● ").Append(NameOf(p)).Append("</color>\n");

            bool team = curChannel.Contains("_t");
            string ch = team ? "TAKIM KANALI" : "ORTAK KANAL";
            string mic = IZSettings.VoiceMode == 1 ? "<color=#f28c28>MİKROFON AÇIK</color>"
                : micOpen ? "<color=#f28c28>● KONUŞUYORSUN</color>" : "V · BAS KONUŞ";
            sb.Append("<color=#7d8a88>SES · ").Append(ch).Append("</color>   ").Append(mic);
            hudText.text = sb.ToString();
        }
    }
}
