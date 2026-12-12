using System;
using static Ashveil.Logic.Sim.SimMath;

namespace Ashveil.Logic.Sim
{
    // Monstres : apparition, comportements, posture, mort, zones d'attaque.
    // Les comportements sont du code paramétré par EnemySpec (un cerveau par archétype),
    // en attendant l'interpréteur de BehaviourDef.
    public sealed partial class CombatWorld
    {
        public Enemy Spawn(string key, float x, float z, bool decoy = false)
        {
            var spec = Content.Enemies[key];
            var e = new Enemy
            {
                Id = _nextId++, Spec = spec, X = x, Z = z,
                Hp = spec.Hp, MaxHp = spec.Hp, PostMax = spec.Posture,
                Face = Angle(P.X - x, P.Z - z), State = EnemyState.Spawn,
                Cd = R(0.8f, 1.6f), Orbit = Chance(0.5) ? 1 : -1, Decoy = decoy,
            };
            Enemies.Add(e);
            Burst("smoke", x, 0.5f, z, 18, 3); Burst("ember", x, 0.3f, z, 8);
            return e;
        }

        Telegraph Tele(TeleShape shape, float x, float z, float face = 0, float r = 1, float half = 0.6f, float w = 1,
            float len = 1, float dur = 1, int dmg = 10, float kn = 4, Enemy owner = null, bool keep = false,
            bool follow = false, float feint = 0, float slow = 0, Action<Telegraph, bool> onEnd = null)
        {
            var t = new Telegraph
            {
                Id = _nextId++, Shape = shape, X = x, Z = z, Face = face, Radius = r, HalfAngle = half, Width = w,
                Length = len, Duration = dur, Damage = dmg, Knock = kn, Owner = owner, Keep = keep, Follow = follow,
                Feint = feint, SlowOnHit = slow, OnEnd = onEnd,
            };
            Telegraphs.Add(t);
            return t;
        }

        void RemoveTele(Telegraph t)
        {
            if (t == null || t.Removed) return;
            t.Removed = true;
            Telegraphs.Remove(t);
        }

        void CancelTele(Enemy e)
        {
            if (e.Tele != null && !e.Tele.Keep) { RemoveTele(e.Tele); e.Tele = null; }
        }

        void UpdateTelegraphs(float edt, float rdt)
        {
            for (int i = Telegraphs.Count - 1; i >= 0; i--)
            {
                if (i >= Telegraphs.Count) continue;
                var t = Telegraphs[i];
                if (t.Done)
                {
                    t.FadeLeft -= rdt;
                    if (t.FadeLeft <= 0) RemoveTele(t);
                    continue;
                }
                float dt = t.Owner != null && t.Owner.Hitstop > 0 ? 0 : edt;
                t.T += dt;
                if (t.Follow && t.Owner != null && !t.Owner.Dead) { t.X = t.Owner.X; t.Z = t.Owner.Z; }
                if (t.T >= t.Duration)
                {
                    t.Done = true;
                    t.FadeLeft = 0.2f;
                    bool hit = t.Contains(P.X, P.Z, 0.35f);
                    if (hit) Hurt(t.Damage, t.X, t.Z, t.Knock, t);
                    t.OnEnd?.Invoke(t, hit);
                }
            }
        }

        void Fuse(Enemy e)
        {
            if (e.FuseOn || e.Dead) return;
            e.FuseOn = true;
            e.Tele = Tele(TeleShape.Circle, e.X, e.Z, r: 3, dur: 2, dmg: 15, kn: 3, owner: e, keep: true, follow: true, slow: 2,
                onEnd: (t, hit) =>
                {
                    Sound("spore"); Burst("mist", t.X, 0.6f, t.Z, 20); Burst("spore", t.X, 0.6f, t.Z, 40, 5);
                    foreach (var o in Enemies.ToArray())
                    {
                        if (o == e || o.Dead || o.State == EnemyState.Spawn) continue;
                        if (Hypot(o.X - t.X, o.Z - t.Z) < 3 + o.Spec.Radius)
                        {
                            o.Hp -= 60;
                            Cue(CueKind.Floater, o.X, o.Spec.Height + 0.6f, o.Z, "60", i: 2, color: 0xc070ff);
                            if (o.Hp <= 0) Kill(o);
                        }
                    }
                    if (!e.Dead) { e.Silent = false; Kill(e); }
                });
        }

