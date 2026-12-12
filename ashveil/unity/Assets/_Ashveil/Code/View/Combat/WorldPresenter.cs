using System.Collections.Generic;
using Ashveil.Core;
using Ashveil.Logic;
using Ashveil.Logic.Sim;
using Ashveil.View.Combat.Procedural;
using UnityEngine;

namespace Ashveil.View.Combat
{
    /// <summary>
    /// Montre l'état de la simulation : décor, héros, monstres, zones d'attaque, butin, caméra, lumière.
    /// Lit CombatWorld à chaque image et n'y écrit jamais : on peut le désactiver, le combat reste identique.
    /// Les poses reprennent celles du prototype (pose, swingPose, updAir…).
    /// </summary>
    public sealed class WorldPresenter : MonoBehaviour
    {
        // Couleurs du prototype (nuit de brume → lune rouge de la phase 2).
        static readonly Color Night = ToonKit.Hex(0x151d31), RedNight = ToonKit.Hex(0x3d0b18);
        static readonly Color SkyN = ToonKit.Hex(0xa9bfe8), GroundN = ToonKit.Hex(0x46285a);
        static readonly Color SkyR = ToonKit.Hex(0xff7d8e), GroundR = ToonKit.Hex(0x3a0a1c);
        static readonly Color MoonN = ToonKit.Hex(0xdbe8ff), MoonR = ToonKit.Hex(0xff6070);
        static readonly Color RingN = ToonKit.Hex(0x5ef0ff, .28f), RingR = ToonKit.Hex(0xff2d55, .35f);

        static readonly int LightDirId = Shader.PropertyToID("_AshveilLightDir");
        static readonly int LightColorId = Shader.PropertyToID("_AshveilLightColor");
        static readonly int SkyId = Shader.PropertyToID("_AshveilSkyColor");
        static readonly int GroundId = Shader.PropertyToID("_AshveilGroundColor");
        static readonly int FogColorId = Shader.PropertyToID("_AshveilFogColor");
        static readonly int FogParamsId = Shader.PropertyToID("_AshveilFogParams");

        ToonKit _kit;
        Camera _cam;
        CombatWorld _w;
        EventBus _bus;
        readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        readonly System.Random _rnd = new System.Random(99);

        Transform _actors;
        ActorView _hero;
        readonly Dictionary<Enemy, ActorView> _enemies = new Dictionary<Enemy, ActorView>();
        readonly Dictionary<Telegraph, TeleView> _teles = new Dictionary<Telegraph, TeleView>();
        readonly List<TeleView> _telePool = new List<TeleView>();
        readonly Dictionary<LootDrop, LootView> _loots = new Dictionary<LootDrop, LootView>();
        readonly List<LootView> _lootPool = new List<LootView>();
        readonly List<Enemy> _gone = new List<Enemy>();
        readonly List<Telegraph> _teleGone = new List<Telegraph>();
        readonly List<LootDrop> _lootGone = new List<LootDrop>();

        MeshRenderer _ring;
        Material _ringMat;
        Transform _thorns;
        readonly List<(Transform t, float a, float r, float sp, float y)> _mists = new List<(Transform, float, float, float, float)>();

        // Caméra du prototype : hauteur 13,5, recul 11,5, cible lissée, zoom selon la situation.
        float _camX, _camZ = -5, _zoom = 1;
        float _shake, _shDX, _shDZ;

        public Camera Camera => _cam;
        public FxPresenter Fx { get; set; }
        public Rig HeroRig => _hero?.Rig;

        public void Init(ToonKit kit, Camera cam)
        {
            _kit = kit;
            _cam = cam;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.fieldOfView = 40;
            _cam.nearClipPlane = .1f;
            _cam.farClipPlane = 200;
            BuildEnvironment();
            _actors = new GameObject("Actors").transform;
            _actors.SetParent(transform, false);
            _hero = new ActorView(Models.Hero(kit, _actors));
        }

        public void Bind(CombatWorld world, EventBus bus)
        {
            if (_bus != null) { _bus.Unsubscribe<HitConfirmed>(OnHit); _bus.Unsubscribe<FxCue>(OnCue); }
            _w = world;
            _bus = bus;
            _bus.Subscribe<HitConfirmed>(OnHit);
            _bus.Subscribe<FxCue>(OnCue);
            foreach (var v in _enemies.Values) Destroy(v.Rig.Root.gameObject);
            _enemies.Clear();
            foreach (var t in _teles.Values) t.Release();
            _teles.Clear();
            foreach (var l in _loots.Values) l.Release();
            _loots.Clear();
            _camX = world.P.X; _camZ = world.P.Z; _zoom = 1; _shake = 0;
        }

