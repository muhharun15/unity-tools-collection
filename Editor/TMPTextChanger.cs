using UnityEngine;
using UnityEditor;
using TMPro;
using System.Collections.Generic;

public class TMPListTextChanger : EditorWindow
{
    [System.Serializable]
    public class TextEntry
    {
        public string gameObjectName = "Text (TMP)";
        public string newTextContent = "Teks Baru";
    }

    // Class wrapper karena JsonUtility tidak bisa langsung meng-serialize List utama
    [System.Serializable]
    public class SaveDataWrapper
    {
        public List<TextEntry> entries = new List<TextEntry>();
    }

    private List<TextEntry> textEntries = new List<TextEntry>();
    private Vector2 scrollPosition;
    
    // Key unik untuk menyimpan data di EditorPrefs
    private const string SAVE_KEY = "TMPListTextChanger_SavedData";

    [MenuItem("Tools/Change Multiple TMP Texts")]
    public static void ShowWindow()
    {
        GetWindow<TMPListTextChanger>("Batch TMP Changer");
    }

    // Dipanggil saat Window dibuka
    private void OnEnable()
    {
        LoadData();

        // Jika data yang dimuat kosong, berikan 1 item default
        if (textEntries.Count == 0)
        {
            textEntries.Add(new TextEntry());
        }
    }

    // Dipanggil saat Window ditutup
    private void OnDisable()
    {
        SaveData();
    }

    private void OnGUI()
    {
        GUILayout.Label("Pengaturan Ubah Banyak Teks TMP (Auto-Save)", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        // Cek jika ada perubahan input di dalam Editor
        EditorGUI.BeginChangeCheck();

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        for (int i = 0; i < textEntries.Count; i++)
        {
            EditorGUILayout.BeginVertical("box");
            
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Item {i + 1}", EditorStyles.boldLabel);
            
            if (GUILayout.Button("X", GUILayout.Width(25)))
            {
                textEntries.RemoveAt(i);
                i--;
                GUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                continue;
            }
            GUILayout.EndHorizontal();

            textEntries[i].gameObjectName = EditorGUILayout.TextField("Nama GameObject", textEntries[i].gameObjectName);
            textEntries[i].newTextContent = EditorGUILayout.TextField("Isi Teks Baru", textEntries[i].newTextContent);

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space();
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.Space();

        // Jika user mengetik sesuatu atau menghapus item, otomatis save
        if (EditorGUI.EndChangeCheck())
        {
            SaveData();
        }

        GUILayout.BeginHorizontal();
        
        if (GUILayout.Button("Tambah Item (+)", GUILayout.Height(30)))
        {
            textEntries.Add(new TextEntry());
            SaveData(); // Save saat menambah item
        }

        GUI.backgroundColor = Color.green;
        if (GUILayout.Button("Ubah Semua Teks", GUILayout.Height(30)))
        {
            ApplyAllTextChanges();
        }
        GUI.backgroundColor = Color.white;

        GUILayout.EndHorizontal();
    }

    private void ApplyAllTextChanges()
    {
        int successCount = 0;

        foreach (var entry in textEntries)
        {
            if (string.IsNullOrEmpty(entry.gameObjectName)) continue;

            GameObject targetObject = GameObject.Find(entry.gameObjectName);

            if (targetObject != null)
            {
                TextMeshProUGUI tmpUI = targetObject.GetComponent<TextMeshProUGUI>();

                if (tmpUI != null)
                {
                    Undo.RecordObject(tmpUI, "Batch Change TMP Text");
                    tmpUI.text = entry.newTextContent;
                    EditorUtility.SetDirty(tmpUI);
                    
                    successCount++;
                    Debug.Log($"[Berhasil] '{entry.gameObjectName}' diubah menjadi '{entry.newTextContent}'.");
                }
                else
                {
                    Debug.LogWarning($"[Gagal] GameObject '{entry.gameObjectName}' ditemukan, tapi tidak memiliki TextMeshProUGUI.");
                }
            }
            else
            {
                Debug.LogError($"[Tidak Ditemukan] GameObject '{entry.gameObjectName}' tidak ada di Scene.");
            }
        }

        Debug.Log($"<b>[Selesai]</b> Berhasil mengubah {successCount} dari {textEntries.Count} item.");
    }

    // Fungsi untuk Menyimpan Data ke EditorPrefs
    private void SaveData()
    {
        SaveDataWrapper wrapper = new SaveDataWrapper();
        wrapper.entries = textEntries;

        // Mengubah list menjadi string JSON
        string json = JsonUtility.ToJson(wrapper);
        
        // Menyimpan string JSON ke dalam registri internal Unity Editor
        EditorPrefs.SetString(SAVE_KEY, json);
    }

    // Fungsi untuk Memuat Data dari EditorPrefs
    private void LoadData()
    {
        // Cek apakah ada data yang pernah disimpan sebelumnya
        if (EditorPrefs.HasKey(SAVE_KEY))
        {
            string json = EditorPrefs.GetString(SAVE_KEY);
            
            // Mengubah kembali string JSON menjadi List
            SaveDataWrapper wrapper = JsonUtility.FromJson<SaveDataWrapper>(json);
            
            if (wrapper != null && wrapper.entries != null)
            {
                textEntries = wrapper.entries;
            }
        }
    }
}