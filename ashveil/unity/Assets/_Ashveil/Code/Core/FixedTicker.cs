namespace Ashveil.Core
{
    /// <summary>Tout ce qui avance au pas fixe de la simulation.</summary>
    public interface ITickable
    {
        void Tick(long tick);
    }

    /// <summary>
    /// Horloge de simulation à 60 Hz. Le temps de jeu se compte en frames entières :
    /// deux machines qui reçoivent les mêmes commandes obtiennent le même combat.
    /// </summary>
    public sealed class FixedTicker
    {
        public const int TicksPerSecond = 60;
        public const double TickSeconds = 1.0 / TicksPerSecond;

        /// <summary>
        /// Au plus 4 ticks rattrapés par image affichée. Au-delà, le jeu ralentit plutôt que
        /// d'entrer dans la spirale « plus de ticks → image plus longue → encore plus de ticks ».
        /// </summary>
        public int MaxTicksPerFrame = 4;

        double _accumulator;

        /// <summary>Numéro du dernier tick simulé.</summary>
        public long CurrentTick { get; private set; }

        /// <summary>Position entre les deux derniers ticks, de 0 à 1. La View interpole avec.</summary>
        public float Alpha { get; private set; }

        /// <summary>Avance l'horloge du temps réel écoulé et simule les ticks dus. Retourne leur nombre.</summary>
        public int Advance(double deltaSeconds, ITickable sim)
        {
            if (deltaSeconds < 0) deltaSeconds = 0;
            _accumulator += deltaSeconds;

            int ran = 0;
            while (_accumulator >= TickSeconds && ran < MaxTicksPerFrame)
            {
                CurrentTick++;
                sim.Tick(CurrentTick);
                _accumulator -= TickSeconds;
                ran++;
            }

            // Retard abandonné : on ne cherche pas à rattraper plus tard.
            if (ran == MaxTicksPerFrame && _accumulator > TickSeconds) _accumulator = 0;

            Alpha = (float)(_accumulator / TickSeconds);
            return ran;
        }

        public static int SecondsToFrames(float seconds) => (int)System.Math.Round(seconds * TicksPerSecond);
    }
}
