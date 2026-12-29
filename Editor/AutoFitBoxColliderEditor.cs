#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// Editor Window untuk auto-fit BoxCollider pada 1 atau banyak GameObject yang diseleksi di Hierarchy.
/// Tidak perlu attach component apapun ke object — cukup select lalu klik tombol.
/// Kalkulasi dilakukan di LOCAL SPACE tiap object agar akurat meski object di-rotate/scale.
/// Akses: Tools > Auto Fit Box Collider
/// </summary>
public class AutoFitBoxColliderEditor : EditorWindow
{
    private bool includeChildColliders = false;
    private float padding = 0f;
    private bool centerParentToCollider = false;
    private bool skipInactiveRenderers = true;
    private bool skipTransparentRenderers = true;

    [MenuItem("Tools/Auto Fit Box Collider")]
    public static void ShowWindow()
    {
        var window = GetWindow<AutoFitBoxColliderEditor>("Auto Fit Box Collider");
        window.minSize = new Vector2(320, 200);
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Auto Fit Box Collider", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        int count = Selection.gameObjects.Length;
        EditorGUILayout.HelpBox(
            count == 0
                ? "Seleksi 1 atau lebih GameObject di Hierarchy."
                : $"{count} object terseleksi. BoxCollider akan otomatis ditambahkan jika belum ada.",
            count == 0 ? MessageType.Warning : MessageType.Info
        );

        EditorGUILayout.Space(8);

        includeChildColliders = EditorGUILayout.Toggle(
            new GUIContent("Include Child Colliders", "Ikut sertakan Collider child (selain Renderer) saat menghitung bounds."),
            includeChildColliders
        );

        padding = EditorGUILayout.FloatField(
            new GUIContent("Padding", "Padding ekstra di setiap sisi (local units)."),
            padding
        );

        centerParentToCollider = EditorGUILayout.Toggle(
            new GUIContent("Center Parent To Collider", "Pindahkan posisi parent ke center bounds agar box.center tetap (0,0,0). Posisi child di dunia tidak berubah."),
            centerParentToCollider
        );

        skipInactiveRenderers = EditorGUILayout.Toggle(
            new GUIContent("Skip Inactive/Disabled", "Lewati Renderer yang non-aktif (GameObject nonaktif atau Renderer.enabled = false) — object kosong/hidden tidak ikut dihitung."),
            skipInactiveRenderers
        );

        skipTransparentRenderers = EditorGUILayout.Toggle(
            new GUIContent("Skip Transparent Materials", "Lewati Renderer yang materialnya transparan (render queue Transparent / Surface Type Transparent / Standard shader mode Fade-Transparent)."),
            skipTransparentRenderers
        );

        EditorGUILayout.Space(10);

        GUI.enabled = count > 0;
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("⬛  Fit Box Collider(s) to Children", GUILayout.Height(36)))
        {
            FitSelection();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space(16);
        EditorGUILayout.LabelField("Utility", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Reset localScale object terseleksi jadi (1,1,1) tanpa mengubah ukuran/tampilan child (child otomatis dikompensasi).",
            MessageType.None
        );

        GUI.backgroundColor = new Color(0.4f, 0.6f, 0.9f);
        if (GUILayout.Button("↺  Reset Scale to 1 (Keep Child Size)", GUILayout.Height(30)))
        {
            ResetScaleSelection();
        }
        GUI.backgroundColor = Color.white;
        GUI.enabled = true;
    }

    private void ResetScaleSelection()
    {
        GameObject[] targets = Selection.gameObjects;
        int changed = 0;

        foreach (GameObject go in targets)
        {
            if (go.transform.localScale == Vector3.one) continue;
            ResetScaleToOne(go.transform);
            EditorUtility.SetDirty(go.transform);
            changed++;
        }

        Debug.Log($"[AutoFitBoxColliderEditor] Reset Scale selesai. {changed}/{targets.Length} object di-reset ke scale 1.");
    }

