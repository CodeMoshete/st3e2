using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Supplies scene-input values for one run. Return false to fall back to the graph default.</summary>
public interface INodeGraphInputSource
{
    bool TryGetInput(string inputId, out object value);
}

/// <summary>Schedules delayed callbacks. Swappable so tests can drive time by hand.</summary>
public interface INodeGraphScheduler
{
    void Schedule(float seconds, Action callback);
}

/// <summary>Default scheduler: the game's TimerManager.</summary>
public class TimerManagerScheduler : INodeGraphScheduler
{
    public static readonly TimerManagerScheduler Instance = new TimerManagerScheduler();

    public void Schedule(float seconds, Action callback)
    {
        Service.TimerManager.CreateTimer(seconds, cookie => callback(), null);
    }
}

/// <summary>
/// One execution of a <see cref="NodeGraphScript"/>. It holds all per-run state, so a script can run
/// several times at once.
///
/// A run can have several threads, for example a dialogue's OnStart branch runs alongside the
/// dialogue itself. Flow entries are queued and pumped iteratively, so long synchronous chains or
/// loops never grow the C# stack. The run finishes when no thread is active. Reaching an Exit fires
/// <see cref="ExitFired"/> but doesn't stop other threads.
/// </summary>
public class NodeGraphRunner
{
    private const int MaxEvaluationDepth = 128;
    private const int MaxStepsPerPump = 10000;

    public NodeGraphScript Script { get; private set; }
    public INodeGraphInputSource Inputs;
    public INodeGraphScheduler Scheduler = TimerManagerScheduler.Instance;

    /// <summary>For log messages, e.g. the bridge GameObject's name.</summary>
    public string DebugName;

    /// <summary>The runner that started this one as a subgraph, or null for a top-level run.</summary>
    public NodeGraphRunner Parent;

    /// <summary>True if <paramref name="script"/> is this run's script or any ancestor's (recursion check).</summary>
    public bool IsRunningScript(NodeGraphScript script)
    {
        for (NodeGraphRunner r = this; r != null; r = r.Parent)
        {
            if (r.Script == script) return true;
        }
        return false;
    }

    public bool IsRunning { get; private set; }

    /// <summary>Raised with the exit's ID each time an Exit node runs.</summary>
    public event Action<string> ExitFired;
    /// <summary>Raised when the last thread ends naturally. Not raised by <see cref="Stop"/>.</summary>
    public event Action Finished;
    /// <summary>Raised when <see cref="Stop"/> cancels a running graph.</summary>
    public event Action Stopped;

    private readonly List<NodeGraphExecution> active = new List<NodeGraphExecution>();
    private readonly Queue<int> pending = new Queue<int>();
    private bool pumping;
    private int evaluationDepth;

    public NodeGraphRunner(NodeGraphScript script, INodeGraphInputSource inputs = null)
    {
        Script = script;
        Inputs = inputs;
    }

    public IReadOnlyList<NodeGraphExecution> ActiveExecutions { get { return active; } }

    public void Start()
    {
        if (IsRunning)
        {
            Debug.LogWarning(Describe() + " is already running; Start ignored.");
            return;
        }
        if (Script == null)
        {
            Debug.LogError("NodeGraphRunner started with no script.");
            return;
        }

        IsRunning = true;
        Enqueue(Script.EntryNode);
        Pump();
    }

