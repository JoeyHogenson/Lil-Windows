using System.Collections;
using System.Collections.Generic;
using PixelCrushers.DialogueSystem;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Glue between the day clock and the Outlines doc's scripted beats, self-bootstrapped in any scene with a
/// <see cref="GameController"/>:
/// - Lua clock: Variable["weekday"] ("Sunday".."Saturday"), ["hour"] (6-22) and ["day"], for conversation
///   conditions (DC Cellie Convo branches on them).
/// - DC: Time Script messages (doc "Time Script 9.15", revised), and the first mail-call scene on the first Mail.
/// - DC: from day 2, the chow-line run-in with Marcus after the noon count (once Chico has been met).
/// - Riley: the intake (Martinez + PREA notice + segregation notice) on day 1, then the vent etching, then the
///   voices through the vent (truth or dare).
/// - Newcomer (playthrough 1): the booking opening is started by PlaythroughDirector; this adds the handbook prompt.
/// Beats only start when no other conversation is running.
/// </summary>
public class StoryRuntime : MonoBehaviour
{
    public const string RileyIntake = "Riley Intake";
    public const string RileyEtching = "Riley Vent Etching";
    public const string DcFirstMail = "DC First Mail";
    public const string RileyVent = "Vent Conversation";
    public const string DcChowLine = "Chow Line Dialogue";
    public const string NewcomerOpening = "College Playthrough Opening Sequence";

    [Tooltip("Real seconds after the intake ends before Riley notices the vent etching.")]
    public float etchingDelay = 45f;
    [Tooltip("Real seconds after the etching before the voices through the vent start.")]
    public float ventDelay = 40f;
    [Tooltip("In-game hours (24h) when DC's chow-line scene can start, from day 2.")]
    public Vector2 chowHours = new Vector2(12.25f, 14f);
    [Tooltip("Real seconds a time message stays up.")]
    public float messageSeconds = 7f;

    //doc "Time Script 9.15" (revised scaffold). Beats that need rooms/systems not in the game yet are left out.
    private static readonly Dictionary<System.DayOfWeek, string> MorningMessages = new Dictionary<System.DayOfWeek, string>
    {
        { System.DayOfWeek.Sunday, "Sunday. Chapel service starts at 9am. You don't hear the bells." },
        { System.DayOfWeek.Monday, "Monday. Federal holiday - no regular programs. RFI forms are available." },
        { System.DayOfWeek.Tuesday, "Tuesday. Education room, 10:30am, after breakfast and count - if your RFI comes back." },
        { System.DayOfWeek.Wednesday, "Wednesday. No programs today. Yard time, 4-6pm." },
        { System.DayOfWeek.Thursday, "Thursday. Another chance at education or visiting. You choose." },
        { System.DayOfWeek.Friday, "Friday. Commissary is open before the 2pm count." },
        { System.DayOfWeek.Saturday, "Saturday. Visiting day, 2pm-4pm." },
    };
    private static readonly Dictionary<System.DayOfWeek, string> EveningMessages = new Dictionary<System.DayOfWeek, string>
    {
        { System.DayOfWeek.Sunday, "Back in your cell. The day ends." },
        { System.DayOfWeek.Wednesday, "Still waiting for the dictionary." },
        { System.DayOfWeek.Thursday, "The dictionary still hasn't arrived. But you're learning the system. Learning who has access to what." },
        { System.DayOfWeek.Saturday, "Saturday evening. The week is over. You know more about the system. You know education has no ASL. "
            + "You know the gates control who enters, the doors control where you go, and time is what you navigate through all of it." },
    };
    private const float EveningHour = 18f;

