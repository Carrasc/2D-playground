using System.Collections;
using UnityEngine;

/// Boss: the lantern keeper. Fans of orbs that can be struck back, chains of swoops out of nowhere, and lantern fire
/// raining along the ground. Later it calls skeletons, closes the ring of orbs, and swoops together with false images
/// of itself: only the real one shows the "!". After every pattern it hangs low, out of breath.
public class WraithAI : FloatingEnemyAI
{
    [Header("Lantern keeper")]
    [SerializeField] private string title = "The Lantern Keeper";
    [SerializeField] private float recovery = 1.5f;
    [SerializeField] private float swoopSpeed = 16f;
    [SerializeField] private Vector2 hitSize = new Vector2(1.7f, 2.4f);
    [SerializeField] private Arrow orbPrefab;
    [SerializeField] private FallingHazard fire;
    [SerializeField] private HuskAI huskPrefab;

    private int stage = 1, lastMove = -1;
    private float nextSide;
    private int side = 1;
    private readonly SpriteRenderer[] images = new SpriteRenderer[2];
    private Vector2 divePoint;

    public override bool AttacksFromDistance { get { return true; } }

    protected override void Awake()
    {
        base.Awake();
        IsBoss = true;
        for (int i = 0; i < images.Length; i++)
        {
            images[i] = new GameObject("Image").AddComponent<SpriteRenderer>();
            images[i].transform.localScale = sprite.transform.lossyScale;
            images[i].sharedMaterial = sprite.sharedMaterial;
            images[i].enabled = false;
        }
    }

    private void Start() { BossTitle.Show(Life, title); }

    protected override void OnDied()
    {
        BossTitle.Hide(Life);
        base.OnDied();
    }

    private void OnDestroy()
    {
        BossTitle.Hide(Life);
        foreach (SpriteRenderer image in images)
            if (image != null)
                Destroy(image.gameObject);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (!images[0].enabled)
            return;
        // The images dive through the same point as the real one
        foreach (SpriteRenderer image in images)
        {
            image.sprite = sprite.sprite;
            image.color = new Color(1f, 1f, 1f, sprite.color.a * (unstoppable ? 0.55f : 0.85f));
            if (unstoppable)
                image.transform.position = Vector2.MoveTowards(image.transform.position, divePoint, swoopSpeed * Step * 0.8f);
        }
    }

    protected override void ActionEnded()
    {
        base.ActionEnded();
        foreach (SpriteRenderer image in images)
            if (image != null)
                image.enabled = false;
    }

    protected override void Think()
    {
        int nextPhase = Life.Health * 3 > Life.MaxHealth * 2 ? 1 : Life.Health * 3 > Life.MaxHealth ? 2 : 3;
        if (nextPhase > stage)
        {
            stage = nextPhase;
            WaveDirector.Instance?.CallHelpers(stage);
            Act(Rage());
            return;
        }

        Face(ToPlayer.x);
        book.Play("idle");
        if (AttackReady && ToPlayer.magnitude < 14f)
        {
            int move = Random.Range(0, stage + 2);
            if (move == lastMove)
                move = (move + 1) % (stage + 2);
            if (TryAttack(move switch { 0 => Orbs(), 1 => Swoops(), 2 => FireRain(), 3 => Summon(), _ => Images() }))
            {
                lastMove = move;
                return;
            }
        }

        if (Time.time > nextSide)
        {
            nextSide = Time.time + Random.Range(1.5f, 2.5f);
            side = -side;
        }
        Glide(InsideArena(squad.PlayerPosition + new Vector2(side * 5.5f, 3.4f) + Bob(0.5f)), RunSpeed * (ToPlayer.magnitude > 12f ? 2f : 1f));
    }

    private IEnumerator Rage()
    {
        CameraShake.Shake(4f, 0.6f);
        yield return Tired(0.9f);
    }

    // Comes down to where the sword reaches it
    private IEnumerator Rest()
    {
        for (float t = 0f; t < recovery; t += Step)
        {
            float height = squad.LandingSpot.y + 1.6f - transform.position.y;
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, new Vector2(0f, Mathf.Clamp(height * 4f, -7f, 2f)), 60f * Time.fixedDeltaTime);
            yield return null;
        }
    }

    // A fan at first; from stage 2 a ring with a gap that turns
    private IEnumerator Orbs()
    {
        for (int volley = 0; volley < stage; volley++)
        {
            yield return Telegraph(volley == 0 ? windup : 0.45f, "idle");
            bool ring = stage >= 2 && volley % 2 == 1;
            int count = ring ? 9 : 5;
            for (int i = 0; i < count; i++)
            {
                float angle = ring ? 30f + volley * 25f + i * 36f : (i - 2) * 17f;
                Shoot(Quaternion.Euler(0f, 0f, angle) * (ring ? Vector2.right : ToPlayer.normalized));
            }
        }
        yield return Rest();
    }

    private void Shoot(Vector2 direction)
    {
        Arrow orb = Instantiate(orbPrefab, Center, Quaternion.identity);
        orb.Sender = this;
        orb.Launch(direction);
    }

    private IEnumerator Swoops()
    {
        for (int i = 0; i <= stage; i++)
        {
            yield return Fade(1f, 0f, 0.22f);
            yield return Wait(0.25f);
            transform.position = Ambush();
            yield return Fade(0f, 1f, 0.22f);
            yield return Swoop(i == 0 ? windup : 0.42f, swoopSpeed, hitSize);
        }
        yield return Rest();
    }

    // A line of fire that sweeps across, with a gap to stand in
    private IEnumerator FireRain()
    {
        yield return Telegraph(windup, "idle");
        for (int sweep = 0; sweep < Mathf.Min(stage, 2); sweep++)
        {
            int direction = Chance(0.5f) ? 1 : -1;
            int gap = Random.Range(2, 7);
            Vector2 center = squad.LandingSpot;
            for (int i = 0; i < 9; i++)
            {
                if (i != gap)
                    FallingHazard.Drop(fire, center + new Vector2((i - 4) * 1.9f * direction, 0.3f), 0.85f);
                yield return Tired(0.08f);
            }
            yield return Tired(0.35f);
        }
        yield return Rest();
    }

    private IEnumerator Summon()
    {
        yield return Telegraph(windup, "idle");
        int alive = 0;
        foreach (EnemyAI enemy in All)
            if (enemy is HuskAI)
                alive++;
        for (int i = alive; i < 3; i++)
            SummonHusk(huskPrefab, i % 2 == 0 ? 1 : -1);
        yield return Tired(0.6f);
    }

    // Three of them fade in around the player. The two without "!" are only pictures.
    private IEnumerator Images()
    {
        for (int round = 0; round < 2; round++)
        {
            yield return Fade(1f, 0f, 0.22f);
            yield return Wait(0.2f);
            Vector2 center = squad.PlayerPosition;
            int real = Random.Range(0, 3);
            Vector2[] places = { new Vector2(-4.8f, 2f), new Vector2(0f, 4.6f), new Vector2(4.8f, 2f) };
            transform.position = InsideArena(center + places[real]);
            for (int i = 0; i < 2; i++)
            {
                images[i].transform.position = center + places[(real + 1 + i) % 3];
                images[i].flipX = images[i].transform.position.x > center.x;
                images[i].enabled = true;
            }
            yield return Fade(0f, 1f, 0.25f);
            divePoint = center;
            yield return Swoop(0.6f, swoopSpeed, hitSize);
            images[0].enabled = images[1].enabled = false;
        }
        yield return Rest();
    }
}
