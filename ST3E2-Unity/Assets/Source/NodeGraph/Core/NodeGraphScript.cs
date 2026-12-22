using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A scene input declared by a graph (a Graph Toolkit Input variable).</summary>
[Serializable]
public class GraphInputDefinition
{
    /// <summary>Stable ID. Inspector bindings are keyed by this, so renaming keeps them.</summary>
    public string Id;
    public string Name;
    public GraphValueType Type;
    public GraphValue Default = new GraphValue();
}

/// <summary>A named exit. Each distinct exit becomes a CustomAction field on the bridge action.</summary>
[Serializable]
public class GraphExitDefinition
{
    public string Id;
    public string Name;
}

/// <summary>
/// The runtime form of a .nodegraph asset, produced by the importer. Plain data, with no editor
/// dependencies, so it ships in player builds.
/// </summary>
public class NodeGraphScript : ScriptableObject
{
    public const string DefaultExitName = "OnComplete";

    [SerializeReference]
    public List<GraphNode> Nodes = new List<GraphNode>();

    public List<GraphInputDefinition> Inputs = new List<GraphInputDefinition>();
    public List<GraphExitDefinition> Exits = new List<GraphExitDefinition>();

    /// <summary>Index of the Start node's first flow target, or -1 for an empty graph.</summary>
    public int EntryNode = -1;

    public GraphInputDefinition FindInput(string id)
    {
        for (int i = 0; i < Inputs.Count; i++)
        {
            if (Inputs[i].Id == id) return Inputs[i];
        }
        return null;
    }

    public GraphExitDefinition FindExit(string id)
    {
        for (int i = 0; i < Exits.Count; i++)
        {
            if (Exits[i].Id == id) return Exits[i];
        }
        return null;
    }
}
