using UnityEngine;
using UnityEngine.UI;

/// A few pooled petals that scatter and drift down.
public class PetalBurst : MonoBehaviour
{
    [SerializeField] private Image[] petals;
    [SerializeField] private Sprite[] frames;

    private struct Petal { public Vector2 pos, vel; public float age, life, phase; }
    private Petal[] state;
    private int next;

    private void Awake()
    {
        state = new Petal[petals.Length];
        foreach (Image p in petals) p.enabled = false;
    }

    /// Position in the space of this object.
    public void Spawn(Vector2 position, int count, float speed = 60f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
            state[next] = new Petal
            {
                pos = position, life = Random.Range(0.55f, 0.95f), phase = Random.value * 6f,
                vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a) + 0.4f) * speed * Random.Range(0.7f, 1.2f)
            };
            petals[next].enabled = true;
            next = (next + 1) % petals.Length;
        }
    }

    private void Update()
    {
        float dt = PixelCanvas.DeltaTime;
        for (int i = 0; i < petals.Length; i++)
        {
            if (!petals[i].enabled) continue;
            Petal p = state[i];
            p.age += dt;
            if (p.age >= p.life) { petals[i].enabled = false; continue; }
            p.vel = Vector2.Lerp(p.vel, new Vector2(Mathf.Sin(p.age * 9f + p.phase) * 18f, -34f), dt * 6f);
            p.pos += p.vel * dt;
            state[i] = p;
            petals[i].sprite = frames[(int)(p.age * 9f + p.phase) % frames.Length];
            petals[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01((p.life - p.age) * 5f));
            petals[i].rectTransform.anchoredPosition = PixelCanvas.Snap(p.pos);
        }
    }
}
