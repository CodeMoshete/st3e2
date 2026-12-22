using System;

/// <summary>
/// A flow output port. Points at the index (in <see cref="NodeGraphScript.Nodes"/>) of the flow node
/// that runs next, or -1 when unconnected, which ends that thread of execution.
/// </summary>
[Serializable]
public class FlowOutput
{
    public int Target = -1;

    public bool IsConnected { get { return Target >= 0; } }
}

/// <summary>
/// A data input port. When connected it reads output <see cref="SourcePort"/> of value node
/// <see cref="SourceNode"/>, re-evaluated on every read. When unconnected it yields
/// <see cref="Constant"/>, the value typed into the node in the editor.
/// </summary>
[Serializable]
public class DataInput
{
    public int SourceNode = -1;
    public int SourcePort;
    public GraphValue Constant = new GraphValue();

    public bool IsConnected { get { return SourceNode >= 0; } }

    public DataInput() { }

    public DataInput(object constant)
    {
        Constant = GraphValue.From(constant);
    }

    public static DataInput Connected(int sourceNode, int sourcePort = 0)
    {
        return new DataInput { SourceNode = sourceNode, SourcePort = sourcePort };
    }
}
