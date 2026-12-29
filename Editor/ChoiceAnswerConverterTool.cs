using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Taruh file ini di dalam folder "Assets/Editor/" pada kedua project Unity.
// Tool ini dapat:
// 1. Mengonversi List Multiple Choice (String |) + Index (Int) langsung di Inspector.
// 2. Mengonversi & menyalin (Copy) teks jawaban langsung ke Clipboard dalam format JSON array.
// 3. Menempelkan (Paste) data dari Clipboard ke List<string> di project target.
public class ChoiceAnswerClipboardTool : EditorWindow
{
    private GameObject targetObject;
    private int selectedComponentIndex;

    private int selectedChoiceFieldIndex;
    private int selectedAnswerFieldIndex;
    private int selectedTargetStringFieldIndex;

    [MenuItem("Tools/Choice Answer Clipboard Tool")]
    public static void ShowWindow()
    {
        GetWindow<ChoiceAnswerClipboardTool>("Choice Answer Clipboard");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Choice Answer Converter & Clipboard Tool", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Tool untuk mengonversi index jawaban (int) ke teks lengkap pilihan ganda, serta menyalin (Copy) dan menempelkan (Paste) hasilnya antar project.", MessageType.Info);
        EditorGUILayout.Space();

        targetObject = (GameObject)EditorGUILayout.ObjectField("Target GameObject", targetObject, typeof(GameObject), true);
        if (targetObject == null)
        {
            EditorGUILayout.HelpBox("Drag GameObject yang berisi component target di sini.", MessageType.Warning);
            return;
        }

        Component[] components = targetObject.GetComponents<Component>().Where(c => c != null).ToArray();
        if (components.Length == 0) return;

        string[] componentNames = components.Select(c => c.GetType().Name).ToArray();
        selectedComponentIndex = Mathf.Clamp(selectedComponentIndex, 0, componentNames.Length - 1);
        selectedComponentIndex = EditorGUILayout.Popup("Component", selectedComponentIndex, componentNames);

        Component targetComponent = components[selectedComponentIndex];
        SerializedObject so = new SerializedObject(targetComponent);

        List<SerializedProperty> stringLists = new List<SerializedProperty>();
        List<SerializedProperty> intLists = new List<SerializedProperty>();

