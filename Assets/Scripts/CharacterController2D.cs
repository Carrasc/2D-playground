using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;

public class CharacterController2D : MonoBehaviour
{

    private Rigidbody2D rb;
    private Animator anim;
    private TrailRenderer trail;

    // Input actions, defined in Assets/Input/PlayerControls.inputactions
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction dashAction;

    private Vector3 m_Velocity = Vector3.zero;
    [SerializeField] private float movementSmoothing = 0.07f;	// How much to smooth out the movement
    private float inputX;
    private float inputY;
    private float turnTimer;
    private float turnTimerSet = 0.1f;  // The amount of time the character will freeze after pressing away from a wall

    [SerializeField] private float moveSpeed = 600f;
    [SerializeField] private float jumpSpeed = 1000f;
    [SerializeField] private float wallSlidingSpeed = 0.5f;
    [SerializeField] private float airDragMultiplier = 0.95f;
    [SerializeField] private float variableJumpHeightMultiplier = 0.5f;
    [SerializeField] private float wallJumpForce;
    [SerializeField] private float dashSpeed = 80f;
    private float fallMultiplier = 2.5f;
    private float lowJumpMultiplier = 6f;

    // This variable is public static so the player combat script can acces the variable
    public static int facingDirection = 1;

    // Raised every time the player dashes (audio and effects listen to this)
    public static event System.Action Dashed;

    [Header("Jumping")]
    public int amountOfJumps = 2;                               // 1 from the ground, the others in mid-air
    [SerializeField, Range(0.5f, 1f)] private float airJumpPower = 0.92f;   // Take-off speed compared to the ground jump
    [SerializeField] private float coyoteTime = 0.1f;          // Still a ground jump this long after walking off a ledge
    [SerializeField] private float jumpBuffer = 0.1f;           // A press this long before landing still counts
    private int airJumpsLeft;
    private float jumpTimer;            // > 0 while a jump press waits to be used
    private float coyoteTimer;

    private bool isLookingLight = true;
    private bool lowJump;
    private bool isGrounded;            // Whether or not the player is grounded.
    private bool isTouchingWall;        // Whether or not the player is touching a wall
    private bool isWallSliding;
    private bool canMove;   // variable to freeze the movement for a short time after pressing away from a wall slide( to give the user time to jump normally)
    private bool canFlip;
    private float hurtTimer;            // While > 0 the player was knocked back and has no horizontal control
    private float lastDashDuration = 5f;
    private bool wasPressingDown;
    private OneWayDropper dropper;
    private int caughtSteps;

    private Vector2 wallJumpDirection = new Vector2(1f, 1.5f);
         
    [SerializeField] private Transform groundCheck;	// A position marking where to check if the player is grounded.
    [SerializeField] private Transform wallCheck;   // A position marking where to check if the player is touching a wall

    const float k_GroundedRadius = .1f; // Radius of the overlap circle to determine if grounded
    public float wallCheckDistance;     // Distance of the raycast to check for a wall
    public float dashDistance = 7f;

    [SerializeField] private LayerMask whatIsGround;         // Solid ground: floors, walls and dash obstacles
    [SerializeField] private LayerMask whatIsOneWay = 1 << 11; // Drop-through platforms: only count as ground

    [Header("Dash cooldown")]
    public float dashCooldown = 5f;     // Seconds between dashes (upgrades shorten it)
    [SerializeField] private float dashBuffer = 0.12f;      // A press this long before the dash is ready still counts
    [SerializeField] private float dashHangTime = 0.1f;     // Weightless moment after a dash that ends in the air
    [SerializeField] private float dashCornerHelp = 0.45f;  // In the air, slips past a ledge or corner that is hit by this little

    // Set by upgrades
    [HideInInspector] public float speedMultiplier = 1f;
    [HideInInspector] public float jumpHeightMultiplier = 1f;
    public int MaxDashCharges { get; private set; } = 1;
    public int DashCharges { get; private set; } = 1;

    // The dash as it was really done (from, to, direction, stopped by a wall). Raised after the player has moved.
    public event System.Action<Vector2, Vector2, int, bool> DashDone;
    public event System.Action AirJumped;
    public bool LastDashInAir { get; private set; }

