using UnityEngine;

namespace Ashveil.Data
{
    /// <summary>Une classe jouable (Lame Écarlate…) : statistiques, combo, compétences, Éveil.</summary>
    [CreateAssetMenu(menuName = "Ashveil/Classe", fileName = "Class_")]
    public sealed class ClassDef : ContentDef
    {
        [Header("Statistiques de départ")]
        public int strength = 28, agility = 20, vitality = 25, energy = 10;
        public int pointsPerLevel = 5;

        [Header("PV = base + parNiveau × niveau + parVIT × VIT")]
        public int hpBase = 110, hpPerLevel = 9, hpPerVitality = 4;

        [Header("Combat")]
        [Tooltip("A1 à A5 ; A5 bis si une pause précède le dernier coup.")]
        public ActionDef[] combo;
        public ActionDef comboFinisherDelayed;
        public ActionDef dodge;
        [Tooltip("Riposte automatique après une esquive parfaite.")]
        public ActionDef counter;
        public int dodgeCharges = 2;
        public int dodgeRechargeFrames = 90;
        public SkillDef[] skills = new SkillDef[4];

        [Header("Éveil")]
        public ActionDef eveilExtraHit;
        public int eveilDurationFrames = 600;
        public float eveilDamageMultiplier = 1.3f;

        public int MaxHp(int level, int vit) => hpBase + hpPerLevel * level + hpPerVitality * vit;
    }
}
