using System;
using System.IO;
using System.Linq;
using SmartTanks.Nodes;
using Unity.Behavior;
using Unity.Behavior.GraphFramework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor tooling for SmartTanks. This file lives in the default editor assembly on purpose: Unity Behavior only lets
/// that assembly (and its own) use the authoring API that creates graph assets from code.
/// </summary>
public static class SmartTanksMenu
{
    private const string BrainFolder = "Assets/Resources/Brains";

    /// <summary>
    /// Rebuilds the five brain graphs under Resources/Brains. Each is a normal Behavior graph asset: open one with a
    /// double click to inspect or edit it, or duplicate it to make a variant. Existing brains are overwritten.
    /// </summary>
    [MenuItem("SmartTanks/Create Brain Graphs")]
    public static void CreateBrainGraphs()
    {
        Directory.CreateDirectory(BrainFolder);

        // Human: just read the keyboard.
        Build("Human", g => g.Chain(g.Root, new[] { g.Node<ReadKeyboardAction>() }));

        // Hunter: dodge, avoid walls, attack when visible (leading the shot), otherwise search.
        Build("Hunter", g => g.Priority(
            g.Branch(g.Node<ShellIncomingAction>(("Range", 7f)), g.Node<DodgeShellAction>()),
            g.Branch(g.Node<AvoidWallsAction>()),
            g.Branch(g.Node<EnemyIsVisibleAction>(),
                     g.Node<AimAtEnemyAction>(("Tolerance", 3.5f), ("Lead", 1f)),
                     g.Node<FireIfAlignedAction>(("Tolerance", 7f), ("Lead", 1f)),
                     g.Node<KeepDistanceAction>(("Min", 2.1f), ("Max", 3.5f))),
            g.Branch(g.Node<SearchForEnemyAction>(("ChaseSeconds", 3f), ("WanderSeconds", 1.5f)))));

        // Skirmisher: keeps its distance and shoots from range without leading.
        Build("Skirmisher", g => g.Priority(
            g.Branch(g.Node<ShellIncomingAction>(("Range", 8f)), g.Node<DodgeShellAction>()),
            g.Branch(g.Node<AvoidWallsAction>()),
            g.Branch(g.Node<EnemyIsVisibleAction>(),
                     g.Node<AimAtEnemyAction>(("Tolerance", 5f), ("Lead", 0f)),
                     g.Node<FireIfAlignedAction>(("Tolerance", 10f), ("Lead", 0f)),
                     g.Node<KeepDistanceAction>(("Min", 5f), ("Max", 8f))),
            g.Branch(g.Node<SearchForEnemyAction>(("ChaseSeconds", 2f), ("ChaseThrottle", 0.7f), ("WanderSeconds", 2f)))));

        // Sentry: a stationary turret that sweeps and shoots whatever it sees.
        Build("Sentry", g => g.Priority(
            g.Branch(g.Node<EnemyIsVisibleAction>(),
                     g.Node<AimAtEnemyAction>(("Tolerance", 3f), ("Lead", 1f)),
                     g.Node<FireIfAlignedAction>(("Tolerance", 6f), ("Lead", 1f))),
            g.Branch(g.Node<SweepAction>(("Speed", 0.5f)))));

        // Wanderer: drifts around and fires whenever it happens to line up.
        Build("Wanderer", g => g.Priority(
            g.Branch(g.Node<AvoidWallsAction>()),
            g.Branch(g.Node<WanderAction>(("Throttle", 0.8f)),
                     g.Node<FireIfAlignedAction>(("Tolerance", 12f), ("Lead", 0f)))));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("SmartTanks: brain graphs written to " + BrainFolder);
    }

    private const string PrefabPath = "Assets/Prefabs/SmartTanks.prefab";

