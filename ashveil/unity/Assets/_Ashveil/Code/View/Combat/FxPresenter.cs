using System.Collections.Generic;
using Ashveil.Core;
using Ashveil.Logic.Sim;
using Ashveil.View.Combat.Procedural;
using UnityEngine;

namespace Ashveil.View.Combat
{
    /// <summary>
    /// Effets du combat, pilotés par les FxCue de la Logic : arcs de lame, ondes au sol, particules,
    /// ronces, fantômes du héros. Aucun effet n'écrit dans la simulation.
    /// Tout est en pools : rien n'est alloué pendant le combat, sauf la première fois qu'un pool grandit.
    /// </summary>
    public sealed class FxPresenter : MonoBehaviour
    {
        ToonKit _kit;
        CombatWorld _world;
        EventBus _bus;
        Camera _cam;
        Rig _hero;
        readonly System.Random _rnd = new System.Random(1234);

        QuadParticles _glow, _dust;
        readonly List<ArcView> _arcs = new List<ArcView>();
        readonly List<ShockView> _shocks = new List<ShockView>();
        readonly List<SpikeView> _spikes = new List<SpikeView>();
        readonly List<GhostView> _ghosts = new List<GhostView>();

        public void Init(ToonKit kit, Camera cam)
        {
            _kit = kit;
            _cam = cam;
            _glow = new QuadParticles("Glow", 1100, kit.Fx(true, kit.SoftDot, true, "glow"), transform);
            _dust = new QuadParticles("Dust", 400, kit.Fx(false, kit.SoftDot, true, "dust"), transform);
        }

        public void Bind(CombatWorld world, EventBus bus, Rig hero)
        {
            if (_bus != null) _bus.Unsubscribe<FxCue>(OnCue);
            _world = world;
            _bus = bus;
            _hero = hero;
            _bus.Subscribe<FxCue>(OnCue);
            foreach (var a in _arcs) a.Hide();
            foreach (var s in _shocks) s.Hide();
            foreach (var s in _spikes) s.Hide();
            foreach (var g in _ghosts) g.Hide();
            _glow.Clear();
            _dust.Clear();
        }

        void OnDestroy()
        {
            if (_bus != null) _bus.Unsubscribe<FxCue>(OnCue);
        }

        void OnCue(in FxCue c)
        {
            switch (c.Kind)
            {
                case CueKind.Arc: Get(_arcs, () => new ArcView(_kit, transform)).Play(c, _world.P.EveilActive); break;
                case CueKind.Shock: Get(_shocks, () => new ShockView(_kit, transform)).Play(c); break;
                case CueKind.Burst: Burst(c.Text, new Vector3(c.X, c.Y, c.Z), c.I, c.A); break;
                case CueKind.Spikes: Get(_spikes, () => new SpikeView(_kit, transform, _rnd)).Play(new Vector3(c.X, 0, c.Z)); break;
                case CueKind.Ghost: if (_hero != null) Get(_ghosts, () => new GhostView(_kit, transform, _hero)).Play(_hero); break;
            }
        }

        /// <summary>Gerbe de particules. Palettes et vitesses reprises du prototype (PRE et DPRE).</summary>
        public void Burst(string palette, Vector3 at, int n, float speed = 0)
        {
            var p = Palette.Get(palette);
            (p.Additive ? _glow : _dust).Emit(at, n, p, speed > 0 ? speed : p.Speed, _rnd);
        }

        static T Get<T>(List<T> pool, System.Func<T> make) where T : class, IPooledFx
        {
            foreach (var x in pool) if (!x.Live) return x;
            var n = make();
            pool.Add(n);
            return n;
        }

