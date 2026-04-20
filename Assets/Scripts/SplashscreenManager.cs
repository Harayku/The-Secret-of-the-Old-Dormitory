using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class SplashManager : MonoBehaviour
{
    [Header("Next Scene")]
    public string nextSceneName = "MainMenu"; // The next scene to load
    [Header("Delay Settings")]
    public float delayBeforeLoad = 3f;        // Duration of splash screen in seconds
    [Header("Fade Settings")]
    public CanvasGroup fadeOverlay;           // Optional fade overlay (Image/CanvasGroup)
    public float fadeDuration = 1f;

    void Start()
    {
        StartCoroutine(PlaySplashThenLoad());
    }

    IEnumerator PlaySplashThenLoad()
    {
        // Optional: fade in
        if (fadeOverlay != null)
        {
            yield return Fade(0f, 1f, fadeDuration); // fade from black to visible
        }

        // Wait for logo or splash duration
        yield return new WaitForSeconds(delayBeforeLoad);

        // Optional: fade out before switching scenes
        if (fadeOverlay != null)
        {
            yield return Fade(1f, 0f, fadeDuration);
        }

        // Check if scene exists before loading
        if (Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }
        else
        {
            Debug.LogError($"Cannot load scene '{nextSceneName}'. Add it to Build Settings!");
        }
    }

    IEnumerator Fade(float from, float to, float duration)
    {
        float t = 0;
        while (t < duration)
        {
            t += Time.deltaTime;
            if (fadeOverlay != null)
                fadeOverlay.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }

        if (fadeOverlay != null)
            fadeOverlay.alpha = to;
    }
}
