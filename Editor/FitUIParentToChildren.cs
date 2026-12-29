// FitUIParentToChildren.cs
// Taruh di folder "Editor" mana saja (misal: Assets/Editor/FitUIParentToChildren.cs)
//
// Cara pakai (cepat, tanpa padding):
// 1. Select GameObject parent (harus punya RectTransform) yang isinya beberapa UI child
// 2. Menu bar -> Tools -> Fit UI Parent To Children -> Fit Selected (No Padding)
// 3. Ukuran parent otomatis menyesuaikan bounding box semua direct child-nya,
//    dan posisi child TIDAK berubah secara visual (cuma parent yang membungkus pas).
//
// Cara pakai (dengan padding / opsi lain):
// Menu bar -> Tools -> Fit UI Parent To Children -> Fit With Padding...
// Atur padding kiri/kanan/atas/bawah, lalu klik "Fit Selected"
//
// CATATAN / BATASAN:
// - Yang dihitung adalah DIRECT CHILD (anak langsung), bukan cucu/grandchildren.
// - Paling akurat kalau parent tidak di-rotate/di-scale aneh, dan child TIDAK
//   pakai anchor "stretch" ke parent (karena stretch akan auto berubah lagi
//   begitu parent di-resize, jadi hasil "fit"-nya bisa nggak sesuai ekspektasi).
// - Child dengan anchor titik tetap (bukan stretch) akan paling stabil hasilnya.

using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class FitUIParentToChildren : EditorWindow
{
    private static float padLeft = 0f;
    private static float padRight = 0f;
    private static float padTop = 0f;
    private static float padBottom = 0f;
    private static bool includeInactiveChildren = true;

    [MenuItem("Tools/Fit UI Parent To Children/Fit Selected (No Padding)")]
    private static void FitSelectedNoPadding()
    {
        RunFitOnSelection(0, 0, 0, 0, true);
    }

    [MenuItem("Tools/Fit UI Parent To Children/Fit With Padding...")]
    private static void OpenWindow()
    {
        GetWindow<FitUIParentToChildren>("Fit UI Parent To Children");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Padding (dalam unit UI / pixel)", EditorStyles.boldLabel);
        padLeft = EditorGUILayout.FloatField("Left", padLeft);
        padRight = EditorGUILayout.FloatField("Right", padRight);
        padTop = EditorGUILayout.FloatField("Top", padTop);
        padBottom = EditorGUILayout.FloatField("Bottom", padBottom);

        EditorGUILayout.Space();
        includeInactiveChildren = EditorGUILayout.Toggle("Include Inactive Children", includeInactiveChildren);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Select parent GameObject (punya RectTransform) di Hierarchy sebelum klik tombol di bawah.", MessageType.Info);
        EditorGUILayout.Space();

        if (GUILayout.Button("Fit Selected"))
        {
            RunFitOnSelection(padLeft, padRight, padTop, padBottom, includeInactiveChildren);
        }
    }

    private static void RunFitOnSelection(float left, float right, float top, float bottom, bool incInactive)
    {
        if (Selection.gameObjects.Length == 0)
        {
            EditorUtility.DisplayDialog("Fit UI Parent To Children", "Tidak ada GameObject yang diselect.", "OK");
            return;
        }

        int processed = 0;
        int skipped = 0;

        Undo.SetCurrentGroupName("Fit UI Parent To Children");
        int group = Undo.GetCurrentGroup();

        foreach (var go in Selection.gameObjects)
        {
            RectTransform parentRT = go.GetComponent<RectTransform>();
            if (parentRT == null)
            {
                skipped++;
                continue;
            }

            bool success = FitToChildren(parentRT, left, right, top, bottom, incInactive);
            if (success) processed++;
            else skipped++;
        }

        Undo.CollapseUndoOperations(group);

        EditorUtility.DisplayDialog(
            "Fit UI Parent To Children",
            $"Selesai.\nBerhasil di-resize: {processed}\nDilewati (tidak ada RectTransform / child kosong): {skipped}",
            "OK");
    }

    private static bool FitToChildren(RectTransform parent, float padLeftVal, float padRightVal, float padTopVal, float padBottomVal, bool incInactive)
    {
        List<RectTransform> children = new List<RectTransform>();
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (!incInactive && !child.gameObject.activeSelf) continue;

            RectTransform rt = child.GetComponent<RectTransform>();
            if (rt != null) children.Add(rt);
        }

        if (children.Count == 0) return false;

        // Hitung bounding box gabungan semua child dalam local space parent
        bool first = true;
        Vector2 min = Vector2.zero;
        Vector2 max = Vector2.zero;
        Vector3[] corners = new Vector3[4];

        foreach (var child in children)
        {
            child.GetWorldCorners(corners);
            for (int i = 0; i < 4; i++)
            {
                Vector3 localPoint = parent.InverseTransformPoint(corners[i]);
                if (first)
                {
                    min = localPoint;
                    max = localPoint;
                    first = false;
                }
                else
                {
                    min.x = Mathf.Min(min.x, localPoint.x);
                    min.y = Mathf.Min(min.y, localPoint.y);
                    max.x = Mathf.Max(max.x, localPoint.x);
                    max.y = Mathf.Max(max.y, localPoint.y);
                }
            }
        }

        // Terapkan padding
        min.x -= padLeftVal;
        min.y -= padBottomVal;
        max.x += padRightVal;
        max.y += padTopVal;

        Vector2 newSize = max - min;

        Undo.RecordObject(parent, "Fit To Children");
        foreach (var child in children)
        {
            Undo.RecordObject(child, "Fit To Children");
        }

        // Resize parent ke ukuran bounding box baru (pivot tetap di tempat yang sama)
        parent.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, newSize.x);
        parent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, newSize.y);

        // Setelah resize, rect.min lokal parent berubah karena pivot.
        // Hitung offset supaya rect baru benar-benar membungkus bounding box (min/max) yang dihitung tadi.
        Vector2 newRectMin = parent.rect.min;
        Vector2 offset = min - newRectMin;

        // Geser posisi parent supaya bounding box pas di dalam rect barunya
        parent.anchoredPosition += offset;

        // Kompensasi posisi semua child supaya TIDAK ikut bergeser secara visual
        foreach (var child in children)
        {
            child.anchoredPosition -= offset;
        }

        EditorUtility.SetDirty(parent);
        return true;
    }
}
