using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Spawns the general-population prisoners described by Resources/PrisonerRoster when the playthrough is chosen.
/// Self-bootstrapping: any scene with a <see cref="GameController"/> gets a population, no scene edits needed.
/// </summary>
public class PrisonerPopulation : MonoBehaviour
{
    public static PrisonerPopulation Instance { get; private set; }

    public IReadOnlyList<RuntimePrisoner> Prisoners => prisoners;
    public IReadOnlyList<Vector3> Hangouts => hangouts;

    private readonly List<RuntimePrisoner> prisoners = new List<RuntimePrisoner>();
    private readonly List<Vector3> hangouts = new List<Vector3>();
    private readonly List<Vector3> cells = new List<Vector3>();
    private PrisonerRoster roster;
    private GameController game;
    private System.Random random;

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
        if(Instance != null) return;
        GameController game = FindFirstObjectByType<GameController>();
        if(game == null) return;
        var roster = Resources.Load<PrisonerRoster>(PrisonerRoster.ResourcePath);
        if(roster == null || roster.count <= 0 || roster.bodies == null || roster.bodies.Length == 0) return;

        var population = new GameObject("Prisoner Population").AddComponent<PrisonerPopulation>();
        SceneManager.MoveGameObjectToScene(population.gameObject, game.gameObject.scene);
        population.roster = roster;
        population.game = game;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if(Instance == this) Instance = null;
        if(PlaythroughDirector.Instance != null) PlaythroughDirector.Instance.Selected -= OnSelected;
    }

    private void Start()
    {
        PlaythroughDirector director = PlaythroughDirector.Instance;
        if(director != null && !director.HasSelected)
        {
            director.Selected += OnSelected;
            return;
        }
        OnSelected(PlaythroughDirector.Current ?? PlayableCharacter.DC);
    }

    private void OnSelected(PlayableCharacter character)
    {
        if(PlaythroughDirector.Instance != null) PlaythroughDirector.Instance.Selected -= OnSelected;
        if(!roster.playthroughs.Includes(character)) return;
        Spawn();
    }

    /// <summary>A random standing spot near a random hangout, on the NavMesh.</summary>
    public bool TryGetHangoutSpot(out Vector3 spot)
    {
        spot = default;
        if(hangouts.Count == 0) return false;
        return TryScatter(hangouts[Random.Range(0, hangouts.Count)], roster.scatterRadius, out spot);
    }

    private void Spawn()
    {
        random = roster.seed != 0 ? new System.Random(roster.seed) : new System.Random();
        FindPlaces();
        if(hangouts.Count == 0)
        {
            Debug.LogWarning("[PrisonerPopulation] None of the roster's hangouts (" + string.Join(", ", roster.hangouts) + ") are on the NavMesh; no prisoners spawned.");
            return;
        }

        float targetHeight = roster.targetHeight > 0f ? roster.targetHeight : SceneCharacterHeight();
        var names = new List<string>(roster.names);
        for(int i = 0; i < roster.count; i++)
        {
            Vector3 hangout = hangouts[random.Next(hangouts.Count)];
            if(!TryScatter(hangout, roster.scatterRadius, out Vector3 spot)) spot = hangout;

            GameObject body = roster.bodies[random.Next(roster.bodies.Length)];
            if(body == null) continue;
            GameObject instance = Instantiate(body, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), transform);

            string displayName = names.Count > 0 ? Take(names) : "Prisoner " + (i + 1);
            instance.name = "Prisoner - " + displayName;
            Vector3 cell = cells.Count > 0 ? cells[i % cells.Count] : hangout;

            RuntimePrisoner prisoner = instance.AddComponent<RuntimePrisoner>();
            prisoner.Setup(this, roster, game, displayName, cell, targetHeight, random);
            prisoners.Add(prisoner);
        }

        //idle controllers / rig stabilizers for the new MakeHuman rigs (their own controller is kept)
        CharacterAnimationBootstrap.ApplyToLoadedScenes();
        Debug.Log("[PrisonerPopulation] Spawned " + prisoners.Count + " prisoner(s) across " + hangouts.Count + " hangout(s), " + cells.Count + " cell spot(s).");
    }

    /// <summary>
    /// Median world height of the MakeHuman characters already placed in the scene (Chico, OG, ...). Their models
    /// import at very different sizes and are scaled down by hand in the scene, so spawned bodies match these.
    /// 0 if there are none.
    /// </summary>
    private float SceneCharacterHeight()
    {
        var defaults = Resources.Load<CharacterAnimationDefaults>(CharacterAnimationDefaults.ResourcePath);
        string armatureName = defaults != null ? defaults.armatureName : "Game_engine";
        var heights = new List<float>();
        foreach(Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if(t.name != armatureName || t.parent == null || t.IsChildOf(transform)) continue;
            if(t.gameObject.scene != game.gameObject.scene) continue;
            Renderer[] renderers = t.parent.GetComponentsInChildren<Renderer>();
            if(renderers.Length == 0) continue;
            Bounds b = renderers[0].bounds;
            foreach(Renderer r in renderers) b.Encapsulate(r.bounds);
            if(b.size.y > 0.01f) heights.Add(b.size.y);
        }
        if(heights.Count == 0) return 0f;
        heights.Sort();
        return heights[heights.Count / 2];
    }

    private string Take(List<string> names)
    {
        int index = random.Next(names.Count);
        string picked = names[index];
        names.RemoveAt(index);
        return picked;
    }

    private void FindPlaces()
    {
        hangouts.Clear();
        cells.Clear();
        var wanted = new HashSet<string>(roster.hangouts);
        foreach(Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if(t.gameObject.scene != game.gameObject.scene) continue;
            if(wanted.Contains(t.name) && TryScatter(t.position, 0f, out Vector3 spot)) hangouts.Add(spot);
            else if(!string.IsNullOrEmpty(roster.cellNamePrefix) && t.name.StartsWith(roster.cellNamePrefix)
                && TryScatter(t.position, 0f, out Vector3 door)) cells.Add(door);
        }
    }

    private static bool TryScatter(Vector3 around, float radius, out Vector3 spot)
    {
        for(int attempt = 0; attempt < 6; attempt++)
        {
            Vector2 offset = radius > 0f ? Random.insideUnitCircle * radius : Vector2.zero;
            if(NavMesh.SamplePosition(around + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                spot = hit.position;
                return true;
            }
        }
        spot = around;
        return false;
    }
}
