using UnityEngine;
using UnityEditor;

public class MaterialReplacer : EditorWindow
{
    // Ubah path ini sesuai dengan folder tempat kamu menyimpan material asli
    private string targetFolderPath = "Assets/Materials";

    [MenuItem("Tools/Replace Material Instances")]
    public static void ShowWindow()
    {
        GetWindow<MaterialReplacer>("Material Replacer");
    }

    private void OnGUI()
    {
        GUILayout.Label("Pengaturan Replace Material", EditorStyles.boldLabel);
        
        targetFolderPath = EditorGUILayout.TextField("Folder Asset Material:", targetFolderPath);

        GUILayout.Space(10);

        if (GUILayout.Button("Replace pada Object Terpilih"))
        {
            ExecuteReplacement();
        }
    }

    private void ExecuteReplacement()
    {
        GameObject selectedParent = Selection.activeGameObject;

        if (selectedParent == null)
        {
            Debug.LogWarning("⚠️ Pilih parent object di scene hierarchy terlebih dahulu!");
            return;
        }

        // Cari semua Renderer di parent dan anak-anaknya (termasuk yang inactive)
        Renderer[] renderers = selectedParent.GetComponentsInChildren<Renderer>(true);
        int replacedCount = 0;

        foreach (Renderer rend in renderers)
        {
            // Gunakan sharedMaterials agar kita mengubah material aslinya di Editor, bukan membuat instance baru
            Material[] materials = rend.sharedMaterials;
            bool isChanged = false;

            for (int i = 0; i < materials.Length; i++)
            {
                Material mat = materials[i];
                if (mat != null)
                {
                    // Bersihkan nama dari " (Instance)" yang biasanya ditambahkan Unity otomatis
                    string cleanName = mat.name.Replace(" (Instance)", "");

                    // Cari material dengan nama tersebut di dalam folder target
                    string[] searchFolders = new string[] { targetFolderPath };
                    string[] guids = AssetDatabase.FindAssets(cleanName + " t:Material", searchFolders);

                    if (guids.Length > 0)
                    {
                        // Ambil material pertama yang cocok
                        string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                        Material assetMat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);

                        // Jika material ditemukan dan berbeda dengan yang sedang dipakai
                        if (assetMat != null && mat != assetMat)
                        {
                            Undo.RecordObject(rend, "Replace Material Instance");
                            materials[i] = assetMat;
                            isChanged = true;
                            replacedCount++;
                            Debug.Log($"[Berhasil] Material '{cleanName}' diganti pada object: {rend.gameObject.name}");
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[Dilewati] Material '{cleanName}' tidak ditemukan di {targetFolderPath}");
                    }
                }
            }

            // Terapkan perubahan jika ada material yang diganti
            if (isChanged)
            {
                rend.sharedMaterials = materials;
                EditorUtility.SetDirty(rend);
            }
        }

        Debug.Log($"<b>Selesai!</b> Berhasil mengganti {replacedCount} material.");
    }
}