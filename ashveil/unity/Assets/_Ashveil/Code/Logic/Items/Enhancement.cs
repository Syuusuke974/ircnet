using System;
using Ashveil.Core;

namespace Ashveil.Logic.Items
{
    /// <summary>Règle d'un palier visé (ex. passer à +13).</summary>
    [Serializable]
    public struct EnhanceRule
    {
        public int TargetLevel;
        public int RatePercent;     // chance de base
        public int TearCost;        // Larmes de Lune par essai (0 = Éclat d'Aube)
        public bool DropsOnFail;    // redescend d'un palier en cas d'échec
    }

    /// <summary>État d'amélioration d'un objet. Sauvegardé avec l'objet.</summary>
    [Serializable]
    public struct EnhanceState
    {
        public int Level;
        /// <summary>Ferveur par palier visé (indice = palier). Remise à 0 au succès.</summary>
        public int[] Ferveur;

        public static EnhanceState New() => new EnhanceState { Level = 0, Ferveur = new int[16] };
    }

    public struct EnhanceOutcome
    {
        public bool Success;
        public int FromLevel, ToLevel;
        public int TearsSpent;
        public bool ForgeHeartUsed;
    }

    /// <summary>
    /// Règles d'amélioration de +0 à +15 (GDD, section « Amélioration »). Valeurs par défaut identiques
    /// à design/balance.py ; en jeu elles viennent de l'EnhancementDef importé de balance.json.
    /// En ligne, au-delà de +6, ce calcul tourne sur le serveur Nakama, pas sur le téléphone.
    /// </summary>
    public sealed class EnhancementRules
    {
        public const int MaxLevel = 15;
        public const int FreeUpTo = 6;          // +1 à +6 : 100 %, 1 Éclat d'Aube
        public const int DropFloor = 12;        // un échec ne fait jamais redescendre sous +12
        public const int FerveurPerFail = 3;

        readonly EnhanceRule[] _byTarget = new EnhanceRule[MaxLevel + 1];

        public EnhancementRules(EnhanceRule[] rules)
        {
            for (int lvl = 1; lvl <= FreeUpTo; lvl++)
                _byTarget[lvl] = new EnhanceRule { TargetLevel = lvl, RatePercent = 100, TearCost = 0 };
            foreach (var r in rules)
            {
                if (r.TargetLevel <= FreeUpTo || r.TargetLevel > MaxLevel)
                    throw new ArgumentOutOfRangeException(nameof(rules), $"palier +{r.TargetLevel} hors de +{FreeUpTo + 1}…+{MaxLevel}");
                _byTarget[r.TargetLevel] = r;
            }
            for (int lvl = FreeUpTo + 1; lvl <= MaxLevel; lvl++)
                if (_byTarget[lvl].TargetLevel != lvl)
                    throw new ArgumentException($"règle manquante pour +{lvl}", nameof(rules));
        }

        /// <summary>Table du GDD : +7 80 % … +15 15 % ; seuls +13 à +15 redescendent.</summary>
        public static EnhancementRules Default() => new EnhancementRules(new[]
        {
            new EnhanceRule { TargetLevel = 7,  RatePercent = 80, TearCost = 1 },
            new EnhanceRule { TargetLevel = 8,  RatePercent = 70, TearCost = 1 },
            new EnhanceRule { TargetLevel = 9,  RatePercent = 60, TearCost = 1 },
            new EnhanceRule { TargetLevel = 10, RatePercent = 50, TearCost = 2 },
            new EnhanceRule { TargetLevel = 11, RatePercent = 42, TearCost = 2 },
            new EnhanceRule { TargetLevel = 12, RatePercent = 35, TearCost = 2 },
            new EnhanceRule { TargetLevel = 13, RatePercent = 28, TearCost = 3, DropsOnFail = true },
            new EnhanceRule { TargetLevel = 14, RatePercent = 22, TearCost = 3, DropsOnFail = true },
            new EnhanceRule { TargetLevel = 15, RatePercent = 15, TearCost = 3, DropsOnFail = true },
        });

        public EnhanceRule RuleFor(int targetLevel) => _byTarget[targetLevel];

        /// <summary>Chance réelle du prochain essai, Ferveur comprise, en %.</summary>
        public int CurrentChance(in EnhanceState item)
        {
            if (item.Level >= MaxLevel) return 0;
            int target = item.Level + 1;
            return Math.Min(100, _byTarget[target].RatePercent + item.Ferveur[target]);
        }

        /// <summary>
        /// Un essai. Aucun objet n'est jamais détruit : l'échec coûte des Larmes et parfois un palier.
        /// Un Cœur de Forge empêche la redescente.
        /// </summary>
        public EnhanceOutcome Attempt(ref EnhanceState item, ref Rng rng, bool useForgeHeart)
        {
            if (item.Level >= MaxLevel) throw new InvalidOperationException("objet déjà à +15");
            if (item.Ferveur == null || item.Ferveur.Length <= MaxLevel) Array.Resize(ref item.Ferveur, MaxLevel + 1);

            int target = item.Level + 1;
            var rule = _byTarget[target];
            var outcome = new EnhanceOutcome { FromLevel = item.Level, TearsSpent = rule.TearCost };

            if (rng.NextDouble() * 100.0 < CurrentChance(item))
            {
                item.Level = target;
                item.Ferveur[target] = 0;
                outcome.Success = true;
            }
            else
            {
                item.Ferveur[target] += FerveurPerFail;
                if (rule.DropsOnFail)
                {
                    if (useForgeHeart) outcome.ForgeHeartUsed = true;
                    else item.Level = Math.Max(DropFloor, item.Level - 1);
                }
            }

            outcome.ToLevel = item.Level;
            return outcome;
        }
    }
}
