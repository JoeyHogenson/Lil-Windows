using System.Collections.Generic;
using PixelCrushers.DialogueSystem;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// One generated general-population prisoner: random look and name, wanders between hangouts on the NavMesh,
/// stands at their cell door for count and lockdown, stops and faces you while talking ("Prisoner Small Talk").
/// Added and set up by <see cref="PrisonerPopulation"/>.
/// </summary>
public class RuntimePrisoner : MonoBehaviour
{
    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTex = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    //material/texture names that aren't clothing, so they keep their color
    private static readonly string[] Untinted = { "eye", "brow", "lash", "teeth", "tongue", "hair", "ponytail", "braid", "short0" };

    public string DisplayName { get; private set; }

    private PrisonerPopulation population;
    private PrisonerRoster roster;
    private GameController game;
    private NavMeshAgent agent;
    private Animator animator;
    private Vector3 cellSpot;
    private float lingerUntil;
    private float inCellUntil;
    private bool talking;
    private Transform talkingTo;

    public void Setup(PrisonerPopulation population, PrisonerRoster roster, GameController game, string displayName,
        Vector3 cellSpot, float targetHeight, System.Random random)
    {
        this.population = population;
        this.roster = roster;
        this.game = game;
        this.cellSpot = cellSpot;
        DisplayName = displayName;

        FitHeight(targetHeight, random);
        Restyle(random);
        Bounds bounds = BodyBounds();
        float height = Mathf.Max(1f, bounds.size.y);

        animator = GetComponentInChildren<Animator>();
        if(animator != null)
        {
            animator.applyRootMotion = false;
            if(roster.locomotion != null) animator.runtimeAnimatorController = roster.locomotion;
        }

        var capsule = gameObject.AddComponent<CapsuleCollider>();
        capsule.height = height;
        capsule.radius = Mathf.Clamp(height * 0.17f, 0.2f, 0.45f);
        capsule.center = new Vector3(0f, height * 0.5f, 0f);

        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.height = height;
        agent.radius = capsule.radius;
        agent.speed = roster.walkSpeed * Mathf.Lerp(0.85f, 1.15f, (float)random.NextDouble());
        agent.angularSpeed = 240f;
        agent.acceleration = 6f;
        agent.stoppingDistance = 0.4f;
        agent.avoidancePriority = 30 + random.Next(40);
        agent.autoBraking = true;

        var usable = gameObject.AddComponent<PixelCrushers.DialogueSystem.Wrappers.Usable>();
        usable.overrideName = displayName;
        usable.maxUseDistance = 15f;

        var actor = gameObject.AddComponent<PixelCrushers.DialogueSystem.Wrappers.DialogueActor>();
        actor.actor = displayName;

        var trigger = gameObject.AddComponent<PixelCrushers.DialogueSystem.Wrappers.DialogueSystemTrigger>();
        trigger.trigger = DialogueSystemTriggerEvent.OnUse;
        trigger.conversation = roster.conversation;
        trigger.conversationConversant = transform;

        lingerUntil = Time.time + Random.Range(0f, roster.lingerSeconds.y);
        if(game != null) game.ActivityStarted += OnActivityStarted;
    }

    private void OnDestroy()
    {
        if(game != null) game.ActivityStarted -= OnActivityStarted;
    }

    private void OnActivityStarted(string activity)
    {
        //count holds everyone at their door for about an in-game hour
        if(activity == "Count") inCellUntil = Time.time + (game != null ? game.SecondsPerHour : 60f);
    }

    // Dialogue System sends these to the conversation's participants
    private void OnConversationStart(Transform other)
    {
        talking = true;
        talkingTo = other;
    }

    private void OnConversationEnd(Transform other)
    {
        talking = false;
        talkingTo = null;
        lingerUntil = Time.time + 3f;
    }