    /// <summary>Cancels every active node. Pending timers become no-ops, and no exit fires.</summary>
    public void Stop()
    {
        if (!IsRunning) return;

        IsRunning = false;
        pending.Clear();
        NodeGraphExecution[] toCancel = active.ToArray();
        active.Clear();
        for (int i = 0; i < toCancel.Length; i++)
        {
            try
            {
                toCancel[i].Cancel();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        Stopped?.Invoke();
    }

    // ---- Flow -------------------------------------------------------------------------------

    internal void Advance(NodeGraphExecution exec, int target)
    {
        // Queue the successor before retiring this execution so the run never looks finished in between.
        Enqueue(target);
        active.Remove(exec);
        Pump();
    }

    internal void Fork(int target)
    {
        Enqueue(target);
        Pump();
    }

    internal void FireExit(string exitId)
    {
        ExitFired?.Invoke(exitId);
    }

    private void Enqueue(int target)
    {
        if (IsRunning && target >= 0)
        {
            pending.Enqueue(target);
        }
    }

    private void Pump()
    {
        if (pumping) return;

        pumping = true;
        int steps = 0;
        try
        {
            while (IsRunning && pending.Count > 0)
            {
                if (++steps > MaxStepsPerPump)
                {
                    Debug.LogError(Describe() + " ran " + MaxStepsPerPump +
                        " nodes without waiting. Is there an infinite loop? Stopping.");
                    Stop();
                    return;
                }
                ExecuteNode(pending.Dequeue());
            }
        }
        finally
        {
            pumping = false;
        }

        if (IsRunning && active.Count == 0 && pending.Count == 0)
        {
            IsRunning = false;
            Finished?.Invoke();
        }
    }

    private void ExecuteNode(int index)
    {
        FlowNode node = index < Script.Nodes.Count ? Script.Nodes[index] as FlowNode : null;
        if (node == null)
        {
            Debug.LogError(Describe() + ": flow target " + index + " is not a flow node.");
            return;
        }

        NodeGraphExecution exec = new NodeGraphExecution(this, index, node);
        active.Add(exec);
        try
        {
            node.Execute(exec);
        }
        catch (Exception e)
        {
            Debug.LogError(Describe() + ": " + node.GetType().Name + " threw; ending that thread.");
            Debug.LogException(e);
            exec.Finish();
        }
    }

    // ---- Data -------------------------------------------------------------------------------

    /// <summary>Evaluates a data input. Connected inputs are re-evaluated on every call.</summary>
    public object Evaluate(DataInput input)
    {
        if (input == null) return null;
        if (!input.IsConnected) return input.Constant != null ? input.Constant.Get() : null;

        ValueNode node = input.SourceNode < Script.Nodes.Count ? Script.Nodes[input.SourceNode] as ValueNode : null;
        if (node == null)
        {
            Debug.LogError(Describe() + ": data source " + input.SourceNode + " is not a value node.");
            return null;
        }

        if (evaluationDepth >= MaxEvaluationDepth)
        {
            Debug.LogError(Describe() + ": data evaluation is too deep. Is there a cycle?");
            return null;
        }

        evaluationDepth++;
        try
        {
            return node.Evaluate(this, input.SourcePort);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            return null;
        }
        finally
        {
            evaluationDepth--;
        }
    }

    /// <summary>
    /// Evaluates and converts a data input. A connected value that can't convert falls back to the
    /// port's constant, then to default(T).
    /// </summary>
    public T Read<T>(DataInput input)
    {
        object value = Evaluate(input);
        if (GraphValueConvert.TryConvert(value, out T result)) return result;

        if (input != null && input.IsConnected && input.Constant != null &&
            GraphValueConvert.TryConvert(input.Constant.Get(), out T fallback))
        {
            return fallback;
        }
        return default;
    }

    /// <summary>The value of a scene input: the bound value if any, otherwise the graph default.</summary>
    public object GetInputValue(string inputId)
    {
        if (Inputs != null && Inputs.TryGetInput(inputId, out object bound))
        {
            return bound;
        }

        GraphInputDefinition def = Script.FindInput(inputId);
        if (def == null)
        {
            Debug.LogError(Describe() + ": unknown scene input " + inputId);
            return null;
        }
        return def.Default != null ? def.Default.Get() : null;
    }

    public string Describe()
    {
        string name = Script != null ? Script.name : "<null>";
        return string.IsNullOrEmpty(DebugName) ? "Graph '" + name + "'" : "Graph '" + name + "' (" + DebugName + ")";
    }
}
