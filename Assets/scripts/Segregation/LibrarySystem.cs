using System;
using System.Collections.Generic;
using PixelCrushers.DialogueSystem;
using UnityEngine;

/// <summary>
/// The daily book cart [design]: once a day, at a random moment, the cart comes by. The player picks one of a
/// few titles (Go) or keeps what they have (Stay); the offer times out. At most 3 books are held. About one day
/// a week has no library (lockdown, short staff), never two days in a row.
/// Runs in every playthrough on its own "Book Cart" object. In Riley's playthrough the books live in Riley's
/// property box (sharing slots with commissary items); otherwise they're kept in <see cref="heldBooks"/>.
/// </summary>
public class LibrarySystem : SegDayListener
{
    [Tooltip("Left empty, Riley's state is found once Riley's segregation systems are active.")]
    [SerializeField] private RileySegState riley;
    [Tooltip("Books held when there's no RileySegState (any playthrough other than Riley's).")]
    [SerializeField] private List<string> heldBooks = new List<string>();

    [Header("Books [design]")]
    [SerializeField] private string[] titles =
    {
        //readable: these match Resources/Books/catalog.json titles exactly, so they open in the book reader
        "The Count of Monte Cristo",
        "The Call of the Wild",
        "Moby-Dick",
        "The Arabian Nights",
        "Frankenstein",
        "Narrative of the Life of Frederick Douglass",
        "The Ballad of Reading Gaol",
        "De Profundis",
        "The Adventures of Sherlock Holmes",
        "Treasure Island",
        "The Odyssey",
        "Meditations",
        "Walden",
        "The Time Machine",
        "The Souls of Black Folk",
        "Pride and Prejudice",
        //flavor only (no text in the catalog)
        "Of Mice and Men",
        "The Old Man and the Sea",
        "Man's Search for Meaning",
        "The Autobiography of Malcolm X",
        "Into the Wild",
        "GED Prep: Math",
        "GED Prep: Reading & Writing",
        "Know Your Rights (Prisoner Handbook)",
        "Westerns Omnibus",
        "Word Search Puzzles, Vol. 2",
        "Birds of Alaska",
        "Basic Drawing",
        "A Wrinkle in Time",
    };
    [SerializeField] private int maxBooksHeld = 3;
    [SerializeField] private int titlesOffered = 3;

    [Header("Timing")]
    [Tooltip("The cart comes at a random point in this part of the day (0 = day start, 1 = day end).")]
    [Range(0f, 1f)] [SerializeField] private float earliestInDay = 0.15f;
    [Range(0f, 1f)] [SerializeField] private float latestInDay = 0.7f;
    [Tooltip("Seconds of play time before the cart moves on and Riley keeps their current book.")]
    [SerializeField] private float promptTimeoutSeconds = 30f;

    [Header("No-library days")]
    [Tooltip("Pick one no-library day per week, never two in a row.")]
    [SerializeField] private bool scheduleNoLibraryDays = true;
    [Tooltip("No cart while GameController.isLockdown is set.")]
    [SerializeField] private bool skipDuringLockdown = true;
    [Tooltip("No cart while the Dialogue System variable 'bookBan' is true.")]
    [SerializeField] private bool skipDuringBookBan = true;

    [Header("Testing")]
    [Tooltip("0 = different every run. Any other value replays the same rolls.")]
    [SerializeField] private int randomSeed;
    [Tooltip("Bring the cart as soon as each day starts, ignoring no-library days. Turn off for real play.")]
    [SerializeField] private bool arriveImmediately;

    private readonly HashSet<int> noLibraryDays = new HashSet<int>();
    private System.Random rng;
    private float cartArrivesAt = float.PositiveInfinity;
    private float promptDeadline;
    private string[] offer = new string[0];

    /// <summary>Raised when the cart arrives, with the titles on offer.</summary>
    public event Action<string[]> PromptOpened;
    /// <summary>Raised when the player picks, stays, or the cart moves on.</summary>
    public event Action PromptClosed;
    /// <summary>Raised with each line the cart has for the player ("You take Moby-Dick."). BookCartText shows it.</summary>
    public event Action<string> Message;

    public bool IsPromptOpen { get; private set; }
    public IReadOnlyList<string> Offer => offer;
    public float SecondsLeft => IsPromptOpen ? Mathf.Max(0f, promptDeadline - Time.time) : 0f;

    /// <summary>Riley's state, or null outside Riley's playthrough. Looked up lazily: Riley's systems are
    /// switched on only after the character select, well after this component wakes up.</summary>
    public RileySegState Riley
    {
        get
        {
            if(riley == null) riley = FindFirstObjectByType<RileySegState>();
            return riley;
        }
    }

    /// <summary>The books the player has right now.</summary>
    public IReadOnlyList<string> HeldBooks => Riley != null ? Riley.books : heldBooks;
    public bool IsAtBookLimit => HeldBooks.Count >= maxBooksHeld;
    /// <summary>The book that goes back on the cart if the player takes a new one while at the limit.</summary>
    public string BookToReturn => IsAtBookLimit && HeldBooks.Count > 0 ? HeldBooks[0] : null;
    public bool IsNoLibraryDay(int day) => noLibraryDays.Contains(day);

