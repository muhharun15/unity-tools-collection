using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(TextMeshProUGUI))]
public class CelsiusToFahrenheitConverter : MonoBehaviour
{
    [Header("Target Text (Celsius)")]
    [SerializeField] private TextMeshProUGUI textMeshProB;

    private TextMeshProUGUI textMeshProA;
    private string lastSeenText = "";

    void Awake()
    {
        textMeshProA = GetComponent<TextMeshProUGUI>();
    }

    void Update()
    {
        // Pastikan TMP B sudah dipasang di Inspector
        if (textMeshProB == null) return;

        // "Mengintip" teks TMP B secara langsung. 
        // Properti .text pada TMP tetap bisa dibaca lewat script meskipun GameObject B sedang Deactivated.
        string currentTextB = textMeshProB.text;

        // Optimasi: Hanya lakukan konversi jika teks TMP B berubah dari deteksi terakhir
        if (currentTextB != lastSeenText)
        {
            lastSeenText = currentTextB;
            ConvertAndUpdate(currentTextB);
        }
    }

    private void ConvertAndUpdate(string rawText)
    {
        if (textMeshProA == null) return;

        // Ekstrak angka (mendukung angka minus dan desimal)
        string numberOnly = Regex.Match(rawText, @"-?\d+(\.\d+)?").Value;

        if (float.TryParse(numberOnly, out float celsius))
        {
            // Rumus konversi Celsius ke Fahrenheit
            float fahrenheit = (celsius * 9 / 5) + 32;
            
            // Update teks TMP A
            textMeshProA.text = string.Format("{0:F1}", fahrenheit);
        }
        else
        {
            // Jika TMP B kosong atau tidak mengandung angka
            textMeshProA.text = "--";
        }
    }
}