        void BreakPosture(Enemy e)
        {
            e.Stun = e.Spec.Boss ? 5 : 3;
            e.State = EnemyState.Stun; e.St = 0; e.Post = e.PostMax;
            if (e.Tele != null && !e.Tele.Keep) CancelTele(e);
            if (e.Flo != null)
            {
                RemoveTele(e.Flo); e.Flo = null; e.FloT = 32;
                Banner("Floraison interrompue", "La reine vacille", 1.6f);
            }
            Bus.Publish(new PostureBroken { TargetId = e.Id, StunFrames = (int)(e.Stun * 60), X = e.X, Z = e.Z });
            Ono("BRISÉ!"); Cue(CueKind.Impact);
            P.Hitstop = MathF.Max(P.Hitstop, 0.14f); e.Hitstop = MathF.Max(e.Hitstop, 0.14f);
            Sound("break"); AddStyle(80); AddEveil(15); Stats.Breaks++; Cue(CueKind.Vibrate, i: 40);
            Burst("gold", e.X, e.Spec.Height * 0.6f, e.Z, 40, 10);
            Cue(CueKind.Shock, e.X, 0, e.Z, a: 3, d: 0.35f, color: 0xffc94a);
        }

        void Kill(Enemy e)
        {
            if (e.Dead) return;
            e.Dead = true; e.DeadT = 0;
            if (e.Tele != null && e.Spec.Brain == EnemyBrain.Champi && !e.Tele.Done) e.Tele.T = e.Tele.Duration;
            else if (e.Tele != null && !e.Tele.Keep) RemoveTele(e.Tele);
            if (e.Flo != null) RemoveTele(e.Flo);
            if (e.Spec.Brain != EnemyBrain.Champi)
                for (int i = Telegraphs.Count - 1; i >= 0; i--)
                    if (Telegraphs[i].Owner == e && !Telegraphs[i].Done) RemoveTele(Telegraphs[i]);
            Burst(e.Decoy ? "mist" : "smoke", e.X, 0.8f, e.Z, 26); Burst(e.Decoy ? "petal" : "ember", e.X, 1, e.Z, 20);
            if (P.Lock == e) P.Lock = null;
            if (!e.Decoy && !e.Silent) { Stats.Kills++; DropLoot(e); }
            if (e.Spec.Boss) Win(e);
        }

        void UpdateEnemies(float dt, float rdt)
        {
            int winding = 0;
            foreach (var e in Enemies) if (e.State == EnemyState.Wind && e.Spec.Brain == EnemyBrain.Rodeur && !e.Dead) winding++;

            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Enemies.Count) continue;
                var e = Enemies[i];
                if (e.Dead)
                {
                    e.DeadT += rdt;
                    if (e.DeadT >= 0.55f) Enemies.RemoveAt(i);
                    continue;
                }

                float edt = dt;
                if (e.Hitstop > 0) { e.Hitstop -= rdt; edt = 0; }
                e.St += edt;

                if (e.State == EnemyState.Spawn) { if (e.St >= 0.7f) { e.State = EnemyState.Chase; e.St = 0; } continue; }
                if (e.State == EnemyState.Intro) continue;
                if (e.State == EnemyState.Trans) { UpdateTransition(e); continue; }

