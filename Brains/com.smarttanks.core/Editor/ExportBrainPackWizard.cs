using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Behavior;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace SmartTanks.Editor
{
    /// <summary>
    /// SmartTanks > Export Brains As Package. Select brain graph assets (or a folder of them) in the Project window,
    /// then this writes a UPM package whose Resources/Brains folder holds them. Import that package into any project
    /// that has SmartTanks Core and its brains appear in the Game Manager's brain dropdowns.
    /// </summary>
    public sealed class ExportBrainPackWizard : ScriptableWizard
    {
        public string displayName = "My Brain Pack";
        [Tooltip("Lowercase reverse-domain id, e.g. com.yourname.smarttanks.brains.mypack")]
        public string packageName = "com.example.smarttanks.brains.mypack";
        public string version = "1.0.0";
        public string coreVersion = "1.0.0";
        public bool alsoCreateTarball = true;

        private List<string> _assetPaths = new List<string>();

        [MenuItem("SmartTanks/Export Brains As Package...")]
        private static void Open()
        {
            var paths = SelectedBrainAssetPaths();
            if (paths.Count == 0)
            {
                EditorUtility.DisplayDialog("Export Brains", "Select one or more brain graph assets (or a folder of them) in the Project window first.", "OK");
                return;
            }
            var wizard = DisplayWizard<ExportBrainPackWizard>("Export Brains As Package", "Export");
            wizard._assetPaths = paths;
            wizard.helpString = "Brains to export: " + string.Join(", ", paths.Select(Path.GetFileNameWithoutExtension));
        }

        private void OnWizardUpdate()
        {
            isValid = System.Text.RegularExpressions.Regex.IsMatch(packageName ?? "", @"^[a-z0-9][a-z0-9\-_]*(\.[a-z0-9][a-z0-9\-_]*)+$")
                      && !string.IsNullOrWhiteSpace(version);
            errorString = isValid ? "" : "Package name must be lowercase with dots, like com.yourname.brains.mypack.";
        }

        private void OnWizardCreate()
        {
            string parent = EditorUtility.SaveFolderPanel("Choose where to create the package folder", "", "");
            if (string.IsNullOrEmpty(parent)) return;
            string root = Path.Combine(parent, packageName);
            if (Directory.Exists(root) && !EditorUtility.DisplayDialog("Export Brains", root + " already exists. Replace it?", "Replace", "Cancel")) return;
            if (Directory.Exists(root)) Directory.Delete(root, true);

            string brainDir = Path.Combine(root, "Resources", "Brains");
            Directory.CreateDirectory(brainDir);
            WriteFolderMeta(Path.Combine(root, "Resources"));
            WriteFolderMeta(brainDir);

            foreach (string assetPath in _assetPaths)
            {
                string source = ToFullPath(assetPath);
                string dest = Path.Combine(brainDir, Path.GetFileName(assetPath));
                File.Copy(source, dest, true);
                // Same asset, fresh GUID: the pack never clashes with the original when both are in one project.
                string meta = File.ReadAllText(source + ".meta");
                File.WriteAllText(dest + ".meta", System.Text.RegularExpressions.Regex.Replace(meta, @"guid: [0-9a-f]{32}", "guid: " + NewGuid()));
            }

            string json = "{\n" +
                $"  \"name\": \"{packageName}\",\n  \"version\": \"{version}\",\n  \"displayName\": \"{Escape(displayName)}\",\n" +
                "  \"description\": \"SmartTanks brain graphs. They appear in the Game Manager brain dropdowns.\",\n  \"unity\": \"6000.0\",\n" +
                $"  \"dependencies\": {{\n    \"com.smarttanks.core\": \"{coreVersion}\"\n  }}\n}}\n";
            File.WriteAllText(Path.Combine(root, "package.json"), json);
            File.WriteAllText(Path.Combine(root, "package.json.meta"), "fileFormatVersion: 2\nguid: " + NewGuid() + "\nPackageManifestImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");
            File.WriteAllText(Path.Combine(root, "README.md"),
                $"# {displayName}\n\nBrain graphs for SmartTanks. Add this folder (or the .tgz) in Package Manager. The brains appear in the Game Manager dropdowns.\n\n" +
                "Brain names must be unique across installed packs. If a graph uses custom node scripts from another package, add that package to `dependencies` in package.json.\n");
            File.WriteAllText(Path.Combine(root, "README.md.meta"), "fileFormatVersion: 2\nguid: " + NewGuid() + "\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");

            Debug.Log("SmartTanks: brain pack written to " + root);
            if (alsoCreateTarball)
            {
                PackRequest request = Client.Pack(root, parent);
                EditorApplication.CallbackFunction poll = null;
                poll = () =>
                {
                    if (!request.IsCompleted) return;
                    EditorApplication.update -= poll;
                    if (request.Status == StatusCode.Success) Debug.Log("SmartTanks: tarball written to " + request.Result.tarballPath);
                    else Debug.LogError("SmartTanks: tarball failed: " + request.Error?.message);
                };
                EditorApplication.update += poll;
            }
            EditorUtility.RevealInFinder(root);
        }

        private static List<string> SelectedBrainAssetPaths()
        {
            var candidates = new List<string>();
            foreach (string guid in Selection.assetGUIDs)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path))
                    candidates.AddRange(AssetDatabase.FindAssets("", new[] { path }).Select(AssetDatabase.GUIDToAssetPath).Where(p => !AssetDatabase.IsValidFolder(p)));
                else candidates.Add(path);
            }
            return candidates.Distinct()
                .Where(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<BehaviorGraph>().Any())
                .ToList();
        }

        private static string ToFullPath(string assetPath)
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            if (info != null) return Path.Combine(info.resolvedPath, assetPath.Substring(info.assetPath.Length).TrimStart('/'));
            return Path.GetFullPath(assetPath);
        }

        private static void WriteFolderMeta(string dir) =>
            File.WriteAllText(dir + ".meta", "fileFormatVersion: 2\nguid: " + NewGuid() + "\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");

        private static string NewGuid() => Guid.NewGuid().ToString("N");
        private static string Escape(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
