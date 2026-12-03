// ============================================================================
// İZ · IZHabitReport.cs
// Mekanik: Alışkanlık raporu: ARGOS maç sonunda kaçışlarını özetler (kart sırası, tekrar, oda
//          tarafı, sahte iz, kim kimi ne kadar okudu).
// Neden:   Oyuncuya 'neden okundum' sorusunun cevabını vermek; bir sonraki maçta daha az tahmin
//          edilebilir olsun diye.
// ============================================================================

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Alışkanlık raporu: maç bitince ARGOS senin kaçışlarını özetler. Hangi kart sırasını seçtin, ne kadar
    /// tekrar ettin (tahmin edilebilirlik), odanın hangi tarafını kullandın, sahte izi ne kadar kullandın,
    /// gözetmen seni ne kadar okudu ve sen onu ne kadar okudun. Maç sonu ekranında MAÇ TEKRARI'nın altında.
    /// Kendi kendine kurulur.
    /// </summary>
    public class IZHabitReport : MonoBehaviour
    {
        static IZHabitReport instance;
        GameObject openButton, root;
        Text body;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZHabitReport");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZHabitReport>();
        }

        void Awake() { Build(); }

        void Update()
        {
            IZRound r = IZRound.Instance;
            bool final = r != null && r.IsSpawned && r.CurrentPhase == IZPhase.Final && !IZGameHud.Paused && !IZSpectate.Local;
            if (!final && root.activeSelf) root.SetActive(false);
            bool showBtn = final && !root.activeSelf;
            if (openButton.activeSelf != showBtn) openButton.SetActive(showBtn);
        }

        // ───────────── analiz ─────────────

        static string Analyze(IZRound r)
        {
            ulong me = r.NetworkManager.LocalClientId;
            int myTeam = r.TeamOf(me);
            IZRoom room = r.Room;
            StringBuilder sb = new StringBuilder();

            // denemeye göre benim kaçış yollarım
            Dictionary<int, List<IZTracePoint>> runs = new Dictionary<int, List<IZTracePoint>>();
            int fakes = 0;
            foreach (IZTracePoint p in r.Trace)
            {
                if (p.who != myTeam) continue;
                if (p.fake == 2) continue; // sabotajcının sahte izi (kaçanın değil)
                if (p.fake != 0) { fakes++; continue; }
                if (!runs.TryGetValue(p.round, out List<IZTracePoint> l)) runs[p.round] = l = new List<IZTracePoint>();
                l.Add(p);
            }

            // kart sırası: hangi istasyona hangi sırayla yaklaştın
            Dictionary<string, int> routes = new Dictionary<string, int>();
            Dictionary<string, int> firsts = new Dictionary<string, int>();
            int left = 0, right = 0, loudPts = 0, allPts = 0;
            float cx = room != null ? room.bounds.center.x : 0f;
            foreach (KeyValuePair<int, List<IZTracePoint>> run in runs)
            {
                string order = "";
                if (room != null && room.cardStations != null)
                    foreach (IZTracePoint p in run.Value)
                        for (int i = 0; i < room.cardStations.Length; i++)
                        {
                            Transform t = room.cardStations[i];
                            if (t == null) continue;
                            string letter = ((char)('A' + i)).ToString();
                            if (order.Contains(letter)) continue;
                            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(t.position.x, t.position.z)) < r.cardRadius + 0.3f) order += letter;
                        }
                if (order.Length > 0)
                {
                    routes[order] = routes.TryGetValue(order, out int n) ? n + 1 : 1;
                    string f = order.Substring(0, 1);
                    firsts[f] = firsts.TryGetValue(f, out int m) ? m + 1 : 1;
                }
                foreach (IZTracePoint p in run.Value) { if (p.x < cx) left++; else right++; if (p.loud != 0) loudPts++; allPts++; }
            }

            int runCount = runs.Count;
            sb.Append("<color=#3DD4BF>KAÇAN OLARAK</color>   ").Append(runCount).Append(" kaçış\n\n");
            if (runCount == 0) sb.Append("Bu maçta hiç kaçmadın.\n");
            else
            {
                string topRoute = Top(routes, out int topN);
                int predict = Mathf.RoundToInt(100f * topN / Mathf.Max(1, runCount));
                sb.Append("En sık kart sıran     ").Append(topRoute != null ? Spaced(topRoute) + $"   ({topN}/{runCount})" : "—").Append('\n');
                string first = Top(firsts, out int fN);
                sb.Append("İlk gittiğin kart     ").Append(first ?? "—").Append(first != null ? $"   ({fN}/{runCount})" : "").Append('\n');
                int total = Mathf.Max(1, left + right);
                int lp = Mathf.RoundToInt(100f * left / total);
                sb.Append("Odanın tarafı         ").Append(lp >= 60 ? $"çoğunlukla SOL  (%{lp})" : lp <= 40 ? $"çoğunlukla SAĞ  (%{100 - lp})" : "dengeli").Append('\n');
                sb.Append("Koşarak (ses izi)     %").Append(Mathf.RoundToInt(100f * loudPts / Mathf.Max(1, allPts))).Append(" yol\n");
                sb.Append("Sahte iz              ").Append(fakes > 0 ? "kullandın" : "hiç kullanmadın").Append('\n');
                sb.Append("Tahmin edilebilirlik  <color=#FFAD52>%").Append(predict).Append("</color>\n");

                int readAgainst = 0, cnt = 0;
                foreach (IZRoundRecord x in r.Records) if (x.runner == myTeam) { readAgainst += x.read; cnt++; }
                if (cnt > 0) sb.Append("Gözetmen seni okudu   %").Append(readAgainst / cnt).Append(" ortalama\n");

                sb.Append("\n<color=#B98CFF>ARGOS:</color> <i>").Append(Verdict(predict, fakes > 0, lp)).Append("</i>\n");
            }

            // gözetmen olarak
            int myRead = 0, wc = 0, best = 0;
            foreach (IZRoundRecord x in r.Records) if (x.runner != myTeam) { myRead += x.read; wc++; best = Mathf.Max(best, x.read); }
            sb.Append("\n<color=#3DD4BF>GÖZETMEN OLARAK</color>   ").Append(wc).Append(" deneme\n\n");
            if (wc == 0) sb.Append("Bu maçta hiç izlemedin.\n");
            else
            {
                sb.Append("Ortalama okuman       %").Append(myRead / wc).Append('\n');
                sb.Append("En iyi okuman         %").Append(best).Append('\n');
            }
            return sb.ToString();
        }

        static string Top(Dictionary<string, int> d, out int n)
        {
            string best = null; n = 0;
            foreach (KeyValuePair<string, int> kv in d) if (kv.Value > n) { n = kv.Value; best = kv.Key; }
            return best;
        }

        static string Spaced(string route) => string.Join(" → ", route.ToCharArray());

        static string Verdict(int predict, bool usedFake, int leftPct)
        {
            if (predict >= 75) return "Hep aynı yolu seçtin. Seni okumak için iz bile gerekmiyordu.";
            if (predict >= 50 && !usedFake) return "Bir alışkanlığın var. Sahte iz onu gizleyebilirdi.";
            if (leftPct >= 70 || leftPct <= 30) return "Rotan değişti ama hep aynı duvara yakın kaldın.";
            if (usedFake) return "Yalan söylemeyi öğrendin. Bu beni ilgilendiriyor.";
            return "Bu sefer okunması zor biriydin. Kaydedildi.";
        }

        // ───────────── arayüz ─────────────

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject c = new GameObject("IZHabitCanvas");
            c.transform.SetParent(transform, false);
            Canvas canvas = c.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 92;
            CanvasScaler s = c.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            c.AddComponent<GraphicRaycaster>();

            // MAÇ TEKRARI butonunun altı
            openButton = Btn(c.transform, new Vector2(1, 1), new Vector2(-28, -88), new Vector2(300, 52), new Vector2(1, 1), "<color=#B98CFF>ALIŞKANLIK RAPORU  ›</color>", () =>
            {
                root.SetActive(true);
                body.text = IZRound.Instance != null ? Analyze(IZRound.Instance) : "";
            });

            root = Box(c.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 820), new Color(0.03f, 0.055f, 0.065f, 0.98f), new Vector2(0.5f, 0.5f));
            Txt(root.transform, 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(50, -40), new Vector2(800, 26), new Vector2(0, 0.5f)).text = "<color=#B98CFF>ARGOS  ·  DENEK DAVRANIŞ ANALİZİ</color>";
            Txt(root.transform, 40, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(48, -82), new Vector2(800, 56), new Vector2(0, 0.5f)).text = "ALIŞKANLIK RAPORU";
            body = Txt(root.transform, 22, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(50, -140), new Vector2(900, 580), new Vector2(0, 1));
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            Btn(root.transform, new Vector2(1, 0), new Vector2(-50, 36), new Vector2(220, 52), new Vector2(1, 0), "KAPAT  ›", () => root.SetActive(false));

            root.SetActive(false);
            openButton.SetActive(false);
        }

        void LateUpdate()
        {
            if (!root.activeSelf) return;
            // oyun sahnesinde menü yok: sabit genişlikli görünüm için HUD'daki yazı tipi yoksa yerleşik kalır
            IZMenu menu = IZMenu.Instance;
            if (menu != null && menu.eyebrowText != null && body.font != menu.eyebrowText.font) body.font = menu.eyebrowText.font;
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

        GameObject Btn(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot, string label, System.Action click)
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