        void OnDestroy()
        {
            if (_bus != null) { _bus.Unsubscribe<HitConfirmed>(OnHit); _bus.Unsubscribe<FxCue>(OnCue); }
        }

        void OnHit(in HitConfirmed e)
        {
            foreach (var kv in _enemies)
                if (kv.Key.Id == e.TargetId) { kv.Value.Flash = e.Blocked ? .05f : .09f; break; }
        }

        void OnCue(in FxCue c)
        {
            if (c.Kind == CueKind.Shake)
            {
                _shake = Mathf.Max(_shake, c.A);
                _shDX += c.B; _shDZ += c.C;
            }
        }

        /// <summary>Monstre sous un point de l'écran (pixels, origine en bas à gauche), ou 0.</summary>
        public ushort PickEnemy(Vector2 screen)
        {
            if (_w == null) return 0;
            ushort best = 0;
            float bd = Screen.height * .09f;
            foreach (var e in _w.Enemies)
            {
                if (!e.Targetable) continue;
                var p = _cam.WorldToScreenPoint(new Vector3(e.X, e.Spec.Height * .5f, e.Z));
                if (p.z <= 0) continue;
                float d = Vector2.Distance(screen, p) - e.Spec.Radius * Screen.height * .03f;
                if (d < bd) { bd = d; best = (ushort)e.Id; }
            }
            return best;
        }

        // ------------------------------------------------------------------ image

        void LateUpdate()
        {
            if (_w == null) return;
            float dt = Time.deltaTime;
            UpdateLighting();
            UpdateHero(dt);
            UpdateEnemies(dt);
            UpdateTelegraphs();
            UpdateLoot(dt);
            UpdateCamera(dt);
        }

        void UpdateLighting()
        {
            float red = _w.RedMoon;
            var fog = Color.Lerp(Night, RedNight, red);
            _cam.backgroundColor = fog;
            Shader.SetGlobalVector(LightDirId, new Vector4(-8, 20, -6, 0).normalized);
            Shader.SetGlobalColor(LightColorId, Color.Lerp(MoonN, MoonR, red));
            Shader.SetGlobalColor(SkyId, Color.Lerp(SkyN, SkyR, red));
            Shader.SetGlobalColor(GroundId, Color.Lerp(GroundN, GroundR, red));
            Shader.SetGlobalColor(FogColorId, fog);
            Shader.SetGlobalVector(FogParamsId, new Vector4(24, 58, 0, 0));
            RenderSettings.ambientLight = Color.Lerp(SkyN, SkyR, red) * .5f;

            ToonKit.SetTint(_ringMat, Color.Lerp(RingN, RingR, red));
            float rs = _w.Arena + .5f;
            _ring.transform.localScale = new Vector3(rs, 1, rs);
            _thorns.gameObject.SetActive(_w.Thorns);
            _thorns.localScale = new Vector3(1, Mathf.Max(.01f, red), 1);

            var camRot = _cam.transform.rotation;
            float t = Time.time;
            foreach (var (tr, a, r, sp, y) in _mists)
            {
                float ang = a + t * sp;
                tr.position = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                tr.rotation = camRot;
            }
        }

        // ------------------------------------------------------------------ héros

