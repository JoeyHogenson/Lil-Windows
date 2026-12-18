using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Key prompts ("[E] to open") in the dialogue box style (<see cref="PixelUIStyle"/>): a grey pixel panel with an
/// inset key cap and live white text, instead of text baked into a bitmap.
///
/// Any UI Image still showing one of the old baked-text sprites (openButton / closeButton / talkButton) is
/// converted when a scene loads, so every scene that uses them picks this up with no scene edits.
/// "Lil Windows/UI/Convert Baked-Text Prompts In Open Scenes" does the same in the editor so the result can be
/// saved and the text edited in the Inspector. Converted prompts are skipped.
/// </summary>
[DisallowMultipleComponent]
public class KeyPrompt : MonoBehaviour
{
    /// <summary>Old baked-text sprite (texture name) -> the action text it showed after the key.</summary>
    public static readonly Dictionary<string, string> BakedTextSprites = new Dictionary<string, string>
    {
        { "openButton", "to open" },
        { "closeButton", "to close" },
        { "talkButton", "to talk" },
    };

    //the old art showed at 100 x 54 inside its 100 x 100 preserve-aspect rect; keep that footprint
    private static readonly Vector2 PromptSize = new Vector2(100f, 54f);
    private const float Padding = 0.08f; //of the height, around the key cap

    [SerializeField] private string key = "E";
    [SerializeField] private string action = "to open";
    [SerializeField] private TextMeshProUGUI keyLabel;
    [SerializeField] private TextMeshProUGUI actionLabel;

    public string Key
    {
        get => key;
        set { key = value; Refresh(); }
    }

    public string Action
    {
        get => action;
        set { action = value; Refresh(); }
    }

    private void OnValidate()
    {
        Refresh();
    }

    private void Refresh()
    {
        if(keyLabel != null) keyLabel.text = key;
        if(actionLabel != null) actionLabel.text = action;
    }

    // ---------- conversion ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        ConvertAllInLoadedScenes();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ConvertAllInLoadedScenes();
    }

    /// <summary>Converts every old baked-text prompt Image in the loaded scenes. Returns how many were converted.</summary>
    public static int ConvertAllInLoadedScenes()
    {
        int converted = 0;
        foreach(Image image in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if(TryGetAction(image, out string actionText) && Convert(image, actionText) != null) converted++;
        }
        return converted;
    }

    public static bool TryGetAction(Image image, out string actionText)
    {
        actionText = null;
        if(image == null || image.sprite == null || image.GetComponent<KeyPrompt>() != null) return false;
        string name = image.sprite.texture != null ? image.sprite.texture.name : image.sprite.name;
        return BakedTextSprites.TryGetValue(name, out actionText);
    }

    /// <summary>Restyles <paramref name="image"/> as a dialogue-style prompt reading "[key] action".</summary>
    public static KeyPrompt Convert(Image image, string actionText, string keyText = "E")
    {
        image.rectTransform.sizeDelta = PromptSize;
        PixelUIStyle.Apply(image, PixelBox.Panel, SegUIKit.Paper);

        //square key cap on the left, the action text filling the rest
        float pad = PromptSize.y * Padding;
        float cap = PromptSize.y - pad * 2f;
        RectTransform keyCap = Child("Key", image.transform);
        keyCap.anchorMin = keyCap.anchorMax = keyCap.pivot = new Vector2(0f, 0.5f);
        keyCap.sizeDelta = new Vector2(cap, cap);
        keyCap.anchoredPosition = new Vector2(pad * 1.5f, 0f);
        Image capImage = keyCap.gameObject.AddComponent<Image>();
        PixelUIStyle.Apply(capImage, PixelBox.Inset, SegUIKit.ButtonColor);
        capImage.raycastTarget = false;

        TextMeshProUGUI keyLabel = Label("Label", keyCap, keyText, TextAlignmentOptions.Center);
        keyLabel.rectTransform.offsetMin = new Vector2(pad * 0.5f, pad * 0.5f);
        keyLabel.rectTransform.offsetMax = new Vector2(-pad * 0.5f, -pad * 0.5f);

        TextMeshProUGUI actionLabel = Label("Action", image.transform, actionText, TextAlignmentOptions.Left);
        actionLabel.rectTransform.offsetMin = new Vector2(pad * 2.5f + cap, pad);
        actionLabel.rectTransform.offsetMax = new Vector2(-pad * 1.5f, -pad);

        KeyPrompt prompt = image.gameObject.AddComponent<KeyPrompt>();
        prompt.key = keyText;
        prompt.action = actionText;
        prompt.keyLabel = keyLabel;
        prompt.actionLabel = actionLabel;
        return prompt;
    }

    private static RectTransform Child(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, TextAlignmentOptions alignment)
    {
        //SegUIKit's label: white-face material so the white dialogue text color shows
        TextMeshProUGUI label = SegUIKit.Label(parent, text, 24f, SegUIKit.Ink, FontStyles.Normal, alignment);
        label.name = name;
        label.gameObject.layer = parent.gameObject.layer;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMin = 4f;
        label.fontSizeMax = 60f;
        return label;
    }
}
