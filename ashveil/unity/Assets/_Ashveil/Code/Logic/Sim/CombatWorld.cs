using System;
using System.Collections.Generic;
using Ashveil.Core;
using static Ashveil.Logic.Sim.SimMath;

namespace Ashveil.Logic.Sim
{
    /// <summary>
    /// Simulation complète d'une partie de la vertical slice, portée du prototype web.
    /// C# pur : avance par ticks fixes de 1/60 s (<see cref="Tick"/>), ne lit que des InputCommand,
    /// publie événements et indications de mise en scène sur l'EventBus. La View ne fait que lire.
    /// Ce fichier contient le joueur ; les monstres sont dans CombatWorld.Enemies.cs,
    /// les vagues et le butin dans CombatWorld.Flow.cs.
    /// </summary>
    public sealed partial class CombatWorld : ITickable
    {
        public readonly SliceContent Content;
        public readonly EventBus Bus;
        public readonly Player P = new Player();
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly List<Telegraph> Telegraphs = new List<Telegraph>();
        public readonly List<LootDrop> Loots = new List<LootDrop>();
        public readonly CombatStats Stats = new CombatStats();

        Rng _rng;
        InputCommand _prev, _cmd;
        int _nextId = 1;

        // État du monde
        public float Now { get; private set; }
        public bool Running { get; private set; }
        public bool Over { get; private set; }
        public bool Victory { get; private set; }
        public float Arena { get; private set; }
        public float ArenaTarget { get; private set; }
        /// <summary>Lune Rouge : 0 = nuit normale, 1 = phase 2 du boss.</summary>
        public float RedMoon { get; private set; }
        float _redTarget;
        public bool Thorns { get; private set; }
        public float EnemySlowT { get; private set; }
        public float CutInT { get; private set; }
        float _worldSlow = 1f, _worldSlowT;
        float _endT;

        public CombatWorld(SliceContent content, EventBus bus, ulong seed)
        {
            Content = content ?? throw new ArgumentNullException(nameof(content));
            Bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = new Rng(seed);
        }

        float R(float a, float b) => _rng.Range(a, b);
        bool Chance(double p) => _rng.Chance(p);

        void Cue(in FxCue c) => Bus.Publish(c);
        void Cue(CueKind k, float x = 0, float y = 0, float z = 0, string text = null, int i = 0, float a = 0, float b = 0, float c = 0, float d = 0, uint color = 0, string sub = null)
            => Bus.Publish(new FxCue { Kind = k, X = x, Y = y, Z = z, Text = text, I = i, A = a, B = b, C = c, D = d, Color = color, Sub = sub });
        void Sound(string key) => Cue(CueKind.Sound, text: key);
        void Burst(string palette, float x, float y, float z, int n, float speed = 0f) => Cue(CueKind.Burst, x, y, z, palette, n, speed);
        void Shake(float a, float dx = 0, float dz = 0) => Cue(CueKind.Shake, a: a, b: dx, c: dz);
        void Banner(string title, string sub, float dur) => Cue(CueKind.Banner, text: title, sub: sub, d: dur);
        void Ono(string text) => Cue(CueKind.Ono, text: text);
        void Letterbox(bool on) => Cue(CueKind.Letterbox, i: on ? 1 : 0);
        void SpeedLines(float dur, float intensity) => Cue(CueKind.Speed, a: intensity, d: dur);

        // ------------------------------------------------------------------ démarrage

        /// <summary>Démarre une partie. <paramref name="skipToBoss"/> saute directement au boss (tests, réglages).</summary>
        public void Start(bool skipToBoss = false)
        {
            Enemies.Clear();
            Telegraphs.Clear();
            Loots.Clear();
            Stats.Loot.Clear();
            Stats.Time = 0; Stats.MaxCombo = Stats.BestRank = Stats.Perfects = Stats.Breaks = Stats.Executions = Stats.Kills = 0;
            ResetPlayer();
            Running = true; Over = false; Victory = false;
            Now = 0; Arena = ArenaTarget = Content.ArenaRadius; RedMoon = _redTarget = 0; Thorns = false;
            EnemySlowT = CutInT = 0; _worldSlow = 1; _worldSlowT = 0; _endT = 0;
            _wave = -1; _nextWaveT = 0; _spawnQueue.Clear(); _introT = 0; Boss = null;
            StartWave(skipToBoss ? Content.Waves.Count : 0);
        }

        void ResetPlayer()
        {
            var p = P;
            p.X = 0; p.Z = -5; p.Y = 0; p.Face = 0; p.Kx = p.Kz = 0;
            p.MaxHp = p.Hp = Content.PlayerHp;
            p.State = PlayerState.Idle; p.St = 0; p.Act = null; p.Exec = null;
            p.ComboWindow = 0; p.LastIndex = 0; p.LastA4 = -9;
            p.Buffer = BufferedInput.None; p.BufferT = 0;
            p.DodgeCharges = 2; p.DodgeRecharge = 0; p.DodgeT = 0; p.Ddx = 0; p.Ddz = 1;
            p.IFrame = p.PerfectUsed = false; p.Mercy = p.Invuln = p.SlowT = 0;
            p.Eveil = p.EveilT = 0;
            Array.Clear(p.Cooldowns, 0, 4);
            p.ChargeT = 0; p.ChargeLevel = 0; p.Lock = null; p.Walk = 0;
            p.Hits = 0; p.HitT = 9; p.Style = p.StyleIdle = 0; p.Rank = 0; p.LastSkill = -1; p.Hitstop = 0;
        }

