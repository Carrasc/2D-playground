using UnityEngine;

/// Endless parallax for one background or foreground strip. Runs after Cinemachine has moved the camera.
/// Horizontal: follow = 1 stays glued to the camera (sky), 0 moves with the world, below 0 passes in front faster.
/// Vertical: the strip glides between two fixed offsets from the camera, so its edges can never come into view.
[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(SpriteRenderer))]
public class ParallaxLayer : MonoBehaviour
{
    [Range(-1f, 1f)] public float follow = 0.5f;
    [Tooltip("Vertical offset from the camera when it is at the lowest point of the level")] public float offsetAtBottom;
    [Tooltip("Vertical offset from the camera when it is at the highest point of the level")] public float offsetAtTop;
    [Tooltip("Lowest and highest camera height in the level")] public Vector2 cameraRange = new Vector2(8.4375f, 51.5625f);
    [Tooltip("Shifts the pattern sideways")] public float phase;

    private Transform cam;
    private float tileWidth;

    private void Awake()
    {
        Sprite sprite = GetComponent<SpriteRenderer>().sprite;
        tileWidth = sprite.rect.width / sprite.pixelsPerUnit;
    }

    private void LateUpdate()
    {
        if (cam == null)
        {
            if (Camera.main == null) return;
            cam = Camera.main.transform;
        }
        Place(cam.position);
    }

    public void Place(Vector3 c)
    {
        if (tileWidth <= 0f) Awake();
        float t = Mathf.InverseLerp(cameraRange.x, cameraRange.y, c.y);
        float x = c.x - Mathf.Repeat(c.x * (1f - follow) + phase, tileWidth) + tileWidth * 0.5f;
        transform.position = new Vector3(x, c.y + Mathf.Lerp(offsetAtBottom, offsetAtTop, t), transform.position.z);
    }
}