        void UpdateHero(float dt)
        {
            var p = _w.P;
            var r = _hero.Rig;
            r.Root.position = new Vector3(p.X, 0, p.Z);
            r.Root.rotation = Quaternion.Euler(0, p.Face * Mathf.Rad2Deg, 0);
            r.Body.localPosition = new Vector3(0, p.Y, 0);
            float bodyX = 0, legL = 0, legR = 0, armL = 0;

            if (p.Exec != null) PoseExec(p.Exec);
            else if (p.State == PlayerState.Act && p.Act != null) PoseAct(p.Act, ref bodyX, ref legL, ref legR);
            else
            {
                switch (p.State)
                {
                    case PlayerState.Dodge: PoseRest(); bodyX = .35f; legL = .9f; legR = -.4f; break;
                    case PlayerState.Charge: Pose(SwingMode.Vertical, -1.9f); bodyX = -.12f; break;
                    case PlayerState.Hurt: PoseRest(); bodyX = -.3f * Mathf.Max(0, 1 - p.St / (18 / 60f)); break;
                    case PlayerState.Dead: PoseRest(); bodyX = Mathf.Min(1.45f, p.St * 3); break;
                    default:
                        PoseRest();
                        float w = p.State == PlayerState.Move ? Mathf.Sin(p.Walk) : 0;
                        legL = w * .8f; legR = -w * .8f; armL = -w * .6f;
                        bodyX = p.State == PlayerState.Move ? .14f : 0;
                        break;
                }
            }
            r.Body.localRotation = ToonKit.ThreeEuler(bodyX, 0, 0);
            r.LegL.localRotation = ToonKit.ThreeEuler(legL, 0, 0);
            r.LegR.localRotation = ToonKit.ThreeEuler(legR, 0, 0);
            r.ArmL.localRotation = ToonKit.ThreeEuler(armL, 0, 0);

            // La cape flotte : plus haut en course, presque à l'horizontale en esquive.
            float capeTarget = (p.State == PlayerState.Move ? .5f : p.State == PlayerState.Dodge ? 1.1f : .08f) + Mathf.Sin(_w.Now * 3) * .05f;
            _hero.Cape = Mathf.Lerp(_hero.Cape, capeTarget, 1 - Mathf.Pow(.85f, dt * 60));
            r.Cape.localRotation = ToonKit.ThreeEuler(_hero.Cape, 0, 0);

            // Teintes : cheveux et fil de lame rougeoient sous Éveil ; flash rouge quand le héros est touché.
            bool ev = p.EveilActive;
            float hurtFlash = p.Mercy > .4f ? (p.Mercy - .4f) / .1f : 0;
            var flash = new Color(1, .15f, .25f, Mathf.Clamp01(hurtFlash) * .7f);
            foreach (var ren in r.Renderers)
            {
                _mpb.Clear();
                if (ren == r.HairRenderer) _mpb.SetColor(ToonKit.BaseColorId, ToonKit.Hex(ev ? 0xff3352u : 0xeef0f8u));
                else if (ren == r.EdgeRenderer) _mpb.SetColor(ToonKit.BaseColorId, ToonKit.Hex(ev ? 0xffc94au : 0xff2244u));
                if (ev && ren == r.HairRenderer) _mpb.SetColor(ToonKit.EmissionId, ToonKit.Hex(0x7a0014));
                _mpb.SetColor(ToonKit.FlashId, flash);
                ren.SetPropertyBlock(_mpb);
            }
            r.Root.gameObject.SetActive(!(p.Exec != null && p.Exec.T > .3f && p.Exec.T < .35f)); // disparaît le temps du bond
        }

        void PoseAct(ActionRun a, ref float bodyX, ref float legL, ref float legR)
        {
            var d = a.Spec;
            float s = d.Startup * SimMath.Dt, act = d.Active * SimMath.Dt, t1 = d.ActiveEnd * SimMath.Dt;
            if (a.Key == "mont" && a.T >= t1 && _w.P.Y > .1f)
            {
                // Enchaînement aérien du Lanceur : trois taillades alternées.
                Pose(SwingMode.Horizontal, Mathf.Sin(a.T * 22) * 1.8f);
            }
            else if (a.T < s) SwingPose(d, -.22f * (a.T / s));
            else SwingPose(d, Mathf.Min(1, (a.T - s) / act));
            bodyX = a.T < t1 ? .18f : .08f;
            legL = .5f; legR = -.35f;
        }

        void PoseExec(ExecRun x)
        {
            if (x.T >= .35f && x.T < .6f) SwingPose(SwingMode.Horizontal, 2.2f, -2.2f, (x.T - .35f) / .25f);
            else if (x.Final && x.T >= 1.05f) SwingPose(SwingMode.Vertical, -1.8f, .95f, Mathf.Min(1, (x.T - 1.05f) / .12f));
            else if (x.T >= .6f) Pose(SwingMode.Horizontal, -2.2f);
            else Pose(SwingMode.Horizontal, 2.2f);
        }

        void SwingPose(ActionSpec d, float p) => SwingPose(d.Swing, d.SwingFrom, d.SwingTo, p);

        void SwingPose(SwingMode m, float from, float to, float p)
        {
            if (m == SwingMode.Spin) { Pose(SwingMode.Horizontal, from + (to - from) * Mathf.Clamp01(p)); return; }
            float e = p < 0 ? p : 1 - Mathf.Pow(1 - p, 2.2f);
            Pose(m, from + (to - from) * e);
        }

