using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Shaders;
using UnityEngine;
using UnityEngine.Rendering;

namespace Prototype.Editor.Experiments
{
    /// <summary>
    /// One-off experiment: how Unity 6000.6 handles a shader keyword tested with <c>if (KEYWORD)</c> or <c>#ifdef</c>,
    /// as a normal variant keyword and with a Shader Build Settings override to dynamic branching.
    /// Run from the command line (Editor closed, graphics device needed):
    /// <c>-batchmode -executeMethod Prototype.Editor.Experiments.ShaderBranchingExperiment.Run</c>.
    /// Changes the project's Shader Build Settings during the run and restores them at the end. Writes
    /// <c>Logs/ShaderBranchingExperiment.txt</c>.
    /// </summary>
    internal static class ShaderBranchingExperiment
    {
        private const string Folder = "Assets/Prototype/Editor/Experiments/";
        private const string IfShaderPath = Folder + "BranchIf.shader";
        private const string PreprocessorShaderPath = Folder + "BranchPreprocessor.shader";
        private const string FeatureKeyword = "SCATTER_EXP_FEATURE";
        private const string ReportPath = "Logs/ShaderBranchingExperiment.txt";

        public static void Run()
        {
            var report = new StringBuilder();
            int exitCode = 0;
            bool asyncBefore = ShaderUtil.allowAsyncCompilation;
            ShaderBuildSettings original = EditorGraphicsSettings.GetShaderBuildSettings();
            ShaderBuildSettings.KeywordDeclarationOverride[] originalOverrides = original.GetKeywordDeclarationOverridesCopy();
            try
            {
                // Compile variants when they are used, not in the background: the draws must use the real shader.
                ShaderUtil.allowAsyncCompilation = false;
                report.AppendLine("Unity " + Application.unityVersion + ", " + SystemInfo.graphicsDeviceType);
                report.AppendLine("Existing keyword overrides: " + originalOverrides.Length);

                report.AppendLine();
                report.AppendLine("== 1. No override (keywords are variants) ==");
                Reimport();
                Describe(report, IfShaderPath, FeatureKeyword);
                Describe(report, PreprocessorShaderPath, FeatureKeyword);

                report.AppendLine();
                report.AppendLine("== 2. Override: " + FeatureKeyword + " -> SingleVariantWithDynamicBranching ==");
                var dynamicOverride = new ShaderBuildSettings.KeywordDeclarationOverride
                {
                    keywords = new[]
                    {
                        new ShaderBuildSettings.KeywordOverrideInfo("_", true),
                        new ShaderBuildSettings.KeywordOverrideInfo(FeatureKeyword, true),
                    },
                    variantGenerationMode = ShaderBuildSettings.ShaderVariantGenerationMode.SingleVariantWithDynamicBranching,
                };
                bool valid = dynamicOverride.IsValid(out string validationErrors);
                report.AppendLine("Override valid: " + valid + (string.IsNullOrEmpty(validationErrors) ? string.Empty : " (" + validationErrors + ")"));

                ShaderBuildSettings changed = original;
                var overrides = new ShaderBuildSettings.KeywordDeclarationOverride[originalOverrides.Length + 1];
                Array.Copy(originalOverrides, overrides, originalOverrides.Length);
                overrides[originalOverrides.Length] = dynamicOverride;
                changed.KeywordDeclarationOverrides = overrides;
                EditorGraphicsSettings.SetShaderBuildSettings(changed);
                Reimport();
                Describe(report, IfShaderPath, FeatureKeyword);
                Describe(report, PreprocessorShaderPath, FeatureKeyword);
            }
            catch (Exception exception)
            {
                report.AppendLine("EXCEPTION: " + exception);
                exitCode = 1;
            }
            finally
            {
                ShaderBuildSettings restored = original;
                restored.KeywordDeclarationOverrides = originalOverrides;
                EditorGraphicsSettings.SetShaderBuildSettings(restored);
                Reimport();
                ShaderUtil.allowAsyncCompilation = asyncBefore;
                report.AppendLine();
                report.AppendLine("Settings restored: " + EditorGraphicsSettings.GetShaderBuildSettings().GetKeywordDeclarationOverridesCopy().Length + " overrides");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, report.ToString());
            Debug.Log("ShaderBranchingExperiment report:\n" + report);
            EditorApplication.Exit(exitCode);
        }

        private static void Reimport()
        {
            AssetDatabase.ImportAsset(IfShaderPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(PreprocessorShaderPath, ImportAssetOptions.ForceUpdate);
        }

        private static void Describe(StringBuilder report, string path, string keywordName)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            report.AppendLine("-- " + Path.GetFileName(path));
            if (shader == null)
            {
                report.AppendLine("   not loaded");
                return;
            }

            var keyword = new LocalKeyword(shader, keywordName);
            report.AppendLine("   keyword valid " + keyword.isValid + ", dynamic " + keyword.isDynamic + ", type " + keyword.type);
            Color off = Render(shader, keyword, false);
            Color on = Render(shader, keyword, true);
            report.AppendLine("   keyword off: " + Describe(off) + "   keyword on: " + Describe(on));
            report.AppendLine("   has error " + ShaderUtil.ShaderHasError(shader));
            ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader);
            for (int i = 0; i < messages.Length; i++)
            {
                report.AppendLine("   message: " + messages[i].severity + " " + messages[i].message + " (" + messages[i].platform + ")");
            }
        }

        private static string Describe(Color colour)
        {
            if (colour.b > 0.5f)
            {
                return "not drawn (clear colour)";
            }

            return "fragment " + (colour.r > 0.5f ? "ON" : "off") + ", vertex " + (colour.g > 0.5f ? "ON" : "off");
        }

        private static Color Render(Shader shader, LocalKeyword keyword, bool enabled)
        {
            var material = new Material(shader) { hideFlags = HideFlags.DontSave };
            if (keyword.isValid)
            {
                material.SetKeyword(keyword, enabled);
            }

            RenderTexture target = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGB32);
            var cmd = new CommandBuffer { name = "Shader Branching Experiment" };
            cmd.SetRenderTarget(target);
            cmd.ClearRenderTarget(true, true, Color.blue);
            cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(cmd);

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            Color colour = texture.GetPixel(1, 1);

            cmd.Release();
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(material);
            return colour;
        }
    }
}
