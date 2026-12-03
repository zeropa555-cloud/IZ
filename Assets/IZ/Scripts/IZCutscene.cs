// ============================================================================
// İZ · IZCutscene.cs
// Mekanik: Oyun içi ara sahneler: deneme başı kamera geçişi ve 'ROLLER DEĞİŞTİ', kaçış/yakalanma
//          anı; oyuncu rengine ve sonuca göre.
// Neden:   Her denemenin başlangıcını ve sonucunu sinematik ama kısa göstermek için.
// ============================================================================

using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Oyun içi ara sahneler (kendi modellerimizle, her maçta oyuncunun rengine ve sonucuna göre):
    /// 1) Deneme başı: kamera kaçanın yanından odanın üstüne süzülür; "DENEME 03 / 06 · KAÇAN / GÖZETMEN". Roller değiştiyse önce "ROLLER DEĞİŞTİ".
    /// 2) Kaçış anı: deneme bitince kamera kaçanın etrafında döner (kaçtı: kollar havada, yakalandı: diz çöker).
    /// 3) Maç sonu: kazananın Denek'i açılan kapıdan çıkar, kaybeden diz çöker; ARGOS konuşur.
    /// Sahne sırasında kamera ve fare buradadır; bitince oyun kamerasına döner. IZTrapField kendiliğinden ekler.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class IZCutscene : MonoBehaviour
    {
        public static bool Playing { get; private set; }

        public float introSeconds = 3.4f;
        public float swapSeconds = 1.3f;
        public float momentSeconds = 2.6f;

        static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f);
        static readonly Color Orange = new Color(1f, 0.55f, 0.22f);
        static readonly Color Red = new Color(1f, 0.32f, 0.28f);
        static readonly Color Amber = new Color(1f, 0.68f, 0.32f);
        static readonly Color Light = new Color(0.93f, 0.96f, 0.96f);

        static readonly string[] IntroLines =
        {
            "Bu odada saklanacak yer yok.", "Her adımın kayıtta.", "Seni izliyorum.", "Bu sefer başka yoldan mı gideceksin?",
            "Eski izlerin seni ele veriyor.", "Gözetmen seni tanıyor artık.", "Tereddüt etme. Ben ederim.", "Kapı hâlâ kilitli."
        };

        Camera cam;
        IZGameCamera gameCam;
        bool driving;
        Vector3 camPos, camLook;
        float camFov = 50f;

        Canvas canvas;
        RectTransform barTop, barBottom;
        Text title, sub, line;
        Image flash, blocker;
        float barK;

        int lastPhase = -1;
        int lastRound = -1;
        ulong lastRunner = ulong.MaxValue;
        Coroutine current;

        GameObject winnerClone, loserClone;
        GameObject hiddenVisual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Playing = false;
            IZGameCamera.Overridden = false;
        }

        void Start()
        {
            cam = Camera.main;
            gameCam = cam != null ? cam.GetComponent<IZGameCamera>() : null;
            BuildOverlay();
        }

        void OnDestroy()
        {
            Playing = false;
            IZGameCamera.Overridden = false;
            CleanupEnding();
        }

        // ───────────────────────── NE ZAMAN OYNAR ─────────────────────────
        void Update()
        {
            IZRound round = IZRound.Instance;
            if (round == null || !round.IsSpawned) return;
            int phase = round.Phase.Value;
            int roundNo = round.RoundNumber.Value;

            if (phase != lastPhase || roundNo != lastRound)
            {
                IZPhase p = (IZPhase)phase;
                if (lastPhase == (int)IZPhase.Final && p != IZPhase.Final) { CleanupEnding(); Release(); } // tekrar oyna
                bool roleSwap = lastRunner != ulong.MaxValue && lastRunner != round.RunnerId.Value;
                if (p == IZPhase.Prep && roundNo != lastRound) Play(RoundIntro(round, roleSwap && roundNo > 1));
                else if (p == IZPhase.Result && lastPhase == (int)IZPhase.Run) Play(Moment(round));
                else if (p == IZPhase.Final && lastPhase != (int)IZPhase.Final) Play(Ending(round));
                lastPhase = phase;
                lastRound = roundNo;
                if (p == IZPhase.Prep) lastRunner = round.RunnerId.Value;
            }

            float target = Playing ? 1f : 0f;
            barK = Mathf.MoveTowards(barK, target, Time.deltaTime * 2.5f);
            float h = 110f * Mathf.SmoothStep(0f, 1f, barK);
            barTop.sizeDelta = new Vector2(0f, h);
            barBottom.sizeDelta = new Vector2(0f, h);
            blocker.raycastTarget = Playing;
        }

        void Play(IEnumerator routine)
        {
            if (current != null) StopCoroutine(current);
            current = StartCoroutine(Run(routine));
        }

        IEnumerator Run(IEnumerator routine)
        {
            Playing = true;
            IZGameCamera.Overridden = true;
            driving = true;
            yield return routine;
            Playing = false;
            SetText("", "", "");
            IZRound round = IZRound.Instance;
            // maç sonunda kamera son karede kalır (sonuç paneli üstünde); diğerlerinde oyun kamerasına döner
            if (round == null || round.CurrentPhase != IZPhase.Final) Release();
            current = null;
        }

        void Release()
        {
            driving = false;
            IZGameCamera.Overridden = false;
        }

        void LateUpdate()
        {
            if (!driving || cam == null) return;
            cam.transform.position = camPos;
            Vector3 d = camLook - camPos;
            if (d.sqrMagnitude > 0.0001f) cam.transform.rotation = Quaternion.LookRotation(d);
            cam.fieldOfView = camFov;
            cam.nearClipPlane = 0.05f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ───────────────────────── 1) DENEME BAŞI ─────────────────────────
        IEnumerator RoundIntro(IZRound round, bool roleSwap)
        {
            Vector3 topPos = gameCam != null ? gameCam.TopPosition : cam.transform.position;
            Quaternion topRot = gameCam != null ? gameCam.TopRotation : cam.transform.rotation;
            Vector3 topLook = topPos + topRot * Vector3.forward * 10f;
            string runnerName = IZRound.SubjectName(round.RunnerId.Value);
            bool runner07 = round.RunnerTag == 0;
            Color rc = runner07 ? Teal : Orange;
            Color wc = runner07 ? Orange : Teal;
            string watcherName = runner07 ? "DENEK 13" : "DENEK 07";

            if (roleSwap)
            {
                SetText("ROLLER DEĞİŞTİ", $"<color=#{Hex(rc)}>{runnerName}</color> artık kaçıyor  ·  <color=#{Hex(wc)}>{watcherName}</color> artık izliyor", "");
                title.color = Amber;
                if (IZSfx.Instance != null) IZSfx.Instance.Heartbeat(1.2f);
                float t0 = 0f;
                while (t0 < swapSeconds)
                {
                    t0 += Time.deltaTime;
                    float k = t0 / swapSeconds;
                    flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.35f - k * 0.6f));
                    camPos = topPos + Vector3.up * (1f - k) * 1.5f;
                    camLook = topLook;
                    camFov = 50f + 8f * (1f - k);
                    yield return null;
                }
                flash.color = Color.clear;
            }

            yield return null; // kaçan başa ışınlansın
            Transform runnerT = round.Runner != null ? round.Runner.transform : null;
            Vector3 start = round.Room != null && round.Room.spawnPoint != null ? round.Room.spawnPoint.position : (runnerT != null ? runnerT.position : Vector3.zero);
            Vector3 fwd = round.Room != null && round.Room.exitPoint != null ? (round.Room.exitPoint.position - start) : Vector3.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);

            SetText($"DENEME {round.RoundNumber.Value:00} / {round.MatchRounds.Value:00}",
                $"KAÇAN: <color=#{Hex(rc)}>{runnerName}</color>     GÖZETMEN: <color=#{Hex(wc)}>{watcherName}</color>",
                "ARGOS: " + IntroLines[(round.RoundNumber.Value * 3 + 1) % IntroLines.Length]);
            title.color = Light;
            if (IZSfx.Instance != null) IZSfx.Instance.Click();

            Vector3 nearPos = start + fwd * 2.4f + side * 1.1f + Vector3.up * 1.5f;
            Vector3 nearLook = start + Vector3.up * 1.2f;
            float t = 0f;
            while (t < introSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / introSeconds);
                float hold = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, k));
                // kaçanın önünden başlar, yükselip odanın üstüne çıkar
                Vector3 orbit = Quaternion.AngleAxis(-25f * k, Vector3.up) * (nearPos - start) + start;
                camPos = Vector3.Lerp(orbit, topPos, hold);
                camLook = Vector3.Lerp(nearLook, topLook, hold);
                camFov = Mathf.Lerp(42f, gameCam != null ? gameCam.topFov : 50f, hold);
                yield return null;
            }
        }

        // ───────────────────────── 2) KAÇIŞ ANI ─────────────────────────
        IEnumerator Moment(IZRound round)
        {
            Transform runnerT = round.Runner != null ? round.Runner.transform : null;
            if (runnerT == null) yield break;
            IZResult result = round.CurrentResult;
            string who = IZRound.SubjectName(round.RunnerId.Value);
            switch (result)
            {
                case IZResult.Escaped:
                    SetText("KAÇTI", who, "ARGOS: Bu sefer çıkışı buldun. Bir dahakine bulamayabilirsin.");
                    title.color = Teal;
                    break;
                case IZResult.Caught:
                    SetText("YAKALANDI", who, "ARGOS: Gözetmen seni okudu.");
                    title.color = Red;
                    if (IZSfx.Instance != null) IZSfx.Instance.Heartbeat(1.5f);
                    break;
                default:
                    SetText("SÜRE BİTTİ", who, "ARGOS: Kapının önünde durmak, çıkmak değildir.");
                    title.color = Amber;
                    break;
            }
            Vector3 center = runnerT.position;
            Vector3 facing = runnerT.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            float t = 0f;
            while (t < momentSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / momentSeconds);
                Vector3 dir = Quaternion.AngleAxis(-40f + 90f * k, Vector3.up) * facing.normalized;
                camPos = center + dir * Mathf.Lerp(2.4f, 3.1f, k) + Vector3.up * Mathf.Lerp(1.2f, 1.9f, k);
                camLook = center + Vector3.up * Mathf.Lerp(1.15f, 0.9f, k);
                camFov = 40f;
                yield return null;
            }
        }

        // ───────────────────────── 3) MAÇ SONU ─────────────────────────
        IEnumerator Ending(IZRound round)
        {
            IZRoom room = round.Room;
            int winner = round.Winner;
            Vector3 start = room != null && room.spawnPoint != null ? room.spawnPoint.position : Vector3.zero;
            Vector3 exit = room != null && room.exitPoint != null ? room.exitPoint.position : start + Vector3.forward * 8f;
            float floorY = room != null ? room.floorY : start.y;
            Vector3 fwd = exit - start; fwd.y = 0f;
            float len = fwd.magnitude;
            fwd = len > 0.01f ? fwd / len : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            Vector3 center = Vector3.Lerp(start, exit, 0.45f);
            center.y = floorY;

            // gerçek kaçanı gizle, iki yerel kopya koy
            GameObject source = FindVisual(round);
            if (source != null)
            {
                winnerClone = MakeClone(source, winner == 1 ? Orange : Teal);
                loserClone = MakeClone(source, winner == 1 ? Teal : Orange);
                hiddenVisual = source;
                source.SetActive(false);
            }
            Vector3 winStart = start + fwd * 0.6f; winStart.y = floorY;
            Vector3 loserPos = center + side * 1.6f;
            if (winnerClone != null) Pose(winnerClone, winStart, fwd);
            if (loserClone != null) Pose(loserClone, loserPos, (exit - loserPos).normalized);

            string w = winner == 0 ? "DENEK 07" : winner == 1 ? "DENEK 13" : "";
            Color wc = winner == 1 ? Orange : Teal;
            bool tie = winner < 0;

            // 1. plan: kaybedenin omzunun üstünden kapıya
            SetText("", "", $"ARGOS: {round.MatchRounds.Value} deneme tamamlandı.");
            float t = 0f;
            bool knelt = false;
            while (t < 3.0f)
            {
                t += Time.deltaTime;
                float k = t / 3f;
                Vector3 shoulder = loserPos - (exit - loserPos).normalized * 2.0f + Vector3.up * 1.75f + side * 0.5f;
                camPos = Vector3.Lerp(shoulder + Vector3.up * 0.6f, shoulder, Mathf.SmoothStep(0, 1, k));
                camLook = exit + Vector3.up * 1.6f;
                camFov = 45f;
                if (!knelt && t > 1.6f)
                {
                    knelt = true;
                    if (tie) { Trigger(winnerClone, "Caught"); }
                    else Trigger(loserClone, "Caught");
                    if (IZSfx.Instance != null) IZSfx.Instance.Heartbeat(1.3f);
                }
                yield return null;
            }

            // 2. plan: kazanan kapıya yürür (berabereyse kimse yürümez)
            SetText("", "", tie ? "ARGOS: İkiniz de aynı kadar okudunuz. Kapı kimseye açılmadı." : $"ARGOS: Kapı <color=#{Hex(wc)}>{w}</color> için açıldı.");
            float walk = tie ? 3f : 4.6f;
            Vector3 winEnd = exit + fwd * 1.6f; winEnd.y = floorY;
            t = 0f;
            while (t < walk)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / walk);
                Vector3 wp = tie ? winStart : Vector3.Lerp(winStart, winEnd, Mathf.SmoothStep(0f, 1f, k));
                if (winnerClone != null) winnerClone.transform.position = wp;
                camPos = wp - fwd * 3.2f + side * 1.4f + Vector3.up * 1.9f;
                camLook = wp + fwd * 2.2f + Vector3.up * 1.2f;
                camFov = 46f;
                yield return null;
            }

            // 3. plan: geniş, kapı ve diz çöken
            SetText(tie ? "KAPI KAPALI KALDI" : "KAPI AÇILDI", tie ? "" : $"<color=#{Hex(wc)}>{w}</color>", "ARGOS: Sen unutursun. Ben unutmam.");
            title.color = tie ? Amber : wc;
            if (IZSfx.Instance != null) IZSfx.Instance.Click();
            Vector3 wideFrom = center - fwd * 3.5f + Vector3.up * 5.5f - side * 2f;
            t = 0f;
            while (t < 3.2f)
            {
                t += Time.deltaTime;
                float k = t / 3.2f;
                camPos = Vector3.Lerp(wideFrom, wideFrom + fwd * 1.2f + Vector3.up * 0.6f, k);
                camLook = Vector3.Lerp(center, exit, 0.6f) + Vector3.up * 1f;
                camFov = 50f;
                yield return null;
            }
        }

        static GameObject FindVisual(IZRound round)
        {
            if (round.Runner == null) return null;
            Transform v = round.Runner.transform.Find("Görsel/Denek Modeli");
            if (v == null) v = round.Runner.transform.Find("Görsel");
            return v != null ? v.gameObject : null;
        }

        GameObject MakeClone(GameObject source, Color color)
        {
            Animator srcAnim = source.GetComponentInChildren<Animator>(true);
            GameObject clone = Instantiate(source);
            clone.name = "Ara Sahne Deneği";
            clone.SetActive(true);
            IZRunnerLook look = clone.AddComponent<IZRunnerLook>();
            look.manual = true;
            if (srcAnim != null) look.SetController(srcAnim.runtimeAnimatorController);
            look.SetTeamColor(color);
            return clone;
        }

        static void Pose(GameObject go, Vector3 pos, Vector3 look)
        {
            look.y = 0f;
            go.transform.SetPositionAndRotation(pos, look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look) : Quaternion.identity);
        }

        static void Trigger(GameObject go, string trigger)
        {
            if (go == null) return;
            Animator a = go.GetComponentInChildren<Animator>();
            if (a != null && a.runtimeAnimatorController != null) a.SetTrigger(trigger);
        }

        void CleanupEnding()
        {
            if (winnerClone != null) Destroy(winnerClone);
            if (loserClone != null) Destroy(loserClone);
            winnerClone = loserClone = null;
            if (hiddenVisual != null) hiddenVisual.SetActive(true);
            hiddenVisual = null;
        }

        // ───────────────────────── EKRAN ─────────────────────────
        void BuildOverlay()
        {
            IZGameHud hud = FindAnyObjectByType<IZGameHud>();
            Font fTitle = hud != null && hud.titleFont != null ? hud.titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font fBody = hud != null && hud.bodyFont != null ? hud.bodyFont : fTitle;
            Font fMono = hud != null && hud.monoFont != null ? hud.monoFont : fBody;

            GameObject go = new GameObject("IZ Ara Sahne Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            RectTransform root = (RectTransform)go.transform;

            blocker = Full(root, "Engel", new Color(0, 0, 0, 0));
            flash = Full(root, "Parlama", Color.clear);
            flash.raycastTarget = false;
            barTop = Bar(root, "Üst Bant", new Vector2(0, 1));
            barBottom = Bar(root, "Alt Bant", new Vector2(0, 0));
            title = Txt(root, fTitle, 96, new Vector2(0, 150), new Vector2(1600, 120));
            sub = Txt(root, fMono, 26, new Vector2(0, 70), new Vector2(1600, 40));
            line = Txt(root, fBody, 30, new Vector2(0, -400), new Vector2(1600, 50));
            line.color = new Color(0.85f, 0.9f, 0.9f);
        }

        void SetText(string t, string s, string l)
        {
            title.text = t;
            sub.text = s;
            line.text = l;
        }

        static Image Full(RectTransform parent, string name, Color c)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            Image i = go.AddComponent<Image>();
            i.color = c;
            return i;
        }

        static RectTransform Bar(RectTransform parent, string name, Vector2 anchorY)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = new Vector2(0, anchorY.y); r.anchorMax = new Vector2(1, anchorY.y);
            r.pivot = new Vector2(0.5f, anchorY.y);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(0, 0);
            Image i = go.AddComponent<Image>();
            i.color = Color.black;
            i.raycastTarget = false;
            return r;
        }

        static Text Txt(RectTransform parent, Font font, int size, Vector2 pos, Vector2 box)
        {
            GameObject go = new GameObject("Yazı", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = box;
            Text t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Light;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.6f);
            o.effectDistance = new Vector2(2, -2);
            return t;
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
