using System;

namespace Ashveil.Logic.Sim
{
    public enum TeleShape { Circle, Cone, Rect }

    /// <summary>
    /// Zone d'attaque annoncée au sol. Elle se remplit pendant <see cref="Duration"/>, puis frappe
    /// le joueur s'il est encore dedans. La View la dessine ; la Logic seule décide du coup.
    /// </summary>
    public sealed class Telegraph
    {
        public int Id;
        public TeleShape Shape;
        public float X, Z, Face;
        public float Radius = 1f, HalfAngle = 0.6f, Width = 1f, Length = 1f;
        public float Duration = 1f, T;
        public int Damage = 10;
        public float Knock = 4f;
        public Enemy Owner;
        /// <summary>Feinte : instant où l'attaque fait mine de partir (Chasseur).</summary>
        public float Feint;
        /// <summary>Survit à l'interruption de son lanceur (explosion de spore, Floraison).</summary>
        public bool Keep;
        /// <summary>Suit son lanceur.</summary>
        public bool Follow;
        /// <summary>Ralentit le joueur touché pendant ce nombre de secondes.</summary>
        public float SlowOnHit;
        public Action<Telegraph, bool> OnEnd;

        public bool Done;
        public float FadeLeft;
        public bool Removed;

        public float Progress => Duration <= 0 ? 1f : Math.Min(1f, T / Duration);
        public bool FeintFlash => Feint > 0 && T > Feint && T < Feint + 0.12f;

        public bool Contains(float x, float z, float pad)
        {
            float dx = x - X, dz = z - Z;
            if (Shape == TeleShape.Rect)
            {
                float fx = MathF.Sin(Face), fz = MathF.Cos(Face);
                float along = dx * fx + dz * fz, side = MathF.Abs(dx * fz - dz * fx);
                return along >= -pad && along <= Length + pad && side <= Width / 2f + pad;
            }
            float d = SimMath.Hypot(dx, dz);
            if (d > Radius + pad) return false;
            if (Shape == TeleShape.Cone && d > 0.7f && MathF.Abs(SimMath.AngleDiff(Face, SimMath.Angle(dx, dz))) > HalfAngle + 0.12f) return false;
            return true;
        }
    }
}