        void LateUpdate()
        {
            if (_world == null) return;
            float dt = Time.deltaTime;
            // Les effets suivent le ralenti du monde : sous gel d'impact, les étincelles s'arrêtent aussi.
            float simDt = _world.CutInT > 0 ? 0 : dt;
            var p = _world.P;
            var heroPos = new Vector3(p.X, p.Y, p.Z);
            foreach (var a in _arcs) if (a.Live) a.Update(simDt, heroPos, p.Face);
            foreach (var s in _shocks) if (s.Live) s.Update(simDt);
            foreach (var s in _spikes) if (s.Live) s.Update(simDt);
            foreach (var g in _ghosts) if (g.Live) g.Update(dt);

            // Lucioles et pétales d'ambiance.
            if (_rnd.NextDouble() < 0.25) Burst("ember", new Vector3(p.X + R(-14, 14), R(.2f, 3), p.Z + R(-6, 16)), 1, .6f);
            if (_world.RedMoon > .01f && _rnd.NextDouble() < .5f * _world.RedMoon)
                Burst("petal", new Vector3(p.X + R(-12, 12), R(6, 9), p.Z + R(-8, 10)), 1, .5f);

            _glow.Update(simDt, _cam);
            _dust.Update(simDt, _cam);
        }

        float R(float lo, float hi) => lo + (float)_rnd.NextDouble() * (hi - lo);

        // ------------------------------------------------------------------ palettes

        public struct Palette
        {
            public Color[] Colors;
            public float Size, Life, Speed, Gravity, Drag;
            public bool Additive;

            static Palette P(uint[] c, float size, float life, float sp, float g, float dr = 2, bool add = true)
            {
                var cols = new Color[c.Length];
                for (int i = 0; i < c.Length; i++) cols[i] = ToonKit.Hex(c[i]);
                return new Palette { Colors = cols, Size = size, Life = life, Speed = sp, Gravity = g, Drag = dr, Additive = add };
            }

            static readonly Dictionary<string, Palette> All = new Dictionary<string, Palette>
            {
                ["spark"] = P(new uint[] { 0xffffff, 0xffe0b0, 0xff4a63 }, .22f, .35f, 10, 14, 3),
                ["blood"] = P(new uint[] { 0xff2a4a, 0xb3122e, 0xff7a8a }, .2f, .55f, 6, 10),
                ["gold"] = P(new uint[] { 0xffd447, 0xffffff, 0xffa020 }, .3f, .7f, 9, 6),
                ["cyan"] = P(new uint[] { 0x5ef0ff, 0xffffff }, .28f, .6f, 8, 2),
                ["spore"] = P(new uint[] { 0xb36bff, 0x7b3fa0, 0xe0b0ff }, .45f, 1.1f, 4, -.5f, 2.5f),
                ["aura"] = P(new uint[] { 0xff2a4a, 0xffc94a, 0xff6a3a }, .24f, .7f, .6f, -4, 1),
                ["petal"] = P(new uint[] { 0xff2d55, 0xc0102b, 0xffb0c0 }, .22f, 2.6f, 2, 1.2f, 1.2f),
                ["ember"] = P(new uint[] { 0xff6a3a, 0xffc94a }, .15f, 1.2f, 2, -2, 1),
                ["dust"] = P(new uint[] { 0x8590a8, 0x5a6278, 0x3e4558 }, .55f, .7f, 3.5f, -.6f, 3, false),
                ["smoke"] = P(new uint[] { 0x0b0a14, 0x1d1830, 0x2a2440 }, .9f, .9f, 2, -1.2f, 2, false),
                ["mist"] = P(new uint[] { 0x9fb3d4, 0x7088b0 }, 1f, .9f, 2.4f, -.8f, 2.5f, false),
            };

            public static Palette Get(string key) => key != null && All.TryGetValue(key, out var p) ? p : All["spark"];
        }

        // ------------------------------------------------------------------ particules

        /// <summary>
        /// Particules en quads face caméra, calculées sur le CPU : gravité et freinage par particule,
        /// comme le prototype (le ParticleSystem de Unity n'a qu'une gravité par système). Un seul appel de rendu.
        /// </summary>
        sealed class QuadParticles
        {
            readonly int _n;
            readonly Vector3[] _p, _v;
            readonly Color[] _c;
            readonly float[] _life, _max, _size, _grav, _drag;
            readonly Vector3[] _verts;
            readonly Color[] _cols;
            readonly Mesh _mesh;
            int _next;

