using UnityEngine;

namespace Ashveil.Data
{
    public enum MonsterRank { Normal, Elite, ZoneBoss, WorldBoss }

    /// <summary>
    /// Un monstre. Ses PV suivent la courbe du GDD : 50 × (1 + N/10)^1,75 × multiplicateur de rang
    /// (élite × 12, boss de zone × 120, boss mondial × 1 500).
    /// </summary>
    [CreateAssetMenu(menuName = "Ashveil/Monstre", fileName = "Monster_")]
    public sealed class MonsterDef : ContentDef
    {
        public MonsterRank rank = MonsterRank.Normal;
        [Tooltip("Ajustement propre à ce monstre, en plus du rang (Gardien : 2,4).")]
        public float hpTweak = 1f;
        public float postureMax = 60f;
        public float moveSpeed = 3.2f;
        [Tooltip("Garde frontale : part des dégâts bloqués de face (Gardien).")]
        [Range(0, 1)] public float frontGuard;

        [Header("Gabarit")]
        public float radius = 0.55f;
        public float height = 1.2f;
        [Tooltip("Masse relative : 1 = projeté normalement, 3 = lourd, 99 = inamovible.")]
        public float mass = 1f;
        [Tooltip("Super-armure : les coups ne l'interrompent pas.")]
        public bool superArmor;

        [Header("Comportement")]
        [Tooltip("Archétype de cerveau de la vertical slice : Rodeur, Champi, Gardien, Chasseur, Reine, Ombre. Un nouveau monstre réutilise un archétype ; un nouvel archétype demande du code (ou un BehaviourDef, à venir).")]
        public string brain = "Rodeur";
        public ActionDef[] attacks;
        public BehaviourDef behaviour;
        public LootTableDef loot;

        [Header("Présentation")]
        [Tooltip("Clé Addressables du prefab : VAT instancié pour les monstres de base, squelette pour élites et boss.")]
        public string prefabKey;
        public float outlineWidth = 0.03f;

        public static float RankMultiplier(MonsterRank r) => r switch
        {
            MonsterRank.Elite => 12f,
            MonsterRank.ZoneBoss => 120f,
            MonsterRank.WorldBoss => 1500f,
            _ => 1f,
        };

        public int MaxHp(int level) =>
            Mathf.RoundToInt(50f * Mathf.Pow(1f + level / 10f, 1.75f) * RankMultiplier(rank) * hpTweak);
    }
}
