using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public class ChangeGuidTool : EditorWindow
{
    private Object targetFolder;
    private bool updateReferences = true;

    [MenuItem("Tools/Change GUID Tool")]
    public static void ShowWindow()
    {
        GetWindow<ChangeGuidTool>("Change GUID");
    }

    private void OnGUI()
    {
        GUILayout.Label("Regenerate GUID untuk Asset", EditorStyles.boldLabel);
        targetFolder = EditorGUILayout.ObjectField("Target Folder/Asset", targetFolder, typeof(Object), false);
        updateReferences = EditorGUILayout.Toggle("Update Referensi di Project", updateReferences);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Tool ini akan generate GUID baru untuk semua asset di folder terpilih (recursive), lalu update semua referensi (.meta, .prefab, .unity, .mat, .asset) yang menunjuk ke GUID lama.\n\nWAJIB backup / commit dulu sebelum jalankan!", MessageType.Warning);

        if (GUILayout.Button("Change GUID"))
        {
            if (targetFolder == null)
            {
                EditorUtility.DisplayDialog("Error", "Pilih folder atau asset dulu.", "OK");
                return;
            }
            RunChangeGuid();
        }
    }

    private void RunChangeGuid()
    {
        string path = AssetDatabase.GetAssetPath(targetFolder);
        List<string> assetPaths = new List<string>();

        if (Directory.Exists(path))
        {
            assetPaths.AddRange(Directory.GetFiles(path, "*.*", SearchOption.AllDirectories));
        }
        else
        {
            assetPaths.Add(path);
        }

        Dictionary<string, string> guidMap = new Dictionary<string, string>();

        // Step 1: kumpulkan GUID lama -> GUID baru
        foreach (string assetPath in assetPaths)
        {
            if (assetPath.EndsWith(".meta")) continue;

            string metaPath = assetPath + ".meta";
            if (!File.Exists(metaPath)) continue;

            string oldGuid = AssetDatabase.AssetPathToGUID(assetPath);
            if (string.IsNullOrEmpty(oldGuid)) continue;

            string newGuid = GenerateNewGuid();
            guidMap[oldGuid] = newGuid;
        }

        // Step 2: ganti GUID di file .meta
        foreach (var kvp in guidMap)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(kvp.Key);
            string metaPath = assetPath + ".meta";
            if (!File.Exists(metaPath)) continue;

            string metaContent = File.ReadAllText(metaPath);
            metaContent = Regex.Replace(metaContent, @"guid: " + kvp.Key, "guid: " + kvp.Value);
            File.WriteAllText(metaPath, metaContent);
        }

        // Step 3: update semua referensi di project (opsional)
        if (updateReferences)
        {
            string[] allFiles = Directory.GetFiles("Assets", "*.*", SearchOption.AllDirectories);
            foreach (string file in allFiles)
            {
                if (!IsTextAsset(file)) continue;

                string content = File.ReadAllText(file);
                bool changed = false;

                foreach (var kvp in guidMap)
                {
                    if (content.Contains(kvp.Key))
                    {
                        content = content.Replace(kvp.Key, kvp.Value);
                        changed = true;
                    }
                }

                if (changed)
                {
                    File.WriteAllText(file, content);
                }
            }
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Selesai", $"{guidMap.Count} GUID berhasil diganti.", "OK");
    }

    private bool IsTextAsset(string path)
    {
        string[] textExtensions = { ".meta", ".prefab", ".unity", ".mat", ".asset", ".controller", ".anim", ".physicMaterial" };
        foreach (string ext in textExtensions)
        {
            if (path.EndsWith(ext)) return true;
        }
        return false;
    }

    private string GenerateNewGuid()
    {
        return System.Guid.NewGuid().ToString("N");
    }
}