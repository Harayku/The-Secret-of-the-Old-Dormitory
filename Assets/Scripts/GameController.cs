using UnityEngine;

public class GameController : MonoBehaviour
{
    public static GameController Instance;

    [Header("Managers")]
    public DialogueManager dialogueManager;
    public SceneController sceneController;
    public CharacterManager characterManager;
    public AudioManager audioManager;
    public EventManager eventManager;
    public CutsceneManager cutsceneManager;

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

    void Start()
    {
        if (eventManager == null) eventManager = FindObjectOfType<EventManager>();
        if (dialogueManager == null) dialogueManager = FindObjectOfType<DialogueManager>();
        if (audioManager == null) audioManager = FindObjectOfType<AudioManager>();
        if (sceneController == null) sceneController = FindObjectOfType<SceneController>();
        if (characterManager == null) characterManager = FindObjectOfType<CharacterManager>();
        if (cutsceneManager == null) cutsceneManager = FindObjectOfType<CutsceneManager>();

        Debug.Log("✅ GameController initialized all managers.");
    }
}