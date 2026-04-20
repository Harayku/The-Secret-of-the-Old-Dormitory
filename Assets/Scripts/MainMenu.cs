using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [Header("Scene Settings")]
    [Tooltip("Name of the first gameplay scene to load")]
    [SerializeField] GameObject fadeOut;
    public string firstSceneName = "";

    [Header("Swap bg")]
    public Image backgroundImage;
    public Sprite oldBackground;
    public Sprite newBackground;     
    Boolean isOldBackground = true;

    void Start()
    {
        fadeOut.SetActive(false);
    }

    public void swapBackground()
    {
        if(isOldBackground)
        {
            backgroundImage.sprite = newBackground;
            isOldBackground = false;
        }
        else
        {
            backgroundImage.sprite = oldBackground;
            isOldBackground = true;
        }
    }

    public void StartGame()
    {
        fadeOut.SetActive(true);
        StartCoroutine(LoadSceneAfterDelay(firstSceneName));
    }
    
    IEnumerator LoadSceneAfterDelay(string sceneName)
    {
        yield return new WaitForSeconds(3);
        SceneManager.LoadScene(sceneName);
    }
    public void QuitGame()
    {
        Debug.Log("MainMenu: Quitting application");

#if UNITY_EDITOR
        // Stop playing in the Unity Editor
        UnityEditor.EditorApplication.isPlaying = false;
#else
        // Quit the application in a build
        Application.Quit();
#endif
    }
}