// LegacyTextToTMPConverter.cs
// Taruh file ini di dalam folder "Editor" mana saja di project kamu
// (misal: Assets/Editor/LegacyTextToTMPConverter.cs)
//
// Cara pakai:
// 1. Select satu atau lebih GameObject di Hierarchy (boleh parent yang punya banyak child)
// 2. Menu bar -> Tools -> Convert Legacy Text To TMP -> Convert Selected (+ Children)
// 3. Selesai. Semua komponen Text (Legacy) di object yang diselect (dan child-nya)
//    akan diganti jadi TextMeshProUGUI dengan isi/properti yang sama.
//
// CATATAN:
// - Font TMP akan diisi default TMP font asset (Liberation Sans SDF bawaan).
//   Kalau kamu pakai font custom, generate dulu TMP Font Asset-nya lalu
//   assign manual, atau assign di variable "customFontAsset" di bawah.
// - Backup project / commit dulu sebelum jalankan massal.

using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class LegacyTextToTMPConverter : EditorWindow
{
    // Kalau punya TMP Font Asset custom, drag-assign lewat window ini (opsional)
    private static TMP_FontAsset customFontAsset = null;

    [MenuItem("Tools/Convert Legacy Text To TMP/Convert Selected (+ Children)")]
    private static void ConvertSelected()
    {
        if (Selection.gameObjects.Length == 0)
        {
            EditorUtility.DisplayDialog("Convert to TMP", "Tidak ada GameObject yang diselect.", "OK");
            return;
        }

        List<Text> targets = new List<Text>();

        foreach (var go in Selection.gameObjects)
        {
            targets.AddRange(go.GetComponentsInChildren<Text>(true));
        }

        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog("Convert to TMP", "Tidak ditemukan komponen Text (Legacy) pada object yang diselect.", "OK");
            return;
        }

        int converted = 0;
        Undo.SetCurrentGroupName("Convert Legacy Text To TMP");
        int group = Undo.GetCurrentGroup();

        // Copy ke array baru karena kita akan menghapus komponen saat iterasi
        Text[] textArray = targets.ToArray();

        foreach (var legacyText in textArray)
        {
            ConvertSingle(legacyText);
            converted++;
        }

        Undo.CollapseUndoOperations(group);
        EditorUtility.DisplayDialog("Convert to TMP", $"Selesai. {converted} komponen Text berhasil dikonversi ke TextMeshProUGUI.", "OK");
    }

    private static void ConvertSingle(Text legacyText)
    {
        GameObject go = legacyText.gameObject;

        // Simpan semua properti yang mau dipertahankan
        string text = legacyText.text;
        Color color = legacyText.color;
        int fontSize = legacyText.fontSize;
        FontStyle fontStyle = legacyText.fontStyle;
        TextAnchor alignment = legacyText.alignment;
        bool raycastTarget = legacyText.raycastTarget;
        float lineSpacing = legacyText.lineSpacing;
        bool supportRichText = legacyText.supportRichText;
        HorizontalWrapMode horizontalWrap = legacyText.horizontalOverflow;
        VerticalWrapMode verticalWrap = legacyText.verticalOverflow;
        bool resizeTextForBestFit = legacyText.resizeTextForBestFit;
        int bestFitMinSize = legacyText.resizeTextMinSize;
        int bestFitMaxSize = legacyText.resizeTextMaxSize;

        // Hapus komponen Text lama
        Undo.DestroyObjectImmediate(legacyText);

        // Tambah TextMeshProUGUI baru
        TextMeshProUGUI tmp = Undo.AddComponent<TextMeshProUGUI>(go);

        tmp.text = text;
        tmp.color = color;
        tmp.fontSize = fontSize;
        tmp.raycastTarget = raycastTarget;
        tmp.lineSpacing = lineSpacing;
        tmp.richText = supportRichText;

        // Alignment mapping (TextAnchor -> TextAlignmentOptions)
        tmp.alignment = MapAlignment(alignment);

        // Font style mapping (bisa gabungan flag seperti Bold+Italic)
        FontStyles tmpStyle = FontStyles.Normal;
        if ((fontStyle & FontStyle.Bold) != 0) tmpStyle |= FontStyles.Bold;
        if ((fontStyle & FontStyle.Italic) != 0) tmpStyle |= FontStyles.Italic;
        tmp.fontStyle = tmpStyle;

        // Wrapping / overflow
        tmp.enableWordWrapping = horizontalWrap == HorizontalWrapMode.Wrap;
        tmp.overflowMode = verticalWrap == VerticalWrapMode.Truncate
            ? TextOverflowModes.Truncate
            : TextOverflowModes.Overflow;

        // Auto size (Best Fit)
        if (resizeTextForBestFit)
        {
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = bestFitMinSize;
            tmp.fontSizeMax = bestFitMaxSize;
        }

        // Custom font asset kalau di-assign
        if (customFontAsset != null)
        {
            tmp.font = customFontAsset;
        }

        EditorUtility.SetDirty(go);
    }

    private static TextAlignmentOptions MapAlignment(TextAnchor anchor)
    {
        switch (anchor)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
            case TextAnchor.MiddleCenter: return TextAlignmentOptions.Midline;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.TopLeft;
        }
    }

    // Window kecil buat assign custom font asset sebelum convert (opsional)
    [MenuItem("Tools/Convert Legacy Text To TMP/Set Custom Font Asset...")]
    private static void OpenFontAssetWindow()
    {
        GetWindow<LegacyTextToTMPConverter>("Set TMP Font Asset");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Custom TMP Font Asset (opsional)", EditorStyles.boldLabel);
        customFontAsset = (TMP_FontAsset)EditorGUILayout.ObjectField(
            "Font Asset", customFontAsset, typeof(TMP_FontAsset), false);
        EditorGUILayout.HelpBox("Kalau diisi, semua text yang dikonversi setelah ini akan pakai font asset ini. Kosongkan untuk pakai default TMP font.", MessageType.Info);
    }
}
