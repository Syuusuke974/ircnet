namespace Ashveil.Logic.Sim
{
    public enum CueKind
    {
        Arc,        // arc de lame : I = mode (SwingMode), A = départ, B = fin, C = portée, D = durée, Y = hauteur ; Fixed = ne suit pas le joueur
        Shock,      // onde au sol : A = rayon, D = durée
        Burst,      // particules : Text = palette (spark, blood, gold, ember, smoke, mist, dust, cyan, petal, aura, spore), I = nombre, A = vitesse (0 = celle de la palette)
        Ono,        // onomatopée plein écran : Text
        Banner,     // bannière : Text = titre, Sub = sous-titre, D = durée
        Shake,      // tremblement : A = intensité, B/C = direction
        Impact,     // image inversée sur 3 frames
        Speed,      // lignes de vitesse : D = durée, A = intensité
        Sound,      // son : Text = clé (slash, heavy, hit, block, dodge, perfect, break, boom, spore, chime, cut, hurt, tick)
        Ghost,      // fantôme du joueur
        Spikes,     // ronces qui jaillissent
        Floater,    // texte flottant : Text, I = style (0 dégâts, 1 soin, 2 info)
        Letterbox,  // bandes cinéma : I = 1 ouvre, 0 ferme
        CutIn,      // cut-in d'Éveil : D = durée
        Vibrate,    // vibration : I = millisecondes
    }

    /// <summary>
    /// Indication de mise en scène publiée par la Logic sur l'EventBus. N'a aucun effet sur la simulation :
    /// la View peut l'ignorer entièrement.
    /// </summary>
    public struct FxCue
    {
        public CueKind Kind;
        public float X, Y, Z, Face;
        public float A, B, C, D;
        public int I;
        public uint Color;
        public bool Fixed;
        public string Text, Sub;
    }

    /// <summary>Objet ramassé, pour le toast de la View.</summary>
    public struct LootPicked
    {
        public string Name, Extra;
        public int Rarity;
    }

    /// <summary>Fin de partie.</summary>
    public struct CombatEnded
    {
        public bool Victory;
    }
}
