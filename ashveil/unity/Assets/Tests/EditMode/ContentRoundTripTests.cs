using System.Collections.Generic;
using Ashveil.Data;
using Ashveil.Logic.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Ashveil.Tests
{
    /// <summary>
    /// Le contenu du prototype, écrit en ScriptableObjects puis relu, doit redonner le même combat.
    /// Seule tolérance : le gel d'impact, arrondi à la frame supérieure dans un ActionDef.
    /// </summary>
    public class ContentRoundTripTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void EveryActionSurvivesTheRoundTrip()
        {
            foreach (var kv in SliceContent.Default().Actions)
            {
                var s = kv.Value;
                var def = ScriptableObject.CreateInstance<ActionDef>();
                ContentFromDefs.ToDef(s, def);
                var back = ContentFromDefs.ToSpec(def, kv.Key);
                string k = kv.Key;
                Assert.AreEqual(s.Startup, back.Startup, k);
                Assert.AreEqual(s.Active, back.Active, k);
                Assert.AreEqual(s.Recovery, back.Recovery, k);
                Assert.AreEqual(s.MotionValue, back.MotionValue, Eps, k);
                Assert.AreEqual(s.Posture, back.Posture, Eps, k);
                Assert.AreEqual(s.Range, back.Range, Eps, k);
                Assert.AreEqual(s.Arc >= 6.2f, back.Arc >= 6.2f, k);
                if (s.Arc < 6.2f) Assert.AreEqual(s.Arc, back.Arc, 1e-3f, k);
                Assert.AreEqual(s.Swing, back.Swing, k);
                Assert.AreEqual(s.SwingFrom, back.SwingFrom, 1e-3f, k);
                Assert.AreEqual(s.SwingTo, back.SwingTo, 1e-3f, k);
                Assert.AreEqual(s.Step, back.Step, Eps, k);
                Assert.AreEqual(s.Dash, back.Dash, Eps, k);
                Assert.AreEqual(s.Knockback, back.Knockback, Eps, k);
                Assert.AreEqual(s.Launch, back.Launch, Eps, k);
                Assert.AreEqual(s.Pull, back.Pull, Eps, k);
                Assert.AreEqual(s.MultiHits, back.MultiHits, k);
                Assert.AreEqual(s.Heavy, back.Heavy, k);
                Assert.AreEqual(s.ImpactFrame, back.ImpactFrame, k);
                Assert.AreEqual(s.WallBounce, back.WallBounce, k);
                Assert.AreEqual(s.Onomatopoeia, back.Onomatopoeia, k);
                // Gel : arrondi à la frame supérieure, au plus une frame d'écart.
                Assert.That(back.Hitstop, Is.GreaterThanOrEqualTo(s.Hitstop - 1e-3f).And.LessThan(s.Hitstop + 1 / 60f), k);
                Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void EveryMonsterSurvivesTheRoundTrip()
        {
            foreach (var kv in SliceContent.Default().Enemies)
            {
                var s = kv.Value;
                var def = ScriptableObject.CreateInstance<MonsterDef>();
                def.EditorSetIdentity(kv.Key, s.Name);
                ContentFromDefs.ToDef(s, def, 10);
                var warnings = new List<string>();
                var back = ContentFromDefs.ToSpec(def, 10, warnings);
                string k = kv.Key;
                CollectionAssert.IsEmpty(warnings, k);
                Assert.AreEqual(s.Key, back.Key, k);
                Assert.AreEqual(s.Name, back.Name, k);
                Assert.AreEqual(s.Hp, back.Hp, k);
                Assert.AreEqual(s.Posture, back.Posture, Eps, k);
                Assert.AreEqual(s.Speed, back.Speed, Eps, k);
                Assert.AreEqual(s.Radius, back.Radius, Eps, k);
                Assert.AreEqual(s.Height, back.Height, Eps, k);
                Assert.AreEqual(s.Mass, back.Mass, Eps, k);
                Assert.AreEqual(s.FrontGuard, back.FrontGuard, k);
                Assert.AreEqual(s.Elite, back.Elite, k);
                Assert.AreEqual(s.Boss, back.Boss, k);
                Assert.AreEqual(s.SuperArmor, back.SuperArmor, k);
                Assert.AreEqual(s.Brain, back.Brain, k);
                Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void HeroHasThreeHundredHitPointsAtLevelTen()
        {
            var cls = ScriptableObject.CreateInstance<ClassDef>();
            var c = ContentFromDefs.Build(cls, null);
            Assert.AreEqual(300, c.PlayerHp);
            Object.DestroyImmediate(cls);
        }

        [Test]
        public void UnknownBrainFallsBackWithAWarning()
        {
            var def = ScriptableObject.CreateInstance<MonsterDef>();
            def.brain = "Dragon";
            var warnings = new List<string>();
            var s = ContentFromDefs.ToSpec(def, 10, warnings);
            Assert.AreEqual(EnemyBrain.Rodeur, s.Brain);
            Assert.AreEqual(1, warnings.Count);
            Object.DestroyImmediate(def);
        }
    }
}
