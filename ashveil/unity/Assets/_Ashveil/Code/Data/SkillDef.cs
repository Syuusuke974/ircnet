using UnityEngine;

namespace Ashveil.Data
{
    public enum Targeting { Auto, Forward, Self }

    /// <summary>Compétence : une suite d'actions, un temps de recharge, éventuellement une charge.</summary>
    [CreateAssetMenu(menuName = "Ashveil/Compétence", fileName = "Skill_")]
    public sealed class SkillDef : ContentDef
    {
        public Sprite icon;
        [Min(0)] public int cooldownFrames = 360;
        public Targeting targeting = Targeting.Auto;
        public ActionDef[] steps;

        [Tooltip("Compétence chargée (Couperet) : frames de maintien pour chaque niveau de charge, ex. 24, 48, 72.")]
        public int[] chargeLevelFrames;
        [Tooltip("Multiplicateur de MV par niveau de charge, même longueur que chargeLevelFrames.")]
        public float[] chargeMultipliers;

#if UNITY_EDITOR
        public override string Validate()
        {
            var e = base.Validate();
            if (e != null) return e;
            if (steps == null || steps.Length == 0) return $"{name} : aucune action";
            if ((chargeLevelFrames?.Length ?? 0) != (chargeMultipliers?.Length ?? 0))
                return $"{name} : charges et multiplicateurs de tailles différentes";
            return null;
        }
#endif
    }
}
