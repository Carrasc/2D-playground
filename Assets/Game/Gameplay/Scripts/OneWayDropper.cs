using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Lets a character fall through the one-way platform it stands on. Used by the player and by ground enemies.
public class OneWayDropper : MonoBehaviour
{
    [SerializeField] private LayerMask oneWayLayers = 1 << 11;
    [SerializeField] private LayerMask solidLayers = 1 << 8;
    [SerializeField] private float startSpeed = 3f;     // Small push down so the drop feels immediate
    [SerializeField] private float maxTime = 0.6f;

    public bool IsDropping { get; private set; }

    private Rigidbody2D rb;
    private readonly List<Collider2D> own = new List<Collider2D>();
    private readonly List<Collider2D> ignored = new List<Collider2D>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.GetAttachedColliders(own);
    }

    /// Starts falling through the platform underneath. False when there is none (or solid ground is in the way).
    public bool TryDrop()
    {
        if (IsDropping)
            return false;

        Bounds body = BodyBounds();
        Vector2 feet = new Vector2(body.center.x, body.min.y);
        Vector2 size = new Vector2(body.size.x * 0.9f, 0.3f);
        if (Physics2D.OverlapBox(feet, size, 0f, solidLayers))
            return false;

        ignored.Clear();
        // Reaches up a little, for a body that got caught halfway through a platform
        ignored.AddRange(Physics2D.OverlapBoxAll(feet + Vector2.up * 0.17f, new Vector2(size.x, 0.64f), 0f, oneWayLayers));
        if (ignored.Count == 0)
            return false;

        StartCoroutine(Drop());
        return true;
    }

    private IEnumerator Drop()
    {
        IsDropping = true;
        SetIgnored(true);
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, -startSpeed));

        // Solid again once the body is completely clear of any platform
        float startY = transform.position.y;
        for (float time = 0f; time < maxTime; time += Time.fixedDeltaTime)
        {
            yield return new WaitForFixedUpdate();
            Bounds body = BodyBounds();
            if (transform.position.y < startY - 0.5f && !Physics2D.OverlapBox(body.center, body.size, 0f, oneWayLayers))
                break;
        }
        Finish();
    }

    private void OnDisable()
    {
        if (IsDropping)
            Finish();
    }

    private void Finish()
    {
        SetIgnored(false);
        IsDropping = false;
    }

    private void SetIgnored(bool ignore)
    {
        foreach (Collider2D platform in ignored)
            foreach (Collider2D body in own)
                if (platform != null && body != null)
                    Physics2D.IgnoreCollision(body, platform, ignore);
    }

    private Bounds BodyBounds()
    {
        Bounds bounds = own[0].bounds;
        for (int i = 1; i < own.Count; i++)
            bounds.Encapsulate(own[i].bounds);
        return bounds;
    }
}
