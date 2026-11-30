using UnityEngine;
using UnityEngine.InputSystem;

public class VoiceControl : MonoBehaviour
{
    public GameObject micOn;
    public GameObject micOff;

    private bool isTalking;

    void Start()
    {
        SetMicUI(false);
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        // isPressed = true for every frame V is held down
        bool vHeld = Keyboard.current.vKey.isPressed;

        // Only update the UI when the state actually changes
        if (vHeld != isTalking)
        {
            isTalking = vHeld;
            SetMicUI(isTalking);
        }
        Debug.Log("Key is held: " + vHeld);
    }

    private void SetMicUI(bool on)
    {
        micOn.SetActive(on);
        micOff.SetActive(!on);
    }
}