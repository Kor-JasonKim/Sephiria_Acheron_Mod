using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildWaveBundle
{
    public static void Build()
    {
        const string shaderPath = "Assets/AcheronUltimateWave.shader";
        const string bundleName = "acheron_ultimate_wave.bundle";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
        if (shader == null || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Wave shader import failed. Check Editor log.");
        // A shader-only archive produced by the previous build contains class 48
        // but no AssetBundle object (class 142). Add a real material asset.
        const string materialPath = "Assets/AcheronUltimateWave.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        else
        {
            material.shader = shader;
            EditorUtility.SetDirty(material);
        }
        AssetDatabase.SaveAssets();
        string temp = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaveBundle"));
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        var build = new AssetBundleBuild
        {
            assetBundleName = bundleName,
            assetNames = new[] { shaderPath, materialPath },
            addressableNames = new[] { "acheron_wave_shader", "acheron_wave_material" }
        };
        var manifest = BuildPipeline.BuildAssetBundles(temp, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle | BuildAssetBundleOptions.StrictMode,
            BuildTarget.StandaloneWindows64);
        if (manifest == null || !File.Exists(Path.Combine(temp, bundleName)))
            throw new InvalidOperationException("AssetBundle build failed.");
        string bundlePath = Path.Combine(temp, bundleName);
        // Fail before publishing if the native AssetBundle API cannot open it.
        var loaded = AssetBundle.LoadFromFile(bundlePath);
        if (loaded == null)
            throw new InvalidOperationException("Built archive cannot be opened by AssetBundle.LoadFromFile. See Editor log.");
        try
        {
            Debug.Log("[AcheronWaveBuild] Assets: " + string.Join(", ", loaded.GetAllAssetNames()));
            var loadedShader = loaded.LoadAsset<Shader>("acheron_wave_shader");
            var loadedMaterial = loaded.LoadAsset<Material>("acheron_wave_material");
            if (loadedShader == null || loadedMaterial == null || loadedMaterial.shader != loadedShader)
                throw new InvalidOperationException("AssetBundle validation failed: shader/material missing or mismatched.");
            if (!loadedMaterial.HasProperty("_Shatter") || !loadedMaterial.HasProperty("_Impact")
                || !loadedMaterial.HasProperty("_Burst") || !loadedMaterial.HasProperty("_FractureCenter"))
                throw new InvalidOperationException("Phase 9 shader properties missing; refusing to publish stale bundle.");
            Debug.Log("[AcheronWaveBuild] Verified | Phase 9 shatter | Shader: " + loadedShader.name + " | Material: " + loadedMaterial.name);
        }
        finally { loaded.Unload(true); }
        string output = Environment.GetEnvironmentVariable("ACHERON_WAVE_OUTPUT");
        if (string.IsNullOrEmpty(output))
            throw new InvalidOperationException("ACHERON_WAVE_OUTPUT is not configured. Use build-ultimate-wave.ps1.");
        Directory.CreateDirectory(output);
        File.Copy(Path.Combine(temp, bundleName), Path.Combine(output, bundleName), true);
        Debug.Log("[AcheronWaveBuild] Created " + Path.Combine(output, bundleName));
    }
}
