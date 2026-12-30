using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// The pictures of the upgrades: fire, ice, lightning, petals, shadows, the wind blade.
/// All sprites are drawn here in code, at the 32 pixels per unit of the game and in its dusk palette.
public class PlayerFx : MonoBehaviour
{
    // The palette of the game
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0), Cream = new Color32(255, 244, 224, 255), Gold = new Color32(255, 210, 122, 255),
        Orange = new Color32(255, 146, 84, 255), Coral = new Color32(240, 74, 98, 255), Magenta = new Color32(206, 56, 122, 255), Pink = new Color32(255, 150, 190, 255),
        Violet = new Color32(122, 66, 178, 255), Teal = new Color32(72, 224, 208, 255), Ice = new Color32(200, 248, 244, 255), Blue = new Color32(70, 134, 214, 255);

    private const float Ppu = 32f;

    /// One small moving picture
    private class Bit
    {
        public SpriteRenderer sprite;
        public Sprite[] frames;
        public Vector2 velocity;
        public float gravity, drag, age, life;
        public bool fade;
        public Color color;
    }

    /// Pictures that stay on an enemy (fire, ice) until the time is over or the enemy is gone
    private class Mark
    {
        public Enemy enemy;
        public Collider2D shape;
        public SpriteRenderer[] sprites;
        public Sprite[] frames;
        public bool fire;
        public float until, nextBit;
    }

    private class Wind
    {
        public PlayerPowers powers;
        public SpriteRenderer sprite;
        public Vector2 direction;
        public float travelled, nextGhost;
        public int damage;
        public bool first = true;
        public readonly HashSet<Enemy> hit = new HashSet<Enemy>();
    }

    private struct Ghost { public float time; public Vector2 position; public Sprite sprite; public Quaternion rotation; public Color color; }

    private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
    private readonly List<Bit> bits = new List<Bit>();
    private readonly Stack<Bit> spareBits = new Stack<Bit>();
    private readonly List<Mark> marks = new List<Mark>();
    private readonly List<Wind> winds = new List<Wind>();
    private readonly List<Ghost> ghosts = new List<Ghost>();

    private Transform root;
    private SpriteRenderer body;
    private Rigidbody2D rb;
    private PlayerPowers powers;
    private PlayerHealth health;
    private CharacterController2D controller;

    private Sprite[] flame, ember, dot, snow, crystal, petal, blossom, star, puff, streak, thorn, wind, ring, cut;
    private Sprite[] slash;
    private float slashRadius;
    private SpriteRenderer[] guard;
    private float guardGrow, guardAngle;
    private float runBit, auraBit;

    private Texture2D[] boltTextures;
    private Sprite[] boltSprites;
    private Color32[] boltPixels;
    private int nextBolt;
    private const int BoltSize = 240;

    private void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        powers = GetComponent<PlayerPowers>();
        health = GetComponent<PlayerHealth>();
        controller = GetComponent<CharacterController2D>();
        root = new GameObject("PlayerFx").transform;
        DrawSprites();
    }

    private void OnEnable() { controller.AirJumped += AirJump; }
    private void OnDisable() { controller.AirJumped -= AirJump; }

    private void OnDestroy()
    {
        foreach (UnityEngine.Object thing in made)
            Destroy(thing);
        if (root != null)
            Destroy(root.gameObject);
    }

    // ---- Called by the upgrades ----

    /// A puff of cloud under the feet
    public void AirJump()
    {
        Vector2 feet = (Vector2)transform.position + Vector2.down * 0.65f;
        for (int i = 0; i < 6; i++)
        {
            float side = (i - 2.5f) / 2.5f;
            Emit(puff, feet + Vector2.right * (side * 0.35f), new Vector2(side * 4.5f, -1.5f + Mathf.Abs(side) * 1.5f), 0.32f, new Color(1f, 1f, 1f, 0.9f), 0f, 6f);
        }
    }

    /// The true reach of a longer blade
    public void Slash(Vector2 center, float radius, bool down)
    {
        if (slash == null || !Mathf.Approximately(slashRadius, radius))
        {
            slashRadius = radius;
            slash = new[] { Crescent(radius, 7f, 75f, Cream, Teal), Crescent(radius, 4f, 65f, Ice, Teal), Crescent(radius, 2f, 50f, Teal, Blue) };
        }
        Color color = powers.IsBerserk ? (Color)Pink : powers.MomentumLevel >= 5 ? (Color)Gold : Color.white;
        Bit bit = Emit(slash, center, Vector2.zero, 0.13f, color);
        bit.fade = false;
        bit.sprite.transform.rotation = down ? Quaternion.Euler(0f, 0f, -90f) : transform.rotation;
    }

    public void Crit(Vector2 position)
    {
        Emit(star, position, Vector2.zero, 0.22f, Color.white).fade = false;
        for (int i = 0; i < 8; i++)
            Emit(dot, position, Around(i, 8) * Random.Range(6f, 11f), 0.3f, i % 2 == 0 ? Gold : Cream, 0f, 5f);
    }

    /// One long cut through the enemy
    public void Execute(Vector2 position)
    {
        Emit(cut, position, Vector2.zero, 0.24f, Color.white).fade = false;
        for (int i = 0; i < 10; i++)
            Emit(petal, position, new Vector2(Random.Range(-7f, 7f), Random.Range(1f, 7f)), 0.6f, i % 2 == 0 ? Coral : Magenta, 14f, 1f);
    }

    public void Burn(Enemy enemy, float seconds) { Stick(enemy, seconds, true); }

    public void Frost(Enemy enemy, float seconds)
    {
        if (Stick(enemy, seconds, false))
            for (int i = 0; i < 6; i++)
                Emit(snow, PlayerPowers.CenterOf(enemy), Around(i, 6) * 4f, 0.35f, Color.white, 0f, 4f);
    }

    /// Jagged lightning between two points
    public void Bolt(Vector2 from, Vector2 to)
    {
        if (boltTextures == null)
            MakeBolts();
        int index = nextBolt++ % boltTextures.Length;
        Vector2 middle = (from + to) / 2f;
        Array.Clear(boltPixels, 0, boltPixels.Length);

        Vector2 a = (from - middle) * Ppu + Vector2.one * BoltSize / 2f, b = (to - middle) * Ppu + Vector2.one * BoltSize / 2f;
        Vector2 side = Vector2.Perpendicular((b - a).normalized);
        int steps = Mathf.Max(3, Mathf.RoundToInt((b - a).magnitude / 14f));
        List<Vector2> points = new List<Vector2> { a };
        for (int i = 1; i < steps; i++)
            points.Add(Vector2.Lerp(a, b, i / (float)steps) + side * Random.Range(-9f, 9f));
        points.Add(b);
        for (int i = 1; i < points.Count; i++)
            BoltLine(points[i - 1], points[i], 4, Violet);
        for (int i = 1; i < points.Count; i++)
            BoltLine(points[i - 1], points[i], 3, Teal);
        for (int i = 1; i < points.Count; i++)
            BoltLine(points[i - 1], points[i], 1, Cream);

        boltTextures[index].SetPixels32(boltPixels);
        boltTextures[index].Apply(false);
        Emit(new[] { boltSprites[index] }, middle, Vector2.zero, 0.2f, Color.white);
        for (int i = 0; i < 5; i++)
            Emit(dot, to, Random.insideUnitCircle * 7f, 0.25f, i % 2 == 0 ? Teal : Cream, 0f, 4f);
    }

    /// The flying blade of wind. It cuts everything on its way until a wall stops it.
    public void Wave(PlayerPowers owner, Vector2 position, Vector2 direction, int damage)
    {
        SpriteRenderer sprite = NewSprite("Wind", 6);
        sprite.sprite = wind[0];
        sprite.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
        winds.Add(new Wind { powers = owner, sprite = sprite, direction = direction, damage = damage });
    }

    public void Shockwave(Vector2 position, float radius)
    {
        for (int i = 0; i < 14; i++)
        {
            float side = (i - 6.5f) / 6.5f;
            Emit(puff, position + Vector2.right * side * 0.4f, new Vector2(side * radius * 6f, Random.Range(0f, 2f)), 0.35f, i % 2 == 0 ? Gold : Cream, 0f, 5f);
        }
        Emit(star, position, Vector2.zero, 0.2f, Color.white).fade = false;
    }

    public void ShadowWaits(Vector2 from, float seconds)
    {
        for (float t = 0f; t < seconds; t += 0.07f)
            ghosts.Add(new Ghost { time = Time.time + t, position = from, sprite = body.sprite, rotation = transform.rotation, color = new Color(0.42f, 0.2f, 0.85f, 0.75f) });
    }

    public void ShadowCut(Vector2 from, Vector2 to)
    {
        const int copies = 6;
        for (int i = 0; i <= copies; i++)
            ghosts.Add(new Ghost { time = Time.time + 0.012f * i, position = Vector2.Lerp(from, to, i / (float)copies), sprite = body.sprite, rotation = transform.rotation, color = new Color(0.5f, 0.22f, 1f, 0.35f + 0.09f * i) });
        for (int i = 0; i <= 20; i++)
            Emit(streak, Vector2.Lerp(from, to, i / 20f) + Vector2.up * Random.Range(-0.4f, 0.7f), (to - from).normalized * 5f, 0.35f, i % 2 == 0 ? Violet : Magenta);
    }

    /// Thorns fly out as far as the blast reaches
    public void Thorns(float radius)
    {
        const int count = 20;
        for (int i = 0; i < count; i++)
        {
            Bit bit = Emit(thorn, BodyCenter, Around(i, count) * (radius / 0.24f), 0.26f, i % 2 == 0 ? Coral : Pink);
            bit.sprite.transform.rotation = Quaternion.Euler(0f, 0f, 360f * i / count);
        }
        Emit(ring, BodyCenter, Vector2.zero, 0.2f, Coral);
    }

    public void Parry(Vector2 position)
    {
        Emit(star, position, Vector2.zero, 0.25f, Color.white).fade = false;
        Emit(ring, position, Vector2.zero, 0.25f, Ice);
        for (int i = 0; i < 12; i++)
            Emit(streak, position, Around(i, 12) * 13f, 0.2f, i % 2 == 0 ? Cream : Teal, 0f, 3f).sprite.transform.rotation = Quaternion.Euler(0f, 0f, 30f * i);
    }

    public void GuardGrown()
    {
        guardGrow = 0f;
        for (int i = 0; i < 6; i++)
            Emit(petal, BodyCenter + Around(i, 6) * 1.6f, Around(i, 6) * -3f, 0.4f, Pink);
    }

    public void GuardBroken()
    {
        Emit(ring, BodyCenter, Vector2.zero, 0.25f, Pink);
        for (int i = 0; i < 18; i++)
            Emit(petal, BodyCenter + Around(i, 18), Around(i, 18) * Random.Range(5f, 10f), 0.7f, i % 3 == 0 ? Cream : Pink, 5f, 3f);
    }

    public void Rebirth()
    {
        Emit(star, BodyCenter, Vector2.zero, 0.35f, Color.white).fade = false;
        Emit(ring, BodyCenter, Vector2.zero, 0.35f, Cream);
        for (int i = 0; i < 48; i++)
            Emit(petal, BodyCenter, Around(i, 24) * (i < 24 ? 15f : 8f), 1.1f, i % 4 == 0 ? Cream : i % 4 == 1 ? Magenta : Pink, 2f, 2.5f);
    }

    // ---- Every frame ----

    private Vector2 BodyCenter { get { return (Vector2)transform.position + Vector2.up * 0.1f; } }

    private void Update()
    {
        float dt = Time.deltaTime;
        MoveBits(dt);
        MoveWinds(dt);
        UpdateMarks();
        UpdateGuard(dt);

        for (int i = ghosts.Count - 1; i >= 0; i--)
            if (Time.time >= ghosts[i].time)
            {
                Ghost ghost = ghosts[i];
                ghosts.RemoveAt(i);
                Bit bit = Emit(new[] { ghost.sprite }, ghost.position, Vector2.zero, 0.22f, ghost.color);
                bit.sprite.transform.rotation = ghost.rotation;
                bit.sprite.sortingOrder = body.sortingOrder - 1;
            }

        if (health.IsDead)
            return;

        // Wind behind light feet
        runBit -= dt;
        if (controller.speedMultiplier > 1f && Mathf.Abs(rb.linearVelocity.x) > 15f && runBit <= 0f)
        {
            runBit = 0.16f / controller.speedMultiplier / controller.speedMultiplier;
            float side = -Mathf.Sign(rb.linearVelocity.x);
            Emit(streak, (Vector2)transform.position + new Vector2(side * 0.5f, Random.Range(-0.6f, 0.7f)), new Vector2(side * 2f, 0f), 0.25f, new Color(1f, 0.96f, 0.88f, 0.7f));
        }

        // Embers of the red moon, sparks of the rhythm
        auraBit -= dt;
        if (auraBit <= 0f)
        {
            Vector2 near = (Vector2)transform.position + new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(-0.6f, 0.6f));
            if (powers.IsBerserk)
            {
                Emit(ember, near, new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(2f, 4f)), 0.5f, Random.value < 0.5f ? Coral : Magenta);
                auraBit = 0.025f;
            }
            else if (powers.MomentumLevel >= 2)
            {
                Emit(dot, near, new Vector2(0f, Random.Range(1.5f, 3f)), 0.4f, Gold);
                auraBit = 0.35f / powers.MomentumLevel;
            }
        }
    }

    private void MoveBits(float dt)
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit bit = bits[i];
            bit.age += dt;
            if (bit.age >= bit.life)
            {
                bit.sprite.enabled = false;
                bits[i] = bits[bits.Count - 1];
                bits.RemoveAt(bits.Count - 1);
                spareBits.Push(bit);
                continue;
            }
            bit.velocity.y -= bit.gravity * dt;
            bit.velocity *= Mathf.Max(0f, 1f - bit.drag * dt);
            bit.sprite.transform.position += (Vector3)(bit.velocity * dt);
            float t = bit.age / bit.life;
            bit.sprite.sprite = bit.frames[Mathf.Min((int)(t * bit.frames.Length), bit.frames.Length - 1)];
            if (bit.fade)
            {
                Color color = bit.color;
                color.a *= Mathf.Clamp01(2f - 2f * t);
                bit.sprite.color = color;
            }
        }
    }

    private void MoveWinds(float dt)
    {
        const float speed = 26f, range = 14f;
        for (int i = winds.Count - 1; i >= 0; i--)
        {
            Wind w = winds[i];
            float step = speed * dt;
            Vector2 position = w.sprite.transform.position;
            bool wall = Physics2D.Raycast(position, w.direction, step + 0.2f, 1 << 8);
            foreach (RaycastHit2D hit in Physics2D.CircleCastAll(position, 0.9f, w.direction, step, 1 << 9))
            {
                Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
                if (enemy == null || enemy.IsDead || !w.hit.Add(enemy))
                    continue;
                GameFx.HitSpark(PlayerPowers.CenterOf(enemy));
                w.powers.Strike(enemy, w.damage, w.direction.x >= 0f ? 1 : -1, DamageSource.Sword, w.first);
                w.first = false;
            }

            w.travelled += step;
            w.sprite.transform.position = position + w.direction * step;
            if (w.travelled >= w.nextGhost)
            {
                w.nextGhost += 0.9f;
                Bit ghost = Emit(wind, position, w.direction * 6f, 0.2f, new Color(1f, 1f, 1f, 0.5f));
                ghost.sprite.transform.rotation = w.sprite.transform.rotation;
            }
            if (!wall && w.travelled < range)
                continue;

            for (int k = 0; k < 8; k++)
                Emit(streak, position, new Vector2(Random.Range(-6f, 6f), Random.Range(-6f, 6f)), 0.25f, k % 2 == 0 ? Teal : Ice);
            Destroy(w.sprite.gameObject);
            winds.RemoveAt(i);
        }
    }

    // False when the enemy already had the mark
    private bool Stick(Enemy enemy, float seconds, bool fire)
    {
        Mark mark = marks.Find(m => m.enemy == enemy && m.fire == fire);
        if (mark != null)
        {
            mark.until = Time.time + seconds;
            return false;
        }
        mark = new Mark { enemy = enemy, shape = enemy.GetComponent<Collider2D>(), fire = fire, frames = fire ? flame : crystal, until = Time.time + seconds };
        // Two on a rat, more on a big one, and double size on a boss
        Vector2 size = mark.shape.bounds.size;
        int scale = size.y > 2.6f ? 2 : 1;
        int count = fire ? Mathf.Clamp(Mathf.RoundToInt(size.x * size.y / (0.34f * scale * scale)), 2, 7) : Mathf.Clamp(Mathf.RoundToInt(size.x / (0.27f * scale)), 2, 5);
        mark.sprites = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
        {
            mark.sprites[i] = NewSprite(fire ? "Fire" : "Ice", 4);
            mark.sprites[i].transform.localScale = new Vector3(scale, scale, 1f);
        }
        marks.Add(mark);
        return true;
    }

    private void UpdateMarks()
    {
        for (int i = marks.Count - 1; i >= 0; i--)
        {
            Mark mark = marks[i];
            bool over = mark.enemy == null || mark.shape == null || mark.enemy.IsDead || Time.time >= mark.until;
            if (over)
            {
                foreach (SpriteRenderer sprite in mark.sprites)
                    if (sprite != null)
                        Destroy(sprite.gameObject);
                marks.RemoveAt(i);
                continue;
            }

            // An enemy inside a portal is not there: its fire waits with it
            bool visible = mark.shape.enabled;
            Bounds bounds = mark.shape.bounds;
            int count = mark.sprites.Length;
            for (int k = 0; k < count; k++)
            {
                SpriteRenderer sprite = mark.sprites[k];
                sprite.enabled = visible;
                float side = 2f * k / (count - 1f) - 1f;
                if (mark.fire)
                {
                    sprite.sprite = mark.frames[(int)(Time.time * 12f + k * 1.7f) % mark.frames.Length];
                    sprite.flipX = k % 2 == 1;
                    sprite.transform.position = new Vector3(bounds.center.x + side * bounds.extents.x * 0.8f, bounds.min.y + bounds.size.y * (k % 2 == 1 ? 0.75f : count > 3 && k % 4 == 2 ? 0.5f : 0.3f), 0f);
                }
                else
                {
                    sprite.sprite = mark.frames[k == 0 ? 0 : k == count - 1 ? 2 : 1];
                    sprite.transform.position = new Vector3(bounds.center.x + side * bounds.extents.x * 1.1f, bounds.min.y + (k == 0 || k == count - 1 ? 0.25f : 0.15f) * sprite.transform.localScale.y, 0f);
                }
            }

            if (visible && Time.time >= mark.nextBit)
            {
                mark.nextBit = Time.time + 0.09f;
                Vector2 near = new Vector2(Random.Range(bounds.min.x, bounds.max.x), Random.Range(bounds.min.y, bounds.max.y));
                if (mark.fire)
                    Emit(ember, near, new Vector2(Random.Range(-0.5f, 0.5f), 3f), 0.45f, Random.value < 0.5f ? Orange : Gold);
                else
                    Emit(snow, near, new Vector2(0f, -1.2f), 0.5f, Color.white);
            }
        }
    }

    // Petals circle the player while the guard is ready
    private void UpdateGuard(float dt)
    {
        bool show = powers.GuardReady && !health.IsDead;
        if (guard == null)
        {
            if (!show)
                return;
            guard = new SpriteRenderer[8];
            for (int i = 0; i < guard.Length; i++)
                guard[i] = NewSprite("Guard", 0);
        }
        guardGrow = show ? Mathf.Min(1f, guardGrow + dt * 3f) : 0f;
        guardAngle += dt * 2.6f;
        for (int i = 0; i < guard.Length; i++)
        {
            float angle = guardAngle + i * Mathf.PI * 2f / guard.Length;
            guard[i].enabled = show;
            guard[i].sprite = blossom[(int)(angle * 1.3f) % blossom.Length];
            guard[i].color = i % 2 == 0 ? Pink : new Color32(255, 206, 222, 255);
            guard[i].transform.position = BodyCenter + new Vector2(Mathf.Cos(angle) * 1.05f, Mathf.Sin(angle) * 0.45f + Mathf.Sin(angle * 2f + i) * 0.12f) * (2f - guardGrow);
            guard[i].sortingOrder = body.sortingOrder + (Mathf.Sin(angle) > 0f ? -1 : 1);
        }
    }

    // ---- Helpers ----

    private static Vector2 Around(int index, int count)
    {
        float angle = Mathf.PI * 2f * index / count;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private Bit Emit(Sprite[] frames, Vector2 position, Vector2 velocity, float life, Color color, float gravity = 0f, float drag = 0f)
    {
        Bit bit = spareBits.Count > 0 ? spareBits.Pop() : new Bit { sprite = NewSprite("Bit", 6) };
        bit.frames = frames;
        bit.velocity = velocity;
        bit.gravity = gravity;
        bit.drag = drag;
        bit.age = 0f;
        bit.life = life;
        bit.color = color;
        bit.fade = true;
        bit.sprite.enabled = true;
        bit.sprite.sprite = frames[0];
        bit.sprite.color = color;
        bit.sprite.sortingOrder = body.sortingOrder + 6;
        bit.sprite.transform.SetPositionAndRotation(position, Quaternion.identity);
        bits.Add(bit);
        return bit;
    }

    private SpriteRenderer NewSprite(string label, int order)
    {
        GameObject go = new GameObject(label);
        go.transform.SetParent(root, false);
        SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
        sprite.sharedMaterial = body.sharedMaterial;
        sprite.sortingLayerID = body.sortingLayerID;
        sprite.sortingOrder = body.sortingOrder + order;
        return sprite;
    }

    // ---- Drawing ----

    private void DrawSprites()
    {
        flame = new[]
        {
            Pixels("...r....", "...rr...", "..rrr...", "..roor..", ".rooor..", ".royyor.", ".ryyyyr.", "..ywwy..", "...yy..."),
            Pixels("....r...", "...rr...", "...rrr..", "..roor..", "..rooor.", ".royyor.", ".ryyyyr.", "..ywwy..", "...yy..."),
            Pixels("........", "..r.....", "..rr.r..", "..rorr..", ".rooor..", ".royyor.", ".ryyyyr.", "..ywwy..", "...yy..."),
        };
        ember = new[] { Pixels("ww", "ww"), Pixels("w.", ".w"), Pixels("w") };
        dot = new[] { Pixels(".w.", "www", ".w."), Pixels("ww", "ww"), Pixels("w") };
        snow = new[] { Pixels("w.w", ".i.", "w.w"), Pixels(".i.", "iwi", ".i."), Pixels("i") };
        crystal = new[]
        {
            Pixels("i......", "wi.....", "wii..i.", "iwit.wi", "iitttii", ".itbtib", ".ttbbt."),
            Pixels("...i...", "..wi...", "..wit..", ".iwit.i", "iwittit", "iitbttb", ".tbbbt."),
            Pixels("......i", ".....iw", ".i..iiw", "iw.tiwi", "iitttii", "bitbti.", ".tbbtt."),
        };
        petal = new[] { Pixels(".ww.", "wwww", ".www", "..w."), Pixels("..w.", ".www", "wwww", ".ww."), Pixels("....", "wwww", ".ww.", "...."), Pixels(".w..", "www.", "wwww", ".ww.") };
        blossom = new[] { Pixels("..ww..", ".wwww.", "wwwwww", ".wwwww", "..iww.", "...i.."), Pixels("......", ".ww.w.", "wwwwww", "wwwwww", ".iwwi.", "......"), Pixels("...ww.", "..wwww", ".wwwww", "wwwwi.", ".wwi..", "......") };
        puff = new[]
        {
            Pixels("..www..", ".wwwww.", "wwwwwww", "wwwwwww", ".wwwwi.", "..iii.."),
            Pixels(".......", "..www..", ".wwwww.", ".wwwwi.", "..iii..", "......."),
            Pixels(".......", ".......", "..ww...", "..wi...", ".......", "......."),
        };
        streak = new[] { Pixels("wwwwwwwwww"), Pixels(".wwwwwwww."), Pixels("...wwww...") };
        thorn = new[] { Pixels("ww......", "wwwww...", "wwwwwwww", "wwwww...", "ww......") };
        star = new[] { Star(20, 1.6f), Star(27, 1.9f), Star(18, 1.1f), Star(10, 0.7f) };
        ring = new[] { Ring(16, 3), Ring(28, 3), Ring(38, 2), Ring(45, 1) };
        cut = new[] { Cut(40, 3f), Cut(60, 4f), Cut(66, 2f), Cut(60, 0.8f) };
        wind = new[] { Crescent(1.15f, 9f, 80f, Cream, Teal), Crescent(1.15f, 5f, 70f, Ice, Teal) };
    }

    private Sprite Pixels(params string[] rows)
    {
        return Draw(rows[0].Length, rows.Length, (x, y) =>
        {
            switch (rows[rows.Length - 1 - y][x])
            {
                case 'w': return new Color32(255, 255, 255, 255);
                case 'y': return Gold;
                case 'o': return Orange;
                case 'r': return Coral;
                case 'i': return Ice;
                case 't': return Teal;
                case 'b': return Blue;
                default: return Clear;
            }
        });
    }

    // Four long points
    private Sprite Star(int reach, float width)
    {
        return Draw(reach * 2 + 1, reach * 2 + 1, (x, y) =>
        {
            float along = Mathf.Max(Mathf.Abs(x - reach), Mathf.Abs(y - reach)), across = Mathf.Min(Mathf.Abs(x - reach), Mathf.Abs(y - reach));
            float half = width * 3f * Mathf.Pow(1f - along / reach, 1.6f) + 0.6f;
            if (across > half || along >= reach)
                return Clear;
            return across < half * 0.45f ? Cream : across < half * 0.8f ? Gold : Orange;
        });
    }

    private Sprite Ring(int radius, int thickness)
    {
        return Draw(radius * 2 + 1, radius * 2 + 1, (x, y) =>
        {
            float distance = Mathf.Sqrt((x - radius) * (x - radius) + (y - radius) * (y - radius));
            return distance <= radius && distance > radius - thickness ? new Color32(255, 255, 255, 255) : Clear;
        });
    }

    private Sprite Cut(int length, float width)
    {
        return Draw(length * 2, 13, (x, y) =>
        {
            float t = Mathf.Abs(x - length) / (float)length, distance = Mathf.Abs(y - 6 + (x - length) * 0.05f);
            float half = width * (1f - t);
            return distance < half * 0.5f ? Cream : distance < half ? Coral : distance < half + 0.8f && t < 0.9f ? Magenta : Clear;
        });
    }

    // A blade shape on the right side of a circle, thick in the middle and pointed at both ends
    private Sprite Crescent(float radius, float thickness, float halfAngle, Color32 inner, Color32 outer)
    {
        int r = Mathf.CeilToInt(radius * Ppu);
        return Draw(r * 2 + 1, r * 2 + 1, (x, y) =>
        {
            float dx = x - r, dy = y - r;
            float angle = Mathf.Abs(Mathf.Atan2(dy, dx)) * Mathf.Rad2Deg;
            if (angle > halfAngle)
                return Clear;
            float thick = Mathf.Max(1f, thickness * Mathf.Cos(angle / halfAngle * Mathf.PI / 2f));
            float depth = r - Mathf.Sqrt(dx * dx + dy * dy);
            if (depth < 0f || depth > thick)
                return Clear;
            return depth < thick * 0.55f ? inner : outer;
        });
    }

    private Sprite Draw(int width, int height, Func<int, int, Color32> pixel)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = pixel(x, y);
        texture.SetPixels32(pixels);
        texture.Apply(false);
        return MakeSprite(texture);
    }

    private Sprite MakeSprite(Texture2D texture)
    {
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
        made.Add(sprite);
        made.Add(texture);
        return sprite;
    }

    private void MakeBolts()
    {
        boltPixels = new Color32[BoltSize * BoltSize];
        boltTextures = new Texture2D[6];
        boltSprites = new Sprite[boltTextures.Length];
        for (int i = 0; i < boltTextures.Length; i++)
        {
            boltTextures[i] = new Texture2D(BoltSize, BoltSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            boltSprites[i] = MakeSprite(boltTextures[i]);
        }
    }

    private void BoltLine(Vector2 a, Vector2 b, int size, Color32 color)
    {
        int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = Vector2.Lerp(a, b, steps == 0 ? 0f : i / (float)steps);
            int px = Mathf.RoundToInt(point.x) - size / 2, py = Mathf.RoundToInt(point.y) - size / 2;
            for (int y = py; y < py + size; y++)
                for (int x = px; x < px + size; x++)
                    if (x >= 0 && y >= 0 && x < BoltSize && y < BoltSize)
                        boltPixels[y * BoltSize + x] = color;
        }
    }
}