        // ------------------------------------------------------------------ boucle

        /// <summary>Donne la commande du joueur pour le prochain tick.</summary>
        public void SetInput(in InputCommand cmd) => _cmd = cmd;

        /// <summary>Un tick de 1/60 s.</summary>
        public void Tick(long tick)
        {
            if (!Running) return;
            const float rdt = Dt;

            if (CutInT > 0)
            {
                // Un nouvel appui pendant le cut-in le raccourcit (comme toucher l'écran dans le prototype).
                if ((_cmd.Held & ~_prev.Held) != 0 && CutInT > 0.05f) CutInT = 0.02f;
                CutInT -= rdt;
                if (CutInT <= 0) EndCutIn();
                _prev = _cmd;
                return;
            }

            if (_worldSlowT > 0) { _worldSlowT -= rdt; if (_worldSlowT <= 0) _worldSlow = 1; }
            float dt = rdt * _worldSlow;
            if (EnemySlowT > 0) EnemySlowT -= rdt;
            float edt = P.Exec != null ? 0 : dt * (EnemySlowT > 0 ? 0.3f : 1f);

            Now += dt;
            if (!Over) Stats.Time += rdt;
            RedMoon = Lerp(RedMoon, _redTarget, Damp(1.2f, rdt));
            Arena = Lerp(Arena, ArenaTarget, Damp(1.5f, rdt));

            ReadInput();

            float pdt = dt;
            if (P.Hitstop > 0) { P.Hitstop -= rdt; pdt = 0; }
            UpdatePlayer(pdt);
            UpdateEnemies(edt, rdt);
            UpdateTelegraphs(edt, rdt);
            UpdateLoot(dt);
            UpdateWaves(dt);
            UpdateRank();

            if (Over && _endT > 0)
            {
                _endT -= rdt;
                if (_endT <= 0) { Running = false; Bus.Publish(new CombatEnded { Victory = Victory }); }
            }
        }

        // ------------------------------------------------------------------ entrées

        void ReadInput()
        {
            var c = _cmd;
            bool Pressed(InputButtons b) => c.IsHeld(b) && !_prev.IsHeld(b);
            bool Released(InputButtons b) => !c.IsHeld(b) && _prev.IsHeld(b);

            if (!Over && !P.Dead)
            {
                if (Pressed(InputButtons.Attack)) Press(BufferedInput.Attack, 0.24f);
                if (Pressed(InputButtons.Dodge)) Press(BufferedInput.Dodge, 0.2f);
                if (Pressed(InputButtons.Skill1) && P.Cooldowns[0] <= 0) Press(BufferedInput.Skill0, 0.2f);
                if (Pressed(InputButtons.Skill2) && P.Cooldowns[1] <= 0) Press(BufferedInput.Skill1, 0.2f);
                if (Pressed(InputButtons.Skill3) && P.Cooldowns[2] <= 0) Press(BufferedInput.Skill2, 0.2f);
                if (Pressed(InputButtons.Skill4)) ChargeStart();
                if (Released(InputButtons.Skill4)) ChargeEnd();
                if (Pressed(InputButtons.Eveil)) EveilButton();
                if (Pressed(InputButtons.Execute)) TryExec();
                if (c.TargetId != 0)
                {
                    var e = FindEnemy(c.TargetId);
                    if (e != null && e.Targetable) P.Lock = e;
                }
            }
            _prev = c;
        }

        void Press(BufferedInput k, float window)
        {
            P.Buffer = k;
            P.BufferT = window;
        }

        (float x, float z, float len) MoveVector()
        {
            float x = _cmd.MoveX / 127f, z = _cmd.MoveZ / 127f;
            float l = Hypot(x, z);
            if (l > 1) { x /= l; z /= l; l = 1; }
            return (x, z, l);
        }

        Enemy FindEnemy(int id)
        {
            foreach (var e in Enemies) if (e.Id == id) return e;
            return null;
        }

        // ------------------------------------------------------------------ joueur

        bool CanStart(BufferedInput k)
        {
            if (P.Dead || P.Exec != null || CutInT > 0 || _introT > 0) return false;
            switch (P.State)
            {
                case PlayerState.Idle:
                case PlayerState.Move: return true;
                case PlayerState.Hurt: return k == BufferedInput.Dodge && P.St > F(8);
                case PlayerState.Dodge: return P.DodgeT >= F(14);
                case PlayerState.Charge: return k == BufferedInput.Dodge;
                case PlayerState.Act:
                {
                    var a = P.Act;
                    float t1 = F(a.Spec.ActiveEnd);
                    if (a.Key == "counter") return false;
                    if (a.Key == "mont" && a.T < t1 + 0.62f) return false;
                    return a.T >= t1;
                }
                default: return false;
            }
        }

