using System.Collections.Generic;
using Ashveil.Core;
using Ashveil.Logic;
using Ashveil.Logic.Sim;
using Ashveil.View.Combat.Procedural;
using UnityEngine;

namespace Ashveil.View.Combat
{
    /// <summary>
    /// HUD de la vertical slice en IMGUI : rien à monter dans l'éditeur, tout se lit dans ce fichier.
    /// Choix assumé pour un bac à sable ; le HUD de production passe en UI Toolkit (moins d'allocations,
    /// mise en page par feuilles de style).
    /// Toutes les tailles sont en « u » = 1 % de la hauteur d'écran : même rendu de 720p à 1440p.
    /// </summary>
    public sealed class CombatHud : MonoBehaviour
    {
        static readonly Color Red = ToonKit.Hex(0xff3352), Gold = ToonKit.Hex(0xffc94a), Cyan = ToonKit.Hex(0x5ef0ff);
        static readonly Color Ink = new Color(.03f, .03f, .06f, 1);
        static readonly uint[] RarityColors = { 0xd8d8d8, 0x62a8ff, 0xffd447, 0x44e07c, 0xff8c2e, 0xff2d55 };
        static readonly uint[] RankColors = { 0x9aa3b8, 0x62a8ff, 0x44e07c, 0xffd447, 0xff8c2e, 0xff2d55 };

        CombatSandbox _sandbox;
        CombatWorld _w;
        EventBus _bus;
        Texture2D _white, _circle, _ring;
        GUIStyle _text;
        float _u;

        // Effets d'écran pilotés par les FxCue.
        sealed class Ono { public string Text; public float T, X, Y, Tilt; }
        sealed class Floater { public Vector3 World; public string Text; public Color Color; public float T, Size; }
        sealed class Toast { public string Text; public Color Color; public float T; }
        readonly List<Ono> _onos = new List<Ono>();
        readonly List<Floater> _floaters = new List<Floater>();
        readonly List<Toast> _toasts = new List<Toast>();
        string _bannerTitle, _bannerSub;
        float _bannerT, _bannerDur;
        float _letterbox, _letterboxTarget;
        float _impactT, _speedT, _speedDur, _speedA, _cutInT, _rankPopT;
        float _hpLag = 1, _bossLag = 1;
        bool _ended, _victory;
        float _fps = 60;
        readonly System.Random _rnd = new System.Random(3);

        public void Bind(CombatSandbox sandbox, CombatWorld world, EventBus bus)
        {
            Unbind();
            _sandbox = sandbox;
            _w = world;
            _bus = bus;
            _bus.Subscribe<FxCue>(OnCue);
            _bus.Subscribe<HitConfirmed>(OnHit);
            _bus.Subscribe<LootPicked>(OnLoot);
            _bus.Subscribe<StyleRankUp>(OnRank);
            _bus.Subscribe<CombatEnded>(OnEnded);
            _onos.Clear(); _floaters.Clear(); _toasts.Clear();
            _bannerT = _letterbox = _letterboxTarget = _impactT = _speedT = _cutInT = 0;
            _hpLag = _bossLag = 1;
            _ended = false;
        }

        public void SetSandbox(CombatSandbox sandbox) => _sandbox = sandbox;

        void Unbind()
        {
            if (_bus == null) return;
            _bus.Unsubscribe<FxCue>(OnCue);
            _bus.Unsubscribe<HitConfirmed>(OnHit);
            _bus.Unsubscribe<LootPicked>(OnLoot);
            _bus.Unsubscribe<StyleRankUp>(OnRank);
            _bus.Unsubscribe<CombatEnded>(OnEnded);
            _bus = null;
        }

        void OnDestroy() => Unbind();

        // ------------------------------------------------------------------ événements

        void OnCue(in FxCue c)
        {
            switch (c.Kind)
            {
                case CueKind.Ono:
                    _onos.Add(new Ono { Text = c.Text, T = 0, X = .5f + ((float)_rnd.NextDouble() - .5f) * .18f, Y = .3f + _onos.Count * .07f, Tilt = ((float)_rnd.NextDouble() - .5f) * 14 });
                    break;
                case CueKind.Banner: _bannerTitle = c.Text; _bannerSub = c.Sub; _bannerDur = c.D > 0 ? c.D : 2.2f; _bannerT = _bannerDur; break;
                case CueKind.Floater:
                    _floaters.Add(new Floater { World = new Vector3(c.X, c.Y, c.Z), Text = c.Text, Color = ToonKit.Hex(c.Color == 0 ? 0xffffffu : c.Color), T = 0, Size = c.I == 0 ? 3.4f : 2.6f });
                    break;
                case CueKind.Letterbox: _letterboxTarget = c.I != 0 ? 1 : 0; break;
                case CueKind.Impact: _impactT = 3 / 60f; break;
                case CueKind.Speed: _speedDur = Mathf.Max(.05f, c.D); _speedT = _speedDur; _speedA = c.A; break;
                case CueKind.CutIn: _cutInT = c.D > 0 ? c.D : 1.25f; break;
            }
        }

