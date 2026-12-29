using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Auto-fits BoxCollider parent ke gabungan bounds semua child.
/// Kalkulasi dilakukan di LOCAL SPACE parent agar akurat meski parent di-rotate/scale.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class AutoFitBoxCollider : MonoBehaviour
{
    [Tooltip("Ikut sertakan Collider child (selain Renderer) saat menghitung bounds.")]
    public bool includeChildColliders = false;

    [Tooltip("Padding ekstra di setiap sisi (local units).")]
    public float padding = 0f;

    [Tooltip("Pindahkan posisi parent ke center bounds agar box.center tetap (0,0,0). Posisi child di dunia tidak berubah.")]
    public bool centerParentToCollider = false;

    public void Fit()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null)
        {
            Debug.LogWarning("[AutoFitBoxCollider] Tidak ada BoxCollider di " + name);
            return;
        }

        // Kumpulkan semua titik (8 corner tiap bounds) lalu transform ke local space parent
        bool hasBounds = false;
        Vector3 localMin = Vector3.zero;
        Vector3 localMax = Vector3.zero;

        // Nonaktifkan collider parent sementara agar tidak ikut terhitung
        box.enabled = false;

        // --- Dari Renderer child ---
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r.gameObject == gameObject) continue;

            // Skip object kosong / tidak punya mesh (bounds.size == zero)
            if (r.bounds.size == Vector3.zero) continue;

            EncapsulateBoundsInLocalSpace(r.bounds, ref localMin, ref localMax, ref hasBounds);
        }

        // --- Opsional: dari Collider child ---
        if (includeChildColliders)
        {
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            foreach (Collider c in cols)
            {
                if (c.gameObject == gameObject) continue;

                // Skip collider dengan bounds nol
                if (c.bounds.size == Vector3.zero) continue;

                EncapsulateBoundsInLocalSpace(c.bounds, ref localMin, ref localMax, ref hasBounds);
            }
        }

        box.enabled = true;

        if (!hasBounds)
        {
            Debug.LogWarning("[AutoFitBoxCollider] Tidak ada child Renderer/Collider yang ditemukan di " + name);
            return;
        }

        // Hitung center dan size dari local min/max
        Vector3 localCenter = (localMin + localMax) * 0.5f;
        Vector3 localSize   = localMax - localMin;

        // Tambah padding (expand size, center tetap sama)
        if (padding != 0f)
        {
            localSize += Vector3.one * padding * 2f;
            // localCenter tidak perlu digeser karena padding simetris di semua sisi
        }

        if (centerParentToCollider)
        {
            // Simpan world position & rotation semua child langsung
            Transform[] children = new Transform[transform.childCount];
            Vector3[] worldPositions = new Vector3[transform.childCount];
            Quaternion[] worldRotations = new Quaternion[transform.childCount];

            for (int i = 0; i < transform.childCount; i++)
            {
                children[i]       = transform.GetChild(i);
                worldPositions[i] = children[i].position;
                worldRotations[i] = children[i].rotation;
            }

            // Pindahkan parent ke world position center bounds
            transform.position = transform.TransformPoint(localCenter);

            // Kembalikan semua child ke posisi dunia semula (unparent sementara tidak perlu,
            // cukup set position & rotation langsung karena parent sudah pindah)
            for (int i = 0; i < children.Length; i++)
            {
                children[i].position = worldPositions[i];
                children[i].rotation = worldRotations[i];
            }

            // Center collider jadi (0,0,0)
            box.center = Vector3.zero;
        }
        else
        {
            box.center = localCenter;
        }

        box.size = localSize;

        Debug.Log($"[AutoFitBoxCollider] '{name}' → Center: {box.center}, Size: {box.size}, Parent Pos: {transform.position}");
    }

    /// <summary>
    /// Ambil 8 corner world-space dari bounds, transform masing-masing ke local space parent,
    /// lalu expand min/max.
    /// </summary>
    private void EncapsulateBoundsInLocalSpace(Bounds worldBounds, ref Vector3 localMin, ref Vector3 localMax, ref bool hasBounds)
    {
        // 8 corner dari AABB world-space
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
            // Transform world → parent local space
            Vector3 localPoint = transform.InverseTransformPoint(worldPoint);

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
    }
}

// ================================================================
// EDITOR
// ================================================================
#if UNITY_EDITOR
[CustomEditor(typeof(AutoFitBoxCollider))]
public class AutoFitBoxColliderEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(8);

        AutoFitBoxCollider script = (AutoFitBoxCollider)target;

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("⬛  Fit Box Collider to Children", GUILayout.Height(36)))
        {
            Undo.RecordObjects(new UnityEngine.Object[]
            {
                script.GetComponent<BoxCollider>(),
                script.transform,
                script
            }, "Auto Fit Box Collider");

            script.Fit();

            EditorUtility.SetDirty(script.GetComponent<BoxCollider>());
            EditorUtility.SetDirty(script.transform);
            EditorUtility.SetDirty(script);
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox(
            "Klik tombol di atas untuk auto-fit BoxCollider parent\nsesuai gabungan bounds semua child (support rotation & scale).",
            MessageType.Info
        );
    }
}
#endif