    void Awake()
    {
        rng = randomSeed != 0 ? new System.Random(randomSeed) : new System.Random();
        if(scheduleNoLibraryDays) PlanNoLibraryDays();
    }

    void Update()
    {
        if(!IsPromptOpen && Time.time >= cartArrivesAt)
        {
            cartArrivesAt = float.PositiveInfinity;
            CartArrives();
        }
        else if(IsPromptOpen && Time.time >= promptDeadline)
        {
            ClosePrompt("The cart moves on. You keep what you have.");
        }
    }

    // ---------- Player choices ----------

    /// <summary>Go: take the title at <paramref name="index"/> in <see cref="Offer"/>.</summary>
    public void Go(int index)
    {
        if(!IsPromptOpen || index < 0 || index >= offer.Length) return;
        string title = offer[index];

        string returned = BookToReturn;
        RileySegState rileyState = Riley;
        if(returned == null && rileyState != null && rileyState.FreeSlots <= 0)
        {
            Say("Your property box is full. Make room before taking a book.");
            return;
        }
        if(rileyState != null)
        {
            if(returned != null) rileyState.RemoveBook(returned);
            rileyState.AddBook(title);
        }
        else
        {
            if(returned != null) heldBooks.Remove(returned);
            heldBooks.Add(title);
        }

        ClosePrompt(returned != null
            ? "You hand back " + returned + " and take " + title + "."
            : "You take " + title + ".");
    }

    /// <summary>Stay: keep the current book(s).</summary>
    public void Stay()
    {
        if(IsPromptOpen) ClosePrompt("You wave the cart on.");
    }

    /// <summary>Brings the cart right now (testing, or a scripted visit).</summary>
    [ContextMenu("Bring Cart Now")]
    public void BringCartNow()
    {
        if(!IsPromptOpen) CartArrives();
    }

    // ---------- Day processing ----------

    protected override void OnDayStarted(int day)
    {
        //the cart never carries over into the next day
        if(IsPromptOpen) ClosePrompt(null);
        cartArrivesAt = float.PositiveInfinity;

        if(day > SegCalendar.TotalDays) return;
        if(arriveImmediately)
        {
            cartArrivesAt = Time.time;
            return;
        }
        if(noLibraryDays.Contains(day))
        {
            Say("No library today. Short staff.");
            return;
        }

        float dayLength = game.end - game.DayStartTime;
        float fraction = Mathf.Lerp(earliestInDay, Mathf.Max(earliestInDay, latestInDay), (float)rng.NextDouble());
        cartArrivesAt = game.DayStartTime + dayLength * fraction;
    }

    private void CartArrives()
    {
        if(skipDuringLockdown && game != null && game.isLockdown)
        {
            Say("No library today. The unit is on lockdown.");
            return;
        }
        if(skipDuringBookBan && DialogueLua.GetVariable("bookBan").asBool)
        {
            Say("The book cart doesn't come. There's a book ban.");
            return;
        }

        offer = PickOffer();
        if(offer.Length == 0) return;

        IsPromptOpen = true;
        promptDeadline = Time.time + promptTimeoutSeconds;
        Say("An officer pushes the book cart up to your door.");
        PromptOpened?.Invoke(offer);
    }

    private void ClosePrompt(string message)
    {
        IsPromptOpen = false;
        if(message != null) Say(message);
        PromptClosed?.Invoke();
    }

    private void Say(string message)
    {
        Debug.Log("[BookCart] " + message);
        Message?.Invoke(message);
    }

    private string[] PickOffer()
    {
        var pool = new List<string>();
        IReadOnlyList<string> held = HeldBooks;
        foreach(string title in titles)
        {
            bool alreadyHeld = false;
            for(int i = 0; i < held.Count && !alreadyHeld; i++) alreadyHeld = held[i] == title;
            if(!alreadyHeld) pool.Add(title);
        }
        //partial Fisher-Yates: the first n entries end up a random sample
        int count = Mathf.Min(titlesOffered, pool.Count);
        for(int i = 0; i < count; i++)
        {
            int j = rng.Next(i, pool.Count);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        return pool.GetRange(0, count).ToArray();
    }

    //one missed day per 7-day week; the last partial week (days 29-30) only sometimes gets one
    private void PlanNoLibraryDays()
    {
        noLibraryDays.Clear();
        int previous = -10;
        for(int weekStart = 1; weekStart <= SegCalendar.TotalDays; weekStart += 7)
        {
            int length = Mathf.Min(7, SegCalendar.TotalDays - weekStart + 1);
            if(length < 7 && rng.NextDouble() > length / 7.0) continue;

            int day;
            do
            {
                day = weekStart + rng.Next(length);
            }
            while(day - previous <= 1);
            noLibraryDays.Add(day);
            previous = day;
        }
    }
}
