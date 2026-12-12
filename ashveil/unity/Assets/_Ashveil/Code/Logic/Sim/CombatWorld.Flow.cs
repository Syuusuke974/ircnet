using System;
using System.Collections.Generic;
using static Ashveil.Logic.Sim.SimMath;

namespace Ashveil.Logic.Sim
{
    // Déroulé de la partie : vagues, entrée du boss, victoire, butin.
    public sealed partial class CombatWorld
    {
        int _wave = -1;
        float _nextWaveT, _spawnT, _introT;
        readonly Queue<string> _spawnQueue = new Queue<string>();

        public Enemy Boss { get; private set; }
        public int WaveIndex => _wave;
        public bool BossIntro => _introT > 0;

        /// <summary>Libellé de la vague en cours pour le HUD, vide pendant le boss.</summary>
        public string WaveLabel => _wave >= 0 && _wave < Content.Waves.Count
            ? $"{Content.Waves[_wave].Title} sur {Content.Waves.Count} · Forêt de brume" : "";

        void StartWave(int i)
        {
            _wave = i;
            if (i >= Content.Waves.Count) { StartBossIntro(); return; }
            var w = Content.Waves[i];
            Banner(w.Title, w.Subtitle, 2.4f);
            _spawnQueue.Clear();
            foreach (var (enemy, count) in w.Spawns) for (int k = 0; k < count; k++) _spawnQueue.Enqueue(enemy);
            _spawnT = 1;
        }

        (float x, float z) SpawnPosition()
        {
            for (int k = 0; k < 30; k++)
            {
                float a = R(0, Tau), r = R(8, 15), x = MathF.Sin(a) * r, z = MathF.Cos(a) * r;
                if (Hypot(x - P.X, z - P.Z) > 6.5f) return (x, z);
            }
            return (0, 12);
        }

        void StartBossIntro()
        {
            float a = Angle(P.X, P.Z) + MathF.PI, x = MathF.Sin(a) * 7, z = MathF.Cos(a) * 7;
            var e = Spawn(Content.BossKey, x, z);
            e.State = EnemyState.Intro; e.Phase = 1; e.SumT = 24; e.FloT = 99;
            Boss = e;
            _introT = 2.8f;
            Letterbox(true);
            Banner("Mère-Ronces", "Reine sylvestre · gardienne de la forêt de brume", 2.8f);
            Sound("boom"); Shake(0.5f); Burst("smoke", x, 1, z, 50, 5);
        }

        void UpdateWaves(float dt)
        {
            if (Over) return;
            if (_introT > 0)
            {
                _introT -= dt;
                if (_introT <= 0) { Boss.State = EnemyState.Chase; Boss.St = 0; Boss.Cd = 1; Letterbox(false); }
                return;
            }
            if (_nextWaveT > 0)
            {
                _nextWaveT -= dt;
                if (_nextWaveT <= 0) StartWave(_wave + 1);
                return;
            }
            if (_spawnQueue.Count > 0)
            {
                _spawnT -= dt;
                if (_spawnT <= 0)
                {
                    var (x, z) = SpawnPosition();
                    Spawn(_spawnQueue.Dequeue(), x, z);
                    _spawnT = 0.22f;
                }
            }
            else if (_wave >= 0 && _wave < Content.Waves.Count && !AnyEnemyAlive())
            {
                _nextWaveT = 2.6f;
                Banner("Vague nettoyée", _wave < Content.Waves.Count - 1 ? "La brume s'épaissit…" : "Quelque chose s'éveille au cœur de la forêt", 2);
            }
        }

        bool AnyEnemyAlive()
        {
            foreach (var e in Enemies) if (!e.Dead) return true;
            return false;
        }

        void Win(Enemy boss)
        {
            Over = true; Victory = true;
            _worldSlow = 0.3f; _worldSlowT = 1.8f;
            _endT = 3.8f;
            Banner("Victoire", "Mère-Ronces est tombée", 3.2f);
            foreach (var o in Enemies) if (o != boss && !o.Dead) { o.Silent = true; Kill(o); }
            for (int i = Telegraphs.Count - 1; i >= 0; i--) RemoveTele(Telegraphs[i]);
            Burst("petal", boss.X, 3, boss.Z, 160, 10);
            Cue(CueKind.Vibrate, i: 120);
        }

