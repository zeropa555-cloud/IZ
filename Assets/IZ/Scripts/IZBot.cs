// ============================================================================
// İZ · IZBot.cs
// Mekanik: Tek kişilik mod için Denek 13 botu: Gözetmenken oyuncunun eski izlerinden en çok geçtiği
//          yerlere tuzak kurar; kaçarken 2 kart + çıkış rotası seçer.
// Neden:   Hocaya ve tek başına oynayana oyunu gösterebilmek; bot da insan gibi 'izi okuyarak'
//          oynuyor.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Tek kişilik sunum modu için Denek 13 botu. Sadece ev sahibinde (sunucuda) çalışır; IZRound ekler.
    /// Gözetmenken: oyuncunun önceki izlerine bakıp en çok geçtiği yerlere tuzak kurar, kaçış sırasında bir tuzağı
    /// oyuncunun önüne taşır. Kaçarken: tuzakları görmez; 2 kart + çıkış rotası seçer, her denemede yolunu değiştirir,
    /// dikene basınca başka yoldan dener.
    /// </summary>
    public class IZBot : MonoBehaviour
    {
        [Header("Gözetmen")]
        [Tooltip("Hazırlık başladıktan kaç saniye sonra ilk tuzağı kurar.")]
        public float firstTrapDelay = 2.5f;
        [Tooltip("Tuzaklar arası bekleme.")]
        public float trapInterval = 1.1f;
        [Tooltip("Son tuzaktan sonra HAZIR demeden önce bekleme.")]
        public float readyDelay = 2.5f;
        [Tooltip("Tuzak yerine eklenen rastgele sapma (metre). Büyüdükçe bot kolaylaşır.")]
        public float aimJitter = 0.45f;

        [Header("Kaçan")]
        [Tooltip("Rotadaki ara noktaların yana sapması (metre).")]
        public float routeWander = 1.4f;
        [Range(0f, 1f)] public float sprintChance = 0.6f;

        IZRound round;
        IZRunner runner;

        // gözetmen durumu
        int prepRound = -1;
        float nextTrapAt;
        float readyAt = -1f;
        List<Vector3> plan = new List<Vector3>();
        bool moveTried;
        float nextMoveCheck;

        // kaçan durumu
        int runRound = -1;
        readonly List<Vector3> route = new List<Vector3>();
        readonly List<int> routeCard = new List<int>(); // her ara nokta hangi karta ait (-1: ara/çıkış)
        int routeIndex;
        Vector3 lastPos;
        float progressCheckAt;
        Vector3 progressFrom;
        Vector3 detour;
        float detourUntil;
        int lastPairA = -1, lastPairB = -1;
        float fakeAt = -1f; // bu denemede sahte izi ne zaman açacak (-1: açmayacak)

        void Awake() => round = GetComponent<IZRound>();

        void Update()
        {
            if (round == null || !round.IsSpawned || !round.IsServer || !(IZRound.SoloMode || round.CoopMode.Value)) return;
            if (runner == null) runner = round.Runner != null ? round.Runner : FindAnyObjectByType<IZRunner>();
            if (round.Room == null || runner == null) return;

            bool botIsRunner = round.RunnerId.Value == IZRound.BotId;
            IZPhase phase = round.CurrentPhase;

            if (botIsRunner)
            {
                if (phase == IZPhase.Run) DriveRunner();
                else StopRunner();
            }
            else
            {
                StopRunner();
                if (phase == IZPhase.Prep) WatcherPrep();
                else if (phase == IZPhase.Run) WatcherRun();
            }
        }

        // ───────────────────────── GÖZETMEN ─────────────────────────
        void WatcherPrep()
        {
            if (IZRound.DailyMode) { DailyPrep(); return; }
            if (prepRound != round.RoundNumber.Value)
            {
                prepRound = round.RoundNumber.Value;
                plan = PlanTraps();
                nextTrapAt = Time.time + firstTrapDelay;
                readyAt = -1f;
                moveTried = false;
            }
            if (IZCutscene.Playing) { nextTrapAt = Mathf.Max(nextTrapAt, Time.time + 0.5f); return; }

            if (readyAt < 0f && Time.time >= nextTrapAt)
            {
                nextTrapAt = Time.time + trapInterval;
                if (!PlaceNext()) readyAt = Time.time + readyDelay;
            }
            if (readyAt > 0f && Time.time >= readyAt)
            {
                readyAt = float.MaxValue;
                round.ServerWatcherReady(IZRound.BotId);
            }
        }

        // ───────── günlük meydan okuma: tarih tohumlu, herkese aynı tuzaklar ─────────
        bool dailyPlaced;

        void DailyPrep()
        {
            if (prepRound != round.RoundNumber.Value)
            {
                prepRound = round.RoundNumber.Value;
                dailyPlaced = false;
                readyAt = -1f;
            }
            if (IZCutscene.Playing) return;
            if (!dailyPlaced)
            {
                dailyPlaced = true;
                PlaceDaily(IZDaily.Seed);
                readyAt = Time.time + 2.5f; // oyuncu odaya bir baksın
            }
            if (readyAt > 0f && Time.time >= readyAt)
            {
                readyAt = float.MaxValue;
                round.ServerWatcherReady(IZRound.BotId);
            }
        }

        /// <summary>Oyuncunun izine bakmadan, sadece tohuma göre tuzak kurar: aynı gün + aynı oda = aynı düzen.</summary>
        void PlaceDaily(int seed)
        {
            System.Random rng = new System.Random(seed);
            IZTrapType[] types = { IZTrapType.Spike, IZTrapType.Slow, IZTrapType.Blind, IZTrapType.Alarm, IZTrapType.Spike };
            Bounds b = round.Room.bounds;
            for (int guard = 0; guard < 200; guard++)
            {
                int budget = round.Budget.Value;
                if (budget < IZRound.Cost(IZTrapType.Alarm)) break;
                IZTrapType type = types[rng.Next(types.Length)];
                if (IZRound.Cost(type) > budget) type = IZTrapType.Alarm;
                float x = Mathf.Lerp(b.min.x + 1f, b.max.x - 1f, (float)rng.NextDouble());
                float z = Mathf.Lerp(b.min.z + 1f, b.max.z - 1f, (float)rng.NextDouble());
                round.ServerPlaceTrap(IZRound.BotId, new Vector3(x, round.Room.floorY, z), type);
            }
        }

        /// <summary>Sıradaki tuzağı kurar. Kuracak bir şey kalmadıysa false.</summary>
        bool PlaceNext()
        {
            int budget = round.Budget.Value;
            if (budget < IZRound.Cost(IZTrapType.Alarm)) return false;
            int spikes = 0;
            for (int i = 0; i < round.Traps.Count; i++) if (round.Traps[i].Type == IZTrapType.Spike) spikes++;
            // önce bir diken, sonra karışık: yapışkan / karartma / alarm / ikinci diken
            IZTrapType type;
            if (spikes == 0 && budget >= IZRound.Cost(IZTrapType.Spike)) type = IZTrapType.Spike;
            else
            {
                List<IZTrapType> pool = new List<IZTrapType> { IZTrapType.Slow, IZTrapType.Blind, IZTrapType.Alarm };
                if (spikes < 2 && budget >= IZRound.Cost(IZTrapType.Spike)) pool.Add(IZTrapType.Spike);
                pool.RemoveAll(t => IZRound.Cost(t) > budget);
                type = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : IZTrapType.Alarm;
            }

            while (plan.Count > 0)
            {
                Vector3 p = plan[0];
                plan.RemoveAt(0);
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    Vector3 q = p + Flat(Random.insideUnitCircle) * (attempt == 0 ? aimJitter : 0.8f);
                    if (round.ServerPlaceTrap(IZRound.BotId, q, type)) return true;
                }
            }
            // plan bitti: rastgele bir yere dene
            Bounds b = round.Room.bounds;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                Vector3 q = new Vector3(Random.Range(b.min.x + 1f, b.max.x - 1f), round.Room.floorY, Random.Range(b.min.z + 1f, b.max.z - 1f));
                if (round.ServerPlaceTrap(IZRound.BotId, q, type)) return true;
            }
            return false;
        }

        /// <summary>Oyuncunun önceki izlerinde en çok geçilen yerler (yoğunluk + yenilik). İz yoksa kısa rota tahmini.</summary>
        List<Vector3> PlanTraps()
        {
            List<Vector3> pts = new List<Vector3>();
            List<float> weight = new List<float>();
            int now = round.RoundNumber.Value;
            for (int i = 0; i < round.Trace.Count; i++)
            {
                IZTracePoint t = round.Trace[i];
                if (t.who != 0 && !round.CoopMode.Value) continue; // sadece oyuncunun (Denek 07) izleri; ortakta ikisininki
                pts.Add(new Vector3(t.x, round.Room.floorY, t.z));
                weight.Add(t.round >= now - 2 ? 1.5f : 1f); // son denemeler daha önemli
            }
            if (pts.Count < 6)
            {
                pts.Clear();
                weight.Clear();
                foreach (Vector3 p in GuessRoute(0.5f)) { pts.Add(p); weight.Add(1f); }
            }

            // her aday için çevresindeki iz yoğunluğu
            List<KeyValuePair<float, Vector3>> scored = new List<KeyValuePair<float, Vector3>>();
            int step = Mathf.Max(1, pts.Count / 120);
            for (int i = 0; i < pts.Count; i += step)
            {
                float s = 0f;
                for (int j = 0; j < pts.Count; j++)
                    if (IZRound.Flat(pts[i], pts[j]) < 1.0f) s += weight[j];
                s *= Random.Range(0.8f, 1.2f);
                scored.Add(new KeyValuePair<float, Vector3>(s, pts[i]));
            }
            scored.Sort((a, c) => c.Key.CompareTo(a.Key));

            List<Vector3> result = new List<Vector3>();
            foreach (var kv in scored)
            {
                bool far = true;
                foreach (Vector3 r in result) if (IZRound.Flat(r, kv.Value) < 1.6f) { far = false; break; }
                if (far) result.Add(kv.Value);
                if (result.Count >= 8) break;
            }
            return result;
        }

        /// <summary>İz yokken: başlangıçtan en yakın iki karta ve çıkışa giden düz rota.</summary>
        List<Vector3> GuessRoute(float spacing)
        {
            IZRoom room = round.Room;
            List<Vector3> stops = new List<Vector3>();
            Vector3 from = room.spawnPoint != null ? room.spawnPoint.position : room.bounds.center;
            stops.Add(from);
            List<Transform> cards = new List<Transform>();
            if (room.cardStations != null) foreach (Transform c in room.cardStations) if (c != null) cards.Add(c);
            Vector3 cur = from;
            for (int k = 0; k < round.cardsNeeded && cards.Count > 0; k++)
            {
                cards.Sort((a, c) => IZRound.Flat(cur, a.position).CompareTo(IZRound.Flat(cur, c.position)));
                cur = cards[0].position;
                stops.Add(cur);
                cards.RemoveAt(0);
            }
            if (room.exitPoint != null) stops.Add(room.exitPoint.position);
            if (HasBlockers)
            {
                List<Vector3> full = new List<Vector3> { stops[0] };
                for (int i = 1; i < stops.Count; i++) full.AddRange(PathTo(full[full.Count - 1], stops[i], 0f));
                stops = full;
            }

            List<Vector3> pts = new List<Vector3>();
            for (int i = 1; i < stops.Count; i++)
            {
                float len = IZRound.Flat(stops[i - 1], stops[i]);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / spacing));
                for (int s = 0; s <= n; s++)
                {
                    Vector3 p = Vector3.Lerp(stops[i - 1], stops[i], s / (float)n);
                    p.y = room.floorY;
                    pts.Add(p);
                }
            }
            return pts;
        }

        /// <summary>Kaçış sırasında bir kez: oyuncunun gittiği yerin önüne bir tuzak taşır.</summary>
        void WatcherRun()
        {
            if (IZRound.DailyMode) return; // günlük: tuzaklar sabit, taşınmaz
            if (moveTried || round.MovesLeft.Value <= 0 || Time.time < nextMoveCheck) return;
            nextMoveCheck = Time.time + 0.4f;
            if (round.PhaseEnd.Value - round.NetworkManager.ServerTime.Time > round.runSeconds - 4f) return; // ilk saniyeler izle

            Vector3 pos = runner.transform.position;
            Vector3 target = NextTargetFor(pos);
            if (HasBlockers) target = PathTo(pos, target, 0f)[0]; // raflı odada bir sonraki geçit
            float dist = IZRound.Flat(pos, target);
            if (dist < 3.2f) return; // hedefe çok yakın, araya tuzak sığmaz

            Vector3 dir = Flat(target - pos).normalized;
            float along = Mathf.Min(dist - 1.1f, Random.Range(2.8f, 3.6f));
            Vector3 spot = pos + dir * along;
            spot.y = round.Room.floorY;

            // yoldan en uzak (işe yaramayan) tuzağı taşı
            int best = -1;
            float bestD = -1f;
            for (int i = 0; i < round.Traps.Count; i++)
            {
                if (round.Traps[i].Spent) continue;
                float d = DistToSegment(round.Traps[i].position, pos, target);
                if (d > bestD) { bestD = d; best = i; }
            }
            if (best < 0 || bestD < 1.2f) return; // zaten yolda bir tuzak var

            for (int attempt = 0; attempt < 5; attempt++)
            {
                Vector3 q = spot + Flat(Random.insideUnitCircle) * (attempt * 0.35f);
                if (round.ServerMoveTrap(IZRound.BotId, best, q)) { moveTried = true; return; }
            }
        }

        Vector3 NextTargetFor(Vector3 pos)
        {
            IZRoom room = round.Room;
            if (!round.ExitOpen && room.cardStations != null)
            {
                Vector3 best = room.exitPoint != null ? room.exitPoint.position : pos;
                float bestD = float.MaxValue;
                for (int i = 0; i < room.cardStations.Length; i++)
                {
                    if (room.cardStations[i] == null || (round.CardsMask.Value & (1 << i)) != 0) continue;
                    float d = IZRound.Flat(pos, room.cardStations[i].position);
                    if (d < bestD) { bestD = d; best = room.cardStations[i].position; }
                }
                return best;
            }
            return room.exitPoint != null ? room.exitPoint.position : pos;
        }

        // ───────────────────────── KAÇAN ─────────────────────────
        void DriveRunner()
        {
            Vector3 pos = runner.transform.position;
            if (runRound != round.RoundNumber.Value)
            {
                runRound = round.RoundNumber.Value;
                BuildRoute(pos, true);
                runner.BotSprint = Random.value < sprintChance;
                fakeAt = Random.value < 0.6f ? Time.time + Random.Range(3f, 12f) : -1f;
            }
            else if (IZRound.Flat(pos, lastPos) > 1.5f)
            {
                // dikene basıp başa döndü: başka yoldan dene
                BuildRoute(pos, false);
                runner.BotSprint = Random.value < sprintChance;
            }
            lastPos = pos;

            // blöf: bir kez sahte iz
            if (fakeAt > 0f && Time.time >= fakeAt)
            {
                fakeAt = -1f;
                round.ServerFakeTrace(IZRound.BotId);
            }

            // alınmış kartın ara noktalarını atla
            while (routeIndex < route.Count && routeCard[routeIndex] >= 0 && (round.CardsMask.Value & (1 << routeCard[routeIndex])) != 0)
                routeIndex++;
            if (routeIndex >= route.Count)
            {
                BuildRoute(pos, false);
                if (route.Count == 0) { runner.BotMove = Vector3.zero; return; }
            }

            Vector3 goal = route[routeIndex];
            float reach = routeCard[routeIndex] >= 0 ? 0.6f : (routeIndex == route.Count - 1 ? 0.8f : 0.7f);
            if (IZRound.Flat(pos, goal) < reach)
            {
                routeIndex++;
                if (routeIndex >= route.Count) return;
                goal = route[routeIndex];
            }

            Vector3 dir = Flat(goal - pos).normalized;

            // takılma: ilerlemiyorsa yana kaç
            if (Time.time >= progressCheckAt)
            {
                if (IZRound.Flat(pos, progressFrom) < 0.25f && Time.time > detourUntil)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f);
                    detour = (side * 1f - dir * 0.3f).normalized;
                    detourUntil = Time.time + 0.6f;
                }
                progressFrom = pos;
                progressCheckAt = Time.time + 0.8f;
            }
            if (Time.time < detourUntil) dir = detour;
            else if (IZRound.Flat(pos, goal) > 1.6f) dir = AvoidObstacles(pos, dir); // hedefin dibinde (kart, kapı) kaçınma yok

            runner.BotMove = dir;
        }

        void StopRunner()
        {
            if (runner != null) runner.BotMove = Vector3.zero;
        }

        /// <summary>Önündeki engeli (masa, varil...) yana kayarak geç.</summary>
        Vector3 AvoidObstacles(Vector3 pos, Vector3 dir)
        {
            Vector3 origin = pos + Vector3.up * 0.6f;
            if (!Blocked(origin, dir)) return dir;
            Vector3 left = Quaternion.Euler(0f, -50f, 0f) * dir;
            Vector3 right = Quaternion.Euler(0f, 50f, 0f) * dir;
            bool l = !Blocked(origin, left), r = !Blocked(origin, right);
            if (l && r) return Random.value < 0.5f ? left : right;
            if (l) return left;
            if (r) return right;
            return Quaternion.Euler(0f, 90f, 0f) * dir;
        }

        bool Blocked(Vector3 origin, Vector3 dir)
        {
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.3f, dir, 0.9f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hits)
            {
                if (h.collider == null || h.collider.transform.IsChildOf(runner.transform)) continue;
                if (Vector3.Dot(h.normal, Vector3.up) > 0.6f) continue; // zemin
                return true;
            }
            return false;
        }

        /// <summary>2 kart + çıkış rotası. Her denemede farklı kart çifti ve yana sapan ara noktalar seçer.</summary>
        void BuildRoute(Vector3 from, bool newRound)
        {
            route.Clear();
            routeCard.Clear();
            routeIndex = 0;
            progressFrom = from;
            progressCheckAt = Time.time + 0.8f;
            IZRoom room = round.Room;

            List<int> free = new List<int>();
            if (room.cardStations != null)
                for (int i = 0; i < room.cardStations.Length; i++)
                    if (room.cardStations[i] != null && (round.CardsMask.Value & (1 << i)) == 0) free.Add(i);
            int need = Mathf.Max(0, round.cardsNeeded - Count(round.CardsMask.Value));

            List<int> order = new List<int>();
            if (need > 0 && free.Count > 0)
            {
                // olası sıralamalar: kısa olanlar daha olası, geçen denemedeki çift cezalı
                List<List<int>> options = new List<List<int>>();
                foreach (int a in free)
                {
                    if (need == 1) options.Add(new List<int> { a });
                    else foreach (int c in free) if (c != a) options.Add(new List<int> { a, c });
                }
                float total = 0f;
                float[] w = new float[options.Count];
                for (int i = 0; i < options.Count; i++)
                {
                    float len = PathLength(from, options[i]);
                    float wi = Mathf.Exp(-len / 6f);
                    if (newRound && options[i].Count == 2 && options[i][0] == lastPairA && options[i][1] == lastPairB) wi *= 0.25f;
                    w[i] = wi;
                    total += wi;
                }
                float pick = Random.value * total;
                int chosen = 0;
                for (int i = 0; i < w.Length; i++) { pick -= w[i]; if (pick <= 0f) { chosen = i; break; } }
                order = options[chosen];
                if (newRound && order.Count == 2) { lastPairA = order[0]; lastPairB = order[1]; }
            }

            Vector3 cur = from;
            foreach (int idx in order)
            {
                Vector3 card = room.cardStations[idx].position;
                AddLeg(cur, card, idx);
                cur = card;
            }
            if (room.exitPoint != null) AddLeg(cur, room.exitPoint.position, -1);
        }

        /// <summary>Bir hedefe giden ara noktalar: açık odada yana sapma, raflı odada geçitlerden yol.</summary>
        void AddLeg(Vector3 from, Vector3 to, int card)
        {
            if (HasBlockers)
            {
                List<Vector3> path = PathTo(from, to, 0.7f);
                for (int i = 0; i < path.Count - 1; i++) { route.Add(path[i]); routeCard.Add(-1); }
            }
            else AddWander(from, to);
            route.Add(to);
            routeCard.Add(card);
        }

        // ───────────────────────── YOL BULMA (raflı oda) ─────────────────────────
        HashSet<Collider> blockerSet;

        bool HasBlockers => round.Room != null && round.Room.blockers != null && round.Room.blockers.Length > 0;

        /// <summary>İki nokta arasında rafa çarpmadan geçilir mi?</summary>
        bool Clear(Vector3 a, Vector3 b)
        {
            if (!HasBlockers) return true;
            if (blockerSet == null)
            {
                blockerSet = new HashSet<Collider>();
                foreach (Collider c in round.Room.blockers) if (c != null) blockerSet.Add(c);
            }
            Vector3 o = new Vector3(a.x, round.Room.floorY + 0.6f, a.z);
            Vector3 d = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float len = d.magnitude;
            if (len < 0.01f) return true;
            foreach (RaycastHit h in Physics.SphereCastAll(o, 0.34f, d / len, len, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && blockerSet.Contains(h.collider)) return false;
            return true;
        }

        /// <summary>Geçit noktaları üzerinden en kısa yol (noise: rotayı her seferinde biraz değiştirir). Son eleman hedef.</summary>
        List<Vector3> PathTo(Vector3 from, Vector3 to, float noise)
        {
            List<Vector3> result = new List<Vector3>();
            Transform[] nav = round.Room.navPoints;
            if (Clear(from, to) || nav == null || nav.Length == 0) { result.Add(to); return result; }

            List<Vector3> nodes = new List<Vector3> { from };
            foreach (Transform t in nav) if (t != null) nodes.Add(t.position);
            nodes.Add(to);
            int n = nodes.Count, goal = n - 1;
            float[] dist = new float[n];
            int[] prev = new int[n];
            bool[] done = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[0] = 0f;
            for (int it = 0; it < n; it++)
            {
                int u = -1;
                for (int i = 0; i < n; i++) if (!done[i] && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0 || dist[u] == float.MaxValue) break;
                done[u] = true;
                if (u == goal) break;
                for (int v = 0; v < n; v++)
                {
                    if (done[v] || v == u || !Clear(nodes[u], nodes[v])) continue;
                    float w = IZRound.Flat(nodes[u], nodes[v]) * (1f + Random.value * noise);
                    if (dist[u] + w < dist[v]) { dist[v] = dist[u] + w; prev[v] = u; }
                }
            }
            if (prev[goal] < 0) { result.Add(to); return result; }
            for (int v = goal; v > 0; v = prev[v]) result.Insert(0, nodes[v]);
            return result;
        }

        void AddWander(Vector3 a, Vector3 b)
        {
            float len = IZRound.Flat(a, b);
            if (len < 2.5f) return;
            Vector3 dir = Flat(b - a).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 mid = Vector3.Lerp(a, b, Random.Range(0.35f, 0.65f)) + side * Random.Range(-routeWander, routeWander);
            Bounds bb = round.Room.bounds;
            mid.x = Mathf.Clamp(mid.x, bb.min.x + 0.8f, bb.max.x - 0.8f);
            mid.z = Mathf.Clamp(mid.z, bb.min.z + 0.8f, bb.max.z - 0.8f);
            route.Add(mid);
            routeCard.Add(-1);
        }

        float PathLength(Vector3 from, List<int> cards)
        {
            IZRoom room = round.Room;
            float len = 0f;
            Vector3 cur = from;
            foreach (int i in cards) { len += IZRound.Flat(cur, room.cardStations[i].position); cur = room.cardStations[i].position; }
            if (room.exitPoint != null) len += IZRound.Flat(cur, room.exitPoint.position);
            return len;
        }

        static int Count(int v) { int c = 0; while (v != 0) { c += v & 1; v >>= 1; } return c; }

        static Vector3 Flat(Vector2 v) => new Vector3(v.x, 0f, v.y);

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 P = new Vector2(p.x, p.z), A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z);
            Vector2 ab = B - A;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(P - A, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(P, A + ab * t);
        }
    }
}
