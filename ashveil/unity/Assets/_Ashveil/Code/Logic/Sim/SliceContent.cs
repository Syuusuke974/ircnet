using System.Collections.Generic;

namespace Ashveil.Logic.Sim
{
    /// <summary>Une vague : des monstres à faire apparaître, par clé de type.</summary>
    public sealed class WaveSpec
    {
        public string Title, Subtitle;
        public (string enemy, int count)[] Spawns;
    }

    /// <summary>
    /// Tout le contenu dont la simulation a besoin. <see cref="Default"/> reprend les valeurs du prototype web ;
    /// en jeu, les ScriptableObjects remplacent ces entrées une à une (voir ContentFromDefs).
    /// </summary>
    public sealed class SliceContent
    {
        public readonly Dictionary<string, ActionSpec> Actions = new Dictionary<string, ActionSpec>();
        public readonly Dictionary<string, EnemySpec> Enemies = new Dictionary<string, EnemySpec>();
        public readonly List<WaveSpec> Waves = new List<WaveSpec>();

        public string[] SkillKeys = { "fente", "tourb", "mont", "coup" };
        public float[] SkillCooldowns = { 6f, 9f, 8f, 14f };

        public int PlayerAtk = 60;
        public int PlayerHp = 300;
        public float PlayerSpeed = 6.4f;
        public float CritChance = 0.12f;
        public float ArenaRadius = 21f, ArenaRadiusPhase2 = 15f;

        /// <summary>Boss qui suit la dernière vague, monstre qu'il invoque et reflet de sa phase 2.</summary>
        public string BossKey = "reine", BossSummonKey = "champi", BossDecoyKey = "ombre";

        /// <summary>Seuils de style des rangs D, C, B, A, S, SSS.</summary>
        public float[] RankThresholds = { 0, 80, 200, 380, 600, 900 };
        public static readonly string[] RankLetters = { "D", "C", "B", "A", "S", "SSS" };
        public static readonly string[] RankNames = { "Dague", "Coupure", "Brutal", "Acharné", "Sanglant", "Souverain" };

        /// <summary>Poids de rareté de la démo (Commun → Mythique), plus généreux que le GDD.</summary>
        public float[] LootMob = { 50, 30, 14, 5, 1, 0 };
        public float[] LootElite = { 0, 20, 40, 30, 9, 1 };
        public float[] LootBoss = { 0, 0, 40, 40, 17, 3 };
        public static readonly string[] RarityNames = { "Commun", "Magique", "Rare", "Excellent", "Ancestral", "Mythique" };
        public string[] ItemBases = { "Épée longue", "Gantelets", "Bottes", "Cuirasse", "Anneau", "Amulette", "Heaume", "Cape" };
        public string[] ItemSuffixes = { "de brume", "du rôdeur", "de cendre", "d'écorce", "du crépuscule", "des lucioles" };
        public string[] ExcellentOptions = { "Coup Excellent +10 %", "Vitesse d'attaque +7 %", "ATK +2 %", "PV max +4 %", "Réduction des dégâts 4 %", "Jauge d'Éveil +10 %" };

        public ActionSpec Action(string key) => Actions[key];

        static ActionSpec A(string key, int s, int a, int r, float mv, float po, float st, float rg, float arc,
            SwingMode sw, float from, float to, float step = 0, float kn = 0, float la = 0, bool heavy = false,
            string ono = null, bool imp = false, bool wall = false, int ticks = 0, float pull = 0, float dash = 0) =>
            new ActionSpec
            {
                Key = key, Startup = s, Active = a, Recovery = r, MotionValue = mv, Posture = po, Hitstop = st,
                Range = rg, Arc = arc, Swing = sw, SwingFrom = from, SwingTo = to, Step = step, Knockback = kn,
                Launch = la, Heavy = heavy, Onomatopoeia = ono, ImpactFrame = imp, WallBounce = wall,
                MultiHits = ticks, Pull = pull, Dash = dash,
            };

        static EnemySpec E(string key, string name, int hp, float po, float spd, float r, float h, EnemyBrain brain,
            float mass = 1, bool guard = false, bool elite = false, bool boss = false, bool sa = false) =>
            new EnemySpec
            {
                Key = key, Name = name, Hp = hp, Posture = po, Speed = spd, Radius = r, Height = h, Brain = brain,
                Mass = mass, FrontGuard = guard, Elite = elite, Boss = boss, SuperArmor = sa,
            };

        public void Add(ActionSpec a) => Actions[a.Key] = a;
        public void Add(EnemySpec e) => Enemies[e.Key] = e;