        /// <summary>Auto-ciblage : cible verrouillée, sinon la plus proche devant, avec une préférence pour élites et boss.</summary>
        public Enemy PickTarget()
        {
            var l = P.Lock;
            if (l != null && l.Targetable && Hypot(l.X - P.X, l.Z - P.Z) < 10) return l;
            Enemy best = null;
            float bs = 1e9f;
            foreach (var e in Enemies)
            {
                if (!e.Targetable) continue;
                float dx = e.X - P.X, dz = e.Z - P.Z, d = Hypot(dx, dz) - e.Spec.Radius;
                if (d > 7.5f) continue;
                float s = d;
                if (MathF.Abs(AngleDiff(P.Face, Angle(dx, dz))) > 1.05f) s += 2.5f;
                if (e.Spec.Elite) s -= 0.6f;
                if (e.Spec.Boss) s -= 0.4f;
                if (s < bs) { bs = s; best = e; }
            }
            return best;
        }

        void StartAct(string key, bool combo = false, int level = 1, Enemy target = null)
        {
            var spec = Content.Action(key);
            var a = new ActionRun { Spec = spec, Combo = combo, Level = level, Step = spec.Step };
            var tg = target ?? PickTarget();
            a.Target = tg;
            if (tg != null)
            {
                P.Face = Angle(tg.X - P.X, tg.Z - P.Z);
                float dist = Hypot(tg.X - P.X, tg.Z - P.Z) - tg.Spec.Radius;
                if (spec.Dash <= 0 && dist > spec.Range * 0.6f && dist < 6.5f) a.Step += MathF.Min(dist - spec.Range * 0.5f, 3.4f);
            }
            else
            {
                var (mx, mz, ml) = MoveVector();
                if (ml > 0.2f) P.Face = Angle(mx, mz);
            }
            P.State = PlayerState.Act;
            P.Act = a;
            P.St = 0;
            P.ComboWindow = 0;
        }

        void StartAttack()
        {
            int idx = (P.ComboWindow > 0 || (P.State == PlayerState.Act && P.Act.Combo)) ? P.LastIndex + 1 : 1;
            int max = P.EveilActive ? 6 : 5;
            if (idx > max) idx = 1;
            string key = "a" + idx;
            if (idx == 5 && Now - P.LastA4 > 0.3f) key = "a5b";
            P.LastIndex = idx;
            StartAct(key, combo: true);
        }

        void StartDodge()
        {
            if (P.DodgeCharges <= 0) return;
            P.DodgeCharges--;
            if (P.DodgeRecharge <= 0) P.DodgeRecharge = 1.2f;
            var (mx, mz, ml) = MoveVector();
            float a = ml > 0.2f ? Angle(mx, mz) : P.Face + MathF.PI;
            P.Ddx = MathF.Sin(a); P.Ddz = MathF.Cos(a);
            if (ml > 0.2f) P.Face = a;
            P.State = PlayerState.Dodge; P.DodgeT = 0; P.PerfectUsed = false; P.Act = null;
            Sound("dodge"); Cue(CueKind.Ghost); SpeedLines(0.16f, 0.5f); Cue(CueKind.Vibrate, i: 8);
        }

        void StartSkill(int i)
        {
            if (P.Cooldowns[i] > 0) return;
            P.Cooldowns[i] = Content.SkillCooldowns[i];
            if (P.LastSkill != i) { AddStyle(10); P.LastSkill = i; }
            StartAct(Content.SkillKeys[i]);
            if (i == 0) { SpeedLines(0.3f, 1f); Cue(CueKind.Ghost); }
        }

        void ChargeStart()
        {
            if (Over || P.Cooldowns[3] > 0 || !CanStart(BufferedInput.Skill2)) return;
            P.State = PlayerState.Charge; P.ChargeT = 0; P.Act = null; P.ChargeLevel = 0;
        }

        void ChargeEnd()
        {
            if (P.State != PlayerState.Charge) return;
            int l = P.ChargeT >= 1.2f ? 3 : P.ChargeT >= 0.8f ? 2 : 1;
            P.Cooldowns[3] = Content.SkillCooldowns[3];
            if (P.LastSkill != 3) { AddStyle(10); P.LastSkill = 3; }
            StartAct(Content.SkillKeys[3], level: l);
        }

        bool SuperArmor() => P.EveilActive || (P.State == PlayerState.Charge && P.ChargeT >= 0.8f) ||
                             (P.State == PlayerState.Act && P.Act.Key == Content.SkillKeys[3] && P.Act.Level >= 2);

        float RageMultiplier()
        {
            float h = P.EveilActive ? MathF.Min(P.HpRatio, 0.5f) : P.HpRatio;
            return Combat.DamageFormula.Rage(h);
        }

