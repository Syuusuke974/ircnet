using UnityEngine;

namespace Ashveil.Data
{
    /// <summary>
    /// Intensité du spectacle pour un type de coup. Lu uniquement par la View :
    /// changer un FeelProfile ne change aucun résultat de combat.
    /// Le hitstop, lui, est dans l'ActionDef car il fige la simulation.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashveil/Feel", fileName = "Feel_")]
    public sealed class FeelProfile : ContentDef
    {
        [Header("Caméra")]
        public float shakeAmplitude = 0.15f;
        public int shakeFrames = 8;
        public float zoomPunch;

        [Header("Écran")]
        public bool speedLines;
        [Tooltip("Image inversée sur 3 frames (posture brisée, exécution).")]
        public bool impactFrame;
        public bool cutIn;
        [Range(0, 1)] public float desaturate;

        [Header("Cible")]
        public int flashFrames = 4;
        public int sparkCount = 12;

        [Header("Audio")]
        public string sfxKey;
        public float pitchJitter = 0.08f;
    }
}
