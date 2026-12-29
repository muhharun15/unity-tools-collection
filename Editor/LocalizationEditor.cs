// ============================================================
//  LocalEditor — Text Scanner & Translator (ID ⇄ EN)
//  Unity 2022.3.62f2 / URP 14 / Windows
//  File: Assets/Editor/LocalizationEditor.cs
//  Menu: Tools > Localization > LocalEditor (ID ⇄ EN)
//
//  Fitur:
//  1. Scan semua teks di scene yang sedang terbuka:
//     - TextMeshProUGUI (UI), TextMeshPro (3D)
//     - UnityEngine.UI.Text (legacy), TextMesh (legacy 3D)
//  2. Auto-translate Indonesia <-> Inggris via Google Translate
//     (endpoint gratis translate.googleapis.com, tanpa API key,
//      butuh internet di Editor. Bukan API resmi — kalau Google
//      membatasi, pakai Export CSV lalu translate manual.)
//  3. Edit terjemahan manual, Apply kembali ke scene (Undo-able),
//     Export / Import CSV untuk backup & kerja tim.
//  4. Menjaga rich-text tag <b>, <color>, dll. dan placeholder
//     {0}, %s agar tidak ikut diterjemahkan.
//
//  Cara pasang: copy file ini ke Assets/Editor/ di project Unity,
//  lalu buka Tools > Localization > LocalEditor (ID ⇄ EN).
//  Tidak ada Inspector step wajib. Butuh package TextMeshPro
//  (sudah bawaan template URP).
// ============================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class LocalizationEditor : EditorWindow
{
    // ---------- Data ----------
    [Serializable]
    private class TextEntry
    {
        public Component component;      // komponen pemilik teks (TMP / Text / TextMesh)
        public string path;              // Hierarchy path, mis. Canvas/Panel/TitleText
        public string componentType;     // TMP_Text / Text / TextMesh
        public string originalText;      // teks saat Scan
        public string translatedText;    // hasil translate / edit manual
        public string detectedLang;      // id / en / ?
        public bool selected = true;
        public bool applied = false;     // sudah di-Apply ke scene?
    }

    private List<TextEntry> entries = new List<TextEntry>();
    private Vector2 scrollPos;
    private Vector2 listScrollPos;

    // ---------- UI state ----------
    private string searchFilter = "";
    private bool showOnlyUntranslated = false;
    private bool showOnlySelected = false;
    private string sourceLang = "auto"; // auto | id | en
    private string targetLang = "en";   // en | id
    private bool preserveTags = true;
    private bool skipAlreadyTarget = true; // lewati teks yang sudah bahasa target
    private bool includeInactive = true;
    private bool includePrefabs = false;

    private bool isScanning = false;
    private bool isTranslating = false;
    private bool cancelTranslation = false;
    private string statusMessage = "Belum di-scan. Klik 'Scan Scene Aktif'.";
    private string lastScanInfo = "";

    // ---------- Kamus deteksi bahasa (heuristik ringan) ----------
    // Dipakai untuk label "Terdeteksi" DAN untuk melewati teks yang sudah
    // bahasa target (lihat skipAlreadyTarget). Translate-nya sendiri tetap
    // pakai sl=auto dari Google. Heuristik ini tidak sempurna: teks pendek
    // tanpa kata kunci (mis. "OK", "Level 1") hasilnya "?" dan tetap
    // diterjemahkan — Google Auto biasanya mengembalikannya apa adanya.
    private static readonly string[] IndonesianWords = {
        " dan ", " yang ", " dengan ", " untuk ", " dari ", " adalah ",
        " tidak ", " saya ", " kamu ", " kita ", " mereka ", " ini ", " itu ",
        " selamat ", " terima kasih ", " silakan ", " silahkan ", " pilih ",
        " mulai ", " lanjut ", " kembali ", " pengaturan ", " keluar ",
        " main ", " menang ", " kalah ", " level ", " misi ", " hadiah ",
        " selamat datang ", " coba lagi ", " lanjutkan ", " simpan ",
        " batal ", " ya ", " tidak ", " apakah ", " bagaimana ", " kapan ",
        " dimana ", " di mana ", " berapa ", " kenapa ", " mengapa ",
        " pesanan ", " antar ", " pengemudi ", " pelanggan ", " restoran ",
        " saldo ", " koin ", " selesaikan ", " jemput ", " kirim "
    };

    private static readonly string[] EnglishWords = {
        " the ", " and ", " with ", " for ", " from ", " is ", " are ",
        " you ", " your ", " welcome ", " thank you ", " please ",
        " select ", " start ", " continue ", " back ", " settings ",
        " exit ", " play ", " win ", " lose ", " level ", " mission ",
        " reward ", " try again ", " save ", " cancel ", " yes ", " no ",
        " what ", " how ", " when ", " where ", " why ",
        " order ", " delivery ", " driver ", " customer ", " restaurant ",
        " balance ", " coins ", " complete ", " pickup ", " deliver ",
        " loading ", " tap ", " score ", " failed ", " success "
    };

    // ---------- Buka window ----------
    [MenuItem("Tools/Localization/LocalEditor (ID ⇄ EN)")]
    public static void ShowWindow()
    {
        var window = GetWindow<LocalizationEditor>("LocalEditor");
        window.minSize = new Vector2(720, 520);
        window.Show();
    }

    // ---------- UI utama ----------
    private void OnGUI()
    {
        DrawHeader();
        DrawScanBar();
        DrawTranslateBar();
        DrawFilterBar();
        DrawList();
        DrawFooter();
    }

    private void DrawHeader()
    {
        GUILayout.Space(6);
        EditorGUILayout.LabelField("LocalEditor — Cek & Translate Teks Scene", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(
            "Scan teks di scene (TMP / UI Text / TextMesh) lalu translate ID ⇄ EN. " +
            "Translate otomatis butuh internet — tanpa API key.",
            EditorStyles.miniLabel);
        EditorGUILayout.Space(4);
    }

    private void DrawScanBar()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("1 — Scan", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        includeInactive = EditorGUILayout.ToggleLeft("Termasuk objek nonaktif", includeInactive, GUILayout.Width(180));
        includePrefabs = EditorGUILayout.ToggleLeft("Juga scan Prefab di Project", includePrefabs, GUILayout.Width(200));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUI.enabled = !isScanning && !isTranslating;
        if (GUILayout.Button("Scan Scene Aktif", GUILayout.Height(28)))
            ScanCurrentScene();
        if (GUILayout.Button("Scan Semua Scene Terbuka", GUILayout.Height(28)))
            ScanAllOpenScenes();
        if (GUILayout.Button("Scan Ulang", GUILayout.Height(28)))
            Rescan();
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(lastScanInfo))
            EditorGUILayout.LabelField(lastScanInfo, EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(4);
    }

    private void DrawTranslateBar()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("2 — Translate Otomatis", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Dari:", GUILayout.Width(32));
        string[] srcOptions = { "auto", "id", "en" };
        string[] srcLabels = { "Auto", "Indonesia", "Inggris" };
        int srcIdx = Array.IndexOf(srcOptions, sourceLang);
        if (srcIdx < 0) srcIdx = 0;
        int newSrcIdx = EditorGUILayout.Popup(srcIdx, srcLabels, GUILayout.Width(110));
        sourceLang = srcOptions[newSrcIdx];

        EditorGUILayout.LabelField("Ke:", GUILayout.Width(24));
        string[] dstOptions = { "en", "id" };
        string[] dstLabels = { "Inggris", "Indonesia" };
        int dstIdx = Array.IndexOf(dstOptions, targetLang);
        if (dstIdx < 0) dstIdx = 0;
        int newDstIdx = EditorGUILayout.Popup(dstIdx, dstLabels, GUILayout.Width(110));
        targetLang = dstOptions[newDstIdx];

        preserveTags = EditorGUILayout.ToggleLeft("Jaga <tag> & {0}", preserveTags, GUILayout.Width(130));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        skipAlreadyTarget = EditorGUILayout.ToggleLeft("Lewati teks yang sudah bahasa target", skipAlreadyTarget, GUILayout.Width(250));
        EditorGUILayout.LabelField("mis. target EN + teks sudah EN → dilewati, tidak dihitung sebagai gagal.", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUI.enabled = !isTranslating && entries.Count > 0;
        if (GUILayout.Button("Translate yang Dicentang (ID ⇄ EN)", GUILayout.Height(28)))
            TranslateSelectedAsync();
        if (GUILayout.Button("ID → EN (yang dicentang)", GUILayout.Height(26)))
            TranslateSelectedAsync("id", "en");
        if (GUILayout.Button("EN → ID (yang dicentang)", GUILayout.Height(26)))
            TranslateSelectedAsync("en", "id");
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUI.enabled = isTranslating;
        if (GUILayout.Button("Batalkan Translate", GUILayout.Height(24)))
            cancelTranslation = true;
        GUI.enabled = true;

        GUI.enabled = entries.Count > 0 && !isTranslating;
        if (GUILayout.Button("Tukar Arah (ID ⇄ EN)", GUILayout.Height(24)))
        {
            // Kalau sumbernya Auto, cukup tukar targetnya saja.
            // Kalau sumbernya eksplisit (id/en), tukar keduanya.
            if (sourceLang == "auto")
            {
                targetLang = (targetLang == "en") ? "id" : "en";
            }
            else
            {
                string tmp = sourceLang;
                sourceLang = targetLang;
                targetLang = tmp;
            }
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(4);
    }

    private void DrawFilterBar()
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Cari:", GUILayout.Width(32));
        searchFilter = EditorGUILayout.TextField(searchFilter);
        showOnlyUntranslated = EditorGUILayout.ToggleLeft("Hanya yang belum diterjemahkan", showOnlyUntranslated, GUILayout.Width(210));
        showOnlySelected = EditorGUILayout.ToggleLeft("Hanya yang dicentang", showOnlySelected, GUILayout.Width(170));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Pilih Semua")) SetAllSelected(true);
        if (GUILayout.Button("Batal Pilih Semua")) SetAllSelected(false);
        if (GUILayout.Button("Pilih yang Kosong Terjemahannya")) SelectUntranslated();
        GUILayout.FlexibleSpace();
        EditorGUILayout.LabelField($"{GetFilteredEntries().Count} / {entries.Count} teks", GUILayout.Width(110));
        EditorGUILayout.EndHorizontal();
    }

    private void DrawList()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("3 — Daftar Teks (klik baris untuk edit terjemahan)", EditorStyles.boldLabel);

        listScrollPos = EditorGUILayout.BeginScrollView(listScrollPos, GUILayout.ExpandHeight(true));

        var filtered = GetFilteredEntries();
        if (filtered.Count == 0)
        {
            EditorGUILayout.HelpBox(
                entries.Count == 0
                    ? "Belum ada teks. Klik 'Scan Scene Aktif' dulu."
                    : "Tidak ada teks yang cocok dengan filter.",
                MessageType.Info);
        }

        foreach (var e in filtered)
        {
            DrawEntryRow(e);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawEntryRow(TextEntry e)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        e.selected = EditorGUILayout.Toggle(e.selected, GUILayout.Width(18));
        EditorGUILayout.LabelField(e.path, EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        EditorGUILayout.LabelField(e.componentType, EditorStyles.miniLabel, GUILayout.Width(90));
        EditorGUILayout.LabelField($"[{e.detectedLang}]", EditorStyles.miniLabel, GUILayout.Width(36));
        if (e.applied)
            EditorGUILayout.LabelField("✓ Applied", EditorStyles.miniLabel, GUILayout.Width(64));
        if (GUILayout.Button("Pilih di Hierarchy", GUILayout.Width(120)))
        {
            if (e.component != null)
            {
                Selection.activeObject = e.component.gameObject;
                EditorGUIUtility.PingObject(e.component.gameObject);
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField("Asli:", EditorStyles.miniLabel);
        EditorGUILayout.LabelField(e.originalText, EditorStyles.wordWrappedLabel);

        EditorGUILayout.LabelField($"Terjemahan ({targetLang}):", EditorStyles.miniLabel);
        string newTrans = EditorGUILayout.TextArea(
            string.IsNullOrEmpty(e.translatedText) ? "" : e.translatedText,
            GUILayout.MinHeight(28));
        if (newTrans != e.translatedText)
        {
            e.translatedText = newTrans;
            e.applied = false;
        }

        EditorGUILayout.BeginHorizontal();
        GUI.enabled = !string.IsNullOrEmpty(e.translatedText) && e.component != null;
        if (GUILayout.Button("Apply baris ini", GUILayout.Width(130)))
            ApplyEntry(e);
        GUI.enabled = true;
        if (GUILayout.Button("Salin Asli → Terjemahan", GUILayout.Width(170)))
        {
            e.translatedText = e.originalText;
            e.applied = false;
        }
        if (GUILayout.Button("Kosongkan Terjemahan", GUILayout.Width(150)))
        {
            e.translatedText = "";
            e.applied = false;
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(2);
    }

    private void DrawFooter()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        GUI.enabled = entries.Count > 0 && !isTranslating;
        if (GUILayout.Button("Apply yang Dicentang ke Scene", GUILayout.Height(28)))
            ApplySelected();
        if (GUILayout.Button("Apply SEMUA", GUILayout.Height(28)))
            ApplyAll();
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUI.enabled = entries.Count > 0;
        if (GUILayout.Button("Export CSV"))
            ExportCsv();
        if (GUILayout.Button("Import CSV"))
            ImportCsv();
        if (GUILayout.Button("Bersihkan Kode Hash di Terjemahan"))
            CleanHashFromTranslations();
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(statusMessage, EditorStyles.wordWrappedMiniLabel);
        if (isTranslating)
            EditorGUILayout.LabelField("Menerjemahkan… klik 'Batalkan Translate' untuk berhenti.", EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
    }

    // ---------- Scan ----------
    private void ScanCurrentScene()
    {
        isScanning = true;
        try
        {
            entries.Clear();
            // Nama lengkap (fully qualified) sengaja dipakai di semua tempat
            // yang menyentuh Scene: project ini punya class bernama Scene
            // sendiri, jadi `Scene` polos menunjuk ke class itu, bukan ke
            // UnityEngine.SceneManagement.Scene — itu penyebab CS0029 di
            // baris ini dan CS1061 IsValid / name di baris-baris sesudahnya.
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                statusMessage = "Tidak ada scene aktif yang terbuka.";
                return;
            }
            CollectFromScene(scene);
            if (includePrefabs) CollectFromPrefabs();
            FinishScan($"Scene aktif: {scene.name}");
        }
        finally { isScanning = false; Repaint(); }
    }

    private void ScanAllOpenScenes()
    {
        isScanning = true;
        try
        {
            entries.Clear();
            int count = UnityEngine.SceneManagement.SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
                CollectFromScene(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i));
            if (includePrefabs) CollectFromPrefabs();
            FinishScan($"{count} scene terbuka");
        }
        finally { isScanning = false; Repaint(); }
    }

    private void Rescan()
    {
        // Scan ulang scene aktif, tapi pertahankan terjemahan yang sudah diedit
        // dengan mencocokkan path + teks asli.
        // Dibangun manual (bukan ToDictionary) supaya tidak crash kalau ada
        // dua entri dengan path + teks asli yang sama.
        var oldByKey = new Dictionary<string, string>();
        foreach (var old in entries)
        {
            string k = old.path + "\n" + old.originalText;
            if (!oldByKey.ContainsKey(k))
                oldByKey[k] = old.translatedText;
        }

        ScanCurrentScene();

        foreach (var e in entries)
        {
            string key = e.path + "\n" + e.originalText;
            if (oldByKey.TryGetValue(key, out string kept) && !string.IsNullOrEmpty(kept))
                e.translatedText = kept;
        }
        statusMessage = "Scan ulang selesai — terjemahan yang sudah diedit dipertahankan.";
        Repaint();
    }

    private void FinishScan(string scope)
    {
        // Deteksi bahasa + isi terjemahan awal kosong
        foreach (var e in entries)
            e.detectedLang = DetectLanguage(e.originalText);

        lastScanInfo = $"Ditemukan {entries.Count} teks — {scope} " +
                       $"(TMP: {entries.Count(e => e.componentType.Contains("TMP"))}, " +
                       $"UI Text: {entries.Count(e => e.componentType == "Text")}, " +
                       $"TextMesh: {entries.Count(e => e.componentType == "TextMesh")})";
        statusMessage = lastScanInfo + ". Centang baris, lalu Translate atau edit manual.";
    }

    private void CollectFromScene(UnityEngine.SceneManagement.Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        foreach (var root in roots)
            CollectFromGameObject(root);
    }

    private void CollectFromGameObject(GameObject go)
    {
        if (go == null) return;
        if (!includeInactive && !go.activeInHierarchy) return;

        // --- TextMeshProUGUI (UI) & TextMeshPro (3D) ---
        // Keduanya turunan TMP_Text, jadi satu panggilan cukup.
        foreach (var tmp in go.GetComponents<TMP_Text>())
        {
            if (tmp == null) continue;
            AddEntry(tmp, tmp.text, tmp is TextMeshProUGUI ? "TMP_Text (UI)" : "TMP_Text (3D)");
        }

        // --- UI Text legacy ---
        foreach (var t in go.GetComponents<Text>())
        {
            if (t == null) continue;
            AddEntry(t, t.text, "Text");
        }

        // --- TextMesh legacy (3D) ---
        foreach (var tm in go.GetComponents<TextMesh>())
        {
            if (tm == null) continue;
            AddEntry(tm, tm.text, "TextMesh");
        }

        // Rekursi ke anak. GetComponents di atas hanya komponen di objek ini,
        // jadi anak harus dikunjungi satu-satu (lebih aman dari
        // GetComponentsInChildren yang bisa dobel saat objek nonaktif).
        foreach (Transform child in go.transform)
            CollectFromGameObject(child.gameObject);
    }

    private void CollectFromPrefabs()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab");
        int added = 0;
        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefabRoot = null;
            try
            {
                prefabRoot = PrefabUtility.LoadPrefabContents(assetPath);
                if (prefabRoot == null) continue;
                int before = entries.Count;
                CollectFromGameObject(prefabRoot);
                added += entries.Count - before;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalEditor] Gagal scan prefab {assetPath}: {ex.Message}");
            }
            finally
            {
                if (prefabRoot != null)
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }
        if (added > 0)
            lastScanInfo += $" + {added} teks dari Prefab.";
    }

    private void AddEntry(Component comp, string text, string type)
    {
        if (comp == null) return;
        if (string.IsNullOrWhiteSpace(text)) return;

        entries.Add(new TextEntry
        {
            component = comp,
            path = GetFullPath(comp.transform),
            componentType = type,
            originalText = text,
            translatedText = "",
            detectedLang = "?",
            selected = true,
            applied = false
        });
    }

    private static string GetFullPath(Transform t)
    {
        var parts = new List<string>();
        Transform cur = t;
        while (cur != null)
        {
            parts.Add(cur.name);
            cur = cur.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    // ---------- Deteksi bahasa (heuristik) ----------
    private static string DetectLanguage(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "?";
        string padded = " " + text.ToLowerInvariant() + " ";
        // Bersihkan tag supaya kata di dalam <color=...> tidak ikut dihitung
        padded = Regex.Replace(padded, "<[^>]+>", " ");

        int idScore = IndonesianWords.Count(w => padded.Contains(w));
        int enScore = EnglishWords.Count(w => padded.Contains(w));

        if (idScore == 0 && enScore == 0) return "?";
        // Seri = ambigu (mis. "Level 1" — kata "level" ada di dua bahasa),
        // jadi kembalikan "?" supaya tidak salah dilewati saat skip.
        if (idScore == enScore) return "?";
        return idScore > enScore ? "id" : "en";
    }

    // ---------- Translate ----------
    private void TranslateSelectedAsync()
    {
        TranslateSelectedAsync(sourceLang, targetLang);
    }

    private async void TranslateSelectedAsync(string src, string dst)
    {
        var allTargets = entries.Where(e => e.selected && !string.IsNullOrWhiteSpace(e.originalText)).ToList();
        if (allTargets.Count == 0)
        {
            statusMessage = "Tidak ada baris yang dicentang untuk diterjemahkan.";
            return;
        }

        // Cek dulu: lewati teks yang bahasanya sudah sama dengan target.
        // Hanya dilewati kalau deteksinya yakin (id/en), bukan "?" — teks
        // yang tidak terdeteksi tetap diterjemahkan, Google Auto yang
        // akan mengembalikannya apa adanya kalau memang sudah benar.
        int skipped = 0;
        var targets = allTargets;
        if (skipAlreadyTarget)
        {
            targets = new List<TextEntry>();
            foreach (var e in allTargets)
            {
                e.detectedLang = DetectLanguage(e.originalText);
                if (e.detectedLang == dst)
                    skipped++;
                else
                    targets.Add(e);
            }
            if (targets.Count == 0)
            {
                statusMessage = $"Semua {skipped} teks sudah bahasa " +
                                $"{(dst == "en" ? "Inggris" : "Indonesia")} — tidak ada yang diterjemahkan.";
                Repaint();
                return;
            }
        }

        isTranslating = true;
        cancelTranslation = false;
        statusMessage = $"Menerjemahkan {targets.Count} teks ({src} → {dst})…" +
                        (skipped > 0 ? $" {skipped} dilewati (sudah bahasa target)." : "");
        Repaint();

        int done = 0;
        int failed = 0;

        try
        {
            foreach (var e in targets)
            {
                if (cancelTranslation)
                {
                    statusMessage = $"Translate dibatalkan — {done} berhasil, {failed} gagal, {skipped} dilewati.";
                    break;
                }

                EditorUtility.DisplayProgressBar(
                    "LocalEditor — Translating",
                    $"{done + 1}/{targets.Count}: {Truncate(e.originalText, 40)}",
                    (float)done / targets.Count);
                Repaint();

                try
                {
                    string result = await TranslateTextAsync(e.originalText, src, dst);
                    if (!string.IsNullOrEmpty(result))
                    {
                        e.translatedText = result;
                        e.applied = false;
                        e.detectedLang = DetectLanguage(e.originalText);
                    }
                    else
                    {
                        failed++;
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    Debug.LogWarning($"[LocalEditor] Gagal translate '{Truncate(e.originalText, 30)}': {ex.Message}");
                }

                done++;
                // Jeda kecil supaya tidak kena rate-limit Google
                await Task.Delay(150);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            isTranslating = false;
            if (!cancelTranslation)
                statusMessage = $"Translate selesai: {done - failed} berhasil, {failed} gagal, " +
                                $"{skipped} dilewati (sudah {(dst == "en" ? "Inggris" : "Indonesia")}) " +
                                $"({src} → {dst}). Cek hasilnya, lalu Apply ke scene.";
            Repaint();
        }
    }

    /// <summary>
    /// Translate satu teks via Google Translate (gtx, tanpa API key).
    /// Menjaga rich-text tag & placeholder {0} / %s bila preserveTags aktif.
    /// </summary>
    private async Task<string> TranslateTextAsync(string text, string src, string dst)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;

        // 1. Lindungi placeholder {0}, {1}, %s, %d
        var placeholders = new Dictionary<string, string>();
        string working = text;
        if (preserveTags)
        {
            int phIndex = 0;
            foreach (Match m in Regex.Matches(working, @"\{\d+\}|%[sd]"))
            {
                string token = $"__LOCALEDITOR_PH{phIndex}__";
                placeholders[token] = m.Value;
                working = working.Replace(m.Value, token);
                phIndex++;
            }
        }

        // 2. Pisah tag <...> dari teks, translate hanya segmen teks
        string translatedWorking;
        if (preserveTags && working.Contains("<"))
        {
            var segments = Regex.Split(working, @"(<[^>]+>)");
            var sb = new StringBuilder();
            foreach (string seg in segments)
            {
                if (string.IsNullOrEmpty(seg)) continue;
                if (seg.StartsWith("<") && seg.EndsWith(">"))
                {
                    sb.Append(seg); // tag dibiarkan apa adanya
                }
                else
                {
                    sb.Append(await TranslateChunkAsync(seg, src, dst));
                }
            }
            translatedWorking = sb.ToString();
        }
        else
        {
            translatedWorking = await TranslateChunkAsync(working, src, dst);
        }

        // 3. Kembalikan placeholder
        foreach (var kv in placeholders)
            translatedWorking = translatedWorking.Replace(kv.Key, kv.Value);

        return translatedWorking;
    }

    private async Task<string> TranslateChunkAsync(string chunk, string src, string dst)
    {
        if (string.IsNullOrWhiteSpace(chunk)) return chunk;

        // Google membatasi panjang query — potong per baris bila terlalu panjang
        if (chunk.Length > 4000)
        {
            var lines = chunk.Split('\n');
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(await TranslateChunkAsync(lines[i], src, dst));
            }
            return sb.ToString();
        }

        string url = "https://translate.googleapis.com/translate_a/single"
                   + "?client=gtx"
                   + "&sl=" + UnityWebRequest.EscapeURL(src)
                   + "&tl=" + UnityWebRequest.EscapeURL(dst)
                   + "&dt=t"
                   + "&q=" + UnityWebRequest.EscapeURL(chunk);

        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            req.timeout = 15;
            var op = req.SendWebRequest();
            while (!op.isDone)
                await Task.Delay(50);

            if (req.result != UnityWebRequest.Result.Success)
                throw new Exception($"HTTP {req.responseCode}: {req.error}");

            string parsed = ParseGoogleResponse(req.downloadHandler.text);
            if (parsed == null)
                throw new Exception("Respons Google tidak bisa dibaca: " + Truncate(req.downloadHandler.text, 120));

            return parsed;
        }
    }

    /// <summary>
    /// Respons gtx berbentuk: [[["Terjemahan","Asli",...],["...",...]],null,"en",...]
    /// Ambil HANYA string pertama (indeks 0) dari tiap segmen di array pertama.
    ///
    /// JANGAN scan seluruh JSON dengan regex seperti v1.0–v1.2: di dalam tiap
    /// segmen ada metadata model, contoh nyata (sl=id, 2026-12-08):
    ///   [[["Principle Simulation","Simulasi Prinsip",null,null,3,null,null,
    ///     [[]],[[["56fc7a08595e01e2c2f5f674f6903c68","id_en_2023q1.md"]]]]],
    ///     null,"id",...]
    /// Regex lama ikut menangkap pasangan ["56fc7a...","id_en_2023q1.md"]
    /// sehingga hash 32-hex itu menempel di akhir SEMUA terjemahan
    /// ("Version 3.0.056fc7a..."). Parser baru ini membaca segmen demi
    /// segmen dan membuang sisa isi segmen (termasuk metadata) tanpa
    /// menafsirkan string di dalamnya.
    /// </summary>
    private static string ParseGoogleResponse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            int i = 0;
            SkipJsonWhitespace(json, ref i);
            if (i >= json.Length || json[i] != '[') return null;
            i++; // '[' luar
            SkipJsonWhitespace(json, ref i);
            if (i >= json.Length || json[i] != '[') return null;
            i++; // '[' array kalimat

            var sb = new StringBuilder();
            bool any = false;
            while (true)
            {
                SkipJsonWhitespace(json, ref i);
                if (i >= json.Length) return null;
                if (json[i] == ']') break; // akhir array kalimat
                if (json[i] == ',') { i++; continue; }
                if (json[i] != '[') return null;

                i++; // '[' segmen
                SkipJsonWhitespace(json, ref i);
                // String pertama segmen = terjemahan. Kalau bukan string,
                // segmen dilewati saja (tetap dibuang isinya di bawah).
                if (i < json.Length && json[i] == '"')
                {
                    string raw = ReadJsonString(json, ref i);
                    if (raw == null) return null;
                    sb.Append(UnescapeJsonString(raw));
                    any = true;
                }

                // Buang sisa segmen sampai ']' penutupnya, dengan melacak
                // kedalaman kurung dan melewati string apa adanya — jadi
                // metadata [["hash","model.md"]] di dalamnya tidak terbaca.
                int depth = 1;
                while (i < json.Length && depth > 0)
                {
                    char c = json[i];
                    if (c == '"') { if (ReadJsonString(json, ref i) == null) return null; continue; }
                    if (c == '[') depth++;
                    else if (c == ']') depth--;
                    i++;
                }
                if (depth != 0) return null;
            }
            return any ? sb.ToString() : null;
        }
        catch
        {
            return null;
        }
    }

    private static void SkipJsonWhitespace(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
    }

    /// <summary>
    /// Baca satu string JSON mulai dari '"' pembuka. Mengembalikan isi mentah
    /// (escape dipertahankan, untuk UnescapeJsonString) tanpa tanda kutip,
    /// dan memajukan indeks ke setelah '"' penutup. Null kalau gagal.
    /// </summary>
    private static string ReadJsonString(string s, ref int i)
    {
        if (i >= s.Length || s[i] != '"') return null;
        i++;
        var sb = new StringBuilder();
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                sb.Append(c);
                sb.Append(s[i + 1]);
                i += 2;
                continue;
            }
            if (c == '"') { i++; return sb.ToString(); }
            sb.Append(c);
            i++;
        }
        return null;
    }

    /// <summary>
    /// Bersihkan hasil translate versi lama (v1.0–v1.2) yang sudah tercemar
    /// hash model di akhir teks, mis. "Version 3.0.056fc7a08595e01e2c2f5f674f6903c68"
    /// menjadi "Version 3.0.0". Hanya hash 32-hex di AKHIR teks yang dihapus,
    /// supaya teks asli yang memang mengandung hex tidak ikut terpotong.
    /// Jalankan ini SEBELUM Apply — jangan Apply terjemahan yang masih ada hash-nya.
    /// </summary>
    private void CleanHashFromTranslations()
    {
        int cleaned = 0;
        foreach (var e in entries)
        {
            if (string.IsNullOrEmpty(e.translatedText)) continue;
            string fixedText = Regex.Replace(e.translatedText, @"[0-9a-f]{32}$", "");
            if (fixedText != e.translatedText)
            {
                e.translatedText = fixedText;
                e.applied = false;
                cleaned++;
            }
        }
        statusMessage = cleaned == 0
            ? "Tidak ada kode hash di terjemahan."
            : $"{cleaned} terjemahan dibersihkan dari kode hash. Cek hasilnya, lalu Apply ke scene.";
        Repaint();
    }

    private static string UnescapeJsonString(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        // \uXXXX dulu, baru escape sederhana
        s = Regex.Replace(s, @"\\u([0-9a-fA-F]{4})",
            m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        return s.Replace("\\\"", "\"")
                .Replace("\\\\", "\\")
                .Replace("\\n", "\n")
                .Replace("\\r", "\r")
                .Replace("\\t", "\t")
                .Replace("\\/", "/");
    }

    // ---------- Apply ke scene ----------
    private void ApplyEntry(TextEntry e)
    {
        if (e.component == null || string.IsNullOrEmpty(e.translatedText)) return;
        Undo.RecordObject(e.component, "LocalEditor Apply Translation");
        SetComponentText(e.component, e.translatedText);
        EditorUtility.SetDirty(e.component);
        e.applied = true;
        MarkActiveSceneDirty();
        statusMessage = $"Applied: {e.path}";
        Repaint();
    }

    private void ApplySelected()
    {
        int count = 0;
        foreach (var e in entries.Where(x => x.selected && !string.IsNullOrEmpty(x.translatedText)))
        {
            ApplyEntry(e);
            count++;
        }
        if (count == 0)
            statusMessage = "Tidak ada terjemahan yang dicentang untuk di-Apply.";
        else
            statusMessage = $"{count} teks di-Apply ke scene. Undo: Ctrl+Z. Jangan lupa Save scene (Ctrl+S).";
        Repaint();
    }

    private void ApplyAll()
    {
        int count = 0;
        foreach (var e in entries.Where(x => !string.IsNullOrEmpty(x.translatedText)))
        {
            ApplyEntry(e);
            count++;
        }
        statusMessage = count == 0
            ? "Tidak ada terjemahan untuk di-Apply."
            : $"{count} teks di-Apply ke scene. Undo: Ctrl+Z. Jangan lupa Save scene (Ctrl+S).";
        Repaint();
    }

    private static void SetComponentText(Component comp, string value)
    {
        // TMP_Text mencakup TextMeshProUGUI & TextMeshPro
        if (comp is TMP_Text tmp) { tmp.text = value; return; }
        if (comp is Text uiText) { uiText.text = value; return; }
        if (comp is TextMesh mesh) { mesh.text = value; return; }
    }

    private static void MarkActiveSceneDirty()
    {
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.IsValid())
            EditorSceneManager.MarkSceneDirty(scene);
    }

    // ---------- Filter & seleksi ----------
    private List<TextEntry> GetFilteredEntries()
    {
        IEnumerable<TextEntry> q = entries;
        if (showOnlySelected) q = q.Where(e => e.selected);
        if (showOnlyUntranslated) q = q.Where(e => string.IsNullOrEmpty(e.translatedText));
        if (!string.IsNullOrWhiteSpace(searchFilter))
        {
            string f = searchFilter.ToLowerInvariant();
            q = q.Where(e => e.path.ToLowerInvariant().Contains(f)
                          || e.originalText.ToLowerInvariant().Contains(f)
                          || (e.translatedText != null && e.translatedText.ToLowerInvariant().Contains(f)));
        }
        return q.ToList();
    }

    private void SetAllSelected(bool value)
    {
        foreach (var e in GetFilteredEntries()) e.selected = value;
        Repaint();
    }

    private void SelectUntranslated()
    {
        foreach (var e in entries)
            e.selected = string.IsNullOrEmpty(e.translatedText);
        Repaint();
    }

    // ---------- CSV ----------
    private void ExportCsv()
    {
        string path = EditorUtility.SaveFilePanel(
            "Export Terjemahan (CSV)", "", "localization-export.csv", "csv");
        if (string.IsNullOrEmpty(path)) return;

        var sb = new StringBuilder();
        sb.AppendLine("Path,Component,Original,Translation,DetectedLang");
        foreach (var e in entries)
        {
            sb.AppendLine(
                CsvCell(e.path) + "," +
                CsvCell(e.componentType) + "," +
                CsvCell(e.originalText) + "," +
                CsvCell(e.translatedText) + "," +
                CsvCell(e.detectedLang));
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        statusMessage = $"CSV diekspor: {path} ({entries.Count} baris).";
        EditorUtility.RevealInFinder(path);
        Repaint();
    }

    private void ImportCsv()
    {
        string path = EditorUtility.OpenFilePanel("Import Terjemahan (CSV)", "", "csv");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

        string[] lines = File.ReadAllLines(path, Encoding.UTF8);
        if (lines.Length < 2)
        {
            statusMessage = "CSV kosong / hanya header.";
            return;
        }

        // Index berdasarkan Path + Original, supaya tetap cocok walau urutan berubah
        // Dibangun manual (bukan ToDictionary) supaya tidak crash kalau ada
        // dua entri dengan path + teks asli yang sama — entri pertama yang menang.
        var byKey = new Dictionary<string, TextEntry>();
        foreach (var ent in entries)
        {
            string k = ent.path + "\n" + ent.originalText;
            if (!byKey.ContainsKey(k))
                byKey[k] = ent;
        }

        int updated = 0;
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            string[] cells = ParseCsvLine(lines[i]);
            if (cells.Length < 4) continue;
            string key = cells[0] + "\n" + cells[2];
            if (byKey.TryGetValue(key, out TextEntry e) && !string.IsNullOrEmpty(cells[3]))
            {
                e.translatedText = cells[3];
                e.applied = false;
                updated++;
            }
        }
        statusMessage = $"Import selesai: {updated} terjemahan diperbarui dari CSV.";
        Repaint();
    }

    private static string CsvCell(string s)
    {
        if (s == null) s = "";
        // Selalu pakai kutip ganda supaya koma & newline aman
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    private static string[] ParseCsvLine(string line)
    {
        var cells = new List<string>();
        bool inQuotes = false;
        var cur = new StringBuilder();
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cur.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                cells.Add(cur.ToString());
                cur.Clear();
            }
            else
            {
                cur.Append(c);
            }
        }
        cells.Add(cur.ToString());
        return cells.ToArray();
    }

    // ---------- Util ----------
    private static string Truncate(string s, int max)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return s.Length <= max ? s : s.Substring(0, max) + "…";
    }
}
