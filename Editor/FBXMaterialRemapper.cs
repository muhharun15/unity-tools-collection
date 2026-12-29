using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class FBXMaterialRemapper : EditorWindow
{
    private GameObject sourceUnpacked;
    private GameObject targetModelPrefab;

    // --- Kumpulan Variabel String ---
    private readonly string windowTitle = "FBX Material Remapper";
    private readonly string menuPath = "Tools/Remap FBX Materials (Model Importer)";
    
    private readonly string helpBoxText = "1. Drag Unpacked Object (dari Hierarchy) ke kolom Source.\n" +
                                          "2. Drag file Model/FBX (dari folder Assets) ATAU dari Hierarchy ke kolom Target FBX.\n" +
                                          "3. Klik Remap Materials pada FBX.\n\n" +
                                          "Script ini akan memodifikasi Import Settings (Remapped Materials) pada file FBX aslinya secara langsung.";
    
    private readonly string sourceLabel = "Source (Unpacked Object)";
    private readonly string targetLabel = "Target FBX (Asset/Instance)";
    private readonly string buttonText = "Remap Materials pada FBX";
    
    private readonly string errSourceMissing = "[FBXMaterialRemapper] Source (Unpacked Object) belum dimasukkan.";
    private readonly string errTargetMissing = "[FBXMaterialRemapper] Target Model FBX belum dimasukkan.";
    private readonly string errNotModel = "[FBXMaterialRemapper] Target yang dimasukkan bukan merupakan model 3D (FBX/OBJ) yang valid.";
    private readonly string errNoRenderers = "[FBXMaterialRemapper] Tidak ada Renderer pada Target FBX.";
    private readonly string dialogTitle = "Remap FBX Selesai";

    [MenuItem("Tools/Remap FBX Materials (Model Importer)")]
    public static void ShowWindow()
    {
        GetWindow<FBXMaterialRemapper>("FBX Remapper");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(helpBoxText, MessageType.Info);

        sourceUnpacked = (GameObject)EditorGUILayout.ObjectField(sourceLabel, sourceUnpacked, typeof(GameObject), true);
        targetModelPrefab = (GameObject)EditorGUILayout.ObjectField(targetLabel, targetModelPrefab, typeof(GameObject), true);

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(sourceUnpacked == null || targetModelPrefab == null))
        {
            if (GUILayout.Button(buttonText, GUILayout.Height(30)))
            {
                RunRemap();
            }
        }
    }

    private void RunRemap()
    {
        if (sourceUnpacked == null)
        {
            Debug.LogError(errSourceMissing);
            return;
        }

        if (targetModelPrefab == null)
        {
            Debug.LogError(errTargetMissing);
            return;
        }

        // 1. Dapatkan path dari file FBX aslinya, baik user men-drag dari Scene maupun Project
        string assetPath = PrefabUtility.IsPartOfPrefabAsset(targetModelPrefab) 
            ? AssetDatabase.GetAssetPath(targetModelPrefab) 
            : PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(targetModelPrefab);

        if (string.IsNullOrEmpty(assetPath))
        {
            Debug.LogError(errNotModel);
            return;
        }

        // 2. Akses ModelImporter untuk memodifikasi Import Settings
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError(errNotModel);
            return;
        }

        // 3. Load root dari FBX Asset untuk membaca susunan material aslinya
        GameObject fbxAssetRoot = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        Renderer[] targetRenderers = fbxAssetRoot.GetComponentsInChildren<Renderer>(true);

        if (targetRenderers.Length == 0)
        {
            Debug.LogError(errNoRenderers);
            return;
        }

        // 4. Buat pencarian Renderer dari Source (Unpacked Object)
        Renderer[] sourceRenderers = sourceUnpacked.GetComponentsInChildren<Renderer>(true);
        Dictionary<string, Renderer> sourceDict = new Dictionary<string, Renderer>();
        
        foreach (Renderer rend in sourceRenderers)
        {
            string key = NormalizeName(rend.gameObject.name);
            if (!sourceDict.ContainsKey(key))
            {
                sourceDict.Add(key, rend);
            }
        }

        int remappedCount = 0;
        int notFoundCount = 0;
        List<string> missingNames = new List<string>();

        // 5. Cocokkan material dan tambahkan ke Remap Settings FBX
        foreach (Renderer tRend in targetRenderers)
        {
            string key = NormalizeName(tRend.gameObject.name);
            
            if (sourceDict.TryGetValue(key, out Renderer sRend))
            {
                // Cocokkan per slot material
                int length = Mathf.Min(tRend.sharedMaterials.Length, sRend.sharedMaterials.Length);
                for (int i = 0; i < length; i++)
                {
                    Material fbxOriginalMat = tRend.sharedMaterials[i];
                    Material newMatToApply = sRend.sharedMaterials[i];

                    if (fbxOriginalMat != null && newMatToApply != null)
                    {
                        // Mendaftarkan material baru ke dalam Import Settings FBX
                        AssetImporter.SourceAssetIdentifier identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), fbxOriginalMat.name);
                        importer.AddRemap(identifier, newMatToApply);
                        remappedCount++;
                    }
                }
            }
            else
            {
                notFoundCount++;
                missingNames.Add(tRend.gameObject.name);
            }
        }

        // 6. Simpan dan Reimport FBX agar perubahan material langsung aktif
        if (remappedCount > 0)
        {
            importer.SaveAndReimport();
        }

        string summary = $"Berhasil me-remap {remappedCount} slot material langsung ke dalam file FBX.\n" +
                         $"Object FBX yang tidak memiliki kecocokan di sumber: {notFoundCount}";
        
        if (notFoundCount > 0)
        {
            summary += "\n\nNama mesh yang terlewat:\n" + string.Join("\n", missingNames);
        }

        Debug.Log("[FBXMaterialRemapper] " + summary);
        EditorUtility.DisplayDialog(dialogTitle, summary, "OK");
    }

    private string NormalizeName(string rawName)
    {
        return rawName.Trim().ToLowerInvariant().Replace(".", "_");
    }
}