        void AddStyle(float n) { P.Style = MathF.Min(1100, P.Style + n); P.StyleIdle = 0; }

        void AddEveil(float n) { if (P.EveilActive) return; P.Eveil = MathF.Min(100, P.Eveil + n); }

        void EveilButton()
        {
            if (Over || P.Dead || P.Exec != null || CutInT > 0 || P.Eveil < 100 || P.EveilActive) return;
            CutInT = 1.25f;
            Cue(CueKind.CutIn, d: 1.25f); Sound("cut"); Cue(CueKind.Vibrate, i: 30);
        }

        void EndCutIn()
        {
            CutInT = 0;
            P.EveilT = 15; P.Eveil = 100;
            Bus.Publish(new EveilActivated { ActorId = Player.Id, DurationFrames = 900 });
            Ono("ÉVEIL!"); Cue(CueKind.Shock, P.X, 0, P.Z, a: 6, d: 0.5f, color: 0xff3352);
            Burst("aura", P.X, 1, P.Z, 60, 6); Cue(CueKind.Impact); Shake(0.5f);
        }

        /// <summary>Le joueur reçoit un coup. Retourne vrai s'il est touché.</summary>
        public bool Hurt(int dmg, float sx, float sz, float kn = 4, Telegraph src = null)
        {
            if (P.Dead || Over || P.Exec != null || P.Invuln > 0) return false;
            if (P.IFrame)
            {
                if (P.DodgeT <= F(11) + 0.06f && !P.PerfectUsed) Perfect(src);
                return false;
            }
            if (P.Mercy > 0) return false;

            P.Hp -= dmg;
            Cue(CueKind.Floater, P.X, 2, P.Z, "-" + dmg, i: 0, color: 0xff4060);
            Cue(CueKind.Vibrate, i: 70); Shake(0.4f); Sound("hurt");
            P.Style *= 0.6f; P.Hits = 0; P.Mercy = 0.5f;
            if (!SuperArmor())
            {
                P.State = PlayerState.Hurt; P.St = 0; P.Act = null;
                float a = Angle(P.X - sx, P.Z - sz);
                P.Kx = MathF.Sin(a) * kn * 2; P.Kz = MathF.Cos(a) * kn * 2;
            }
            if (src != null && src.SlowOnHit > 0) P.SlowT = src.SlowOnHit;
            if (P.Hp <= 0)
            {
                P.Hp = 0; P.State = PlayerState.Dead; P.St = 0;
                Over = true; Victory = false; _endT = 2.3f;
                Banner("K.O.", "La brume t'a englouti", 2.2f); Letterbox(true);
            }
            return true;
        }

        void Perfect(Telegraph src)
        {
            P.PerfectUsed = true;
            Stats.Perfects++;
            EnemySlowT = 1;
            AddStyle(60); AddEveil(10);
            Bus.Publish(new PerfectDodge { ActorId = Player.Id, X = P.X, Z = P.Z, SlowFrames = 60 });
            Ono("PARFAIT!"); Sound("perfect"); Cue(CueKind.Vibrate, i: 15); SpeedLines(0.35f, 0.8f);
            Burst("cyan", P.X, 1.2f, P.Z, 40);

            var owner = src?.Owner;
            var tg = owner != null && !owner.Dead && owner.Visible ? owner : PickTarget();
            if (tg != null && Hypot(tg.X - P.X, tg.Z - P.Z) < 10)
            {
                float a = Angle(P.X - tg.X, P.Z - tg.Z);
                Cue(CueKind.Ghost);
                P.X = tg.X + MathF.Sin(a) * (tg.Spec.Radius + 1.1f);
                P.Z = tg.Z + MathF.Cos(a) * (tg.Spec.Radius + 1.1f);
                P.IFrame = false; P.Invuln = 0.6f;
                StartAct("counter", target: tg);
            }
        }

