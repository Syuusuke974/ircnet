using Ashveil.Core;
using Ashveil.View.Feel;
using UnityEngine;

namespace Ashveil.Boot
{
    /// <summary>
    /// Racine de composition, dans la scène Boot qui reste ouverte en permanence.
    /// Crée les services, branche la View sur l'event bus, puis pompe la simulation à chaque image.
    /// Seul endroit du projet qui connaît toutes les couches.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour, ITickable
    {
        [SerializeField] FeelDirector feel;

        readonly EventBus _bus = new EventBus();
        readonly FixedTicker _ticker = new FixedTicker();

        public EventBus Bus => _bus;
        public FixedTicker Ticker => _ticker;

        void Awake()
        {
            Application.targetFrameRate = 60;
            DontDestroyOnLoad(gameObject);
            if (feel != null) feel.Bind(_bus);
            // Charger ici le hub ou la dernière zone par Addressables (scène additive).
        }

        void Update()
        {
            _ticker.Advance(Time.unscaledDeltaTime, this);
            // Une fois les ticks simulés, la View reçoit les événements dans l'ordre de publication.
            _bus.Flush();
        }

        /// <summary>Un tick de simulation : entrées, acteurs, combat, monde.</summary>
        public void Tick(long tick)
        {
            // 1. Lire l'InputCommand locale (et celles reçues de l'hôte en co-op).
            // 2. Avancer les StateMachine des acteurs.
            // 3. Résoudre les coups (HitQuery → défense → DamageFormula → Posture → hitstop).
            // 4. Avancer vagues et phases de boss.
        }
    }
}