        void PoseRest()
        {
            var r = _hero.Rig;
            r.SwordPivot.localPosition = new Vector3(-.36f, 1.38f, -.12f);
            r.SwordPivot.localRotation = Quaternion.identity;
            r.Sword.localPosition = Vector3.zero;
            r.Sword.localRotation = ToonKit.ThreeEuler(-.75f, 0, .38f);
            r.ArmR.localRotation = ToonKit.ThreeEuler(-.35f, 0, .1f);
        }

        void Pose(SwingMode m, float a)
        {
            var r = _hero.Rig;
            r.Sword.localPosition = new Vector3(0, 0, .3f);
            r.Sword.localRotation = ToonKit.ThreeEuler(Mathf.PI / 2, 0, 0);
            if (m == SwingMode.Vertical)
            {
                r.SwordPivot.localPosition = new Vector3(-.2f, 1.3f, 0);
                r.SwordPivot.localRotation = ToonKit.ThreeEuler(a, 0, 0);
                r.ArmR.localRotation = ToonKit.ThreeEuler(a - 1.3f, 0, 0);
            }
            else
            {
                r.SwordPivot.localPosition = new Vector3(0, 1.2f, 0);
                r.SwordPivot.localRotation = ToonKit.ThreeEuler(0, a, 0);
                r.ArmR.localRotation = ToonKit.ThreeEuler(-1.45f, a * .35f, 0);
            }
        }

        // ------------------------------------------------------------------ monstres

        void UpdateEnemies(float dt)
        {
            foreach (var e in _w.Enemies)
            {
                if (!_enemies.TryGetValue(e, out var v))
                {
                    v = new ActorView(Models.Enemy(_kit, e.Spec, _actors));
                    _enemies[e] = v;
                    v.LastX = e.X; v.LastZ = e.Z;
                }
                UpdateEnemy(e, v, dt);
            }
            _gone.Clear();
            foreach (var kv in _enemies) if (!_w.Enemies.Contains(kv.Key)) _gone.Add(kv.Key);
            foreach (var e in _gone) { Destroy(_enemies[e].Rig.Root.gameObject); _enemies.Remove(e); }
        }

