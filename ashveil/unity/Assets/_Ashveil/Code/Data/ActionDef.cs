using UnityEngine;

namespace Ashveil.Data
{
    public enum HitShape { Circle, Cone, Rect }

    /// <summary>Trajectoire de la lame : de côté, de haut en bas (ou l'inverse), ou en tournoyant.</summary>
    public enum SwingArc { Horizontal, Vertical, Spin }

    /// <summary>
    /// Frame data d'une action (coup du combo, étape de compétence, attaque de monstre).
    /// Tout est en frames de 1/60 s. Un designer règle un coup ici, sans toucher au code.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashveil/Action", fileName = "Action_")]
    public sealed class ActionDef : ContentDef
    {
        [Header("Timing (frames à 60 Hz)")]
        [Min(1)] public int totalFrames = 30;
        public int activeFrom = 8;
        public int activeTo = 12;
        [Tooltip("Frame à partir de laquelle on peut enchaîner, esquiver ou lancer une compétence.")]
        public int cancelFrom = 18;
        [Tooltip("Hits multiples : une nouvelle touche toutes les N frames actives (0 = un seul hit).")]
        public int rehitEvery = 0;

        [Header("Hitbox")]
        public HitShape shape = HitShape.Cone;
        public float range = 2.4f;
        [Range(0, 360)] public float arcDegrees = 120f;
        public float width = 1f;
        public Vector2 offset;

        [Header("Effet")]
        [Tooltip("MV : multiplicateur d'ATK de la formule de dégâts.")]
        public float motionValue = 1f;
        public float postureDamage = 10f;
        public float knockback = 0.5f;
        public bool launches;
        public int hitstopFrames = 4;
        [Tooltip("Mouvement du lanceur pendant l'action, en mètres.")]
        public float lunge = 0.4f;

        [Header("Lame et déplacement")]
        public SwingArc swing = SwingArc.Horizontal;
        [Tooltip("Angle de départ et d'arrivée de la lame, en degrés, relatif au regard (horizontal) ou à l'horizontale (vertical). Un tournoiement va de 0 à 360 × tours.")]
        public float swingFromDegrees = 97f, swingToDegrees = -92f;
        [Tooltip("Ruée pendant les frames actives, en mètres (Fente).")]
        public float dash;
        [Tooltip("Vitesse verticale donnée à la cible si « launches » est coché.")]
        public float launchSpeed = 9f;
        [Tooltip("Attraction des cibles vers le lanceur, en mètres par seconde (Tourbillon).")]
        public float pull;
        [Tooltip("Nombre de touches réparties sur les frames actives (0 = une seule).")]
        [Min(0)] public int hits;
        [Tooltip("Coup lourd : brise la garde frontale, son et tremblement renforcés.")]
        public bool heavy;
        [Tooltip("Image inversée de 3 frames à l'impact.")]
        public bool impactFrame;
        [Tooltip("La cible projetée rebondit contre le bord de l'arène.")]
        public bool wallBounce;

        [Header("Esquive")]
        public bool isDodge;
        public int invulnFrom, invulnTo;
        [Tooltip("Dernière frame où un coup reçu compte comme esquive parfaite.")]
        public int perfectUntil;

        [Header("Présentation (lue par la View)")]
        public FeelProfile feel;
        public string vfxKey;
        public string sfxKey;
        [Tooltip("Onomatopée affichée sur un critique, ex. « ZAN ».")]
        public string onomatopoeia;

#if UNITY_EDITOR
        public override string Validate()
        {
            var e = base.Validate();
            if (e != null) return e;
            if (activeFrom < 0 || activeTo < activeFrom || activeTo >= totalFrames)
                return $"{name} : frames actives {activeFrom}-{activeTo} hors de l'action ({totalFrames})";
            if (cancelFrom > totalFrames) return $"{name} : cancelFrom après la fin de l'action";
            if (isDodge && (invulnTo < invulnFrom || perfectUntil > invulnTo))
                return $"{name} : fenêtre d'invulnérabilité incohérente";
            return null;
        }
#endif
    }
}
