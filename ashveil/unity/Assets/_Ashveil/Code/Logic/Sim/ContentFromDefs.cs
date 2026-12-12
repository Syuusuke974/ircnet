using System;
using System.Collections.Generic;
using Ashveil.Data;

namespace Ashveil.Logic.Sim
{
    /// <summary>
    /// Pont entre les ScriptableObjects (Data) et la simulation (specs en C# pur).
    ///
    /// La simulation connaît des rôles fixes : a1 à a5 (combo), a5b (A5 après une pause), a6 (coup
    /// supplémentaire sous Éveil), counter (riposte) et quatre emplacements de compétence
    /// (ruée, tournoiement, lanceur, coup chargé). Un ClassDef remplit ces rôles avec ses propres ActionDef :
    /// une nouvelle classe, un monstre qui réutilise un cerveau existant ou une nouvelle rencontre
    /// s'ajoutent sans code. Un nouveau rôle ou un nouveau cerveau demande du code.
    ///
    /// Les conversions marchent dans les deux sens : l'exporteur de l'éditeur écrit le contenu du
    /// prototype en assets, et les tests vérifient que l'aller-retour ne change pas le combat.
    /// </summary>
    public static class ContentFromDefs
    {
        const float Deg = MathF.PI / 180f;

        /// <summary>Au-delà de cet angle, une action frappe tout autour du joueur.</summary>
        const float FullCircleDegrees = 355f;

        /// <summary>Clés des rôles du combo, dans l'ordre de <see cref="ClassDef.combo"/>.</summary>
        public static readonly string[] ComboKeys = { "a1", "a2", "a3", "a4", "a5" };

        // ---------- Actions ----------

        public static ActionSpec ToSpec(ActionDef d, string key)
        {
            return new ActionSpec
            {
                Key = key,
                Startup = d.activeFrom,
                Active = d.activeTo - d.activeFrom,
                Recovery = d.totalFrames - d.activeTo,
                MotionValue = d.motionValue,
                Posture = d.postureDamage,
                Hitstop = SimMath.F(d.hitstopFrames),
                Range = d.range,
                Arc = d.arcDegrees >= FullCircleDegrees ? 7f : d.arcDegrees * Deg,
                Swing = (SwingMode)(int)d.swing,
                SwingFrom = d.swingFromDegrees * Deg,
                SwingTo = d.swingToDegrees * Deg,
                Step = d.lunge,
                Dash = d.dash,
                Knockback = d.knockback,
                Launch = d.launches ? d.launchSpeed : 0f,
                Pull = d.pull,
                MultiHits = d.hits,
                Heavy = d.heavy,
                ImpactFrame = d.impactFrame,
                WallBounce = d.wallBounce,
                Onomatopoeia = string.IsNullOrEmpty(d.onomatopoeia) ? null : d.onomatopoeia,
            };
        }

        /// <summary>Écrit une spec dans un ActionDef (exporteur). Le gel est arrondi à la frame supérieure.</summary>
        public static void ToDef(ActionSpec s, ActionDef d)
        {
            d.activeFrom = s.Startup;
            d.activeTo = s.Startup + s.Active;
            d.totalFrames = s.Startup + s.Active + s.Recovery;
            d.cancelFrom = d.activeTo;
            d.motionValue = s.MotionValue;
            d.postureDamage = s.Posture;
            d.hitstopFrames = (int)MathF.Ceiling(s.Hitstop * 60f - 1e-3f);
            d.range = s.Range;
            d.shape = HitShape.Cone;
            d.arcDegrees = s.Arc >= 6.2f ? 360f : s.Arc / Deg;
            d.swing = (SwingArc)(int)s.Swing;
            d.swingFromDegrees = s.SwingFrom / Deg;
            d.swingToDegrees = s.SwingTo / Deg;
            d.lunge = s.Step;
            d.dash = s.Dash;
            d.knockback = s.Knockback;
            d.launches = s.Launch > 0;
            d.launchSpeed = s.Launch > 0 ? s.Launch : d.launchSpeed;
            d.pull = s.Pull;
            d.hits = s.MultiHits;
            d.heavy = s.Heavy;
            d.impactFrame = s.ImpactFrame;
            d.wallBounce = s.WallBounce;
            d.onomatopoeia = s.Onomatopoeia ?? "";
        }

        // ---------- Monstres ----------

        public static EnemySpec ToSpec(MonsterDef d, int level, List<string> warnings = null)
        {
            if (!Enum.TryParse(d.brain, true, out EnemyBrain brain))
            {
                warnings?.Add($"{d.name} : cerveau « {d.brain} » inconnu, Rôdeur utilisé");
                brain = EnemyBrain.Rodeur;
            }
            return new EnemySpec
            {
                Key = KeyOf(d),
                Name = string.IsNullOrEmpty(d.DisplayName) ? d.name : d.DisplayName,
                Hp = Math.Max(1, d.MaxHp(level)),
                Posture = d.postureMax,
                Speed = d.moveSpeed,
                Radius = d.radius,
                Height = d.height,
                Mass = d.mass,
                FrontGuard = d.frontGuard > 0,
                GuardBlock = d.frontGuard > 0 ? d.frontGuard : 0.75f,
                Elite = d.rank == MonsterRank.Elite,
                Boss = d.rank == MonsterRank.ZoneBoss || d.rank == MonsterRank.WorldBoss,
                SuperArmor = d.superArmor,
                Brain = brain,
            };
        }

