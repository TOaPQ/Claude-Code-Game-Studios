// Import helper for the 민폐역 character FBX (25-bone DEF-* rig).
// Unity's automatic Humanoid mapping skips DEF-shoulder.L/R, which makes 52 clips warn that
// shoulder rotation is discarded. This sets the rig to Humanoid and adds the two shoulder bones.
// Editor: select the FBX in the Project window, then Tools > Minpye > Fix Humanoid Mapping.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class MinpyeRigImport
{
    static readonly (string human, string bone)[] Extra =
    {
        ("LeftShoulder", "DEF-shoulder.L"),
        ("RightShoulder", "DEF-shoulder.R"),
    };

    /// <summary>Sets the model at assetPath to Humanoid and maps the shoulder bones. Returns the number of bones added.</summary>
    public static int Apply(string assetPath)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null) return -1;
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
            importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        }
        var hd = importer.humanDescription;
        var human = new List<HumanBone>(hd.human);
        var skeleton = new HashSet<string>(hd.skeleton.Select(s => s.name));
        int added = 0;
        foreach (var (humanName, boneName) in Extra)
        {
            if (human.Any(h => h.humanName == humanName) || !skeleton.Contains(boneName)) continue;
            human.Add(new HumanBone { humanName = humanName, boneName = boneName, limit = new HumanLimit { useDefaultValues = true } });
            added++;
        }
        if (added > 0)
        {
            hd.human = human.ToArray();
            importer.humanDescription = hd;
            importer.SaveAndReimport();
        }
        return added;
    }

    [MenuItem("Tools/Minpye/Fix Humanoid Mapping")]
    static void ApplyToSelection()
    {
        foreach (var guid in Selection.assetGUIDs)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.ToLowerInvariant().EndsWith(".fbx")) continue;
            Debug.Log("[MinpyeRigImport] " + path + " shoulders added: " + Apply(path));
        }
    }
}
