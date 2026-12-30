using UnityEngine;

public enum EliteKind { Swift, Armored, Explosive, Splitting, Vampiric }

/// Makes a wave enemy special: a glowing outline in the colour of its talent, more health, and one twist.
/// Swift: faster. Armored: a hard shell first. Explosive: leaves a bomb. Splitting: leaves two small ones.
/// Vampiric: heals when it hurts the player. Deadly ones (late waves) hit for one blossom more.
public class Elite : MonoBehaviour
{
    private static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor"), Brightness = Shader.PropertyToID("_Brightness"), Width = Shader.PropertyToID("_Width");
    private static readonly Color[] colors =
    {
        new Color(0.35f, 0.95f, 1f), new Color(1f, 0.85f, 0.35f), new Color(1f, 0.45f, 0.15f), new Color(0.6f, 1f, 0.4f), new Color(1f, 0.15f, 0.35f)
    };

    private EliteKind kind;
    private EnemyAI enemy, original;
    private Bomb bomb;
    private int shell;

    /// The original is the prefab, used for the small ones of a splitting elite
    public static void Make(EnemyAI enemy, EliteKind kind, Material outline, Bomb bomb, EnemyAI original, bool deadly = false)
    {
        Elite elite = enemy.gameObject.AddComponent<Elite>();
        elite.kind = kind;
        elite.enemy = enemy;
        elite.bomb = bomb;
        elite.original = original;
        enemy.Configure(1.35f, kind == EliteKind.Swift ? 1.35f : 1f, kind == EliteKind.Swift ? 0.6f : 0.85f);
        enemy.Life.scoreValue *= 2;
        enemy.Life.SetMaterial(outline);
        elite.Glow(deadly ? 3f : 2f);
        if (deadly)
            enemy.HitHarder();

        enemy.Life.Died += elite.OnDied;
        if (kind == EliteKind.Vampiric)
            enemy.LandedHit += () => { enemy.Life.Heal(enemy.Life.MaxHealth / 2); GameFx.Smoke(enemy.transform.position); };
        if (kind == EliteKind.Armored)
        {
            elite.shell = Mathf.RoundToInt(enemy.Life.MaxHealth * 0.5f);
            enemy.Life.Guards.Insert(0, elite.Shell);
        }
    }

    private void Glow(float width)
    {
        SpriteRenderer sprite = enemy.Life.Body;
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        sprite.GetPropertyBlock(block);
        block.SetColor(OutlineColor, colors[(int)kind]);
        block.SetFloat(Brightness, 1.25f);
        block.SetFloat(Width, width);
        sprite.SetPropertyBlock(block);
    }

    private int Shell(int damage, int direction, DamageSource source)
    {
        if (shell <= 0)
            return damage;
        shell -= source == DamageSource.Sword ? damage : damage * 2;
        GameFx.HitSpark(enemy.transform.position + Vector3.up * 0.8f);
        if (shell <= 0)
            GameFx.Smoke(enemy.transform.position + Vector3.up * 0.8f);
        return 0;
    }

    private void OnDied()
    {
        Vector2 place = enemy.transform.position;
        if (kind == EliteKind.Explosive)
            Instantiate(bomb, place + Vector2.up * 0.6f, Quaternion.identity).Launch(new Vector2(0f, 5f), 1f);
        if (kind != EliteKind.Splitting)
            return;
        for (int side = -1; side <= 1; side += 2)
        {
            EnemyAI small = Instantiate(original, place, Quaternion.identity);
            small.PlaceAt(place + Vector2.up * 0.1f);
            small.Life.scoreValue /= 3;
            small.Configure(0.45f, 1.15f, 1f);
            small.GetComponent<Rigidbody2D>().linearVelocity = new Vector2(side * 6f, 9f);
        }
    }
}
