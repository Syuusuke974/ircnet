using System;
using UnityEngine;

namespace Ashveil.Data
{
    public enum BehaviourCondition
    {
        Always,
        TargetCloserThan,     // seuil = mètres
        TargetFartherThan,
        HpBelowPercent,       // seuil = %
        TimeInStateAbove,     // seuil = frames
        Cooldown,             // seuil = frames depuis la dernière fois
        RandomChance,         // seuil = % par évaluation
    }

    [Serializable]
    public struct BehaviourTransition
    {
        public BehaviourCondition condition;
        public float threshold;
        [Tooltip("Indice de l'état visé dans la liste des états.")]
        public int to;
    }

    [Serializable]
    public struct BehaviourState
    {
        public string name;
        [Tooltip("Action jouée en entrant dans l'état (vide = poursuite ou attente).")]
        public ActionDef action;
        public bool chaseTarget;
        public float moveSpeedMultiplier;
        [Tooltip("Durée d'affichage du télégraphe avant l'action, en frames.")]
        public int telegraphFrames;
        public BehaviourTransition[] transitions;
    }

    /// <summary>
    /// Comportement d'un monstre, décrit en données. Une phase de boss est un sous-ensemble d'états
    /// atteint par une transition HpBelowPercent (ex. Mère-Ronces passe en phase 2 à 50 %).
    /// </summary>
    [CreateAssetMenu(menuName = "Ashveil/Comportement", fileName = "Behaviour_")]
    public sealed class BehaviourDef : ContentDef
    {
        public BehaviourState[] states;
        public int initialState;

#if UNITY_EDITOR
        public override string Validate()
        {
            var e = base.Validate();
            if (e != null) return e;
            if (states == null || states.Length == 0) return $"{name} : aucun état";
            foreach (var s in states)
                foreach (var t in s.transitions ?? Array.Empty<BehaviourTransition>())
                    if (t.to < 0 || t.to >= states.Length) return $"{name} : transition de « {s.name} » vers un état inexistant";
            return null;
        }
#endif
    }
}
