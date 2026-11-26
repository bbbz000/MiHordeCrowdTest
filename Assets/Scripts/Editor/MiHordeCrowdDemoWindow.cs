using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor panel for the MiHordeCrowd demo: shows the live agent count and lets you
/// add or remove agents in the scene at edit time. Open via Tools > MiHordeCrowd > Demo Panel.
/// </summary>
public class MiHordeCrowdDemoWindow : EditorWindow
{
    private int _addCount = 10;
    private int _removeCount = 10;

    [MenuItem("Tools/MiHordeCrowd/Demo Panel")]
    public static void Open()
    {
        GetWindow<MiHordeCrowdDemoWindow>("MiHordeCrowd Demo");
    }

    [MenuItem("Tools/MiHordeCrowd/Rebuild Environment")]
    public static void RebuildFromMenu()
    {
        MiHordeCrowdDemoBootstrap.BuildEnvironment();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("MiHordeCrowd environment rebuilt.");
    }

    private void OnGUI()
    {
        GUILayout.Label("MiHordeCrowd Demo", EditorStyles.boldLabel);

        int current = MiHordeCrowdDemoBootstrap.CurrentAgentCount();
        EditorGUILayout.LabelField("Agents in scene", current.ToString());

        EditorGUILayout.Space(8);

        EditorGUILayout.BeginHorizontal();
        _addCount = EditorGUILayout.IntField("Add", _addCount);
        if (GUILayout.Button("Add Agents", GUILayout.Width(110)))
            AddAgents(_addCount);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        _removeCount = EditorGUILayout.IntField("Remove", _removeCount);
        if (GUILayout.Button("Remove Agents", GUILayout.Width(110)))
            RemoveAgents(_removeCount);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(12);

        if (GUILayout.Button("Rebuild Environment"))
        {
            MiHordeCrowdDemoBootstrap.BuildEnvironment();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Add/Remove only affects the Horde under 'MiHordeCrowd Demo'. Use Rebuild Environment to reset to the default 400 agents.",
            MessageType.Info);
    }

    private void AddAgents(int count)
    {
        if (count <= 0) return;

        Transform holder = MiHordeCrowdDemoBootstrap.FindHordeHolder();
        if (holder == null)
        {
            Debug.LogWarning("MiHordeCrowd demo isn't in the scene. Click Rebuild Environment first.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(holder.gameObject, $"Add {count} agents");
        MiHordeCrowdDemoBootstrap.AddAgents(count);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private void RemoveAgents(int count)
    {
        if (count <= 0) return;

        Transform holder = MiHordeCrowdDemoBootstrap.FindHordeHolder();
        if (holder == null)
        {
            Debug.LogWarning("MiHordeCrowd demo isn't in the scene. Click Rebuild Environment first.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(holder.gameObject, $"Remove {count} agents");
        MiHordeCrowdDemoBootstrap.RemoveAgents(count);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }
}
