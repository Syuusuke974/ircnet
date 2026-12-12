using System;
using UnityEngine;

namespace Ashveil.Data
{
    [Serializable]
    public struct EnhanceTier
    {
        public int targetLevel;
        [Range(0, 100)] public int ratePercent;
        public int tearCost;
        public bool dropsOnFail;
    }

    /// <summary>
    /// Table d'amélioration +7 à +15. Ne pas éditer à la main : Tools/ l'importe de design/balance.json,
    /// pour que le modèle Python reste la source de vérité de l'équilibrage.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashveil/Amélioration", fileName = "Enhancement")]
    public sealed class EnhancementDef : ContentDef
    {
        public EnhanceTier[] tiers;

        [Header("Glow par palier, lu par le shader EnhanceGlow")]
        public Color glow9 = Color.white;
        public Color glow11 = new Color(0.35f, 0.6f, 1f);
        public Color glow13 = new Color(0.85f, 0.1f, 0.2f);
        public Color glow15 = new Color(1f, 0.8f, 0.3f);
    }
}
