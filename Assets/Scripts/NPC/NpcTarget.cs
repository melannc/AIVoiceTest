using UnityEngine;

// Marks this object as an NPC the player can talk to, and holds who they are.
public class NpcTarget : MonoBehaviour
{
    public NpcProfile profile;

    public string DisplayName => profile != null ? profile.displayName : name;
}