using System;
using UnityEngine;

/// <summary>Logs Output to the console, then continues.</summary>
[Serializable]
public class DebugOutputNode : FlowNode
{
    public DataInput Output = new DataInput(string.Empty);
    public FlowOutput Next = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        Debug.Log(exec.Read<string>(Output));
        exec.Continue(Next);
    }
}