        void UpdateEnemy(Enemy e, ActorView v, float dt)
        {
            var r = v.Rig;
            r.Root.gameObject.SetActive(e.Visible);
            if (!e.Visible) return;

            float jitter = e.Hitstop > 0 ? ((Time.frameCount & 1) == 0 ? .06f : -.06f) : 0;
            r.Root.position = new Vector3(e.X + jitter, 0, e.Z);
            r.Root.rotation = Quaternion.Euler(0, e.Face * Mathf.Rad2Deg, 0);

            if (e.Dead)
            {
                float k = Mathf.Max(.01f, 1 - e.DeadT / .55f);
                r.Root.localScale = Vector3.one * k;
                r.Root.position += Vector3.down * e.DeadT * .8f;
            }
            else r.Root.localScale = Vector3.one;

            float bodyY = e.Y + e.Hop;
            float targetX = 0, rotZ = 0;
            switch (e.State)
            {
                case EnemyState.Spawn:
                case EnemyState.Intro:
                    bodyY = -(1 - Mathf.Clamp01(e.St / (e.State == EnemyState.Intro ? 1.6f : .6f))) * e.Spec.Height;
                    break;
                case EnemyState.Wind:
                    var t = e.Tele;
                    targetX = t != null && t.Feint > 0
                        ? (t.T < t.Feint ? -.3f : t.T < t.Feint + .12f ? .35f : -.2f)
                        : -.28f * Mathf.Min(1, e.St / .6f);
                    break;
                case EnemyState.Air: targetX = -.6f; break;
                case EnemyState.Down: targetX = -1.2f; bodyY = Mathf.Max(bodyY, .15f); break;
                case EnemyState.Stun:
                    rotZ = Mathf.Sin(Time.time * 9 + e.Id) * .15f;
                    if (_rnd.NextDouble() < .08) Fx?.Burst("gold", new Vector3(e.X, e.Spec.Height + .4f, e.Z), 1, 1.2f);
                    break;
                case EnemyState.Trans: rotZ = Mathf.Sin(Time.time * 40) * .04f; break;
            }
            if (e.HitT > 0 && e.State != EnemyState.Air && e.State != EnemyState.Down) targetX = .25f;
            v.BodyX = Mathf.Lerp(v.BodyX, targetX, 1 - Mathf.Pow(.8f, dt * 60));
            r.Body.localPosition = new Vector3(0, bodyY, 0);
            r.Body.localRotation = ToonKit.ThreeEuler(v.BodyX, 0, rotZ);
            r.Shadow.gameObject.SetActive(!e.Dead);

            // Pattes et bras : balancement proportionnel à la vitesse affichée.
            float moved = Vector2.Distance(new Vector2(e.X, e.Z), new Vector2(v.LastX, v.LastZ));
            v.LastX = e.X; v.LastZ = e.Z;
            float speed = dt > 0 ? moved / dt : 0;
            v.Walk += dt * speed * 2.2f;
            float sw = Mathf.Sin(v.Walk) * Mathf.Clamp01(speed / 3) * .6f;
            for (int i = 0; i < r.Legs.Length; i++) r.Legs[i].localRotation = ToonKit.ThreeEuler(i % 3 == 0 ? sw : -sw, 0, 0);
            if (r.Scarf != null) r.Scarf.localRotation = ToonKit.ThreeEuler(.5f + Mathf.Clamp01(speed / 4) * .6f + Mathf.Sin(Time.time * 6) * .08f, 0, 0);

            // Teintes.
            v.Flash = Mathf.Max(0, v.Flash - dt);
            float champiPulse = e.FuseOn ? .5f + .5f * Mathf.Sin(Time.time * 18) : 0;
            Color emission = Color.clear;
            if (e.SuperArmorNow) emission = ToonKit.Hex(0x5a2a00);
            if (e.Spec.Boss && e.Phase >= 2) emission = ToonKit.Hex(0x3a0008);
            if (e.State == EnemyState.Stun) emission = ToonKit.Hex(0x40300a);
            var flash = v.Flash > 0 ? new Color(1, 1, 1, .85f) : e.Inv ? new Color(.6f, .2f, .9f, .35f) : Color.clear;
            if (r.Cap != null) r.Cap.localScale = Vector3.one * (1 + champiPulse * .15f);
            foreach (var ren in r.Renderers)
            {
                _mpb.Clear();
                if (e.Decoy || e.Spec.Brain == EnemyBrain.Ombre) _mpb.SetColor(ToonKit.BaseColorId, ToonKit.Hex(0x7a5aaa));
                if (ren == r.CapRenderer) _mpb.SetColor(ToonKit.BaseColorId, Color.Lerp(ToonKit.Hex(0x8a45b5), ToonKit.Hex(0xff70ff), champiPulse));
                _mpb.SetColor(ToonKit.EmissionId, ren == r.CapRenderer ? ToonKit.Hex(0x3a0f55) + emission : emission);
                _mpb.SetColor(ToonKit.FlashId, flash);
                ren.SetPropertyBlock(_mpb);
            }
        }

        // ------------------------------------------------------------------ zones d'attaque

        void UpdateTelegraphs()
        {
            foreach (var t in _w.Telegraphs)
            {
                if (!_teles.TryGetValue(t, out var v))
                {
                    v = null;
                    foreach (var p in _telePool) if (!p.InUse) { v = p; break; }
                    if (v == null) { v = new TeleView(_kit, transform); _telePool.Add(v); }
                    v.Take(t);
                    _teles[t] = v;
                }
                v.Sync(t);
            }
            _teleGone.Clear();
            foreach (var kv in _teles) if (kv.Key.Removed || !_w.Telegraphs.Contains(kv.Key)) _teleGone.Add(kv.Key);
            foreach (var t in _teleGone) { _teles[t].Release(); _teles.Remove(t); }
        }

        /// <summary>Zone d'attaque : fond translucide + remplissage qui grandit jusqu'à l'impact.</summary>
        sealed class TeleView
        {
            readonly MeshFilter _bgF, _fillF;
            readonly MeshRenderer _bg, _fill;
            readonly Material _bgM, _fillM;
            public bool InUse;

            public TeleView(ToonKit kit, Transform parent)
            {
                _bgM = kit.FxInstance(false);
                _fillM = kit.FxInstance(false);
                _bg = ModelBuilder.Simple("Tele", MeshKit.Disc(), _bgM, parent);
                _fill = ModelBuilder.Simple("TeleFill", MeshKit.Disc(), _fillM, parent);
                _bgF = _bg.GetComponent<MeshFilter>();
                _fillF = _fill.GetComponent<MeshFilter>();
                Release();
            }

            public void Take(Telegraph t)
            {
                InUse = true;
                var mesh = t.Shape == TeleShape.Rect ? MeshKit.Strip() : t.Shape == TeleShape.Cone ? MeshKit.Sector(t.HalfAngle) : MeshKit.Disc();
                _bgF.sharedMesh = mesh;
                _fillF.sharedMesh = mesh;
                _bg.enabled = _fill.enabled = true;
            }

