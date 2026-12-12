using System;
using System.Collections.Generic;
using Ashveil.Core;
using Ashveil.Logic;
using Ashveil.Logic.Sim;
using NUnit.Framework;

namespace Ashveil.Tests
{
    /// <summary>Bot simple : fonce sur le monstre le plus proche, frappe, esquive les zones sur le point de tomber.</summary>
    public sealed class CombatBot
    {
        readonly CombatWorld _w;
        Rng _rng;
        public CombatBot(CombatWorld w, ulong seed) { _w = w; _rng = new Rng(seed); }

        public InputCommand Next(uint tick)
        {
            var p = _w.P;
            var cmd = new InputCommand { Tick = tick };
            Enemy best = null;
            float bd = 1e9f;
            foreach (var e in _w.Enemies)
            {
                if (!e.Targetable) continue;
                float d = SimMath.Hypot(e.X - p.X, e.Z - p.Z);
                if (d < bd) { bd = d; best = e; }
            }

            // Une zone est sur le point de frapper le joueur : esquive vers l'extérieur.
            foreach (var t in _w.Telegraphs)
            {
                if (t.Done || t.Duration - t.T > 0.12f || !t.Contains(p.X, p.Z, 0.35f)) continue;
                float ax = p.X - t.X, az = p.Z - t.Z, l = Math.Max(SimMath.Hypot(ax, az), 1e-3f);
                cmd.MoveX = (sbyte)(ax / l * 127); cmd.MoveZ = (sbyte)(az / l * 127);
                if (tick % 2 == 0) cmd.Held |= InputButtons.Dodge;
                return cmd;
            }

            if (_w.ExecTarget() != null && tick % 2 == 0) cmd.Held |= InputButtons.Execute;
            if (p.Eveil >= 100 && !p.EveilActive && tick % 2 == 0) cmd.Held |= InputButtons.Eveil;
            if (best == null) return cmd;

            float dx = best.X - p.X, dz = best.Z - p.Z, dist = Math.Max(SimMath.Hypot(dx, dz), 1e-3f);
            if (dist > best.Spec.Radius + 2f) { cmd.MoveX = (sbyte)(dx / dist * 127); cmd.MoveZ = (sbyte)(dz / dist * 127); }
            else
            {
                if (tick % 6 < 3) cmd.Held |= InputButtons.Attack;
                if (tick % 90 == 0) cmd.Held |= _rng.Range(0, 3) switch { 0 => InputButtons.Skill1, 1 => InputButtons.Skill2, _ => InputButtons.Skill3 };
            }
            return cmd;
        }
    }

    public class CombatWorldTests
    {
        static (CombatWorld world, EventBus bus) NewWorld(bool boss = false, ulong seed = 1)
        {
            var bus = new EventBus();
            var w = new CombatWorld(SliceContent.Default(), bus, seed);
            w.Start(boss);
            return (w, bus);
        }

        static void Run(CombatWorld w, EventBus bus, int ticks, Func<uint, InputCommand> input = null)
        {
            for (uint t = 0; t < ticks && w.Running; t++)
            {
                w.SetInput(input?.Invoke(t) ?? default);
                w.Tick(t);
                bus.Flush();
            }
        }

        [Test]
        public void WaveOneSpawnsFiveRodeurs()
        {
            var (w, bus) = NewWorld();
            Run(w, bus, 120);
            Assert.AreEqual(5, w.Enemies.Count);
            Assert.That(w.Enemies, Has.All.Matches<Enemy>(e => e.Spec.Key == "rodeur"));
        }

        [Test]
        public void TappingAttackChainsTheComboInOrder()
        {
            var (w, bus) = NewWorld();
            var seen = new List<string>();
            Run(w, bus, 400, t =>
            {
                if (w.P.Act != null && (seen.Count == 0 || seen[seen.Count - 1] != w.P.Act.Key)) seen.Add(w.P.Act.Key);
                return new InputCommand { Held = t % 8 < 4 ? InputButtons.Attack : InputButtons.None };
            });
            CollectionAssert.IsSubsetOf(new[] { "a1", "a2", "a3", "a4" }, seen);
            Assert.AreEqual("a1", seen[0]);
            Assert.AreEqual("a2", seen[1]);
        }

        [Test]
        public void DodgingAtTheLastMomentIsPerfectAndCounters()
        {
            var (w, bus) = NewWorld();
            int perfects = 0;
            bus.Subscribe((in PerfectDodge e) => perfects++);
            Run(w, bus, 120);
            // Une zone qui tombe dans 5 frames sur le joueur.
            var e0 = w.Enemies[0];
            e0.State = EnemyState.Chase; e0.X = w.P.X + 4; e0.Z = w.P.Z;
            var tele = new Telegraph { Shape = TeleShape.Circle, X = w.P.X, Z = w.P.Z, Radius = 2, Duration = 0.1f, T = 0, Damage = 50, Owner = e0 };
            w.Telegraphs.Add(tele);
            Run(w, bus, 1, _ => new InputCommand { Held = InputButtons.Dodge });
            Run(w, bus, 10);
            Assert.AreEqual(1, perfects);
            Assert.AreEqual(w.P.MaxHp, w.P.Hp, "aucun dégât");
            Assert.AreEqual("counter", w.P.Act?.Key);
        }