                e.X += e.Vx * edt; e.Z += e.Vz * edt;
                float fr = MathF.Exp(-6 * edt);
                e.Vx *= fr; e.Vz *= fr;
                if (e.Y > 0 || e.Vy > 0)
                {
                    e.Y += e.Vy * edt; e.Vy -= 24 * edt;
                    if (e.Y <= 0)
                    {
                        e.Y = 0;
                        if (e.Vy < -5) { Burst("dust", e.X, 0.2f, e.Z, 8); Shake(0.12f); }
                        e.Vy = 0;
                        if (e.State == EnemyState.Air) { e.State = EnemyState.Down; e.St = 0; }
                    }
                }
                e.PostT += edt;
                if (e.PostT > 2 && e.Post > 0 && e.Stun <= 0) e.Post = MathF.Max(0, e.Post - e.PostMax * 0.2f * edt);
                if (e.Lunge > 0) e.Lunge -= edt;

                if (e.Stun > 0)
                {
                    e.Stun -= edt;
                    if (e.Stun <= 0) { e.Post = 0; e.State = EnemyState.Chase; e.St = 0; }
                }
                else if (e.State == EnemyState.Air || e.State == EnemyState.Down)
                {
                    if (e.State == EnemyState.Down && e.St > 0.4f) { e.State = EnemyState.Chase; e.St = 0; }
                }
                else if (e.HitT > 0) e.HitT -= edt;
                else if (edt > 0) Think(e, edt, ref winding);

                // Bord de l'arène, avec rebond mural après un coup puissant.
                float r = Hypot(e.X, e.Z), lim = Arena - e.Spec.Radius;
                if (r > lim)
                {
                    float nx = e.X / r, nz = e.Z / r, sp = Hypot(e.Vx, e.Vz);
                    if (e.WallOk && sp > 6)
                    {
                        float dot = e.Vx * nx + e.Vz * nz;
                        e.Vx = (e.Vx - 2 * dot * nx) * 0.55f; e.Vz = (e.Vz - 2 * dot * nz) * 0.55f;
                        e.WallOk = false;
                        Burst("spark", e.X, 1, e.Z, 16); Burst("dust", e.X, 0.6f, e.Z, 10);
                        AddStyle(10);
                        Cue(CueKind.Floater, e.X, e.Spec.Height + 1, e.Z, "Rebond", i: 2, color: 0xffc94a);
                        HitEnemy(e, 0.3f, 10, 0.05f);
                    }
                    e.X = nx * lim; e.Z = nz * lim;
                }
            }