        void UpdatePlayer(float dt)
        {
            if (P.Invuln > 0) P.Invuln -= dt;
            if (P.Dead) { P.St += dt; return; }

            float cdr = dt * (P.EveilActive ? 2 : 1);
            for (int i = 0; i < 4; i++) P.Cooldowns[i] = MathF.Max(0, P.Cooldowns[i] - cdr);
            if (P.DodgeCharges < 2)
            {
                P.DodgeRecharge -= dt;
                if (P.DodgeRecharge <= 0) { P.DodgeCharges++; P.DodgeRecharge = P.DodgeCharges < 2 ? 1.2f : 0; }
            }
            P.Mercy = MathF.Max(0, P.Mercy - dt);
            P.SlowT = MathF.Max(0, P.SlowT - dt);
            if (P.ComboWindow > 0) P.ComboWindow -= dt;
            P.HitT += dt;
            if (P.HitT > 2.5f) P.Hits = 0;
            P.StyleIdle += dt;
            if (P.StyleIdle > 2) P.Style = MathF.Max(0, P.Style - 12 * dt);
            if (P.EveilActive)
            {
                P.EveilT -= dt;
                P.Eveil = P.EveilT / 15f * 100f;
                if (P.EveilT <= 0) { P.EveilT = 0; P.Eveil = 0; }
            }
            if (P.BufferT > 0) { P.BufferT -= dt; if (P.BufferT <= 0) P.Buffer = BufferedInput.None; }

            if (P.Exec != null) { UpdateExec(dt); ClampToArena(); return; }

            if (P.Buffer != BufferedInput.None && CanStart(P.Buffer))
            {
                var k = P.Buffer;
                P.Buffer = BufferedInput.None;
                if (k == BufferedInput.Attack) StartAttack();
                else if (k == BufferedInput.Dodge) StartDodge();
                else StartSkill(k - BufferedInput.Skill0);
            }

            var (mx, mz, ml) = MoveVector();
            float spd = Content.PlayerSpeed * (P.SlowT > 0 ? 0.5f : 1f);
            P.X += P.Kx * dt; P.Z += P.Kz * dt;
            float fr = MathF.Exp(-9 * dt);
            P.Kx *= fr; P.Kz *= fr;
            P.St += dt;

            var s = P.State;
            switch (s)
            {
                case PlayerState.Idle:
                case PlayerState.Move:
                    if (ml > 0.15f)
                    {
                        P.X += mx * spd * ml * dt; P.Z += mz * spd * ml * dt;
                        P.Face = Turn(P.Face, Angle(mx, mz), 16 * dt);
                        P.State = PlayerState.Move;
                        P.Walk += dt * spd * ml * 1.7f;
                    }
                    else P.State = PlayerState.Idle;
                    P.Y = P.State == PlayerState.Move ? MathF.Abs(MathF.Sin(P.Walk)) * 0.06f * ml : 0;
                    break;

                case PlayerState.Dodge:
                {
                    P.DodgeT += dt;
                    float d = 22 * Dt, p = P.DodgeT / d, v = 4 / d * 1.9f * (1 - p);
                    P.X += P.Ddx * v * dt; P.Z += P.Ddz * v * dt;
                    P.IFrame = P.DodgeT >= F(2) && P.DodgeT <= 16 * Dt;
                    P.Y = 0;
                    if (P.DodgeT >= F(22)) { P.State = PlayerState.Idle; P.IFrame = false; }
                    break;
                }

                case PlayerState.Act:
                    UpdateAct(dt);
                    break;

                case PlayerState.Charge:
                {
                    P.ChargeT += dt;
                    if (ml > 0.2f) P.Face = Turn(P.Face, Angle(mx, mz), 8 * dt);
                    int l = P.ChargeT >= 1.2f ? 3 : P.ChargeT >= 0.8f ? 2 : P.ChargeT >= 0.4f ? 1 : 0;
                    if (l > P.ChargeLevel)
                    {
                        P.ChargeLevel = l;
                        Sound("tick");
                        Cue(CueKind.Shock, P.X, 0, P.Z, a: 1.5f + l, d: 0.3f, color: l == 3 ? 0xffc94au : 0xff3352u);
                        Burst(l == 3 ? "gold" : "aura", P.X, 1.5f, P.Z, 14);
                        Cue(CueKind.Vibrate, i: 10);
                    }
                    if (P.ChargeT >= 2) ChargeEnd();
                    break;
                }

                case PlayerState.Hurt:
                    if (P.St > F(18)) P.State = PlayerState.Idle;
                    break;
            }

            // Le joueur ne traverse pas les monstres, sauf en esquive ou en ruée.
            bool ghosting = s == PlayerState.Dodge || (s == PlayerState.Act && P.Act != null && P.Act.Spec.Dash > 0);
            if (!ghosting)
            {
                foreach (var e in Enemies)
                {
                    if (!e.Targetable) continue;
                    float dx = P.X - e.X, dz = P.Z - e.Z, d = Hypot(dx, dz), m = e.Spec.Radius + 0.42f;
                    if (d < m && d > 1e-4f) { P.X = e.X + dx / d * m; P.Z = e.Z + dz / d * m; }
                }
            }
            ClampToArena();
        }

        void ClampToArena()
        {
            float r = Hypot(P.X, P.Z), lim = Arena - 0.5f;
            if (r > lim) { P.X *= lim / r; P.Z *= lim / r; }
        }