        [Test]
        public void StandingStillGetsPunished()
        {
            var (w, bus) = NewWorld(seed: 7);
            int hp0 = w.P.Hp;
            Run(w, bus, 60 * 30);
            Assert.Less(w.P.Hp, hp0);
        }

        [Test]
        public void BrokenPostureAllowsExecution()
        {
            var (w, bus) = NewWorld();
            Run(w, bus, 120);
            var e = w.Enemies[0];
            e.X = w.P.X; e.Z = w.P.Z + 1.5f; e.State = EnemyState.Chase;
            e.Post = e.PostMax - 1;
            int broken = 0, execs = 0;
            bus.Subscribe((in PostureBroken _) => broken++);
            bus.Subscribe((in ExecutionStarted _) => execs++);
            Run(w, bus, 40, t => new InputCommand { Held = t < 2 ? InputButtons.Attack : InputButtons.None });
            Assert.AreEqual(1, broken);
            Assert.IsNotNull(w.ExecTarget());
            Run(w, bus, 2, t => new InputCommand { Held = t == 0 ? InputButtons.Execute : InputButtons.None });
            Assert.AreEqual(1, execs);
            Assert.AreEqual(PlayerState.Exec, w.P.State);
        }

        [Test]
        public void ChargedCouperetReachesLevelThree()
        {
            var (w, bus) = NewWorld();
            Run(w, bus, 30);
            Run(w, bus, 80, _ => new InputCommand { Held = InputButtons.Skill4 });
            Assert.AreEqual(PlayerState.Charge, w.P.State);
            Assert.AreEqual(3, w.P.ChargeLevel);
            Run(w, bus, 1);
            Assert.AreEqual("coup", w.P.Act.Key);
            Assert.AreEqual(3, w.P.Act.Level);
        }

        [Test]
        public void BossEntersPhaseTwoAtHalfHealth()
        {
            var (w, bus) = NewWorld(boss: true);
            Run(w, bus, 200);
            var boss = w.Boss;
            Assert.IsNotNull(boss);
            Assert.AreEqual(EnemyState.Chase, boss.State);
            boss.Hp = boss.MaxHp / 2 - 1;
            int phase = 0;
            bus.Subscribe((in BossPhaseChanged e) => phase = e.Phase);
            Run(w, bus, 240);
            Assert.AreEqual(2, phase);
            Assert.Less(w.ArenaTarget, w.Content.ArenaRadius);
            Assert.That(w.Enemies, Has.Some.Matches<Enemy>(e => e.Decoy));
        }

        [Test]
        public void SameSeedSameInputsSameFight()
        {
            string Play()
            {
                var (w, bus) = NewWorld(seed: 99);
                var bot = new CombatBot(w, 5);
                Run(w, bus, 60 * 40, t => bot.Next(t));
                return $"{w.P.Hp}/{w.Stats.Kills}/{w.Stats.MaxCombo}/{w.WaveIndex}/{w.P.X:F3}/{w.P.Z:F3}";
            }
            Assert.AreEqual(Play(), Play());
        }

        [Test]
        public void BotClearsTheWavesAndReachesTheBoss()
        {
            var (w, bus) = NewWorld(seed: 3);
            var bot = new CombatBot(w, 11);
            w.P.MaxHp = w.P.Hp = 3000;   // le bot ne joue pas bien : on teste le déroulé, pas l'équilibrage
            Run(w, bus, 60 * 60 * 4, t => bot.Next(t));
            TestContext.WriteLine($"boss={w.Boss != null} vague={w.WaveIndex} kills={w.Stats.Kills} pv={w.P.Hp} temps={w.Now:F1}s victoire={w.Victory} combo={w.Stats.MaxCombo} parfaites={w.Stats.Perfects} brises={w.Stats.Breaks} exec={w.Stats.Executions}");
            Assert.IsNotNull(w.Boss, $"vague atteinte : {w.WaveIndex}, éliminations : {w.Stats.Kills}");
            Assert.GreaterOrEqual(w.Stats.Kills, 15);
        }

        [Test]
        public void TenSeedsPlayWithoutExceptions()
        {
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var (w, bus) = NewWorld(seed: seed);
                var bot = new CombatBot(w, seed * 31);
                Run(w, bus, 60 * 60 * 3, t => bot.Next(t));
                TestContext.WriteLine($"graine {seed} : vague {w.WaveIndex}, boss {(w.Boss != null ? (w.Boss.Dead ? "vaincu" : "vivant") : "-")}, pv {w.P.Hp}, fini {w.Over}");
            }
        }
    }
}
