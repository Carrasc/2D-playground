using UnityEngine;
using UnityEngine.UI;

/// A line of a menu. The focused one gets a brush stroke behind it.
public class MenuRow : MenuEntry
{
    [SerializeField] private Image stroke;
    [SerializeField] private RectTransform content;
    [SerializeField] private PixelText label;
    [SerializeField] private Color normalColor = Color.white, focusColor = Color.white;
    [SerializeField] private float slide = 5f;

    protected override void Refresh()
    {
        float t = PixelCanvas.EaseOut(focus);
        stroke.enabled = t > 0f;
        stroke.fillAmount = t;
        label.color = Color.Lerp(normalColor, focusColor, t);
        content.anchoredPosition = PixelCanvas.Snap(new Vector2(slide * t, 0f));
    }
}