    private GameController game;
    private PlayableCharacter? character;
    private int eveningShownForDay = -1;
    private bool mailSeen;
    private readonly Queue<string> pendingConversations = new Queue<string>();
    private RectTransform messageRoot;
    private TextMeshProUGUI messageText;
    private Coroutine messageRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        TryCreate();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate();
    }

    private static void TryCreate()
    {
        GameController game = FindFirstObjectByType<GameController>();
        if(game == null || game.GetComponent<StoryRuntime>() != null) return;
        game.gameObject.AddComponent<StoryRuntime>();
    }

    private void Awake()
    {
        game = GetComponent<GameController>();
        LilMoments.RegisterLua();
    }

    private void OnEnable()
    {
        game.DayStarted += OnDayStarted;
        game.ActivityStarted += OnActivityStarted;
        if(PlaythroughDirector.Instance != null) PlaythroughDirector.Instance.Selected += OnSelected;
        if(DialogueManager.hasInstance) DialogueManager.instance.conversationEnded += OnConversationEnded;
    }

    private void OnDisable()
    {
        game.DayStarted -= OnDayStarted;
        game.ActivityStarted -= OnActivityStarted;
        if(PlaythroughDirector.Instance != null) PlaythroughDirector.Instance.Selected -= OnSelected;
        if(DialogueManager.hasInstance) DialogueManager.instance.conversationEnded -= OnConversationEnded;
    }

    private void Start()
    {
        if(PlaythroughDirector.Current.HasValue) OnSelected(PlaythroughDirector.Current.Value);
        else if(PlaythroughDirector.Instance == null) OnSelected(PlayableCharacter.DC);
        StartCoroutine(ClockLoop());
    }

    private void OnSelected(PlayableCharacter selected)
    {
        if(character.HasValue) return;
        character = selected;
        if(selected == PlayableCharacter.Riley && !LuaBool("rileyIntakeDone")) Queue(RileyIntake);
    }

    private void OnDayStarted(int day)
    {
        PushClock();
        if(character == PlayableCharacter.DC && MorningMessages.TryGetValue(game.GetDayOfWeek(), out string message))
        {
            ShowMessage(message);
        }
    }

    private void OnActivityStarted(string activity)
    {
        if(activity == "Mail" && character == PlayableCharacter.DC && !mailSeen && !LuaBool("dcMailRefused"))
        {
            mailSeen = true;
            Queue(DcFirstMail);
        }
    }

    private void OnConversationEnded(Transform actor)
    {
        string ended = DialogueManager.lastConversationEnded;
        if(ended == RileyIntake && !LuaBool("rileyEtchingSeen"))
        {
            StartCoroutine(After(etchingDelay, () => Queue(RileyEtching)));
        }
        else if(ended == RileyEtching && !LuaBool("ventTalked"))
        {
            StartCoroutine(After(ventDelay, () => { if(!LuaBool("ventTalked")) Queue(RileyVent); }));
        }
        else if(ended == NewcomerOpening)
        {
            ShowMessage("There is a handbook on the bunk.");
        }
    }

    private IEnumerator ClockLoop()
    {
        var wait = new WaitForSeconds(0.5f);
        while(true)
        {
            PushClock();
            if(character == PlayableCharacter.DC && game.IsDayStarted && game.CurrentHour >= EveningHour
                && eveningShownForDay != game.dayCount)
            {
                eveningShownForDay = game.dayCount;
                if(EveningMessages.TryGetValue(game.GetDayOfWeek(), out string message)) ShowMessage(message);
            }
            if(character == PlayableCharacter.DC && game.IsDayStarted && game.dayCount >= 2
                && game.CurrentHour >= chowHours.x && game.CurrentHour < chowHours.y
                && LuaBool("metChico") && !LuaBool("chowLineDone") && !game.isLockdown)
            {
                //the conversation's first line sets chowLineDone; this keeps it from queueing twice meanwhile
                DialogueLua.SetVariable("chowLineDone", true);
                Queue(DcChowLine);
            }
            if(pendingConversations.Count > 0 && DialogueManager.hasInstance && !DialogueManager.isConversationActive
                && !PlaythroughDirector.IsChoosing)
            {
                StartStory(pendingConversations.Dequeue());
            }
            yield return wait;
        }
    }

    private void PushClock()
    {
        if(!DialogueManager.hasInstance) return;
        DialogueLua.SetVariable("weekday", game.GetDayOfWeek().ToString());
        DialogueLua.SetVariable("hour", Mathf.FloorToInt(game.CurrentHour));
        DialogueLua.SetVariable("day", game.dayCount);
    }

    private void Queue(string conversation)
    {
        if(!pendingConversations.Contains(conversation)) pendingConversations.Enqueue(conversation);
    }

    private static void StartStory(string conversation)
    {
        if(DialogueManager.masterDatabase == null || DialogueManager.masterDatabase.GetConversation(conversation) == null)
        {
            Debug.LogWarning("[StoryRuntime] Conversation '" + conversation + "' isn't in the dialogue database.");
            return;
        }
        GameObject player = GameObject.FindWithTag("Player");
        DialogueManager.StartConversation(conversation, player != null ? player.transform : null);
    }

    private static bool LuaBool(string variable)
    {
        return DialogueManager.hasInstance && DialogueLua.GetVariable(variable).asBool;
    }

    private static IEnumerator After(float seconds, System.Action action)
    {
        yield return new WaitForSeconds(seconds);
        action();
    }

    // ---------- time message (comic box, top of screen) ----------

    public void ShowMessage(string message)
    {
        if(messageRoot == null) BuildMessageUI();
        if(messageRoutine != null) StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(ShowMessageRoutine(message));
    }

    private IEnumerator ShowMessageRoutine(string message)
    {
        messageText.text = message;
        messageRoot.gameObject.SetActive(true);
        yield return new WaitForSeconds(messageSeconds);
        messageRoot.gameObject.SetActive(false);
        messageRoutine = null;
    }

    private void BuildMessageUI()
    {
        Canvas canvas = SegUIKit.CreateCanvas("Time Message Canvas", 150);
        canvas.transform.SetParent(transform, false);
        messageRoot = SegUIKit.Rect("Time Message", canvas.transform);
        messageRoot.anchorMin = messageRoot.anchorMax = new Vector2(0.5f, 1f);
        messageRoot.pivot = new Vector2(0.5f, 1f);
        messageRoot.anchoredPosition = new Vector2(0f, -24f);
        messageRoot.sizeDelta = new Vector2(820f, 96f);

        //dialogue box look
        Image image = SegUIKit.Box(messageRoot.gameObject, PixelBox.Panel, SegUIKit.Paper);
        image.raycastTarget = false;

        messageText = SegUIKit.Label(messageRoot, "", 24f, SegUIKit.Ink, FontStyles.Normal, TextAlignmentOptions.Center);
        SegUIKit.Stretch(messageText.rectTransform, 0f);
        messageText.rectTransform.offsetMin = new Vector2(20f, 12f);
        messageText.rectTransform.offsetMax = new Vector2(-20f, -12f);
        messageText.enableAutoSizing = true;
        messageText.fontSizeMin = 14f;
        messageText.fontSizeMax = 24f;
        messageRoot.gameObject.SetActive(false);
    }
}
