// ============================================================================
// İZ · IZLang.cs
// Mekanik: Dil desteği (Türkçe / English): ekrandaki her yazıyı çizimden önce
//          Resources/IZLang_EN.txt tablosuna göre çevirir.
// Neden:   Kodlardaki yazılara dokunmadan tüm oyunu çevirmek için.
// ============================================================================

using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IZ
{
    /// <summary>
    /// Dil desteği (Türkçe / English). Kodlardaki yazılara dokunmaz: ekrandaki her UI Text'i,
    /// yazıldığı karede (LateUpdate, çizimden önce) Resources/IZLang_EN.txt tablosuna göre çevirir.
    /// Tablo: TÜRKÇE<TAB>ENGLISH, {} değişen değer. Çevrilmeyen bir yazı görürsen tabloya satır ekle.
    /// Kendi kendine kurulur; sahneye eklemek gerekmez. Dil, Ayarlar › Dil / Language.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class IZLang : MonoBehaviour
    {
        public static bool English => IZSettings.Language == 1;

        /// <summary>Kodda elle çeviri gerekirse (Text dışı yerler): IZLang.T("Türkçe yazı").</summary>
        public static string T(string tr) => English ? Translate(tr) : tr;

        class Pattern { public Regex re; public string en; }
        class Frag { public Regex re; public string en; }
        class Entry { public string src, shown; }

        static Dictionary<string, string> exact;
        static List<Pattern> patterns;
        static List<Frag> frags;
        static readonly Dictionary<string, string> cache = new Dictionary<string, string>();
        static IZLang instance;

        readonly List<Text> texts = new List<Text>();
        readonly Dictionary<Text, Entry> entries = new Dictionary<Text, Entry>();
        readonly HashSet<Text> skip = new HashSet<Text>();
        float nextScan;
        bool wasEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; exact = null; patterns = null; frags = null; cache.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("IZLang");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<IZLang>();
        }

        void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
        void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }
        void OnSceneLoaded(Scene s, LoadSceneMode m) { nextScan = 0f; }

        // ───────────── ekrandaki yazılar ─────────────

        void LateUpdate()
        {
            bool en = English;
            if (en != wasEnglish)
            {
                wasEnglish = en;
                if (!en) RestoreAll();
            }
            if (Time.unscaledTime >= nextScan) Scan();
            if (!en) return;

            for (int i = texts.Count - 1; i >= 0; i--)
            {
                Text t = texts[i];
                if (t == null) { texts.RemoveAt(i); continue; }
                string cur = t.text;
                if (!entries.TryGetValue(t, out Entry e)) { e = new Entry(); entries[t] = e; }
                else if (ReferenceEquals(cur, e.shown) || cur == e.shown) { e.shown = cur; continue; }
                string outText = Translate(cur);
                e.src = cur;
                if (!ReferenceEquals(outText, cur) && outText != cur) t.text = outText;
                e.shown = t.text;
            }
        }

        void Scan()
        {
            nextScan = Time.unscaledTime + 0.25f;
            foreach (InputField f in FindObjectsByType<InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (f.textComponent != null) skip.Add(f.textComponent);   // oyuncunun yazdığına dokunma
            HashSet<Text> known = new HashSet<Text>(texts);
            foreach (Text t in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!skip.Contains(t) && !known.Contains(t)) texts.Add(t);
        }

        void RestoreAll()
        {
            foreach (KeyValuePair<Text, Entry> kv in entries)
                if (kv.Key != null && kv.Value.src != null && kv.Key.text == kv.Value.shown) kv.Key.text = kv.Value.src;
            entries.Clear();
        }

        // ───────────── çeviri ─────────────

        public static string Translate(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (exact == null) Load();
            if (cache.TryGetValue(s, out string hit)) return hit;

            string r = Whole(s);
            if (r == null)
            {
                if (s.IndexOf('\n') >= 0)
                {
                    string[] lines = s.Split('\n');
                    for (int i = 0; i < lines.Length; i++) lines[i] = Whole(lines[i]) ?? Fragments(lines[i]);
                    r = string.Join("\n", lines);
                }
                else r = Fragments(s);
            }
            if (cache.Count > 4000) cache.Clear();
            cache[s] = r;
            return r;
        }

        /// <summary>Tam eşleşme ya da kalıp ({} yerine değer). Bulamazsa null.</summary>
        static string Whole(string s)
        {
            if (s.Length == 0) return s;
            if (exact.TryGetValue(s, out string en)) return en;
            // baştaki/sondaki boşlukları koruyarak dene
            string core = s.Trim();
            if (core.Length == 0) return s;
            if (core.Length != s.Length && exact.TryGetValue(core, out en))
            {
                int lead = s.IndexOf(core, System.StringComparison.Ordinal);
                return s.Substring(0, lead) + en + s.Substring(lead + core.Length);
            }
            foreach (Pattern p in patterns)
            {
                Match m = p.re.Match(s);
                if (!m.Success) continue;
                int seq = 0;
                return Regex.Replace(p.en, @"\{(\d*)\}", mm =>
                {
                    int idx = mm.Groups[1].Value.Length > 0 ? int.Parse(mm.Groups[1].Value) : seq;
                    seq++;
                    return idx + 1 < m.Groups.Count ? Translate(m.Groups[idx + 1].Value) : "";
                });
            }
            return null;
        }

        /// <summary>Birleştirilmiş yazılar için: içindeki bilinen Türkçe parçaları değiştirir.</summary>
        static string Fragments(string s)
        {
            if (!HasLetters(s)) return s;
            List<string> outs = null;
            string work = s;
            foreach (Frag f in frags)
            {
                if (work.Length < 4) break;
                if (!f.re.IsMatch(work)) continue;
                if (outs == null) outs = new List<string>();
                string token = "\u0001" + outs.Count + "\u0002";
                outs.Add(f.en);
                work = f.re.Replace(work, token);
            }
            if (outs == null) return s;
            return Regex.Replace(work, "\u0001(\\d+)\u0002", m => outs[int.Parse(m.Groups[1].Value)]);
        }

        static bool HasLetters(string s)
        {
            foreach (char c in s) if (char.IsLetter(c)) return true;
            return false;
        }

        static void Load()
        {
            exact = new Dictionary<string, string>();
            patterns = new List<Pattern>();
            frags = new List<Frag>();
            TextAsset asset = Resources.Load<TextAsset>("IZLang_EN");
            if (asset == null) { Debug.LogWarning("[İZ Dil] Resources/IZLang_EN.txt bulunamadı."); return; }

            List<KeyValuePair<string, string>> pats = new List<KeyValuePair<string, string>>();
            foreach (string raw in asset.text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                string tr = Unescape(line.Substring(0, tab)), en = Unescape(line.Substring(tab + 1));
                if (tr == en) continue;
                if (Regex.IsMatch(tr, @"\{\d*\}")) { pats.Add(new KeyValuePair<string, string>(tr, en)); continue; }
                Add(tr, en);
                // sonda/başta \n olan satırlar tek satır olarak da eşleşsin
                if (tr.Trim('\n').Length != tr.Length && tr.Trim('\n').Length > 0) Add(tr.Trim('\n'), en.Trim('\n'));
            }

            // kalıplar: en uzun sabit metinli önce (daha belirgin olan kazansın)
            pats.Sort((a, b) => Regex.Replace(b.Key, @"\{\d*\}", "").Length.CompareTo(Regex.Replace(a.Key, @"\{\d*\}", "").Length));
            foreach (KeyValuePair<string, string> kv in pats)
            {
                foreach (string tr in new[] { kv.Key, kv.Key.Trim('\n') })
                {
                    string[] parts = Regex.Split(tr, @"\{\d*\}");
                    StringBuilder sb = new StringBuilder("^");
                    for (int i = 0; i < parts.Length; i++)
                    {
                        if (i > 0) sb.Append("(.*?)");
                        sb.Append(Regex.Escape(parts[i]));
                    }
                    sb.Append("$");
                    patterns.Add(new Pattern { re = new Regex(sb.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant), en = tr == kv.Key ? kv.Value : kv.Value.Trim('\n') });
                    if (tr == kv.Key.Trim('\n')) break;
                }
            }

            // parçalar: en uzun önce, kelime sınırına dikkat (KART, KARTAL'ın içinde değişmesin)
            List<KeyValuePair<string, string>> fl = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> kv in exact)
                if (kv.Key.Trim().Length >= 4 && HasLetters(kv.Key)) fl.Add(kv);
            fl.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
            foreach (KeyValuePair<string, string> kv in fl)
            {
                string k = kv.Key;
                string pre = char.IsLetterOrDigit(k[0]) ? @"(?<![\p{L}\p{N}])" : "";
                string post = char.IsLetterOrDigit(k[k.Length - 1]) ? @"(?![\p{L}\p{N}])" : "";
                frags.Add(new Frag { re = new Regex(pre + Regex.Escape(k) + post, RegexOptions.CultureInvariant), en = kv.Value });
            }
        }

        static void Add(string tr, string en) { if (!exact.ContainsKey(tr)) exact[tr] = en; }

        static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\\"", "\"").Replace("\\t", "\t");
    }
}
