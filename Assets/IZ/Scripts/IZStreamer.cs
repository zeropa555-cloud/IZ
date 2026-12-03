// ============================================================================
// İZ · IZStreamer.cs
// Mekanik: Yayıncı modu: Twitch sohbeti rotayı tahmin eder (!AB !AC !BC); kaçış bitince 'sohbet
//          seni %X okudu' çıkar.
// Neden:   Okuma fikrini izleyiciye taşımak; yayında oyunun yayılması için.
// ============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Yayıncı modu: Twitch sohbeti oyuna katılır (giriş gerekmez, sohbeti anonim okur).
    ///  • Yayıncı KAÇAN iken (hazırlıkta) izleyiciler rotayı tahmin eder: !AB  !AC  !BC
    ///    Kaçış bitince "sohbet seni %X okudu" çıkar. Oyuna etkisi yok, sadece tahmin.
    ///  • Yayıncı GÖZETMEN iken izleyiciler tuzak önerir: !A  !B  !C  (hangi kartın yoluna)
    ///    Öneri sadece ekranda görünür, kararı yayıncı verir.
    /// Kanal adı "demo" yazılırsa sahte izleyicilerle çalışır (yayın olmadan sunumda göstermek için).
    /// Kendi kendine kurulur. Menüde sağ üstte YAYINCI MODU butonu.
    /// </summary>
    public class IZStreamer : MonoBehaviour
    {
        const string PrefChannel = "IZ_YayinKanal", PrefOn = "IZ_YayinAcik";
        static readonly string[] Routes = { "AB", "AC", "BC" };
        static readonly string[] Cards = { "A", "B", "C" };

        public static string Channel
        {
            get => PlayerPrefs.GetString(PrefChannel, "");
            set { PlayerPrefs.SetString(PrefChannel, (value ?? "").Trim().TrimStart('#').ToLowerInvariant()); PlayerPrefs.Save(); }
        }
        public static bool On
        {
            get => PlayerPrefs.GetInt(PrefOn, 0) == 1 && Channel.Length > 0;
            set { PlayerPrefs.SetInt(PrefOn, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        static bool Demo => Channel == "demo";

        static IZStreamer instance;

        // sohbet bağlantısı (arka plan iş parçacığı)
        class StopFlag { public volatile bool stop; }
        StopFlag flag;
        string connectedChannel;
        readonly ConcurrentQueue<KeyValuePair<string, string>> inbox = new ConcurrentQueue<KeyValuePair<string, string>>();
        volatile string chatState = "";

        // oylama
        enum VoteKind { None, Route, Trap }
        VoteKind kind;
        readonly Dictionary<string, string> votes = new Dictionary<string, string>();
        IZRound round;
        int lastPhase = -1;
        float demoNext;
        string demoBias;
        string resultLine;
        float resultUntil;

        // arayüz
        GameObject menuButton, popup;
        Text menuText, overlay, popupStatus, popupToggle;
        InputField channelInput;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZStreamer");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZStreamer>();
        }

        void Awake() { BuildUi(); }
        void OnDestroy() { StopChat(); }
        void OnApplicationQuit() { StopChat(); }

        // ───────────── Twitch sohbeti ─────────────

        void EnsureChat()
        {
            string want = On && !Demo ? Channel : null;
            if (want == connectedChannel) return;
            StopChat();
            connectedChannel = want;
            if (want == null) { chatState = Demo && On ? "DEMO SOHBET" : ""; return; }
            StopFlag f = flag = new StopFlag();
            new Thread(() => ChatLoop(want, f)) { IsBackground = true, Name = "IZ Twitch" }.Start();
        }

        void StopChat()
        {
            if (flag != null) flag.stop = true;
            flag = null;
            connectedChannel = null;
        }

        void ChatLoop(string channel, StopFlag f)
        {
            System.Random rnd = new System.Random();
            while (!f.stop)
            {
                try
                {
                    chatState = "BAĞLANIYOR";
                    using (TcpClient tcp = new TcpClient("irc.chat.twitch.tv", 6667))
                    using (NetworkStream ns = tcp.GetStream())
                    using (StreamReader r = new StreamReader(ns))
                    using (StreamWriter w = new StreamWriter(ns) { NewLine = "\r\n", AutoFlush = true })
                    {
                        tcp.ReceiveTimeout = 1000;
                        // justinfan = Twitch'in anonim, salt-okunur sohbet girişi
                        w.WriteLine("NICK justinfan" + rnd.Next(10000, 99999));
                        w.WriteLine("JOIN #" + channel);
                        chatState = "BAĞLI  ·  #" + channel;
                        while (!f.stop && tcp.Connected)
                        {
                            string line;
                            try { line = r.ReadLine(); }
                            catch (IOException) { continue; } // zaman aşımı: durmamız gerekiyor mu diye bak
                            if (line == null) break;
                            if (line.StartsWith("PING")) { w.WriteLine("PONG" + line.Substring(4)); continue; }
                            int p = line.IndexOf(" PRIVMSG #", StringComparison.Ordinal);
                            if (p <= 1 || line[0] != ':') continue;
                            int bang = line.IndexOf('!');
                            int colon = line.IndexOf(" :", p, StringComparison.Ordinal);
                            if (bang <= 1 || colon < 0) continue;
                            inbox.Enqueue(new KeyValuePair<string, string>(line.Substring(1, bang - 1), line.Substring(colon + 2)));
                        }
                    }
                }
                catch (Exception e)
                {
                    chatState = "BAĞLANAMADI";
                    Debug.LogWarning("[İZ Yayın] Twitch sohbetine bağlanılamadı: " + e.Message);
                }
                for (int i = 0; i < 50 && !f.stop; i++) Thread.Sleep(100); // 5 sn sonra yeniden dene
            }
        }

        // ───────────── oylama ─────────────

        void Update()
        {
            EnsureChat();
            round = IZRound.Instance != null && IZRound.Instance.IsSpawned ? IZRound.Instance : null;
            UpdatePhase();
            while (inbox.TryDequeue(out KeyValuePair<string, string> m)) Vote(m.Key, m.Value);
            if (On && Demo) DemoVotes();
            UpdateUi();
        }

        void UpdatePhase()
        {
            int phase = round != null ? (int)round.CurrentPhase : -1;
            if (phase == lastPhase) return;
            int prev = lastPhase;
            lastPhase = phase;

            if (phase == (int)IZPhase.Prep && On)
            {
                votes.Clear();
                kind = round.LocalIsRunner ? VoteKind.Route : round.LocalIsWatcher ? VoteKind.Trap : VoteKind.None;
                demoBias = Routes[UnityEngine.Random.Range(0, 3)];
                return;
            }
            if (phase == (int)IZPhase.Result && prev == (int)IZPhase.Run && kind == VoteKind.Route && votes.Count > 0)
            {
                string taken = TakenRoute(round.CardsMask.Value);
                int right = 0;
                foreach (string v in votes.Values) if (v == taken) right++;
                int pct = Mathf.RoundToInt(100f * right / votes.Count);
                resultLine = taken == null
                    ? $"SOHBET TAHMİNİ  ·  {votes.Count} oy  ·  rota tamamlanmadı"
                    : $"SOHBET SENİ %{pct} OKUDU  ·  {right}/{votes.Count} kişi {taken} dedi";
                resultUntil = Time.unscaledTime + 9f;
            }
            if (phase != (int)IZPhase.Prep && phase != (int)IZPhase.Run) kind = VoteKind.None;
        }

        static string TakenRoute(int mask)
        {
            string s = "";
            for (int i = 0; i < 3; i++) if ((mask & (1 << i)) != 0) s += Cards[i];
            return s.Length == 2 ? s : null;
        }

        void Vote(string user, string msg)
        {
            if (kind == VoteKind.None || round == null || round.CurrentPhase != IZPhase.Prep) return; // kaçış başlayınca oylar kilitlenir
            string t = msg.Trim().ToUpperInvariant();
            if (t.StartsWith("!")) t = t.Substring(1);
            if (kind == VoteKind.Route)
            {
                if (t == "BA") t = "AB"; else if (t == "CA") t = "AC"; else if (t == "CB") t = "BC";
                if (Array.IndexOf(Routes, t) < 0) return;
            }
            else if (Array.IndexOf(Cards, t) < 0) return;
            votes[user] = t; // herkesin tek oyu var, fikrini değiştirebilir
        }

        void DemoVotes()
        {
            if (kind == VoteKind.None || Time.unscaledTime < demoNext) return;
            demoNext = Time.unscaledTime + UnityEngine.Random.Range(0.15f, 0.6f);
            string user = "izleyici" + UnityEngine.Random.Range(1, 400);
            string pick;
            if (kind == VoteKind.Route) pick = UnityEngine.Random.value < 0.5f ? demoBias : Routes[UnityEngine.Random.Range(0, 3)];
            else pick = UnityEngine.Random.value < 0.5f ? demoBias.Substring(0, 1) : Cards[UnityEngine.Random.Range(0, 3)];
            Vote(user, "!" + pick);
        }

        string Tally(string[] options)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            int best = 0;
            foreach (string o in options) { int n = Count(o); if (n > best) best = n; }
            foreach (string o in options)
            {
                int n = Count(o);
                bool lead = n > 0 && n == best;
                sb.Append(lead ? "<color=#B98CFF>" : "<color=#7d8a88>").Append(o).Append(' ').Append(n).Append("</color>   ");
            }
            return sb.ToString();
        }

        int Count(string o) { int n = 0; foreach (string v in votes.Values) if (v == o) n++; return n; }

        // ───────────── arayüz ─────────────

        void BuildUi()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZStreamerCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 84;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // menü butonu (haftanın deneyinin altında)
            menuButton = Box(c.transform, "YayinciModu", new Vector2(1, 1), new Vector2(-70, -542), new Vector2(300, 48), new Color(0.09f, 0.15f, 0.17f, 1f));
            Button mb = menuButton.AddComponent<Button>();
            Tint(mb);
            mb.onClick.AddListener(() => { popup.SetActive(!popup.activeSelf); channelInput.text = Channel; });
            Bar(menuButton.transform, new Color(0.57f, 0.27f, 1f));
            menuText = Label(menuButton.transform, 15, TextAnchor.MiddleCenter);

            // açılır küçük panel: kanal adı + aç/kapat
            popup = Box(c.transform, "YayinciPaneli", new Vector2(1, 1), new Vector2(-380, -542), new Vector2(460, 210), new Color(0.04f, 0.07f, 0.08f, 0.97f));
            Text title = Label(popup.transform, 16, TextAnchor.UpperLeft, new Vector2(20, -14), new Vector2(-20, -14));
            title.text = "<color=#B98CFF>YAYINCI MODU  ·  TWITCH</color>\n<size=13><color=#7d8a88>Kanal adını yaz. Giriş gerekmez. Yayın yoksa: demo</color></size>";
            GameObject inGo = Box(popup.transform, "Kanal", new Vector2(0, 1), new Vector2(20, -74), new Vector2(420, 42), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(0, 1));
            Text inText = Label(inGo.transform, 18, TextAnchor.MiddleLeft, new Vector2(12, 0), new Vector2(-12, 0));
            inText.supportRichText = false;
            Text ph = Label(inGo.transform, 18, TextAnchor.MiddleLeft, new Vector2(12, 0), new Vector2(-12, 0));
            ph.text = "kanal_adi  ya da  demo";
            ph.color = new Color(0.45f, 0.53f, 0.55f);
            channelInput = inGo.AddComponent<InputField>();
            channelInput.textComponent = inText;
            channelInput.placeholder = ph;
            channelInput.onEndEdit.AddListener(v => Channel = v);
            GameObject tg = Box(popup.transform, "AcKapat", new Vector2(0, 1), new Vector2(20, -128), new Vector2(200, 46), new Color(0.09f, 0.15f, 0.17f, 1f), new Vector2(0, 1));
            Button tb = tg.AddComponent<Button>();
            Tint(tb);
            tb.onClick.AddListener(() => { Channel = channelInput.text; On = !On; });
            Bar(tg.transform, new Color(0.57f, 0.27f, 1f));
            popupToggle = Label(tg.transform, 16, TextAnchor.MiddleCenter);
            popupStatus = Label(popup.transform, 14, TextAnchor.MiddleLeft, new Vector2(236, 0), new Vector2(-20, 0));
            RectTransform ps = popupStatus.rectTransform;
            ps.anchorMin = new Vector2(0, 1); ps.anchorMax = new Vector2(1, 1); ps.pivot = new Vector2(0, 1);
            ps.anchoredPosition = new Vector2(236, -128); ps.sizeDelta = new Vector2(-256, 46);
            popup.SetActive(false);

            // oyun içi sohbet kutusu (sol üst, HUD'un altında)
            GameObject ov = Box(c.transform, "SohbetOylari", new Vector2(0, 1), new Vector2(28, -150), new Vector2(560, 120), new Color(0, 0, 0, 0), new Vector2(0, 1));
            ov.GetComponent<Image>().raycastTarget = false;
            overlay = Label(ov.transform, 18, TextAnchor.UpperLeft);
            overlay.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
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

        void Bar(Transform parent, Color c)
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

        Text Label(Transform parent, int size, TextAnchor align, Vector2? offMin = null, Vector2? offMax = null)
        {
            GameObject g = new GameObject("Yazı");
            g.transform.SetParent(parent, false);
            RectTransform r = g.AddComponent<RectTransform>();
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = offMin ?? Vector2.zero; r.offsetMax = offMax ?? Vector2.zero;
            Text t = g.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = new Color(0.74f, 0.82f, 0.84f);
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        void UpdateUi()
        {
            IZMenu menu = IZMenu.Instance;
            Font f = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : null;
            if (f != null && menuText.font != f)
                foreach (Text t in GetComponentsInChildren<Text>(true)) t.font = f;

            bool showMenu = menu != null && menu.SideButtonsVisible;
            if (menuButton.activeSelf != showMenu) menuButton.SetActive(showMenu);
            if (!showMenu && popup.activeSelf) popup.SetActive(false);
            if (showMenu)
                menuText.text = (On ? "<color=#B98CFF>● </color>" : "") + "YAYINCI MODU  ·  " + (On ? (Demo ? "DEMO" : "AÇIK") : "KAPALI");
            if (popup.activeSelf)
            {
                popupToggle.text = On ? "KAPAT" : "AÇ";
                popupStatus.text = On ? (Demo ? "DEMO SOHBET" : chatState) : "";
            }

            // oyun içi
            string txt = "";
            if (On && round != null)
            {
                if (kind == VoteKind.Route)
                    txt = "<color=#B98CFF>SOHBET ROTANI TAHMİN EDİYOR</color>  <color=#7d8a88>!AB !AC !BC</color>\n"
                        + Tally(Routes) + "\n<color=#7d8a88>" + votes.Count + " oy" + (round.CurrentPhase == IZPhase.Run ? "  ·  kilitlendi" : "") + "</color>";
                else if (kind == VoteKind.Trap)
                    txt = "<color=#B98CFF>SOHBETİN TUZAK ÖNERİSİ</color>  <color=#7d8a88>!A !B !C · hangi kartın yolu</color>\n"
                        + Tally(Cards) + "\n<color=#7d8a88>" + votes.Count + " oy</color>";
                if (resultUntil > Time.unscaledTime && !string.IsNullOrEmpty(resultLine))
                    txt = "<color=#B98CFF>" + resultLine + "</color>";
            }
            if (overlay.text != txt) overlay.text = txt;
        }
    }
}
