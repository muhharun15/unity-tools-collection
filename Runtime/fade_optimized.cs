using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Versi optimasi dari fade_.cs
// Perubahan performa:
// 1. Pakai base class "Graphic" (Image & TextMeshProUGUI sama-sama turunan Graphic)
//    jadi tidak perlu percabangan if/else pilih tiap frame.
// 2. CrossFadeAlpha cuma dipanggil SEKALI saat state isPlay berubah,
//    bukan tiap frame seperti sebelumnya (CrossFadeAlpha tiap frame itu boros
//    karena ngeset ulang tween alpha terus-menerus padahal nilainya sama).
// 3. Tidak ada GetComponent di Update, semua di-cache di Start/Awake.
public class fade_optimized : MonoBehaviour {
	public enum pilih {Image, TextMeshProUGUI}
	public pilih choose;

	public float duration = 0.1f;
	public bool kedip2;

	[Tooltip("Read-only, untuk cek status di Inspector")]
	public bool isPlay;

	Graphic graphic; // base class dari Image & TextMeshProUGUI
	bool prevIsPlay;
	bool prevKedip2;

	void Awake () {
		// Cache komponen sekali saja
		graphic = (choose == pilih.Image)
			? (Graphic) GetComponent<Image> ()
			: (Graphic) GetComponent<TextMeshProUGUI> ();
	}

	void Update () {
		if (kedip2) {
			// Time.time global -> otomatis sinkron antar semua objek
			isPlay = (Time.time % 1f) >= 0.5f;
		} else {
			isPlay = false;
		}

		// Hanya panggil CrossFadeAlpha kalau statusnya BERUBAH,
		// bukan tiap frame. Ini yang paling menghemat CPU.
		if (isPlay != prevIsPlay || kedip2 != prevKedip2) {
			graphic.CrossFadeAlpha (isPlay ? 0f : 1f, duration, false);
			prevIsPlay = isPlay;
			prevKedip2 = kedip2;
		}
	}
}
