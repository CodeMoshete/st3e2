using System;
using NodeGraphEditor;

/// <summary>Editor node for <see cref="DebugOutputNode"/> (runtime class lives in NodeGraph/Nodes).</summary>
[Serializable]
public class DebugOutput : ScriptNode
{
    protected override void OnDefinePorts(IPortDefinitionContext context)
    {
        Ports.FlowInput(context);
        Ports.Data(context, "Output", string.Empty);
        Ports.FlowOutput(context, Ports.Next, string.Empty);
    }

    public override GraphNode Build(NodeGraphBuilder builder)
    {
        return new DebugOutputNode { Output = builder.Data(this, "Output"), Next = builder.Flow(this, Ports.Next) };
    }
}
