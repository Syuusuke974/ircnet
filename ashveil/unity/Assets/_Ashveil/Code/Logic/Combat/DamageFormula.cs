using System;
using Ashveil.Core;

namespace Ashveil.Logic.Combat
{
    /// <summary>Tout ce qu'il faut pour calculer un coup. Rempli par le HitResolver.</summary>
    public struct DamageInput
    {
        public float WeaponAtk;
        public int EnhanceLevel;        // +0 à +15
        public int Strength;            // FOR
        public int Agility;             // AGI
        public float DamageBonusSum;    // somme des % de dégâts des objets (0,10 = +10 %)
        public float MotionValue;       // MV de l'ActionDef
        public int AttackerLevel;
        public float AttackerHpRatio;   // PV actuels / PV max, pour la Rage de sang
        public float TargetDefense;
        public float CritDamageBonus;   // bonus d'objets ajouté au × 1,5
        public float ExcellentChance;   // option d'objet « Coup Excellent »
    }

    public struct DamageResult
    {
        public int Amount;
        public bool Critical;
        public bool Excellent;
    }

    /// <summary>
    /// Formules de dégâts du GDD (section « Statistiques et formules de dégâts »).
    /// Dégâts = ATKtot × MV × (1 − DEF / (DEF + 40 + 10·Natt)) × C × R × V
    /// ATKtot = (ATKarme × (1 + B+N) + FOR / 4) × (1 + Σ%dégâts)
    /// </summary>
    public static class DamageFormula
    {
        public const float CritMultiplier = 1.5f;
        public const float ExcellentMultiplier = 1.2f;
        public const float CritChanceBase = 0.05f;
        public const float CritChanceCap = 0.40f;
        public const float RageMax = 0.6f;
        public const float VarianceMin = 0.95f, VarianceMax = 1.05f;

        /// <summary>Bonus d'amélioration de l'arme : +3 % par palier de +1 à +9, +5 % de +10 à +12, +8 % de +13 à +15 (+66 % à +15).</summary>
        public static float EnhanceBonus(int level)
        {
            level = Math.Clamp(level, 0, 15);
            int low = Math.Min(level, 9);
            int mid = Math.Clamp(level - 9, 0, 3);
            int high = Math.Clamp(level - 12, 0, 3);
            return low * 0.03f + mid * 0.05f + high * 0.08f;
        }

        public static float TotalAtk(float weaponAtk, int enhanceLevel, int strength, float damageBonusSum)
            => (weaponAtk * (1f + EnhanceBonus(enhanceLevel)) + strength / 4f) * (1f + damageBonusSum);

        /// <summary>Constante de défense : grandit avec le niveau de l'attaquant, une défense n'est jamais un mur.</summary>
        public static float DefenseConstant(int attackerLevel) => 40f + 10f * attackerLevel;

        /// <summary>Part des dégâts qui passe la défense, entre 0 et 1.</summary>
        public static float Mitigation(float defense, int attackerLevel)
        {
            if (defense <= 0) return 1f;
            return 1f - defense / (defense + DefenseConstant(attackerLevel));
        }

        /// <summary>5 % + 1 % pour 50 AGI, plafonné à 40 %.</summary>
        public static float CritChance(int agility) => Math.Min(CritChanceCap, CritChanceBase + agility / 5000f);

        /// <summary>Rage de sang : 1 + 0,6 × (1 − PV%)^1,5, jusqu'à +60 % à 1 PV.</summary>
        public static float Rage(float hpRatio)
        {
            float missing = 1f - Math.Clamp(hpRatio, 0f, 1f);
            return 1f + RageMax * MathF.Pow(missing, 1.5f);
        }

        /// <summary>Calcule un coup. Tire critique, Coup Excellent et variance dans le Rng de la rencontre.</summary>
        public static DamageResult Compute(in DamageInput d, ref Rng rng)
        {
            float atk = TotalAtk(d.WeaponAtk, d.EnhanceLevel, d.Strength, d.DamageBonusSum);
            float dmg = atk * d.MotionValue * Mitigation(d.TargetDefense, d.AttackerLevel);

            var result = new DamageResult();
            if (rng.Chance(CritChance(d.Agility)))
            {
                result.Critical = true;
                dmg *= CritMultiplier + d.CritDamageBonus;
            }
            if (d.ExcellentChance > 0 && rng.Chance(d.ExcellentChance))
            {
                result.Excellent = true;
                dmg *= ExcellentMultiplier;
            }

            dmg *= Rage(d.AttackerHpRatio);
            dmg *= rng.Range(VarianceMin, VarianceMax);

            result.Amount = Math.Max(1, (int)MathF.Round(dmg));
            return result;
        }
    }
}
