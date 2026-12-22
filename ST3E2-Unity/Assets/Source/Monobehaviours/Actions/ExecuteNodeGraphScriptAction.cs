using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bridges CustomAction chains and node graph scripts. Initiate() runs <see cref="Script"/>. Its scene
/// inputs are filled from the inspector bindings, and each graph exit continues into the CustomAction
/// bound to it. The inspector rebuilds the input and exit lists from the script (see
/// ExecuteNodeGraphScriptActionEditor).
///
/// Each Initiate() starts an independent run. Stop() cancels every run started by this component, and
/// destroying the component (e.g. a scene unload) does the same.
/// </summary>
public class ExecuteNodeGraphScriptAction : CustomAction, INodeGraphInputSource
{
    public NodeGraphScript Script;
    public List<NodeGraphInputBinding> Inputs = new List<NodeGraphInputBinding>();
    public List<NodeGraphExitBinding> Exits = new List<NodeGraphExitBinding>();

    private readonly List<NodeGraphRunner> runners = new List<NodeGraphRunner>();

    /// <summary>For tests: replaces the TimerManager-based scheduler on new runs.</summary>
    public INodeGraphScheduler SchedulerOverride { get; set; }

    public bool IsRunning { get { return runners.Count > 0; } }

    public override void Initiate()
    {
        if (Script == null)
        {
            Debug.LogError(name + ": ExecuteNodeGraphScriptAction has no Script.", this);
            return;
        }

        NodeGraphRunner runner = new NodeGraphRunner(Script, this) { DebugName = name };
        if (SchedulerOverride != null) runner.Scheduler = SchedulerOverride;

        runner.ExitFired += OnExitFired;
        runner.Finished += () => runners.Remove(runner);
        runner.Stopped += () => runners.Remove(runner);

        runners.Add(runner);
        runner.Start();
    }

    /// <summary>Cancels every running instance. No exits fire.</summary>
    public void Stop()
    {
        foreach (NodeGraphRunner runner in runners.ToArray())
        {
            runner.Stop();
        }
        runners.Clear();
    }

    private void OnDestroy()
    {
        Stop();
    }

    public bool TryGetInput(string inputId, out object value)
    {
        for (int i = 0; i < Inputs.Count; i++)
        {
            NodeGraphInputBinding binding = Inputs[i];
            if (binding.InputId == inputId && binding.HasValue)
            {
                value = binding.Value.Get();
                return true;
            }
        }
        value = null;
        return false;
    }

    private void OnExitFired(string exitId)
    {
        for (int i = 0; i < Exits.Count; i++)
        {
            if (Exits[i].ExitId == exitId)
            {
                if (Exits[i].Action != null) Exits[i].Action.Initiate();
                return;
            }
        }
        Debug.LogWarning(name + ": graph exit '" + exitId + "' has no binding. Select this object so the " +
            "inspector refreshes its exit list.", this);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Keep bindings in step when the script is assigned or swapped in the inspector.
        NodeGraphBindingSync.Sync(Script, Inputs, Exits);
    }
#endif
}
