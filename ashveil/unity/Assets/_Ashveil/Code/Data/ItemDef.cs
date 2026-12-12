using UnityEngine;

namespace Ashveil.Data
{
    public enum ItemSlot { Weapon, Helm, Armor, Gloves, Boots, Ring, Amulet, Wings, Material }

    /// <summary>Un objet. La rareté et les options sont tirées à la création, pas stockées ici.</summary>
    [CreateAssetMenu(menuName = "Ashveil/Objet", fileName = "Item_")]
    public sealed class ItemDef : ContentDef
    {
        public ItemSlot slot;
        public Sprite icon;
        public int requiredLevel = 1;
        public float baseAtk;
        public float baseDef;
        public bool stackable;

        [Header("Glow d'amélioration (shader EnhanceGlow)")]
        [Tooltip("Couleur et intensité par palier +0 à +15 : blanc à +9, bleu à +11, cramoisi à +13, or à +15.")]
        public Gradient glowByLevel;
        public AnimationCurve glowIntensityByLevel = AnimationCurve.Linear(0, 0, 15, 1);
    }
}