        void UpdateAct(float dt)
        {
            var a = P.Act;
            var d = a.Spec;
            a.T += dt;
            float s = F(d.Startup), act = d.Active * Dt, r = d.Recovery * Dt, t1 = F(d.ActiveEnd);

            if (a.Key == "mont" && a.T >= t1)
            {
                UpdateAir(a, t1);
                if (a.T >= t1 + r) EndAct();
                return;
            }

            if (a.T < t1 && a.Step > 0)
            {
                float v = a.Step / (d.ActiveEnd * Dt);
                P.X += MathF.Sin(P.Face) * v * dt; P.Z += MathF.Cos(P.Face) * v * dt;
            }
            if (d.Dash > 0 && a.T >= s && a.T < t1)
            {
                float v = d.Dash / act;
                P.X += MathF.Sin(P.Face) * v * dt; P.Z += MathF.Cos(P.Face) * v * dt;
            }

            if (a.T >= s && !a.Started)
            {
                a.Started = true;
                bool coup = a.Key == Content.SkillKeys[3];
                int lv = coup ? a.Level : 1;
                float rg = d.Range + (coup ? 0.5f * (lv - 1) : 0);
                Cue(new FxCue
                {
                    Kind = CueKind.Arc, I = (int)d.Swing, A = d.SwingFrom, B = d.SwingTo, C = rg, D = act,
                    X = P.X, Y = d.Swing == SwingMode.Vertical ? 1.3f : 1.15f, Z = P.Z, Face = P.Face,
                    Color = P.EveilActive ? 0xffb020u : 0xff2a4au,
                });
                Sound(d.Heavy ? "heavy" : "slash");
                if (coup)
                {
                    Cue(CueKind.Shock, P.X + MathF.Sin(P.Face) * 1.6f, 0, P.Z + MathF.Cos(P.Face) * 1.6f, a: rg + 1, d: 0.45f, color: lv == 3 ? 0xffc94au : 0xff3352u);
                    Burst("dust", P.X + MathF.Sin(P.Face) * 2, 0.3f, P.Z + MathF.Cos(P.Face) * 2, 10 + lv * 6, 5);
                }
                if (a.Key == "a5" || a.Key == "a6") SpeedLines(0.12f, 0.6f);
            }

            if (a.T >= s && a.T < t1 + Dt)
            {
                if (d.MultiHits > 0)
                {
                    int k = (int)MathF.Floor((a.T - s) / act * d.MultiHits);
                    if (k != a.Tick && k < d.MultiHits) { a.Tick = k; a.HitIds.Clear(); DoHits(a); }
                }
                else DoHits(a);

                if (d.Pull > 0)
                {
                    foreach (var e in Enemies)
                    {
                        if (e.Dead || e.Spec.Boss || e.Spec.Immovable || e.State == EnemyState.Spawn) continue;
                        float dx = P.X - e.X, dz = P.Z - e.Z, dd = Hypot(dx, dz);
                        if (dd < d.Range + 1.8f && dd > 1.3f) { e.X += dx / dd * d.Pull * dt; e.Z += dz / dd * d.Pull * dt; }
                    }
                }
            }

            if (a.Key == "a4" && !a.Mark && a.T >= t1) { a.Mark = true; P.LastA4 = Now; }
            if (a.T >= t1 + r) EndAct();
        }

        static readonly float[] AirHitTimes = { 0.16f, 0.3f, 0.44f };

        void UpdateAir(ActionRun a, float t1)
        {
            float k = (a.T - t1) / 0.75f;
            P.Y = k < 1 ? 2.6f * MathF.Sin(MathF.PI * k) : 0;
            if (a.AirHits < 3 && a.T - t1 >= AirHitTimes[a.AirHits])
            {
                int n = a.AirHits++;
                float from = n % 2 == 1 ? -1.8f : 1.8f;
                Cue(new FxCue { Kind = CueKind.Arc, I = (int)SwingMode.Horizontal, A = from, B = -from, C = 3, D = 0.08f, X = P.X, Y = 1.1f + P.Y, Z = P.Z, Face = P.Face, Color = 0xff2a4a });
                Sound("slash");
                foreach (var e in Enemies)
                {
                    if (e.Dead || e.State == EnemyState.Spawn || e.Y < 0.3f) continue;
                    if (Hypot(e.X - P.X, e.Z - P.Z) - e.Spec.Radius > 3.2f) continue;
                    HitEnemy(e, 0.6f, 6, 0.045f);
                    e.Vy = MathF.Max(e.Vy, 4.6f);
                }
            }
        }

        void EndAct()
        {
            var a = P.Act;
            P.State = PlayerState.Idle; P.Act = null; P.Y = 0;
            if (a != null && a.Combo) P.ComboWindow = 0.4f;
        }

        void DoHits(ActionRun a)
        {
            var d = a.Spec;
            float rg = d.Range, mv = d.MotionValue, po = d.Posture, st = d.Hitstop;
            bool ignoreGuard = false;
            string ono = d.Onomatopoeia;
            if (a.Key == Content.SkillKeys[3])
            {
                int l = a.Level;
                mv = d.MotionValue * (l == 1 ? 1f : l == 2 ? 1.6f : 2.4f);   // 2,5 / 4 / 6
                po = d.Posture * (l == 1 ? 1f : l == 2 ? 1.75f : 3f);        // 40 / 70 / 120
                rg += 0.5f * (l - 1);
                ignoreGuard = l >= 2;
                st = 0.08f + 0.03f * l;
                ono = l == 3 ? "DOGOOM!" : l == 2 ? "ZAN!" : null;
            }

            bool any = false;
            foreach (var e in Enemies)
            {
                if (!e.Targetable || a.HitIds.Contains(e.Id)) continue;
                float dx = e.X - P.X, dz = e.Z - P.Z, dist = Hypot(dx, dz);
                if (dist - e.Spec.Radius > rg) continue;
                if (d.Arc < 6.2f && dist > 1.2f && MathF.Abs(AngleDiff(P.Face, Angle(dx, dz))) > d.Arc / 2) continue;
                a.HitIds.Add(e.Id);
                any = true;
                HitEnemy(e, mv, po, st, d.Knockback, d.Launch, d.Heavy, ignoreGuard, d.WallBounce);
            }
            if (any && !a.OnoDone && ono != null)
            {
                a.OnoDone = true;
                Ono(ono);
                if (d.ImpactFrame) Cue(CueKind.Impact);
            }
        }

