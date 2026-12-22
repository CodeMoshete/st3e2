using System;
using System.Collections.Generic;

/// <summary>
/// One scene-input value on an ExecuteNodeGraphScriptAction, keyed by the input's stable ID.
/// Object types (GameObject, Transform, Sprite, AudioClip) use the graph default while unassigned.
/// Value types use it until <see cref="Override"/> is ticked.
/// </summary>
[Serializable]
public class NodeGraphInputBinding
{
    public string InputId;
    /// <summary>Last known name, so orphaned bindings stay readable in the inspector.</summary>
    public string Name;
    public GraphValueType Type;
    public bool Override;
    public GraphValue Value = new GraphValue();

    public bool IsObjectType
    {
        get
        {
            return Type == GraphValueType.GameObject || Type == GraphValueType.Transform ||
                   Type == GraphValueType.Sprite || Type == GraphValueType.AudioClip;
        }
    }

    /// <summary>True if this binding supplies a value, rather than deferring to the graph default.</summary>
    public bool HasValue
    {
        get { return IsObjectType ? Value.Object != null : Override; }
    }
}

/// <summary>Maps one graph exit to the CustomAction chain it continues into.</summary>
[Serializable]
public class NodeGraphExitBinding
{
    public string ExitId;
    public string Name;
    public CustomAction Action;
}

/// <summary>Keeps a binding list in step with a script's declarations without losing user data.</summary>
public static class NodeGraphBindingSync
{
    /// <summary>
    /// Adds bindings for new inputs and exits, refreshes names and types, and orders known bindings like the
    /// script. Bindings whose ID no longer exists are kept at the end as orphans until cleaned up.
    /// Returns true if anything changed.
    /// </summary>
    public static bool Sync(NodeGraphScript script, List<NodeGraphInputBinding> inputs, List<NodeGraphExitBinding> exits)
    {
        if (script == null) return false;
        bool changed = false;

        List<NodeGraphInputBinding> orderedInputs = new List<NodeGraphInputBinding>();
        foreach (GraphInputDefinition def in script.Inputs)
        {
            NodeGraphInputBinding binding = inputs.Find(b => b.InputId == def.Id);
            if (binding == null)
            {
                binding = new NodeGraphInputBinding { InputId = def.Id, Name = def.Name, Type = def.Type, Value = new GraphValue(def.Type) };
                changed = true;
            }
            if (binding.Name != def.Name)
            {
                binding.Name = def.Name;
                changed = true;
            }
            if (binding.Type != def.Type || binding.Value == null || binding.Value.Type != def.Type)
            {
                // A type change invalidates the old value.
                binding.Type = def.Type;
                binding.Value = new GraphValue(def.Type);
                binding.Override = false;
                changed = true;
            }
            orderedInputs.Add(binding);
        }
        foreach (NodeGraphInputBinding binding in inputs)
        {
            if (!orderedInputs.Contains(binding)) orderedInputs.Add(binding);
        }
        changed |= Replace(inputs, orderedInputs);

        List<NodeGraphExitBinding> orderedExits = new List<NodeGraphExitBinding>();
        foreach (GraphExitDefinition def in script.Exits)
        {
            NodeGraphExitBinding binding = exits.Find(b => b.ExitId == def.Id);
            if (binding == null)
            {
                binding = new NodeGraphExitBinding { ExitId = def.Id, Name = def.Name };
                changed = true;
            }
            if (binding.Name != def.Name)
            {
                binding.Name = def.Name;
                changed = true;
            }
            orderedExits.Add(binding);
        }
        foreach (NodeGraphExitBinding binding in exits)
        {
            if (!orderedExits.Contains(binding)) orderedExits.Add(binding);
        }
        changed |= Replace(exits, orderedExits);

        return changed;
    }

    public static bool IsOrphan(NodeGraphScript script, NodeGraphInputBinding binding)
    {
        return script == null || script.FindInput(binding.InputId) == null;
    }

    public static bool IsOrphan(NodeGraphScript script, NodeGraphExitBinding binding)
    {
        return script == null || script.FindExit(binding.ExitId) == null;
    }

    /// <summary>Removes orphaned bindings. Returns how many were removed.</summary>
    public static int RemoveOrphans(NodeGraphScript script, List<NodeGraphInputBinding> inputs, List<NodeGraphExitBinding> exits)
    {
        int removed = inputs.RemoveAll(b => IsOrphan(script, b));
        removed += exits.RemoveAll(b => IsOrphan(script, b));
        return removed;
    }

    private static bool Replace<T>(List<T> target, List<T> ordered)
    {
        bool same = target.Count == ordered.Count;
        for (int i = 0; same && i < target.Count; i++)
        {
            same = ReferenceEquals(target[i], ordered[i]);
        }
        if (same) return false;
        target.Clear();
        target.AddRange(ordered);
        return true;
    }
}
