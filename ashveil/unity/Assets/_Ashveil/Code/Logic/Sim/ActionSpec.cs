namespace Ashveil.Logic.Sim
{
    public enum SwingMode { Horizontal, Vertical, Spin }

    /// <summary>
    /// Frame data d'une action du joueur, en version Logic (sans UnityEngine).
    /// Les valeurs par défaut viennent du prototype web ; en jeu, un ActionDef peut les remplacer.
    /// </summary>
    public sealed class ActionSpec
    {
        public string Key;
        public int Startup, Active, Recovery;      // frames à 60 Hz
        public float MotionValue = 1f;             // multiplicateur d'ATK
        public float Posture;                      // dégâts de posture
        public float Hitstop = 0.04f;              // secondes de gel sur un coup
        public float Range = 2.7f;                 // portée en mètres
        public float Arc = 2.6f;                   // ouverture en radians (au-delà de 6,2 = tout autour)
        public SwingMode Swing;
        public float SwingFrom, SwingTo;           // pour l'arc de lame affiché par la View
        public float Step;                         // avancée pendant le démarrage, en mètres
        public float Dash;                         // ruée pendant les frames actives, en mètres
        public float Knockback, Launch, Pull;
        public int MultiHits;                      // 0 = un seul passage ; sinon nombre de touches
        public bool Heavy, ImpactFrame, WallBounce;
        public string Onomatopoeia;

        public int ActiveEnd => Startup + Active;

        public ActionSpec Clone() => (ActionSpec)MemberwiseClone();
    }
}
