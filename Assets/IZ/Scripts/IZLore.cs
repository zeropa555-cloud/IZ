// ============================================================================
// İZ · IZLore.cs
// Mekanik: Bütün hikâye metinleri: menü, arşiv ve 'Nasıl Oynanır' yazıları.
// Neden:   Yazılar tek dosyada olsun ki senarist kod bilmeden düzenleyebilsin.
// ============================================================================

namespace IZ
{
    /// <summary>
    /// İZ'in bütün hikaye metinleri burada. Metni değiştirmek için sadece bu dosyayı düzenle;
    /// menü, arşiv ve "Nasıl Oynanır" ekranı yazıları buradan okur.
    /// (Intro satırları tanıtım filminin metnidir; film değişirse burası da güncellenir.)
    /// Not: Arşiv butonları menü kurulurken oluşturulur. Arşive yeni kayıt eklersen
    /// "İZ > 3. Menüyü Kur" menüsünü tekrar çalıştır.
    /// </summary>
    public static class IZLore
    {
        public enum Speaker { Kayit, Argos }

        public readonly struct Line
        {
            public readonly Speaker speaker;
            public readonly string text;
            public readonly bool heartbeat;

            public Line(Speaker speaker, string text, bool heartbeat = false)
            {
                this.speaker = speaker;
                this.text = text;
                this.heartbeat = heartbeat;
            }
        }

        public readonly struct Entry
        {
            public readonly string title;
            public readonly string body;

            public Entry(string title, string body)
            {
                this.title = title;
                this.body = body;
            }
        }

        public const string GameTitle = "İZ";
        public const string Tagline = "Her adım bir iz bırakır.";
        public const string Eyebrow = "ARGOS DENEY TESİSİ  ·  İKİ OYUNCU";

        // ───────────────────────── INTRO ─────────────────────────
        public static readonly Line[] Intro =
        {
            new Line(Speaker.Kayit, "ARGOS DENEY TESİSİ  ·  KAYIT 0001"),
            new Line(Speaker.Kayit, "Bu tesis hiçbir haritada yok."),
            new Line(Speaker.Argos, "Uyanın, Denek 07. Uyanın, Denek 13."),
            new Line(Speaker.Argos, "Birbirinizi hiç görmediniz. Görmeyeceksiniz de."),
            new Line(Speaker.Argos, "Biriniz bu odadan kaçmaya çalışacak. Diğeriniz benim gözlerimden izleyip tuzak kuracak."),
            new Line(Speaker.Argos, "Her denemeden sonra yer değiştireceksiniz."),
            new Line(Speaker.Argos, "İzleyen, kaçanın önceki kayıtlarını görür. Her adımını. Her tereddüdünü.", true),
            new Line(Speaker.Kayit, "Kaçan da bunu bilir."),
            new Line(Speaker.Argos, "Altı denemenin sonunda kapı yalnızca birinize açılacak."),
            new Line(Speaker.Argos, "Sen unutursun. Ben unutmam.", true),
            new Line(Speaker.Kayit, "Her adım bir iz bırakır."),
        };

