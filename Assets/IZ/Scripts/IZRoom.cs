// ============================================================================
// İZ · IZRoom.cs
// Mekanik: Odanın bilgileri: sınırlar, zemin yüksekliği, Başlangıç / Çıkış / Kart noktaları
//          (sahnede sürüklenebilir).
// Neden:   Level tasarımını koddan ayırmak: noktalar editörde taşınır, kod sadece okur.
// ============================================================================

using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Odanın bilgileri: sınırları, zemin yüksekliği ve önemli noktalar.
    /// Başlangıç, Çıkış ve Kart istasyonları sahnede boş nesnelerdir; editörde sürükleyip
    /// istediğin yere koyabilirsin. Oyun kodu yerleri buradan okur, kendisi hesaplamaz.
    /// </summary>
    public class IZRoom : MonoBehaviour
    {
        [Header("Oda (sahne kurucu hesaplar)")]
        public Bounds bounds;
        public float floorY;

        [Header("Noktalar (editörde taşınabilir)")]
        public Transform spawnPoint;
        public Transform exitPoint;
        public Transform[] cardStations;

        [Header("Engeller (Arşiv odası: raf sıraları)")]
        [Tooltip("Tuzak bunların dibine kurulamaz. Boşsa oda açık alandır.")]
        public Collider[] blockers;
        [Tooltip("Botun rafların arasından geçmek için kullandığı geçit noktaları.")]
        public Transform[] navPoints;

        public static IZRoom Find() => FindAnyObjectByType<IZRoom>();

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.24f, 0.83f, 0.75f, 0.35f);
            Gizmos.DrawWireCube(bounds.center, bounds.size);

            if (spawnPoint != null)
            {
                Gizmos.color = new Color(0.35f, 1f, 0.45f, 0.9f);
                Gizmos.DrawWireSphere(spawnPoint.position + Vector3.up * 0.3f, 0.35f);
                Label(spawnPoint.position, "BAŞLANGIÇ");
            }

            if (exitPoint != null)
            {
                Gizmos.color = new Color(0.24f, 0.83f, 0.75f, 0.9f);
                Gizmos.DrawWireCube(exitPoint.position + Vector3.up * 1f, new Vector3(1.8f, 2f, 1.2f));
                Label(exitPoint.position, "ÇIKIŞ");
            }

            if (cardStations == null) return;
            for (int i = 0; i < cardStations.Length; i++)
            {
                if (cardStations[i] == null) continue;
                Gizmos.color = new Color(1f, 0.68f, 0.32f, 0.9f);
                Gizmos.DrawWireCube(cardStations[i].position + Vector3.up * 0.5f, new Vector3(0.6f, 1f, 0.6f));
                Label(cardStations[i].position, "KART " + (char)('A' + i));
            }
        }

        static void Label(Vector3 position, string text)
        {
#if UNITY_EDITOR
            UnityEditor.Handles.Label(position + Vector3.up * 1.4f, text);
#endif
        }
    }
}
