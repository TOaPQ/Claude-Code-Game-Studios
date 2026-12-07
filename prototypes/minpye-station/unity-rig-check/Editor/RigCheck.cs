// Throwaway check: does citizen_rigged.fbx map to a valid Unity Humanoid avatar?
// Run: Unity -batchmode -quit -projectPath <tmp project> -executeMethod RigCheck.Run -logFile rigcheck.log
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class RigCheck
{
    const string AssetPath = "Assets/RigCheck/citizen_rigged.fbx";

    public static void Run()
    {
        var sb = new StringBuilder();
        var importer = AssetImporter.GetAtPath(AssetPath) as ModelImporter;
        if (importer == null) { File.WriteAllText("rigcheck_report.txt", "NO_IMPORTER at " + AssetPath); EditorApplication.Exit(2); return; }
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.SaveAndReimport();
        importer = AssetImporter.GetAtPath(AssetPath) as ModelImporter;

        var avatar = AssetDatabase.LoadAllAssetsAtPath(AssetPath).OfType<Avatar>().FirstOrDefault();
        sb.AppendLine("unity=" + Application.unityVersion);
        sb.AppendLine("avatar_found=" + (avatar != null));
        if (avatar != null) { sb.AppendLine("avatar_isValid=" + avatar.isValid); sb.AppendLine("avatar_isHuman=" + avatar.isHuman); }
        var hd = importer.humanDescription;
        sb.AppendLine("mapped_human_bones=" + hd.human.Length);
        foreach (var h in hd.human) sb.AppendLine("  " + h.humanName + " <- " + h.boneName);
        var required = new[] { "Hips","Spine","Head","LeftUpperArm","LeftLowerArm","LeftHand","RightUpperArm","RightLowerArm","RightHand","LeftUpperLeg","LeftLowerLeg","LeftFoot","RightUpperLeg","RightLowerLeg","RightFoot" };
        var mapped = hd.human.Select(h => h.humanName).ToHashSet();
        sb.AppendLine("missing_required=" + string.Join(",", required.Where(r => !mapped.Contains(r))));
        sb.AppendLine("skeleton_bones=" + hd.skeleton.Length);
        var clips = AssetDatabase.LoadAllAssetsAtPath(AssetPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        sb.AppendLine("clips=" + clips.Length);
        sb.AppendLine("clips_humanMotion=" + clips.Count(c => c.humanMotion));
        sb.AppendLine("clip_names=" + string.Join(",", clips.Select(c => c.name).OrderBy(n => n)));
        var so = new SerializedObject(importer);
        foreach (var prop in new[] { "m_AnimationImportErrors", "m_AnimationImportWarnings", "m_AnimationRetargetingWarnings", "m_AnimationDoRetargetingWarnings", "m_RigImportErrors", "m_RigImportWarnings" })
        {
            var sp = so.FindProperty(prop);
            sb.AppendLine("== " + prop + " ==");
            sb.AppendLine(sp == null ? "(property not found)" : (sp.propertyType == SerializedPropertyType.String ? sp.stringValue : sp.propertyType == SerializedPropertyType.Boolean ? sp.boolValue.ToString() : sp.propertyType.ToString()));
        }
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetPath);
        sb.AppendLine("renderers=" + (go != null ? go.GetComponentsInChildren<Renderer>(true).Length : -1));
        File.WriteAllText("rigcheck_report.txt", sb.ToString());
        Debug.Log("[RigCheck]\n" + sb);
        EditorApplication.Exit(0);
    }
}