            public void Release()
            {
                InUse = false;
                _bg.enabled = _fill.enabled = false;
            }

            public void Sync(Telegraph t)
            {
                float y = .04f + (t.Id % 20) * .002f;
                var rot = Quaternion.Euler(0, t.Face * Mathf.Rad2Deg, 0);
                var pos = new Vector3(t.X, y, t.Z);
                _bg.transform.SetPositionAndRotation(pos, rot);
                _fill.transform.SetPositionAndRotation(pos + Vector3.up * .001f, rot);
                float p = t.Progress;
                if (t.Shape == TeleShape.Rect)
                {
                    _bg.transform.localScale = new Vector3(t.Width, 1, t.Length);
                    _fill.transform.localScale = new Vector3(t.Width, 1, t.Length * p);
                }
                else
                {
                    _bg.transform.localScale = new Vector3(t.Radius, 1, t.Radius);
                    _fill.transform.localScale = new Vector3(t.Radius * p, 1, t.Radius * p);
                }

                uint hue = t.SlowOnHit > 0 ? 0xb36bffu : t.Owner != null && t.Owner.Spec.Boss ? 0xff1a3cu : 0xff3040u;
                var c = ToonKit.Hex(hue);
                if (t.Done)
                {
                    // Impact : flash blanc qui s'efface.
                    float k = Mathf.Clamp01(t.FadeLeft / .2f);
                    ToonKit.SetTint(_bgM, new Color(1, 1, 1, .5f * k));
                    ToonKit.SetTint(_fillM, new Color(1, .9f, .9f, .6f * k));
                    return;
                }
                if (t.FeintFlash) c = Color.white;
                ToonKit.SetTint(_bgM, new Color(c.r, c.g, c.b, .16f + .1f * p));
                ToonKit.SetTint(_fillM, new Color(c.r, c.g, c.b, .28f + .3f * p * p));
            }
        }

        // ------------------------------------------------------------------ butin

        void UpdateLoot(float dt)
        {
            foreach (var l in _w.Loots)
            {
                if (l.Picked) continue;
                if (!_loots.TryGetValue(l, out var v))
                {
                    v = null;
                    foreach (var p in _lootPool) if (!p.InUse) { v = p; break; }
                    if (v == null) { v = new LootView(_kit, transform); _lootPool.Add(v); }
                    v.Take(l);
                    _loots[l] = v;
                }
                v.Sync(l, Time.time);
            }
            _lootGone.Clear();
            foreach (var kv in _loots) if (kv.Key.Picked || !_w.Loots.Contains(kv.Key)) _lootGone.Add(kv.Key);
            foreach (var l in _lootGone) { _loots[l].Release(); _loots.Remove(l); }
        }

        /// <summary>Gemme qui tourne, colonne de lumière à partir de Rare.</summary>
        sealed class LootView
        {
            static readonly uint[] RarityColors = { 0xd8d8d8, 0x62a8ff, 0xffd447, 0x44e07c, 0xff8c2e, 0xff2d55 };
            readonly MeshRenderer _gem, _beam, _glow;
            readonly Material _beamM, _glowM;
            readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
            public bool InUse;

            public LootView(ToonKit kit, Transform parent)
            {
                _gem = ModelBuilder.Simple("Loot", MeshKit.Sphere(.22f, 6, 4), kit.Toon(0xffffff, .02f), parent);
                _beamM = kit.FxInstance(true);
                _glowM = kit.FxInstance(true, kit.SoftDot);
                _beam = ModelBuilder.Simple("Beam", MeshKit.Cylinder(.12f, .2f, 4f, 10, new Vector3(0, 2, 0)), _beamM, _gem.transform.parent);
                _glow = ModelBuilder.Simple("Glow", MeshKit.Disc(16), _glowM, _gem.transform.parent);
                Release();
            }

            public void Take(LootDrop l)
            {
                InUse = true;
                _gem.enabled = _glow.enabled = true;
                _beam.enabled = l.Rarity >= 2;
            }

            public void Release()
            {
                InUse = false;
                _gem.enabled = _beam.enabled = _glow.enabled = false;
            }