        /// <summary>Applique un coup du joueur à un monstre (dégâts, posture, réaction, style).</summary>
        void HitEnemy(Enemy e, float mv, float po, float st, float kn = 0, float la = 0, bool heavy = false, bool ignoreGuard = false, bool wall = false)
        {
            if (e.Dead || e.State == EnemyState.Spawn || e.Inv || e.State == EnemyState.Intro) return;

            float dmgF = Content.PlayerAtk * mv * RageMultiplier() * (P.EveilActive ? 1.3f : 1f) * R(0.95f, 1.05f);
            if (e.Stun > 0) dmgF *= 1.5f;
            bool crit = Chance(Content.CritChance);
            if (crit) dmgF *= 1.5f;
            int dmg = (int)MathF.Round(dmgF);

            float toP = Angle(P.X - e.X, P.Z - e.Z);
            bool blocked = false;
            if (e.Spec.FrontGuard && e.Stun <= 0 && !ignoreGuard && MathF.Abs(AngleDiff(e.Face, toP)) < 1.05f)
            {
                blocked = true;
                dmg = (int)MathF.Round(dmg * (1f - e.Spec.GuardBlock));
                po *= 0.5f;
            }

            e.Hp -= dmg;
            e.Post = MathF.Min(e.PostMax, e.Post + po);
            e.PostT = 0;

            float ka = Angle(e.X - P.X, e.Z - P.Z), kx = MathF.Sin(ka), kz = MathF.Cos(ka);
            float hy = e.Y + e.Spec.Height * 0.55f;
            float stop = st * (crit ? 1.3f : 1f);
            P.Hitstop = MathF.Max(P.Hitstop, stop);
            e.Hitstop = MathF.Max(e.Hitstop, stop);

            Bus.Publish(new HitConfirmed
            {
                AttackerId = Player.Id, TargetId = e.Id, Damage = dmg, Critical = crit, Blocked = blocked, Heavy = heavy,
                HitstopFrames = (int)MathF.Round(stop * 60), X = e.X, Y = hy, Z = e.Z,
            });
            Burst("spark", e.X - kx * 0.4f, hy, e.Z - kz * 0.4f, crit ? 22 : 12);
            if (!blocked) Burst("blood", e.X, hy, e.Z, crit ? 10 : 5);
            Shake(heavy ? 0.45f : 0.16f, kx, kz);
            Sound(heavy ? "heavy-hit" : "hit");
            Cue(CueKind.Vibrate, i: heavy ? 30 : 10);

            if (blocked)
            {
                Sound("block");
                Burst("gold", e.X - kx * 0.8f, hy, e.Z - kz * 0.8f, 6);
            }
            else
            {
                bool stagger = !e.Spec.Boss && !e.Spec.SuperArmor && !e.SuperArmorNow;
                if (stagger)
                {
                    e.HitT = 0.32f;
                    if (e.State == EnemyState.Wind || e.State == EnemyState.Rec) { CancelTele(e); e.State = EnemyState.Chase; }
                }
                float mass = e.Spec.Mass;
                if (kn > 0 && !e.Spec.Immovable)
                {
                    e.Vx = kx * kn / MathF.Sqrt(mass); e.Vz = kz * kn / MathF.Sqrt(mass);
                    e.WallOk = wall;
                }
                if (la > 0 && !e.Spec.Immovable && stagger)
                {
                    e.Vy = la / MathF.Sqrt(mass);
                    e.State = EnemyState.Air;
                    CancelTele(e);
                }
                if (e.Y > 0.25f && la <= 0) { e.Vy = MathF.Max(e.Vy, 3.6f); AddStyle(5); }
            }

            P.Hits++; P.HitT = 0;
            Stats.MaxCombo = Math.Max(Stats.MaxCombo, P.Hits);
            if (P.Hits > 0 && P.Hits % 10 == 0) Bus.Publish(new ComboMilestone { ActorId = Player.Id, Count = P.Hits });
            AddStyle(3); AddEveil(1);

            if (e.Spec.Brain == EnemyBrain.Champi) Fuse(e);
            if (e.Post >= e.PostMax && e.Stun <= 0 && e.Hp > 0) BreakPosture(e);
            if (e.Hp <= 0) Kill(e);
        }

