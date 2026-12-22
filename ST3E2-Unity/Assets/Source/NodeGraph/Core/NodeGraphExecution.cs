using System;

/// <summary>
/// One flow node's activation within a run. A node keeps this object while it waits on timers,
/// input or UI, then calls <see cref="Continue"/> or <see cref="Finish"/> exactly once.
/// </summary>
public class NodeGraphExecution
{
    public NodeGraphRunner Runner { get; private set; }
    public int NodeIndex { get; private set; }
    public FlowNode Node { get; private set; }

    /// <summary>True once the node has continued, finished or been cancelled.</summary>
    public bool IsDone { get; private set; }
    public bool IsCancelled { get; private set; }

    /// <summary>
    /// Raised when the runner is stopped while this node is active. Remove input observers, dismiss
    /// UI and so on here.
    /// </summary>
    public event Action Cancelled;

    internal NodeGraphExecution(NodeGraphRunner runner, int nodeIndex, FlowNode node)
    {
        Runner = runner;
        NodeIndex = nodeIndex;
        Node = node;
    }

    /// <summary>Ends this node and runs whatever <paramref name="output"/> connects to.</summary>
    public void Continue(FlowOutput output)
    {
        if (IsDone) return;
        IsDone = true;
        Runner.Advance(this, output != null ? output.Target : -1);
    }

    /// <summary>Ends this node without following any output.</summary>
    public void Finish()
    {
        Continue(null);
    }

    /// <summary>
    /// Starts a parallel thread at <paramref name="output"/> while this node keeps running (e.g. OnStart).
    /// </summary>
    public void Fork(FlowOutput output)
    {
        if (IsDone || output == null || !output.IsConnected) return;
        Runner.Fork(output.Target);
    }

    /// <summary>
    /// Runs <paramref name="callback"/> after <paramref name="seconds"/>, unless this node has ended or
    /// been cancelled by then. Zero or negative runs it immediately.
    /// </summary>
    public void Delay(float seconds, Action callback)
    {
        if (seconds <= 0f)
        {
            callback();
            return;
        }

        Runner.Scheduler.Schedule(seconds, () =>
        {
            if (!IsDone && Runner.IsRunning) callback();
        });
    }

    public T Read<T>(DataInput input)
    {
        return Runner.Read<T>(input);
    }

    internal void Cancel()
    {
        if (IsDone) return;
        IsDone = true;
        IsCancelled = true;
        Cancelled?.Invoke();
    }
}
