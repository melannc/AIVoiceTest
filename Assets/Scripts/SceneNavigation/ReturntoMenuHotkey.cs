using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Survives scene loads, and sends the player back to the menu when P is pressed.
// Safe to put in every scene: if one already exists, the extra copy destroys itself.
public class ReturnToMenuHotkey : MonoBehaviour
{
    private static ReturnToMenuHotkey instance;

    [SerializeField] private string menuScene = "Menu";

    private void Awake()
    {
        if (instance != null)
        {
            Destroy(gameObject); // we already have one, this is a duplicate
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        // Ignore P while we're already in the menu
        if (Keyboard.current.pKey.wasPressedThisFrame &&
            SceneManager.GetActiveScene().name != menuScene)
        {
            Debug.Log("P pressed, loading menu scene.");
            SceneManager.LoadScene(menuScene);
        }
    }
}