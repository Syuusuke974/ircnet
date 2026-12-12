namespace Ashveil.Logic
{
    // Événements publiés par la Logic sur l'EventBus. Tous sont des struct : aucune allocation.
    // La View y réagit (feel, VFX, sons, UI) sans jamais modifier la simulation.
    // Les positions sont au sol (x, z) en mètres.

    public struct HitConfirmed
    {
        public int AttackerId, TargetId;
        public int Damage;
        public bool Critical, Excellent, Blocked, Heavy;
        public int HitstopFrames;
        public float X, Y, Z;
        /// <summary>Clé du FeelProfile de l'action (« leger », « lourd »…).</summary>
        public int FeelKey;
    }

    public struct PerfectDodge
    {
        public int ActorId;
        public float X, Z;
        public int SlowFrames;
    }

    public struct PostureBroken
    {
        public int TargetId;
        public int StunFrames;
        public float X, Z;
    }

    public struct ExecutionStarted
    {
        public int ActorId, TargetId;
        public bool Finisher;
    }

    public struct ComboMilestone
    {
        public int ActorId;
        public int Count;
    }

    public struct StyleRankUp
    {
        public int ActorId;
        /// <summary>0 = D … 5 = SSS.</summary>
        public int Rank;
    }

    public struct EveilActivated
    {
        public int ActorId;
        public int DurationFrames;
    }

    public struct BossPhaseChanged
    {
        public int BossId;
        public int Phase;
    }

    public struct LootDropped
    {
        public int ItemContentHash;
        public Rarity Rarity;
        public float X, Z;
    }

    public struct EnhanceResult
    {
        public long ItemUid;
        public int FromLevel, ToLevel;
        public bool Success;
        public int Ferveur;
    }

    public enum Rarity : byte { Commun, Magique, Rare, Excellent, Ancestral, Mythique }
}
