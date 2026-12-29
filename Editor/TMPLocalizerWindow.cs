using UnityEngine;
using UnityEditor;
using TMPro;
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor.SceneManagement;

public class TMPLocalizerWindow : EditorWindow
{
    [System.Serializable]
    public class TextItem
    {
        public TextMeshProUGUI targetTMP;
        public string originalEnglish;
        public string translatedIndonesian;
    }

    private List<TextItem> itemList = new List<TextItem>();
    private Vector2 scrollPos;
    private string searchFilter = "";

    // Fitur Kamus CSV
    private bool exactMatchOnly = true;

    // Fitur Manual Find & Replace
    private string findText = "";
    private string replaceText = "";
    private bool matchCase = false;
    private bool targetOriginalEnglish = true;

    [MenuItem("Tools/Localization/TMP Scene Localizer")]
    public static void ShowWindow()
    {
        GetWindow<TMPLocalizerWindow>("TMP Localizer");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(5);
        GUILayout.Label("Alur Kerja Penerjemahan Teks Scene", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("1. Scan All TMP in Scene", GUILayout.Height(30)))
        {
            ScanSceneTexts();
        }
        if (GUILayout.Button("4. Apply to Scene (Save)", GUILayout.Height(30)))
        {
            ApplyTranslations();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(5);

        // Panel Kamus CSV
        EditorGUILayout.BeginVertical("box");
        GUILayout.Label("2. Kamus Otomatis dari CSV (Google Sheets)", EditorStyles.boldLabel);
        exactMatchOnly = EditorGUILayout.ToggleLeft("Hanya ganti jika 100% cocok (Cegah kalimat terjemahan campur)", exactMatchOnly);

        EditorGUILayout.Space(3);
        if (GUILayout.Button("Pilih Kamus CSV & Ganti Otomatis", GUILayout.Height(28)))
        {
            AutoTranslateFromDictionaryCSV();
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Panel Sync Manual CSV
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Export Current List to CSV"))
        {
            ExportToCSV();
        }
        if (GUILayout.Button("Import / Sync from CSV"))
        {
            ImportFromCSV();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(10);
        DrawManualFindAndReplaceSection();

        EditorGUILayout.Space(5);
        searchFilter = EditorGUILayout.TextField("Filter Tampilan (Search):", searchFilter);
        EditorGUILayout.Space(5);

        // List View Elemen Teks
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        for (int i = 0; i < itemList.Count; i++)
        {
            var item = itemList[i];
            if (item.targetTMP == null) continue;

            if (!string.IsNullOrEmpty(searchFilter))
            {
                bool matchName = item.targetTMP.gameObject.name.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchEn = item.originalEnglish.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchId = item.translatedIndonesian.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!matchName && !matchEn && !matchId) continue;
            }

            EditorGUILayout.BeginVertical("box");

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"<b>[{i + 1}] {item.targetTMP.gameObject.name}</b>", GetRichLabelStyle());
            if (GUILayout.Button("Select in Hierarchy", GUILayout.Width(130)))
            {
                Selection.activeGameObject = item.targetTMP.gameObject;
                EditorGUIUtility.PingObject(item.targetTMP.gameObject);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("English (Original):", EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(item.originalEnglish, EditorStyles.textArea, GUILayout.Height(EditorGUIUtility.singleLineHeight * 1.5f));

            EditorGUILayout.LabelField("Indonesian (Terjemahan):", EditorStyles.miniBoldLabel);
            item.translatedIndonesian = EditorGUILayout.TextArea(item.translatedIndonesian, GUILayout.MinHeight(35));

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(5);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawManualFindAndReplaceSection()
    {
        EditorGUILayout.BeginVertical("helpbox");
        GUILayout.Label("Find & Replace Manual (Kustom)", EditorStyles.boldLabel);

        findText = EditorGUILayout.TextField("Cari Kata:", findText);
        replaceText = EditorGUILayout.TextField("Ganti Dengan:", replaceText);

        EditorGUILayout.BeginHorizontal();
        matchCase = EditorGUILayout.ToggleLeft("Match Case", matchCase, GUILayout.Width(100));
        targetOriginalEnglish = EditorGUILayout.ToggleLeft("Cari di English -> Isi ke Indonesian", targetOriginalEnglish);
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Replace All (Manual)", GUILayout.Height(24)))
        {
            ExecuteManualFindAndReplace();
        }
        EditorGUILayout.EndVertical();
    }

    private void AutoTranslateFromDictionaryCSV()
    {
        if (itemList.Count == 0)
        {
            EditorUtility.DisplayDialog("Peringatan", "Silakan klik '1. Scan All TMP in Scene' terlebih dahulu!", "OK");
            return;
        }

        string path = EditorUtility.OpenFilePanel("Pilih File Kamus CSV (English,Indonesian)", "", "csv");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

        string fileContent = ReadAllTextNonLocking(path);
        if (string.IsNullOrWhiteSpace(fileContent)) return;

        List<List<string>> table = ParseFullCSV(fileContent);
        if (table.Count <= 1) return;

        List<KeyValuePair<string, string>> dictionary = new List<KeyValuePair<string, string>>();
        List<string> header = table[0];
        int enCol = -1;
        int idCol = -1;

        for (int c = 0; c < header.Count; c++)
        {
            string colName = header[c].Trim().ToLower();
            if (colName.Contains("eng")) enCol = c;
            else if (colName.Contains("ind") || colName.Contains("ina") || colName.Contains("terjemah")) idCol = c;
        }

        if (enCol == -1 || idCol == -1)
        {
            enCol = 0;
            idCol = 1;
        }

        for (int i = 1; i < table.Count; i++)
        {
            List<string> row = table[i];
            if (row.Count > Mathf.Max(enCol, idCol))
            {
                string enWord = row[enCol].Trim();
                string idWord = row[idCol].Trim();

                if (!string.IsNullOrEmpty(enWord) && !string.IsNullOrEmpty(idWord))
                {
                    dictionary.Add(new KeyValuePair<string, string>(enWord, idWord));
                }
            }
        }

        dictionary.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));

        int matchedCount = 0;

        foreach (var item in itemList)
        {
            string originalClean = NormalizeText(item.originalEnglish);
            bool found = false;

            // Prioritas 1: Exact Match (kalimat utuh)
            foreach (var pair in dictionary)
            {
                string dictKeyClean = NormalizeText(pair.Key);
                if (string.Equals(originalClean, dictKeyClean, StringComparison.OrdinalIgnoreCase))
                {
                    item.translatedIndonesian = pair.Value.Replace("\\n", "\n").Trim();
                    matchedCount++;
                    found = true;
                    break;
                }
            }

            // Prioritas 2: Substring/Sub-kalimat (jika exactMatchOnly tidak aktif)
            if (!found && !exactMatchOnly)
            {
                string currentText = string.IsNullOrEmpty(item.translatedIndonesian) ? item.originalEnglish : item.translatedIndonesian;
                bool replaced = false;

                foreach (var pair in dictionary)
                {
                    string searchPhrase = NormalizeText(pair.Key);
                    if (string.IsNullOrEmpty(searchPhrase)) continue;

                    if (currentText.IndexOf(searchPhrase, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        currentText = Regex.Replace(currentText, Regex.Escape(searchPhrase), pair.Value.Replace("\\n", "\n").Trim(), RegexOptions.IgnoreCase);
                        replaced = true;
                    }
                }

                if (replaced)
                {
                    item.translatedIndonesian = currentText;
                    matchedCount++;
                }
            }
        }

        GUI.FocusControl(null);
        EditorUtility.DisplayDialog("Kamus Diterapkan", $"Selesai! Berhasil mencocokkan {matchedCount} teks berdasarkan kamus.", "OK");
    }

    private void ExecuteManualFindAndReplace()
    {
        if (string.IsNullOrEmpty(findText)) return;

        int count = 0;
        RegexOptions options = matchCase ? RegexOptions.None : RegexOptions.IgnoreCase;

        foreach (var item in itemList)
        {
            if (targetOriginalEnglish)
            {
                if (Regex.IsMatch(item.originalEnglish, Regex.Escape(findText), options))
                {
                    string baseText = string.IsNullOrEmpty(item.translatedIndonesian) ? item.originalEnglish : item.translatedIndonesian;
                    item.translatedIndonesian = Regex.Replace(baseText, Regex.Escape(findText), replaceText, options);
                    count++;
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(item.translatedIndonesian) && Regex.IsMatch(item.translatedIndonesian, Regex.Escape(findText), options))
                {
                    item.translatedIndonesian = Regex.Replace(item.translatedIndonesian, Regex.Escape(findText), replaceText, options);
                    count++;
                }
            }
        }

        GUI.FocusControl(null);
        EditorUtility.DisplayDialog("Selesai", $"Berhasil mengganti kata pada {count} item!", "OK");
    }

    private void ScanSceneTexts()
    {
        itemList.Clear();
        TextMeshProUGUI[] tmps = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>();

        foreach (var t in tmps)
        {
            if (EditorUtility.IsPersistent(t.transform.root.gameObject)) continue;
            if (string.IsNullOrWhiteSpace(t.text)) continue;

            itemList.Add(new TextItem
            {
                targetTMP = t,
                originalEnglish = t.text,
                translatedIndonesian = ""
            });
        }
    }

    private void ApplyTranslations()
    {
        int appliedCount = 0;
        foreach (var item in itemList)
        {
            if (item.targetTMP != null && !string.IsNullOrWhiteSpace(item.translatedIndonesian))
            {
                Undo.RecordObject(item.targetTMP, "Translate TMP to Indonesian");
                item.targetTMP.text = item.translatedIndonesian;
                EditorUtility.SetDirty(item.targetTMP);
                appliedCount++;
            }
        }

        if (appliedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        EditorUtility.DisplayDialog("Sukses", $"Berhasil menerapkan {appliedCount} teks ke scene!", "OK");
    }

    private void ExportToCSV()
    {
        string path = EditorUtility.SaveFilePanel("Export ke CSV", "", "Scene_TMP_Translations.csv", "csv");
        if (string.IsNullOrEmpty(path)) return;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("English,Indonesian,GameObjectName,InstanceID");

        foreach (var item in itemList)
        {
            if (item.targetTMP == null) continue;
            string cleanEn = item.originalEnglish.Replace("\"", "\"\"").Replace("\r\n", "\\n").Replace("\n", "\\n");
            string cleanId = item.translatedIndonesian.Replace("\"", "\"\"").Replace("\r\n", "\\n").Replace("\n", "\\n");
            sb.AppendLine($"\"{cleanEn}\",\"{cleanId}\",\"{item.targetTMP.gameObject.name}\",\"{item.targetTMP.GetInstanceID()}\"");
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        EditorUtility.DisplayDialog("Export Berhasil", $"Data tersimpan di:\n{path}", "OK");
    }

    private void ImportFromCSV()
    {
        string path = EditorUtility.OpenFilePanel("Pilih File CSV Terjemahan", "", "csv");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

        string fileContent = ReadAllTextNonLocking(path);
        if (string.IsNullOrWhiteSpace(fileContent)) return;

        List<List<string>> table = ParseFullCSV(fileContent);
        if (table.Count <= 1)
        {
            EditorUtility.DisplayDialog("Error", "File CSV kosong atau hanya memiliki header.", "OK");
            return;
        }

        List<string> header = table[0];
        int idCol = -1;
        int indCol = -1;

        for (int i = 0; i < header.Count; i++)
        {
            string colName = header[i].Trim().ToLower();
            if (colName.Contains("instanceid") || colName.Contains("id")) idCol = i;
            else if (colName.Contains("ind") || colName.Contains("terjemah")) indCol = i;
        }

        if (idCol == -1) idCol = 3;
        if (indCol == -1) indCol = 1;

        Dictionary<string, string> translationMap = new Dictionary<string, string>();

        for (int r = 1; r < table.Count; r++)
        {
            List<string> row = table[r];
            if (row.Count > Mathf.Max(idCol, indCol))
            {
                string instanceId = row[idCol].Trim();
                string indonesianText = row[indCol];

                if (!string.IsNullOrEmpty(instanceId) && !string.IsNullOrEmpty(indonesianText))
                {
                    string cleanText = indonesianText
                        .Replace("\\n", "\n")
                        .Replace("\r\n", "\n")
                        .Replace('\u00A0', ' ');

                    translationMap[instanceId] = cleanText;
                }
            }
        }

        int filledCount = 0;
        foreach (var item in itemList)
        {
            if (item.targetTMP == null) continue;

            string currentId = item.targetTMP.GetInstanceID().ToString();
            if (translationMap.TryGetValue(currentId, out string translatedText))
            {
                item.translatedIndonesian = translatedText;
                filledCount++;
            }
        }

        GUI.FocusControl(null);
        EditorUtility.DisplayDialog("Import Berhasil", $"Berhasil memuat {filledCount} terjemahan ke Editor window!", "OK");
    }

    // Parser CSV dengan dukungan string multiline di dalam tanda kutip
    private List<List<string>> ParseFullCSV(string csvText)
    {
        List<List<string>> records = new List<List<string>>();
        List<string> currentRecord = new List<string>();
        StringBuilder currentField = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csvText.Length; i++)
        {
            char c = csvText[i];

            if (c == '\"')
            {
                if (inQuotes && i + 1 < csvText.Length && csvText[i + 1] == '\"')
                {
                    currentField.Append('\"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                currentRecord.Add(currentField.ToString());
                currentField.Clear();
            }
            else if ((c == '\r' || c == '\n') && !inQuotes)
            {
                if (c == '\r' && i + 1 < csvText.Length && csvText[i + 1] == '\n')
                {
                    i++;
                }
                currentRecord.Add(currentField.ToString());
                currentField.Clear();

                if (currentRecord.Count > 0)
                {
                    records.Add(new List<string>(currentRecord));
                    currentRecord = new List<string>();
                }
            }
            else
            {
                currentField.Append(c);
            }
        }

        if (currentField.Length > 0 || currentRecord.Count > 0)
        {
            currentRecord.Add(currentField.ToString());
            records.Add(currentRecord);
        }

        return records;
    }

    // Membaca file tanpa terkunci oleh Excel / aplikasi eksternal
    private string ReadAllTextNonLocking(string filePath)
    {
        using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (StreamReader reader = new StreamReader(fs, Encoding.UTF8))
        {
            return reader.ReadToEnd();
        }
    }

    private string NormalizeText(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        string text = input.Replace("\\n", "\n").Replace("\r\n", "\n");
        text = text.Replace('\u00A0', ' ');
        return text.Trim();
    }

    private GUIStyle GetRichLabelStyle()
    {
        GUIStyle style = new GUIStyle(EditorStyles.label);
        style.richText = true;
        return style;
    }
}