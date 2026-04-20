using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

[System.Serializable]
public class CutsceneData
{
    public string id;
    public VideoClip videoClip;
    public string videoPath; // Path in Resources or StreamingAssets
}

public class CutsceneManager : MonoBehaviour
{
    public static CutsceneManager Instance;

    [Header("Video Player Setup")]
    public VideoPlayer videoPlayer;
    public RawImage videoDisplay;
    public CanvasGroup cutsceneGroup;

    [Header("Cutscene Database")]
    public List<CutsceneData> cutscenes = new List<CutsceneData>();

    [Header("Settings")]
    public bool skipOnClick = true;
    public Key skipKey = Key.Space; // Changed from KeyCode to Key
    public float fadeInDuration = 0.5f;
    public float fadeOutDuration = 0.5f;

    private bool isPlaying = false;
    private System.Action onCutsceneComplete;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode)
    {
        Debug.Log($"CutsceneManager: Scene '{scene.name}' loaded - rebinding UI references");
        RebindUIReferencesIfMissing();
    }

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            Debug.Log($"CutsceneManager: Initialized with {cutscenes.Count} cutscenes: {string.Join(", ", cutscenes.ConvertAll(c => c.id))}");
        }
        else
        {
            // Before destroying, check if this instance has cutscenes not in the persistent instance
            MergeCutscenesFromNewInstance(this);

            Destroy(gameObject);
            return;
        }

        InitializeVideoPlayer();
    }

    private static void MergeCutscenesFromNewInstance(CutsceneManager newInstance)
    {
        if (Instance == null || newInstance == null || newInstance.cutscenes == null)
            return;

        int addedCount = 0;
        foreach (var cutscene in newInstance.cutscenes)
        {
            if (cutscene == null || string.IsNullOrEmpty(cutscene.id))
                continue;

            // Check if this cutscene already exists
            if (!Instance.cutscenes.Exists(c => c.id == cutscene.id))
            {
                Instance.cutscenes.Add(cutscene);
                addedCount++;
                Debug.Log($"CutsceneManager: Merged cutscene '{cutscene.id}' from new scene instance");
            }
        }

        if (addedCount > 0)
        {
            Debug.Log($"CutsceneManager: Merged {addedCount} new cutscenes. Total: {Instance.cutscenes.Count}");
        }
    }

    /// <summary>
    /// Rebind UI references when a new scene loads
    /// </summary>
    public void RebindUIReferencesIfMissing()
    {
        // Find Canvas to search under
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("CutsceneManager: No Canvas found in scene for UI rebinding");
            return;
        }

        // Try to find videoDisplay (RawImage for cutscene)
        if (videoDisplay == null)
        {
            // Look for common names
            GameObject go = GameObject.Find("CutsceneDisplay") ??
                           GameObject.Find("VideoDisplay") ??
                           GameObject.Find("CutsceneImage");

            if (go != null)
            {
                videoDisplay = go.GetComponent<RawImage>();
            }

            // If still null, search all RawImages
            if (videoDisplay == null)
            {
                foreach (var rawImg in canvas.GetComponentsInChildren<RawImage>(true))
                {
                    if (rawImg.name.ToLower().Contains("cutscene") ||
                        rawImg.name.ToLower().Contains("video"))
                    {
                        videoDisplay = rawImg;
                        Debug.Log($"CutsceneManager: Found videoDisplay: {rawImg.name}");
                        break;
                    }
                }
            }
        }

        // Try to find or create CanvasGroup
        if (videoDisplay != null)
        {
            cutsceneGroup = videoDisplay.GetComponent<CanvasGroup>();
            if (cutsceneGroup == null)
            {
                cutsceneGroup = videoDisplay.gameObject.AddComponent<CanvasGroup>();
                Debug.Log("CutsceneManager: Added CanvasGroup to videoDisplay");
            }

            // Ensure it's hidden by default
            cutsceneGroup.alpha = 0f;
            cutsceneGroup.blocksRaycasts = false;
            cutsceneGroup.interactable = false;
        }

        // Rebind VideoPlayer
        if (videoPlayer == null)
        {
            videoPlayer = GetComponentInChildren<VideoPlayer>();
            if (videoPlayer == null)
            {
                // Check if there's a scene-specific VideoPlayer
                videoPlayer = FindObjectOfType<VideoPlayer>();
                if (videoPlayer == null)
                {
                    GameObject vpObj = new GameObject("VideoPlayer");
                    vpObj.transform.SetParent(transform);
                    videoPlayer = vpObj.AddComponent<VideoPlayer>();
                    Debug.Log("CutsceneManager: Created new VideoPlayer");
                }
            }
        }

        // Reconfigure VideoPlayer with current videoDisplay
        if (videoPlayer != null)
        {
            videoPlayer.playOnAwake = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.isLooping = false;
            videoPlayer.skipOnDrop = true;

            // Create or reuse RenderTexture if none exists (but do not reuse a stale RT across clips)
            if (videoPlayer.targetTexture == null)
            {
                RenderTexture rt = new RenderTexture(1920, 1080, 0);
                rt.Create();
                videoPlayer.targetTexture = rt;
                Debug.Log("CutsceneManager: Created new RenderTexture");
            }

            if (videoDisplay != null)
            {
                videoDisplay.texture = videoPlayer.targetTexture;
                Debug.Log($"CutsceneManager: Linked RenderTexture to {videoDisplay.name}");
            }

            // Ensure event is subscribed
            videoPlayer.loopPointReached -= OnVideoFinished;
            videoPlayer.loopPointReached += OnVideoFinished;
        }

        Debug.Log($"CutsceneManager: UI Rebind complete - videoPlayer: {(videoPlayer != null ? "OK" : "NULL")}, " +
                  $"videoDisplay: {(videoDisplay != null ? videoDisplay.name : "NULL")}, " +
                  $"cutsceneGroup: {(cutsceneGroup != null ? "OK" : "NULL")}");
    }

    void InitializeVideoPlayer()
    {
        // Try to find VideoPlayer if not assigned
        if (videoPlayer == null)
        {
            videoPlayer = GetComponentInChildren<VideoPlayer>();
            if (videoPlayer == null)
            {
                GameObject vpObj = new GameObject("VideoPlayer");
                vpObj.transform.SetParent(transform);
                videoPlayer = vpObj.AddComponent<VideoPlayer>();
            }
        }

        // Try to find RawImage for video display
        if (videoDisplay == null)
        {
            videoDisplay = GetComponentInChildren<RawImage>();
            if (videoDisplay == null)
            {
                Debug.LogWarning("CutsceneManager: videoDisplay RawImage not assigned. Assign one in the inspector or ensure one exists in each scene.");
            }
        }

        // Try to find or create CanvasGroup
        if (cutsceneGroup == null && videoDisplay != null)
        {
            cutsceneGroup = videoDisplay.GetComponent<CanvasGroup>();
            if (cutsceneGroup == null)
            {
                cutsceneGroup = videoDisplay.gameObject.AddComponent<CanvasGroup>();
            }
        }

        // Configure VideoPlayer
        if (videoPlayer != null)
        {
            videoPlayer.playOnAwake = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.isLooping = false;
            videoPlayer.skipOnDrop = true;

            // Create RenderTexture if needed
            if (videoPlayer.targetTexture == null)
            {
                RenderTexture rt = new RenderTexture(1920, 1080, 0);
                rt.Create();
                videoPlayer.targetTexture = rt;

                if (videoDisplay != null)
                {
                    videoDisplay.texture = rt;
                }
            }
            else if (videoDisplay != null)
            {
                videoDisplay.texture = videoPlayer.targetTexture;
            }

            // Subscribe to video events
            videoPlayer.loopPointReached += OnVideoFinished;
        }

        // Hide cutscene UI by default
        if (cutsceneGroup != null)
        {
            cutsceneGroup.alpha = 0f;
            cutsceneGroup.blocksRaycasts = false;
            cutsceneGroup.interactable = false;
        }
        else if (videoDisplay != null)
        {
            videoDisplay.gameObject.SetActive(false);
        }
    }

    // Create a fresh RenderTexture and attach it to the VideoPlayer + RawImage
    private void EnsureRenderTexture()
    {
        // Destroy any existing RT so stale content can't be reused
        if (videoPlayer != null && videoPlayer.targetTexture != null)
        {
            var old = videoPlayer.targetTexture;
            if (videoDisplay != null)
                videoDisplay.texture = null;

            videoPlayer.targetTexture = null;

            try
            {
                old.Release();
            }
            catch { }

            Destroy(old);
        }

        // Create new RT
        RenderTexture rt = new RenderTexture(1920, 1080, 0);
        rt.Create();
        if (videoPlayer != null)
            videoPlayer.targetTexture = rt;
        if (videoDisplay != null)
            videoDisplay.texture = rt;
    }

    // Clear and destroy a target RenderTexture (safe guard)
    private void ClearAndDestroyRenderTexture(RenderTexture rt)
    {
        if (rt == null) return;

        // Clear contents
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = prev;

        // detach and destroy
        if (videoDisplay != null && videoDisplay.texture == rt)
            videoDisplay.texture = null;

        if (videoPlayer != null && videoPlayer.targetTexture == rt)
            videoPlayer.targetTexture = null;

        try
        {
            rt.Release();
        }
        catch { }

        Destroy(rt);
    }

    void Update()
    {
        // Optional: Add skip functionality using new Input System
        if (skipOnClick && isPlaying)
        {
            // Check if keyboard is available and the skip key is pressed
            if (Keyboard.current != null && Keyboard.current[skipKey].wasPressedThisFrame)
            {
                Debug.Log("CutsceneManager: Skipping cutscene");
                StartCoroutine(EndCutsceneRoutine());
            }
        }
    }

    public void PlayCutscene(string cutsceneId, System.Action onComplete = null)
    {
        if (isPlaying)
        {
            Debug.LogWarning($"CutsceneManager: Already playing a cutscene. Cannot play '{cutsceneId}'.");
            return;
        }

        // Ensure UI references are valid before playing
        if (videoPlayer == null || videoDisplay == null)
        {
            Debug.LogWarning("CutsceneManager: UI references missing, attempting rebind...");
            RebindUIReferencesIfMissing();
        }

        if (videoPlayer == null || videoDisplay == null)
        {
            Debug.LogError($"CutsceneManager: Cannot play cutscene '{cutsceneId}' - videoPlayer or videoDisplay is null after rebind attempt");
            onComplete?.Invoke();
            return;
        }

        CutsceneData cutscene = cutscenes.Find(c => c.id == cutsceneId);
        if (cutscene == null)
        {
            Debug.LogError($"CutsceneManager: Cutscene '{cutsceneId}' not found in database. Available: {string.Join(", ", cutscenes.ConvertAll(c => c.id))}");
            onComplete?.Invoke();
            return;
        }

        onCutsceneComplete = onComplete;
        StartCoroutine(PlayCutsceneRoutine(cutscene));
    }

    IEnumerator PlayCutsceneRoutine(CutsceneData cutscene)
    {
        isPlaying = true;

        // Ensure the render texture is fresh for this play so previous frame can't show
        EnsureRenderTexture();

        // Load video clip
        if (cutscene.videoClip != null)
        {
            videoPlayer.clip = cutscene.videoClip;
        }
        else if (!string.IsNullOrEmpty(cutscene.videoPath))
        {
            // Try loading from Resources
            VideoClip clip = Resources.Load<VideoClip>(cutscene.videoPath);
            if (clip != null)
            {
                videoPlayer.clip = clip;
            }
            else
            {
                Debug.LogError($"CutsceneManager: Could not load video from Resources at '{cutscene.videoPath}'");
                EndCutscene();
                yield break;
            }
        }
        else
        {
            Debug.LogError($"CutsceneManager: Cutscene '{cutscene.id}' has no video clip or path assigned.");
            EndCutscene();
            yield break;
        }

        // Prepare the video
        videoPlayer.Prepare();

        float prepareTimeout = 5f;
        float elapsed = 0f;
        while (!videoPlayer.isPrepared && elapsed < prepareTimeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (!videoPlayer.isPrepared)
        {
            Debug.LogError($"CutsceneManager: Video preparation timed out for '{cutscene.id}'");
            EndCutscene();
            yield break;
        }

        // Fade in
        yield return StartCoroutine(FadeCutscene(1f, fadeInDuration));

        // Play video
        videoPlayer.Play();

        Debug.Log($"CutsceneManager: Playing cutscene '{cutscene.id}'");
    }

    void OnVideoFinished(VideoPlayer vp)
    {
        if (isPlaying)
        {
            StartCoroutine(EndCutsceneRoutine());
        }
    }

    IEnumerator EndCutsceneRoutine()
    {
        yield return StartCoroutine(FadeCutscene(0f, fadeOutDuration));

        EndCutscene();
    }

    void EndCutscene()
    {
        // Stop video
        if (videoPlayer != null && videoPlayer.isPlaying)
        {
            videoPlayer.Stop();
        }

        // Clear and destroy the current RenderTexture to remove last frame
        if (videoPlayer != null && videoPlayer.targetTexture != null)
        {
            ClearAndDestroyRenderTexture(videoPlayer.targetTexture);
        }

        // Hide UI
        if (cutsceneGroup != null)
        {
            cutsceneGroup.alpha = 0f;
            cutsceneGroup.blocksRaycasts = false;
            cutsceneGroup.interactable = false;
        }
        else if (videoDisplay != null)
        {
            videoDisplay.gameObject.SetActive(false);
        }

        isPlaying = false;

        Debug.Log("CutsceneManager: Cutscene ended.");

        // Invoke completion callback
        onCutsceneComplete?.Invoke();
        onCutsceneComplete = null;
    }

    IEnumerator FadeCutscene(float targetAlpha, float duration)
    {
        if (cutsceneGroup == null)
        {
            if (videoDisplay != null)
            {
                videoDisplay.gameObject.SetActive(targetAlpha > 0);
            }
            yield break;
        }

        float startAlpha = cutsceneGroup.alpha;
        float elapsed = 0f;

        // Set visibility immediately when fading in
        if (targetAlpha > 0)
        {
            cutsceneGroup.blocksRaycasts = true;
            cutsceneGroup.interactable = true;
        }

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            cutsceneGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            yield return null;
        }

        cutsceneGroup.alpha = targetAlpha;

        // Set visibility when fading out
        if (targetAlpha <= 0)
        {
            cutsceneGroup.blocksRaycasts = false;
            cutsceneGroup.interactable = false;
        }
    }

    /// <summary>
    /// Check if a cutscene is currently playing
    /// </summary>
    public bool IsPlaying()
    {
        return isPlaying;
    }

    /// <summary>
    /// Add a cutscene to the database at runtime
    /// </summary>
    public void RegisterCutscene(string id, VideoClip clip)
    {
        if (cutscenes.Exists(c => c.id == id))
        {
            Debug.LogWarning($"CutsceneManager: Cutscene '{id}' already exists. Updating...");
            cutscenes.Find(c => c.id == id).videoClip = clip;
        }
        else
        {
            cutscenes.Add(new CutsceneData { id = id, videoClip = clip });
        }
    }

    void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
        }

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}