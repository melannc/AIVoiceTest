using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    private void Start()
    {
        // Safety: make sure the mouse is free in the menu, even if a game scene had locked it
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ChooseClassroom()
    {
        SceneManager.LoadScene("Dawn_Classroom");
    }

    public void ChooseForest()
    {
        SceneManager.LoadScene("Horror_Test");
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}