        // ------------------------------------------------------------------ exécution

        /// <summary>Monstre exécutable le plus proche (posture brisée, à moins de 5 m), ou null.</summary>
        public Enemy ExecTarget()
        {
            Enemy best = null;
            float bd = 5;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Stun <= 0 || e.Decoy) continue;
                float d = Hypot(e.X - P.X, e.Z - P.Z) - e.Spec.Radius;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        public bool IsFinalExecution(Enemy e) => e != null && e.Spec.Boss && e.Hp <= e.MaxHp * 0.1f;

        void TryExec()
        {
            if (Over || P.Dead || P.Exec != null || CutInT > 0) return;
            var e = ExecTarget();
            if (e == null) return;
            bool free = P.State == PlayerState.Idle || P.State == PlayerState.Move || P.State == PlayerState.Dodge ||
                        (P.State == PlayerState.Act && P.Act.T >= F(P.Act.Spec.ActiveEnd));
            if (!free) return;
            P.Exec = new ExecRun { Target = e, Final = IsFinalExecution(e) };
            P.State = PlayerState.Exec; P.Act = null;
            Stats.Executions++;
            Bus.Publish(new ExecutionStarted { ActorId = Player.Id, TargetId = e.Id, Finisher = P.Exec.Final });
            Letterbox(true); Sound("cut");
        }

        void UpdateExec(float dt)
        {
            var x = P.Exec;
            var e = x.Target;
            x.T += dt;
            float dur = x.Final ? 2.6f : 1.5f, hitAt = x.Final ? 1.7f : 0.85f;

            if (!x.Teleported && x.T >= 0.35f)
            {
                x.Teleported = true;
                Cue(CueKind.Ghost);
                float a = Angle(e.X - P.X, e.Z - P.Z);
                P.X = e.X + MathF.Sin(a) * (e.Spec.Radius + 1.4f);
                P.Z = e.Z + MathF.Cos(a) * (e.Spec.Radius + 1.4f);
                P.Face = a + MathF.PI;
                Sound("dodge"); SpeedLines(0.35f, 1);
                Cue(new FxCue { Kind = CueKind.Arc, I = (int)SwingMode.Horizontal, A = 2.2f, B = -2.2f, C = 3.6f, D = 0.12f, X = P.X, Y = 1.2f, Z = P.Z, Face = P.Face, Color = 0xff2a4a });
                Sound("heavy");
            }
            if (x.Final && !x.SecondSlash && x.T >= 1.05f)
            {
                x.SecondSlash = true;
                Cue(new FxCue { Kind = CueKind.Arc, I = (int)SwingMode.Vertical, A = -1.8f, B = 0.95f, C = 4.4f, D = 0.12f, X = P.X, Y = 1.3f, Z = P.Z, Face = P.Face, Color = 0xffc94a });
                Sound("heavy"); Ono("Floraison inverse"); Burst("petal", e.X, 3, e.Z, 60, 6);
            }
            if (!x.Hit && x.T >= hitAt)
            {
                x.Hit = true;
                if (x.Final) { e.Hp = 1; e.Stun = 0; }
                HitEnemy(e, x.Final ? 40 : 5, 0, 0.16f, heavy: true, ignoreGuard: true);
                Ono("ZAN!"); Cue(CueKind.Impact); Shake(0.9f); Cue(CueKind.Vibrate, i: 90);
                int heal = (int)MathF.Round(P.MaxHp * 0.1f);
                P.Hp = Math.Min(P.MaxHp, P.Hp + heal);
                Cue(CueKind.Floater, P.X, 2.2f, P.Z, "+" + heal, i: 1, color: 0x44e07c);
                AddStyle(120);
                Burst("blood", e.X, 1.5f, e.Z, 40, 9); Burst("gold", e.X, 1.5f, e.Z, 30);
                if (x.Final && !e.Dead) { e.Hp = 0; Kill(e); }
                if (!x.Final) e.Stun = MathF.Min(e.Stun, 0.25f);
            }
            if (x.T >= dur)
            {
                P.Exec = null; P.State = PlayerState.Idle; P.Invuln = 0.4f;
                Letterbox(false);
            }
        }

        // ------------------------------------------------------------------ style

        void UpdateRank()
        {
            int rk = 0;
            var th = Content.RankThresholds;
            for (int i = 0; i < th.Length; i++) if (P.Style >= th[i]) rk = i;
            if (rk > P.Rank) Bus.Publish(new StyleRankUp { ActorId = Player.Id, Rank = rk });
            P.Rank = rk;
            Stats.BestRank = Math.Max(Stats.BestRank, rk);
        }

        /// <summary>Progression vers le rang suivant, entre 0 et 1.</summary>
        public float RankProgress()
        {
            var th = Content.RankThresholds;
            float lo = th[P.Rank], hi = P.Rank < th.Length - 1 ? th[P.Rank + 1] : 1100;
            return Math.Clamp((P.Style - lo) / (hi - lo), 0, 1);
        }
    }
}
