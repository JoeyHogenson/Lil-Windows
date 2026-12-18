using UnityEngine;

/// <summary>
/// Everything <see cref="PrisonerPopulation"/> needs to generate the general-population prisoners at runtime:
/// which MakeHuman bodies to use, skins, uniform colors, names, how many, and where they hang out.
/// Lives at Resources/PrisonerRoster so the population can find it without a scene reference.
/// </summary>
[CreateAssetMenu(menuName = "Lil Windows/Prisoner Roster", fileName = "PrisonerRoster")]
public class PrisonerRoster : ScriptableObject
{
    public const string ResourcePath = "PrisonerRoster";

    [Header("Population")]
    [Tooltip("Prisoners spawned when a playthrough that includes them starts.")]
    [Min(0)] public int count = 8;
    [Tooltip("Playthroughs that see the general-population prisoners. Riley is in segregation, so DC only by default.")]
    public PlayableCharacterMask playthroughs = PlayableCharacterMask.DC;
    [Tooltip("Seed for names/looks; 0 = different every run.")]
    public int seed;

    [Header("Bodies")]
    [Tooltip("Humanoid MakeHuman models (Game_engine armature). One is picked per prisoner.")]
    public GameObject[] bodies = new GameObject[0];
    [Tooltip("Swapped onto materials whose texture/material name looks like skin (MakeHuman *_skinned_* / skin).")]
    public Texture2D[] skinTextures = new Texture2D[0];
    [Tooltip("Multiplied onto clothing materials (anything that isn't skin, eyes, hair or teeth).")]
    public Color[] uniformColors =
    {
        new Color(0.93f, 0.47f, 0.16f), //orange
        new Color(0.86f, 0.52f, 0.24f),
        new Color(0.72f, 0.66f, 0.5f),  //khaki
        new Color(0.55f, 0.6f, 0.52f),  //faded green
    };
    [Tooltip("World height of a prisoner. 0 = match the median height of the characters already in the scene.")]
    [Min(0f)] public float targetHeight;
    [Tooltip("Random spread around the target height.")]
    public Vector2 heightScale = new Vector2(0.94f, 1.06f);
    public RuntimeAnimatorController locomotion;

    [Header("Identity")]
    public string[] names =
    {
        "Marcus", "Dante", "Ray", "Tommy", "Luis", "Andre", "Pete", "Jamal", "Hector", "Gus", "Eli", "Darnell",
        "Manny", "Cole", "Victor", "Sam", "Rudy", "Terrell", "Joe", "Big Mike",
    };
    [Tooltip("Dialogue System conversation started when the player uses a prisoner.")]
    public string conversation = "Prisoner Small Talk";

    [Header("Places (scene object names)")]
    [Tooltip("Where prisoners spawn and wander between. Names are matched against the loaded scene; missing ones are skipped.")]
    public string[] hangouts = { "Tables", "Table (1)", "Table (2)", "Table (3)", "Phone", "Jail TV", "Mailboxes", "Shelves", "Gen Pop Left", "Gen Pop right" };
    [Tooltip("Prisoners stand at these during count and lockdown (each prisoner is assigned one).")]
    public string cellNamePrefix = "Jail Cell Door";
    [Tooltip("How far around a place a prisoner may stand.")]
    public float scatterRadius = 2.5f;
    public Vector2 lingerSeconds = new Vector2(8f, 25f);
    public float walkSpeed = 1.1f;
}
