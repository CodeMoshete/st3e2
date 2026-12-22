using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Binds one of the child script's scene inputs to a data port on the parent.</summary>
[Serializable]
public class SubgraphInputBinding
{
    public string InputId;
    public DataInput Source = new DataInput();
}

/// <summary>Maps one of the child script's exits to a flow output on the parent.</summary>
[Serializable]
public class SubgraphExitBinding
{
    public string ExitId;
    public FlowOutput Output = new FlowOutput();
}

/// <summary>
/// Runs another graph script as a subgraph. The child's scene inputs are fed from this node's data
/// ports, re-evaluated in the parent each time the child reads them. Each of the child's exits continues
/// down the matching output. Stopping the parent stops the child.
///
/// Semantics: the first exit the child fires continues this node and stops the child, so a subgraph
/// behaves like a single call. If the child finishes without firing an exit, this thread ends.
/// </summary>
[Serializable]
public class RunGraphScriptNode : FlowNode
{
    public NodeGraphScript Script;
    public List<SubgraphInputBinding> Inputs = new List<SubgraphInputBinding>();
    public List<SubgraphExitBinding> Exits = new List<SubgraphExitBinding>();

    private class ParentInputSource : INodeGraphInputSource
    {
        private readonly RunGraphScriptNode node;
        private readonly NodeGraphRunner parent;

        public ParentInputSource(RunGraphScriptNode node, NodeGraphRunner parent)
        {
            this.node = node;
            this.parent = parent;
        }

        public bool TryGetInput(string inputId, out object value)
        {
            for (int i = 0; i < node.Inputs.Count; i++)
            {
                if (node.Inputs[i].InputId == inputId)
                {
                    value = parent.Evaluate(node.Inputs[i].Source);
                    return true;
                }
            }
            value = null;
            return false;
        }
    }

    public override void Execute(NodeGraphExecution exec)
    {
        if (Script == null)
        {
            Debug.LogError(exec.Runner.Describe() + ": Run Graph Script node has no script.");
            exec.Finish();
            return;
        }

        if (exec.Runner.IsRunningScript(Script))
        {
            Debug.LogError(exec.Runner.Describe() + ": Run Graph Script would recurse into '" + Script.name + "'. Skipping.");
            exec.Finish();
            return;
        }

        NodeGraphRunner child = new NodeGraphRunner(Script, new ParentInputSource(this, exec.Runner))
        {
            Parent = exec.Runner,
            Scheduler = exec.Runner.Scheduler,
            DebugName = "subgraph of " + exec.Runner.Describe()
        };

        child.ExitFired += exitId =>
        {
            if (exec.IsDone) return;
            FlowOutput output = FindExitOutput(exitId);
            child.Stop();
            exec.Continue(output);
        };
        child.Finished += () => exec.Finish();
        exec.Cancelled += () => child.Stop();

        child.Start();
    }

    private FlowOutput FindExitOutput(string exitId)
    {
        for (int i = 0; i < Exits.Count; i++)
        {
            if (Exits[i].ExitId == exitId) return Exits[i].Output;
        }
        return null;
    }
}
