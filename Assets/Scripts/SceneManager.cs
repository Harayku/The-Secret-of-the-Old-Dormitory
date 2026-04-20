using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

public class SceneController : MonoBehaviour
{
    public static SceneController Instance;

    [Header("UI References")]
    public Image fadeOverlay;
    public Animator fadeAnimator; // Add this

    [Header("Transition Settings")]
    public float fadeDuration = 1f;
    public bool useAnimation = false; // Toggle between code and animation
    private bool isTransitioning = false;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Load a new Unity Scene (with fade transition)
    /// </summary>
    public void LoadScene(string sceneName)
    {
        if (isTransitioning) return;
        StartCoroutine(LoadSceneRoutine(sceneName));
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        isTransitioning = true;

        // Fade out
        if (useAnimation)
            yield return StartCoroutine(FadeAnimation("FadeOut"));
        else
            yield return StartCoroutine(Fade(1f));

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
        while (!asyncLoad.isDone)
            yield return null;

        // Attempt to rebind scene-local UI (FadeOverlay) if the reference was not assigned in Inspector
        RebindFadeIfMissing();

        // Rebind DialogueManager UI in the newly loaded scene
        DialogueManager dm = DialogueManager.Instance ?? FindObjectOfType<DialogueManager>();
        if (dm != null)
        {
            dm.RebindUIIfMissing();
        }

        // Rebind CharacterManager UI in the newly loaded scene
        CharacterManager cm = CharacterManager.Instance ?? FindObjectOfType<CharacterManager>();
        if (cm != null)
        {
            cm.RebindImagesIfMissing();
        }
        else
        {
            Debug.LogWarning("SceneController: CharacterManager not found after scene load.");
        }

        // Start the dialogue scene BEFORE fading in (so characters initialize while screen is black)
        DialogueManager dmPost = DialogueManager.Instance ?? FindObjectOfType<DialogueManager>();
        if (dmPost != null)
        {
            if (dmPost.HasScene(sceneName))
            {
                dmPost.StartScene(sceneName);

                // Wait one more frame for first line to process and characters to show
                yield return null;
            }
            else
            {
                Debug.LogWarning($"SceneController: DialogueManager does not contain sceneId '{sceneName}'.");
            }
        }
        else
        {
            Debug.LogWarning("SceneController: DialogueManager not found in the loaded scene.");
        }

        // NOW fade in (after characters are initialized)
        //if (useAnimation)
        //    yield return StartCoroutine(FadeAnimation("FadeIn"));
        //else
        //    yield return StartCoroutine(Fade(0f));

        isTransitioning = false;
    }

    // Try to find FadeOverlay and Animator in the current scene if inspector fields are null
    void RebindFadeIfMissing()
    {
        // If current fadeOverlay reference is missing or belongs to a different scene, try to find one in the active scene
        bool needsRebind = false;
        if (fadeOverlay == null) needsRebind = true;
        else
        {
            // If the referenced object lives in another scene (or was destroyed), rebind
            var go = fadeOverlay.gameObject;
            if (go == null || go.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                needsRebind = true;
        }

        if (needsRebind)
        {
            fadeOverlay = null; // clear any stale reference
            var go = GameObject.Find("FadeOverlay");
            if (go != null)
            {
                var img = go.GetComponent<Image>();
                if (img != null)
                {
                    fadeOverlay = img;
                    Debug.Log("SceneController: Rebound fadeOverlay from scene GameObject 'FadeOverlay'.");
                }
            }
        }

        // Rebind animator similarly
        if (fadeAnimator == null || (fadeOverlay != null && fadeAnimator != null && fadeAnimator.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()))
        {
            if (fadeOverlay != null)
            {
                var anim = fadeOverlay.GetComponent<Animator>();
                if (anim != null)
                {
                    fadeAnimator = anim;
                    Debug.Log("SceneController: Rebound fadeAnimator from FadeOverlay.");
                }
            }
        }
    }

    IEnumerator FadeAnimation(string triggerName)
    {
        if (fadeAnimator == null)
        {
            Debug.LogError("SceneController: fadeAnimator is not assigned! Assign the Animator component in the Inspector.");
            yield break;
        }

        // Clear both triggers to avoid accidental re-entry
        fadeAnimator.ResetTrigger("FadeOut");
        fadeAnimator.ResetTrigger("FadeIn");

        // Use triggers so animation only plays when requested
        fadeAnimator.SetTrigger(triggerName);

        // Wait until animator enters the requested state (small timeout)
        float entryTimeout = 0.5f;
        float entryStart = Time.time;
        while (!fadeAnimator.GetCurrentAnimatorStateInfo(0).IsName(triggerName))
        {
            if (Time.time - entryStart > entryTimeout) break;
            yield return null;
        }

        // Wait for the state to complete (normalizedTime >= 1). Add safety timeout.
        float stateStart = Time.time;
        while (true)
        {
            var info = fadeAnimator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName(triggerName) && info.normalizedTime >= 1f) break;
            if (Time.time - stateStart > fadeDuration + 0.5f) break;
            yield return null;
        }
    }

    IEnumerator Fade(float targetAlpha)
    {
        if (fadeOverlay == null)
        {
            Debug.LogError("SceneController: fadeOverlay is not assigned! Please assign the FadeOverlay Image in the Inspector.");
            yield break;
        }

        Color color = fadeOverlay.color;
        float startAlpha = color.a;
        float time = 0f;

        while (time < fadeDuration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / fadeDuration);
            color.a = Mathf.Lerp(startAlpha, targetAlpha, t);
            fadeOverlay.color = color;
            yield return null;
        }

        // Ensure final alpha is exact
        color.a = targetAlpha;
        fadeOverlay.color = color;
    }

    public void ChangeBackground(string bgName)
    {
        // Optional: If you still use static backgrounds
        Debug.Log($"[SceneController] ChangeBackground called for: {bgName}");
    }
}