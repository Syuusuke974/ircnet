using Ashveil.Core;
using Ashveil.Logic.Items;
using NUnit.Framework;

namespace Ashveil.Tests
{
    public class EnhancementTests
    {
        [Test]
        public void TiersOneToSixAlwaysSucceed()
        {
            var rules = EnhancementRules.Default();
            var item = EnhanceState.New();
            var rng = new Rng(1);
            for (int i = 0; i < 6; i++) Assert.IsTrue(rules.Attempt(ref item, ref rng, false).Success);
            Assert.AreEqual(6, item.Level);
        }

        [Test]
        public void FailureNeverDropsBelowTwelve()
        {
            var rules = EnhancementRules.Default();
            var rng = new Rng(3);
            for (int run = 0; run < 2000; run++)
            {
                var item = EnhanceState.New();
                item.Level = 12;
                for (int i = 0; i < 20 && item.Level < 15; i++)
                {
                    rules.Attempt(ref item, ref rng, false);
                    Assert.GreaterOrEqual(item.Level, 12);
                }
            }
        }

        [Test]
        public void FerveurAddsThreePointsPerFailureAndResets()
        {
            var rules = EnhancementRules.Default();
            var item = EnhanceState.New();
            item.Level = 14;
            int before = rules.CurrentChance(item);
            item.Ferveur[15] = 9;
            Assert.AreEqual(before + 9, rules.CurrentChance(item));
        }

        /// <summary>Le coût moyen de +6 à +15 doit rester celui de design/balance.json (187,9 Larmes sans protection).</summary>
        [Test]
        public void AverageTearCostMatchesBalanceModel()
        {
            Assert.AreEqual(187.9, AverageTears(protect: false, runs: 20000), 187.9 * 0.05);
            Assert.AreEqual(50.4, AverageTears(protect: true, runs: 20000), 50.4 * 0.05);
        }

        static double AverageTears(bool protect, int runs)
        {
            var rules = EnhancementRules.Default();
            var rng = new Rng(7);
            long tears = 0;
            for (int r = 0; r < runs; r++)
            {
                var item = EnhanceState.New();
                item.Level = 6;
                while (item.Level < 15) tears += rules.Attempt(ref item, ref rng, protect).TearsSpent;
            }
            return (double)tears / runs;
        }
    }
}
