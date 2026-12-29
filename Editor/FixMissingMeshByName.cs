using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Taruh di Assets/Editor/ pada project Unity 2022.
// Kasus: prefab hasil import dari Unity 2018 punya GameObject bernama "name_001",
// tapi Mesh/Material asset baru (hasil reimport FBX Blender di 2022) bernama "name.001",
// sehingga MeshFilter/Renderer/SkinnedMeshRenderer kehilangan reference (Missing).
// Tool ini mencocokkan berdasarkan nama GameObject (dinormalisasi) terhadap hierarchy
// di dalam file FBX sumber yang kamu tunjuk, lalu re-link mesh & material yang hilang.
public class FixMissingMeshByName : EditorWindow
{
    private GameObject rootToFix;
    private Object modelAsset; // drag file .fbx yang sudah di-import ulang di 2022

    private class SourceData
    {
        public Mesh mesh;
        public Material[] materials;
    }

    [MenuItem("Tools/Fix Missing Mesh (Name Normalization)")]
    public static void ShowWindow()
    {
        GetWindow<FixMissingMeshByName>("Fix Missing Mesh");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "1. Drag root GameObject/prefab yang mesh/material-nya Missing.\n" +
            "2. Drag file FBX sumber (yang sudah di-reimport di Unity 2022).\n" +
            "3. Klik Scan & Fix.\n\n" +
            "Tool ini hanya mengisi slot yang MISSING saja, yang sudah ada tidak diganti.",
            MessageType.Info);

