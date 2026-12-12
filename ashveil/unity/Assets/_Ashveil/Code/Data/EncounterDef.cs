using UnityEngine;

namespace Ashveil.Data
{
    /// <summary>Une rencontre : vagues successives, puis un boss facultatif.</summary>
    [CreateAssetMenu(menuName = "Ashveil/Rencontre", fileName = "Encounter_")]
    public sealed class EncounterDef : ContentDef
    {
        public int monsterLevel = 10;
        public Wave[] waves;
        public MonsterDef boss;
        [Tooltip("Monstre invoqué par le boss (Champispores de la Mère-Ronces).")]
        public MonsterDef bossSummon;
        [Tooltip("Reflet qui apparaît en phase 2.")]
        public MonsterDef bossDecoy;
        [Tooltip("Rayon de l'arène du boss en mètres, puis rayon après rétrécissement en phase 2.")]
        public float arenaRadius = 21f, arenaRadiusPhase2 = 15f;
    }
}
