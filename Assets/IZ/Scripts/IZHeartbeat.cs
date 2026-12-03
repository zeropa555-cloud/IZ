// ============================================================================
// İZ · IZHeartbeat.cs
// Mekanik: Kaçanın nabzı: basılmamış tuzağa yaklaştıkça kalp atışı hızlanır, ekran kenarı kızarır;
//          yön söylemez.
// Neden:   Tuzakları göremeyen oyuncuya adil ama belirsiz bir ipucu vermek; gerilimi sesle taşımak
//          için.
// ============================================================================

using UnityEngine;

namespace IZ
{
    /// <summary>
    /// Kaçan oyuncunun "nabzı": basılmamış bir tuzağa yaklaştıkça kalp atışı hızlanır ve sertleşir,
    /// ekranın kenarları kızarır. Yönü söylemez, sadece "yakınsın" der.
    /// </summary>
    public class IZHeartbeat : MonoBehaviour
    {
        [Tooltip("Bu mesafeden yakınsa nabız başlar (metre)")]
        public float range = 3.2f;
        public float slowInterval = 1.15f;
        public float fastInterval = 0.32f;

        /// <summary>0 = rahat, 1 = tuzağın dibinde. HUD kenar kızarmasında kullanır.</summary>
        public static float Intensity { get; private set; }
        /// <summary>Son atıştan bu yana geçen süre (HUD'da atış anında parlama için).</summary>
        public static float SinceBeat { get; private set; } = 99f;
        static float fakeUntil;
        /// <summary>Sabotajcının sahte nabzı: birkaç saniye tuzak yakınmış gibi atar.</summary>
        public static void Fake(float seconds) => fakeUntil = Time.time + seconds;

        float nextBeat;

        void Update()
        {
            IZRound round = IZRound.Instance;
            SinceBeat += Time.deltaTime;
            if (round == null || !round.IsSpawned || !round.LocalIsRunner || round.CurrentPhase != IZPhase.Run || round.Runner == null)
            {
                Intensity = Mathf.MoveTowards(Intensity, 0f, Time.deltaTime * 2f);
                return;
            }

            Vector3 p = round.Runner.transform.position;
            float nearest = float.MaxValue;
            for (int i = 0; i < round.Traps.Count; i++)
            {
                IZTrap trap = round.Traps[i];
                if (trap.Spent) continue;
                nearest = Mathf.Min(nearest, IZRound.Flat(p, trap.position));
            }

            float target = nearest < range ? 1f - nearest / range : 0f;
            if (Time.time < fakeUntil) target = Mathf.Max(target, 0.85f);
            Intensity = Mathf.MoveTowards(Intensity, target, Time.deltaTime * 3f);
            if (Intensity < 0.02f)
            {
                nextBeat = Time.time + 0.2f;
                return;
            }

            if (Time.time >= nextBeat)
            {
                if (IZSfx.Instance != null) IZSfx.Instance.Heartbeat(Mathf.Lerp(0.35f, 1f, Intensity));
                SinceBeat = 0f;
                nextBeat = Time.time + Mathf.Lerp(slowInterval, fastInterval, Intensity);
            }
        }
    }
}