            // Séparation : les monstres se poussent selon leur masse.
            for (int i = 0; i < Enemies.Count; i++)
            {
                var a = Enemies[i];
                if (a.Dead) continue;
                for (int j = i + 1; j < Enemies.Count; j++)
                {
                    var b = Enemies[j];
                    if (b.Dead) continue;
                    float dx = b.X - a.X, dz = b.Z - a.Z, d = Hypot(dx, dz), m = a.Spec.Radius + b.Spec.Radius;
                    if (d < m && d > 1e-4f)
                    {
                        float p = (m - d) / 2, ta = b.Spec.Mass / (a.Spec.Mass + b.Spec.Mass);
                        a.X -= dx / d * p * 2 * ta; a.Z -= dz / d * p * 2 * ta;
                        b.X += dx / d * p * 2 * (1 - ta); b.Z += dz / d * p * 2 * (1 - ta);
                    }
                }
            }
        }

        void Think(Enemy e, float dt, ref int winding)
        {
            switch (e.Spec.Brain)
            {
                case EnemyBrain.Rodeur: Rodeur(e, dt, ref winding); break;
                case EnemyBrain.Champi: Champi(e, dt); break;
                case EnemyBrain.Gardien: Gardien(e, dt); break;
                case EnemyBrain.Chasseur: Chasseur(e, dt); break;
                case EnemyBrain.Reine: Queen(e, dt, false); break;
                case EnemyBrain.Ombre: Queen(e, dt, true); break;
            }
        }

        // Rôdeur : tourne autour du joueur en meute, 3 attaques simultanées au plus.
        void Rodeur(Enemy e, float dt, ref int winding)
        {
            float dx = P.X - e.X, dz = P.Z - e.Z, d = MathF.Max(Hypot(dx, dz), 1e-3f), ang = Angle(dx, dz);
            if (e.State == EnemyState.Chase)
            {
                e.Cd -= dt;
                float tx = dx / d, tz = dz / d, sp = e.Spec.Speed;
                if (e.Cd > 0 && d < 4.2f)
                {
                    float oa = ang + e.Orbit * 1.7f;
                    tx = MathF.Sin(oa); tz = MathF.Cos(oa); sp *= 0.55f;
                }
                if (d > 2 || e.Cd > 0) { e.X += tx * sp * dt; e.Z += tz * sp * dt; }
                e.Face = Turn(e.Face, ang, 10 * dt);
                if (d < 2.5f && e.Cd <= 0 && winding < 3 && !P.Dead)
                {
                    winding++;
                    e.State = EnemyState.Wind; e.St = 0; e.Face = ang;
                    e.Tele = Tele(TeleShape.Cone, e.X, e.Z, ang, r: 2.3f, half: 0.7f, dur: 0.55f, dmg: 20, kn: 4, owner: e,
                        onEnd: (t, hit) => { e.X += MathF.Sin(e.Face) * 1.1f; e.Z += MathF.Cos(e.Face) * 1.1f; e.Lunge = 0.2f; });
                }
            }
            else if (e.State == EnemyState.Wind)
            {
                if (e.Tele == null || e.Tele.Removed) { e.State = EnemyState.Chase; e.Tele = null; return; }
                e.Tele.X = e.X; e.Tele.Z = e.Z;
                if (e.Tele.Done) { e.State = EnemyState.Rec; e.St = 0; e.Cd = R(1.4f, 2.4f); e.Tele = null; }
            }
            else if (e.State == EnemyState.Rec)
            {
                if (e.St > 0.45f) e.State = EnemyState.Chase;
            }
        }

        // Champispore : avance lentement ; frappé, il explose 2 s plus tard (et blesse aussi les monstres).
        void Champi(Enemy e, float dt)
        {
            if (e.FuseOn) return;
            float dx = P.X - e.X, dz = P.Z - e.Z, d = MathF.Max(Hypot(dx, dz), 1e-3f);
            e.Face = Turn(e.Face, Angle(dx, dz), 4 * dt);
            if (d > 1.6f) { e.X += dx / d * e.Spec.Speed * dt; e.Z += dz / d * e.Spec.Speed * dt; }
            e.Hop = MathF.Abs(MathF.Sin(Now * 6 + e.Id)) * 0.25f;
        }

        // Gardien d'écorce : tourne lentement, bloque de face, frappe le sol devant lui.
        void Gardien(Enemy e, float dt)
        {
            float dx = P.X - e.X, dz = P.Z - e.Z, d = MathF.Max(Hypot(dx, dz), 1e-3f), ang = Angle(dx, dz);
            if (e.State == EnemyState.Chase)
            {
                e.Cd -= dt;
                e.Face = Turn(e.Face, ang, 1.5f * dt);
                if (d > 2.6f) { e.X += MathF.Sin(e.Face) * e.Spec.Speed * dt; e.Z += MathF.Cos(e.Face) * e.Spec.Speed * dt; }
                if (d < 3.4f && e.Cd <= 0 && MathF.Abs(AngleDiff(e.Face, ang)) < 0.8f)
                {
                    e.State = EnemyState.Wind; e.St = 0;
                    e.Tele = Tele(TeleShape.Circle, e.X + MathF.Sin(e.Face) * 1.7f, e.Z + MathF.Cos(e.Face) * 1.7f, r: 2.3f, dur: 0.95f, dmg: 30, kn: 6, owner: e,
                        onEnd: (t, hit) => { Shake(0.35f); Burst("dust", t.X, 0.3f, t.Z, 14, 5); Cue(CueKind.Shock, t.X, 0, t.Z, a: 2.6f, d: 0.3f, color: 0xc8a070); });
                }
            }
            else if (e.State == EnemyState.Wind)
            {
                if (e.Tele == null || e.Tele.Removed) { e.State = EnemyState.Chase; e.Tele = null; return; }
                if (e.Tele.Done) { e.State = EnemyState.Rec; e.St = 0; e.Cd = R(1.8f, 2.6f); e.Tele = null; }
            }
            else if (e.State == EnemyState.Rec)
            {
                if (e.St > 0.8f) e.State = EnemyState.Chase;
            }
        }

        // Chasseur sans visage (élite) : feinte au corps à corps, salve de 3 dagues à distance, disparaît et réapparaît dans le dos.
        void Chasseur(Enemy e, float dt)
        {
            float dx = P.X - e.X, dz = P.Z - e.Z, d = MathF.Max(Hypot(dx, dz), 1e-3f), ang = Angle(dx, dz);
            switch (e.State)
            {
                case EnemyState.Chase:
                    e.Cd -= dt; e.SuperArmorNow = false;
                    e.Face = Turn(e.Face, ang, 12 * dt);
                    if (d > 7.5f && e.Cd < 1.2f) { e.State = EnemyState.Vanish; e.St = 0; Burst("smoke", e.X, 1, e.Z, 22, 3); return; }
                    if (d > 2.4f) { e.X += dx / d * e.Spec.Speed * dt; e.Z += dz / d * e.Spec.Speed * dt; }
                    if (e.Cd <= 0 && d < 3.2f)
                    {
                        e.State = EnemyState.Wind; e.St = 0; e.SuperArmorNow = true; e.Face = ang;
                        e.Tele = Tele(TeleShape.Cone, e.X, e.Z, ang, r: 2.9f, half: 0.85f, dur: 0.95f, feint: 0.42f, dmg: 45, kn: 6, owner: e,
                            onEnd: (t, hit) =>
                            {
                                e.X += MathF.Sin(e.Face) * 1.3f; e.Z += MathF.Cos(e.Face) * 1.3f;
                                Cue(new FxCue { Kind = CueKind.Arc, I = (int)SwingMode.Horizontal, A = 1.4f, B = -1.4f, C = 2.9f, D = 0.08f, X = e.X, Y = 1.3f, Z = e.Z, Face = e.Face, Color = 0x8ff7ff, Fixed = true });
                                Sound("slash");
                            });
                    }
                    else if (e.Cd <= 0 && d < 8 && d >= 3.2f)
                    {
                        e.State = EnemyState.Wind; e.St = 0; e.SuperArmorNow = true; e.Face = ang;
                        Telegraph main = null;
                        for (int k = -1; k <= 1; k++)
                        {
                            var t = Tele(TeleShape.Rect, e.X, e.Z, ang + k * 0.38f, w: 0.7f, len: 9, dur: 0.75f, dmg: 25, kn: 3, owner: e,
                                onEnd: (tt, hit) => Burst("cyan", tt.X + MathF.Sin(tt.Face) * 4.5f, 1, tt.Z + MathF.Cos(tt.Face) * 4.5f, 15, 1));
                            if (k == 0) main = t;
                        }
                        e.Tele = main;
                    }
                    break;

                case EnemyState.Vanish:
                    e.Visible = e.St < 0.15f;
                    if (e.St > 0.6f)
                    {
                        float a = P.Face + MathF.PI + R(-0.6f, 0.6f);
                        e.X = P.X + MathF.Sin(a) * 2.6f; e.Z = P.Z + MathF.Cos(a) * 2.6f;
                        e.Visible = true; e.State = EnemyState.Chase; e.Cd = 0;
                        e.Face = Angle(P.X - e.X, P.Z - e.Z);
                        Burst("smoke", e.X, 1, e.Z, 22, 3);
                    }
                    break;

                case EnemyState.Wind:
                    if (e.Tele == null || e.Tele.Removed || e.Tele.Done)
                    {
                        e.State = EnemyState.Rec; e.St = 0; e.SuperArmorNow = false; e.Cd = R(1.2f, 2f); e.Tele = null;
                    }
                    break;

                case EnemyState.Rec:
                    if (e.St > 0.55f) e.State = EnemyState.Chase;
                    break;
            }
        }

        // Mère-Ronces (et son reflet en phase 2) : racines, balayage, frappe au sol, invocations, Floraison sanglante.
        void Queen(Enemy e, float dt, bool decoy)
        {
            float dx = P.X - e.X, dz = P.Z - e.Z, d = MathF.Max(Hypot(dx, dz), 1e-3f), ang = Angle(dx, dz);
            if (!decoy && e.Phase == 1 && e.Hp <= e.MaxHp * 0.5f) { StartTransition(e); return; }

            if (e.State == EnemyState.Chase)
            {
                e.Cd -= dt;
                if (!decoy) { e.SumT -= dt; if (e.Phase == 2) e.FloT -= dt; }
                e.Face = Turn(e.Face, ang, 2 * dt);
                if (d > 5.5f) { e.X += MathF.Sin(e.Face) * e.Spec.Speed * dt; e.Z += MathF.Cos(e.Face) * e.Spec.Speed * dt; }

                if (!decoy && e.Phase == 2 && e.FloT <= 0 && e.Flo == null)
                {
                    e.Flo = Tele(TeleShape.Circle, e.X, e.Z, r: 9, dur: 20, dmg: (int)MathF.Round(P.MaxHp * 0.9f), kn: 12, owner: e, keep: true, follow: true,
                        onEnd: (t, hit) =>
                        {
                            e.Flo = null; e.FloT = 32;
                            Sound("boom"); Shake(1.1f); Cue(CueKind.Impact); Burst("petal", t.X, 1, t.Z, 140, 12);
                            Cue(CueKind.Shock, t.X, 0, t.Z, a: 10, d: 0.6f, color: 0xff2d55); Ono("DOGOOM!");
                        });
                    Banner("Floraison sanglante", "Brise sa posture en 20 s ou esquive au dernier instant", 2.6f);
                    return;
                }
                if (!decoy && e.SumT <= 0)
                {
                    e.SumT = 30;
                    int n = 0;
                    foreach (var o in Enemies) if (!o.Dead && o.Spec.Brain == EnemyBrain.Champi) n++;
                    for (int i = n; i < 4; i++)
                    {
                        float a = R(0, Tau);
                        Spawn(Content.BossSummonKey, e.X + MathF.Sin(a) * 3.2f, e.Z + MathF.Cos(a) * 3.2f);
                    }
                    e.State = EnemyState.Rec; e.St = 0;
                    return;
                }
                if (e.Cd <= 0)
                {
                    string k;
                    if (e.Flo != null) k = "roots";
                    else if (d < 4.2f) k = Chance(0.5) ? "slam" : "sweep";
                    else if (d < 7.6f) k = Chance(0.7) ? "sweep" : "roots";
                    else k = "roots";
                    if (decoy && k == "slam") k = "sweep";
                    QueenAttack(e, k, ang);
                    e.Cd = e.Flo != null ? 2.8f : decoy ? 2.6f : e.Phase == 2 ? 1.3f : 1.8f;
                }
            }
            else if (e.State == EnemyState.Wind)
            {
                if (e.Tele == null || e.Tele.Removed || e.Tele.Done) { e.State = EnemyState.Rec; e.St = 0; e.Tele = null; }
            }
            else if (e.State == EnemyState.Rec)
            {
                if (e.St > 0.55f) e.State = EnemyState.Chase;
            }
        }

        void QueenAttack(Enemy e, string k, float ang)
        {
            e.Attack = k; e.State = EnemyState.Wind; e.St = 0;
            if (k == "roots")
            {
                int n = e.Phase == 2 ? 4 : 2;
                Telegraph main = null;
                for (int i = 0; i <= n; i++)
                {
                    float px = P.X, pz = P.Z;
                    if (i > 0) { float r = R(1.8f, 3.8f), b = R(0, Tau); px += MathF.Sin(b) * r; pz += MathF.Cos(b) * r; }
                    var t = Tele(TeleShape.Circle, px, pz, r: 1.6f, dur: 0.85f, dmg: 35, kn: 3, owner: e,
                        onEnd: (tt, hit) => { Cue(CueKind.Spikes, tt.X, 0, tt.Z); Burst("dust", tt.X, 0.3f, tt.Z, 8); Sound("heavy-hit"); });
                    if (i == 0) main = t;
                }
                e.Tele = main;
            }
            else if (k == "sweep")
            {
                e.Face = ang;
                e.Tele = Tele(TeleShape.Cone, e.X, e.Z, ang, r: 7.4f, half: 1.05f, dur: 1, dmg: 50, kn: 8, owner: e,
                    onEnd: (t, hit) =>
                    {
                        Shake(0.4f); Sound("heavy");
                        Cue(new FxCue { Kind = CueKind.Arc, I = (int)SwingMode.Horizontal, A = 1.05f, B = -1.05f, C = 7.4f, D = 0.1f, X = e.X, Y = 1.4f, Z = e.Z, Face = t.Face, Color = 0x8a1030, Fixed = true });
                    });
            }
            else
            {
                e.Tele = Tele(TeleShape.Circle, e.X, e.Z, r: 3.9f, dur: 1.1f, dmg: 110, kn: 10, owner: e,
                    onEnd: (t, hit) =>
                    {
                        Shake(0.8f); Cue(CueKind.Shock, t.X, 0, t.Z, a: 4.2f, d: 0.45f, color: 0xff2d55); Sound("boom");
                        Burst("dust", t.X, 0.3f, t.Z, 24, 7);
                        for (int i = 0; i < 6; i++) { float a = i / 6f * Tau; Cue(CueKind.Spikes, t.X + MathF.Sin(a) * 2.6f, 0, t.Z + MathF.Cos(a) * 2.6f); }
                    });
            }
        }

        void StartTransition(Enemy e)
        {
            e.State = EnemyState.Trans; e.St = 0; e.Inv = true;
            for (int i = Telegraphs.Count - 1; i >= 0; i--) if (Telegraphs[i].Owner == e) RemoveTele(Telegraphs[i]);
            e.Tele = null;
            Letterbox(true);
            Banner("La Lune Rouge se lève", "Phase 2 · Mère-Ronces", 2.8f);
            _redTarget = 1; ArenaTarget = Content.ArenaRadiusPhase2; Thorns = true;
            Sound("boom"); Shake(0.6f);
        }

        void UpdateTransition(Enemy e)
        {
            if (e.St > 1.4f && !e.TransPeak)
            {
                e.TransPeak = true;
                Ono("DOGOOM!"); Cue(CueKind.Impact); Shake(1.1f); Burst("petal", e.X, 4, e.Z, 120, 9); Sound("boom");
            }
            if (e.St >= 3)
            {
                e.State = EnemyState.Chase; e.St = 0; e.Inv = false; e.Phase = 2; e.Post = 0; e.Cd = 1; e.FloT = 7;
                Letterbox(false);
                Bus.Publish(new BossPhaseChanged { BossId = e.Id, Phase = 2 });
                float a = Angle(e.X, e.Z) + MathF.PI;
                var o = Spawn(Content.BossDecoyKey, MathF.Sin(a) * 7, MathF.Cos(a) * 7, decoy: true);
                o.Phase = 2;
            }
        }
    }
}
