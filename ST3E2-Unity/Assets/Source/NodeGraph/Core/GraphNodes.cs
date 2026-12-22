using System;

/// <summary>
/// Base for every runtime graph node. Nodes are stateless definitions shared by every run of a
/// script. Per-run state lives on <see cref="NodeGraphExecution"/> or in locals and closures created
/// inside <see cref="FlowNode.Execute"/>.
/// </summary>
[Serializable]
public abstract class GraphNode
{
    /// <summary>The editor node's ID, for error messages and future play-mode highlighting.</summary>
    public string EditorId;
}

/// <summary>
/// A node with a flow input. <see cref="Execute"/> must eventually call exactly one of
/// <see cref="NodeGraphExecution.Continue"/> or <see cref="NodeGraphExecution.Finish"/>, either
/// synchronously or later from a timer or callback.
/// </summary>
[Serializable]
public abstract class FlowNode : GraphNode
{
    public abstract void Execute(NodeGraphExecution exec);
}

/// <summary>A value provider: data outputs only, evaluated when a downstream node reads it.</summary>
[Serializable]
public abstract class ValueNode : GraphNode
{
    public abstract object Evaluate(NodeGraphRunner runner, int outputPort);
}
