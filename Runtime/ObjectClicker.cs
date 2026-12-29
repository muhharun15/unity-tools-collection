using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public class ObjectClicker : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
{
    public UnityEvent OnPointerDownEvent;
    private UnityEvent OnPointerUpEvent;
    private UnityEvent OnPointerEnterEvent;
    private UnityEvent OnPointerExitEvent;
    public void OnPointerDown(PointerEventData eventData)
    {
        OnPointerDownEvent?.Invoke();
    }
    public void OnPointerUp(PointerEventData eventData)
    {
        OnPointerUpEvent?.Invoke();
    }
    public void OnPointerEnter(PointerEventData eventData)
    {
        OnPointerEnterEvent?.Invoke();
    }
    public void OnPointerExit(PointerEventData eventData)
    {
        OnPointerExitEvent?.Invoke();
    }
}
