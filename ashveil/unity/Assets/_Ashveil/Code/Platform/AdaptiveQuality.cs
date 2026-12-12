using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ashveil.Platform
{
    /// <summary>Source de l'état thermique. Android : Adaptive Performance ; iOS : état thermique du système.</summary>
    public interface IThermalSource
    {
        /// <summary>0 = normal, 1 = chaud, 2 = critique.</summary>
        int ThermalLevel { get; }
    }

    /// <summary>
    /// Qualité adaptative automatique. Moyenne d'images/s sur 5 s + état thermique :
    /// descend d'un cran dès que l'un se dégrade, ne remonte qu'après 30 s stables.
    /// Les informations de jeu (télégraphes, hitstop, chiffres) ne sont jamais coupées.
    /// </summary>
    public sealed class AdaptiveQuality : MonoBehaviour
    {
        /// <summary>Crans du meilleur (0) au plus léger. Chaque cran garde les coupes des précédents.</summary>
        public enum Step { Full, RenderScale85, RenderScale70, NoPostFx, HalfParticles, NoShadows, NoFarOutlines }

        [SerializeField] float targetFps = 60f;
        [SerializeField] float degradeBelowRatio = 0.9f;   // 54 images/s pour une cible de 60
        [SerializeField] float windowSeconds = 5f;
        [SerializeField] float stableSecondsToUpgrade = 30f;

        public Step Current { get; private set; } = Step.Full;
        public IThermalSource Thermal { get; set; }

        /// <summary>Les systèmes de VFX et de rendu s'y abonnent pour appliquer leur part.</summary>
        public event System.Action<Step> Changed;

        float _windowTime;
        int _windowFrames;
        float _stableTime;

        void Update()
        {
            _windowTime += Time.unscaledDeltaTime;
            _windowFrames++;
            if (_windowTime < windowSeconds) return;

            float fps = _windowFrames / _windowTime;
            _windowTime = 0f;
            _windowFrames = 0;

            int thermal = Thermal?.ThermalLevel ?? 0;
            bool struggling = fps < targetFps * degradeBelowRatio || thermal >= 1;

            if (struggling)
            {
                _stableTime = 0f;
                if (Current < Step.NoFarOutlines) Apply(Current + 1);
            }
            else
            {
                _stableTime += windowSeconds;
                if (_stableTime >= stableSecondsToUpgrade && Current > Step.Full && thermal == 0)
                {
                    _stableTime = 0f;
                    Apply(Current - 1);
                }
            }
        }

        void Apply(Step step)
        {
            Current = step;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = step >= Step.RenderScale70 ? 0.7f : step >= Step.RenderScale85 ? 0.85f : 1f;
                urp.shadowDistance = step >= Step.NoShadows ? 0f : 25f;
            }
            Changed?.Invoke(step);
        }
    }
}
