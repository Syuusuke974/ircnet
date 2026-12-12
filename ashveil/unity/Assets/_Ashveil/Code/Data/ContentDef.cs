using UnityEngine;

namespace Ashveil.Data
{
    /// <summary>
    /// Base de tout contenu jouable. Lecture seule en jeu : l'état qui change vit dans la Logic.
    /// Sauvegardes et messages réseau ne transportent que <see cref="Id"/>, jamais une référence d'asset.
    /// </summary>
    public abstract class ContentDef : ScriptableObject
    {
        [Tooltip("Identifiant stable et court, ex. « lame.a3 ». Ne jamais le changer après publication.")]
        [SerializeField] string id;

        [SerializeField] string displayName;

        public string Id => id;
        public string DisplayName => displayName;

#if UNITY_EDITOR
        /// <summary>Appelé par le validateur de contenu avant chaque build. Retourne une erreur ou null.</summary>
        public virtual string Validate() => string.IsNullOrWhiteSpace(id) ? $"{name} : ContentId vide" : null;
#endif
    }
}