            public QuadParticles(string name, int n, Material mat, Transform parent)
            {
                _n = n;
                _p = new Vector3[n]; _v = new Vector3[n]; _c = new Color[n];
                _life = new float[n]; _max = new float[n]; _size = new float[n]; _grav = new float[n]; _drag = new float[n];
                _verts = new Vector3[n * 4];
                _cols = new Color[n * 4];
                var uvs = new Vector2[n * 4];
                var tris = new int[n * 6];
                for (int i = 0; i < n; i++)
                {
                    uvs[i * 4] = new Vector2(0, 0); uvs[i * 4 + 1] = new Vector2(1, 0);
                    uvs[i * 4 + 2] = new Vector2(1, 1); uvs[i * 4 + 3] = new Vector2(0, 1);
                    tris[i * 6] = i * 4; tris[i * 6 + 1] = i * 4 + 2; tris[i * 6 + 2] = i * 4 + 1;
                    tris[i * 6 + 3] = i * 4; tris[i * 6 + 4] = i * 4 + 3; tris[i * 6 + 5] = i * 4 + 2;
                }
                _mesh = new Mesh { name = name };
                _mesh.MarkDynamic();
                _mesh.vertices = _verts;
                _mesh.colors = _cols;
                _mesh.uv = uvs;
                _mesh.triangles = tris;
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
                var r = ModelBuilder.Simple(name, _mesh, mat, parent);
                r.sortingOrder = 1;
            }

            public void Clear()
            {
                for (int i = 0; i < _n; i++) _max[i] = 0;
            }

            public void Emit(Vector3 at, int count, Palette pal, float speed, System.Random rnd)
            {
                float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
                for (int k = 0; k < count; k++)
                {
                    int i = _next;
                    _next = (_next + 1) % _n;
                    var dir = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1));
                    float l = dir.magnitude;
                    if (l < 1e-3f) { dir = Vector3.up; l = 1; }
                    _v[i] = dir / l * speed * R(.35f, 1f);
                    _p[i] = at;
                    _c[i] = pal.Colors[rnd.Next(pal.Colors.Length)];
                    _size[i] = pal.Size * R(.6f, 1.3f);
                    _life[i] = 0;
                    _max[i] = pal.Life * R(.6f, 1.2f);
                    _grav[i] = pal.Gravity;
                    _drag[i] = pal.Drag;
                }
            }