    private void Update()
    {
        if(agent == null || !agent.isOnNavMesh) return;

        if(talking)
        {
            agent.isStopped = true;
            if(talkingTo != null)
            {
                Vector3 look = talkingTo.position - transform.position;
                look.y = 0f;
                if(look.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 360f * Time.deltaTime);
            }
        }
        else
        {
            agent.isStopped = false;
            bool confined = (game != null && game.isLockdown) || Time.time < inCellUntil;
            if(confined)
            {
                if((agent.destination - cellSpot).sqrMagnitude > 0.25f) agent.SetDestination(cellSpot);
            }
            else if(Arrived() && Time.time >= lingerUntil)
            {
                if(population != null && population.TryGetHangoutSpot(out Vector3 spot)) agent.SetDestination(spot);
                lingerUntil = Time.time + Random.Range(roster.lingerSeconds.x, roster.lingerSeconds.y);
            }
            else if(!Arrived())
            {
                //keep lingering from the moment they get there, not from when they set off
                lingerUntil = Mathf.Max(lingerUntil, Time.time + roster.lingerSeconds.x);
            }
        }

        if(animator != null) animator.SetFloat(SpeedParam, agent.isStopped ? 0f : agent.velocity.magnitude);
    }

    private bool Arrived()
    {
        return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f;
    }

    // ---------- look ----------

    /// <summary>Scales the body to <paramref name="targetHeight"/> (world units) with the roster's random spread.</summary>
    private void FitHeight(float targetHeight, System.Random random)
    {
        float spread = Mathf.Lerp(roster.heightScale.x, roster.heightScale.y, (float)random.NextDouble());
        float natural = 0f;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if(renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;
            foreach(Renderer r in renderers) b.Encapsulate(r.bounds);
            natural = b.size.y;
        }
        float fit = targetHeight > 0f && natural > 0.01f ? targetHeight / natural : 1f;
        transform.localScale = transform.localScale * (fit * spread);
    }

    private void Restyle(System.Random random)
    {
        Texture2D skin = roster.skinTextures != null && roster.skinTextures.Length > 0
            ? roster.skinTextures[random.Next(roster.skinTextures.Length)] : null;
        Color uniform = roster.uniformColors != null && roster.uniformColors.Length > 0
            ? roster.uniformColors[random.Next(roster.uniformColors.Length)] : Color.white;

        foreach(Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.materials; //instances, so the shared model materials stay untouched
            foreach(Material material in materials)
            {
                if(material == null) continue;
                string texName = MainTexture(material) != null ? MainTexture(material).name.ToLowerInvariant() : "";
                string matName = material.name.ToLowerInvariant();
                if(IsSkin(matName, texName))
                {
                    if(skin != null) SetMainTexture(material, skin);
                }
                else if(!Contains(matName, Untinted) && !Contains(texName, Untinted))
                {
                    SetColor(material, uniform);
                }
            }
            renderer.materials = materials;
        }
    }

    private static bool IsSkin(string matName, string texName)
    {
        return matName.Contains("skin") || texName.Contains("skinned") || texName.Contains("skin")
            || matName.Contains("body") && !matName.Contains("suit");
    }

    private static bool Contains(string value, IEnumerable<string> parts)
    {
        foreach(string part in parts) if(value.Contains(part)) return true;
        return false;
    }

    private static Texture MainTexture(Material m)
    {
        if(m.HasProperty(BaseMap)) return m.GetTexture(BaseMap);
        return m.HasProperty(MainTex) ? m.GetTexture(MainTex) : null;
    }

    private static void SetMainTexture(Material m, Texture texture)
    {
        if(m.HasProperty(BaseMap)) m.SetTexture(BaseMap, texture);
        if(m.HasProperty(MainTex)) m.SetTexture(MainTex, texture);
    }

    private static void SetColor(Material m, Color color)
    {
        if(m.HasProperty(BaseColor)) m.SetColor(BaseColor, color);
        if(m.HasProperty(ColorId)) m.SetColor(ColorId, color);
    }

    private Bounds BodyBounds()
    {
        var bounds = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach(Renderer r in GetComponentsInChildren<Renderer>())
        {
            if(any) bounds.Encapsulate(r.bounds);
            else { bounds = r.bounds; any = true; }
        }
        //collider/agent sizes are in local space
        float s = Mathf.Max(0.0001f, transform.lossyScale.y);
        return new Bounds(bounds.center, any ? bounds.size / s : new Vector3(0.6f, 1.8f, 0.6f));
    }
}