        SerializedProperty iterator = so.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iterator.isArray && iterator.propertyType != SerializedPropertyType.String)
            {
                if (iterator.arraySize > 0)
                {
                    SerializedProperty elem = iterator.GetArrayElementAtIndex(0);
                    if (elem.propertyType == SerializedPropertyType.String)
                        stringLists.Add(iterator.Copy());
                    else if (elem.propertyType == SerializedPropertyType.Integer)
                        intLists.Add(iterator.Copy());
                }
                else
                {
                    stringLists.Add(iterator.Copy());
                    intLists.Add(iterator.Copy());
                }
            }
        }

        // --- SECTION 1: CONVERT & COPY (PROJECT SUMBER) ---
        EditorGUILayout.LabelField("1. Konversi & Copy Teks Jawaban (Project Sumber)", EditorStyles.boldLabel);

        if (stringLists.Count > 0 && intLists.Count > 0)
        {
            string[] stringFieldNames = stringLists.Select(p => p.displayName).ToArray();
            string[] intFieldNames = intLists.Select(p => p.displayName).ToArray();

            selectedChoiceFieldIndex = Mathf.Clamp(selectedChoiceFieldIndex, 0, stringFieldNames.Length - 1);
            selectedChoiceFieldIndex = EditorGUILayout.Popup("List Soal Choice (String)", selectedChoiceFieldIndex, stringFieldNames);

            selectedAnswerFieldIndex = Mathf.Clamp(selectedAnswerFieldIndex, 0, intFieldNames.Length - 1);
            selectedAnswerFieldIndex = EditorGUILayout.Popup("List Index Jawaban (Int)", selectedAnswerFieldIndex, intFieldNames);

            if (GUILayout.Button("Konversi & Copy Teks Jawaban ke Clipboard", GUILayout.Height(30)))
            {
                ConvertAndCopyToClipboard(stringLists[selectedChoiceFieldIndex], intLists[selectedAnswerFieldIndex]);
            }
        }
        else
        {
            EditorGUILayout.HelpBox("Butuh minimal 1 List String (Soal) dan 1 List Int (Index Jawaban) untuk fitur Konversi.", MessageType.None);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

        // --- SECTION 2: PASTE TO TARGET (PROJECT TUJUAN) ---
        EditorGUILayout.LabelField("2. Paste Teks Jawaban dari Clipboard (Project Target)", EditorStyles.boldLabel);

        if (stringLists.Count > 0)
        {
            string[] stringFieldNames = stringLists.Select(p => p.displayName).ToArray();

            selectedTargetStringFieldIndex = Mathf.Clamp(selectedTargetStringFieldIndex, 0, stringFieldNames.Length - 1);
            selectedTargetStringFieldIndex = EditorGUILayout.Popup("Target List Field (String)", selectedTargetStringFieldIndex, stringFieldNames);

            if (GUILayout.Button("Paste dari Clipboard ke Target List", GUILayout.Height(30)))
            {
                PasteListFromClipboard(so, stringLists[selectedTargetStringFieldIndex]);
            }
        }
        else
        {
            EditorGUILayout.HelpBox("Tidak ada List<string> yang ditemukan di komponen ini untuk di-paste.", MessageType.Warning);
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Cek Isi Clipboard Saat Ini"))
        {
            string clip = EditorGUIUtility.systemCopyBuffer;
            string message = string.IsNullOrEmpty(clip)
                ? "Clipboard KOSONG."
                : $"Panjang: {clip.Length} karakter\n\n{clip}";

            Debug.Log("[ChoiceAnswerClipboardTool] Isi Clipboard:\n" + message);
            EditorUtility.DisplayDialog("Isi Clipboard", message, "OK");
        }
    }

    private void ConvertAndCopyToClipboard(SerializedProperty choiceProp, SerializedProperty answerProp)
    {
        int count = Mathf.Min(choiceProp.arraySize, answerProp.arraySize);
        if (count == 0)
        {
            EditorUtility.DisplayDialog("Peringatan", "Salah satu List soal/jawaban kosong!", "OK");
            return;
        }

        List<string> resultList = new List<string>();

        for (int i = 0; i < count; i++)
        {
            string rawChoice = choiceProp.GetArrayElementAtIndex(i).stringValue;
            int answerIndex = answerProp.GetArrayElementAtIndex(i).intValue;

            string[] options = rawChoice.Split('|');

            if (answerIndex >= 0 && answerIndex < options.Length)
            {
                resultList.Add(options[answerIndex].Trim());
            }
            else
            {
                resultList.Add($"[Index {answerIndex} Invalid]");
            }
        }

        // Format ke JSON Array
        string json = "[" + string.Join(",", resultList.Select(s => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"")) + "]";
        EditorGUIUtility.systemCopyBuffer = json;

        Debug.Log($"[ChoiceAnswerClipboardTool] Berhasil menyalin {count} teks jawaban ke clipboard:\n{json}");
        EditorUtility.DisplayDialog("Sukses Copy", $"{count} teks jawaban telah dikonversi & disalin ke clipboard!\n\nAnda bisa langsung buka Project Unity lain lalu Paste.", "OK");
    }

    private void PasteListFromClipboard(SerializedObject so, SerializedProperty listProp)
    {
        string clipboard = EditorGUIUtility.systemCopyBuffer;
        if (string.IsNullOrEmpty(clipboard) || !clipboard.TrimStart().StartsWith("["))
        {
            Debug.LogError("[ChoiceAnswerClipboardTool] Clipboard tidak berisi data JSON Array yang valid.");
            EditorUtility.DisplayDialog("Error", "Clipboard tidak berisi data list JSON yang valid (harus diawali '[').", "OK");
            return;
        }

        List<string> tokens = ParseJsonArray(clipboard.Trim());
        Undo.RecordObject(so.targetObject, "Paste Choice Text List From Clipboard");

        listProp.arraySize = tokens.Count;
        for (int i = 0; i < tokens.Count; i++)
        {
            SerializedProperty element = listProp.GetArrayElementAtIndex(i);
            string unquoted = tokens[i].Trim();
            if (unquoted.Length >= 2 && unquoted.StartsWith("\"") && unquoted.EndsWith("\""))
                unquoted = unquoted.Substring(1, unquoted.Length - 2);

            element.stringValue = unquoted.Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        so.ApplyModifiedProperties();
        Debug.Log($"[ChoiceAnswerClipboardTool] Berhasil paste {tokens.Count} item teks jawaban ke '{listProp.displayName}'.");
        EditorUtility.DisplayDialog("Sukses Paste", $"Berhasil paste {tokens.Count} teks jawaban ke field '{listProp.displayName}'!", "OK");
    }

    private List<string> ParseJsonArray(string json)
    {
        List<string> result = new List<string>();
        if (json.Length < 2) return result;

        string inner = json.Substring(1, json.Length - 2);
        bool inString = false;
        StringBuilder sb = new StringBuilder();

        for (int i = 0; i < inner.Length; i++)
        {
            char c = inner[i];

            if (c == '"' && (i == 0 || inner[i - 1] != '\\'))
                inString = !inString;

            if (c == ',' && !inString)
            {
                result.Add(sb.ToString());
                sb.Clear();
                continue;
            }
            sb.Append(c);
        }
        if (sb.Length > 0) result.Add(sb.ToString());

        return result;
    }
}