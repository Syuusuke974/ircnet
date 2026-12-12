using System.Collections.Generic;
using Ashveil.Data;
using Ashveil.Logic.Sim;
using UnityEditor;
using UnityEngine;

namespace Ashveil.Editor
{
    /// <summary>
    /// Écrit le contenu du prototype (SliceContent.Default) en ScriptableObjects sous Content/Slice :
    /// une action par coup, un monstre par type, quatre compétences, la classe Lame Écarlate et la
    /// rencontre de la forêt de brume. Ensuite, on règle le combat dans l'inspecteur, sans code.
    /// </summary>
    public static class SliceContentExporter
    {
        public const string Root = "Assets/_Ashveil/Content/Slice";
        const int Level = 10;

        static readonly Dictionary<string, string> ActionNames = new Dictionary<string, string>
        {
            ["a1"] = "Combo 1", ["a2"] = "Combo 2", ["a3"] = "Combo 3", ["a4"] = "Combo 4 (lanceur)",
            ["a5"] = "Combo 5 (ZAN)", ["a5b"] = "Combo 5 bis (tournoiement)", ["a6"] = "Combo 6 (Éveil)",
            ["fente"] = "Fente", ["tourb"] = "Tourbillon", ["mont"] = "Lanceur", ["coup"] = "Couperet",
            ["counter"] = "Riposte",
        };

        [MenuItem("Ashveil/Vertical slice/Réexporter le contenu du prototype (écrase les réglages)")]
        static void ExportOverwrite()
        {
            if (!EditorUtility.DisplayDialog("Réexporter le contenu",
                    $"Les assets de {Root} vont reprendre les valeurs du prototype. Les réglages faits dans l'inspecteur seront perdus.",
                    "Réexporter", "Annuler"))
                return;
            Export(overwrite: true);
        }

        /// <summary>Crée les assets manquants ; avec <paramref name="overwrite"/>, remet aussi les existants aux valeurs du prototype.</summary>
        public static (ClassDef cls, EncounterDef enc) Export(bool overwrite)
        {
            var c = SliceContent.Default();
            Folder(Root);
            Folder(Root + "/Actions");
            Folder(Root + "/Monsters");
            Folder(Root + "/Skills");

            var actions = new Dictionary<string, ActionDef>();
            foreach (var kv in c.Actions)
            {
                var def = Load<ActionDef>($"{Root}/Actions/Action_{kv.Key}.asset", overwrite, out bool fill);
                if (fill)
                {
                    ContentFromDefs.ToDef(kv.Value, def);
                    def.EditorSetIdentity("lame." + kv.Key, ActionNames.TryGetValue(kv.Key, out var n) ? n : kv.Key);
                    EditorUtility.SetDirty(def);
                }
                actions[kv.Key] = def;
            }

            var monsters = new Dictionary<string, MonsterDef>();
            foreach (var kv in c.Enemies)
            {
                var def = Load<MonsterDef>($"{Root}/Monsters/Monster_{kv.Key}.asset", overwrite, out bool fill);
                if (fill)
                {
                    ContentFromDefs.ToDef(kv.Value, def, Level);
                    def.EditorSetIdentity(kv.Key, kv.Value.Name);
                    EditorUtility.SetDirty(def);
                }
                monsters[kv.Key] = def;
            }

            var skills = new SkillDef[4];
            for (int i = 0; i < 4; i++)
            {
                string key = c.SkillKeys[i];
                var def = Load<SkillDef>($"{Root}/Skills/Skill_{key}.asset", overwrite, out bool fill);
                if (fill)
                {
                    def.steps = new[] { actions[key] };
                    def.cooldownFrames = Mathf.RoundToInt(c.SkillCooldowns[i] * 60);
                    def.targeting = Targeting.Auto;
                    if (key == "coup")
                    {
                        def.chargeLevelFrames = new[] { 24, 48, 72 };
                        def.chargeMultipliers = new[] { 1f, 1.6f, 2.4f };
                    }
                    def.EditorSetIdentity("lame." + key, ActionNames[key]);
                    EditorUtility.SetDirty(def);
                }
                skills[i] = def;
            }

            var cls = Load<ClassDef>($"{Root}/Class_LameEcarlate.asset", overwrite, out bool fillClass);
            if (fillClass)
            {
                cls.combo = new[] { actions["a1"], actions["a2"], actions["a3"], actions["a4"], actions["a5"] };
                cls.comboFinisherDelayed = actions["a5b"];
                cls.eveilExtraHit = actions["a6"];
                cls.counter = actions["counter"];
                cls.skills = skills;
                cls.dodgeCharges = 2;
                cls.eveilDurationFrames = 900;
                cls.EditorSetIdentity("lame", "Lame Écarlate");
                EditorUtility.SetDirty(cls);
            }

            var enc = Load<EncounterDef>($"{Root}/Encounter_ForetDeBrume.asset", overwrite, out bool fillEnc);
            if (fillEnc)
            {
                enc.monsterLevel = Level;
                var waves = new List<Wave>();
                foreach (var w in c.Waves)
                {
                    var spawns = new List<SpawnEntry>();
                    foreach (var (key, count) in w.Spawns) spawns.Add(new SpawnEntry { monster = monsters[key], count = count });
                    waves.Add(new Wave { name = w.Title, subtitle = w.Subtitle, spawns = spawns.ToArray() });
                }
                enc.waves = waves.ToArray();
                enc.boss = monsters[c.BossKey];
                enc.bossSummon = monsters[c.BossSummonKey];
                enc.bossDecoy = monsters[c.BossDecoyKey];
                enc.arenaRadius = c.ArenaRadius;
                enc.arenaRadiusPhase2 = c.ArenaRadiusPhase2;
                enc.EditorSetIdentity("foret.brume", "Forêt de brume");
                EditorUtility.SetDirty(enc);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return (cls, enc);
        }

        static T Load<T>(string path, bool overwrite, out bool fill) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) { fill = overwrite; return a; }
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            fill = true;
            return a;
        }

        public static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            Folder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
