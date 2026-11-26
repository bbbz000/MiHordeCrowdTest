using MiHordeCrowd.Movement;
using MiHordeCrowd.Pathing;
using MiHordeCrowd.Separation;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Authors the MiHordeCrowd test arena into the active scene at EDIT time.
/// There is no [RuntimeInitializeOnLoadMethod] here, so nothing runs on its own:
/// the arena can never trigger across scenes. Call <see cref="BuildEnvironment"/>
/// to (re)build the full scene content, or use <see cref="AddAgents"/>/<see cref="RemoveAgents"/>
/// to grow or shrink the horde in place.
/// </summary>
public static class MiHordeCrowdDemoBootstrap
{
    public const int DefaultAgentCount = 400;
    public const float ArenaHalfSize = 24f;
    public const float SpawnRadius = 9f;

    /// <summary>
    /// Creates the ground, bakes the NavMesh, spawns the default number of agents and
    /// adds the rally-point target into the active scene. Replaces any previous build.
    /// </summary>
    public static void BuildEnvironment()
    {
        GameObject existing = GameObject.Find("MiHordeCrowd Demo");
        if (existing != null) Object.DestroyImmediate(existing);

        GameObject root = new GameObject("MiHordeCrowd Demo");
        root.AddComponent<SeparationSystem>();
        root.AddComponent<HordePathScheduler>();

        int groundLayer = 1 << LayerMask.NameToLayer("Default");
        BuildGround(root.transform, groundLayer);

        NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        surface.layerMask = groundLayer;
        surface.agentTypeID = 0;
        surface.BuildNavMesh();

        Transform target = BuildTarget(root.transform);

        Transform holder = new GameObject("Horde").transform;
        holder.SetParent(root.transform, false);

        Material[] materials = CreateAgentMaterials();
        for (int i = 0; i < DefaultAgentCount; i++)
            SpawnAgent(holder, target, i, materials);

        PositionCamera();
    }

    /// <summary>The "Horde" holder under the demo root, or null when the demo is not built.</summary>
    public static Transform FindHordeHolder()
    {
        GameObject demo = GameObject.Find("MiHordeCrowd Demo");
        return demo == null ? null : demo.transform.Find("Horde");
    }

    /// <summary>The rally-point "Target" under the demo root, or null when the demo is not built.</summary>
    public static Transform FindTarget()
    {
        GameObject demo = GameObject.Find("MiHordeCrowd Demo");
        return demo == null ? null : demo.transform.Find("Target");
    }

    /// <summary>How many agents are currently in the scene.</summary>
    public static int CurrentAgentCount()
    {
        Transform holder = FindHordeHolder();
        return holder == null ? 0 : holder.childCount;
    }

    /// <summary>The four agent materials, freshly created each call.</summary>
    public static Material[] CreateAgentMaterials()
    {
        return new[]
        {
            CreateMaterial("Agent A", new Color(0.25f, 0.55f, 0.9f)),
            CreateMaterial("Agent B", new Color(0.2f, 0.8f, 0.7f)),
            CreateMaterial("Agent C", new Color(0.9f, 0.7f, 0.25f)),
            CreateMaterial("Agent D", new Color(0.75f, 0.45f, 0.85f))
        };
    }

    /// <summary>Adds <paramref name="count"/> agents to the horde, positioned randomly in the spawn ring.</summary>
    public static void AddAgents(int count)
    {
        if (count <= 0) return;

        Transform holder = FindHordeHolder();
        Transform target = FindTarget();
        if (holder == null || target == null) return;

        Material[] materials = CreateAgentMaterials();
        for (int i = 0; i < count; i++)
            SpawnAgent(holder, target, holder.childCount, materials);
    }

    /// <summary>Removes up to <paramref name="count"/> agents from the end of the horde.</summary>
    public static void RemoveAgents(int count)
    {
        if (count <= 0) return;

        Transform holder = FindHordeHolder();
        if (holder == null) return;

        count = Mathf.Min(count, holder.childCount);
        for (int i = 0; i < count; i++)
            Object.DestroyImmediate(holder.GetChild(holder.childCount - 1).gameObject);
    }

    /// <summary>Creates one agent under the holder, named "Agent {index:D3}", chasing the target.</summary>
    public static void SpawnAgent(Transform holder, Transform target, int index, Material[] materials)
    {
        Vector3 position = Random.insideUnitCircle * SpawnRadius;
        position = new Vector3(position.x - 3f, 0f, position.y - 3f);

        GameObject agent = new GameObject($"Agent {index:D3}");
        agent.layer = LayerMask.NameToLayer("Default");
        agent.transform.SetParent(holder, false);
        agent.transform.position = position;

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.layer = LayerMask.NameToLayer("Default");
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(agent.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        body.transform.localScale = new Vector3(0.5f, 0.65f, 0.5f);
        body.GetComponent<Renderer>().sharedMaterial = materials[index % materials.Length];

        NavMeshAgent navMeshAgent = agent.AddComponent<NavMeshAgent>();
        navMeshAgent.radius = 0.35f;
        navMeshAgent.height = 1.3f;
        navMeshAgent.speed = 5f;
        navMeshAgent.acceleration = 20f;
        navMeshAgent.angularSpeed = 900f;
        navMeshAgent.stoppingDistance = 0.3f;
        navMeshAgent.autoBraking = false;
        navMeshAgent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        navMeshAgent.Warp(position);

        agent.AddComponent<NavMeshSeparationAgent>();
        HordeEntity entity = agent.AddComponent<HordeEntity>();
        entity.SetTarget(target);
    }

    private static void BuildGround(Transform parent, int layer)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.layer = LayerMask.NameToLayer("Default");
        ground.transform.SetParent(parent, false);
        ground.transform.localPosition = Vector3.zero;
        ground.transform.localScale = new Vector3(ArenaHalfSize * 2f / 10f, 1f, ArenaHalfSize * 2f / 10f);
        ground.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Ground", new Color(0.22f, 0.24f, 0.27f));
    }

    private static Transform BuildTarget(Transform parent)
    {
        GameObject target = new GameObject("Target");
        target.layer = LayerMask.NameToLayer("Ignore Raycast");
        target.transform.SetParent(parent, false);
        target.transform.position = Vector3.zero;

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.layer = LayerMask.NameToLayer("Ignore Raycast");
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(target.transform, false);
        body.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        body.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
        body.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Target", new Color(0.96f, 0.3f, 0.24f));

        target.AddComponent<RallyPointController>();
        return target.transform;
    }

    private static void PositionCamera()
    {
        Camera camera = Camera.main;
        if (camera == null) return;

        camera.transform.position = new Vector3(0f, 20f, -28f);
        camera.transform.LookAt(Vector3.zero);
        camera.fieldOfView = 55f;

        if (camera.GetComponent<DemoCameraController>() == null)
            camera.gameObject.AddComponent<DemoCameraController>();
    }

    private static Material CreateMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        return material;
    }
}
