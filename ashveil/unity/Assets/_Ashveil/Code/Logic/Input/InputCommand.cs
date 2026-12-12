using System;

namespace Ashveil.Logic
{
    [Flags]
    public enum InputButtons : ushort
    {
        None = 0,
        Attack = 1 << 0,
        Dodge = 1 << 1,
        Skill1 = 1 << 2,
        Skill2 = 1 << 3,
        Skill3 = 1 << 4,
        Skill4 = 1 << 5,   // maintenu = charge du Couperet
        Eveil = 1 << 6,
        Execute = 1 << 7,
    }

    /// <summary>
    /// Ce que le joueur demande pendant un tick. La Logic ne lit jamais l'écran tactile :
    /// seulement ces commandes, ce qui permet de rejouer une partie, de l'envoyer à l'hôte
    /// et de faire jouer un bot de test. 8 octets, sérialisables tels quels.
    /// </summary>
    public struct InputCommand
    {
        public uint Tick;
        /// <summary>Direction du joystick, quantifiée sur [-127, 127] pour un réseau compact et déterministe.</summary>
        public sbyte MoveX, MoveZ;
        /// <summary>Boutons tenus pendant ce tick.</summary>
        public InputButtons Held;
        /// <summary>Cible choisie au toucher, ou 0 pour l'auto-ciblage.</summary>
        public ushort TargetId;

        public bool IsHeld(InputButtons b) => (Held & b) != 0;

        /// <summary>Bouton enfoncé à ce tick et pas au précédent.</summary>
        public bool Pressed(InputButtons b, in InputCommand previous) => IsHeld(b) && !previous.IsHeld(b);
    }

    /// <summary>
    /// Tampon d'entrée de 8 frames : un appui arrivé un peu avant la fin d'une action
    /// est gardé et consommé dès que la fenêtre d'annulation s'ouvre.
    /// </summary>
    public struct InputBuffer
    {
        public const int Frames = 8;

        InputButtons _buffered;
        int _age;

        public void Push(InputButtons pressed)
        {
            if (pressed == InputButtons.None) return;
            _buffered = pressed;
            _age = 0;
        }

        public void Tick()
        {
            if (_buffered == InputButtons.None) return;
            if (++_age > Frames) _buffered = InputButtons.None;
        }

        /// <summary>Consomme le bouton s'il est dans le tampon.</summary>
        public bool Consume(InputButtons b)
        {
            if ((_buffered & b) == 0) return false;
            _buffered = InputButtons.None;
            return true;
        }
    }
}