        void OnHit(in HitConfirmed e)
        {
            string text = e.Damage.ToString();
            Color col = Color.white;
            float size = 3f;
            if (e.Blocked) { text += "  GARDE"; col = new Color(.7f, .75f, .85f); size = 2.6f; }
            else if (e.Excellent) { text = "EXCELLENT " + text; col = Cyan; size = 4f; }
            else if (e.Critical) { text += "!"; col = Gold; size = 4.4f; }
            _floaters.Add(new Floater { World = new Vector3(e.X, e.Y + .8f, e.Z), Text = text, Color = col, T = 0, Size = size });
            if (_floaters.Count > 40) _floaters.RemoveAt(0);
        }

        void OnLoot(in LootPicked l)
        {
            var c = ToonKit.Hex(l.Rarity < 0 ? 0x5ef0ffu : RarityColors[Mathf.Clamp(l.Rarity, 0, 5)]);
            string label = l.Rarity < 0 ? "+ " + l.Name : $"+ {l.Name}  ({SliceContent.RarityNames[Mathf.Clamp(l.Rarity, 0, 5)]})";
            if (!string.IsNullOrEmpty(l.Extra)) label += "  · " + l.Extra;
            _toasts.Add(new Toast { Text = label, Color = c, T = 0 });
            if (_toasts.Count > 5) _toasts.RemoveAt(0);
        }

        void OnRank(in StyleRankUp r) => _rankPopT = .35f;

        void OnEnded(in CombatEnded e) { _ended = true; _victory = e.Victory; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0) _fps = Mathf.Lerp(_fps, 1 / dt, .05f);
            if (_sandbox != null && _sandbox.Paused) return;
            for (int i = _onos.Count - 1; i >= 0; i--) { _onos[i].T += dt; if (_onos[i].T > .9f) _onos.RemoveAt(i); }
            for (int i = _floaters.Count - 1; i >= 0; i--) { _floaters[i].T += dt; if (_floaters[i].T > .9f) _floaters.RemoveAt(i); }
            for (int i = _toasts.Count - 1; i >= 0; i--) { _toasts[i].T += dt; if (_toasts[i].T > 3.2f) _toasts.RemoveAt(i); }
            _bannerT = Mathf.Max(0, _bannerT - dt);
            _letterbox = Mathf.MoveTowards(_letterbox, _letterboxTarget, dt * 3);
            _impactT = Mathf.Max(0, _impactT - dt);
            _speedT = Mathf.Max(0, _speedT - dt);
            _rankPopT = Mathf.Max(0, _rankPopT - dt);
            _cutInT = _w != null ? _w.CutInT : 0;
            if (_w != null)
            {
                _hpLag = Mathf.MoveTowards(_hpLag, _w.P.HpRatio, dt * (_hpLag > _w.P.HpRatio ? .5f : 3));
                if (_w.Boss != null) _bossLag = Mathf.MoveTowards(_bossLag, Mathf.Max(0, _w.Boss.Hp) / (float)_w.Boss.MaxHp, dt * .35f);
            }
        }

        // ------------------------------------------------------------------ dessin

        void OnGUI()
        {
            EnsureAssets();
            _u = Screen.height / 100f;
            var cam = _sandbox != null ? _sandbox.Camera : null;

            if (_w == null || _sandbox == null || !_sandbox.Started) { DrawTitle(); return; }

            DrawScreenTints();
            if (cam != null) { DrawEnemyBars(cam); DrawFloaters(cam); DrawExecutePrompt(cam); }
            DrawSpeedLines();
            DrawPlayerPanel();
            DrawTop();
            DrawStyle();
            DrawToasts();
            DrawOnos();
            DrawBanner();
            DrawLetterbox();
            if (_sandbox.Input.ShowTouchControls && !_ended) DrawTouchControls();
            else if (!_ended) DrawKeyHints();
            DrawCutIn();
            DrawImpact();
            if (_ended) DrawEnd();
            if (_sandbox.Paused) DrawPause();
            Label(new Rect(Screen.width - 12 * _u, .5f * _u, 11.5f * _u, 2 * _u), $"{_fps:F0} i/s", 1.5f, new Color(1, 1, 1, .45f), TextAnchor.UpperRight);
        }

