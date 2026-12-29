using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class FixDefaultMaterials : EditorWindow
{
    private string shaderPengganti = "Universal Render Pipeline/Lit";
    private bool includeInactive = true;
    private Vector2 scrollPos;
    private string hasilCek = "";
    private MessageType pesanType = MessageType.Info;

    [MenuItem("Tools/Fix Default Materials")]
    public static void ShowWindow()
    {
        GetWindow<FixDefaultMaterials>("Fix Default Materials");
    }

    private void OnGUI()
    {
        GUILayout.Label("Fix Default Material di Scene", EditorStyles.boldLabel);
        GUILayout.Space(5);

        shaderPengganti = EditorGUILayout.TextField("Shader Target:", shaderPengganti);
        includeInactive = EditorGUILayout.Toggle("Include Inactive Objects", includeInactive);
        GUILayout.Space(10);

        EditorGUILayout.HelpBox(
            "Mencari Renderer di scene yang memakai default material Unity (Default-Material, Default-Diffuse, dll), lalu buat material baru dengan shader target.",
            MessageType.Info
        );

        GUILayout.Space(10);

        if (GUILayout.Button("Cek di Scene"))
        {
            ExecuteCek();
        }

        GUILayout.Space(5);

        if (GUILayout.Button("Fix di Scene"))
        {
            ExecuteFix();
        }

        if (!string.IsNullOrEmpty(hasilCek))
        {
            GUILayout.Space(10);
            GUILayout.Label("— Hasil Cek —", EditorStyles.boldLabel);
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos, GUILayout.ExpandHeight(true));
            EditorGUILayout.HelpBox(hasilCek, pesanType);
            EditorGUILayout.EndScrollView();
        }
    }

    private bool AdlahDefaultMaterial(Material mat)
    {
        if (mat == null) return true; // slot kosong = default

        string path = AssetDatabase.GetAssetPath(mat);

        // Default material = tidak punya path di Assets (built-in Unity)
        // atau namanya memang default
        bool builtIn = string.IsNullOrEmpty(path) || path.StartsWith("Library/");
        bool namaDefault = mat.name == "Default-Material" ||
                           mat.name == "Default-Diffuse" ||
                           mat.name == "Default-Line" ||
                           mat.name == "Default-ParticleSystem" ||
                           mat.name == "Default-Skybox" ||
                           mat.name == "DefaultHDMaterial";

        return builtIn || namaDefault;
    }

    private Renderer[] AmbilSemuaRenderer()
    {
        return FindObjectsByType<Renderer>(
            includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );
    }

    private void ExecuteCek()
    {
        hasilCek = "";
        Renderer[] renderers = AmbilSemuaRenderer();

        int totalRenderer = 0;
        int totalSlot = 0;
        List<string> daftar = new List<string>();

        foreach (Renderer rend in renderers)
        {
            Material[] mats = rend.sharedMaterials;
            List<int> slotDefault = new List<int>();

            for (int i = 0; i < mats.Length; i++)
            {
                if (AdlahDefaultMaterial(mats[i]))
                    slotDefault.Add(i);
            }

            if (slotDefault.Count == 0) continue;

            totalRenderer++;
            totalSlot += slotDefault.Count;
            daftar.Add($"  ✔ {rend.gameObject.name} — slot: [{string.Join(", ", slotDefault)}]");
        }

        if (totalRenderer == 0)
        {
            hasilCek = "Tidak ditemukan renderer dengan default material.";
            pesanType = MessageType.Info;
        }
        else
        {
            hasilCek = $"Ditemukan {totalSlot} slot default pada {totalRenderer} renderer:\n\n" +
                       string.Join("\n", daftar);
            pesanType = MessageType.Warning;
        }

        Repaint();
    }

    private void ExecuteFix()
    {
        Shader shader = Shader.Find(shaderPengganti);
        if (shader == null)
        {
            Debug.LogError($"❌ Shader '{shaderPengganti}' tidak ditemukan!");
            return;
        }

        Renderer[] renderers = AmbilSemuaRenderer();
        int fixedRenderer = 0;
        int fixedSlot = 0;

        foreach (Renderer rend in renderers)
        {
            Material[] mats = rend.sharedMaterials;
            bool adaYangDefault = false;

            for (int i = 0; i < mats.Length; i++)
            {
                if (AdlahDefaultMaterial(mats[i]))
                {
                    adaYangDefault = true;
                    break;
                }
            }

            if (!adaYangDefault) continue;

            Undo.RecordObject(rend, "Fix Default Material");

            Material[] matsBaru = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                if (AdlahDefaultMaterial(mats[i]))
                {
                    // Buat material baru agar bisa disimpan sebagai asset
                    Material matBaru = new Material(shader);
                    matBaru.name = rend.gameObject.name + "_Mat_" + i;

                    string savePath = $"Assets/FixedMaterials/{matBaru.name}.mat";
                    System.IO.Directory.CreateDirectory("Assets/FixedMaterials");
                    AssetDatabase.CreateAsset(matBaru, savePath);

                    matsBaru[i] = matBaru;
                    fixedSlot++;
                }
                else
                {
                    matsBaru[i] = mats[i];
                }
            }

            rend.sharedMaterials = matsBaru;
            EditorUtility.SetDirty(rend);
            fixedRenderer++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        hasilCek = "";

        if (fixedRenderer == 0)
            Debug.LogWarning("⚠️ Tidak ada default material yang ditemukan.");
        else
            Debug.Log($"<b>Selesai!</b> {fixedSlot} slot pada {fixedRenderer} renderer di-fix. Material baru disimpan di Assets/FixedMaterials/");
    }
}