        // ------------------------------------------------------------------ butin

        void DropLoot(Enemy e)
        {
            var spec = e.Spec;
            float[] table = spec.Boss ? Content.LootBoss : spec.Elite ? Content.LootElite : Content.LootMob;
            int n = spec.Boss ? 3 : spec.Elite ? 1 : Chance(0.35) ? 1 : 0;
            // Le rang de style améliore le butin : S +15 %, SSS +30 % de chance de retirer une rareté.
            float luck = P.Rank >= 5 ? 0.3f : P.Rank >= 4 ? 0.15f : 0;
            for (int i = 0; i < n; i++)
            {
                int r = Math.Max(0, _rng.Weighted(table));
                if (Chance(luck)) r = Math.Max(r, _rng.Weighted(table));
                string name = Content.ItemBases[_rng.Range(0, Content.ItemBases.Length)] + " " + Content.ItemSuffixes[_rng.Range(0, Content.ItemSuffixes.Length)];
                string extra = r == 3 ? Content.ExcellentOptions[_rng.Range(0, Content.ExcellentOptions.Length)] : r == 4 ? "Set Sève Noire" : r == 5 ? "Effet unique" : "";
                SpawnLoot(e.X, e.Z, r, name, extra);
            }
            if (spec.Boss) SpawnLoot(e.X, e.Z, 2, "Lame de la Reine", "Arme garantie du boss");
            if (!(spec.Boss || spec.Elite) && !Chance(0.08)) return;
            SpawnLoot(e.X, e.Z, -1, "Larme de Lune", spec.Boss ? "× 3" : "Amélioration +7 à +15");
        }

        void SpawnLoot(float x, float z, int rarity, string name, string extra)
        {
            float a = R(0, Tau), s = R(1.5f, 3.5f);
            Loots.Add(new LootDrop { X = x, Z = z, Y = 0.4f, Vx = MathF.Sin(a) * s, Vz = MathF.Cos(a) * s, Vy = 6, Rarity = rarity, Name = name, Extra = extra });
            Bus.Publish(new LootDropped { Rarity = rarity < 0 ? Rarity.Commun : (Rarity)rarity, X = x, Z = z });
            if (rarity >= 3) Burst(rarity == 5 ? "blood" : "gold", x, 1, z, 20);
        }

        void UpdateLoot(float dt)
        {
            bool magnetAll = _nextWaveT > 0 || Over;
            for (int i = Loots.Count - 1; i >= 0; i--)
            {
                var l = Loots[i];
                l.T += dt;
                if (l.Vy != 0 || l.Y > 0.4f)
                {
                    l.X += l.Vx * dt; l.Z += l.Vz * dt; l.Vy -= 18 * dt; l.Y += l.Vy * dt;
                    if (l.Y <= 0.4f) { l.Y = 0.4f; l.Vy = 0; l.Vx = l.Vz = 0; }
                }
                float dx = P.X - l.X, dz = P.Z - l.Z, d = Hypot(dx, dz);
                if ((magnetAll && l.T > 0.6f) || (d < 5 && l.T > 0.8f && d > 1.7f && l.Magnet))
                {
                    l.Magnet = true;
                    float sp = MathF.Min(d, 14 * dt + d * 4 * dt);
                    if (d > 1e-4f) { l.X += dx / d * sp; l.Z += dz / d * sp; }
                }
                if (d < 1.8f && l.T > 0.6f) l.Magnet = true;
                if (d < 0.9f && l.T > 0.6f)
                {
                    l.Picked = true;
                    Loots.RemoveAt(i);
                    Stats.Loot.Add((l.Name, l.Rarity));
                    Bus.Publish(new LootPicked { Name = l.Name, Extra = l.Extra, Rarity = l.Rarity });
                    Sound("chime"); Burst("gold", P.X, 1, P.Z, 8, 3);
                }
            }
        }
    }
}
