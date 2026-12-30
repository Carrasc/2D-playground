using System.Collections;
using UnityEngine;

// Simple AI of the original bandits: run to the player and swing.
// The enemies of the wave mode use the EnemyAI classes instead.
public class EnemyFollower : MonoBehaviour
{
    public LayerMask whatIsPlayer;
    private Rigidbody2D rb;
    public Animator anim;

    private bool inPlayerRange;
    private bool isAttacking = false;
    private bool canMove = true;

    private bool isLookingRight = false;

    public Transform playerCheck;
    public float playerCheckRadius;

    [Header("Attack")]
    public float attackDistance = 1.8f;     // Starts swinging when the player is this close
    public float attackReach = 2.2f;        // The swing hits this far in front
    public float hitDelay = 0.4f;           // Moment of the attack animation when the blade passes
    public int attackDamage = 1;            // Hearts

    [SerializeField] private float hopHeight = 2.4f;
    private float heldTime;

    private float distanceToPlayer;

    Transform target;
    PlayerHealth playerHealth;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            enabled = false;
            return;
        }

        target = player.transform;
        // Old scenes have a player without health
        if (!player.TryGetComponent(out playerHealth))
            playerHealth = player.AddComponent<PlayerHealth>();
    }


    // Update is called once per frame
    void Update()
    {
        inPlayerRange = !playerHealth.IsDead && Physics2D.OverlapCircle(playerCheck.position, playerCheckRadius, whatIsPlayer);

        if (inPlayerRange)
        {
            FollowPlayer();
        }
        else
        {
            anim.SetBool("isRunning", false);
        }
    }

    void FollowPlayer()
    {
        // Finish the swing in the direction it was started
        if (isAttacking)
            return;

        distanceToPlayer = target.position.x - transform.position.x;
        float direction = distanceToPlayer > 0 ? 1 : -1;

        if (direction > 0 != isLookingRight)
        {
            isLookingRight = !isLookingRight;
            transform.Rotate(0f, 180, 0f);
        }

        if (Mathf.Abs(distanceToPlayer) < attackDistance)
        {
            anim.SetBool("isRunning", false);
            AttackPlayer();
        }
        else if (canMove)
        {
            // Something low is in the way: hop over it
            bool held = Mathf.Abs(rb.linearVelocity.x) < 0.5f && Mathf.Abs(rb.linearVelocity.y) < 0.1f;
            heldTime = held ? heldTime + Time.deltaTime : 0f;
            if (heldTime > 0.12f)
            {
                heldTime = 0f;
                rb.linearVelocity = new Vector2(0f, Mathf.Sqrt(2f * hopHeight * 9.81f * rb.gravityScale));
            }
            rb.linearVelocity = new Vector2(direction * 8, rb.linearVelocity.y);
            anim.SetBool("isRunning", true);
        }
    }

    // Called by the hurt animation
    void CantMove()
    {
        canMove = false;
        StopAllCoroutines();    // Being hit interrupts the swing
    }

    void AttackPlayer()
    {
        isAttacking = true;
        canMove = false;
        anim.SetBool("isAttacking", isAttacking);
        StartCoroutine(Hit());
    }

    // Deals the damage when the blade passes, if the player is still in front
    IEnumerator Hit()
    {
        yield return new WaitForSeconds(hitDelay);

        Vector2 toPlayer = target.position - transform.position;
        float side = isLookingRight ? 1f : -1f;
        if (enabled && toPlayer.x * side > -0.5f && toPlayer.x * side < attackReach && Mathf.Abs(toPlayer.y) < 2f)
            playerHealth.TakeHit(attackDamage, transform.position);
    }

    // Function called by the animator of the enemy in the last frame of attack and the last frame of the hurt animation (to not attack if im already out of range)
    void StopAttacking()
    {
        isAttacking = false;
        canMove = true;
        anim.SetBool("isAttacking", isAttacking);
    }

    void OnDrawGizmos()
    {
        if (playerCheck == null)
            return;

        Gizmos.DrawWireSphere(playerCheck.position, playerCheckRadius);
    }
}