    /// <summary>Creates the SmartTanks prefab (a GameManager with the default brains) if it does not exist yet.</summary>
    [MenuItem("SmartTanks/Create Game Manager Prefab")]
    public static GameObject CreateGameManagerPrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) return existing;

        Directory.CreateDirectory("Assets/Prefabs");
        var go = new GameObject("SmartTanks");
        var manager = go.AddComponent<SmartTanks.GameManager>();
        var so = new SerializedObject(manager);
        so.FindProperty("player1Brain").stringValue = "Human";
        so.FindProperty("player2Brain").stringValue = "Hunter";
        so.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>Puts an instance of the SmartTanks prefab in the open scene. Edit its Inspector to tune game play.</summary>
    [MenuItem("SmartTanks/Add Game Manager To Scene")]
    public static void AddGameManager()
    {
        var present = UnityEngine.Object.FindFirstObjectByType<SmartTanks.GameManager>();
        if (present != null) { Selection.activeObject = present.gameObject; return; }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(CreateGameManagerPrefab());
        Undo.RegisterCreatedObjectUndo(instance, "Add SmartTanks Game Manager");
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(instance.scene);
        Selection.activeObject = instance;
    }

    /// <summary>Batch-mode entry point: makes the brains, the prefab and puts it in SampleScene.</summary>
    public static void SetUpProject()
    {
        CreateBrainGraphs();
        AssetDatabase.Refresh();
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        AddGameManager();
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    private static void Build(string name, Action<GraphBuilder> describe)
    {
        string path = BrainFolder + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(path);
        var builder = new GraphBuilder(name, path);
        describe(builder);
        builder.Finish();
    }

    /// <summary>
    /// Creating a graph from code leaves a second, unreferenced runtime graph and runtime blackboard inside the asset,
    /// so every brain shows up two or three times in project search. Keeps only the sub-assets the graph points at.
    /// </summary>
    private static void RemoveOrphanedSubAssets(string path)
    {
        UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(path);
        if (main == null) return;

        var keep = new System.Collections.Generic.HashSet<UnityEngine.Object> { main };
        var so = new SerializedObject(main);
        AddRef(keep, so.FindProperty("m_RuntimeGraph"));
        AddRef(keep, so.FindProperty("m_DebugInfo"));
        UnityEngine.Object blackboard = so.FindProperty("Blackboard")?.objectReferenceValue;
        if (blackboard != null)
        {
            keep.Add(blackboard);
            AddRef(keep, new SerializedObject(blackboard).FindProperty("m_RuntimeBlackboardAsset"));
        }
        // Without all of the references found, removing anything would be a guess.
        if (keep.Count < 5) return;

        foreach (UnityEngine.Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (sub == null || keep.Contains(sub)) continue;
            AssetDatabase.RemoveObjectFromAsset(sub);
            UnityEngine.Object.DestroyImmediate(sub, true);
        }
        EditorUtility.SetDirty(main);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path);
    }

    private static void AddRef(System.Collections.Generic.HashSet<UnityEngine.Object> keep, SerializedProperty property)
    {
        if (property?.objectReferenceValue != null) keep.Add(property.objectReferenceValue);
    }

    /// <summary>One planned node: its runtime type and the field values to set.</summary>
    private sealed class Planned
    {
        public Type Type;
        public (string name, float value)[] Fields;
    }

    /// <summary>Lays out a graph as: Start (repeats every frame) then a Try In Order node whose children are branches.</summary>
    private sealed class GraphBuilder
    {
        private readonly BehaviorAuthoringGraph _graph;
        private readonly string _path;
        private float _x;

        public PortModel Root { get; private set; }

        public GraphBuilder(string name, string path)
        {
            _path = path;
            _graph = ScriptableObject.CreateInstance<BehaviorAuthoringGraph>();
            _graph.name = name;
            AssetDatabase.CreateAsset(_graph, path);

            NodeModel start = _graph.Roots.FirstOrDefault();
            if (start == null)
            {
                start = _graph.CreateNode(typeof(StartNodeModel), Vector2.zero, null,
                    new object[] { Unity.Behavior.NodeRegistry.GetInfo(typeof(Start)) });
            }
            start.TryDefaultOutputPortModel(out PortModel port);
            Root = port;
        }

        public Planned Node<T>(params (string, float)[] fields) => new Planned { Type = typeof(T), Fields = fields };

        public Planned[] Branch(params Planned[] nodes) => nodes;

        /// <summary>Try In Order: runs the first branch whose nodes all succeed.</summary>
        public void Priority(params Planned[][] branches)
        {
            NodeInfo info = Unity.Behavior.NodeRegistry.GetInfo(typeof(SelectorComposite));
            NodeModel selector = _graph.CreateNode(info.ModelType, NextPosition(), Root, new object[] { info });
            selector.TryDefaultOutputPortModel(out PortModel port);
            foreach (Planned[] branch in branches) Chain(port, branch);
        }

        /// <summary>Adds the nodes under a port. Two or more become a sequence group, in order.</summary>
        public void Chain(PortModel port, Planned[] nodes)
        {
            SequenceNodeModel sequence = null;
            if (nodes.Length > 1)
                sequence = (SequenceNodeModel)_graph.CreateNode(typeof(SequenceNodeModel), NextPosition(), port);

            for (int i = 0; i < nodes.Length; i++)
            {
                NodeInfo info = Unity.Behavior.NodeRegistry.GetInfo(nodes[i].Type);
                var model = (BehaviorGraphNodeModel)_graph.CreateNode(info.ModelType, NextPosition(), port, new object[] { info });
                foreach ((string field, float value) in nodes[i].Fields) model.SetField(field, value);
                if (sequence != null) _graph.AddNodeToSequence(model, sequence, i);
            }
        }

        private Vector2 NextPosition() => new Vector2(_x += 220f, 160f);

        public void Finish()
        {
            _graph.RebuildAndSave();
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(_path);
            RemoveOrphanedSubAssets(_path);
        }
    }
}
