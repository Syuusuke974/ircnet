using System;
using System.Collections.Generic;
using Ashveil.Core;
using Ashveil.Logic.Sim;
using UnityEngine;

namespace Ashveil.View.Combat
{
    /// <summary>
    /// Sons de la vertical slice, synthétisés au démarrage (aucun fichier audio : CC0 par construction).
    /// Écoute les FxCue « Sound » de la Logic. En production, ces clés désignent des événements audio
    /// (banque FMOD/Wwise ou AudioClips Addressables) ; seules les clés comptent pour la Logic.
    /// </summary>
    public sealed class SfxSynth : MonoBehaviour
    {
        const int Rate = 22050;
        [Range(0, 1)] public float volume = .8f;

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        AudioSource[] _sources;
        int _next;
        EventBus _bus;
        readonly System.Random _rnd = new System.Random(5);

        void Awake()
        {
            _sources = new AudioSource[8];
            for (int i = 0; i < _sources.Length; i++)
            {
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].playOnAwake = false;
                _sources[i].spatialBlend = 0;
            }
            Build();
        }

        public void Bind(EventBus bus)
        {
            if (_bus != null) _bus.Unsubscribe<FxCue>(OnCue);
            _bus = bus;
            _bus.Subscribe<FxCue>(OnCue);
        }

        void OnDestroy()
        {
            if (_bus != null) _bus.Unsubscribe<FxCue>(OnCue);
        }

        void OnCue(in FxCue c)
        {
            if (c.Kind == CueKind.Sound) Play(c.Text);
        }

        public void Play(string key, float vol = 1f)
        {
            if (key == null || !_clips.TryGetValue(key, out var clip)) return;
            // Un même son ne repart pas plus de 25 fois par seconde : une rafale de coups reste lisible.
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(key, out var last) && now - last < .04f) return;
            _lastPlayed[key] = now;
            var s = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            s.pitch = 1 + ((float)_rnd.NextDouble() - .5f) * .1f;
            s.PlayOneShot(clip, volume * vol);
        }

        // ------------------------------------------------------------------ synthèse

        void Build()
        {
            Add("slash", .18f, (t, k, n) => Env(k, .03f, 3) * Band(n, Lerp(6000, 1200, k)) * .7f);
            Add("heavy", .32f, (t, k, n) => Env(k, .04f, 2.5f) * (Band(n, Lerp(2500, 400, k)) * .7f + Sine(t, Lerp(110, 60, k)) * .5f));
            Add("hit", .13f, (t, k, n) => Env(k, .005f, 5) * (Low(n, 3000) * .6f + Sine(t, Lerp(170, 60, k)) * .8f));
            Add("heavy-hit", .28f, (t, k, n) => Env(k, .005f, 4) * (Low(n, 1500) * .6f + Sine(t, Lerp(120, 40, k)) * .9f));
            Add("block", .28f, (t, k, n) => Mathf.Exp(-t * 18) * (Sine(t, 1250) * .4f + Sine(t, 1870) * .3f + Sine(t, 2600) * .2f) + Env(k, .002f, 30) * n * .3f);
            Add("dodge", .22f, (t, k, n) => Mathf.Sin(Mathf.PI * k) * Band(n, Lerp(1500, 4500, k)) * .45f);
            Add("perfect", .65f, (t, k, n) => Mathf.Exp(-t * 4.5f) * (Sine(t, Lerp(880, 1760, Mathf.Min(1, k * 3))) * .4f + Sine(t, 1320) * .25f + Sine(t, 2640) * .1f));
            Add("break", .55f, (t, k, n) => Env(k, .003f, 3) * (High(n) * .5f + Sine(t, 2200) * Mathf.Exp(-t * 30) * .5f + Sine(t, Lerp(90, 50, k)) * .6f));
            Add("boom", .95f, (t, k, n) => Mathf.Exp(-t * 4) * (Sine(t, Lerp(62, 30, k)) * .9f + Low(n, 400) * .6f));
            Add("spore", .38f, (t, k, n) => Env(k, .02f, 3) * Sine(t, 300 + 200 * Mathf.Sin(Mathf.PI * 2 * 18 * t)) * .5f);
            Add("chime", .55f, (t, k, n) => Mathf.Exp(-t * 6) * Sine(t, 1046) * .35f + (t > .08f ? Mathf.Exp(-(t - .08f) * 6) * Sine(t, 1568) * .35f : 0));
            Add("cut", .75f, (t, k, n) => Mathf.Exp(-t * 5) * (Sine(t, Lerp(75, 45, k)) * .8f + Low(n, 300) * .5f) + Env(Mathf.Min(1, k * 4), .05f, 3) * Band(n, Lerp(5000, 1000, Mathf.Min(1, k * 4))) * .4f);
            Add("hurt", .26f, (t, k, n) => Env(k, .005f, 3) * (Mathf.Clamp(Sine(t, Lerp(190, 90, k)) * 2, -1, 1) * .45f + Low(n, 900) * .4f));
            Add("tick", .06f, (t, k, n) => Env(k, .002f, 6) * Sine(t, 1800) * .4f);
        }

        // État des filtres, remis à zéro pour chaque clip.
        float _lp, _bp1, _bp2, _hp;

        void Add(string key, float dur, Func<float, float, float, float> f)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            _lp = _bp1 = _bp2 = _hp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)_rnd.NextDouble() * 2 - 1;
                data[i] = Mathf.Clamp(f(t, t / dur, noise), -1, 1);
            }
            var clip = AudioClip.Create(key, n, 1, Rate, false);
            clip.SetData(data, 0);
            _clips[key] = clip;
        }

        static float Lerp(float a, float b, float k) => a + (b - a) * k;
        static float Sine(float t, float hz) => Mathf.Sin(2 * Mathf.PI * hz * t);

        /// <summary>Enveloppe attaque linéaire puis déclin exponentiel (sur la durée normalisée).</summary>
        static float Env(float k, float attack, float decay) => k < attack ? k / attack : Mathf.Exp(-(k - attack) * decay);

        float Low(float x, float hz)
        {
            float a = 1 - Mathf.Exp(-2 * Mathf.PI * hz / Rate);
            _lp += a * (x - _lp);
            return _lp;
        }

        float High(float x)
        {
            float a = 1 - Mathf.Exp(-2 * Mathf.PI * 1200f / Rate);
            _hp += a * (x - _hp);
            return x - _hp;
        }

        /// <summary>Passe-bande grossier : deux passe-bas en cascade, différence.</summary>
        float Band(float x, float hz)
        {
            float a1 = 1 - Mathf.Exp(-2 * Mathf.PI * hz * 1.6f / Rate), a2 = 1 - Mathf.Exp(-2 * Mathf.PI * hz * .6f / Rate);
            _bp1 += a1 * (x - _bp1);
            _bp2 += a2 * (x - _bp2);
            return (_bp1 - _bp2) * 2.2f;
        }
    }
}
