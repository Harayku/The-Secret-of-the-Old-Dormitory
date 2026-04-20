using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Audio Sources")]
    public AudioSource bgmSource;
    public AudioSource sfxSource;

    [Header("Folders")]
    public string bgmFolder = "Audio/BGM/";
    public string sfxFolder = "Audio/SFX/";

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(bgmSource); // persist the whole manager object
            Debug.Log("AudioManager: initialized and marked DontDestroyOnLoad");
        }
        else
        {
            if (Instance != this)
            {
                Debug.Log("AudioManager: duplicate instance detected - destroying this one");
                Destroy(gameObject);
            }
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // If MainMenu loaded -> remove audio sources so no audio remains
        if (scene.name == "MainMenu")
        {
            Debug.Log("AudioManager: MainMenu loaded - removing audio sources");

            // Stop any playing BGM
            StopBGM();

            // If bgmSource is a component on this persistent GameObject, destroy the component.
            // If it's a scene-local AudioSource (different GameObject), destroy that GameObject.
            if (bgmSource != null)
            {
                if (bgmSource.gameObject == this.gameObject)
                {
                    Destroy(bgmSource); // remove the component only
                }
                else
                {
                    // If bgmSource belongs to a scene object, destroy that scene object
                    Destroy(bgmSource.gameObject);
                }
                bgmSource = null;
            }

            if (sfxSource != null)
            {
                if (sfxSource.gameObject == this.gameObject)
                {
                    Destroy(sfxSource);
                }
                else
                {
                    Destroy(sfxSource.gameObject);
                }
                sfxSource = null;
            }

            return;
        }

        // Otherwise, normal behavior: attempt to rebind if needed
        RebindAudioSourcesIfMissing();
    }

    // Try to find scene-local sources if the persistent manager doesn't have them assigned
    public void RebindAudioSourcesIfMissing()
    {
        // If persistent instance already has valid assigned sources, nothing to do
        if (bgmSource != null && sfxSource != null) return;

        // Attempt to find named objects first (reliably name sources in your scenes)
        if (bgmSource == null)
        {
            GameObject bgmGo = GameObject.Find("BGMSource") ?? GameObject.Find("MusicSource") ?? GameObject.Find("BGMAudio");
            if (bgmGo != null)
            {
                bgmSource = bgmGo.GetComponent<AudioSource>();
                if (bgmSource != null) Debug.Log($"AudioManager: Rebound bgmSource to '{bgmGo.name}'");
            }
        }

        if (sfxSource == null)
        {
            GameObject sfxGo = GameObject.Find("SFXSource") ?? GameObject.Find("SfxAudio") ?? GameObject.Find("SFX");
            if (sfxGo != null)
            {
                sfxSource = sfxGo.GetComponent<AudioSource>();
                if (sfxSource != null) Debug.Log($"AudioManager: Rebound sfxSource to '{sfxGo.name}'");
            }
        }

        // Fallback heuristics
        if (bgmSource == null)
        {
            foreach (var src in FindObjectsOfType<AudioSource>())
            {
                if (src.gameObject.name.ToLower().Contains("bgm") || src.gameObject.name.ToLower().Contains("music"))
                {
                    bgmSource = src;
                    Debug.Log($"AudioManager: Fallback bound bgmSource to '{src.gameObject.name}'");
                    break;
                }
            }
        }

        if (sfxSource == null)
        {
            foreach (var src in FindObjectsOfType<AudioSource>())
            {
                if (src == bgmSource) continue;
                if (src.gameObject.name.ToLower().Contains("sfx") || !src.loop)
                {
                    sfxSource = src;
                    Debug.Log($"AudioManager: Fallback bound sfxSource to '{src.gameObject.name}'");
                    break;
                }
            }
        }

        Debug.Log($"AudioManager: Rebind complete - bgmSource={(bgmSource != null ? bgmSource.gameObject.name : "NULL")}, sfxSource={(sfxSource != null ? sfxSource.gameObject.name : "NULL")}");
    }

    public void PlayBGM(string clipName, bool loop = true)
    {
        if (string.IsNullOrEmpty(clipName))
        {
            Debug.LogWarning("AudioManager.PlayBGM called with empty clipName");
            return;
        }

        // Ensure we have a bgm source (attempt rebind)
        if (bgmSource == null)
        {
            Debug.LogWarning("AudioManager: bgmSource is null, attempting rebind...");
            RebindAudioSourcesIfMissing();
            if (bgmSource == null)
            {
                Debug.LogError("AudioManager.PlayBGM: No bgmSource available. Assign an AudioSource on the persistent AudioManager or name one 'BGMSource' in the scene.");
                return;
            }
        }

        AudioClip clip = Resources.Load<AudioClip>(bgmFolder + clipName);
        if (clip == null)
        {
            Debug.LogWarning($"AudioManager: BGM not found: Resources/{bgmFolder}{clipName}");
            return;
        }

        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.Play();
        Debug.Log($"AudioManager: Playing BGM '{clipName}'");
    }

    public void StopBGM()
    {
        if (bgmSource != null) bgmSource.Stop();
    }

    public void PlaySFX(string clipName)
    {
        PlaySFX(clipName, 1f, 1f);
    }

    public void PlaySFX(string clipName, float volume = 1f, float pitch = 1f)
    {
        if (string.IsNullOrEmpty(clipName)) return;

        if (sfxSource == null)
        {
            Debug.LogWarning("AudioManager: sfxSource is null, attempting rebind...");
            RebindAudioSourcesIfMissing();
            if (sfxSource == null)
            {
                Debug.LogWarning("AudioManager: PlaySFX aborted - no sfxSource available.");
                return;
            }
        }

        AudioClip clip = Resources.Load<AudioClip>(sfxFolder + clipName);
        if (clip == null)
        {
            Debug.LogWarning($"AudioManager: SFX not found: Resources/{sfxFolder}{clipName}");
            return;
        }

        float prevPitch = sfxSource.pitch;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        sfxSource.pitch = prevPitch;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}