        rootToFix = (GameObject)EditorGUILayout.ObjectField("Root to Fix", rootToFix, typeof(GameObject), true);
        modelAsset = EditorGUILayout.ObjectField("Source FBX/Model Asset", modelAsset, typeof(Object), false);

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(rootToFix == null || modelAsset == null))
        {
            if (GUILayout.Button("Scan & Fix Missing Mesh + Material", GUILayout.Height(30)))
            {
                RunFix();
            }
        }
    }

    private void RunFix()
    {
        string modelPath = AssetDatabase.GetAssetPath(modelAsset);
        if (string.IsNullOrEmpty(modelPath))
        {
            Debug.LogError("[FixMissingMeshByName] Tidak bisa menemukan path dari model asset.");
            return;
        }

        GameObject sourceRoot = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (sourceRoot == null)
        {
            Debug.LogError("[FixMissingMeshByName] Model asset yang di-drag bukan GameObject/FBX yang valid.");
            return;
        }

        // Bangun lookup: nama ternormalisasi -> (mesh, materials) dari hierarchy FBX sumber
        Dictionary<string, SourceData> lookup = new Dictionary<string, SourceData>();

        foreach (MeshFilter mf in sourceRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Renderer rend = mf.GetComponent<Renderer>();
            string key = NormalizeName(mf.gameObject.name);
            if (!lookup.ContainsKey(key))
            {
                lookup.Add(key, new SourceData
                {
                    mesh = mf.sharedMesh,
                    materials = rend != null ? rend.sharedMaterials : new Material[0]
                });
            }
        }

        foreach (SkinnedMeshRenderer smr in sourceRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            string key = NormalizeName(smr.gameObject.name);
            if (!lookup.ContainsKey(key))
            {
                lookup.Add(key, new SourceData
                {
                    mesh = smr.sharedMesh,
                    materials = smr.sharedMaterials
                });
            }
        }

        if (lookup.Count == 0)
        {
            Debug.LogError("[FixMissingMeshByName] Tidak ada mesh yang ditemukan di dalam model asset ini.");
            return;
        }

        int meshFixed = 0, materialFixed = 0, notFoundCount = 0;
        List<string> notFoundNames = new List<string>();

        // --- MeshFilter + MeshRenderer (static mesh) ---
        MeshFilter[] meshFilters = rootToFix.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in meshFilters)
        {
            string key = NormalizeName(mf.gameObject.name);
            bool hasSource = lookup.TryGetValue(key, out SourceData src);

            bool meshMissing = mf.sharedMesh == null;
            Renderer rend = mf.GetComponent<Renderer>();
            bool materialMissing = rend != null && (rend.sharedMaterials.Length == 0 || rend.sharedMaterials.Any(m => m == null));

            if (!meshMissing && !materialMissing) continue;

            if (!hasSource)
            {
                if (meshMissing || materialMissing)
                {
                    notFoundCount++;
                    notFoundNames.Add(mf.gameObject.name);
                }
                continue;
            }

            if (meshMissing && src.mesh != null)
            {
                Undo.RecordObject(mf, "Fix Missing Mesh");
                mf.sharedMesh = src.mesh;
                EditorUtility.SetDirty(mf);
                meshFixed++;
            }

            if (materialMissing && rend != null && src.materials != null && src.materials.Length > 0)
            {
                Material[] current = rend.sharedMaterials;
                Material[] fixedMats = new Material[current.Length];
                for (int i = 0; i < current.Length; i++)
                {
                    if (current[i] != null)
                    {
                        fixedMats[i] = current[i]; // biarkan yang sudah benar
                    }
                    else if (i < src.materials.Length && src.materials[i] != null)
                    {
                        fixedMats[i] = src.materials[i];
                        materialFixed++;
                    }
                    else
                    {
                        fixedMats[i] = current[i];
                    }
                }
                Undo.RecordObject(rend, "Fix Missing Material");
                rend.sharedMaterials = fixedMats;
                EditorUtility.SetDirty(rend);
            }
        }

        // --- SkinnedMeshRenderer (mesh dengan bone/rig) ---
        SkinnedMeshRenderer[] skinnedRenderers = rootToFix.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (SkinnedMeshRenderer smr in skinnedRenderers)
        {
            string key = NormalizeName(smr.gameObject.name);
            bool hasSource = lookup.TryGetValue(key, out SourceData src);

            bool meshMissing = smr.sharedMesh == null;
            bool materialMissing = smr.sharedMaterials.Length == 0 || smr.sharedMaterials.Any(m => m == null);

            if (!meshMissing && !materialMissing) continue;

            if (!hasSource)
            {
                if (meshMissing || materialMissing)
                {
                    notFoundCount++;
                    notFoundNames.Add(smr.gameObject.name);
                }
                continue;
            }

            if (meshMissing && src.mesh != null)
            {
                Undo.RecordObject(smr, "Fix Missing Mesh");
                smr.sharedMesh = src.mesh;
                EditorUtility.SetDirty(smr);
                meshFixed++;
            }

            if (materialMissing && src.materials != null && src.materials.Length > 0)
            {
                Material[] current = smr.sharedMaterials;
                Material[] fixedMats = new Material[current.Length];
                for (int i = 0; i < current.Length; i++)
                {
                    if (current[i] != null)
                    {
                        fixedMats[i] = current[i];
                    }
                    else if (i < src.materials.Length && src.materials[i] != null)
                    {
                        fixedMats[i] = src.materials[i];
                        materialFixed++;
                    }
                    else
                    {
                        fixedMats[i] = current[i];
                    }
                }
                Undo.RecordObject(smr, "Fix Missing Material");
                smr.sharedMaterials = fixedMats;
                EditorUtility.SetDirty(smr);
            }
        }

        string summary = $"Selesai.\nMesh di-fix: {meshFixed}\nMaterial slot di-fix: {materialFixed}\nTidak ketemu sumbernya: {notFoundCount}";
        if (notFoundCount > 0)
        {
            summary += "\n\nNama yang belum ketemu:\n" + string.Join("\n", notFoundNames);
        }

        Debug.Log("[FixMissingMeshByName] " + summary);
        EditorUtility.DisplayDialog("Fix Missing Mesh & Material - Selesai", summary, "OK");

        if (PrefabUtility.IsPartOfPrefabAsset(rootToFix))
        {
            AssetDatabase.SaveAssets();
        }
    }

    // Menyamakan format nama: lowercase + titik disamakan jadi underscore
    // supaya "Name.001" dan "Name_001" dianggap sama.
    private string NormalizeName(string rawName)
    {
        return rawName.Trim().ToLowerInvariant().Replace(".", "_");
    }
}
