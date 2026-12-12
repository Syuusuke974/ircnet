using Ashveil.Core;
using Ashveil.Logic;
using UnityEngine;

namespace Ashveil.View.Feel
{
    /// <summary>
    /// Traduit les événements de la Logic en spectacle. N'écrit jamais dans la simulation :
    /// désactiver ce composant ne change aucun résultat de combat.
    /// Les intensités viennent des FeelProfile ; ce script ne fait que les appliquer.
    /// </summary>
    public sealed class FeelDirector : MonoBehaviour
    {
        [SerializeField] CameraShake cameraShake;
        [Tooltip("Dégâts qui donnent un tremblement maximal, relatif aux PV max de la cible type.")]
        [SerializeField] float damageForFullShake = 400f;
        [SerializeField] float criticalShakeBonus = 0.15f;
        [SerializeField] float postureBreakShake = 0.6f;

        EventBus _bus;

        /// <summary>Appelé par la racine de composition (Boot).</summary>
        public void Bind(EventBus bus)
        {
            Unbind();
            _bus = bus;
            _bus.Subscribe<HitConfirmed>(OnHit);
            _bus.Subscribe<PerfectDodge>(OnPerfectDodge);
            _bus.Subscribe<PostureBroken>(OnPostureBroken);
        }

        void OnDestroy() => Unbind();

        void Unbind()
        {
            if (_bus == null) return;
            _bus.Unsubscribe<HitConfirmed>(OnHit);
            _bus.Unsubscribe<PerfectDodge>(OnPerfectDodge);
            _bus.Unsubscribe<PostureBroken>(OnPostureBroken);
            _bus = null;
        }

        void OnHit(in HitConfirmed e)
        {
            float trauma = Mathf.Clamp01(e.Damage / damageForFullShake) * 0.5f;
            if (e.Critical) trauma += criticalShakeBonus;
            cameraShake.Add(trauma);
            // Étincelles, chiffre flottant, onomatopée : pools de Vfx/ et UI/ (à venir).
        }

        void OnPerfectDodge(in PerfectDodge e)
        {
            // Désaturation, son grave et fantôme du joueur. Le ralenti des ennemis est décidé par la Logic.
        }

        void OnPostureBroken(in PostureBroken e)
        {
            cameraShake.Add(postureBreakShake);
            // Impact frame inversée sur 3 images et lignes de vitesse : ImpactFrame et SpeedLines (à venir).
        }
    }
}