            public void Update(float dt, Camera cam)
            {
                if (cam == null) return;
                Vector3 right = cam.transform.right, up = cam.transform.up;
                for (int i = 0; i < _n; i++)
                {
                    int v = i * 4;
                    if (_max[i] <= 0)
                    {
                        _verts[v] = _verts[v + 1] = _verts[v + 2] = _verts[v + 3] = Vector3.zero;
                        continue;
                    }
                    _life[i] += dt;
                    float k = _life[i] / _max[i];
                    if (k >= 1) { _max[i] = 0; _verts[v] = _verts[v + 1] = _verts[v + 2] = _verts[v + 3] = Vector3.zero; continue; }
                    float f = Mathf.Exp(-_drag[i] * dt);
                    _v[i].x *= f; _v[i].z *= f;
                    _v[i].y = _v[i].y * f - _grav[i] * dt;
                    _p[i] += _v[i] * dt;
                    if (_p[i].y < .03f) { _p[i].y = .03f; _v[i].y *= -.3f; }
                    float s = _size[i] * (1 - k * .5f) * .5f;
                    Vector3 rx = right * s, uy = up * s, c = _p[i];
                    _verts[v] = c - rx - uy; _verts[v + 1] = c + rx - uy; _verts[v + 2] = c + rx + uy; _verts[v + 3] = c - rx + uy;
                    var col = _c[i];
                    col.a = 1 - k * k;
                    _cols[v] = _cols[v + 1] = _cols[v + 2] = _cols[v + 3] = col;
                }
                _mesh.vertices = _verts;
                _mesh.colors = _cols;
            }
        }

        // ------------------------------------------------------------------ objets en pool

        interface IPooledFx { bool Live { get; } }

        /// <summary>Arc de lame : ruban qui suit la pointe de l'épée, du départ jusqu'à l'angle courant.</summary>
        sealed class ArcView : IPooledFx
        {
            const int Seg = 24;
            readonly Mesh _mesh;
            readonly MeshRenderer _r;
            readonly Material _mat;
            readonly Vector3[] _v = new Vector3[(Seg + 1) * 2];
            readonly Color[] _c = new Color[(Seg + 1) * 2];
            FxCue _cue;
            float _t, _fade;
            Vector3 _anchor;
            float _face;

            public bool Live { get; private set; }

            public ArcView(ToonKit kit, Transform parent)
            {
                _mesh = new Mesh { name = "Arc" };
                _mesh.MarkDynamic();
                var tris = new List<int>();
                for (int i = 0; i < Seg; i++)
                {
                    int a = i * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
                _mesh.vertices = _v;
                _mesh.colors = _c;
                _mesh.SetTriangles(tris, 0);
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
                _mat = kit.FxInstance(true);
                _r = ModelBuilder.Simple("Arc", _mesh, _mat, parent);
                _r.enabled = false;
            }

            public void Play(in FxCue c, bool eveil)
            {
                _cue = c;
                if (_cue.Color == 0) _cue.Color = eveil ? 0xffb020u : 0xff2a4au;
                if (_cue.D < .05f) _cue.D = .05f;
                if (_cue.Y == 0) _cue.Y = 1.15f;
                _t = 0;
                _fade = .16f;
                _anchor = new Vector3(c.X, 0, c.Z);
                _face = c.Face;
                Live = true;
                _r.enabled = true;
            }

            public void Hide() { Live = false; _r.enabled = false; }

            public void Update(float dt, Vector3 hero, float heroFace)
            {
                _t += dt;
                float p = Mathf.Min(1, _t / _cue.D);
                // Les arcs du joueur le suivent pendant la frappe ; ceux des monstres restent où ils sont nés.
                if (!_cue.Fixed && _t < _cue.D + .02f) { _anchor = hero; _face = heroFace; }
                var mode = (SwingMode)_cue.I;
                float from = _cue.A, to = _cue.B;
                float e = mode == SwingMode.Spin ? p : 1 - Mathf.Pow(1 - p, 2.2f);
                float cur = from + (to - from) * e;
                // Fenêtre visible : tout le balayage, sauf pour un tournoiement (dernier tour et demi seulement).
                float start = mode == SwingMode.Spin ? cur - Mathf.Sign(to - from) * Mathf.Min(Mathf.Abs(cur - from), 2.6f) : from;
                float rg = _cue.C, inner = rg * .35f;
                var center = _anchor + Vector3.up * _cue.Y;
                Vector3 fwd = new Vector3(Mathf.Sin(_face), 0, Mathf.Cos(_face));
                for (int i = 0; i <= Seg; i++)
                {
                    float k = i / (float)Seg;
                    float a = Mathf.Lerp(start, cur, k);
                    Vector3 dir = mode == SwingMode.Vertical
                        ? fwd * Mathf.Cos(a) + Vector3.up * -Mathf.Sin(a)
                        : new Vector3(Mathf.Sin(_face + a), 0, Mathf.Cos(_face + a));
                    _v[i * 2] = center + dir * inner;
                    _v[i * 2 + 1] = center + dir * rg;
                    float alpha = k * k;
                    _c[i * 2] = new Color(1, 1, 1, alpha * .15f);
                    _c[i * 2 + 1] = new Color(1, 1, 1, alpha);
                }
                _mesh.vertices = _v;
                _mesh.colors = _c;
                float op = 1;
                if (p >= 1)
                {
                    _fade -= dt;
                    op = Mathf.Max(0, _fade / .16f);
                    if (_fade <= 0) Hide();
                }
                ToonKit.SetTint(_mat, ToonKit.Hex(_cue.Color, op));
            }
        }

        /// <summary>Onde au sol qui s'élargit en s'effaçant.</summary>
        sealed class ShockView : IPooledFx
        {
            readonly MeshRenderer _r;
            readonly Material _mat;
            float _t, _dur, _radius;
            Color _col;
            public bool Live { get; private set; }

            public ShockView(ToonKit kit, Transform parent)
            {
                _mat = kit.FxInstance(true);
                _r = ModelBuilder.Simple("Shock", MeshKit.Ring(.86f), _mat, parent);
                _r.enabled = false;
            }

            public void Play(in FxCue c)
            {
                _t = 0;
                _dur = c.D > 0 ? c.D : .4f;
                _radius = c.A;
                _col = ToonKit.Hex(c.Color == 0 ? 0xffffffu : c.Color);
                _r.transform.position = new Vector3(c.X, .08f, c.Z);
                Live = true;
                _r.enabled = true;
                Update(0);
            }

            public void Hide() { Live = false; _r.enabled = false; }

            public void Update(float dt)
            {
                _t += dt;
                float k = Mathf.Min(1, _t / _dur);
                float s = .3f + _radius * k;
                _r.transform.localScale = new Vector3(s, 1, s);
                _col.a = 1 - k;
                ToonKit.SetTint(_mat, _col);
                if (k >= 1) Hide();
            }
        }

        /// <summary>Six ronces qui jaillissent puis rentrent sous terre.</summary>
        sealed class SpikeView : IPooledFx
        {
            readonly Transform _root;
            float _t;
            public bool Live { get; private set; }

            public SpikeView(ToonKit kit, Transform parent, System.Random rnd)
            {
                float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
                var mb = new ModelBuilder("Spikes", kit.Toon(), parent);
                var b = mb.Bone("Body", null, Vector3.zero);
                var cone = MeshKit.Cone(.18f, 1.4f, 5, new Vector3(0, .7f, 0));
                for (int i = 0; i < 6; i++)
                    mb.Part(b, cone, 0x5a1622, new Vector3(R(-.9f, .9f), 0, R(-.9f, .9f)), new Vector3(R(-.3f, .3f), 0, R(-.3f, .3f)), new Vector3(1, R(.7f, 1.4f), 1));
                _root = mb.Finish();
                _root.gameObject.SetActive(false);
            }

            public void Play(Vector3 at)
            {
                _t = 0;
                _root.position = at;
                _root.localScale = new Vector3(1, .01f, 1);
                _root.gameObject.SetActive(true);
                Live = true;
            }

            public void Hide() { Live = false; _root.gameObject.SetActive(false); }

            public void Update(float dt)
            {
                _t += dt;
                float k = _t / .7f;
                float y = k < .12f ? k / .12f : 1 - (k - .12f) / .88f * .9f;
                _root.localScale = new Vector3(1, Mathf.Max(.01f, y), 1);
                if (k >= 1) Hide();
            }
        }

        /// <summary>Image rémanente du héros (esquive, ruée, téléportation), additive et rouge.</summary>
        sealed class GhostView : IPooledFx
        {
            readonly Transform _root;
            readonly List<(Transform t, Transform src)> _parts = new List<(Transform, Transform)>();
            readonly Material _mat;
            float _t;
            public bool Live { get; private set; }

            public GhostView(ToonKit kit, Transform parent, Rig hero)
            {
                _mat = kit.FxInstance(true);
                _root = new GameObject("Ghost").transform;
                _root.SetParent(parent, false);
                foreach (var r in hero.Renderers)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null) continue;
                    var g = ModelBuilder.Simple("g", mf.sharedMesh, _mat, _root);
                    _parts.Add((g.transform, r.transform));
                }
                _root.gameObject.SetActive(false);
            }

            public void Play(Rig hero)
            {
                foreach (var (t, src) in _parts)
                {
                    t.SetPositionAndRotation(src.position, src.rotation);
                    t.localScale = src.lossyScale;
                }
                _t = .32f;
                _root.gameObject.SetActive(true);
                Live = true;
                Update(0);
            }

            public void Hide() { Live = false; _root.gameObject.SetActive(false); }

            public void Update(float dt)
            {
                _t -= dt;
                ToonKit.SetTint(_mat, ToonKit.Hex(0xff2a4a, Mathf.Max(0, _t / .32f * .45f)));
                if (_t <= 0) Hide();
            }
        }
    }
}