        /// <summary>
        /// Écrit une spec dans un MonsterDef. Les PV suivent la courbe du GDD : le rang donne le gros
        /// multiplicateur, hpTweak le reste, pour retomber sur les PV de la spec au niveau donné.
        /// </summary>
        public static void ToDef(EnemySpec s, MonsterDef d, int level)
        {
            d.rank = s.Boss ? MonsterRank.ZoneBoss : s.Elite ? MonsterRank.Elite : MonsterRank.Normal;
            float curve = 50f * MathF.Pow(1f + level / 10f, 1.75f) * MonsterDef.RankMultiplier(d.rank);
            d.hpTweak = s.Hp / curve;
            d.postureMax = s.Posture;
            d.moveSpeed = s.Speed;
            d.radius = s.Radius;
            d.height = s.Height;
            d.mass = s.Mass;
            d.frontGuard = s.FrontGuard ? s.GuardBlock : 0f;
            d.superArmor = s.SuperArmor;
            d.brain = s.Brain.ToString();
        }

        static string KeyOf(ContentDef d) => string.IsNullOrEmpty(d.Id) ? d.name : d.Id;

        // ---------- Assemblage ----------

        /// <summary>
        /// Contenu de combat pour une classe et une rencontre. Ce qui manque (champ vide) garde la valeur
        /// du prototype : on peut remplacer une seule action ou un seul monstre.
        /// </summary>
        public static SliceContent Build(ClassDef cls, EncounterDef enc, List<string> warnings = null)
        {
            var c = SliceContent.Default();

            if (cls != null)
            {
                if (cls.combo != null)
                    for (int i = 0; i < cls.combo.Length && i < ComboKeys.Length; i++)
                        if (cls.combo[i] != null) c.Add(ToSpec(cls.combo[i], ComboKeys[i]));
                if (cls.comboFinisherDelayed != null) c.Add(ToSpec(cls.comboFinisherDelayed, "a5b"));
                if (cls.eveilExtraHit != null) c.Add(ToSpec(cls.eveilExtraHit, "a6"));
                if (cls.counter != null) c.Add(ToSpec(cls.counter, "counter"));

                if (cls.skills != null)
                    for (int i = 0; i < cls.skills.Length && i < c.SkillKeys.Length; i++)
                    {
                        var sk = cls.skills[i];
                        if (sk == null) continue;
                        if (sk.steps != null && sk.steps.Length > 0 && sk.steps[0] != null)
                            c.Add(ToSpec(sk.steps[0], c.SkillKeys[i]));
                        c.SkillCooldowns[i] = sk.cooldownFrames / 60f;
                    }

                // PV de la classe au niveau de la rencontre (Lame Écarlate niveau 10 : 300 PV).
                int level = enc != null ? enc.monsterLevel : 10;
                c.PlayerHp = cls.MaxHp(level, cls.vitality);
            }

            if (enc != null)
            {
                int level = enc.monsterLevel;
                void AddMonster(MonsterDef m)
                {
                    if (m != null) c.Add(ToSpec(m, level, warnings));
                }

                if (enc.waves != null && enc.waves.Length > 0)
                {
                    c.Waves.Clear();
                    foreach (var w in enc.waves)
                    {
                        var spawns = new List<(string, int)>();
                        foreach (var s in w.spawns ?? Array.Empty<SpawnEntry>())
                        {
                            if (s.monster == null) { warnings?.Add($"{enc.name} : vague « {w.name} » avec un monstre vide"); continue; }
                            AddMonster(s.monster);
                            spawns.Add((KeyOf(s.monster), Math.Max(1, s.count)));
                        }
                        c.Waves.Add(new WaveSpec { Title = w.name, Subtitle = w.subtitle ?? "", Spawns = spawns.ToArray() });
                    }
                }

                if (enc.boss != null) { AddMonster(enc.boss); c.BossKey = KeyOf(enc.boss); }
                if (enc.bossSummon != null) { AddMonster(enc.bossSummon); c.BossSummonKey = KeyOf(enc.bossSummon); }
                if (enc.bossDecoy != null) { AddMonster(enc.bossDecoy); c.BossDecoyKey = KeyOf(enc.bossDecoy); }
                c.ArenaRadius = enc.arenaRadius;
                c.ArenaRadiusPhase2 = enc.arenaRadiusPhase2;
            }
            return c;
        }
    }
}
