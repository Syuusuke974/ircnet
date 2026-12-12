using System;
using UnityEngine;

namespace Ashveil.Data
{
    [Serializable]
    public struct SpawnEntry
    {
        public MonsterDef monster;
        [Min(1)] public int count;
        [Tooltip("Délai après le début de la vague, en frames.")]
        public int delayFrames;
        [Tooltip("Nom du point d'apparition dans la scène de zone.")]
        public string spawnPoint;
    }

    [Serializable]
    public struct Wave
    {
        public string name;
        [Tooltip("Conseil affiché sous le titre de la vague.")]
        public string subtitle;
        public SpawnEntry[] spawns;
    }

    /// <summary>Une zone : sa scène additive (Addressables), ses rencontres et ses sorties.</summary>
    [CreateAssetMenu(menuName = "Ashveil/Zone", fileName = "Zone_")]
    public sealed class ZoneDef : ContentDef
    {
        [Tooltip("Clé Addressables de la scène additive.")]
        public string sceneKey;
        public EncounterDef[] encounters;
        [Tooltip("Zones préchargées en arrière-plan quand le joueur approche d'une sortie.")]
        public ZoneDef[] neighbours;
        public AudioClip ambience;
    }
}
