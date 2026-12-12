namespace Ashveil.Logic.Sim
{
    public enum EnemyBrain { Rodeur, Champi, Gardien, Chasseur, Reine, Ombre }

    /// <summary>Un type de monstre, en version Logic. Rempli par défaut depuis le prototype, ou depuis un MonsterDef.</summary>
    public sealed class EnemySpec
    {
        public string Key;
        public string Name;
        public int Hp;
        public float Posture;
        public float Speed;
        public float Radius;
        public float Height;
        public float Mass = 1f;
        public bool FrontGuard;
        /// <summary>Part des dégâts bloqués quand la garde frontale tient (le prototype : 75 %).</summary>
        public float GuardBlock = 0.75f;
        public bool Elite, Boss, SuperArmor;
        public EnemyBrain Brain;

        public bool Immovable => Mass >= 99f;
    }
}