    private bool dashBuffered;
    private float hangTimer;
    private float bodyHalfWidth, bodyBottom, bodyTop;       // Outline of both colliders, from the pivot
    private Coroutine trailRoutine;

    // State other scripts read (HUD, health, enemies)
    public bool IsGrounded { get { return isGrounded; } }
    public bool IsOnSolidGround { get; private set; }
    public float DashCooldownRemaining { get; private set; }
    public bool DashReady { get { return DashCharges > 0; } }
    // 1 right after a dash, 0 when the dash is ready again
    public float DashCooldownFraction { get { return Mathf.Clamp01(DashCooldownRemaining / lastDashDuration); } }

    void Awake()
    {
        // Static, so it must be reset every time the scene (re)starts
        facingDirection = transform.right.x >= 0f ? 1 : -1;
        isLookingLight = facingDirection == 1;
    }


    // Domain reload is off in play mode, so nothing static may survive from the last session
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Dashed = null; facingDirection = 1; }

    // Start is called before the first frame update
    void Start()
    {
        moveAction = InputSystem.actions.FindAction("Player/Move", true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
        dashAction = InputSystem.actions.FindAction("Player/Dash", true);

        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        wallJumpDirection.Normalize();
        trail = GetComponent<TrailRenderer>();
        airJumpsLeft = amountOfJumps - 1;
        MeasureBody();
        if (!TryGetComponent(out dropper))
            dropper = gameObject.AddComponent<OneWayDropper>();
    }

    void Update()
    {
        Recharge(Time.deltaTime);
        jumpTimer -= Time.deltaTime;
        hurtTimer -= Time.deltaTime;
        CheckInput();
        UpdateAnimations();
        CheckIfWallSliding();
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        CheckSurroundings();
        MovePlayer();
    }

    private void CheckInput()
    {
        float previousInputX = inputX;
        Vector2 move = moveAction.ReadValue<Vector2>();
        inputX = move.x;
        inputY = move.y;

        // True only on the frame a left or right direction starts being pressed
        bool pressedHorizontal = Mathf.Abs(inputX) > 0.5f && previousInputX * Mathf.Sign(inputX) <= 0.5f;

        // Down, or Down + Jump, falls through a one-way platform
        bool pressingDown = inputY < -0.6f && Mathf.Abs(inputX) < 0.5f;
        bool dropped = false;
        if (isGrounded && !IsOnSolidGround && (pressingDown && !wasPressingDown || inputY < -0.5f && jumpAction.WasPressedThisFrame()))
        {
            dropped = dropper.TryDrop() || dropper.IsDropping;
        }
        wasPressingDown = pressingDown;

        if (jumpAction.WasPressedThisFrame() && !dropped)
        {
            jumpTimer = jumpBuffer;
        }

        // If the user is not holding the jump button, perform a low jump (in the MovePlayer function thats in fixed Update)
        if (!jumpAction.IsPressed())
        {
            lowJump = true;
        }

        // This checks if the character is against a wall and pressing either away from that wall or not
        if (pressedHorizontal && isTouchingWall)
        {
            // Now, if it want to move away from the wall, we will freeze him for a very short time, so he has time to press jump again
            if (!isGrounded && inputX * facingDirection < 0)
            {
                canMove = false;
                canFlip = false;
                turnTimer = turnTimerSet;
            }
        }

        if (dashAction.WasPressedThisFrame())
        {
            if (DashReady || DashCooldownRemaining <= dashBuffer)
                dashBuffered = true;
            else
                GameState.RaiseDashDenied();
        }
        if (dashBuffered && DashReady)
            Dash();
        GameState.DashReady01 = 1f - DashCooldownFraction;
        GameState.DashCharges = DashCharges;
        GameState.MaxDashCharges = MaxDashCharges;

        // If he currently cant move, meaning he just pressed away from the wall, decrease the timer 
        if (!canMove)
        {
            turnTimer -= Time.deltaTime;

            // When the timer reaches 0, give the character control again
            if(turnTimer <= 0)
            {
                canMove = true;
                canFlip = true;
            }
        }

    }

    // ---- Dash ----

    // Teleport up to dashDistance or to the first solid wall, cutting every enemy on the way. Works on the ground and in the air.
    private void Dash()
    {
        dashBuffered = false;
        bool wasGrounded = isGrounded;
        Vector2 from = transform.position;

        // The pressed direction wins over the facing. Against a wall there is only one way to go: away from it.
        int direction = Mathf.Abs(inputX) > 0.5f ? (int)Mathf.Sign(inputX) : facingDirection;
        Vector2 to = FindDashEnd(from, direction, out bool blocked);
        if (isWallSliding || Mathf.Abs(to.x - from.x) < 0.5f)
        {
            Vector2 other = FindDashEnd(from, -direction, out bool otherBlocked);
            if (Mathf.Abs(other.x - from.x) > Mathf.Abs(to.x - from.x))
            {
                to = other;
                blocked = otherBlocked;
                direction = -direction;
                // Still holding towards the wall: do not turn back at once
                canMove = canFlip = false;
                turnTimer = turnTimerSet;
            }
        }
        FaceTowards(direction);

        if (DashCharges == MaxDashCharges)
            DashCooldownRemaining = lastDashDuration = Mathf.Max(0.1f, dashCooldown);
        DashCharges--;
        LastDashInAir = !wasGrounded;

        // Raised first, so the health script makes the player invulnerable before anything else happens
        Dashed?.Invoke();
        GetComponent<PlayerCombat>().DashAttack(from, to, direction, blocked);
        CameraShake.Shake(5f, .2f);
        if (trailRoutine != null)
            StopCoroutine(trailRoutine);
        trailRoutine = StartCoroutine(RenderTrail());
        transform.position = to;

        // Over a floor nothing else changes. In the air the fall starts again from zero after a short hang.
        if (!wasGrounded || !FloorBelow(to))
        {
            rb.linearVelocity = new Vector2(Mathf.Abs(rb.linearVelocity.x) * direction, 0f);
            m_Velocity = Vector3.zero;
            hurtTimer = 0f;
            hangTimer = dashHangTime;
            coyoteTimer = wasGrounded ? dashHangTime + coyoteTime : 0f;     // Dashed off a ledge: the ground jump is still there
        }
        isWallSliding = false;
        isTouchingWall = false;
        DashDone?.Invoke(from, to, direction, blocked);
    }

    // Where a dash in this direction ends. The whole body fits there, clear of walls, ceilings and platforms.
    private Vector2 FindDashEnd(Vector2 from, int direction, out bool blocked)
    {
        Vector2 start = OutOfWalls(from);
        from = start;
        float distance = FreeDistance(start, direction);

        // In the air a corner that only just touches the head or the feet does not stop the dash
        if (!isGrounded)
        {
            for (float nudge = 0.15f; nudge <= dashCornerHelp + 0.01f && distance < dashDistance - 1f; nudge += 0.15f)
                for (int side = 1; side >= -1; side -= 2)
                {
                    Vector2 shifted = from + Vector2.up * (nudge * side);
                    float shiftedDistance = BodyFits(shifted, whatIsGround) ? FreeDistance(shifted, direction) : 0f;
                    if (shiftedDistance <= distance + 1f)
                        continue;
                    start = shifted;
                    distance = shiftedDistance;
                }
        }
        blocked = distance < dashDistance - 0.01f;

        // Never stop halfway inside a one-way platform: step onto it (or below it), or else stop a little earlier
        Vector2 step = Vector2.right * direction;
        Vector2 end = start + step * distance;
        if (BodyFits(end, whatIsGround | whatIsOneWay) || LeavePlatform(ref end, 0.6f))
            return end;
        if (!BodyFits(end, whatIsGround))
            return end;     // Squeezed in between walls: nowhere to go
        for (float shorter = distance - 0.25f; shorter > distance * 0.6f; shorter -= 0.25f)
        {
            end = start + step * shorter;
            if (BodyFits(end, whatIsGround | whatIsOneWay) || LeavePlatform(ref end, 0.6f))
                return end;
        }
        end = start + step * distance;
        LeavePlatform(ref end, 2.8f);
        return end;
    }

    // Pressing into a wall or landing hard sinks the body a few hundredths into it, which would block every direction
    private Vector2 OutOfWalls(Vector2 position)
    {
        for (float offset = 0f; offset <= 0.2f; offset += 0.02f)
            for (int x = -1; x <= 1; x++)
                for (int y = 0; y <= 2; y++)    // Level, then up, then down
                {
                    Vector2 moved = position + new Vector2(x, y == 2 ? -1 : y) * offset;
                    if (BodyFits(moved, whatIsGround, 0.01f))
                        return moved;
                }
        return position;
    }

    private float FreeDistance(Vector2 position, int direction)
    {
        const float skin = 0.03f;   // Keeps the cast from catching the floor or a wall the body already touches
        Vector2 size = new Vector2(bodyHalfWidth * 2f - skin * 2f, bodyTop - bodyBottom - skin * 2f);
        RaycastHit2D hit = Physics2D.BoxCast(position + Vector2.up * ((bodyTop + bodyBottom) / 2f), size, 0f, Vector2.right * direction, dashDistance + skin, whatIsGround);
        return hit ? Mathf.Clamp(hit.distance - skin - 0.01f, 0f, dashDistance) : dashDistance;
    }

    private bool BodyFits(Vector2 position, LayerMask layers, float margin = 0.02f)
    {
        Vector2 size = new Vector2(bodyHalfWidth * 2f - margin * 2f, bodyTop - bodyBottom - margin * 2f);
        return !Physics2D.OverlapBox(position + Vector2.up * ((bodyTop + bodyBottom) / 2f), size, 0f, layers);
    }

    // Moves the position up (down while dropping) by the smallest step that frees it from a one-way platform
    private bool LeavePlatform(ref Vector2 position, float limit)
    {
        int first = dropper.IsDropping ? -1 : 1;
        for (float offset = 0.05f; offset <= limit; offset += 0.05f)
            for (int side = first; side == first || side == -first; side -= 2 * first)
            {
                Vector2 moved = position + Vector2.up * (offset * side);
                if (!BodyFits(moved, whatIsGround | whatIsOneWay))
                    continue;
                position = moved;
                return true;
            }
        return false;
    }

    private bool FloorBelow(Vector2 position)
    {
        Vector2 feet = position + Vector2.up * (bodyBottom + 0.05f);
        return Physics2D.Raycast(feet, Vector2.down, 0.2f, whatIsGround | whatIsOneWay);
    }

    private void MeasureBody()
    {
        List<Collider2D> colliders = new List<Collider2D>();
        rb.GetAttachedColliders(colliders);
        Bounds bounds = colliders[0].bounds;
        foreach (Collider2D part in colliders)
            bounds.Encapsulate(part.bounds);
        Vector2 pivot = transform.position;
        // The same on both sides, because the body is mirrored when it turns
        bodyHalfWidth = Mathf.Max(bounds.max.x - pivot.x, pivot.x - bounds.min.x);
        bodyBottom = bounds.min.y - pivot.y;
        bodyTop = bounds.max.y - pivot.y;
    }

    // Refills one charge after the other
    private void Recharge(float seconds)
    {
        if (DashCharges >= MaxDashCharges)
            return;
        DashCooldownRemaining -= seconds;
        while (DashCooldownRemaining <= 0f && DashCharges < MaxDashCharges)
        {
            DashCharges++;
            lastDashDuration = Mathf.Max(0.1f, dashCooldown);
            DashCooldownRemaining = DashCharges < MaxDashCharges ? DashCooldownRemaining + lastDashDuration : 0f;
        }
    }

    // Gives back part of the cooldown (0..1). Dash kills use this so dashes can be chained.
    public void RefundDash(float fraction) { Recharge(lastDashDuration * fraction); }

    public void AddDashCharge()
    {
        MaxDashCharges++;
        DashCharges++;
    }

    // ---- Pushed by others ----

    // Throws the player back and takes horizontal control away for a moment
    public void Knockback(Vector2 velocity, float time)
    {
        rb.linearVelocity = velocity;
        m_Velocity = Vector3.zero;
        hurtTimer = time;
        jumpTimer = coyoteTimer = hangTimer = 0f;
    }

    // Upward bounce after a successful downward air strike
    public void Bounce(float speed)
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, speed);
        coyoteTimer = hangTimer = 0f;
        airJumpsLeft = amountOfJumps - 1;
    }

    IEnumerator RenderTrail()
    {
        trail.emitting = true;

        //yield on a new YieldInstruction that waits for 5 seconds.
        yield return new WaitForSeconds(trail.time);
        trail.emitting = false;
    }

    private void CheckIfWallSliding()
    {
        if (isTouchingWall && rb.linearVelocity.y < 0.1 && !isGrounded && inputX * facingDirection > 0.5f)
        {
            isWallSliding = true;
            canFlip = true;     // An attack interrupted by a wall slide never re-enables this by itself
        }
        else
        {
            isWallSliding = false;
        }
    }

    private void CheckSurroundings()
    {
        isTouchingWall = Physics2D.Raycast(wallCheck.position, transform.right, wallCheckDistance, whatIsGround);
        // The player is grounded if a circlecast to the groundcheck position hits anything designated as ground
        IsOnSolidGround = Physics2D.OverlapCircle(groundCheck.position, k_GroundedRadius, whatIsGround);
        isGrounded = IsOnSolidGround || IsOnOneWay();

        // Mid-air jumps come back on the ground and on walls
        if (isGrounded && rb.linearVelocity.y < 1f)
        {
            coyoteTimer = coyoteTime;
            airJumpsLeft = amountOfJumps - 1;
        }
        else
        {
            coyoteTimer = dropper.IsDropping ? 0f : coyoteTimer - Time.fixedDeltaTime;
            if (isTouchingWall)
                airJumpsLeft = amountOfJumps - 1;
        }
        FreeFromPlatform();
    }

    // A jump that ends halfway through a platform can leave the upper body resting on it with the feet below.
    // Nothing could be done from there, so fall on through.
    private void FreeFromPlatform()
    {
        bool resting = !isGrounded && hangTimer <= 0f && !isTouchingWall && Mathf.Abs(rb.linearVelocity.y) < 0.05f;
        caughtSteps = resting ? caughtSteps + 1 : 0;
        if (caughtSteps >= 2)
            dropper.TryDrop();
    }

    // A one-way platform only counts when the feet are above its surface and the player is not moving up through it
    private bool IsOnOneWay()
    {
        if (rb.linearVelocity.y > 0.1f || dropper.IsDropping)
            return false;

        for (int i = -1; i <= 1; i++)
        {
            Vector2 origin = (Vector2)groundCheck.position + new Vector2(i * k_GroundedRadius, 0.05f);
            RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, k_GroundedRadius + 0.05f, whatIsOneWay);
            if (hit && hit.distance > 0f)
                return true;
        }
        return false;
    }

    private void UpdateAnimations()
    {
        anim.SetFloat("Speed", Mathf.Abs(inputX));
        //anim.SetBool("jump", jump);
        anim.SetBool("isGrounded", isGrounded);
        anim.SetFloat("yVelocity", rb.linearVelocity.y);
        anim.SetBool("isWallSliding", isWallSliding);
    }

    void MovePlayer()
    {
        if (rb.linearVelocity.y < 0)
        {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * Time.fixedDeltaTime;
        }
        else if (rb.linearVelocity.y > 0 && lowJump) {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (lowJumpMultiplier - 1f) * Time.fixedDeltaTime;
            lowJump = false;
        }

        if (hurtTimer > 0f)
        {
            // Knocked back: no horizontal control, let the hit carry the player
        }
        // If the player is jumping, the movement in the air is reduced (so we dont have the same control as while walking) 
        else if (!isGrounded && !isWallSliding && inputX == 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x * airDragMultiplier, rb.linearVelocity.y);
        }
        // The player is grounded, just move normally
        else if (canMove)
        {
            // Move the character by finding the target velocity
            Vector3 targetVelocity = new Vector2(inputX * Time.fixedDeltaTime * moveSpeed * speedMultiplier, rb.linearVelocity.y);
            // And then smoothing it out and applying it to the character
            rb.linearVelocity = Vector3.SmoothDamp(rb.linearVelocity, targetVelocity, ref m_Velocity, movementSmoothing);
        }


        // if the player is wall sliding (touching wall and going in a negative Y speed)
        if (isWallSliding)
        {
            if(rb.linearVelocity.y < -wallSlidingSpeed)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -wallSlidingSpeed);
            }
        }

        
        // Right after a dash in the air the player hangs still (this cancels the gravity of the coming step)
        if (hangTimer > 0f)
        {
            hangTimer -= Time.fixedDeltaTime;
            float weightless = hangTimer > 0f ? -Physics2D.gravity.y * rb.gravityScale * Time.fixedDeltaTime : 0f;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, weightless);
        }

        if (jumpTimer > 0f)
            TryJump();

        // Check the inputX to know if we should rotate the player
        if (inputX > 0 && !isLookingLight)
        {
            Flip();
        }
        else if (inputX < 0 && isLookingLight)
        {
            Flip();
        }
    }

    // Uses the waiting jump press for the best jump there is right now: ground, wall, just off a ledge, mid-air
    private void TryJump()
    {
        float power = Mathf.Sqrt(jumpHeightMultiplier);
        if (isGrounded) // Normal ground Jump
        {
            if (hangTimer > 0f)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            // Add a vertical force to the player.
            rb.AddForce(new Vector2(0f, jumpSpeed * power));
        }
        else if (isWallSliding || isTouchingWall) // Wall Jump
        {
            // Reset the Y velocity if he wants to wall jump, to keep the jump consistant, even is he was falling down fast (dont jump with momentum)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0);
            // Add the jumping force as a normalized vector 
            Vector2 forceToAdd = new Vector2(wallJumpForce * wallJumpDirection.x * -facingDirection, wallJumpForce * wallJumpDirection.y * power);
            rb.AddForce(forceToAdd, ForceMode2D.Impulse);
            airJumpsLeft = amountOfJumps - 1;

            // Reset the timer and give him full control again
            turnTimer = 0;
            canMove = true;
            canFlip = true;
        }
        else if (coyoteTimer > 0f) // Just walked (or dashed) off a ledge
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            rb.AddForce(new Vector2(0f, jumpSpeed * power));
        }
        else if (airJumpsLeft > 0 && !AboutToLand()) // Mid-air jump
        {
            airJumpsLeft--;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            rb.AddForce(new Vector2(0f, jumpSpeed * power * airJumpPower));
            AirJumped?.Invoke();
        }
        else
        {
            return; // Keep the press for a moment, the ground may be close
        }
        jumpTimer = coyoteTimer = hangTimer = 0f;
    }

    // Falling and a few hundredths of a second above the floor: better to wait for the ground jump than to waste the mid-air one
    private bool AboutToLand()
    {
        float fall = -rb.linearVelocity.y;
        return fall > 0f && Physics2D.Raycast(groundCheck.position, Vector2.down, k_GroundedRadius + fall * jumpTimer * 0.9f, whatIsGround | whatIsOneWay);
    }

    void DisableFlip()
    {
        canFlip = false;
    }

    void EnableFlip()
    {
        canFlip = true;
    }

    void Flip()
    {
        // Dont rotate the character is its wall sliding
        if (!isWallSliding && canFlip)
            FaceTowards(-facingDirection);
    }

    private void FaceTowards(int direction)
    {
        if (direction == facingDirection)
            return;
        isLookingLight = direction > 0;
        facingDirection = direction;
        transform.Rotate(0f, 180, 0f);
    }

    private void OnDrawGizmos()
    {
        if (groundCheck == null)
            return;

        Gizmos.DrawWireSphere(groundCheck.position, k_GroundedRadius);
        Gizmos.DrawLine(wallCheck.position, new Vector3(wallCheck.position.x + wallCheckDistance, wallCheck.position.y, wallCheck.position.z));
        Gizmos.DrawLine(wallCheck.position, new Vector3(wallCheck.position.x + dashDistance, wallCheck.position.y, wallCheck.position.z));
    }

}