    private void FitSelection()
    {
        GameObject[] targets = Selection.gameObjects;
        int success = 0;

        foreach (GameObject go in targets)
        {
            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = Undo.AddComponent<BoxCollider>(go);
            }
            else
            {
                Undo.RecordObject(box, "Auto Fit Box Collider");
            }
            Undo.RecordObject(go.transform, "Auto Fit Box Collider");

            bool ok = Fit(go.transform, box, includeChildColliders, padding, centerParentToCollider, skipInactiveRenderers, skipTransparentRenderers);
            if (ok)
            {
                EditorUtility.SetDirty(box);
                EditorUtility.SetDirty(go.transform);
                success++;
            }
        }

        Debug.Log($"[AutoFitBoxColliderEditor] Selesai. {success}/{targets.Length} object berhasil di-fit.");
    }

    /// <summary>
    /// Fit box collider ke gabungan bounds semua child dari 'target'.
    /// Return false jika tidak ada Renderer/Collider child ditemukan.
    /// </summary>
    private static bool Fit(Transform target, BoxCollider box, bool includeChildColliders, float padding, bool centerParentToCollider, bool skipInactiveRenderers, bool skipTransparentRenderers)
    {
        bool hasBounds = false;
        Vector3 localMin = Vector3.zero;
        Vector3 localMax = Vector3.zero;

        box.enabled = false;

        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r.gameObject == target.gameObject) continue;
            if (r.bounds.size == Vector3.zero) continue;
            if (skipInactiveRenderers && (!r.enabled || !r.gameObject.activeInHierarchy)) continue;
            if (skipTransparentRenderers && IsTransparentRenderer(r)) continue;

            Vector3[] worldCorners = GetTightWorldCorners(r);
            foreach (Vector3 worldPoint in worldCorners)
            {
                EncapsulatePointInLocalSpace(target, worldPoint, ref localMin, ref localMax, ref hasBounds);
            }
        }

        if (includeChildColliders)
        {
            Collider[] cols = target.GetComponentsInChildren<Collider>(true);
            foreach (Collider c in cols)
            {
                if (c.gameObject == target.gameObject) continue;
                if (c.bounds.size == Vector3.zero) continue;
                if (skipInactiveRenderers && (!c.enabled || !c.gameObject.activeInHierarchy)) continue;

                EncapsulateBoundsInLocalSpace(target, c.bounds, ref localMin, ref localMax, ref hasBounds);
            }
        }

        box.enabled = true;

        if (!hasBounds)
        {
            Debug.LogWarning("[AutoFitBoxColliderEditor] Tidak ada child Renderer/Collider yang ditemukan di " + target.name);
            return false;
        }

        Vector3 localCenter = (localMin + localMax) * 0.5f;
        Vector3 localSize   = localMax - localMin;

        if (padding != 0f)
        {
            localSize += Vector3.one * padding * 2f;
        }

        if (centerParentToCollider)
        {
            Transform[] children = new Transform[target.childCount];
            Vector3[] worldPositions = new Vector3[target.childCount];
            Quaternion[] worldRotations = new Quaternion[target.childCount];

            for (int i = 0; i < target.childCount; i++)
            {
                children[i]       = target.GetChild(i);
                worldPositions[i] = children[i].position;
                worldRotations[i] = children[i].rotation;
                Undo.RecordObject(children[i], "Auto Fit Box Collider");
            }

            target.position = target.TransformPoint(localCenter);

            for (int i = 0; i < children.Length; i++)
            {
                children[i].position = worldPositions[i];
                children[i].rotation = worldRotations[i];
            }

            box.center = Vector3.zero;
        }
        else
        {
            box.center = localCenter;
        }

        box.size = localSize;

        Debug.Log($"[AutoFitBoxColliderEditor] '{target.name}' → Center: {box.center}, Size: {box.size}, Pos: {target.position}");
        return true;
    }

    /// <summary>
    /// Set localScale target jadi (1,1,1) tanpa mengubah ukuran/posisi/rotasi child di dunia.
    ///
    /// PENTING: kalau target punya rotasi DAN scale non-uniform (mis. X≠Z) dan keduanya
    /// diubah bersamaan, proses lepas-pasang child akan kena "shear" (Unity tidak bisa
    /// mengkompensasi child dengan presisi), sehingga anak jadi melar di sumbu tertentu.
    /// Untuk menghindarinya, proses dipecah jadi 3 langkah terpisah — masing-masing hanya
    /// mengubah SATU hal (rotasi saja, lalu scale saja, lalu rotasi lagi) — supaya rotasi
    /// dan scale non-uniform tidak pernah tercampur dalam satu langkah kompensasi.
    /// </summary>
    private static void ResetScaleToOne(Transform target)
    {
        if (target.localScale == Vector3.one) return;

        Quaternion originalRotation = target.localRotation;
        bool hasRotation = originalRotation != Quaternion.identity;

        // Langkah 1: netralkan rotasi dulu (scale masih non-uniform, tapi rotasi 0 → tidak ada shear)
        if (hasRotation)
        {
            DetachReattachWithChange(target, () =>
            {
                Undo.RecordObject(target, "Auto Fit Box Collider");
                target.localRotation = Quaternion.identity;
            });
        }

        // Langkah 2: ubah scale ke 1 (rotasi sudah 0 di titik ini → murni scaling axis-aligned, tidak ada shear)
        DetachReattachWithChange(target, () =>
        {
            Undo.RecordObject(target, "Auto Fit Box Collider");
            target.localScale = Vector3.one;
        });

        // Langkah 3: kembalikan rotasi asli (scale sudah 1/uniform di titik ini → rotasi tidak pernah shear)
        if (hasRotation)
        {
            DetachReattachWithChange(target, () =>
            {
                Undo.RecordObject(target, "Auto Fit Box Collider");
                target.localRotation = originalRotation;
            });
        }
    }

    /// <summary>
    /// Lepas semua child target (world transform tetap sama), jalankan 'change' pada target,
    /// lalu pasang kembali semua child (world transform tetap sama).
    /// </summary>
    private static void DetachReattachWithChange(Transform target, System.Action change)
    {
        int childCount = target.childCount;
        if (childCount == 0)
        {
            change();
            return;
        }

        Transform[] children = new Transform[childCount];
        for (int i = 0; i < childCount; i++)
        {
            children[i] = target.GetChild(i);
        }

        foreach (Transform c in children)
        {
            Undo.SetTransformParent(c, null, "Auto Fit Box Collider");
        }

        change();

        foreach (Transform c in children)
        {
            Undo.SetTransformParent(c, target, "Auto Fit Box Collider");
        }
    }

    /// <summary>
    /// Deteksi apakah Renderer punya material transparan, supaya bisa dilewati saat fit bounds.
    /// Cek beberapa indikator umum: render queue >= 3000 (Transparent queue), URP Surface Type
    /// Transparent (_Surface == 1), atau Standard shader Fade/Transparent mode (_Mode >= 2).
    /// </summary>
    /// <summary>
    /// Ambil 8 corner WORLD-SPACE dari bounds LOKAL mesh (bukan world AABB Renderer.bounds),
    /// supaya tidak kena "bounding-box-of-a-bounding-box" saat object dirotasi.
    /// MeshFilter/SkinnedMeshRenderer pakai bounds mesh asli (tight & akurat).
    /// Renderer lain (mis. ParticleSystemRenderer) fallback ke Renderer.bounds (world AABB).
    /// </summary>
    private static Vector3[] GetTightWorldCorners(Renderer r)
    {
        Bounds localBounds;
        Transform t = r.transform;
        bool hasLocalMeshBounds = false;

        SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
        if (smr != null && smr.sharedMesh != null)
        {
            localBounds = smr.localBounds;
            hasLocalMeshBounds = true;
        }
        else
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                localBounds = mf.sharedMesh.bounds;
                hasLocalMeshBounds = true;
            }
            else
            {
                localBounds = default;
            }
        }

        if (!hasLocalMeshBounds)
        {
            // Fallback: pakai world AABB Renderer.bounds (kurang tight, tapi tetap benar untuk tipe renderer tanpa mesh lokal)
            Bounds wb = r.bounds;
            Vector3 wc = wb.center;
            Vector3 we = wb.extents;
            return new Vector3[8]
            {
                new Vector3(wc.x - we.x, wc.y - we.y, wc.z - we.z),
                new Vector3(wc.x + we.x, wc.y - we.y, wc.z - we.z),
                new Vector3(wc.x - we.x, wc.y + we.y, wc.z - we.z),
                new Vector3(wc.x + we.x, wc.y + we.y, wc.z - we.z),
                new Vector3(wc.x - we.x, wc.y - we.y, wc.z + we.z),
                new Vector3(wc.x + we.x, wc.y - we.y, wc.z + we.z),
                new Vector3(wc.x - we.x, wc.y + we.y, wc.z + we.z),
                new Vector3(wc.x + we.x, wc.y + we.y, wc.z + we.z),
            };
        }

        Vector3 c = localBounds.center;
        Vector3 e = localBounds.extents;

        Vector3[] localCorners = new Vector3[8]
        {
            new Vector3(c.x - e.x, c.y - e.y, c.z - e.z),
            new Vector3(c.x + e.x, c.y - e.y, c.z - e.z),
            new Vector3(c.x - e.x, c.y + e.y, c.z - e.z),
            new Vector3(c.x + e.x, c.y + e.y, c.z - e.z),
            new Vector3(c.x - e.x, c.y - e.y, c.z + e.z),
            new Vector3(c.x + e.x, c.y - e.y, c.z + e.z),
            new Vector3(c.x - e.x, c.y + e.y, c.z + e.z),
            new Vector3(c.x + e.x, c.y + e.y, c.z + e.z),
        };

        Vector3[] worldCorners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            worldCorners[i] = t.TransformPoint(localCorners[i]);
        }

        return worldCorners;
    }

    private static void EncapsulatePointInLocalSpace(Transform target, Vector3 worldPoint, ref Vector3 localMin, ref Vector3 localMax, ref bool hasBounds)
    {
        Vector3 localPoint = target.InverseTransformPoint(worldPoint);

        if (!hasBounds)
        {
            localMin  = localPoint;
            localMax  = localPoint;
            hasBounds = true;
        }
        else
        {
            localMin = Vector3.Min(localMin, localPoint);
            localMax = Vector3.Max(localMax, localPoint);
        }
    }

    private static bool IsTransparentRenderer(Renderer r)
    {
        Material[] mats = r.sharedMaterials;
        if (mats == null || mats.Length == 0) return false;

        foreach (Material mat in mats)
        {
            if (mat == null) continue;

            if (mat.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent) return true;

            if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") >= 0.5f) return true; // URP Lit/Unlit: 0 = Opaque, 1 = Transparent

            if (mat.HasProperty("_Mode") && mat.GetFloat("_Mode") >= 2f) return true; // Standard shader: 0 Opaque, 1 Cutout, 2 Fade, 3 Transparent

            if (mat.shader != null && mat.shader.name.IndexOf("Transparent", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }

        return false;
    }

    private static void EncapsulateBoundsInLocalSpace(Transform target, Bounds worldBounds, ref Vector3 localMin, ref Vector3 localMax, ref bool hasBounds)
    {
        Vector3 c = worldBounds.center;
        Vector3 e = worldBounds.extents;

        Vector3[] corners = new Vector3[8]
        {
            new Vector3(c.x - e.x, c.y - e.y, c.z - e.z),
            new Vector3(c.x + e.x, c.y - e.y, c.z - e.z),
            new Vector3(c.x - e.x, c.y + e.y, c.z - e.z),
            new Vector3(c.x + e.x, c.y + e.y, c.z - e.z),
            new Vector3(c.x - e.x, c.y - e.y, c.z + e.z),
            new Vector3(c.x + e.x, c.y - e.y, c.z + e.z),
            new Vector3(c.x - e.x, c.y + e.y, c.z + e.z),
            new Vector3(c.x + e.x, c.y + e.y, c.z + e.z),
        };

        foreach (Vector3 worldPoint in corners)
        {
            EncapsulatePointInLocalSpace(target, worldPoint, ref localMin, ref localMax, ref hasBounds);
        }
    }
}
#endif
