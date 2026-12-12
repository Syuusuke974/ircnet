using Ashveil.Data;

namespace Ashveil.Logic.Items
{
    /// <summary>Convertit l'asset importé de balance.json en règles de la Logic.</summary>
    public static class EnhancementRulesFromDef
    {
        public static EnhancementRules Build(EnhancementDef def)
        {
            var rules = new EnhanceRule[def.tiers.Length];
            for (int i = 0; i < rules.Length; i++)
            {
                var t = def.tiers[i];
                rules[i] = new EnhanceRule
                {
                    TargetLevel = t.targetLevel,
                    RatePercent = t.ratePercent,
                    TearCost = t.tearCost,
                    DropsOnFail = t.dropsOnFail,
                };
            }
            return new EnhancementRules(rules);
        }
    }
}
