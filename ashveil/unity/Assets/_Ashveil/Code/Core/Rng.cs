namespace Ashveil.Core
{
    /// <summary>
    /// Générateur pseudo-aléatoire déterministe (xorshift64*), sans allocation.
    /// Initialisé par rencontre : critiques, butin et choix d'IA tirent ici, jamais dans UnityEngine.Random.
    /// En co-op, seul l'hôte tire ; les autres reçoivent le résultat.
    /// </summary>
    public struct Rng
    {
        ulong _state;

        public Rng(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        public ulong NextULong()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Nombre dans [0, 1).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        /// <summary>Nombre dans [min, max).</summary>
        public float Range(float min, float max) => (float)(min + (max - min) * NextDouble());

        /// <summary>Entier dans [min, max).</summary>
        public int Range(int min, int max) => min + (int)(NextDouble() * (max - min));

        /// <summary>Vrai avec la probabilité donnée (0 à 1).</summary>
        public bool Chance(double probability) => NextDouble() < probability;

        /// <summary>Indice tiré selon des poids positifs ou nuls. Retourne -1 si tous sont nuls.</summary>
        public int Weighted(float[] weights)
        {
            float total = 0;
            for (int i = 0; i < weights.Length; i++) total += weights[i];
            if (total <= 0) return -1;
            double roll = NextDouble() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll < 0) return i;
            }
            return weights.Length - 1;
        }
    }
}