        // ───────────────────────── ARŞİV ─────────────────────────
        public static readonly Entry[] Archive =
        {
            new Entry("ARGOS Deney Tesisi",
                "Hiçbir haritada yok. Kaç kat aşağıda olduğunu kimse bilmiyor.\n\n" +
                "Tesisin tek bir amacı var: insanların bir sonraki adımını tahmin etmeyi öğrenmek. " +
                "Bunun için aynı odayı tekrar tekrar kullanır. Duvarlar hiç değişmez. " +
                "Değişen tek şey, odaya kurulan tuzaklardır."),

            new Entry("ARGOS",
                "Tesisi yöneten yapay zeka. Adını mitolojideki yüz gözlü bekçiden alır.\n\n" +
                "Hiç uyumaz, hiçbir şeyi unutmaz. Tuzakları kendisi kurmaz, deneklere kurdurur. " +
                "Çünkü bir insanı en iyi başka bir insanın tahmin edebileceğine inanır.\n\n" +
                "\"Sen unutursun. Ben unutmam.\""),

            new Entry("Denek 07",
                "Tesise ne zaman getirildiğini hatırlamıyor. Bileğinde yarısı silinmiş bir ok dövmesi var.\n\n" +
                "Her kapıya önce elini koyar, sonra içeri girer. ARGOS bu alışkanlığı 214 kez kaydetti.\n\n" +
                "Odayı kuran oyuncu Denek 07 olur."),

            new Entry("Denek 13",
                "Az konuşur, her şeyi sayar: adımları, saniyeleri, kapıları.\n\n" +
                "ARGOS'a göre tesisteki en tahmin edilemez denek o. " +
                "13'e göre ise tahmin edilemez olmak, sadece iyi saklanmış bir alışkanlık.\n\n" +
                "Odaya sonradan katılan oyuncu Denek 13 olur."),

            new Entry("İzleme Odası",
                "Gözetmen olan denek, ARGOS'un gözlerine bağlanır. Odayı yukarıdan görür, " +
                "tuzakların yerini bilir ve kaçanı canlı izler.\n\n" +
                "Her denemede bir kez, henüz basılmamış bir tuzağın yerini değiştirebilir. " +
                "Bunu yaptığında odadaki hoparlörden kısa bir tık sesi gelir. " +
                "ARGOS hileyi sevmez. Sadece sürprizi sever."),

            new Entry("İz Kayıtları",
                "Odada atılan her adım kaydedilir. Gözetmen, kaçanın önceki bütün denemelerini " +
                "haritada çizgi olarak görür.\n\n" +
                "Kaçan da kendi izlerini görür. Yani ikisi de aynı soruyu sorar: " +
                "\"Aynı yoldan mı gelecek, yoksa değiştirecek mi?\""),

            new Entry("Erişim Kartları",
                "Odada üç kart istasyonu var. Çıkış kapısı iki kartla açılır.\n\n" +
                "Hangi iki kartı alacağın, senin rotan demek. Gözetmen de bunu biliyor."),

            new Entry("Nabız",
                "Denekler bir tuzağa yaklaştığında nabızları hızlanır ve bunu kendi kulaklarıyla duyarlar.\n\n" +
                "ARGOS bunu bir arıza sanıyor. Değil. Bu, vücudun önceki denemelerden hatırladıkları."),

            new Entry("Çıkış Kapısı",
                "Altı denemenin sonunda kapı yalnızca bir deneğe açılır: en çok kaçan ve en iyi okuyan olana.\n\n" +
                "Kapının arkasında ne olduğunu kimse bilmiyor. " +
                "O kapıdan geçen hiç kimse geri dönüp anlatmadı."),
        };

        // ───────────────────────── NASIL OYNANIR ─────────────────────────
        // Kısa tutuldu: oyuncu okumaz, bakar. Ayrıntıları oyunun içinde öğrenir.
        public const string DenekRole = "DENEK  ·  KAÇAN";
        public const string DenekGoal = "2 kartı al, çıkışa ulaş.";
        public static readonly string[] DenekKeys = { "WASD", "FARE", "BOŞLUK" };
        public static readonly string[] DenekKeyLabels = { "yürü", "bak", "zıpla" };
        public static readonly string[] DenekLines = { "Tuzaklar görünmez. Kalp atışını dinle.", "40 saniye  ·  3 can" };

        public const string GozetmenRole = "GÖZETMEN  ·  İZLEYEN";
        public const string GozetmenGoal = "Yolunu tahmin et, tuzak kur.";
        public static readonly string[] GozetmenKeys = { "SOL TIK" };
        public static readonly string[] GozetmenKeyLabels = { "zemine tuzak kur" };
        public static readonly string[] GozetmenLines = { "Kaçanın eski izlerini görürsün.", "Bir kez: bir tuzağın yerini değiştir." };

        public static readonly string[] FlowSteps = { "HAZIRLIK", "KAÇIŞ", "AÇIKLAMA" };
        public static readonly string[] FlowTimes = { "30 sn", "40 sn", "kim kimi okudu?" };
        public const string FlowNote = "6 deneme  ·  her denemeden sonra roller değişir";

        public const string PlayInfo =
            "Biriniz odayı kurar ve bir kod alır, diğeri o kodla katılır. İnternet yoksa aynı ağda LAN ile IP adresinden bağlanın.";
    }
}
