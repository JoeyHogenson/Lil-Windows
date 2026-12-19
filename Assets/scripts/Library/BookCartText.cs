using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Shows the book cart on a plain TextMeshPro text: the titles on offer with a countdown while the cart waits,
/// then the result ("You take Moby-Dick.") for a few seconds. Press 1-3 to take a book, 0 to wave the cart on.
/// </summary>
public class BookCartText : MonoBehaviour
{
    [Tooltip("Left empty, the scene's LibrarySystem is found automatically.")]
    [SerializeField] private LibrarySystem library;
    [Tooltip("The text the cart writes to. Its GameObject is hidden whenever there's nothing to show.")]
    [SerializeField] private TextMeshProUGUI text;
    [SerializeField] private float messageSeconds = 4f;

    private float hideAt;

    void Awake()
    {
        if(library == null) library = FindFirstObjectByType<LibrarySystem>();
        if(text == null) Debug.LogWarning("[BookCartText] No text assigned; the book cart won't show on screen.");
        else text.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        if(library != null) library.Message += ShowMessage;
    }

    void OnDisable()
    {
        if(library != null) library.Message -= ShowMessage;
    }

    void Update()
    {
        if(library == null || text == null) return;

        if(library.IsPromptOpen)
        {
            ReadKeys();
            //picking a book can close the prompt this frame; its message is already showing
            if(library.IsPromptOpen) ShowOffer();
        }
        else if(text.gameObject.activeSelf && Time.time >= hideAt)
        {
            text.gameObject.SetActive(false);
        }
    }

    private void ReadKeys()
    {
        Keyboard keyboard = Keyboard.current;
        if(keyboard == null) return;

        if(keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame)
        {
            library.Stay();
            return;
        }
        Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
        Key[] numpad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5 };
        for(int i = 0; i < library.Offer.Count && i < digits.Length; i++)
        {
            if(keyboard[digits[i]].wasPressedThisFrame || keyboard[numpad[i]].wasPressedThisFrame)
            {
                library.Go(i);
                return;
            }
        }
    }

    private void ShowOffer()
    {
        var lines = new System.Text.StringBuilder();
        lines.AppendLine("The book cart is at your door.");
        for(int i = 0; i < library.Offer.Count; i++)
        {
            lines.AppendLine("[" + (i + 1) + "] " + library.Offer[i]);
        }
        lines.AppendLine("[0] Keep what you have");

        var held = library.HeldBooks;
        lines.AppendLine(held.Count == 0 ? "You have no books." : "You have: " + string.Join(", ", held));
        string returned = library.BookToReturn;
        if(returned != null) lines.AppendLine("Taking one returns " + returned + ".");
        lines.Append("The officer waits... " + Mathf.CeilToInt(library.SecondsLeft) + "s");

        text.text = lines.ToString();
        text.gameObject.SetActive(true);
    }

    private void ShowMessage(string message)
    {
        if(text == null) return;
        text.text = message;
        text.gameObject.SetActive(true);
        hideAt = Time.time + messageSeconds;
    }
}
