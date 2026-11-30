using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EasyCraft.Editor
{
    public static class EasyCraftSetup
    {
        const string ScenePath = "Assets/EasyCraft/Scenes/EasyCraft.unity";

        [MenuItem("EasyCraft/Validate Content")]
        public static void ValidateContent()
        {
            var c = ContentRegistry.Load();
            Debug.Log(
                $"EasyCraft: valid — {c.Blocks.Count} blocks, {c.Items.Count} items, {c.Mobs.Count} mobs, {c.Biomes.Length} biomes, {c.Recipes.Length} recipes."
            );
        }

        [MenuItem("EasyCraft/Rebuild Atlas")]
        public static void RebuildAtlas()
        {
            var atlas = AtlasBuilder.Build(ContentRegistry.Load().Atlas);
            string path = "Assets/StreamingAssets/EasyCraft/atlas_8x8.png";
            File.WriteAllBytes(path, atlas.EncodeToPNG());
            Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(path);
            // StreamingAssets are copied as raw files. Texture settings are applied by the runtime loader.
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            Debug.Log("EasyCraft atlas: " + path);
        }

        [MenuItem("EasyCraft/Create or Open Demo Scene")]
        public static void CreateScene()
        {
            if (Application.isPlaying)
                throw new System.InvalidOperationException("Stop Play mode first");
            ValidateContent();
            RebuildAtlas();
            EnsureFont();
            if (File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }
            // Preserve any user changes in the existing scene before creating our separate scene.
            var previous = SceneManager.GetActiveScene();
            if (previous.isDirty && !string.IsNullOrEmpty(previous.path))
                EditorSceneManager.SaveScene(previous);
            Directory.CreateDirectory("Assets/EasyCraft/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("EasyCraft").AddComponent<EasyCraftGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath))
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("EasyCraft scene ready. Press Play.");
        }

        static void EnsureFont()
        {
            if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
                AssetDatabase.Refresh();
            }
            if (!Resources.Load<TMP_FontAsset>("EasyCraftFont"))
                RebuildGameFont();
        }

        [MenuItem("EasyCraft/Rebuild Game Font")]
        public static void RebuildGameFont()
        {
            if (Application.isPlaying)
                throw new System.InvalidOperationException("Stop Play mode first");
            const string path = "Assets/EasyCraft/Resources/EasyCraftFont.asset";
            const string sourcePath = "Assets/EasyCraft/Art/Fonts/Galmuri11.ttf";
            var source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (!source)
                throw new FileNotFoundException("Game font source not imported", sourcePath);

            string latin = new string(
                Enumerable.Range(32, 95).Select(code => (char)code).ToArray()
            );
            string cyrillic =
                new string(Enumerable.Range(0x410, 64).Select(code => (char)code).ToArray()) + "Ёё";
            const string turkish = "ÇçĞğİıÖöŞşÜüÂâÎîÛû";
            const string symbols = " «»“”‹›·×…–—−№↑↓←→";
            var font = TMP_FontAsset.CreateFontAsset(
                source,
                70,
                7,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                false
            );
            if (!font)
                throw new System.InvalidOperationException(
                    "Could not generate Galmuri11 font atlas"
                );
            font.name = "EasyCraftFont";
            if (!font.TryAddCharacters(latin + cyrillic + turkish, out string missing))
            {
                foreach (var texture in font.atlasTextures)
                    Object.DestroyImmediate(texture);
                Object.DestroyImmediate(font.material);
                Object.DestroyImmediate(font);
                throw new System.InvalidOperationException("Game font glyphs missing: " + missing);
            }
            font.TryAddCharacters(symbols, out _);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            var fallback = TMP_Settings.defaultFontAsset;
            if (fallback)
                font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>
                {
                    fallback,
                };
            font.atlasTexture.name = "Galmuri11 SDF Atlas";
            font.material.name = "Galmuri11 SDF Material";

            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            var oldSubAssets = existing
                ? AssetDatabase
                    .LoadAllAssetsAtPath(path)
                    .Where(asset => asset != existing)
                    .ToArray()
                : System.Array.Empty<Object>();
            if (!existing)
                AssetDatabase.CreateAsset(font, path);
            var target = existing ? existing : font;
            AssetDatabase.AddObjectToAsset(font.atlasTexture, target);
            AssetDatabase.AddObjectToAsset(font.material, target);
            if (existing)
            {
                EditorUtility.CopySerialized(font, existing);
                Object.DestroyImmediate(font);
                foreach (var asset in oldSubAssets)
                    Object.DestroyImmediate(asset, true);
                existing.ReadFontAssetDefinition();
            }
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("EasyCraft/Run Core Checks")]
        public static void RunChecks() => CoreChecks.Run();
    }
}
