using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class MaterialCopyByName : EditorWindow
{
    private GameObject parentA;
    private GameObject parentB;
    private bool includeInactive = true;
    private string hasilCek = "";
    private MessageType pesanType = MessageType.Info;
    private Vector2 scrollPos;

    [MenuItem("Tools/Material Copy By Name")]
    public static void ShowWindow()
    {
        GetWindow<MaterialCopyByName>("Material Copy By Name");
    }

    private void OnGUI()
    {
        GUILayout.Label("Copy Material Antar Parent", EditorStyles.boldLabel);

        parentA = (GameObject)EditorGUILayout.ObjectField("Parent A (Sumber):", parentA, typeof(GameObject), true);
        parentB = (GameObject)EditorGUILayout.ObjectField("Parent B (Target):", parentB, typeof(GameObject), true);

        GUILayout.Space(5);
        includeInactive = EditorGUILayout.Toggle("Include Inactive Objects", includeInactive);
        GUILayout.Space(10);

        GUILayout.Label("— Cek Dulu —", EditorStyles.boldLabel);
        if (GUILayout.Button("Cek Kecocokan Nama"))
        {
            ExecuteCek();
        }

        GUILayout.Space(10);
        GUILayout.Label("— Salin Material —", EditorStyles.boldLabel);
        if (GUILayout.Button("Salin Material dari A ke B"))
        {
            ExecuteCopy();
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

    // Normalisasi nama: ganti titik dan garis bawah jadi sama semua
    private string NormalisasiNama(string nama)
    {
        return nama.Replace("_", ".").ToLower();
    }

    // Ambil semua renderer dari parent, key = nama ternormalisasi
    private Dictionary<string, Renderer> AmbilRendererMap(GameObject parent)
    {
        var map = new Dictionary<string, Renderer>();
        Renderer[] renderers = parent.GetComponentsInChildren<Renderer>(includeInactive);

        foreach (Renderer rend in renderers)
        {
            string key = NormalisasiNama(rend.gameObject.name);

            if (!map.ContainsKey(key))
            {
                map[key] = rend;
            }
            else
            {
                // Sudah ada entry — cek mana yang lebih baik
                Renderer existing = map[key];
                bool existingValid = PunyaMaterialValid(existing);
                bool currentValid = PunyaMaterialValid(rend);

                // Ganti hanya kalau yang baru valid dan yang lama tidak
                if (currentValid && !existingValid)
                {
                    map[key] = rend;
                    Debug.Log($"ℹ️ Duplikat nama '{rend.gameObject.name}' — pakai yang punya material valid.");
                }
                else
                {
                    Debug.Log($"ℹ️ Duplikat nama '{rend.gameObject.name}' — tetap pakai yang pertama.");
                }
            }
        }

        return map;
    }

    private bool PunyaMaterialValid(Renderer rend)
    {
        if (rend == null) return false;

        foreach (Material mat in rend.sharedMaterials)
        {
            if (mat != null)
            {
                string path = AssetDatabase.GetAssetPath(mat);
                bool builtIn = string.IsNullOrEmpty(path) || path.StartsWith("Library/");
                if (!builtIn) return true;
            }
        }

        return false;
    }

    private void ExecuteCek()
    {
        hasilCek = "";

        if (parentA == null || parentB == null)
        {
            hasilCek = "⚠️ Isi Parent A dan Parent B terlebih dahulu!";
            pesanType = MessageType.Warning;
            return;
        }

        var mapA = AmbilRendererMap(parentA);
        var mapB = AmbilRendererMap(parentB);

        int cocok = 0;
        int tidakCocok = 0;
        List<string> listCocok = new List<string>();
        List<string> listTidakCocok = new List<string>();

        foreach (var kvp in mapB)
        {
            if (mapA.ContainsKey(kvp.Key))
            {
                cocok++;
                listCocok.Add($"  ✔ {mapA[kvp.Key].gameObject.name}  →  {kvp.Value.gameObject.name}");
            }
            else
            {
                tidakCocok++;
                listTidakCocok.Add($"  ✘ {kvp.Value.gameObject.name} (tidak ada pasangan di A)");
            }
        }

        string hasil = $"Cocok: {cocok} | Tidak cocok: {tidakCocok}\n\n";

        if (listCocok.Count > 0)
            hasil += "MATCH:\n" + string.Join("\n", listCocok);

        if (listTidakCocok.Count > 0)
            hasil += "\n\nTIDAK ADA PASANGAN:\n" + string.Join("\n", listTidakCocok);

        hasilCek = hasil;
        pesanType = tidakCocok == 0 ? MessageType.Info : MessageType.Warning;
        Repaint();
    }

    private void ExecuteCopy()
    {
        hasilCek = "";

        if (parentA == null || parentB == null)
        {
            Debug.LogWarning("⚠️ Isi Parent A dan Parent B terlebih dahulu!");
            return;
        }

        var mapA = AmbilRendererMap(parentA);
        var mapB = AmbilRendererMap(parentB);

        int berhasil = 0;
        int tidakCocok = 0;

        foreach (var kvp in mapB)
        {
            Renderer rendB = kvp.Value;

            if (!mapA.TryGetValue(kvp.Key, out Renderer rendA))
            {
                tidakCocok++;
                Debug.LogWarning($"⚠️ Tidak ada pasangan untuk: {rendB.gameObject.name}");
                continue;
            }

            Undo.RecordObject(rendB, "Material Copy By Name");
            rendB.sharedMaterials = rendA.sharedMaterials;
            EditorUtility.SetDirty(rendB);
            berhasil++;
        }

        Debug.Log($"<b>Selesai!</b> {berhasil} renderer berhasil disalin, {tidakCocok} tidak ada pasangan.");
    }
}