using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Tiny arrows at the edge of the screen, only when the player could be left searching:
/// few enemies remain, or none is in view.
[DefaultExecutionOrder(1000)]
public class EnemyMarkersView : MonoBehaviour
{
    [SerializeField] private Image[] markers;
    [SerializeField] private Sprite straight, diagonal;     // pointing right, pointing up right
    [SerializeField] private int fewEnemies = 3;
    [SerializeField] private int inset = 14;
    [SerializeField] private Vector2 cornerLeft = new Vector2(218f, 64f), cornerRight = new Vector2(96f, 76f);  // kept free for the HUD

    private IHealthBarTarget[] picks;
    private float[] distances;
    private Camera cam;

    private void Awake()
    {
        picks = new IHealthBarTarget[markers.Length];
        distances = new float[markers.Length];
        foreach (Image m in markers) m.color = new Color(1f, 1f, 1f, 0f);
    }

    private void LateUpdate()
    {
        if (cam == null) { cam = Camera.main; if (cam == null) return; }
        int count = 0, visible = 0, alive = 0;
        List<IHealthBarTarget> targets = GameState.HealthBarTargets;
        for (int i = 0; i < targets.Count; i++)
        {
            if (!EnemyBarsView.IsAlive(targets[i]) || targets[i].Health <= 0) continue;
            alive++;
            Vector3 v = cam.WorldToViewportPoint(targets[i].BarAnchor.position);
            if (v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f) { visible++; continue; }
            float d = ((Vector2)v - new Vector2(0.5f, 0.5f)).sqrMagnitude;
            int at = count;
            while (at > 0 && distances[at - 1] > d) at--;       // keep the nearest ones, sorted
            if (at >= picks.Length) continue;
            for (int k = Mathf.Min(count, picks.Length - 1); k > at; k--) { picks[k] = picks[k - 1]; distances[k] = distances[k - 1]; }
            picks[at] = targets[i]; distances[at] = d;
            if (count < picks.Length) count++;
        }
        if (GameState.Phase != GamePhase.Playing || (visible > 0 && alive > fewEnemies)) count = 0;

        Vector2 size = new Vector2(Screen.width, Screen.height) / PixelCanvas.Scale;
        for (int i = 0; i < markers.Length; i++)
        {
            Image m = markers[i];
            float a = Mathf.MoveTowards(m.color.a, i < count ? 0.95f : 0f, PixelCanvas.DeltaTime * 6f);
            if (m.color.a != a) m.color = new Color(1f, 1f, 1f, a);
            if (i >= count) { picks[i] = null; continue; }

            Vector2 p = (Vector2)cam.WorldToScreenPoint(picks[i].BarAnchor.position) / PixelCanvas.Scale;
            Vector2 at = new Vector2(Mathf.Clamp(p.x, inset, size.x - inset), Mathf.Clamp(p.y, inset, size.y - inset));
            if (at.x < cornerLeft.x) at.y = Mathf.Min(at.y, size.y - cornerLeft.y);
            if (at.x > size.x - cornerRight.x) at.y = Mathf.Min(at.y, size.y - cornerRight.y);

            Vector2 dir = p - at;
            int octant = Mathf.RoundToInt(Mathf.Atan2(dir.y, dir.x) / (Mathf.PI / 4f)) & 7;
            m.sprite = (octant & 1) == 0 ? straight : diagonal;
            m.rectTransform.localEulerAngles = new Vector3(0f, 0f, (octant >> 1) * 90f);
            float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 5f) * 1.2f);
            float angle = octant * Mathf.PI / 4f;
            m.rectTransform.anchoredPosition = PixelCanvas.Snap(at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * bob);
        }
    }
}
