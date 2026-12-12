using System.Collections.Generic;
using Ashveil.View.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ashveil.Editor
{
    /// <summary>
    /// Crée la scène Sandbox_Combat en un clic : caméra, lune, bac à sable relié au contenu exporté
    /// et aux shaders. La scène est ajoutée en tête des scènes du build (le combat se lance au démarrage).
    /// </summary>
    public static class SandboxSceneBuilder
    {
        public const string ScenePath = "Assets/_Ashveil/Scenes/Sandbox_Combat.unity";
        const string ToonPath = "Assets/_Ashveil/Art/Shaders/AshveilToon.shader";
        const string FxPath = "Assets/_Ashveil/Art/Shaders/AshveilFx.shader";

        [MenuItem("Ashveil/Vertical slice/Créer la scène Sandbox_Combat", priority = 0)]
        public static void Create()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var (cls, enc) = SliceContentExporter.Export(overwrite: false);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.08f, .11f, .19f);
            cam.fieldOfView = 40;
            camGo.transform.position = new Vector3(0, 13.5f, -16.5f);
            camGo.transform.LookAt(new Vector3(0, 1, -5));

            // Les shaders ASHVEIL ignorent les lumières Unity (lumière globale posée par la View) ;
            // celle-ci sert au repli sur un shader standard.
            var moon = new GameObject("Lune").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(.86f, .91f, 1f);
            moon.intensity = 1.1f;
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.Euler(50, 140, 0);

            var go = new GameObject("CombatSandbox");
            var sandbox = go.AddComponent<CombatSandbox>();
            var so = new SerializedObject(sandbox);
            so.FindProperty("classDef").objectReferenceValue = cls;
            so.FindProperty("encounter").objectReferenceValue = enc;
            so.FindProperty("toonShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(ToonPath);
            so.FindProperty("fxShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(FxPath);
            so.FindProperty("sceneCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();

            SliceContentExporter.Folder("Assets/_Ashveil/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild(ScenePath);
            Selection.activeGameObject = go;
            Debug.Log($"Ashveil : scène {ScenePath} créée. Lancer Play, puis « Combattre ». Contenu réglable dans {SliceContentExporter.Root}.");
        }

        [MenuItem("Ashveil/Vertical slice/Jouer le combat", priority = 1)]
        public static void Play()
        {
            if (EditorApplication.isPlaying) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Create();
            else
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            EditorApplication.isPlaying = true;
        }

        static void AddToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
