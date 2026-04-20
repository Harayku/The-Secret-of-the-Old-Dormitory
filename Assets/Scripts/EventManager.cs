using UnityEngine;
using UnityEngine.Events;

public class EventManager : MonoBehaviour
{
    public static EventManager Instance;

    [Header("Events")]
    public UnityEvent<string> OnChangeBackground;
    public UnityEvent<string> OnPlaySFX;
    public UnityEvent<string> OnShowCharacter;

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
            return;
        }

        // Initialize UnityEvents to prevent null errors
        OnChangeBackground ??= new UnityEvent<string>();
        OnPlaySFX ??= new UnityEvent<string>();
        OnShowCharacter ??= new UnityEvent<string>();
    }

    void Start()
    {
        // 🔹 Register listeners safely (only if those managers exist)
        if (SceneController.Instance != null)
            OnChangeBackground.AddListener(ChangeBackgroundOrScene);

        if (AudioManager.Instance != null)
            OnPlaySFX.AddListener(AudioManager.Instance.PlaySFX);

        if (CharacterManager.Instance != null)
            OnShowCharacter.AddListener(CharacterManager.Instance.ShowCharacter);
    }

    // ✅ Smart background event:
    // if a Unity scene exists with that name → load it
    // otherwise → just change background image
    private void ChangeBackgroundOrScene(string name)
    {
        if (string.IsNullOrEmpty(name)) return;

        if (Application.CanStreamedLevelBeLoaded(name))
        {
            // Load Unity scene
            SceneController.Instance.LoadScene(name);
        }
        else
        {
            // Change static image background (same scene)
            SceneController.Instance.ChangeBackground(name);
        }
    }
}