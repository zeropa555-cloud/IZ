// ============================================================================
// İZ · IZProfile.cs
// Mekanik: Oyuncu profili ve okuma sıralaması: her maç sonunda okuma puanı güncellenir; rütbe
//          Çaylak Denek'ten ARGOS'un Gözü'ne.
// Neden:   Kazanmanın yanında 'ne kadar iyi okudun' becerisini ödüllendirmek için.
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Oyuncu profili ve OKUMA SIRALAMASI (bu bilgisayarda, kalıcı). Her maç sonunda okuma puanı (rating) güncellenir;
    /// puana göre rütbe: Çaylak Denek → … → ARGOS'un Gözü. İnternet gerektirmez.
    /// </summary>
    [Serializable]
    public class IZProfileData
    {
        public string name = "";
        public int rating = 1000;
        public int matches, wins, ties, botMatches;
        public int watchRounds, readSum, bestRead;
        public int runRounds, escapes, caught;
        public int bestRating = 1000;
        public List<IZMatchEntry> history = new List<IZMatchEntry>();
    }

    [Serializable]
    public class IZMatchEntry
    {
        public string date, room, opponent;
        public int myScore, oppScore, delta, rating, avgRead;
        public bool bot;
    }

    public static class IZProfile
    {
        const string Key = "IZ_Profil";
        static IZProfileData data;

        public static readonly (int min, string title)[] Ranks =
        {
            (0, "ÇAYLAK DENEK"), (950, "DENEK"), (1080, "GÖZLEMCİ"), (1220, "OKUYUCU"), (1400, "KÂHİN"), (1600, "ARGOS'UN GÖZÜ")
        };

        public static IZProfileData Data
        {
            get
            {
                if (data != null) return data;
                try { data = JsonUtility.FromJson<IZProfileData>(PlayerPrefs.GetString(Key, "")); } catch { data = null; }
                if (data == null) data = new IZProfileData();
                if (data.history == null) data.history = new List<IZMatchEntry>();
                if (string.IsNullOrWhiteSpace(data.name)) data.name = "Denek-" + UnityEngine.Random.Range(1000, 9999);
                return data;
            }
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public static int RankIndex(int rating)
        {
            int idx = 0;
            for (int i = 0; i < Ranks.Length; i++) if (rating >= Ranks[i].min) idx = i;
            return idx;
        }

        public static string RankTitle(int rating) => Ranks[RankIndex(rating)].title;

        /// <summary>Maç bitti: bu bilgisayardaki oyuncunun profilini güncelle. Puan değişimini döndürür.</summary>
        public static int RecordMatch(IZRound round)
        {
            if (IZSpectate.Local) return 0; // seyirci maç kaydetmez
            if (IZRound.GhostMode || IZRound.DailyMode || round.CoopMode.Value) return 0; // hayalet yarışı ve günlük meydan okuma puanı etkilemez
            IZProfileData d = Data;
            byte me = (byte)round.TeamOf(round.NetworkManager.LocalClientId);
            bool bot = IZRound.SoloMode;
            int myScore = round.ScoreOf(me);
            int oppScore = round.SabotageMode.Value
                ? Mathf.Max(me == 0 ? 0 : round.Score07.Value, Mathf.Max(me == 1 ? 0 : round.Score13.Value, me == 2 ? 0 : round.Score21.Value))
                : (me == 0 ? round.Score13.Value : round.Score07.Value);
            int winner = round.Winner;

            int watch = 0, readSum = 0, run = 0, evadeSum = 0, best = 0, esc = 0, cau = 0;
            for (int i = 0; i < round.Records.Count; i++)
            {
                IZRoundRecord r = round.Records[i];
                if (r.runner == me)
                {
                    run++;
                    evadeSum += 100 - r.read;
                    if (r.result == (byte)IZResult.Escaped) esc++;
                    if (r.result == (byte)IZResult.Caught) cau++;
                }
                else
                {
                    watch++;
                    readSum += r.read;
                    best = Mathf.Max(best, r.read);
                }
            }
            float avgRead = watch > 0 ? readSum / (float)watch : 50f;
            float avgEvade = run > 0 ? evadeSum / (float)run : 50f;

            // puan: sonuç + ne kadar iyi okudun + ne kadar okunmadın
            float delta = winner == me ? 24f : winner < 0 ? 6f : -14f;
            delta += (avgRead - 50f) * 0.22f + (avgEvade - 50f) * 0.22f;
            delta = Mathf.Clamp(delta, -40f, 45f);
            if (bot) delta *= 0.5f; // bota karşı yarım puan
            int dInt = Mathf.RoundToInt(delta);

            d.rating = Mathf.Max(0, d.rating + dInt);
            d.bestRating = Mathf.Max(d.bestRating, d.rating);
            d.matches++;
            if (bot) d.botMatches++;
            if (winner == me) d.wins++;
            else if (winner < 0) d.ties++;
            d.watchRounds += watch;
            d.readSum += readSum;
            d.bestRead = Mathf.Max(d.bestRead, best);
            d.runRounds += run;
            d.escapes += esc;
            d.caught += cau;

            int roomIdx = Array.IndexOf(IZNet.RoomScenes, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            d.history.Insert(0, new IZMatchEntry
            {
                date = DateTime.Now.ToString("dd.MM"),
                room = IZNet.RoomName(Mathf.Max(0, roomIdx)),
                opponent = bot ? "BOT" : round.TeamMode.Value ? (me == 0 ? "TAKIM 13" : "TAKIM 07") : (me == 0 ? "DENEK 13" : "DENEK 07"),
                myScore = myScore,
                oppScore = oppScore,
                delta = dInt,
                rating = d.rating,
                avgRead = Mathf.RoundToInt(avgRead),
                bot = bot
            });
            while (d.history.Count > 12) d.history.RemoveAt(d.history.Count - 1);
            Save();
            return dInt;
        }

        public static void ResetAll()
        {
            string keep = Data.name;
            data = new IZProfileData { name = keep };
            Save();
        }
    }

    /// <summary>Profil ve sıralama penceresi (kodla kurulur). IZProfileUI.Open() ile açılır.</summary>
    public class IZProfileUI : MonoBehaviour
    {
        static IZProfileUI instance;
        public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;
        public static int ClosedFrame = -1;
        public static bool EatsEscape => IsOpen || ClosedFrame == Time.frameCount;

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f);
        static readonly Color Light = new Color(0.93f, 0.96f, 0.96f);
        static readonly Color Body = new Color(0.74f, 0.82f, 0.84f);
        static readonly Color Dim = new Color(0.45f, 0.55f, 0.58f);
        static readonly Color PanelBg = new Color(0.02f, 0.05f, 0.065f, 0.97f);
        static readonly Color CardBg = new Color(0.06f, 0.11f, 0.13f, 1f);

        GameObject root;
        Font fTitle, fBody, fMono;
        InputField nameField;
        Text rankText, ratingText, nextText, statsText, historyText, ladderText;
        Image progressFill;

        public static void Open()
        {
            if (instance == null)
            {
                GameObject go = new GameObject("IZ Profil");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<IZProfileUI>();
                instance.Build();
            }
            instance.Refresh();
            instance.root.SetActive(true);
        }

        void Close()
        {
            CommitName();
            root.SetActive(false);
            ClosedFrame = Time.frameCount;
        }

        void Update()
        {
            if (!IsOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void CommitName()
        {
            if (nameField == null) return;
            string n = (nameField.text ?? "").Trim();
            if (n.Length > 0 && n != IZProfile.Data.name) { IZProfile.Data.name = n.Length > 18 ? n.Substring(0, 18) : n; IZProfile.Save(); }
        }

        void Refresh()
        {
            IZProfileData d = IZProfile.Data;
            nameField.SetTextWithoutNotify(d.name);
            int idx = IZProfile.RankIndex(d.rating);
            rankText.text = IZProfile.Ranks[idx].title;
            ratingText.text = $"OKUMA PUANI  {d.rating}   ·   EN YÜKSEK  {d.bestRating}";
            if (idx < IZProfile.Ranks.Length - 1)
            {
                int lo = IZProfile.Ranks[idx].min, hi = IZProfile.Ranks[idx + 1].min;
                float k = Mathf.Clamp01((d.rating - lo) / (float)Mathf.Max(1, hi - lo));
                progressFill.rectTransform.sizeDelta = new Vector2(620 * k, 10);
                nextText.text = $"{IZProfile.Ranks[idx + 1].title} için {hi - d.rating} puan";
            }
            else
            {
                progressFill.rectTransform.sizeDelta = new Vector2(620, 10);
                nextText.text = "En üst rütbe";
            }

            float avgRead = d.watchRounds > 0 ? d.readSum / (float)d.watchRounds : 0f;
            float escRate = d.runRounds > 0 ? d.escapes * 100f / d.runRounds : 0f;
            statsText.text =
                $"MAÇ          {d.matches}   (bota karşı {d.botMatches})\n" +
                $"GALİBİYET    {d.wins}   ·   berabere {d.ties}\n" +
                $"OKUMA ORT.   %{avgRead:0}   ·   en iyi %{d.bestRead}\n" +
                $"KAÇIŞ        %{escRate:0}   ({d.escapes}/{d.runRounds})\n" +
                $"YAKALANMA    {d.caught}";

            System.Text.StringBuilder lad = new System.Text.StringBuilder();
            for (int i = IZProfile.Ranks.Length - 1; i >= 0; i--)
            {
                string line = $"{IZProfile.Ranks[i].min,5}   {IZProfile.Ranks[i].title}";
                lad.Append(i == idx ? $"<color=#3DD4BF>›{line}   ‹ SEN</color>\n" : $" {line}\n");
            }
            ladderText.text = lad.ToString();

            System.Text.StringBuilder h = new System.Text.StringBuilder();
            if (d.history.Count == 0) h.Append("<color=#73878B>Henüz maç yok. İlk maçını bitirince burada görünür.</color>");
            foreach (IZMatchEntry m in d.history)
            {
                string res = m.myScore > m.oppScore ? "<color=#3DD4BF>KAZANDI</color>" : m.myScore < m.oppScore ? "<color=#FF6B5E>KAYBETTİ</color>" : "BERABERE";
                string delta = m.delta >= 0 ? $"<color=#3DD4BF>+{m.delta}</color>" : $"<color=#FF6B5E>{m.delta}</color>";
                h.Append($"{m.date}  {m.room,-12}  {m.opponent,-8}  {m.myScore,4}-{m.oppScore,-4}  {res}  {delta}\n");
            }
            historyText.text = h.ToString();
        }

        void Build()
        {
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            IZMenu menu = IZMenu.Instance;
            fTitle = menu != null && menu.titleText != null ? menu.titleText.font : builtin;
            fBody = menu != null && menu.taglineText != null ? menu.taglineText.font : fTitle;
            fMono = menu != null && menu.eyebrowText != null ? menu.eyebrowText.font : fBody;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 94;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            RectTransform r = Rect("Profil", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            r.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.78f);
            root = r.gameObject;
            Vector2 C = new Vector2(0.5f, 0.5f), TL = new Vector2(0, 1);

            RectTransform panel = Rect("Panel", r, C, C, Vector2.zero, new Vector2(1500, 900), C);
            panel.gameObject.AddComponent<Image>().color = PanelBg;
            Rect("Çizgi", panel, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 4), new Vector2(0.5f, 1)).gameObject.AddComponent<Image>().color = Teal;

            Txt(panel, fMono, "ARGOS  ·  DENEK DOSYASI", 18, Teal, TextAnchor.MiddleLeft, TL, new Vector2(60, -50), new Vector2(700, 26));
            Txt(panel, fTitle, "PROFİL VE OKUMA SIRALAMASI", 46, Light, TextAnchor.MiddleLeft, TL, new Vector2(58, -98), new Vector2(1200, 60));

            // ad
            Txt(panel, fMono, "AD", 16, Dim, TextAnchor.MiddleLeft, TL, new Vector2(60, -160), new Vector2(200, 24));
            RectTransform nf = Rect("Ad", panel, TL, TL, new Vector2(60, -196), new Vector2(420, 50), new Vector2(0, 0.5f));
            nf.gameObject.AddComponent<Image>().color = CardBg;
            nameField = nf.gameObject.AddComponent<InputField>();
            nameField.targetGraphic = nf.GetComponent<Image>();
            Text placeholder = Txt(nf, fBody, "Adını yaz", 24, Dim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(390, 44));
            Text nameText = Txt(nf, fBody, "", 26, Light, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(390, 44));
            nameText.supportRichText = false;
            nameField.textComponent = nameText;
            nameField.placeholder = placeholder;
            nameField.characterLimit = 18;
            nameField.onEndEdit.AddListener(_ => CommitName());

            // rütbe kartı
            RectTransform card = Rect("Rütbe", panel, TL, TL, new Vector2(60, -250), new Vector2(700, 260), new Vector2(0, 1));
            card.gameObject.AddComponent<Image>().color = CardBg;
            Txt(card, fMono, "RÜTBE", 16, Dim, TextAnchor.MiddleLeft, TL, new Vector2(40, -36), new Vector2(300, 24));
            rankText = Txt(card, fTitle, "", 64, Teal, TextAnchor.MiddleLeft, TL, new Vector2(38, -96), new Vector2(640, 80));
            ratingText = Txt(card, fMono, "", 20, Light, TextAnchor.MiddleLeft, TL, new Vector2(40, -160), new Vector2(640, 30));
            Rect("Bar", card, TL, TL, new Vector2(40, -200), new Vector2(620, 10), new Vector2(0, 0.5f)).gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.1f);
            progressFill = Rect("Dolu", card, TL, TL, new Vector2(40, -200), new Vector2(0, 10), new Vector2(0, 0.5f)).gameObject.AddComponent<Image>();
            progressFill.color = Teal;
            nextText = Txt(card, fBody, "", 20, Body, TextAnchor.MiddleLeft, TL, new Vector2(40, -232), new Vector2(640, 28));

            // istatistik
            Txt(panel, fMono, "İSTATİSTİK", 16, Amber, TextAnchor.MiddleLeft, TL, new Vector2(60, -540), new Vector2(300, 24));
            statsText = Txt(panel, fMono, "", 21, Body, TextAnchor.UpperLeft, TL, new Vector2(60, -566), new Vector2(700, 180), new Vector2(0, 1));

            // sıralama merdiveni
            Txt(panel, fMono, "OKUMA SIRALAMASI", 16, Amber, TextAnchor.MiddleLeft, TL, new Vector2(820, -160), new Vector2(400, 24));
            ladderText = Txt(panel, fMono, "", 22, Body, TextAnchor.UpperLeft, TL, new Vector2(820, -186), new Vector2(620, 220), new Vector2(0, 1));
            ladderText.supportRichText = true;

            // son maçlar
            Txt(panel, fMono, "SON MAÇLAR", 16, Amber, TextAnchor.MiddleLeft, TL, new Vector2(820, -430), new Vector2(400, 24));
            historyText = Txt(panel, fMono, "", 17, Body, TextAnchor.UpperLeft, TL, new Vector2(820, -456), new Vector2(640, 360), new Vector2(0, 1));
            historyText.supportRichText = true;

            Button reset = MakeButton(panel, "SIFIRLA", new Vector2(0, 0), new Vector2(60, 40), new Vector2(200, 50), new Vector2(0, 0), Dim);
            reset.onClick.AddListener(() => { IZProfile.ResetAll(); Refresh(); });
            Button close = MakeButton(panel, "KAPAT  ›", new Vector2(1, 0), new Vector2(-60, 40), new Vector2(240, 50), new Vector2(1, 0), Teal);
            close.onClick.AddListener(Close);
            Txt(panel, fMono, "Puanlar bu bilgisayarda tutulur  ·  bota karşı maçlar yarım puan", 15, Dim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 64), new Vector2(800, 22), new Vector2(0.5f, 0.5f));

            root.SetActive(false);
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, Color accent)
        {
            RectTransform r = Rect("Buton", parent, anchor, anchor, pos, size, pivot);
            r.gameObject.AddComponent<Image>().color = CardBg;
            Button b = r.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.5f, 1.5f, 1.5f, 1f);
            cb.colorMultiplier = 2f;
            b.colors = cb;
            Image bar = Rect("Vurgu", r, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(4, 0), new Vector2(0, 0.5f)).gameObject.AddComponent<Image>();
            bar.color = accent;
            bar.raycastTarget = false;
            Txt(r, fMono, label, 20, Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            return b;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Text Txt(Transform parent, Font font, string content, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2? pivot = null)
        {
            RectTransform rt = Rect("Yazı", parent, anchor, anchor, pos, box, pivot ?? new Vector2(0, 0.5f));
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
