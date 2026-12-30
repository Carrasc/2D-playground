using UnityEngine;

/// A bubble around an enemy that takes one hit for it. Cast by the hexer.
public class Ward : MonoBehaviour
{
    private const float Lifetime = 12f;

    private Enemy life;
    private SpriteRenderer bubble;
    private float age;

    public void Setup(Sprite picture)
    {
        life = GetComponent<Enemy>();
        life.Guards.Insert(0, TakeHit);
        BoxCollider2D body = GetComponent<BoxCollider2D>();
        bubble = new GameObject("Bubble").AddComponent<SpriteRenderer>();
        bubble.transform.SetParent(transform, false);
        bubble.transform.localPosition = body.offset;
        bubble.transform.localScale = Vector3.one * Mathf.Max(1f, Mathf.Round(body.size.y / 1.4f));
        bubble.sprite = picture;
        bubble.sortingOrder = 3;
    }

    private int TakeHit(int damage, int direction, DamageSource source)
    {
        if (source == DamageSource.Effect)
            return damage;
        GameFx.HitSpark(bubble.transform.position);
        GameFx.Smoke(bubble.transform.position);
        Destroy(this);
        life.Guards.Remove(TakeHit);
        return 0;
    }

    private void Update()
    {
        age += Time.deltaTime;
        bubble.color = new Color(1f, 1f, 1f, 0.75f + 0.2f * Mathf.Sin(age * 5f));
        if (age > Lifetime || life.IsDead)
            Destroy(this);
    }

    private void OnDestroy()
    {
        life.Guards.Remove(TakeHit);
        if (bubble != null)
            Destroy(bubble.gameObject);
    }
}
