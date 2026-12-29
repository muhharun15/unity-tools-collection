using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class ZoomPointsController : MonoBehaviour
{
    [System.Serializable]
    public struct ZoomPoint
    {
        public string label;       // opsional, buat debug/inspector
        public Vector3 position;
        public Vector3 rotationEuler;
        public Vector3 scale;
    }

    [Header("Target yang akan di-zoom (camera / object)")]
    [SerializeField] private Transform target;

    [Header("List posisi zoom (index 0 = titik pertama)")]
    [SerializeField] private List<ZoomPoint> zoomPoints = new List<ZoomPoint>();

    [Header("Transisi")]
    [SerializeField] private float transitionDuration = 0.6f;
    [SerializeField] private AnimationCurve easeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("State Awal (sebelum zoom apapun)")]
    [SerializeField] private bool saveInitialStateOnStart = true;

    private int currentIndex = -1; // -1 = state awal / belum zoom
    private Coroutine transitionRoutine;
    private ZoomPoint initialState;

    private void Start()
    {
        if (saveInitialStateOnStart && target != null)
        {
            initialState = new ZoomPoint
            {
                label = "Initial",
                position = target.position,
                rotationEuler = target.eulerAngles,
                scale = target.localScale
            };
        }
    }

    public void Next()
    {
        if (zoomPoints.Count == 0) return;
        currentIndex = Mathf.Clamp(currentIndex + 1, 0, zoomPoints.Count - 1);
        GoTo(zoomPoints[currentIndex]);
    }

    public void Prev()
    {
        if (zoomPoints.Count == 0) return;

        currentIndex--;
        if (currentIndex < 0)
        {
            currentIndex = -1;
            GoTo(initialState); // balik ke state awal
            return;
        }
        GoTo(zoomPoints[currentIndex]);
    }

    public void ResetToInitial()
    {
        currentIndex = -1;
        GoTo(initialState);
    }

    private void GoTo(ZoomPoint zp)
    {
        if (target == null) return;

        // Debug.Log("GoTo dipanggil ke posisi: " + zp.position + " | Time: " + Time.time);

        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);

        transitionRoutine = StartCoroutine(TransitionTo(zp));
    }

    private IEnumerator TransitionTo(ZoomPoint zp)
    {
        Vector3 startPos = target.position;
        Quaternion startRot = target.rotation;
        Vector3 startScale = target.localScale;

        Quaternion endRot = Quaternion.Euler(zp.rotationEuler);

        float t = 0f;
        while (t < transitionDuration)
        {
            t += Time.deltaTime;
            float progress = easeCurve.Evaluate(Mathf.Clamp01(t / transitionDuration));

            target.position = Vector3.Lerp(startPos, zp.position, progress);
            target.rotation = Quaternion.Slerp(startRot, endRot, progress);
            target.localScale = Vector3.Lerp(startScale, zp.scale, progress);

            yield return null;
        }

        target.position = zp.position;
        target.rotation = endRot;
        target.localScale = zp.scale;
    }

    // Helper buat isi list dari posisi transform saat ini (dipanggil manual di Editor kalau perlu)
    [ContextMenu("Add Current Transform As Zoom Point")]
    private void AddCurrentAsZoomPoint()
    {
        if (target == null) return;

        zoomPoints.Add(new ZoomPoint
        {
            label = "Point " + zoomPoints.Count,
            position = target.position,
            rotationEuler = target.eulerAngles,
            scale = target.localScale
        });
    }
}