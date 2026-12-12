namespace Ashveil.Logic.Combat
{
    /// <summary>
    /// Jauge de posture d'un monstre. Les coups la remplissent ; pleine, elle casse :
    /// le monstre est étourdi et le bouton Exécuter s'allume. Elle redescend
    /// seule quand le monstre n'est plus frappé.
    /// </summary>
    public struct Posture
    {
        public float Max;
        public float Value;
        public int StunFramesOnBreak;      // 3 s (180 frames), 5 s (300) pour un boss
        public int RecoverDelayFrames;     // délai sans coup avant de redescendre
        public float RecoverPerFrame;

        int _framesSinceHit;
        public int StunLeft { get; private set; }
        public bool IsBroken => StunLeft > 0;

        /// <summary>Ajoute des dégâts de posture. Retourne vrai au moment exact où la posture casse.</summary>
        public bool Add(float amount)
        {
            if (IsBroken || Max <= 0) return false;
            _framesSinceHit = 0;
            Value += amount;
            if (Value < Max) return false;
            Value = 0;
            StunLeft = StunFramesOnBreak;
            return true;
        }

        public void Tick()
        {
            if (StunLeft > 0)
            {
                StunLeft--;
                return;
            }
            if (++_framesSinceHit > RecoverDelayFrames && Value > 0)
            {
                Value -= RecoverPerFrame;
                if (Value < 0) Value = 0;
            }
        }

        /// <summary>Après une exécution qui ne tue pas, l'étourdissement s'arrête presque aussitôt.</summary>
        public void EndStunAfterExecution(int framesLeft = 15)
        {
            if (StunLeft > framesLeft) StunLeft = framesLeft;
        }
    }
}
