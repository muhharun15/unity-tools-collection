using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class MaterialReplacerByTarget : EditorWindow
{
    private Material materialLama;
    private Material materialBaru;
    private bool includeInactive = true;
    private string hasilCek = "";

    [MenuItem("Tools/Replace Material By Target")]
    public static void ShowWindow()
    {
        GetWindow<MaterialReplacerByTarget>("Replace Material By Target");
    }

    private void OnGUI()
    {
        GUILayout.Label("Ganti Material Berdasarkan Target", EditorStyles.boldLabel);

        materialLama = (Material)EditorGUILayout.ObjectField("Material Lama (Dicari):", materialLama, typeof(Material), false);
        materialBaru = (Material)EditorGUILayout.ObjectField("Material Baru (Pengganti):", materialBaru, typeof(Material), false);

        GUILayout.Space(5);
        includeInactive = EditorGUILayout.Toggle("Include Inactive Objects", includeInactive);
        GUILayout.Space(10);

        GUILayout.Label("— Cek Dulu —", EditorStyles.boldLabel);

        if (GUILayout.Button("Cek di Selection"))
        {
            ExecuteCek(selectionOnly: true);
        }

        if (GUILayout.Button("Cek di Seluruh Scene"))
        {
            ExecuteCek(selectionOnly: false);
        }

        if (!string.IsNullOrEmpty(hasilCek))
        {
            GUILayout.Space(5);
            EditorGUILayout.HelpBox(hasilCek, MessageType.Info);
        }

        GUILayout.Space(10);
        GUILayout.Label("— Ganti —", EditorStyles.boldLabel);

        if (GUILayout.Button("Cari & Ganti di Selection"))
        {
            ExecuteReplace(selectionOnly: true);
        }

        if (GUILayout.Button("Cari & Ganti di Seluruh Scene"))
        {
            ExecuteReplace(selectionOnly: false);
        }
    }

    private Renderer[] AmbilRenderer(bool selectionOnly)
    {
        if (selectionOnly)
        {
            GameObject selectedParent = Selection.activeGameObject;
            if (selectedParent == null)
            {
                Debug.LogWarning("⚠️ Pilih parent object di hierarchy terlebih dahulu!");
                return null;
            }
            return selectedParent.GetComponentsInChildren<Renderer>(includeInactive);
        }
        else
        {
            return FindObjectsByType<Renderer>(
                includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );
        }
    }

    private void ExecuteCek(bool selectionOnly)
    {
        hasilCek = "";

        if (materialLama == null)
        {
            Debug.LogWarning("⚠️ Masukkan material lama yang ingin dicari!");
            return;
        }

        Renderer[] semuaRenderer = AmbilRenderer(selectionOnly);
        if (semuaRenderer == null) return;

        int rendererCount = 0;
        int slotCount = 0;
        List<string> namaObject = new List<string>();

        foreach (Renderer rend in semuaRenderer)
        {
            Material[] mats = rend.sharedMaterials;
            bool adaYangCocok = false;

            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == materialLama)
                {
                    adaYangCocok = true;
                    slotCount++;
                }
            }

            if (!adaYangCocok) continue;

            rendererCount++;
            namaObject.Add(rend.gameObject.name);
        }

        if (rendererCount == 0)
        {
            hasilCek = $"Tidak ditemukan object yang menggunakan '{materialLama.name}'.";
        }
        else
        {
            string scope = selectionOnly ? "Selection" : "Scene";
            string daftarNama = string.Join(", ", namaObject);
            hasilCek = $"[{scope}] Ditemukan {slotCount} slot pada {rendererCount} renderer:\n{daftarNama}";
        }

        Repaint();
    }

    private void ExecuteReplace(bool selectionOnly)
    {
        hasilCek = "";

        if (materialLama == null)
        {
            Debug.LogWarning("⚠️ Masukkan material lama yang ingin dicari!");
            return;
        }
        if (materialBaru == null)
        {
            Debug.LogWarning("⚠️ Masukkan material baru sebagai pengganti!");
            return;
        }

        Renderer[] semuaRenderer = AmbilRenderer(selectionOnly);
        if (semuaRenderer == null) return;

        int rendererCount = 0;
        int slotCount = 0;

        foreach (Renderer rend in semuaRenderer)
        {
            Material[] mats = rend.sharedMaterials;
            bool adaYangCocok = false;

            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == materialLama)
                {
                    adaYangCocok = true;
                    break;
                }
            }

            if (!adaYangCocok) continue;

            Undo.RecordObject(rend, "Replace Material By Target");

            Material[] matsBaru = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                matsBaru[i] = (mats[i] == materialLama) ? materialBaru : mats[i];
                if (mats[i] == materialLama) slotCount++;
            }

            rend.sharedMaterials = matsBaru;
            EditorUtility.SetDirty(rend);
            rendererCount++;
        }

        if (rendererCount == 0)
        {
            Debug.LogWarning($"⚠️ Tidak ditemukan renderer yang menggunakan material '{materialLama.name}'.");
        }
        else
        {
            Debug.Log($"<b>Selesai!</b> Material '{materialLama.name}' diganti ke '{materialBaru.name}' — {slotCount} slot pada {rendererCount} renderer.");
        }
    }
}