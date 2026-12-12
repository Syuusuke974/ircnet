using UnityEngine;

namespace Ashveil.Data
{
    /// <summary>
    /// Table de butin. Les poids de rareté sont dans l'ordre Commun, Magique, Rare, Excellent, Ancestral, Mythique
    /// (valeurs du GDD, de jour). Nuit × 1,5 et Lune Rouge × 2,5 s'appliquent aux raretés Rare et plus.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashveil/Table de butin", fileName = "Loot_")]
    public sealed class LootTableDef : ContentDef
    {
        [Range(0, 1)] public float dropChance = 0.03f;
        [Min(1)] public int rolls = 1;
        public float[] rarityWeights = { 68f, 24f, 6.5f, 1.4f, 0.1f, 0f };
        public bool nightAndRedMoonApply = true;
        public ItemDef[] pool;

        [Tooltip("Anti-malchance : rareté Excellent garantie après N tirages sans en obtenir (0 = désactivé).")]
        public int excellentPity;

#if UNITY_EDITOR
        public override string Validate()
        {
            var e = base.Validate();
            if (e != null) return e;
            if (rarityWeights == null || rarityWeights.Length != 6) return $"{name} : il faut 6 poids de rareté";
            float sum = 0;
            foreach (var w in rarityWeights) { if (w < 0) return $"{name} : poids négatif"; sum += w; }
            if (sum <= 0) return $"{name} : tous les poids sont nuls";
            if (pool == null || pool.Length == 0) return $"{name} : aucun objet";
            return null;
        }
#endif
    }
}
