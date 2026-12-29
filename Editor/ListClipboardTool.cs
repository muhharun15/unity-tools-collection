using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Taruh file ini di dalam folder "Assets/Editor/" pada project Unity 2018 DAN 2022.
// Berguna untuk copy isi List/Array primitif (int, float, string, bool)
// dari satu project ke project lain meskipun nama script/class-nya berbeda,
// karena tool ini bekerja langsung di level SerializedProperty (tipe data),
// bukan berdasarkan nama field/class.
public class ListClipboardTool : EditorWindow
{
    private GameObject targetObject;
    private int selectedComponentIndex;
    private int selectedFieldIndex;

    [MenuItem("Tools/List Clipboard Tool")]
    public static void ShowWindow()
    {
        GetWindow<ListClipboardTool>("List Clipboard");
    }

    private void OnGUI()
    {
        targetObject = (GameObject)EditorGUILayout.ObjectField("Target GameObject", targetObject, typeof(GameObject), true);
        if (targetObject == null)
        {
            EditorGUILayout.HelpBox("Drag GameObject yang punya component & list yang mau di-copy/paste.", MessageType.Info);
            return;
        }

        Component[] components = targetObject.GetComponents<Component>().Where(c => c != null).ToArray();
        if (components.Length == 0) return;

        string[] componentNames = components.Select(c => c.GetType().Name).ToArray();
        selectedComponentIndex = Mathf.Clamp(selectedComponentIndex, 0, componentNames.Length - 1);
        selectedComponentIndex = EditorGUILayout.Popup("Component", selectedComponentIndex, componentNames);

        Component targetComponent = components[selectedComponentIndex];
        SerializedObject so = new SerializedObject(targetComponent);

        List<SerializedProperty> listProps = new List<SerializedProperty>();
        SerializedProperty iterator = so.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            // isArray true juga untuk string, jadi string di-exclude di sini
            if (iterator.isArray && iterator.propertyType != SerializedPropertyType.String)
            {
                listProps.Add(iterator.Copy());
            }
        }

        if (listProps.Count == 0)
        {
            EditorGUILayout.HelpBox("Tidak ada field List/Array primitif di component ini.", MessageType.Warning);
            return;
        }

        string[] fieldNames = listProps.Select(p => p.displayName).ToArray();
        selectedFieldIndex = Mathf.Clamp(selectedFieldIndex, 0, fieldNames.Length - 1);
        selectedFieldIndex = EditorGUILayout.Popup("List Field", selectedFieldIndex, fieldNames);

        SerializedProperty targetProp = listProps[selectedFieldIndex];

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Ukuran list saat ini: {targetProp.arraySize}");
        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Copy ke Clipboard", GUILayout.Height(30)))
        {
            CopyListToClipboard(targetProp);
        }
        if (GUILayout.Button("Paste dari Clipboard", GUILayout.Height(30)))
        {
            PasteListFromClipboard(so, targetProp);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        if (GUILayout.Button("Tampilkan isi Clipboard saat ini"))
        {
            string clip = EditorGUIUtility.systemCopyBuffer;
            string message = string.IsNullOrEmpty(clip)
                ? "Clipboard KOSONG (belum ada yang di-copy, atau systemCopyBuffer belum terisi)."
                : $"Panjang: {clip.Length} karakter\n\n{clip}";

            Debug.Log("[ListClipboardTool] Isi Clipboard:\n" + message);
            EditorUtility.DisplayDialog("Isi Clipboard", message, "OK");
        }
    }

    private void CopyListToClipboard(SerializedProperty listProp)
    {
        List<string> values = new List<string>();
        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty element = listProp.GetArrayElementAtIndex(i);
            values.Add(GetElementAsJsonToken(element));
        }
        string json = "[" + string.Join(",", values) + "]";
        EditorGUIUtility.systemCopyBuffer = json;
        Debug.Log($"[ListClipboardTool] {listProp.arraySize} item disalin ke clipboard:\n{json}");
    }

    private string GetElementAsJsonToken(SerializedProperty element)
    {
        switch (element.propertyType)
        {
            case SerializedPropertyType.Integer:
                return element.intValue.ToString(CultureInfo.InvariantCulture);
            case SerializedPropertyType.Float:
                return element.floatValue.ToString(CultureInfo.InvariantCulture);
            case SerializedPropertyType.Boolean:
                return element.boolValue ? "true" : "false";
            case SerializedPropertyType.String:
                return "\"" + element.stringValue.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            default:
                Debug.LogWarning($"[ListClipboardTool] Tipe {element.propertyType} tidak didukung, dilewati.");
                return "null";
        }
    }

    private void PasteListFromClipboard(SerializedObject so, SerializedProperty listProp)
    {
        string clipboard = EditorGUIUtility.systemCopyBuffer;
        if (string.IsNullOrEmpty(clipboard) || !clipboard.TrimStart().StartsWith("["))
        {
            Debug.LogError("[ListClipboardTool] Clipboard tidak berisi data list yang valid (harus format [item,item,...]).");
            return;
        }

        List<string> tokens = ParseJsonArray(clipboard.Trim());
        Undo.RecordObject(so.targetObject, "Paste List From Clipboard");

        listProp.arraySize = tokens.Count;
        for (int i = 0; i < tokens.Count; i++)
        {
            SerializedProperty element = listProp.GetArrayElementAtIndex(i);
            SetElementFromToken(element, tokens[i]);
        }

        so.ApplyModifiedProperties();
        Debug.Log($"[ListClipboardTool] Berhasil paste {tokens.Count} item ke '{listProp.displayName}'.");
    }

    private void SetElementFromToken(SerializedProperty element, string token)
    {
        token = token.Trim();
        switch (element.propertyType)
        {
            case SerializedPropertyType.Integer:
                if (int.TryParse(token, NumberStyles.Any, CultureInfo.InvariantCulture, out int intVal))
                    element.intValue = intVal;
                break;
            case SerializedPropertyType.Float:
                if (float.TryParse(token, NumberStyles.Any, CultureInfo.InvariantCulture, out float floatVal))
                    element.floatValue = floatVal;
                break;
            case SerializedPropertyType.Boolean:
                element.boolValue = token == "true";
                break;
            case SerializedPropertyType.String:
                string unquoted = token;
                if (unquoted.Length >= 2 && unquoted.StartsWith("\"") && unquoted.EndsWith("\""))
                    unquoted = unquoted.Substring(1, unquoted.Length - 2);
                element.stringValue = unquoted.Replace("\\\"", "\"").Replace("\\\\", "\\");
                break;
        }
    }

    // Parser sederhana untuk array JSON satu-dimensi, aman terhadap koma di dalam string.
    private List<string> ParseJsonArray(string json)
    {
        List<string> result = new List<string>();
        if (json.Length < 2) return result;

        string inner = json.Substring(1, json.Length - 2); // buang [ dan ]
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
