namespace Ashveil.Core
{
    /// <summary>
    /// Un état d'acteur. Le contexte (le joueur, un monstre) porte toutes les données :
    /// les états sont sans données propres et peuvent être partagés entre acteurs.
    /// </summary>
    public interface IState<TContext>
    {
        void Enter(TContext ctx);

        /// <summary>Un tick de simulation (1/60 s). Retourne l'état suivant, ou null pour rester.</summary>
        IState<TContext> Tick(TContext ctx, int framesInState);

        void Exit(TContext ctx);
    }

    /// <summary>
    /// Machine à états à pas fixe. La hiérarchie s'obtient par composition :
    /// un état peut posséder sa propre StateMachine (ex. Action → Attaque → A3).
    /// </summary>
    public sealed class StateMachine<TContext>
    {
        readonly TContext _ctx;

        public IState<TContext> Current { get; private set; }
        public IState<TContext> Previous { get; private set; }

        /// <summary>Frames écoulées depuis l'entrée dans l'état courant. Les fenêtres d'annulation s'y comparent.</summary>
        public int FramesInState { get; private set; }

        public StateMachine(TContext ctx, IState<TContext> initial)
        {
            _ctx = ctx;
            Current = initial;
            Current.Enter(_ctx);
        }

        /// <summary>Change d'état immédiatement (entrée joueur, coup reçu, mort).</summary>
        public void Change(IState<TContext> next)
        {
            if (next == null) return;
            Current.Exit(_ctx);
            Previous = Current;
            Current = next;
            FramesInState = 0;
            Current.Enter(_ctx);
        }

        public void Tick()
        {
            var next = Current.Tick(_ctx, FramesInState);
            FramesInState++;
            if (next != null && !ReferenceEquals(next, Current)) Change(next);
        }
    }
}
