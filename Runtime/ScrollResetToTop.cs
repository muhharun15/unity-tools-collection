using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Auto-reset ScrollRect ke posisi atas saat teks berubah, konten diganti, atau saat diaktifkan.
/// Tempelkan script ini di GameObject yang sama dengan ScrollRect.
/// </summary>
[RequireComponent(typeof(ScrollRect))]
public class ScrollResetToTop : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Reset scroll saat GameObject diaktifkan (OnEnable)")]
    public bool resetOnEnable = true;

    [Tooltip("Reset scroll saat teks berubah (auto-detect TMP/Legacy Text di dalam content)")]
    public bool resetOnTextChange = true;

    [Tooltip("Delay sebelum reset (dalam detik). Berguna jika layout perlu recalculate dulu)")]
    public float resetDelay = 0f;

    private ScrollRect _scrollRect;

    // Untuk tracking perubahan teks
    private TMP_Text[] _tmpTexts;
    private Text[] _legacyTexts;
    private string[] _tmpPreviousValues;
    private string[] _legacyPreviousValues;

    void Awake()
    {
        _scrollRect = GetComponent<ScrollRect>();
    }

    void OnEnable()
    {
        if (resetOnEnable)
            ResetScroll();

        if (resetOnTextChange)
            CacheTextComponents();
    }

    void Update()
    {
        if (!resetOnTextChange) return;
        CheckTextChanges();
    }

    /// <summary>
    /// Cache semua Text/TMP_Text di dalam content ScrollRect
    /// </summary>
    void CacheTextComponents()
    {
        if (_scrollRect.content == null) return;

        _tmpTexts = _scrollRect.content.GetComponentsInChildren<TMP_Text>(true);
        _legacyTexts = _scrollRect.content.GetComponentsInChildren<Text>(true);

        _tmpPreviousValues = new string[_tmpTexts.Length];
        for (int i = 0; i < _tmpTexts.Length; i++)
            _tmpPreviousValues[i] = _tmpTexts[i].text;

        _legacyPreviousValues = new string[_legacyTexts.Length];
        for (int i = 0; i < _legacyTexts.Length; i++)
            _legacyPreviousValues[i] = _legacyTexts[i].text;
    }

    /// <summary>
    /// Cek apakah ada teks yang berubah setiap frame
    /// </summary>
    void CheckTextChanges()
    {
        if (_tmpTexts == null) return;

        for (int i = 0; i < _tmpTexts.Length; i++)
        {
            if (_tmpTexts[i] == null) continue;
            if (_tmpTexts[i].text != _tmpPreviousValues[i])
            {
                _tmpPreviousValues[i] = _tmpTexts[i].text;
                ResetScroll();
                return; // Reset sekali sudah cukup per frame
            }
        }

        for (int i = 0; i < _legacyTexts.Length; i++)
        {
            if (_legacyTexts[i] == null) continue;
            if (_legacyTexts[i].text != _legacyPreviousValues[i])
            {
                _legacyPreviousValues[i] = _legacyTexts[i].text;
                ResetScroll();
                return;
            }
        }
    }

    /// <summary>
    /// Reset scroll ke posisi paling atas. Bisa dipanggil manual dari script lain.
    /// </summary>
    public void ResetScroll()
    {
        if (resetDelay > 0f)
            StartCoroutine(ResetScrollDelayed());
        else
            ApplyReset();
    }

    private System.Collections.IEnumerator ResetScrollDelayed()
    {
        yield return new WaitForSeconds(resetDelay);
        ApplyReset();
    }

    private void ApplyReset()
    {
        if (_scrollRect == null) return;

        // verticalNormalizedPosition: 1 = atas, 0 = bawah
        _scrollRect.verticalNormalizedPosition = 1f;

        // Force update layout jika konten dinamis
        if (_scrollRect.content != null)
            Canvas.ForceUpdateCanvases();

        _scrollRect.verticalNormalizedPosition = 1f;
    }

    /// <summary>
    /// Panggil ini jika kamu mengganti isi content secara manual (spawn/destroy child)
    /// </summary>
    public void OnContentReplaced()
    {
        CacheTextComponents();
        ResetScroll();
    }
}