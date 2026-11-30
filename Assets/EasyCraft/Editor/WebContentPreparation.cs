using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EasyCraft.Editor
{
    /// <summary>Web StreamingAssets are URLs, not regular files. Bake a local resource snapshot before Web builds.</summary>
    public sealed class WebContentPreparation : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.WebGL)
                Prepare();
        }

        [MenuItem("EasyCraft/Prepare Web Content")]
        public static void Prepare()
        {
            string source = Path.Combine(Application.streamingAssetsPath, "EasyCraft");
            const string destination = "Assets/EasyCraft/Resources/EasyCraftContent";
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source, "*.json"))
                Copy(file, Path.Combine(destination, Path.GetFileName(file)));
            string atlas = Path.Combine(source, "atlas_8x8.png");
            if (File.Exists(atlas))
                Copy(atlas, Path.Combine(destination, "atlas_8x8.png"));
            AssetDatabase.Refresh();
            var importer =
                AssetImporter.GetAtPath(destination + "/atlas_8x8.png") as TextureImporter;
            if (
                importer
                && (
                    !importer.isReadable
                    || importer.mipmapEnabled
                    || importer.filterMode != FilterMode.Point
                    || importer.textureCompression != TextureImporterCompression.Uncompressed
                )
            )
            {
                importer.isReadable = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            Debug.Log(
                "EasyCraft Web content snapshot prepared. Source JSON remains in StreamingAssets/EasyCraft."
            );
        }

        static void Copy(string source, string destination)
        {
            var bytes = File.ReadAllBytes(source);
            if (!File.Exists(destination) || !bytes.SequenceEqual(File.ReadAllBytes(destination)))
                File.WriteAllBytes(destination, bytes);
        }
    }
}
