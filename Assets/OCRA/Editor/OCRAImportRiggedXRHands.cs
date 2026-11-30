using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports Unity XR Hands' rigged skinned hand meshes into Resources so the
/// runtime worker can instantiate the anatomical models without requiring a
/// manual Package Manager sample-import step.
/// </summary>
[InitializeOnLoad]
public static class OCRAImportRiggedXRHands
{
    const string DestinationRoot = "Assets/Resources/OCRA/Hands";

    static OCRAImportRiggedXRHands()
    {
        EditorApplication.delayCall += EnsureRiggedHandsImported;
    }

    [MenuItem("OCRA/Repair/Import Rigged XR Hand Models")]
    public static void EnsureRiggedHandsImported()
    {
        UnityEditor.PackageManager.PackageInfo[] packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
        UnityEditor.PackageManager.UnityEditor.PackageManager.PackageInfo handsPackage = null;
        foreach (UnityEditor.PackageManager.PackageInfo package in packages)
        {
            if (package != null && package.name == "com.unity.xr.hands")
            {
                handsPackage = package;
                break;
            }
        }

        if (handsPackage == null)
        {
            Debug.LogWarning("[OCRA Hands] com.unity.xr.hands is not installed. The existing hand fallback remains active.");
            return;
        }

        string sampleRoot = Path.Combine(handsPackage.resolvedPath, "Samples~", "HandVisualizer");
        if (!Directory.Exists(sampleRoot))
        {
            Debug.LogWarning("[OCRA Hands] The installed XR Hands package does not contain its HandVisualizer sample.");
            return;
        }

        string[] folders = { "Models", "Prefabs", "Materials" };
        bool copiedAny = false;
        foreach (string folder in folders)
        {
            string source = Path.Combine(sampleRoot, folder);
            string destination = Path.Combine(DestinationRoot, folder);
            if (!Directory.Exists(source)) continue;

            Directory.CreateDirectory(destination);
            copiedAny |= CopyDirectoryWithoutOverwriting(source, destination);
            copiedAny |= CopyMetaIfMissing(source + ".meta", destination + ".meta");
        }

        if (copiedAny)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[OCRA Hands] Imported Unity XR Hands' rigged left/right skinned hand models and skeleton prefabs.");
        }
    }

    static bool CopyDirectoryWithoutOverwriting(string source, string destination)
    {
        bool copiedAny = false;
        foreach (string sourceFile in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = sourceFile.Substring(source.Length + 1);
            string destinationFile = Path.Combine(destination, relative);
            string destinationFolder = Path.GetDirectoryName(destinationFile);
            if (!Directory.Exists(destinationFolder))
                Directory.CreateDirectory(destinationFolder);

            if (!File.Exists(destinationFile))
            {
                File.Copy(sourceFile, destinationFile, false);
                copiedAny = true;
            }
        }
        return copiedAny;
    }

    static bool CopyMetaIfMissing(string sourceMeta, string destinationMeta)
    {
        if (!File.Exists(sourceMeta) || File.Exists(destinationMeta)) return false;
        File.Copy(sourceMeta, destinationMeta, false);
        return true;
    }
}
