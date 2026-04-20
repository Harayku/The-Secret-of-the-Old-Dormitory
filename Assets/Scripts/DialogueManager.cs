using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.IO;

// Data classes for JSON parsing
[System.Serializable]
public class DialogueData
{
    public string branchId;
    public string title;
    public List<SceneData> scenes;
}

[System.Serializable]
public class SceneData
{
    public string sceneId;
    public string background;
    public List<DialogueLine> lines;
    public List<ChoiceData> choices;
    public string nextScene;
}

[System.Serializable]
public class DialogueLine
{
    public string speaker;
    public string text;
    public string narration;
    public string eventScene; // renamed to avoid Unity keyword conflict
    public string value;
}

[System.Serializable]
public class ChoiceData
{
    public string id;
    public string question;
    public List<ChoiceOption> options;
}

[System.Serializable]
public class ChoiceOption
{
    public string id;
    public string text;
    public string cutscene;
    public string nextScene;
}

public class DialogueManager : MonoBehaviour
{
    public bool destroyOnMainMenu = true;
    public static DialogueManager Instance;

    [Header("UI References")]
    public GameObject dialoguePanel;
    public CanvasGroup dialogueGroup;
    public TMP_Text speakerText;
    public TMP_Text dialogueText;
    public TMP_Text choiceQuestionText;
    public GameObject choicePanel;
    public Button choiceButtonPrefab;
    public Transform choiceContainer;
    private Button nextButton;


    [Header("Config")]
    public string dialogueFile = "Dialogues/BranchA";
    public float typingSpeed = 0.04f;
    public float uiFadeDuration = 0.08f;

    private float clickSuppressUntil = 0f;
    private const float clickSuppressDuration = 0.12f;

    [HideInInspector]
    public DialogueData dialogueData; // accessible for SceneController checks

    private SceneData currentScene;
    private int lineIndex = 0;
    private bool isWaitingForChoice = false;
    private bool isTyping = false;
    private Coroutine typingCoroutine;
    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Debug.Log($"DialogueManager: Scene loaded '{scene.name}' - attempting RebindUIIfMissing()");
        // If you prefer a fresh MainMenu scene without persistent managers, enable destroyOnMainMenu
        if (destroyOnMainMenu && scene.name == "MainMenu")
        {
            Debug.Log("DialogueManager: destroyOnMainMenu is true -> destroying persistent DialogueManager to allow a fresh MainMenu scene.");
            Destroy(gameObject);
            return;
        }

        // Always attempt to rebind scene-local UI references after a scene loads
        RebindUIIfMissing();

