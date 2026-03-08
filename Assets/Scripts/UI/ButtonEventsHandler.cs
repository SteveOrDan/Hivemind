using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace UI
{
    public class ButtonEventsHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [HideInInspector] public UnityEvent onHoverEnter;
        [HideInInspector] public UnityEvent onHoverExit;
        [HideInInspector] public UnityEvent onClick;

        public void OnPointerEnter(PointerEventData eventData) => onHoverEnter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => onHoverExit?.Invoke();
        public void OnPointerClick(PointerEventData eventData) => onClick?.Invoke();
    }
}