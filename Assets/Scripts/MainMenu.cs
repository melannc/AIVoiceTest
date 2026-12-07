using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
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

    public void Update()
    {
        if (Input.GetKeyDown(KeyCode.P))
        {
            Debug.Log("P pressed, loading menu scene.");
            SceneManager.LoadScene("Menu");
        }
    }
}
