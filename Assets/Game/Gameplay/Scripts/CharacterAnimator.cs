using System.Collections.Generic;
using UnityEngine;

/// Drives the Animator of an enemy, the way CharacterController2D drives the Samurai's.
/// Standing, running, jumping and falling follow from the movement by themselves (Speed, yVelocity, isGrounded).
/// Everything else (attacks, hurt, death) is an action: it starts with a trigger and holds until Stop or the next one.
[DefaultExecutionOrder(-10)]     // Ready before the enemy that uses it
public class CharacterAnimator : MonoBehaviour
{
    private static readonly int SpeedId = Animator.StringToHash("Speed"), FallId = Animator.StringToHash("yVelocity"), GroundedId = Animator.StringToHash("isGrounded"),
        ActingId = Animator.StringToHash("isActing"), ActionSpeedId = Animator.StringToHash("actionSpeed"), RunSpeedId = Animator.StringToHash("runSpeed");

    [SerializeField] private Animator animator;    // On the same object as the sprite
    private readonly Dictionary<string, float> lengths = new Dictionary<string, float>();    // Of every clip, by name
    private readonly HashSet<string> actions = new HashSet<string>();
    private string pending;         // Trigger that has not been used yet

    public string Action { get; private set; }      // Null while it just moves or stands
    public float Speed { get => speed; set { speed = value; if (animator != null) animator.speed = value; } }   // Of everything, e.g. while slowed
    private float speed = 1f;
    private const float TurnTime = 0.08f;       // Stopping for less than this is just turning round
    private float stillTime;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        animator.speed = speed;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            lengths[clip.name.Substring(clip.name.LastIndexOf('@') + 1)] = clip.length;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger)
                actions.Add(parameter.name);
    }

    public bool Has(string action) { return actions.Contains(action); }
    /// Seconds an action takes as drawn
    public float Length(string action) { return lengths.TryGetValue(action, out float length) ? length : 0f; }

    /// Every physics step. Run speed 1 = as drawn.
    public void Move(float speedX, float speedY, bool grounded, float runSpeed)
    {
        speedX = Mathf.Abs(speedX);
        stillTime = speedX < 0.5f ? stillTime + Time.fixedDeltaTime : 0f;
        // Half a unit per second changes nothing: whoever runs keeps running, whoever stands keeps standing
        animator.SetFloat(SpeedId, stillTime > 0f && stillTime < TurnTime ? 0.5f : speedX);
        animator.SetFloat(FallId, speedY);
        animator.SetBool(GroundedId, grounded);
        animator.SetFloat(RunSpeedId, runSpeed);
    }

    /// Starts an action from its first frame. With seconds it takes exactly that long, else as long as it was drawn.
    public void Do(string action, float seconds = 0f)
    {
        if (!Has(action))
        {
            Debug.LogWarning(name + " has no animation " + action, this);
            return;
        }
        if (pending != null)
            animator.ResetTrigger(pending);
        Action = pending = action;
        animator.SetFloat(ActionSpeedId, seconds > 0f ? Length(action) / seconds : 1f);
        animator.SetBool(ActingId, true);
        animator.SetTrigger(action);
        animator.Update(0f);        // Shows its first picture right now, together with the box and the effect
    }

    /// Back to standing, running or falling
    public void Stop()
    {
        if (Action == null)
            return;
        animator.ResetTrigger(pending);
        Action = pending = null;
        animator.SetBool(ActingId, false);
    }
}