        // Ensure the dialogue UI does not block MainMenu UI when switching back
        if (scene.name == "MainMenu" && dialogueGroup != null)
        {
            dialogueGroup.alpha = 0f;
            dialogueGroup.interactable = false;
            dialogueGroup.blocksRaycasts = false;
        }
    }

    void Awake()
    {
        // Singleton + persist so single JSON can be used across scenes
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (!LoadDialogue(dialogueFile))
            {
                Debug.LogError($"DialogueManager: Failed to load '{dialogueFile}' in Awake.");
            }
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    void Start()
    {
        StartCoroutine(AutoStartRoutine());
    }

    IEnumerator AutoStartRoutine()
    {
        // Give the scene one frame to finish creating UI and GameObjects
        yield return null;

        // Ensure UI refs bound before we start any dialogue
        RebindUIIfMissing();

        // Small extra frame so layout/Canvas can settle
        yield return null;

        if (dialogueData != null && dialogueData.scenes != null && dialogueData.scenes.Count > 0)
        {
            string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (HasScene(activeScene))
                StartScene(activeScene);
            else if (currentScene == null)
                StartScene(dialogueData.scenes[0].sceneId);
        }
        else
        {
            Debug.LogError("DialogueManager: no dialogueData loaded at Start.");
        }
    }

    // Load JSON file from Resources/Dialogues (public and safe)
    public bool LoadDialogue(string path)
    {
        TextAsset json = Resources.Load<TextAsset>(path);
        if (json == null)
        {
            Debug.LogWarning($"DialogueManager: Dialogue file not found at Resources/{path}");
            return false;
        }

        try
        {
            // Log a short preview to help debugging JSON issues
            string preview = json.text.Length > 800 ? json.text.Substring(0, 800) + "..." : json.text;
            Debug.Log($"DialogueManager: Loading JSON ({path}) preview:\n{preview}");
            dialogueData = JsonUtility.FromJson<DialogueData>(json.text);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"DialogueManager: Failed to parse dialogue JSON at Resources/{path}: {ex.Message}");
            dialogueData = null;
            return false;
        }

        if (dialogueData == null)
        {
            Debug.LogError($"DialogueManager: Parsed dialogueData is null for Resources/{path} — JSON structure may not match DialogueData.");
            return false;
        }

        Debug.Log($"Loaded dialogue: {dialogueData.title} (scenes={dialogueData.scenes?.Count ?? 0}) (from {path})");
        return true;
    }

    public bool HasScene(string sceneId)
    {
        return dialogueData != null
            && dialogueData.scenes != null
            && dialogueData.scenes.Exists(s => s.sceneId == sceneId);
    }

    // Rebind UI references when a new scene loads (called by SceneController)
    public void RebindUIIfMissing()
    {
        // Try direct names first (fallback to your inspector names: TextPanel, Speaker, TextDialogue, etc.)
        if (dialoguePanel == null)
        {
            var dp = GameObject.Find("DialoguePanel") ?? GameObject.Find("TextPanel");
            if (dp != null) dialoguePanel = dp;
        }

        // Attempt to find CanvasGroup on dialoguePanel if dialogueGroup not assigned
        if (dialogueGroup == null && dialoguePanel != null)
        {
            dialogueGroup = dialoguePanel.GetComponent<CanvasGroup>();
            if (dialogueGroup == null)
            {
                // try find a CanvasGroup in children
                dialogueGroup = dialoguePanel.GetComponentInChildren<CanvasGroup>(true);

                // If still null, add one so we can control alpha without toggling GameObject
                if (dialogueGroup == null)
                {
                    dialogueGroup = dialoguePanel.AddComponent<CanvasGroup>();
                    Debug.Log("DialogueManager: Added CanvasGroup to DialoguePanel at runtime to prevent UI blink.");
                }
            }

            // Keep newly bound group hidden by default to avoid flashes (will be shown by StartScene)
            if (dialogueGroup != null)
            {
                dialogueGroup.alpha = 0f;
                dialogueGroup.interactable = false;
                dialogueGroup.blocksRaycasts = false;
            }
        }

        // Find a Canvas to search under
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            var canvases = GameObject.FindObjectsOfType<Canvas>();
            if (canvases.Length > 0) canvas = canvases[0];
        }

        // Helper: find TMP_Text containing fragment under canvas
        System.Func<string, TMP_Text> findTmpByFragment = (fragment) =>
        {
            if (canvas == null) return null;
            fragment = fragment.ToLower();
            foreach (var tmp in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp.name.ToLower().Contains(fragment))
                    return tmp;
            }
            return null;
        };

        if (speakerText == null)
        {
            var go = GameObject.Find("SpeakerText") ?? GameObject.Find("Speaker");
            if (go != null) speakerText = go.GetComponent<TMP_Text>();
            else speakerText = findTmpByFragment("speaker");
        }

        if (dialogueText == null)
        {
            var go = GameObject.Find("DialogueText") ?? GameObject.Find("TextDialogue");
            if (go != null) dialogueText = go.GetComponent<TMP_Text>();
            else dialogueText = findTmpByFragment("dialogue") ?? findTmpByFragment("text");
        }

        if (choiceQuestionText == null)
        {
            var go = GameObject.Find("ChoiceQuestionText") ?? GameObject.Find("Text");
            if (go != null) choiceQuestionText = go.GetComponent<TMP_Text>();
            else choiceQuestionText = findTmpByFragment("question") ?? findTmpByFragment("choice");
        }

        if (choicePanel == null)
        {
            var cp = GameObject.Find("ChoicePanel");
            if (cp == null && canvas != null)
            {
                foreach (Transform t in canvas.transform)
                    if (t.name.ToLower().Contains("choice")) { cp = t.gameObject; break; }
            }
            if (cp != null) choicePanel = cp;
        }

        if (choiceContainer == null)
        {
            var cc = GameObject.Find("ChoiceContainer");
            if (cc != null) choiceContainer = cc.transform;
            else if (choicePanel != null)
            {
                foreach (Transform t in choicePanel.transform)
                {
                    if (t.GetComponent<UnityEngine.UI.VerticalLayoutGroup>() != null ||
                        t.name.ToLower().Contains("container") ||
                        t.name.ToLower().Contains("list"))
                    {
                        choiceContainer = t;
                        break;
                    }
                }
            }
        }

        // Always re-find and re-wire Next Button on rebind (button may be destroyed/recreated between scenes)
        nextButton = null; // force re-search
        var btnGo = GameObject.Find("NextButton");
        if (btnGo != null) nextButton = btnGo.GetComponent<Button>();
        else if (dialoguePanel != null)
        {
            // search under dialoguePanel for a Button named *next* or *continue*
            foreach (var btn in dialoguePanel.GetComponentsInChildren<Button>(true))
            {
                if (btn.name.ToLower().Contains("next") || btn.name.ToLower().Contains("continue"))
                {
                    nextButton = btn;
                    break;
                }
            }
        }

        // If found, wire it to OnClickNext
        if (nextButton != null)
        {
            nextButton.onClick.RemoveAllListeners();
            nextButton.onClick.AddListener(OnClickNext);
            Debug.Log($"DialogueManager: Auto-wired nextButton '{nextButton.name}' to OnClickNext.");
        }
        else
        {
            Debug.LogWarning("DialogueManager: nextButton not found. Ensure a Button named NextButton exists in the scene.");
        }

        // Warn if choiceButtonPrefab not assigned
        if (choiceButtonPrefab == null)
        {
            Debug.LogWarning("DialogueManager: choiceButtonPrefab not assigned. Assign a Button prefab in inspector on the persistent DialogueManager.");
        }

        // Extra helpful log: explicit dialogueText binding status
        Debug.Log($"DialogueManager: Rebound UI refs: dialogueText={(dialogueText != null ? dialogueText.name : "NULL")}, speakerText={(speakerText != null ? speakerText.name : "NULL")}, dialoguePanel={(dialoguePanel != null ? dialoguePanel.name : "NULL")}");
    }

    // Start a new scene by ID
    public void StartScene(string sceneId)
    {
        if (dialogueData == null || dialogueData.scenes == null)
        {
            Debug.LogError("DialogueManager: Cannot start scene - dialogueData is null.");
            return;
        }

        // Ensure UI refs are present (try rebind if missing)
        if (speakerText == null || dialogueText == null || choiceQuestionText == null || choiceContainer == null || dialoguePanel == null)
        {
            Debug.Log("DialogueManager: Some UI references are null — attempting RebindUIIfMissing()");
            RebindUIIfMissing();
        }

        // Log current UI reference status to help debugging
        Debug.Log($"DialogueManager UI refs — dialoguePanel: {(dialoguePanel != null ? dialoguePanel.name : "null")} (active={dialoguePanel != null && dialoguePanel.activeInHierarchy}), " +
                  $"speakerText: {(speakerText != null ? speakerText.name : "null")}, dialogueText: {(dialogueText != null ? dialogueText.name : "null")}, " +
                  $"choicePanel: {(choicePanel != null ? choicePanel.name : "null")}, choiceContainer: {(choiceContainer != null ? choiceContainer.name : "null")}");

        // Make sure the dialogue UI is visible and choice UI is hidden at scene start
        if (dialogueGroup != null)
            SetDialogueVisible(true, 0f);
        else if (dialoguePanel != null && !dialoguePanel.activeInHierarchy)
            dialoguePanel.SetActive(true);

        if (choicePanel != null)
            choicePanel.SetActive(false);

        currentScene = dialogueData.scenes.Find(s => s.sceneId == sceneId);

        if (currentScene == null)
        {
            Debug.LogError($"DialogueManager: Scene '{sceneId}' not found in loaded JSON.");
            return;
        }

        Debug.Log($"--- Starting scene: {currentScene.sceneId} ---");
        lineIndex = 0;
        isWaitingForChoice = false;
        DisplayNextLine();
    }

    // Displays the next line in the current scene
    public void DisplayNextLine()
    {
        Debug.Log($"DialogueManager: DisplayNextLine called. isTyping={isTyping}, isWaitingForChoice={isWaitingForChoice}, lineIndex={lineIndex}");

        // If currently typing, complete the text instantly
        if (isTyping)
        {
            Debug.Log("DialogueManager: DisplayNextLine -> currently typing -> calling CompleteTyping()");
            CompleteTyping();
            return;
        }

        if (isWaitingForChoice)
        {
            Debug.Log("DialogueManager: DisplayNextLine aborted - waiting for choice.");
            return;
        }

        if (currentScene == null)
        {
            Debug.LogError("DialogueManager: DisplayNextLine called but currentScene is null.");
            return;
        }

        if (currentScene.lines != null && lineIndex < currentScene.lines.Count)
        {
            DialogueLine line = currentScene.lines[lineIndex];

            if (line == null)
            {
                Debug.LogWarning($"DialogueManager: Line at index {lineIndex} is null.");
                lineIndex++;
                return;
            }

            Debug.Log($"DialogueManager: Advancing to line {lineIndex} (scene={currentScene.sceneId}) speaker='{line.speaker}'");

            // Trigger any event (sound, sprite change, etc.)
            if (!string.IsNullOrEmpty(line.eventScene))
            {
                if (line.eventScene.Contains(";"))
                    HandleLegacyMultiEvents(line.eventScene, line.value);
                else
                    HandleEvent(line.eventScene, line.value);
            }

            // Handle narration or dialogue
            if (!string.IsNullOrEmpty(line.narration))
            {
                if (speakerText != null) speakerText.text = "";
                // hide all characters for narration lines
                if (CharacterManager.Instance != null) CharacterManager.Instance.HideAll();
                StartTyping(line.narration);
            }
            else
            {
                if (speakerText != null) speakerText.text = line.speaker ?? "";

                // Show character - with debug logging
                if (CharacterManager.Instance != null)
                {
                    if (!string.IsNullOrEmpty(line.speaker))
                    {
                        Debug.Log($"DialogueManager: Attempting to show character '{line.speaker}'");
                        CharacterManager.Instance.ShowCharacter(line.speaker);
                    }
                    else
                    {
                        Debug.LogWarning("DialogueManager: line.speaker is null or empty - hiding all characters");
                        CharacterManager.Instance.HideAll();
                    }
                }
                else
                {
                    Debug.LogError("DialogueManager: CharacterManager.Instance is null!");
                }

                StartTyping(line.text ?? "");
            }
            lineIndex++;
        }
        else
        {
            // Finished all lines, now check for choices or next scene
            if (currentScene.choices != null && currentScene.choices.Count > 0)
            {
                ShowChoices(currentScene.choices);
            }
            else if (!string.IsNullOrEmpty(currentScene.nextScene))
            {
                StartScene(currentScene.nextScene);
            }
            else
            {
                if (dialogueText != null) dialogueText.text = "— End of Scene —";
                Debug.Log("DialogueManager: Scene ended.");
            }
        }
    }

    // Start typewriter effect
    void StartTyping(string fullText)
    {
        // immediate guard and debug logging
        if (string.IsNullOrEmpty(fullText))
        {
            Debug.LogWarning("DialogueManager: StartTyping called with empty text.");
            return;
        }

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        // ensure flag set immediately
        isTyping = true;

        // Suppress follow-up clicks immediately to prevent the same physical press from
        // both completing typing and advancing to the next line.
        clickSuppressUntil = Time.time + clickSuppressDuration;

        if (dialogueText == null)
        {
            Debug.LogError("DialogueManager: dialogueText is NULL in StartTyping. Rebind failed or UI missing.");
        }
        else
        {
            dialogueText.text = "";
        }

        Debug.Log($"DialogueManager: StartTyping text length={fullText.Length}");

        typingCoroutine = StartCoroutine(TypeText(fullText));
    }

    // Typewriter coroutine
    IEnumerator TypeText(string fullText)
    {
        Debug.Log($"DialogueManager: TypeText coroutine started (len={fullText.Length})");
        // isTyping already set in StartTyping
        if (dialogueText != null) dialogueText.text = "";

        for (int i = 0; i < fullText.Length; i++)
        {
            if (dialogueText != null) dialogueText.text += fullText[i];

            // occasional progress log
            if (i % 10 == 0 || i == fullText.Length - 1)
                Debug.Log($"DialogueManager: typing progress {i + 1}/{fullText.Length}");

            yield return new WaitForSeconds(Mathf.Max(0.0001f, typingSpeed));
        }

        // Mark typing finished
        isTyping = false;
        typingCoroutine = null;

        Debug.Log("DialogueManager: TypeText finished.");
    }
    void CompleteTyping()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        isTyping = false;

        // Prevent immediate follow-up clicks from advancing the dialogue
        clickSuppressUntil = Time.time + clickSuppressDuration;

        // Get the full text from the current line
        if (currentScene != null && currentScene.lines != null && lineIndex > 0 && lineIndex <= currentScene.lines.Count)
        {
            DialogueLine line = currentScene.lines[lineIndex - 1];
            if (line != null)
            {
                if (!string.IsNullOrEmpty(line.narration))
                {
                    if (dialogueText != null) dialogueText.text = line.narration;
                }
                else
                {
                    if (dialogueText != null) dialogueText.text = line.text ?? "";
                }
            }
        }
    }

    // Handles sound/sprite/background events
    void HandleEvent(string type, string value)
    {
        switch (type)
        {
            case "SoundEffect":
                if (!string.IsNullOrEmpty(value))
                {
                    // Support JSON values like:
                    // "sfxName" or "sfxName:0.8:1.2" (clip:volume:pitch)
                    var parts = value.Split(':');
                    string clipName = parts[0];
                    float vol = 1f;
                    float pitch = 1f;
                    if (parts.Length >= 2) float.TryParse(parts[1], out vol);
                    if (parts.Length >= 3) float.TryParse(parts[2], out pitch);

                    if (AudioManager.Instance != null)
                        AudioManager.Instance.PlaySFX(clipName, vol, pitch);
                    else
                        Debug.LogWarning($"SoundEffect requested but AudioManager.Instance is null. Requested: {value}");
                }
                else
                {
                    Debug.LogWarning("[SFX Trigger] empty value");
                }
                break;
            case "Reveal":
                Debug.Log($"[Reveal Event] {value}");
                break;

            case "Character":
            case "ShowCharacter":
                if (CharacterManager.Instance == null)
                {
                    Debug.LogWarning("CharacterManager not found to show character.");
                    break;
                }

                if (string.IsNullOrEmpty(value)) break;

                // allow multiple commands separated by ';' (e.g. "Mara:left;Alex:right")
                var entries = value.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries);
                foreach (var raw in entries)
                {
                    var entry = raw.Trim();
                    if (string.IsNullOrEmpty(entry)) continue;

                    // support hide commands:
                    if (entry.Equals("HideAll", System.StringComparison.OrdinalIgnoreCase))
                    {
                        CharacterManager.Instance.HideAll();
                        continue;
                    }
                    if (entry.StartsWith("Hide:", System.StringComparison.OrdinalIgnoreCase))
                    {
                        var pos = entry.Substring(5).Trim(); // "Hide:left"
                        CharacterManager.Instance.HideAt(pos);
                        continue;
                    }

                    // otherwise treat as show compound (e.g. "MaraSmile:left" or "Mara:left")
                    CharacterManager.Instance.ShowCharacterCompound(entry);
                }
                break;

            case "HideCharacter":
                if (CharacterManager.Instance != null)
                {
                    if (string.IsNullOrEmpty(value))
                        CharacterManager.Instance.HideAll();
                    else
                        CharacterManager.Instance.HideAt(value);
                }
                break;

            default:
                Debug.LogWarning($"Unknown event type: {type}");
                break;
        }
    }
    void HandleLegacyMultiEvents(string eventScene, string value)
    {
        if (string.IsNullOrEmpty(eventScene)) return;

        var types = eventScene.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries);
        var values = (value ?? "").Split(new[] { ';' }, System.StringSplitOptions.None);

        for (int i = 0; i < types.Length; i++)
        {
            string t = types[i].Trim();
            string v = i < values.Length ? values[i].Trim() : "";
            // existing HandleEvent(type, value) will process each pair
            HandleEvent(t, v);
        }
    }

    // Create choice buttons dynamically
    void ShowChoices(List<ChoiceData> choices)
    {
        // If any choice UI ref is missing, try rebind once
        if (choicePanel == null || choiceContainer == null || choiceQuestionText == null || choiceButtonPrefab == null)
        {
            Debug.Log("DialogueManager: Missing choice refs before ShowChoices — attempting RebindUIIfMissing()");
            RebindUIIfMissing();
        }

        // Try to auto-assign choiceButtonPrefab from Resources if still null (optional fallback)
        if (choiceButtonPrefab == null)
        {
            GameObject loaded = Resources.Load<GameObject>("Prefabs/ChoiceButton") ?? Resources.Load<GameObject>("ChoiceButton");
            if (loaded != null)
            {
                Button btn = loaded.GetComponent<Button>();
                if (btn != null) choiceButtonPrefab = btn;
                else
                {
                    var childBtn = loaded.GetComponentInChildren<Button>();
                    if (childBtn != null) choiceButtonPrefab = childBtn;
                }

                if (choiceButtonPrefab != null)
                    Debug.Log("DialogueManager: Auto-assigned choiceButtonPrefab from Resources.");
            }
        }

        // Collect any still-missing refs and log them
        var missing = new List<string>();
        if (choicePanel == null) missing.Add(nameof(choicePanel));
        if (choiceContainer == null) missing.Add(nameof(choiceContainer));
        if (choiceQuestionText == null) missing.Add(nameof(choiceQuestionText));
        if (choiceButtonPrefab == null) missing.Add(nameof(choiceButtonPrefab));

        if (missing.Count > 0)
        {
            Debug.LogError($"DialogueManager: Choice UI references missing: {string.Join(", ", missing)}. ShowChoices aborted.");
            return;
        }

        // Fade/hide dialogue UI by alpha instead of deactivating whole panel to avoid blink
        SetDialogueVisible(false, uiFadeDuration);

        isWaitingForChoice = true;
        choicePanel.SetActive(true);

        // Clear previous buttons
        foreach (Transform child in choiceContainer)
            Destroy(child.gameObject);

        ChoiceData choice = choices[0];
        if (choice == null)
        {
            Debug.LogWarning("DialogueManager: Choice data is null.");
            return;
        }

        choiceQuestionText.text = choice.question ?? "";

        if (choice.options != null)
        {
            foreach (ChoiceOption option in choice.options)
            {
                if (option == null) continue;

                Button button = Instantiate(choiceButtonPrefab, choiceContainer);
                TMP_Text btnText = button.GetComponentInChildren<TMP_Text>();
                if (btnText != null)
                {
                    btnText.text = option.text ?? "";
                }

                string nextSceneId = option.nextScene;
                string cutsceneId = option.cutscene;  // NEW: capture cutscene ID
                button.onClick.AddListener(() => OnChoiceSelected(nextSceneId, cutsceneId));
            }

            // Force layout rebuild so the container updates sizes immediately
            var rect = choiceContainer.GetComponent<RectTransform>();
            if (rect != null)
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
    }

    // Called when a player picks a choice
    void OnChoiceSelected(string nextScene, string cutsceneId = null)
    {
        if (choicePanel != null) choicePanel.SetActive(false);
        isWaitingForChoice = false;

        // If a cutscene is specified, play it before continuing
        if (!string.IsNullOrEmpty(cutsceneId))
        {
            PlayCutscene(cutsceneId, nextScene);
            return;
        }

        // Restore dialogue UI (alpha and interactivity) if staying in the same scene
        SetDialogueVisible(true, uiFadeDuration);

        if (string.IsNullOrEmpty(nextScene))
        {
            Debug.LogWarning("DialogueManager: OnChoiceSelected called with empty nextScene.");
            return;
        }

        // If nextScene is a Unity scene included in Build Settings -> load it
        if (Application.CanStreamedLevelBeLoaded(nextScene))
        {
            var sc = SceneController.Instance;
            if (sc == null)
            {
                sc = FindObjectOfType<SceneController>();
                if (sc != null)
                {
                    SceneController.Instance = sc; // repair static reference
                    Debug.Log("DialogueManager: Repaired SceneController.Instance from FindObjectOfType.");
                }
            }

            if (sc != null)
            {
                sc.LoadScene(nextScene);
            }
            else
            {
                Debug.LogWarning($"DialogueManager: SceneController not found. Can't load Unity scene '{nextScene}'.");
            }
            return;
        }

        // If nextScene exists in the dialogue JSON -> start that internal dialogue scene
        if (HasScene(nextScene))
        {
            StartScene(nextScene);
            return;
        }

        // Fallback: ask EventManager to handle it
        if (EventManager.Instance != null && EventManager.Instance.OnChangeBackground != null)
        {
            EventManager.Instance.OnChangeBackground.Invoke(nextScene);
            return;
        }

        Debug.LogWarning($"DialogueManager: Next scene '{nextScene}' not found in dialogue data, not a build scene, and EventManager unavailable.");
    }

    // For clicking to advance dialogue
    public void OnClickNext()
    {
        // ignore clicks during suppression window (prevents one physical click from doing two actions)
        if (Time.time < clickSuppressUntil)
            return;

        // If we're currently typing, finish typing and do NOT advance on this click
        if (isTyping)
        {
            CompleteTyping();
            // ensure suppression after completing typing so the same physical click can't also advance
            clickSuppressUntil = Time.time + clickSuppressDuration;
            return;
        }

        // otherwise advance
        DisplayNextLine();
    }

    // Helpers: fade CanvasGroup alpha and set interactability
    void SetDialogueVisible(bool visible, float duration)
    {
        if (dialogueGroup == null)
        {
            // If there's no CanvasGroup assigned, try to rebind quickly
            if (dialoguePanel != null)
            {
                dialogueGroup = dialoguePanel.GetComponent<CanvasGroup>() ?? dialoguePanel.GetComponentInChildren<CanvasGroup>(true);
            }
            if (dialogueGroup == null)
            {
                // fallback: toggle GameObject active (less ideal but safe)
                if (dialoguePanel != null)
                    dialoguePanel.SetActive(visible);
                return;
            }
        }

        // Stop any running fade on this group
        StopCoroutine("FadeCanvasGroup");
        if (duration <= 0f)
        {
            dialogueGroup.alpha = visible ? 1f : 0f;
            dialogueGroup.interactable = visible;
            dialogueGroup.blocksRaycasts = visible;
        }
        else
        {
            StartCoroutine(FadeCanvasGroup(dialogueGroup, visible ? 1f : 0f, duration));
        }
    }

    IEnumerator FadeCanvasGroup(CanvasGroup cg, float target, float duration)
    {
        if (cg == null)
            yield break;

        float start = cg.alpha;
        float time = 0f;
        // if fading in, make it interactive at the end; if fading out, disable interactivity immediately to avoid clicks
        if (target < 0.5f)
        {
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        while (time < duration)
        {
            time += Time.deltaTime;
            cg.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(time / duration));
            yield return null;
        }

        cg.alpha = target;
        bool visible = target > 0.0001f;
        cg.interactable = visible;
        cg.blocksRaycasts = visible;
    }

    void PlayCutscene(string cutsceneId, string nextScene)
    {
        Debug.Log($"DialogueManager: Playing cutscene '{cutsceneId}' before proceeding to '{nextScene}'");

        // Hide dialogue UI during cutscene
        SetDialogueVisible(false, uiFadeDuration);

        // Try to find CutsceneManager (assuming it exists as a singleton)
        var cutsceneManager = FindObjectOfType<CutsceneManager>();
        if (cutsceneManager != null)
        {
            // Play cutscene and provide callback to continue dialogue after
            StartCoroutine(PlayCutsceneAndContinue(cutsceneManager, cutsceneId, nextScene));
        }
        else
        {
            Debug.LogWarning($"DialogueManager: CutsceneManager not found. Skipping cutscene '{cutsceneId}' and proceeding to '{nextScene}'.");
            // If no cutscene manager, just continue to next scene
            ContinueAfterCutscene(nextScene);
        }
    }

    IEnumerator PlayCutsceneAndContinue(CutsceneManager cutsceneManager, string cutsceneId, string nextScene)
    {
        // Use the callback pattern for cleaner integration
        bool cutsceneComplete = false;

        cutsceneManager.PlayCutscene(cutsceneId, () =>
        {
            cutsceneComplete = true;
        });

        // Wait until cutscene is finished
        while (!cutsceneComplete)
        {
            yield return null;
        }

        // After cutscene finishes, continue to next scene
        ContinueAfterCutscene(nextScene);
    }

    void ContinueAfterCutscene(string nextScene)
    {
        // Restore dialogue UI
        SetDialogueVisible(true, uiFadeDuration);

        if (string.IsNullOrEmpty(nextScene))
        {
            Debug.LogWarning("DialogueManager: ContinueAfterCutscene called with empty nextScene.");
            return;
        }

        // If nextScene is a Unity scene -> load it
        if (Application.CanStreamedLevelBeLoaded(nextScene))
        {
            var sc = SceneController.Instance;
            if (sc == null)
            {
                sc = FindObjectOfType<SceneController>();
                if (sc != null)
                {
                    SceneController.Instance = sc;
                    Debug.Log("DialogueManager: Repaired SceneController.Instance from FindObjectOfType.");
                }
            }

            if (sc != null)
            {
                sc.LoadScene(nextScene);
            }
            else
            {
                Debug.LogWarning($"DialogueManager: SceneController not found. Can't load Unity scene '{nextScene}'.");
            }
            return;
        }

        // If nextScene exists in dialogue JSON -> start it
        if (HasScene(nextScene))
        {
            StartScene(nextScene);
            return;
        }

        // Fallback
        if (EventManager.Instance != null && EventManager.Instance.OnChangeBackground != null)
        {
            EventManager.Instance.OnChangeBackground.Invoke(nextScene);
            return;
        }

        Debug.LogWarning($"DialogueManager: Next scene '{nextScene}' not found.");
    }
}