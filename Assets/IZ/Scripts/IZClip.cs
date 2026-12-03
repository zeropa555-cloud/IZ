// ============================================================================
// İZ · IZClip.cs
// Mekanik: Tur klibi: bitmiş denemenin izini kuşbakışı adım adım çizilen kısa bir GIF olarak
//          kaydeder.
// Neden:   Paylaşılabilir anlar üretip oyunun tanıtımına yardım etmek için.
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace IZ
{
    /// <summary>
    /// Tur klibi: bitmiş denemenin izini kuşbakışı, adım adım çizilen kısa bir GIF olarak kaydeder
    /// (Resimler/İZ Klipleri). Discord/WhatsApp'a atılabilir. Sonuç ekranındaki "KLİBİ KAYDET" butonu kullanır.
    /// </summary>
    public static class IZClip
    {
        public static bool Busy { get; private set; }

        const int W = 640, H = 360;
        const int DrawFrames = 44, HoldFrames = 14;
        const int FrameDelay = 8;      // 1/100 sn → ~12 kare/sn
        const int HoldDelay = 12;

        // palet: 0..215 web renkleri, sonra sabit oyun renkleri
        const byte CTeal = 216, COrange = 217, CPurple = 218, CRed = 219, CAmber = 220, CBlue = 221, CWhite = 222, CBlack = 223;

        public static void SaveRound(MonoBehaviour host, Action<bool, string> done)
        {
            if (Busy || host == null) return;
            host.StartCoroutine(Run(done));
        }

        struct Seg { public List<Vector2> pts; public byte color; }
        struct Ring { public Vector2 c; public float r; public byte color; }

        static IEnumerator Run(Action<bool, string> done)
        {
            Busy = true;
            IZRound round = IZRound.Instance;
            Camera main = Camera.main;
            if (round == null || main == null) { Busy = false; done?.Invoke(false, "Kamera ya da oyun bulunamadı."); yield break; }

            // 1) arka plan: odanın kuşbakışı tek karesi (iz çizgileri gizli, onları biz çizeceğiz)
            yield return new WaitForEndOfFrame();
            IZGameCamera gc = main.GetComponent<IZGameCamera>();
            GameObject camGo = new GameObject("İZ Klip Kamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(main);
            cam.enabled = false;
            if (gc != null) camGo.transform.SetPositionAndRotation(gc.TopPosition, gc.TopRotation);
            else camGo.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            cam.aspect = W / (float)H;

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            List<LineRenderer> hidden = new List<LineRenderer>();
            IZTraceView traceView = UnityEngine.Object.FindAnyObjectByType<IZTraceView>();
            if (traceView != null)
                foreach (LineRenderer l in traceView.GetComponentsInChildren<LineRenderer>())
                    if (l.enabled) { l.enabled = false; hidden.Add(l); }

            try
            {
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else cam.Render();
            }
            catch (Exception e)
            {
                Debug.LogWarning("İZ klip: arka plan çizilemedi: " + e.Message);
            }
            foreach (LineRenderer l in hidden) if (l != null) l.enabled = true;

            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Color32[] pixels = tex.GetPixels32();

            // 2) izler ve tuzaklar ekrana izdüşür
            List<Seg> segs = new List<Seg>();
            int current = round.RoundNumber.Value;
            Seg cur = default;
            bool open = false;
            float y = round.Room != null ? round.Room.floorY + 0.05f : 0f;
            IZTracePoint last = default;
            for (int i = 0; i < round.Trace.Count; i++)
            {
                IZTracePoint p = round.Trace[i];
                if (p.round != current) continue;
                bool split = !open || p.brk != 0 || p.fake != last.fake;
                if (split)
                {
                    if (open && cur.pts.Count > 0) segs.Add(cur);
                    cur = new Seg { pts = new List<Vector2>(), color = p.fake != 0 ? CPurple : (p.who == 0 ? CTeal : COrange) };
                    open = true;
                }
                cur.pts.Add(Project(cam, new Vector3(p.x, y, p.z)));
                last = p;
            }
            if (open && cur.pts.Count > 0) segs.Add(cur);

            List<Ring> rings = new List<Ring>();
            for (int i = 0; i < round.Traps.Count; i++)
            {
                IZTrap t = round.Traps[i];
                Vector3 c = t.position; c.y = y;
                float r = IZRound.Radius(t.Type);
                Vector2 pc = Project(cam, c);
                Vector2 pe = Project(cam, c + Vector3.right * r);
                byte col = t.Type == IZTrapType.Spike ? CRed : t.Type == IZTrapType.Alarm ? CAmber : t.Type == IZTrapType.Slow ? CBlue : CPurple;
                rings.Add(new Ring { c = pc, r = Mathf.Max(4f, Vector2.Distance(pc, pe)), color = col });
            }

            UnityEngine.Object.Destroy(camGo);
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);

            // 3) GIF arka planda kodlanır (oyun donmasın)
            string dir;
            try { dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "İZ Klipleri"); }
            catch { dir = Path.Combine(Application.persistentDataPath, "Klipler"); }
            if (string.IsNullOrEmpty(dir) || dir.StartsWith("İZ")) dir = Path.Combine(Application.persistentDataPath, "Klipler");
            string file = Path.Combine(dir, $"IZ_Deneme{current:00}_{DateTime.Now:yyyyMMdd_HHmmss}.gif");

            Task<string> job = Task.Run(() =>
            {
                try
                {
                    byte[] gif = Encode(pixels, segs, rings);
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(file, gif);
                    return (string)null;
                }
                catch (Exception e) { return e.Message; }
            });
            while (!job.IsCompleted) yield return null;
            Busy = false;
            string err = job.Result;
            if (err != null) { Debug.LogWarning("İZ klip kaydedilemedi: " + err); done?.Invoke(false, err); }
            else { Debug.Log("İZ klip: " + file); done?.Invoke(true, file); }
        }

        static Vector2 Project(Camera cam, Vector3 world)
        {
            Vector3 v = cam.WorldToViewportPoint(world);
            return new Vector2(v.x * W, (1f - v.y) * H); // GIF satırları yukarıdan aşağı
        }

        // ───────────────────────── KARELER ─────────────────────────
        static byte[] Encode(Color32[] pixels, List<Seg> segs, List<Ring> rings)
        {
            // arka planı web paletine indir (hafif titreşimle bantlanmayı azalt)
            int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            byte[] bg = new byte[W * H];
            for (int yy = 0; yy < H; yy++)
            {
                int src = (H - 1 - yy) * W; // doku alttan yukarı
                for (int x = 0; x < W; x++)
                {
                    Color32 c = pixels[src + x];
                    float d = (bayer[(yy & 3) * 4 + (x & 3)] - 7.5f) * 1.6f;
                    int r = Q(c.r + d), g = Q(c.g + d), b = Q(c.b + d);
                    bg[yy * W + x] = (byte)(r * 36 + g * 6 + b);
                }
            }

            int total = 0;
            foreach (Seg s in segs) total += s.pts.Count;

            using MemoryStream ms = new MemoryStream();
            WriteHeader(ms);
            byte[] frame = new byte[W * H];
            int frames = DrawFrames + HoldFrames;
            for (int f = 0; f < frames; f++)
            {
                Buffer.BlockCopy(bg, 0, frame, 0, bg.Length);
                foreach (Ring r in rings) DrawRing(frame, r.c, r.r, r.color);
                float k = Mathf.Clamp01((f + 1) / (float)DrawFrames);
                int show = Mathf.RoundToInt(total * k);
                Vector2 head = new Vector2(-100, -100);
                byte headCol = CWhite;
                foreach (Seg s in segs)
                {
                    if (show <= 0) break;
                    int n = Mathf.Min(show, s.pts.Count);
                    for (int i = 1; i < n; i++) DrawLine(frame, s.pts[i - 1], s.pts[i], s.color);
                    if (n == 1) DrawDot(frame, s.pts[0], 2, s.color);
                    head = s.pts[n - 1];
                    headCol = s.color;
                    show -= n;
                }
                if (f < DrawFrames && head.x > -50) { DrawDot(frame, head, 5, CBlack); DrawDot(frame, head, 4, CWhite); DrawDot(frame, head, 2, headCol); }
                WriteFrame(ms, frame, f < DrawFrames - 1 ? FrameDelay : (f == DrawFrames - 1 ? 30 : HoldDelay));
            }
            ms.WriteByte(0x3B);
            return ms.ToArray();
        }

        static int Q(float v) => Mathf.Clamp(Mathf.RoundToInt(v / 51f), 0, 5);

        static void Put(byte[] f, int x, int y, byte c)
        {
            if ((uint)x < W && (uint)y < H) f[y * W + x] = c;
        }

        static void DrawDot(byte[] f, Vector2 p, int r, byte c)
        {
            int cx = Mathf.RoundToInt(p.x), cy = Mathf.RoundToInt(p.y);
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                    if (x * x + y * y <= r * r) Put(f, cx + x, cy + y, c);
        }

        static void DrawLine(byte[] f, Vector2 a, Vector2 b, byte c)
        {
            float len = Vector2.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                        Put(f, x + ox, y + oy, c);
            }
        }

        static void DrawRing(byte[] f, Vector2 c, float r, byte col)
        {
            int steps = Mathf.Max(24, Mathf.CeilToInt(r * 7f));
            for (int i = 0; i < steps; i++)
            {
                float a = i / (float)steps * Mathf.PI * 2f;
                for (float rr = r - 1f; rr <= r + 0.6f; rr += 0.8f)
                    Put(f, Mathf.RoundToInt(c.x + Mathf.Cos(a) * rr), Mathf.RoundToInt(c.y + Mathf.Sin(a) * rr), col);
            }
        }

        // ───────────────────────── GIF ─────────────────────────
        static void WriteHeader(Stream s)
        {
            Bytes(s, 0x47, 0x49, 0x46, 0x38, 0x39, 0x61); // GIF89a
            Short(s, W); Short(s, H);
            Bytes(s, 0xF7, 0, 0); // genel palet, 256 renk
            for (int r = 0; r < 6; r++)
                for (int g = 0; g < 6; g++)
                    for (int b = 0; b < 6; b++)
                        Bytes(s, (byte)(r * 51), (byte)(g * 51), (byte)(b * 51));
            Bytes(s, 61, 212, 191);   // teal (Denek 07)
            Bytes(s, 255, 140, 56);   // turuncu (Denek 13)
            Bytes(s, 184, 115, 255);  // mor (sahte iz, karartma)
            Bytes(s, 255, 77, 77);    // kırmızı (diken)
            Bytes(s, 255, 173, 82);   // amber (alarm)
            Bytes(s, 92, 158, 255);   // mavi (yapışkan)
            Bytes(s, 240, 245, 245);  // beyaz
            Bytes(s, 8, 10, 12);      // siyah
            for (int i = 224; i < 256; i++) Bytes(s, 0, 0, 0);
            // sonsuz döngü
            Bytes(s, 0x21, 0xFF, 0x0B);
            Bytes(s, 0x4E, 0x45, 0x54, 0x53, 0x43, 0x41, 0x50, 0x45, 0x32, 0x2E, 0x30); // NETSCAPE2.0
            Bytes(s, 0x03, 0x01, 0x00, 0x00, 0x00);
        }

        static void WriteFrame(Stream s, byte[] px, int delay)
        {
            Bytes(s, 0x21, 0xF9, 0x04, 0x00);
            Short(s, delay);
            Bytes(s, 0x00, 0x00);
            Bytes(s, 0x2C); Short(s, 0); Short(s, 0); Short(s, W); Short(s, H); Bytes(s, 0x00);
            Lzw(s, px);
        }

        static void Lzw(Stream s, byte[] px)
        {
            s.WriteByte(8);
            List<byte> data = new List<byte>(px.Length / 2);
            int acc = 0, nbits = 0;
            int bits = 9, maxCode = 512, next = 258;
            const int Clear = 256, Eoi = 257;
            Dictionary<int, int> dict = new Dictionary<int, int>(4096);

            void Out(int code)
            {
                acc |= code << nbits;
                nbits += bits;
                while (nbits >= 8) { data.Add((byte)(acc & 0xFF)); acc >>= 8; nbits -= 8; }
                if (next >= maxCode && bits < 12) { bits++; maxCode = 1 << bits; }
            }

            Out(Clear);
            int prefix = px[0];
            for (int i = 1; i < px.Length; i++)
            {
                int k = px[i];
                int key = (prefix << 8) | k;
                if (dict.TryGetValue(key, out int code)) { prefix = code; continue; }
                Out(prefix);
                if (next >= 4095)
                {
                    Out(Clear);
                    dict.Clear();
                    next = 258; bits = 9; maxCode = 512;
                }
                else dict[key] = next++;
                prefix = k;
            }
            Out(prefix);
            Out(Eoi);
            if (nbits > 0) data.Add((byte)(acc & 0xFF));

            for (int i = 0; i < data.Count; i += 255)
            {
                int n = Math.Min(255, data.Count - i);
                s.WriteByte((byte)n);
                for (int j = 0; j < n; j++) s.WriteByte(data[i + j]);
            }
            s.WriteByte(0);
        }

        static void Bytes(Stream s, params byte[] b) => s.Write(b, 0, b.Length);
        static void Short(Stream s, int v) { s.WriteByte((byte)(v & 0xFF)); s.WriteByte((byte)((v >> 8) & 0xFF)); }
    }
}
