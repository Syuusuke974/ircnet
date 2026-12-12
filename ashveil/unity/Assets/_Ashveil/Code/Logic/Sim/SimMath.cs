using System;

namespace Ashveil.Logic.Sim
{
    /// <summary>
    /// Outils de la simulation. Repère du sol : x à droite, z vers le haut de l'écran.
    /// Une orientation <c>face</c> vise la direction (sin face, cos face), comme le yaw d'Unity.
    /// </summary>
    public static class SimMath
    {
        public const float Tau = MathF.PI * 2f;
        public const float Dt = 1f / 60f;
        const float Eps = 1e-4f;

        /// <summary>Durée de n frames, avec une marge pour absorber l'arrondi des sommes de 1/60.</summary>
        public static float F(int frames) => frames * Dt - Eps;

        public static float Hypot(float x, float z) => MathF.Sqrt(x * x + z * z);

        public static float Angle(float dx, float dz) => MathF.Atan2(dx, dz);

        public static float AngleDiff(float a, float b)
        {
            float d = (b - a) % Tau;
            if (d > MathF.PI) d -= Tau;
            if (d < -MathF.PI) d += Tau;
            return d;
        }

        public static float Turn(float a, float b, float maxStep) => a + Math.Clamp(AngleDiff(a, b), -maxStep, maxStep);

        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static float Damp(float rate, float dt) => 1f - MathF.Exp(-rate * dt);
    }
}
