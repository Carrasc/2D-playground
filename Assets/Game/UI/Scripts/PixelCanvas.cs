using UnityEngine;
using UnityEngine.UI;

/// Keeps the UI at a whole number of screen pixels per art pixel:
/// x2 at 720p and 1080p, x3 at 1440p, x4 at 4K. Every screen fits in 640 x 360 art pixels.
[RequireComponent(typeof(CanvasScaler))]
public class PixelCanvas : MonoBehaviour
{
    private const float ReferenceHeight = 540f;

    public static int Scale { get; private set; } = 2;

    private CanvasScaler scaler;
    private int width, height;

    private void Awake() { scaler = GetComponent<CanvasScaler>(); Apply(); }
    private void Update() { if (Screen.width != width || Screen.height != height) Apply(); }

    private void Apply()
    {
        width = Screen.width; height = Screen.height;
        int fit = Mathf.Min(width / 640, height / 360);
        Scale = Mathf.Max(1, Mathf.Min(Mathf.CeilToInt(height / ReferenceHeight - 0.25f), fit));
        scaler.scaleFactor = Scale;
    }

    /// Rounds a position in art pixels to the nearest whole screen pixel.
    public static Vector2 Snap(Vector2 p) => new Vector2(Mathf.Round(p.x * Scale) / Scale, Mathf.Round(p.y * Scale) / Scale);

    /// UI time: ignores Time.timeScale, and a long frame cannot skip an animation.
    public static float DeltaTime => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

    public static float EaseOut(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
}