            public void Sync(LootDrop l, float time)
            {
                var c = ToonKit.Hex(l.Rarity < 0 ? 0x5ef0ffu : RarityColors[Mathf.Clamp(l.Rarity, 0, 5)]);
                float bob = Mathf.Sin(time * 3 + l.X) * .08f;
                _gem.transform.position = new Vector3(l.X, l.Y + .35f + bob, l.Z);
                _gem.transform.rotation = Quaternion.Euler(0, time * 120, 0) * Quaternion.Euler(0, 0, 45);
                _gem.transform.localScale = l.Rarity < 0 ? new Vector3(.8f, 1.1f, .8f) : Vector3.one;
                _mpb.Clear();
                _mpb.SetColor(ToonKit.BaseColorId, c);
                _mpb.SetColor(ToonKit.EmissionId, c * .35f);
                _gem.SetPropertyBlock(_mpb);
                _beam.transform.position = new Vector3(l.X, 0, l.Z);
                ToonKit.SetTint(_beamM, new Color(c.r, c.g, c.b, .22f + .08f * Mathf.Sin(time * 4)));
                _glow.transform.position = new Vector3(l.X, .05f, l.Z);
                _glow.transform.localScale = Vector3.one * (.9f + .1f * Mathf.Sin(time * 5));
                ToonKit.SetTint(_glowM, new Color(c.r, c.g, c.b, .6f));
            }
        }

        // ------------------------------------------------------------------ caméra

        void UpdateCamera(float dt)
        {
            var p = _w.P;
            float tx = p.X, tz = p.Z, zt = 1;
            int near = 0;
            foreach (var e in _w.Enemies) if (!e.Dead && SimMath.Hypot(e.X - p.X, e.Z - p.Z) < 9) near++;
            if (near > 5) zt = 1.12f;
            var b = _w.Boss;
            if (b != null && !b.Dead) { tx = Mathf.Lerp(p.X, b.X, .28f); tz = Mathf.Lerp(p.Z, b.Z, .28f); zt = 1.25f; }
            if (_w.BossIntro && b != null) { tx = b.X; tz = b.Z; zt = .85f; }
            float hgt = 13.5f, back = 11.5f;
            if (p.Exec != null && p.Exec.Target != null)
            {
                var e = p.Exec.Target;
                tx = (p.X + e.X) / 2; tz = (p.Z + e.Z) / 2;
                zt = e.Spec.Boss ? .85f : .5f; hgt = 9; back = 12;
            }
            if (_cam.aspect < 1.25f) zt *= 1.3f;

            float k = 1 - Mathf.Exp(-6 * dt);
            _camX = Mathf.Lerp(_camX, tx, k);
            _camZ = Mathf.Lerp(_camZ, tz, k);
            _zoom = Mathf.Lerp(_zoom, zt, 1 - Mathf.Exp(-3 * dt));

            _shake *= Mathf.Exp(-9 * dt);
            _shDX *= Mathf.Exp(-12 * dt);
            _shDZ *= Mathf.Exp(-12 * dt);
            float sx = ((float)_rnd.NextDouble() - .5f) * _shake + _shDX;
            float sy = ((float)_rnd.NextDouble() - .5f) * _shake * .6f;
            float sz = ((float)_rnd.NextDouble() - .5f) * _shake + _shDZ;

            // Caméra côté -Z, regard vers +Z : « haut de l'écran » = +Z, comme le joystick.
            _cam.transform.position = new Vector3(_camX + sx, hgt * _zoom + sy, _camZ - back * _zoom + sz);
            _cam.transform.LookAt(new Vector3(_camX + sx * .5f, 1, _camZ + sz * .5f));
        }

        // ------------------------------------------------------------------ décor

