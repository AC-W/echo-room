using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Unity.exe -batchmode -quit -projectPath <proj> -executeMethod BuildEcho.Build -logFile build.log
public static class BuildEcho
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    static void EnsureMaterial(string path, string shaderName)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var shader = Shader.Find(shaderName);
        if (shader == null) throw new System.Exception("Shader not found: " + shaderName);
        AssetDatabase.CreateAsset(new Material(shader), path);
    }

    public static void Build()
    {
        // Materials in Resources so the custom shaders always ship with the player
        Directory.CreateDirectory("Assets/Resources");
        EnsureMaterial("Assets/Resources/EchoSurface.mat", "Echo/Surface");
        EnsureMaterial("Assets/Resources/EchoParticle.mat", "Echo/Particle");
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.companyName = "Demo";
        PlayerSettings.productName = "Echo Room";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution = true;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Build/EchoRoom.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });

        Debug.Log($"[BuildEcho] Result: {report.summary.result}, errors: {report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
