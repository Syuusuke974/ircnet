using Ashveil.Core;
using Ashveil.Logic.Combat;
using NUnit.Framework;

namespace Ashveil.Tests
{
    public class DamageFormulaTests
    {
        [Test]
        public void EnhanceBonusIsSixtySixPercentAtFifteen()
        {
            Assert.AreEqual(0f, DamageFormula.EnhanceBonus(0), 1e-5);
            Assert.AreEqual(0.27f, DamageFormula.EnhanceBonus(9), 1e-5);
            Assert.AreEqual(0.42f, DamageFormula.EnhanceBonus(12), 1e-5);
            Assert.AreEqual(0.66f, DamageFormula.EnhanceBonus(15), 1e-5);
        }

        /// <summary>GDD : à défense « par » (0,6 × constante), la défense retire 37,5 % des dégâts.</summary>
        [TestCase(1)]
        [TestCase(50)]
        [TestCase(400)]
        public void ParDefenseRemovesThirtySevenAndAHalfPercent(int level)
        {
            float parDef = 0.6f * DamageFormula.DefenseConstant(level);
            Assert.AreEqual(0.625f, DamageFormula.Mitigation(parDef, level), 1e-4);
        }

        [Test]
        public void CritChanceIsCappedAtForty()
        {
            Assert.AreEqual(0.05f, DamageFormula.CritChance(0), 1e-5);
            Assert.AreEqual(0.06f, DamageFormula.CritChance(50), 1e-5);
            Assert.AreEqual(0.40f, DamageFormula.CritChance(100000), 1e-5);
        }

        [Test]
        public void RageReachesSixtyPercentAtOneHp()
        {
            Assert.AreEqual(1f, DamageFormula.Rage(1f), 1e-5);
            Assert.AreEqual(1.6f, DamageFormula.Rage(0f), 1e-5);
        }

        [Test]
        public void SameSeedGivesSameDamage()
        {
            var input = new DamageInput
            {
                WeaponAtk = 40, EnhanceLevel = 7, Strength = 28, Agility = 20, MotionValue = 1.2f,
                AttackerLevel = 10, AttackerHpRatio = 0.5f, TargetDefense = 84,
            };
            var a = new Rng(42);
            var b = new Rng(42);
            for (int i = 0; i < 100; i++)
                Assert.AreEqual(DamageFormula.Compute(input, ref a).Amount, DamageFormula.Compute(input, ref b).Amount);
        }
    }
}
