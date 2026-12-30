using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Ten small marks that show the volume; click or drag on them to set it.
public class VolumeStrip : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    [SerializeField] private Image[] pips;
    [SerializeField] private Sprite on, off;

    public event Action<int> Changed;

    public void Show(int value) { for (int i = 0; i < pips.Length; i++) pips[i].sprite = i < value ? on : off; }

    public void OnPointerDown(PointerEventData e) { Set(e); }
    public void OnDrag(PointerEventData e) { Set(e); }

    private void Set(PointerEventData e)
    {
        RectTransform rect = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out Vector2 p)) return;
        Changed?.Invoke(Mathf.Clamp(Mathf.CeilToInt((p.x - rect.rect.xMin) / rect.rect.width * pips.Length), 0, pips.Length));
    }
}
