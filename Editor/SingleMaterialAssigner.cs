using UnityEngine;
using UnityEditor;

public class SingleMaterialAssigner : EditorWindow
{
    // Variabel untuk menyimpan material pilihanmu
    private Material targetMaterial;

    [MenuItem("Tools/Assign Single Material")]
    public static void ShowWindow()
    {
        GetWindow<SingleMaterialAssigner>("Assign Single Material");
    }

    private void OnGUI()
    {
        GUILayout.Label("Pengaturan Material", EditorStyles.boldLabel);
        
        // Membuat slot di UI agar kamu bisa drag-and-drop material dari Project
        targetMaterial = (Material)EditorGUILayout.ObjectField("Material Baru:", targetMaterial, typeof(Material), false);

        GUILayout.Space(10);

        if (GUILayout.Button("Terapkan ke Object Terpilih"))
        {
            ExecuteAssignment();
        }
    }
    private void ExecuteAssignment()
    {
        // Pengecekan: Apakah material sudah diisi?
        if (targetMaterial == null)
        {
            Debug.LogWarning("⚠️ Masukkan material target terlebih dahulu di jendela tool!");
            return;
        }

        // Pengecekan: Apakah ada objek yang dipilih di Scene?
        GameObject selectedParent = Selection.activeGameObject;
        if (selectedParent == null)
        {
            Debug.LogWarning("⚠️ Pilih parent object di scene hierarchy terlebih dahulu!");
            return;
        }

        // Ambil semua renderer
        Renderer[] renderers = selectedParent.GetComponentsInChildren<Renderer>(true);
        int changedCount = 0;

        foreach (Renderer rend in renderers)
        {
            // Daftarkan aksi ini ke sistem Undo (Ctrl+Z)
            Undo.RecordObject(rend, "Assign Single Material");

            // Penting: Kita membuat array baru yang ukurannya sama dengan jumlah slot material yang ada di objek ini
            Material[] newMaterials = new Material[rend.sharedMaterials.Length];
            
            // Isi semua slot tersebut dengan material pilihanmu
            for (int i = 0; i < newMaterials.Length; i++)
            {
                newMaterials[i] = targetMaterial;
            }

            // Terapkan material baru
            rend.sharedMaterials = newMaterials;
            
            // Beri tahu Unity bahwa ada perubahan pada objek ini
            EditorUtility.SetDirty(rend);
            changedCount++;
        }

        Debug.Log($"<b>Selesai!</b> Berhasil menerapkan material '{targetMaterial.name}' ke {changedCount} renderer pada '{selectedParent.name}'.");
    }
}