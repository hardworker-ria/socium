using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Socium.Editor
{
    public static class Demo
    {
        const string Original = "Assets/Socium/Scenes/Yard.unity";
        const string Root = "Assets/Socium/Generated";
        const string AutoScene = Root+"/Demo.unity";
        const string RendererPath = Root+"/Renderer.asset";
        const string PipelinePath = Root+"/YardURP.asset";

        [InitializeOnLoadMethod]
        static void PrepareEditor()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
                if (!GraphicsSettings.defaultRenderPipeline) Pipeline();
                // Preserve manually opened scenes. Empty editor sessions play the shipped yard.
                var current = SceneManager.GetActiveScene();
                if (current.isDirty || !string.IsNullOrEmpty(current.path)) return;
                var scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Original);
                if (scene) EditorSceneManager.playModeStartScene=scene;
            };
        }

        static void Pipeline()
        {
            if(!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets/Socium","Generated");
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if(!pipeline)
            {
                var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if(!renderer)
                {
                    renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer,RendererPath);
                }
                pipeline=UniversalRenderPipelineAsset.Create(renderer);
                pipeline.shadowDistance=75;
                pipeline.mainLightShadowmapResolution=2048;
                pipeline.msaaSampleCount=4;
                var settings=new SerializedObject(pipeline);
                var soft=settings.FindProperty("m_SoftShadowsSupported");
                if(soft!=null) soft.boolValue=true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(pipeline,PipelinePath);
            }
            if(!GraphicsSettings.defaultRenderPipeline) GraphicsSettings.defaultRenderPipeline=pipeline;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("SOCIUM/Generate Demo")]
        public static void Generate()
        {
            Pipeline();
            string folder=Root+"/Models";
            if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Root,"Models");
            string matPath=Root+"/Yard.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!mat)
            {
                mat=new Material(Resources.Load<Shader>("YardLit")) { enableInstancing=true };
                AssetDatabase.CreateAsset(mat,matPath);
            }
            foreach(var pair in MeshLibrary.Create())
            {
                string file=folder+"/"+pair.Key;
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(file+".asset");
                if(!mesh)
                {
                    mesh=pair.Value;
                    AssetDatabase.CreateAsset(mesh,file+".asset");
                }
                else
                {
                    EditorUtility.CopySerialized(pair.Value,mesh);
                    EditorUtility.SetDirty(mesh);
                    UnityEngine.Object.DestroyImmediate(pair.Value);
                }
                if(File.Exists(file+".prefab")) continue;
                var obj=new GameObject(pair.Key);
                try
                {
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                    obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
                    if(pair.Key=="Door" || pair.Key=="Table" || pair.Key=="Bed" || pair.Key=="Wall" || pair.Key=="Apple")
                    {
                        var volume=obj.AddComponent<BoxCollider>();
                        volume.center=mesh.bounds.center;
                        volume.size=mesh.bounds.size;
                    }
                    if(!PrefabUtility.SaveAsPrefabAsset(obj,file+".prefab")) throw new IOException(file);
                }
                finally { UnityEngine.Object.DestroyImmediate(obj); }
            }
            // Only create a missing demo. Regeneration never overwrites a manually edited scene.
            if(!File.Exists(AutoScene))
            {
                var previous=SceneManager.GetActiveScene();
                var demo=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                try
                {
                    SceneManager.SetActiveScene(demo);
                    new GameObject("Двор",typeof(YardPlayer));
                    if(!EditorSceneManager.SaveScene(demo,AutoScene)) throw new IOException(AutoScene);
                }
                finally
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(demo,true);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("SOCIUM · "+AutoScene);
        }

        [MenuItem("SOCIUM/Build Windows x64")]
        public static void BuildWindows()
        {
            Generate();
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Нужен Windows Build Support (Mono)");
            string destination="Builds/Windows/Socium.exe";
            Directory.CreateDirectory("Builds/Windows");
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{Original}, locationPathName=destination,
                target=BuildTarget.StandaloneWindows64, options=BuildOptions.StrictMode });
            if(result.summary.result!=BuildResult.Succeeded || !File.Exists(destination)
                || !File.Exists("Builds/Windows/UnityPlayer.dll") || !Directory.Exists("Builds/Windows/Socium_Data"))
                throw new InvalidOperationException("Сборка Windows не прошла проверку");
            Directory.CreateDirectory("Builds/Windows/Licenses");
            foreach(string path in Directory.EnumerateFiles("Docs/Licenses","*.txt"))
                File.Copy(path,"Builds/Windows/Licenses/"+Path.GetFileName(path),true);
        }
    }
}