        /// <summary>Contenu de la vertical slice : Lame Écarlate, forêt de brume, 3 vagues, Mère-Ronces.</summary>
        public static SliceContent Default()
        {
            var c = new SliceContent();
            const SwingMode H = SwingMode.Horizontal, V = SwingMode.Vertical, Sp = SwingMode.Spin;
            const float T = SimMath.Tau;

            // Combo de base. A5 bis remplace A5 si le joueur marque une pause de plus de 0,3 s après A4.
            c.Add(A("a1", 8, 4, 14, .8f, 8, .04f, 2.7f, 2.6f, H, 1.7f, -1.6f, step: .5f));
            c.Add(A("a2", 9, 4, 14, .85f, 8, .04f, 2.7f, 2.6f, H, -1.7f, 1.6f, step: .5f));
            c.Add(A("a3", 10, 5, 16, .95f, 14, .055f, 2.4f, 1.9f, H, .9f, -.7f, step: 1.1f, kn: 4));
            c.Add(A("a4", 12, 5, 18, 1.1f, 16, .06f, 2.7f, 2.4f, V, .9f, -1.6f, step: .4f, la: 9));
            c.Add(A("a5", 14, 6, 24, 1.6f, 30, .09f, 3.3f, 2.8f, V, -1.7f, .95f, step: .9f, kn: 13, heavy: true, ono: "ZAN!", imp: true, wall: true));
            c.Add(A("a5b", 18, 14, 26, .45f, 6, .05f, 3.3f, 7f, Sp, 0, T * 2, ticks: 4, pull: 5));
            c.Add(A("a6", 12, 8, 24, 2.2f, 35, .1f, 4.8f, 3.6f, H, 2.3f, -2.3f, step: 1.2f, kn: 10, heavy: true, ono: "DOGOOM!", imp: true, wall: true));
            // Compétences.
            c.Add(A("fente", 10, 11, 14, 1.8f, 20, .06f, 1.8f, 7f, H, .25f, -.25f, dash: 6));
            c.Add(A("tourb", 8, 36, 14, .5f, 5, .035f, 4f, 7f, Sp, 0, T * 3, ticks: 5, pull: 6));
            c.Add(A("mont", 10, 6, 40, 1.4f, 18, .06f, 2.9f, 2.6f, V, .9f, -1.6f, la: 10));
            c.Add(A("coup", 6, 6, 22, 2.5f, 40, .09f, 3.6f, 3.2f, V, -1.8f, .95f, kn: 6, heavy: true, imp: true));
            // Contre-attaque automatique après une esquive parfaite.
            c.Add(A("counter", 4, 6, 12, 3f, 30, .09f, 3.4f, 3.6f, H, 2.1f, -2.1f, kn: 9, heavy: true, ono: "ZAN!", imp: true));

            c.Add(E("rodeur", "Rôdeur de brume", 168, 40, 5.2f, .55f, 1.2f, EnemyBrain.Rodeur));
            c.Add(E("champi", "Champispore", 120, 40, 1.5f, .5f, 1f, EnemyBrain.Champi));
            c.Add(E("gardien", "Gardien d'écorce", 400, 120, 1.7f, .85f, 2.6f, EnemyBrain.Gardien, mass: 3, guard: true));
            c.Add(E("chasseur", "Chasseur sans visage", 1200, 150, 4.4f, .55f, 2.4f, EnemyBrain.Chasseur, elite: true));
            c.Add(E("reine", "Mère-Ronces", 9000, 600, 1.6f, 1.5f, 5f, EnemyBrain.Reine, mass: 99, boss: true));
            c.Add(E("ombre", "Reflet de la Reine", 380, 80, 1.8f, 1.5f, 5f, EnemyBrain.Ombre, mass: 99, sa: true));

            c.Waves.Add(new WaveSpec { Title = "Vague 1", Subtitle = "Les Rôdeurs de brume chassent en meute", Spawns = new[] { ("rodeur", 5) } });
            c.Waves.Add(new WaveSpec { Title = "Vague 2", Subtitle = "Frappe les Champispores, puis écarte-toi", Spawns = new[] { ("rodeur", 4), ("champi", 3) } });
            c.Waves.Add(new WaveSpec { Title = "Vague 3", Subtitle = "Le Chasseur sans visage feinte avant de frapper", Spawns = new[] { ("gardien", 2), ("rodeur", 3), ("chasseur", 1) } });
            return c;
        }
    }
}
