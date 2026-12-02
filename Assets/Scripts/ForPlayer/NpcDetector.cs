using UnityEngine;

public class NpcDetector : MonoBehaviour
{
    [Header("Ray Settings")]
    [Tooltip("Where the ray starts. Leave empty to use the Main Camera.")]
    [SerializeField] private Transform rayOrigin;
    [Tooltip("How far you can be from an NPC and still talk to them (in meters).")]
    [SerializeField] private float maxDistance = 4f;
    [SerializeField] private LayerMask hitLayers = ~0; // everything by default

    [Header("Debug")]
    [Tooltip("Green = hitting an NPC, Yellow = hitting something else, Red = hitting nothing.")]
    [SerializeField] private bool drawDebugRay = true;

    // Other scripts can read who the player is currently looking at (null = nobody)
    public NpcTarget CurrentNpc { get; private set; }

    private void Awake()
    {
        if (rayOrigin == null && Camera.main != null)
            rayOrigin = Camera.main.transform;

        if (rayOrigin == null)
            Debug.LogError("NpcDetector: no ray origin assigned and no Main Camera found.");
    }

    private void Update()
    {
        if (rayOrigin == null) return;

        Vector3 origin = rayOrigin.position;
        Vector3 direction = rayOrigin.forward;

        // Fire the ray. 'hit' gets filled with info about whatever it struck.
        bool hitSomething = Physics.Raycast(
            origin, direction, out RaycastHit hit,
            maxDistance, hitLayers, QueryTriggerInteraction.Ignore);

        NpcTarget found = null;
        if (hitSomething)
        {
            // GetComponentInParent so it still works if the collider is on a child object
            found = hit.collider.GetComponentInParent<NpcTarget>();
        }

        if (drawDebugRay)
        {
            Color color = found != null ? Color.green : (hitSomething ? Color.yellow : Color.red);
            float length = hitSomething ? hit.distance : maxDistance;
            Debug.DrawRay(origin, direction * length, color);
        }

        // Only log when the state changes, not every frame
        if (found != CurrentNpc)
        {
            CurrentNpc = found;

            if (CurrentNpc != null)
                Debug.Log("Looking at NPC: " + CurrentNpc.name);
            else
                Debug.Log("Stopped looking at NPC.");
        }
    }
}