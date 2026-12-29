using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(BoxCollider))]
public class DisableColliderOverUI : MonoBehaviour
{
    private BoxCollider myCollider;

    void Start()
    {
        // Mengambil komponen BoxCollider dari objek ini
        myCollider = GetComponent<BoxCollider>();
    }

    void Update()
    {
        // Jika kursor atau jari berada di atas UI, matikan collider
        if (IsPointerOverUI())
        {
            if (myCollider.enabled) myCollider.enabled = false;
        }
        else
        {
            // Jika tidak di atas UI, hidupkan kembali collider agar bisa di-drag
            if (!myCollider.enabled) myCollider.enabled = true;
        }
    }

    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;

        // Cek untuk Mouse (PC)
        if (EventSystem.current.IsPointerOverGameObject()) 
            return true;

        // Cek untuk Sentuhan Jari (Mobile/Touch Pad)
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (EventSystem.current.IsPointerOverGameObject(touch.fingerId))
            {
                return true;
            }
        }

        return false;
    }
}