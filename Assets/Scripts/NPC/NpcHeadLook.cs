using UnityEngine;

// Turns the NPC's neck and head toward the player when they're near.
// Runs in LateUpdate so it applies AFTER the Animator, on top of the idle animation.
// Put this on the NPC's root object (the one with NpcTarget).
public class NpcHeadLook : MonoBehaviour
{
    [Header("Bones (auto-found by name if left empty)")]
    [SerializeField] private Transform neck;
    [SerializeField] private Transform head;
    [SerializeField] private string neckBoneName = "Neck_M";
    [SerializeField] private string headBoneName = "Head_M";

    [Header("Who to look at")]
    [Tooltip("Leave empty to use the Main Camera (the player's eyes).")]
    [SerializeField] private Transform lookTarget;
    [Tooltip("The object whose forward direction counts as 'straight ahead'. Leave empty to use this object.")]
    [SerializeField] private Transform facingRoot;

    [Header("Also look when the player is aiming at this NPC (optional)")]
    [SerializeField] private NpcDetector detector;
    [SerializeField] private NpcTarget npcTarget;

    [Header("Range")]
    [Tooltip("Start looking when the player is within this distance (meters).")]
    [SerializeField] private float lookRadius = 5f;
    [Tooltip("Max head turn left/right, in degrees.")]
    [SerializeField] private float maxYaw = 70f;
    [Tooltip("Max head tilt up/down, in degrees.")]
    [SerializeField] private float maxPitch = 40f;
    [Tooltip("Past this angle (player behind the NPC) the head fully relaxes back to neutral.")]
    [SerializeField] private float giveUpAngle = 110f;

    [Header("Feel")]
    [Tooltip("Higher = slower, softer turn.")]
    [SerializeField] private float smoothTime = 0.25f;
    [Tooltip("How much of the turn the neck does. The head does the rest.")]
    [Range(0f, 1f)]
    [SerializeField] private float neckShare = 0.4f;

    private float weight;          // 0 = ignore the player, 1 = fully looking
    private float weightVelocity;
    private float smoothYaw;
    private float yawVelocity;
    private float smoothPitch;
    private float pitchVelocity;

    private void Awake()
    {
        if (facingRoot == null) facingRoot = transform;
        if (npcTarget == null) npcTarget = GetComponent<NpcTarget>();

        if (neck == null) neck = FindDeep(transform, neckBoneName);
        if (head == null) head = FindDeep(transform, headBoneName);

        if (neck == null && head == null)
            Debug.LogWarning("NpcHeadLook: couldn't find the neck/head bones. Drag them into the slots by hand.", this);
    }

    private void Start()
    {
        if (lookTarget == null && Camera.main != null)
            lookTarget = Camera.main.transform;

        if (lookTarget == null)
            Debug.LogWarning("NpcHeadLook: no look target and no Main Camera found.", this);
    }

    private void LateUpdate()
    {
        if (lookTarget == null) return;

        Transform reference = head != null ? head : neck;
        if (reference == null) return;

        // Direction to the player, measured in the NPC's own frame (so it works whatever the bone axes are)
        Vector3 local = facingRoot.InverseTransformDirection(lookTarget.position - reference.position);

        float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;                          // + = player is to the right
        float flat = new Vector2(local.x, local.z).magnitude;
        float pitch = Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg;                           // + = player is above

        // Should she be looking at all?
        Vector3 offset = lookTarget.position - facingRoot.position;
        bool near = new Vector2(offset.x, offset.z).magnitude <= lookRadius;
        bool beingAimedAt = detector != null && npcTarget != null && detector.CurrentNpc == npcTarget;
        bool active = near || beingAimedAt;

        // Fade out as the player moves behind her: full strength up to maxYaw, zero at giveUpAngle
        float angleWeight = Mathf.InverseLerp(giveUpAngle, maxYaw, Mathf.Abs(yaw));
        float desiredWeight = (active ? 1f : 0f) * angleWeight;

        weight = Mathf.SmoothDamp(weight, desiredWeight, ref weightVelocity, smoothTime);
        smoothYaw = Mathf.SmoothDamp(smoothYaw, Mathf.Clamp(yaw, -maxYaw, maxYaw), ref yawVelocity, smoothTime);
        smoothPitch = Mathf.SmoothDamp(smoothPitch, Mathf.Clamp(pitch, -maxPitch, maxPitch), ref pitchVelocity, smoothTime);

        if (weight < 0.001f) return; // nothing to apply, let the animation play untouched

        float appliedYaw = smoothYaw * weight;
        float appliedPitch = smoothPitch * weight;

        // Neck first, then head. The head is a child of the neck, so it inherits the neck's turn automatically.
        Rotate(neck, appliedYaw * neckShare, appliedPitch * neckShare);
        Rotate(head, appliedYaw * (1f - neckShare), appliedPitch * (1f - neckShare));
    }

    private void Rotate(Transform bone, float yaw, float pitch)
    {
        if (bone == null) return;

        // Build the turn in the NPC's frame (negative pitch = tilt up), then convert it to a world-space turn.
        // Applying it in world space means the bone's own axis directions don't matter.
        Quaternion localDelta = Quaternion.Euler(-pitch, yaw, 0f);
        Quaternion worldDelta = facingRoot.rotation * localDelta * Quaternion.Inverse(facingRoot.rotation);
        bone.rotation = worldDelta * bone.rotation;
    }

    private static Transform FindDeep(Transform parent, string boneName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == boneName) return child;

            Transform found = FindDeep(child, boneName);
            if (found != null) return found;
        }
        return null;
    }

    // Select the NPC in the Scene view to see the look radius (yellow) and which way she counts as "forward" (blue)
    private void OnDrawGizmosSelected()
    {
        Transform root = facingRoot != null ? facingRoot : transform;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(root.position, lookRadius);

        Gizmos.color = Color.blue;
        Gizmos.DrawRay(root.position + Vector3.up, root.forward * 1.5f);
    }
}