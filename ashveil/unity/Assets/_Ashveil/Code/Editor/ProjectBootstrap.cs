using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ashveil.Editor
{
    /// <summary>
    /// Prépare le projet à son ouverture dans Unity, sans aucune manipulation :
    /// 1. crée et active un pipeline URP s'il n'y en a pas (le projet est livré sans ProjectSettings générés) ;
    /// 2. exporte le contenu du prototype en assets s'il manque ;
    /// 3. crée la scène Sandbox_Combat si elle manque et l'ouvre à la place de la scène vide de départ.
    /// Chaque étape ne fait rien si son résultat existe déjà : le script est sans effet sur un projet configuré.
    /// </summary>
    [InitializeOnLoad]
    static class ProjectBootstrap
    {
        const string SettingsDir = "Assets/_Ashveil/Settings";
        const string PipelinePath = SettingsDir + "/Ashveil_URP.asset";
        const string RendererPath = SettingsDir + "/Ashveil_URP_Renderer.asset";

        static ProjectBootstrap() => EditorApplication.delayCall += Run;

        static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Run; // réessaie quand l'éditeur est au repos
                return;
            }

            EnsurePipeline();

            var classPath = SliceContentExporter.Root + "/Class_LameEcarlate.asset";
            if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(classPath) == null)
                SliceContentExporter.Export(overwrite: false);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SandboxSceneBuilder.ScenePath) == null)
            {
                // Ne remplace que la scène vide d'un projet neuf, jamais un travail en cours.
                if (!StartingSceneIsEmpty()) return;
                SandboxSceneBuilder.Create();
                Debug.Log("Ashveil : projet prêt. Appuie sur Play, puis « Combattre » (ou menu Ashveil → Vertical slice → Jouer le combat).");
            }
            else if (!Application.isBatchMode && StartingSceneIsEmpty())
            {
                EditorSceneManager.OpenScene(SandboxSceneBuilder.ScenePath);
            }
        }

        static bool StartingSceneIsEmpty()
        {
            if (Application.isBatchMode || EditorSceneManager.sceneCount != 1) return false;
            var s = EditorSceneManager.GetActiveScene();
            return string.IsNullOrEmpty(s.path) && !s.isDirty;
        }

        static void EnsurePipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline != null) return;

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (asset == null)
            {
                SliceContentExporter.Folder(SettingsDir);
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }
                asset = UniversalRenderPipelineAsset.Create(renderer);
                // Réglages mobiles : le jeu n'utilise ni ombres temps réel ni HDR (éclairage toon global).
                asset.shadowDistance = 0;
                asset.renderScale = 1;
                asset.supportsHDR = false;
                AssetDatabase.CreateAsset(asset, PipelinePath);
                AssetDatabase.SaveAssets();
            }

            GraphicsSettings.defaultRenderPipeline = asset;
            // Les niveaux de qualité sans pipeline propre héritent de celui par défaut.
            QualitySettings.renderPipeline = null;
            Debug.Log($"Ashveil : pipeline URP activé ({PipelinePath}).");
        }
    }
}