        void BuildEnvironment()
        {
            float R(float lo, float hi) => lo + (float)_rnd.NextDouble() * (hi - lo);
            const float Tau = Mathf.PI * 2;
            var env = new GameObject("Environment").transform;
            env.SetParent(transform, false);

            var ground = ModelBuilder.Simple("Ground", MeshKit.Disc(64), _kit.Toon(0x262f47, 0), env);
            ground.transform.localScale = new Vector3(90, 1, 90);

            var mb = new ModelBuilder("Decor", _kit.Toon(), env);
            var d = mb.Bone("Static", null, Vector3.zero);
            for (int i = 0; i < 22; i++)
            {
                float a = R(0, Tau), r = R(0, 30), s = R(1.5f, 4.5f);
                mb.Part(d, MeshKit.Disc(18), i % 3 != 0 ? 0x2c3a4du : 0x1f2639u, new Vector3(Mathf.Cos(a) * r, .004f + i * .0003f, Mathf.Sin(a) * r), Quaternion.identity, new Vector3(s, 1, s), outline: false);
            }
            var trunk = MeshKit.Cylinder(.22f, .55f, 7, 7, new Vector3(0, 3.5f, 0));
            var branch = MeshKit.Cylinder(.05f, .15f, 2.8f, 5, new Vector3(0, 1.4f, 0));
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * Tau + R(-.05f, .05f), r = R(25, 44), s = R(.8f, 1.4f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                mb.Part(d, trunk, 0x2a2232, new Vector3(x, 0, z), ToonKit.ThreeEulerYXZ(R(-.08f, .08f), R(0, Tau), R(-.1f, .1f)), Vector3.one * s);
                for (int k = 0; k < 4; k++)
                    mb.Part(d, branch, 0x2a2232, new Vector3(x, (3 + k * .9f) * s, z), ToonKit.ThreeEulerYXZ(R(-.3f, .3f), R(0, Tau), R(.7f, 1.25f)), Vector3.one * s);
            }
            var rock = MeshKit.Sphere(1, 5, 4);
            for (int i = 0; i < 40; i++)
            {
                float a = R(0, Tau), r = i < 14 ? R(21.5f, 23) : R(23, 40), s = R(.4f, 1.5f);
                mb.Part(d, rock, 0x3a4258, new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), ToonKit.ThreeEulerYXZ(R(0, 3), R(0, 3), 0), new Vector3(s, s * R(.6f, 1), s));
            }
            var blade = MeshKit.Cone(.07f, .55f, 4);
            for (int i = 0; i < 420; i++)
            {
                float a = R(0, Tau), r = Mathf.Sqrt((float)_rnd.NextDouble()) * 34;
                mb.Part(d, blade, 0x2f4a5c, new Vector3(Mathf.Cos(a) * r, .2f, Mathf.Sin(a) * r), ToonKit.ThreeEulerYXZ(R(-.3f, .3f), 0, R(-.3f, .3f)), Vector3.one, outline: false);
            }
            var shroom = MeshKit.Sphere(.22f, 8, 6, Mathf.PI / 2);
            for (int i = 0; i < 70; i++)
            {
                float a = R(0, Tau), r = R(19, 32);
                mb.Part(d, shroom, 0x5ef0ff, new Vector3(Mathf.Cos(a) * r + R(-1, 1), 0, Mathf.Sin(a) * r + R(-1, 1)), Quaternion.identity, Vector3.one * R(.6f, 1.6f), unlit: true);
            }
            // Mur de ronces de la phase 2, juste derrière le bord de l'arène rétrécie.
            _thorns = mb.Bone("Thorns", null, Vector3.zero);
            var thorn = MeshKit.Cone(.35f, 1, 5, new Vector3(0, .5f, 0));
            for (int i = 0; i < 120; i++)
            {
                float a = i / 120f * Tau, r = 15.6f + R(0, 1.4f);
                mb.Part(_thorns, thorn, 0x4a1220, new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), ToonKit.ThreeEulerYXZ(R(-.4f, .4f), R(0, Tau), R(-.4f, .4f)), new Vector3(R(.6f, 1.2f), R(1.4f, 3.4f), R(.6f, 1.2f)));
            }
            mb.Finish();
            _thorns.gameObject.SetActive(false);

            _ringMat = _kit.FxInstance(true);
            _ring = ModelBuilder.Simple("ArenaRing", MeshKit.Ring(.985f, 160), _ringMat, env);
            _ring.transform.localPosition = new Vector3(0, .02f, 0);

            var mistMat = _kit.FxInstance(false, _kit.SoftDot);
            ToonKit.SetTint(mistMat, ToonKit.Hex(0x8ea8d6, .16f));
            for (int i = 0; i < 34; i++)
            {
                var m = ModelBuilder.Simple("Mist", MeshKit.Quad(), mistMat, env);
                m.transform.localScale = new Vector3(R(10, 18), R(3, 6), 1);
                _mists.Add((m.transform, R(0, Tau), R(17, 36), R(.01f, .03f) * (_rnd.NextDouble() < .5 ? 1 : -1), R(.4f, 1.4f)));
            }
        }

        /// <summary>Un personnage affiché et son état purement visuel.</summary>
        sealed class ActorView
        {
            public readonly Rig Rig;
            public float Flash, BodyX, Cape, Walk, LastX, LastZ;
            public ActorView(Rig rig) { Rig = rig; }
        }
    }
}