        void EnsureAssets()
        {
            if (_white != null) return;
            _white = Texture2D.whiteTexture;
            _circle = Disc(128, 0);
            _ring = Disc(128, .82f);
            _text = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false, clipping = TextClipping.Overflow };
        }

        static Texture2D Disc(int size, float inner)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "disc" };
            var px = new Color32[size * size];
            float h = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h)) / h;
                    float a = Mathf.Clamp01((1 - r) * h * .9f);
                    if (inner > 0) a *= Mathf.Clamp01((r - inner) * h * .9f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        void Tex(Rect r, Texture t, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        /// <summary>Texte avec contour épais à l'encre, façon manga.</summary>
        void Label(Rect r, string s, float sizeU, Color c, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false, float outline = 0, bool italic = false)
        {
            _text.fontSize = Mathf.Max(8, Mathf.RoundToInt(sizeU * _u));
            _text.alignment = anchor;
            _text.fontStyle = bold && italic ? FontStyle.BoldAndItalic : bold ? FontStyle.Bold : italic ? FontStyle.Italic : FontStyle.Normal;
            if (outline > 0)
            {
                _text.normal.textColor = new Color(Ink.r, Ink.g, Ink.b, c.a);
                float o = outline * _u;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4;
                    GUI.Label(new Rect(r.x + Mathf.Cos(a) * o, r.y + Mathf.Sin(a) * o, r.width, r.height), s, _text);
                }
            }
            _text.normal.textColor = c;
            GUI.Label(r, s, _text);
        }

        void Bar(Rect r, float value, Color fill, float lag = -1, Color? back = null)
        {
            Fill(new Rect(r.x - .25f * _u, r.y - .25f * _u, r.width + .5f * _u, r.height + .5f * _u), Ink);
            Fill(r, back ?? new Color(.12f, .12f, .18f, .9f));
            if (lag > value) Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(lag), r.height), new Color(1, 1, 1, .85f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value), r.height), fill);
        }

        bool Button(Rect r, string label, Color accent)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Fill(r, new Color(accent.r * .25f, accent.g * .2f, accent.b * .25f, .92f));
            Fill(new Rect(r.x, r.yMax - .5f * _u, r.width, .5f * _u), accent);
            if (hover) Fill(r, new Color(1, 1, 1, .08f));
            Label(r, label, 3, Color.white, TextAnchor.MiddleCenter, true);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // ------------------------------------------------------------------ éléments

        void DrawPlayerPanel()
        {
            var p = _w.P;
            float x = 2.5f * _u, y = 2.5f * _u, w = 34 * _u;
            Label(new Rect(x, y - .5f * _u, w, 3 * _u), "LAME ÉCARLATE  ·  niv. 10", 1.9f, new Color(1, 1, 1, .8f), TextAnchor.UpperLeft, true, .12f);
            Bar(new Rect(x, y + 3 * _u, w, 2.4f * _u), p.HpRatio, p.HpRatio < .3f ? ToonKit.Hex(0xff2d55) : Red, _hpLag);
            Label(new Rect(x, y + 3 * _u, w - _u, 2.4f * _u), $"{Mathf.Max(0, p.Hp)} / {p.MaxHp}", 1.7f, Color.white, TextAnchor.MiddleRight, true, .1f);

            float ev = p.EveilActive ? p.EveilT / 15f : p.Eveil / 100f;   // Éveil : 15 s
            bool ready = !p.EveilActive && p.Eveil >= 100;
            var evCol = p.EveilActive ? Gold : ready ? Color.Lerp(Gold, Color.white, .5f + .5f * Mathf.Sin(Time.unscaledTime * 8)) : ToonKit.Hex(0xc9a23a);
            Bar(new Rect(x, y + 6.4f * _u, w * .75f, 1.3f * _u), ev, evCol);
            string evText = p.EveilActive ? "ÉVEIL" : ready ? (_sandbox.Input.ShowTouchControls ? "ÉVEIL PRÊT" : "ÉVEIL PRÊT  [Espace]") : "Éveil";
            Label(new Rect(x + w * .75f + _u, y + 5.8f * _u, 20 * _u, 2.4f * _u), evText, 1.6f, ready || p.EveilActive ? Gold : new Color(1, 1, 1, .6f), TextAnchor.MiddleLeft, true, .1f);

            // Charges d'esquive.
            for (int i = 0; i < 2; i++)
            {
                var c = i < p.DodgeCharges ? Cyan : new Color(1, 1, 1, .18f);
                Tex(new Rect(x + i * 2.6f * _u, y + 8.6f * _u, 2 * _u, 2 * _u), _circle, c);
            }
            if (p.SlowT > 0) Label(new Rect(x + 6 * _u, y + 8.3f * _u, 20 * _u, 2.6f * _u), "Ralenti (spores)", 1.6f, ToonKit.Hex(0xb36bff), TextAnchor.MiddleLeft, true, .1f);
        }

        void DrawTop()
        {
            float cx = Screen.width / 2f;
            var b = _w.Boss;
            if (b != null && !b.Dead && !_w.BossIntro)
            {
                float w = 52 * _u, x = cx - w / 2, y = 2.2f * _u;
                Label(new Rect(x, y - .4f * _u, w, 3.4f * _u), b.Spec.Name.ToUpperInvariant(), 2.6f, Color.white, TextAnchor.UpperLeft, true, .15f);
                Label(new Rect(x, y - .2f * _u, w, 3.4f * _u), b.Phase >= 2 ? "Phase 2 · Lune de sang" : "Reine sylvestre", 1.7f, b.Phase >= 2 ? Red : new Color(1, 1, 1, .7f), TextAnchor.UpperRight, true, .1f);
                Bar(new Rect(x, y + 3.4f * _u, w, 2.2f * _u), Mathf.Max(0, b.Hp) / (float)b.MaxHp, ToonKit.Hex(0xc0172f), _bossLag);
                Bar(new Rect(x, y + 6.1f * _u, w, 1f * _u), b.Post / b.PostMax, b.State == EnemyState.Stun ? Color.white : Gold);
                if (b.Flo != null && !b.Flo.Done)
                {
                    float fy = y + 8f * _u;
                    Label(new Rect(x, fy, w, 3 * _u), "Floraison sanglante · brise sa posture !", 2f, ToonKit.Hex(0xff6a8a), TextAnchor.MiddleCenter, true, .12f);
                    Bar(new Rect(x + w * .15f, fy + 3.2f * _u, w * .7f, 1f * _u), b.Flo.Progress, ToonKit.Hex(0xff2d55));
                }
                return;
            }
            var label = _w.WaveLabel;
            if (!string.IsNullOrEmpty(label))
                Label(new Rect(cx - 30 * _u, 2 * _u, 60 * _u, 3.5f * _u), label, 2.3f, new Color(1, 1, 1, .85f), TextAnchor.MiddleCenter, true, .12f);
        }

        void DrawStyle()
        {
            var p = _w.P;
            float x = Screen.width - 24 * _u, y = 6 * _u;
            int rk = Mathf.Clamp(p.Rank, 0, SliceContent.RankLetters.Length - 1);
            var col = ToonKit.Hex(RankColors[rk]);
            float pop = 1 + _rankPopT * 1.4f;
            if (p.Style > 1)
            {
                var r = new Rect(x, y, 10 * _u * pop, 10 * _u * pop);
                Label(r, SliceContent.RankLetters[rk], 8.5f * pop, col, TextAnchor.MiddleCenter, true, .35f, true);
                Label(new Rect(x + 10 * _u, y + 2 * _u, 13 * _u, 3 * _u), SliceContent.RankNames[rk].ToUpperInvariant(), 1.8f, col, TextAnchor.MiddleLeft, true, .12f, true);
                Bar(new Rect(x + 10 * _u, y + 5.5f * _u, 11 * _u, .9f * _u), _w.RankProgress(), col);
            }
            if (p.Hits >= 2 && p.HitT < 2)
            {
                float a = Mathf.Clamp01(2 - p.HitT);
                Label(new Rect(x - 4 * _u, y + 11 * _u, 26 * _u, 6 * _u), p.Hits.ToString(), 6f, new Color(1, 1, 1, a), TextAnchor.MiddleRight, true, .3f, true);
                Label(new Rect(x - 4 * _u, y + 16.5f * _u, 26 * _u, 3 * _u), "COUPS", 2f, new Color(Gold.r, Gold.g, Gold.b, a), TextAnchor.MiddleRight, true, .12f, true);
            }
        }

        void DrawEnemyBars(Camera cam)
        {
            foreach (var e in _w.Enemies)
            {
                if (!e.Targetable || e.Spec.Boss) continue;
                bool damaged = e.Hp < e.MaxHp || e.Post > 0;
                bool locked = _w.P.Lock == e;
                if (!damaged && !locked && !e.Spec.Elite) continue;
                var sp = cam.WorldToScreenPoint(new Vector3(e.X, e.Spec.Height + .55f + e.Y, e.Z));
                if (sp.z <= 0) continue;
                var gui = new Vector2(sp.x, Screen.height - sp.y);
                float w = (e.Spec.Elite ? 11 : 7) * _u;
                if (e.Spec.Elite) Label(new Rect(gui.x - 15 * _u, gui.y - 4.4f * _u, 30 * _u, 2.6f * _u), e.Spec.Name, 1.7f, Gold, TextAnchor.MiddleCenter, true, .1f);
                Bar(new Rect(gui.x - w / 2, gui.y - 1.4f * _u, w, .9f * _u), Mathf.Max(0, e.Hp) / (float)e.MaxHp, Red);
                Bar(new Rect(gui.x - w / 2, gui.y - .1f * _u, w, .45f * _u), e.Post / e.PostMax, e.State == EnemyState.Stun ? Color.white : Gold);
                if (e.State == EnemyState.Stun) Label(new Rect(gui.x - 10 * _u, gui.y - 4 * _u, 20 * _u, 2.6f * _u), "BRISÉ", 1.9f, Gold, TextAnchor.MiddleCenter, true, .12f, true);
                if (locked) Tex(new Rect(gui.x - 2 * _u, gui.y - 7.5f * _u, 4 * _u, 4 * _u), _ring, Cyan);
            }
        }

        void DrawExecutePrompt(Camera cam)
        {
            var t = _w.ExecTarget();
            if (t == null || _w.P.Exec != null) return;
            var sp = cam.WorldToScreenPoint(new Vector3(t.X, t.Spec.Height + 1.6f, t.Z));
            if (sp.z <= 0) return;
            float pulse = 1 + .08f * Mathf.Sin(Time.unscaledTime * 10);
            bool final = _w.IsFinalExecution(t);
            string s = final ? "COUP DE GRÂCE" : "EXÉCUTION";
            if (!_sandbox.Input.ShowTouchControls) s += "  [E]";
            Label(new Rect(sp.x - 20 * _u, Screen.height - sp.y - 2 * _u, 40 * _u, 4 * _u), s, 2.6f * pulse, Gold, TextAnchor.MiddleCenter, true, .18f, true);
        }

        void DrawFloaters(Camera cam)
        {
            foreach (var f in _floaters)
            {
                var sp = cam.WorldToScreenPoint(f.World);
                if (sp.z <= 0) continue;
                float k = f.T / .9f;
                float rise = (1 - (1 - k) * (1 - k)) * 6 * _u;
                float pop = f.T < .08f ? 1.4f - f.T / .08f * .4f : 1;
                var c = f.Color;
                c.a = k < .7f ? 1 : 1 - (k - .7f) / .3f;
                Label(new Rect(sp.x - 15 * _u, Screen.height - sp.y - rise - 2 * _u, 30 * _u, 4 * _u), f.Text, f.Size * pop, c, TextAnchor.MiddleCenter, true, .16f, true);
            }
        }

        void DrawOnos()
        {
            foreach (var o in _onos)
            {
                float k = o.T / .9f;
                float pop = o.T < .1f ? 1.6f - o.T / .1f * .6f : 1 + k * .08f;
                float a = k < .65f ? 1 : 1 - (k - .65f) / .35f;
                var r = new Rect(o.X * Screen.width - 40 * _u, o.Y * Screen.height - 6 * _u, 80 * _u, 12 * _u);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(o.Tilt, r.center);
                Label(new Rect(r.x + .7f * _u, r.y + .7f * _u, r.width, r.height), o.Text, 8 * pop, new Color(Red.r, Red.g, Red.b, a), TextAnchor.MiddleCenter, true, 0, true);
                Label(r, o.Text, 8 * pop, new Color(1, 1, 1, a), TextAnchor.MiddleCenter, true, .45f, true);
                GUI.matrix = m;
            }
        }

        void DrawBanner()
        {
            if (_bannerT <= 0 || string.IsNullOrEmpty(_bannerTitle)) return;
            float age = _bannerDur - _bannerT;
            float a = Mathf.Min(1, age / .2f) * Mathf.Min(1, _bannerT / .35f);
            float y = Screen.height * .34f;
            Fill(new Rect(0, y - 5 * _u, Screen.width, 13 * _u), new Color(0, 0, 0, .55f * a));
            Fill(new Rect(0, y - 5 * _u, Screen.width, .4f * _u), new Color(Red.r, Red.g, Red.b, a));
            Fill(new Rect(0, y + 7.6f * _u, Screen.width, .4f * _u), new Color(Red.r, Red.g, Red.b, a));
            float slide = (1 - Mathf.Min(1, age / .2f)) * 20 * _u;
            Label(new Rect(slide, y - 4 * _u, Screen.width, 8 * _u), _bannerTitle, 6.5f, new Color(1, 1, 1, a), TextAnchor.MiddleCenter, true, .3f, true);
            if (!string.IsNullOrEmpty(_bannerSub))
                Label(new Rect(-slide, y + 3.6f * _u, Screen.width, 4 * _u), _bannerSub, 2.3f, new Color(1, .85f, .88f, a), TextAnchor.MiddleCenter, true, .12f);
        }

        void DrawToasts()
        {
            float y = 16 * _u;
            foreach (var t in _toasts)
            {
                float a = t.T < .15f ? t.T / .15f : t.T > 2.7f ? 1 - (t.T - 2.7f) / .5f : 1;
                var c = t.Color; c.a = a;
                Fill(new Rect(2.5f * _u, y, 40 * _u, 3.2f * _u), new Color(0, 0, 0, .45f * a));
                Fill(new Rect(2.5f * _u, y, .5f * _u, 3.2f * _u), c);
                Label(new Rect(4 * _u, y, 40 * _u, 3.2f * _u), t.Text, 1.8f, c, TextAnchor.MiddleLeft, true, .1f);
                y += 3.8f * _u;
            }
        }

        void DrawScreenTints()
        {
            if (_w.EnemySlowT > 0) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.35f, .9f, 1, .1f * Mathf.Clamp01(_w.EnemySlowT * 3)));
            if (_w.RedMoon > .01f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.6f, 0, .1f, .07f * _w.RedMoon));
            if (_w.P.EveilActive) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(1, .3f, .1f, .04f + .02f * Mathf.Sin(Time.unscaledTime * 6)));
            if (_w.P.HpRatio < .3f && !_w.P.Dead)
            {
                float a = .12f + .08f * Mathf.Sin(Time.unscaledTime * 5);
                Fill(new Rect(0, 0, Screen.width, 3 * _u), new Color(1, 0, .2f, a));
                Fill(new Rect(0, Screen.height - 3 * _u, Screen.width, 3 * _u), new Color(1, 0, .2f, a));
            }
        }

        void DrawSpeedLines()
        {
            if (_speedT <= 0) return;
            float a = _speedT / _speedDur * Mathf.Clamp01(_speedA);
            var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
            float reach = Mathf.Max(Screen.width, Screen.height) * .75f;
            var m = GUI.matrix;
            for (int i = 0; i < 28; i++)
            {
                float ang = i / 28f * 360f + (float)_rnd.NextDouble() * 9;
                float len = reach * (.35f + (float)_rnd.NextDouble() * .25f);
                float thick = (.25f + (float)_rnd.NextDouble() * .5f) * _u;
                GUI.matrix = m;
                GUIUtility.RotateAroundPivot(ang, c);
                Fill(new Rect(c.x + reach - len, c.y - thick / 2, len, thick), new Color(1, 1, 1, .5f * a));
            }
            GUI.matrix = m;
        }

        void DrawLetterbox()
        {
            if (_letterbox <= 0) return;
            float h = 9 * _u * _letterbox;
            Fill(new Rect(0, 0, Screen.width, h), Color.black);
            Fill(new Rect(0, Screen.height - h, Screen.width, h), Color.black);
        }

        void DrawImpact()
        {
            if (_impactT <= 0) return;
            // Image d'impact : un éclair blanc puis une image sombre, à défaut d'inverser les couleurs en IMGUI.
            bool first = _impactT > 2 / 60f;
            Fill(new Rect(0, 0, Screen.width, Screen.height), first ? new Color(1, 1, 1, .7f) : new Color(0, 0, 0, .55f));
        }

        void DrawCutIn()
        {
            if (_cutInT <= 0) return;
            float k = 1 - _cutInT / 1.25f;
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .6f));
            float slide = k < .15f ? (1 - k / .15f) : k > .85f ? -(k - .85f) / .15f : 0;
            var m = GUI.matrix;
            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            GUIUtility.RotateAroundPivot(-10, center);
            float bandH = 26 * _u, x = slide * Screen.width * 1.2f;
            Fill(new Rect(x - Screen.width * .2f, center.y - bandH / 2, Screen.width * 1.4f, bandH), new Color(.55f, .02f, .1f, .95f));
            Fill(new Rect(x - Screen.width * .2f, center.y - bandH / 2 - _u, Screen.width * 1.4f, _u), Gold);
            Fill(new Rect(x - Screen.width * .2f, center.y + bandH / 2, Screen.width * 1.4f, _u), Gold);
            Label(new Rect(x, center.y - 10 * _u, Screen.width, 14 * _u), "ÉVEIL", 13, Color.white, TextAnchor.MiddleCenter, true, .5f, true);
            Label(new Rect(-x, center.y + 4 * _u, Screen.width, 4 * _u), "Lame Écarlate · les cendres s'embrasent", 2.4f, Gold, TextAnchor.MiddleCenter, true, .12f, true);
            GUI.matrix = m;
        }

        void DrawTouchControls()
        {
            var input = _sandbox.Input;
            if (input.JoyActive)
            {
                float r = TouchLayout.JoystickRadius;
                Tex(new Rect(input.JoyOrigin.x - r, input.JoyOrigin.y - r, r * 2, r * 2), _ring, new Color(1, 1, 1, .35f));
                Tex(new Rect(input.JoyKnob.x - r * .45f, input.JoyKnob.y - r * .45f, r * .9f, r * .9f), _circle, new Color(1, 1, 1, .45f));
            }
            else Label(new Rect(4 * _u, Screen.height - 14 * _u, 30 * _u, 4 * _u), "Déplacer", 2, new Color(1, 1, 1, .3f), TextAnchor.MiddleLeft, true);

            var p = _w.P;
            var names = _sandbox.SkillNames;
            for (int b = 0; b < TouchLayout.ButtonCount; b++)
            {
                var pb = (PadButton)b;
                if (pb == PadButton.Execute && _w.ExecTarget() == null) continue;
                var (c, r) = TouchLayout.Button(pb);
                var rect = new Rect(c.x - r, c.y - r, r * 2, r * 2);
                bool held = input.TouchHeld[b];
                Color col = pb switch
                {
                    PadButton.Attack => Red,
                    PadButton.Dodge => Cyan,
                    PadButton.Eveil => Gold,
                    PadButton.Execute => Gold,
                    _ => ToonKit.Hex(0xc9b8e8),
                };
                float alpha = held ? .75f : .42f;
                if (pb == PadButton.Eveil && p.Eveil < 100 && !p.EveilActive) alpha = .18f;
                Tex(rect, _circle, new Color(0, 0, 0, .35f));
                Tex(rect, _ring, new Color(col.r, col.g, col.b, alpha + .2f));
                if (held) Tex(rect, _circle, new Color(col.r, col.g, col.b, .25f));
                string label = pb switch
                {
                    PadButton.Attack => "ATTAQUE",
                    PadButton.Dodge => "ESQUIVE",
                    PadButton.Eveil => "ÉVEIL",
                    PadButton.Execute => "EXÉC.",
                    _ => names[b - (int)PadButton.Skill1],
                };
                Label(rect, label, pb == PadButton.Attack ? 2.2f : 1.5f, Color.white, TextAnchor.MiddleCenter, true, .1f);
                if (b >= (int)PadButton.Skill1 && b <= (int)PadButton.Skill4)
                {
                    int i = b - (int)PadButton.Skill1;
                    float cd = p.Cooldowns[i];
                    if (cd > 0)
                    {
                        float frac = cd / _w.Content.SkillCooldowns[i];
                        Tex(rect, _circle, new Color(0, 0, 0, .35f + .3f * frac));
                        Label(new Rect(rect.x, rect.y + r * .55f, rect.width, r * .8f), Mathf.CeilToInt(cd).ToString(), 1.8f, Color.white, TextAnchor.MiddleCenter, true, .1f);
                    }
                    if (i == 3 && p.State == PlayerState.Charge)
                        Label(new Rect(rect.x, rect.y - 3.2f * _u, rect.width, 3 * _u), "NIV. " + p.ChargeLevel, 1.8f, p.ChargeLevel >= 3 ? Gold : Red, TextAnchor.MiddleCenter, true, .12f);
                }
            }
        }

        void DrawKeyHints()
        {
            var p = _w.P;
            var names = _sandbox.SkillNames;
            string[] keys = { "U", "I", "O", "L" };
            float w = 15 * _u, x0 = Screen.width / 2f - w * 2 - 1.5f * _u, y = Screen.height - 8 * _u;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(x0 + i * (w + _u), y, w, 5 * _u);
                float cd = p.Cooldowns[i];
                Fill(r, new Color(0, 0, 0, .45f));
                if (cd > 0) Fill(new Rect(r.x, r.y, r.width * cd / _w.Content.SkillCooldowns[i], r.height), new Color(1, 1, 1, .12f));
                string s = $"[{keys[i]}] {names[i]}" + (cd > 0 ? $"  {Mathf.CeilToInt(cd)}" : "");
                if (i == 3 && p.State == PlayerState.Charge) s = $"Charge niv. {p.ChargeLevel}";
                Label(r, s, 1.7f, cd > 0 ? new Color(1, 1, 1, .5f) : Color.white, TextAnchor.MiddleCenter, true, .1f);
            }
            Label(new Rect(0, Screen.height - 2.8f * _u, Screen.width, 2.6f * _u),
                "ZQSD / WASD / flèches : bouger  ·  J : attaque  ·  K ou Maj : esquive  ·  Espace : Éveil  ·  E : exécution  ·  clic : cibler  ·  Échap : pause",
                1.45f, new Color(1, 1, 1, .5f), TextAnchor.MiddleCenter, false, .08f);
        }

        // ------------------------------------------------------------------ écrans

        void DrawTitle()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.03f, .04f, .08f, .78f));
            float cy = Screen.height * .3f;
            Label(new Rect(0, cy - 10 * _u, Screen.width, 14 * _u), "ASHVEIL", 12, Color.white, TextAnchor.MiddleCenter, true, .5f, true);
            Label(new Rect(0, cy + 3 * _u, Screen.width, 4 * _u), "Les Lames du Crépuscule  ·  vertical slice Unity", 2.6f, Gold, TextAnchor.MiddleCenter, true, .12f);
            Label(new Rect(0, cy + 8 * _u, Screen.width, 3 * _u), "Forêt de brume · 3 vagues puis la Mère-Ronces. Esquive au dernier moment, brise les postures, exécute.", 1.9f, new Color(1, 1, 1, .75f), TextAnchor.MiddleCenter);
            float bw = 34 * _u, bh = 7 * _u, x = Screen.width / 2f - bw - _u, y = Screen.height * .55f;
            if (Button(new Rect(x, y, bw, bh), "COMBATTRE", Red)) _sandbox.StartFight(false);
            if (Button(new Rect(x + bw + 2 * _u, y, bw, bh), "BOSS DIRECT", Gold)) _sandbox.StartFight(true);
            Label(new Rect(0, y + 10 * _u, Screen.width, 3 * _u), "Clavier : ZQSD/WASD, J attaque, K esquive, U I O L compétences, Espace Éveil, E exécution  ·  Manette et tactile pris en charge", 1.6f, new Color(1, 1, 1, .55f), TextAnchor.MiddleCenter);
            if (_sandbox != null && _sandbox.ContentSource != null)
                Label(new Rect(0, Screen.height - 4 * _u, Screen.width, 3 * _u), _sandbox.ContentSource, 1.5f, new Color(1, 1, 1, .4f), TextAnchor.MiddleCenter);
        }

        void DrawPause()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .6f));
            Label(new Rect(0, Screen.height * .3f, Screen.width, 10 * _u), "PAUSE", 8, Color.white, TextAnchor.MiddleCenter, true, .3f, true);
            float bw = 30 * _u, bh = 6.5f * _u, x = Screen.width / 2f - bw / 2, y = Screen.height * .5f;
            if (Button(new Rect(x, y, bw, bh), "REPRENDRE", Cyan)) _sandbox.TogglePause();
            if (Button(new Rect(x, y + bh + 1.5f * _u, bw, bh), "RECOMMENCER", Red)) _sandbox.StartFight(false);
        }

        void DrawEnd()
        {
            var s = _w.Stats;
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .62f));
            float w = 70 * _u, x = Screen.width / 2f - w / 2, y = 10 * _u;
            Label(new Rect(x, y, w, 11 * _u), _victory ? "VICTOIRE" : "K.O.", 9, _victory ? Gold : Red, TextAnchor.MiddleCenter, true, .4f, true);
            Label(new Rect(x, y + 10 * _u, w, 3 * _u), _victory ? "La Mère-Ronces retourne à la brume" : "La brume t'a englouti", 2.2f, new Color(1, 1, 1, .8f), TextAnchor.MiddleCenter, true);
            int best = Mathf.Clamp(s.BestRank, 0, SliceContent.RankLetters.Length - 1);
            string[] rows =
            {
                $"Temps  {Mathf.FloorToInt(s.Time / 60)}:{Mathf.FloorToInt(s.Time % 60):00}",
                $"Combo max  {s.MaxCombo}",
                $"Meilleur rang  {SliceContent.RankLetters[best]} · {SliceContent.RankNames[best]}",
                $"Esquives parfaites  {s.Perfects}",
                $"Postures brisées  {s.Breaks}",
                $"Exécutions  {s.Executions}",
                $"Ennemis vaincus  {s.Kills}",
            };
            float ry = y + 15 * _u;
            for (int i = 0; i < rows.Length; i++)
                Label(new Rect(x, ry + i * 3.2f * _u, w * .48f, 3 * _u), rows[i], 2f, Color.white, TextAnchor.MiddleRight, true, .1f);
            Label(new Rect(x + w * .54f, ry, w * .46f, 3 * _u), "Butin", 2f, Gold, TextAnchor.MiddleLeft, true, .1f);
            int shown = 0;
            for (int i = s.Loot.Count - 1; i >= 0 && shown < 7; i--, shown++)
            {
                var (name, rarity) = s.Loot[i];
                Label(new Rect(x + w * .54f, ry + (shown + 1) * 3.2f * _u, w * .46f, 3 * _u), name, 1.8f, ToonKit.Hex(RarityColors[Mathf.Clamp(rarity, 0, 5)]), TextAnchor.MiddleLeft, true, .1f);
            }
            if (s.Loot.Count == 0) Label(new Rect(x + w * .54f, ry + 3.2f * _u, w * .46f, 3 * _u), "—", 1.8f, Color.white, TextAnchor.MiddleLeft);
            float bw = 30 * _u, bh = 6.5f * _u, by = ry + 25 * _u;
            if (Button(new Rect(Screen.width / 2f - bw - _u, by, bw, bh), "REJOUER", Red)) _sandbox.StartFight(false);
            if (Button(new Rect(Screen.width / 2f + _u, by, bw, bh), "BOSS DIRECT", Gold)) _sandbox.StartFight(true);
        }
    }
}
