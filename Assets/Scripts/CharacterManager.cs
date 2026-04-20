using UnityEngine;
using UnityEngine.UI;

public class CharacterManager : MonoBehaviour
{
    public static CharacterManager Instance;

    [Header("UI References")]
    public Image leftImage;
    public Image rightImage;
    public Image centerImage;

    [Header("Config")]
    public string characterFolder = "Characters/"; // Resources/Characters/

    private Sprite currentLeft;
    private Sprite currentRight;
    private Sprite currentCenter;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // ← ADD THIS to persist across scenes
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // Add a method to rebind Image references after scene loads (similar to DialogueManager)
    public void RebindImagesIfMissing()
    {
        if (leftImage == null)
        {
            var go = GameObject.Find("LeftCharacter") ?? GameObject.Find("CharacterLeft");
            if (go != null)
            {
                leftImage = go.GetComponent<Image>();
                Debug.Log($"CharacterManager: Rebound leftImage to '{go.name}'");
            }
        }

        if (rightImage == null)
        {
            var go = GameObject.Find("RightCharacter") ?? GameObject.Find("CharacterRight");
            if (go != null)
            {
                rightImage = go.GetComponent<Image>();
                Debug.Log($"CharacterManager: Rebound rightImage to '{go.name}'");
            }
        }

        if (centerImage == null)
        {
            var go = GameObject.Find("CenterCharacter") ?? GameObject.Find("CharacterCenter");
            if (go != null)
            {
                centerImage = go.GetComponent<Image>();
                Debug.Log($"CharacterManager: Rebound centerImage to '{go.name}'");
            }
        }

        // Warn if any are still missing
        if (leftImage == null) Debug.LogWarning("CharacterManager: leftImage not found in scene. Add GameObject named 'LeftCharacter' with Image component.");
        if (rightImage == null) Debug.LogWarning("CharacterManager: rightImage not found in scene. Add GameObject named 'RightCharacter' with Image component.");
        if (centerImage == null) Debug.LogWarning("CharacterManager: centerImage not found in scene. Add GameObject named 'CenterCharacter' with Image component.");
    }

    // Backwards compatible: accepts "MaraSmile.png" or "MaraSmile"
    public void ShowCharacter(string characterName)
    {
        ShowCharacterCompound(characterName);
    }

    // Accepts:
    // "MaraSmile" -> center
    // "MaraSmile:left" -> left slot
    // "MaraSmile:right" -> right slot
    // "HideAll" -> hides all
    public void ShowCharacterCompound(string compound)
    {
        Debug.Log($"CharacterManager.ShowCharacterCompound called with '{compound}'");

        if (string.IsNullOrEmpty(compound))
        {
            HideAll();
            return;
        }

        if (compound.Equals("HideAll", System.StringComparison.OrdinalIgnoreCase))
        {
            HideAll();
            return;
        }

        var parts = compound.Split(':');
        string filePart = parts.Length > 0 ? parts[0].Trim() : "";
        string position = parts.Length > 1 ? parts[1].Trim().ToLowerInvariant() : "center";

        // Normalize filename (strip extension and path)
        string fileName = System.IO.Path.GetFileNameWithoutExtension(filePart);

        if (string.IsNullOrEmpty(fileName))
        {
            Debug.LogWarning("CharacterManager: invalid character name in '" + compound + "'");
            return;
        }

        string resourcePath = characterFolder + fileName; // Resources.Load expects no extension
        Debug.Log($"CharacterManager: loading Resources/{resourcePath}");

        Sprite newSprite = Resources.Load<Sprite>(resourcePath);

        if (newSprite == null)
        {
            Debug.LogWarning($"CharacterManager: Character sprite not found: Resources/{resourcePath}");
            return;
        }

        // DO NOT hide other slots — keep previous images visible

        switch (position)
        {
            case "left":
                if (leftImage != null)
                {
                    currentLeft = newSprite;
                    leftImage.sprite = currentLeft;
                    leftImage.enabled = true;
                    Debug.Log("CharacterManager: set leftImage sprite -> " + fileName);
                }
                else
                {
                    Debug.LogWarning("CharacterManager: leftImage is null! Call RebindImagesIfMissing() after scene load.");
                }
                break;
            case "right":
                if (rightImage != null)
                {
                    currentRight = newSprite;
                    rightImage.sprite = currentRight;
                    rightImage.enabled = true;
                    Debug.Log("CharacterManager: set rightImage sprite -> " + fileName);
                }
                else
                {
                    Debug.LogWarning("CharacterManager: rightImage is null! Call RebindImagesIfMissing() after scene load.");
                }
                break;
            case "center":
            default:
                if (centerImage != null)
                {
                    currentCenter = newSprite;
                    centerImage.sprite = currentCenter;
                    centerImage.enabled = true;
                    Debug.Log("CharacterManager: set centerImage sprite -> " + fileName);
                }
                else
                {
                    Debug.LogWarning("CharacterManager: centerImage is null! Call RebindImagesIfMissing() after scene load.");
                }
                break;
        }
    }

    public void HideCharacter()
    {
        HideAll();
    }

    public void HideAll()
    {
        if (leftImage != null) leftImage.enabled = false;
        if (rightImage != null) rightImage.enabled = false;
        if (centerImage != null) centerImage.enabled = false;

        currentLeft = currentRight = currentCenter = null;
        Debug.Log("CharacterManager: HideAll called");
    }

    public void HideAt(string position)
    {
        if (string.IsNullOrEmpty(position)) return;
        position = position.ToLowerInvariant();
        switch (position)
        {
            case "left":
                if (leftImage != null) leftImage.enabled = false;
                currentLeft = null;
                Debug.Log("CharacterManager: HideAt left");
                break;
            case "right":
                if (rightImage != null) rightImage.enabled = false;
                currentRight = null;
                Debug.Log("CharacterManager: HideAt right");
                break;
            case "center":
                if (centerImage != null) centerImage.enabled = false;
                currentCenter = null;
                Debug.Log("CharacterManager: HideAt center");
                break;
        }
    }
}