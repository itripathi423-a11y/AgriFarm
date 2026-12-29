using UnityEngine;

// Drives the farmer's Animator from how fast the farmer actually moves.
// It only reads the transform, so the movement code in AgriFarmGame stays untouched.
[RequireComponent(typeof(Animator))]
public class FarmerAnimator : MonoBehaviour
{
    static readonly int SpeedId = Animator.StringToHash("Speed");

    [Tooltip("Object whose movement is measured (the Farmer root). Empty = parent.")]
    public Transform body;
    [Tooltip("A jump in position bigger than this in one frame is a teleport (bus ride, new game), not walking.")]
    public float teleportDistance = 5f;
    [Tooltip("How quickly the animation follows speed changes.")]
    public float smoothing = 10f;

    Animator animator;
    Vector3 last;
    float speed;

    void Awake()
    {
        animator = GetComponent<Animator>();
        if (body == null) body = transform.parent != null ? transform.parent : transform;
        last = body.position;
    }

    void LateUpdate()
    {
        Vector3 now = body.position;
        Vector3 step = now - last;
        step.y = 0f;
        last = now;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float target = step.magnitude > teleportDistance ? 0f : step.magnitude / dt;
        speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-smoothing * dt));
        if (speed < 0.05f) speed = 0f;
        animator.SetFloat(SpeedId, speed);
    }
}
