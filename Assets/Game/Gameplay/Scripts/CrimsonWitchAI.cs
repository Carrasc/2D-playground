using System.Collections;
using UnityEngine;

/// Boss: the crimson witch. Fans and rings of bolts that can be struck back, casts from one place after another,
/// and fire raining along the ground. Later she calls her bats, and appears together with false images of herself:
/// only the real one shows the "!". After every pattern she sinks down, out of breath.
public class CrimsonWitchAI : CasterAI
{
    [Header("Crimson witch")]
    [SerializeField] private string title = "The Crimson Witch";
    [SerializeField] private float recovery = 1.5f;
    [SerializeField] private FallingHazard fire;
    [SerializeField] private BatAI batPrefab;
    [SerializeField] private int maxBats = 2;

    private int stage = 1, lastMove = -1;
    private float nextSide;
    private int side = 1;
    private readonly SpriteRenderer[] images = new SpriteRenderer[2];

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

    // The images do what she does
    private void LateUpdate()
    {
        foreach (SpriteRenderer image in images)
        {
            image.sprite = sprite.sprite;
            image.color = new Color(1f, 1f, 1f, sprite.color.a * 0.8f);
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
        if (AttackReady && ToPlayer.magnitude < 14f)
        {
            int move = Random.Range(0, stage + 2);
            if (move == lastMove)
                move = (move + 1) % (stage + 2);
            if (TryAttack(move switch { 0 => Volleys(), 1 => Haunt(), 2 => FireRain(), 3 => CallBats(), _ => Images() }))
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
        anim.Do("cast_windup", 0.9f);
        yield return Tired(0.9f);
    }

    // Comes down to where the sword reaches her
    private IEnumerator Rest()
    {
        yield return LowerStaff();
        for (float t = 0f; t < recovery; t += Step)
        {
            float height = squad.LandingSpot.y + feet + 0.2f - transform.position.y;
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, new Vector2(0f, Mathf.Clamp(height * 4f, -7f, 2f)), 60f * Time.fixedDeltaTime);
            yield return null;
        }
    }

    // A fan at first; from stage 2 every second volley is a ring with a gap that turns
    private IEnumerator Volleys()
    {
        for (int volley = 0; volley < stage; volley++)
        {
            yield return RaiseStaff(volley == 0 ? windup : 0.45f);
            if (volley % 2 == 0)
                Fan(5, 17f);
            else
                for (int i = 0; i < 9; i++)
                    Shoot(Quaternion.Euler(0f, 0f, 30f + volley * 25f + i * 36f) * Vector2.right, boltSpeed);
            yield return Tired(0.2f);
        }
        yield return Rest();
    }

    // Vanishes and casts at once wherever she comes back
    private IEnumerator Haunt()
    {
        for (int i = 0; i <= stage; i++)
        {
            yield return Blink(0.22f, 5f, 7.5f);
            yield return RaiseStaff(i == 0 ? windup : 0.42f);
            Fan(stage == 1 ? 1 : 3, 14f);
            yield return Tired(0.25f);
        }
        yield return Rest();
    }

    // A line of fire that sweeps across, with a gap to stand in
    private IEnumerator FireRain()
    {
        for (int sweep = 0; sweep < Mathf.Min(stage, 2); sweep++)
        {
            yield return RaiseStaff(sweep == 0 ? windup : 0.4f);
            int direction = Chance(0.5f) ? 1 : -1;
            int gap = Random.Range(2, 7);
            Vector2 center = squad.LandingSpot;
            for (int i = 0; i < 9; i++)
            {
                if (i != gap)
                    FallingHazard.Drop(fire, center + new Vector2((i - 4) * 1.9f * direction, 0.3f), 0.85f);
                yield return Tired(0.08f);
            }
        }
        yield return Rest();
    }

    private IEnumerator CallBats()
    {
        yield return RaiseStaff(windup);
        int alive = 0;
        foreach (EnemyAI enemy in All)
            if (enemy is BatAI && !enemy.Life.IsDead)
                alive++;
        for (int i = alive; i < maxBats; i++)
        {
            Vector2 point = InsideArena(Center + new Vector2(i % 2 == 0 ? 2.5f : -2.5f, 1.5f));
            GameFx.Smoke(point);
            Instantiate(batPrefab).PlaceAt(point);
        }
        yield return LowerStaff();
        yield return Tired(0.4f);
    }

    // Three of them fade in around the player. The two without "!" are only pictures, their bolts never come.
    private IEnumerator Images()
    {
        for (int round = 0; round < 2; round++)
        {
            yield return Fade(1f, 0f, 0.22f);
            yield return Wait(0.2f);
            Vector2 center = squad.PlayerPosition;
            int real = Random.Range(0, 3);
            Vector2[] places = { new Vector2(-6f, 1.8f), new Vector2(Chance(0.5f) ? 2f : -2f, 4.8f), new Vector2(6f, 1.8f) };
            transform.position = InsideArena(center + places[real]);
            Face(ToPlayer.x);
            for (int i = 0; i < images.Length; i++)
            {
                Vector2 place = center + places[(real + 1 + i) % 3];
                images[i].transform.position = place + Vector2.down * feet;
                images[i].flipX = place.x > center.x;
                images[i].enabled = true;
            }
            yield return Fade(0f, 1f, 0.25f);
            yield return RaiseStaff(0.6f);
            foreach (SpriteRenderer image in images)
            {
                GameFx.Smoke(image.transform.position + Vector3.up * feet);
                image.enabled = false;
            }
            Fan(5, 14f);
            yield return Tired(0.3f);
        }
        yield return Rest();
    }
}
