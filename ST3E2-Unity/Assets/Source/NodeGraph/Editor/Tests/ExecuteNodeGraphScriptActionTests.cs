using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ExecuteNodeGraphScriptActionTests
{
    private class ManualScheduler : INodeGraphScheduler
    {
        public readonly List<Action> Pending = new List<Action>();
        public void Schedule(float seconds, Action callback) { Pending.Add(callback); }
        public void FlushAll() { foreach (Action a in Pending.ToArray()) a(); Pending.Clear(); }
    }

    private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (UnityEngine.Object o in cleanup) if (o != null) UnityEngine.Object.DestroyImmediate(o);
        cleanup.Clear();
    }

    private T Track<T>(T o) where T : UnityEngine.Object { cleanup.Add(o); return o; }

    /// <summary>
    /// Graph: Branch(input "flag") → True: Exit "Yes" / False: Wait → Exit "No".
    /// Inputs: flag (bool, default false), who (GameObject).
    /// </summary>
    private NodeGraphScript MakeScript()
    {
        NodeGraphScript s = Track(ScriptableObject.CreateInstance<NodeGraphScript>());
        s.Nodes.Add(new BranchNode { Condition = DataInput.Connected(4), True = new FlowOutput { Target = 1 }, False = new FlowOutput { Target = 2 } });
        s.Nodes.Add(new ExitNode { ExitId = "Yes" });
        s.Nodes.Add(new WaitNode { Duration = new DataInput(1f), Next = new FlowOutput { Target = 3 } });
        s.Nodes.Add(new ExitNode { ExitId = "No" });
        s.Nodes.Add(new SceneInputNode { InputId = "flag" });
        s.EntryNode = 0;
        s.Inputs.Add(new GraphInputDefinition { Id = "flag", Name = "Flag", Type = GraphValueType.Bool, Default = GraphValue.From(false) });
        s.Inputs.Add(new GraphInputDefinition { Id = "who", Name = "Who", Type = GraphValueType.GameObject, Default = new GraphValue(GraphValueType.GameObject) });
        s.Exits.Add(new GraphExitDefinition { Id = "Yes", Name = "Yes" });
        s.Exits.Add(new GraphExitDefinition { Id = "No", Name = "No" });
        return s;
    }

    /// <summary>An exit target: a SetGameObjectActiveAction that activates a marker object.</summary>
    private GameObject MakeExitTarget(ExecuteNodeGraphScriptAction action, string exitId)
    {
        GameObject marker = Track(new GameObject(exitId + "Marker"));
        marker.SetActive(false);
        SetGameObjectActiveAction setActive = action.gameObject.AddComponent<SetGameObjectActiveAction>();
        setActive.Targets = new List<GameObject> { marker };
        setActive.SetActive = true;
        action.Exits.Find(e => e.ExitId == exitId).Action = setActive;
        return marker;
    }

    private ExecuteNodeGraphScriptAction MakeAction(NodeGraphScript script)
    {
        GameObject go = Track(new GameObject("Bridge"));
        ExecuteNodeGraphScriptAction action = go.AddComponent<ExecuteNodeGraphScriptAction>();
        action.Script = script;
        NodeGraphBindingSync.Sync(script, action.Inputs, action.Exits);
        return action;
    }

    [Test]
    public void Sync_CreatesBindingsInScriptOrder()
    {
        ExecuteNodeGraphScriptAction action = MakeAction(MakeScript());
        CollectionAssert.AreEqual(new[] { "flag", "who" }, action.Inputs.ConvertAll(b => b.InputId));
        CollectionAssert.AreEqual(new[] { "Yes", "No" }, action.Exits.ConvertAll(b => b.ExitId));
        Assert.AreEqual(GraphValueType.Bool, action.Inputs[0].Type);
    }

    [Test]
    public void Sync_RenameKeepsValue_RemovalLeavesOrphanUntilCleanUp()
    {
        NodeGraphScript script = MakeScript();
        ExecuteNodeGraphScriptAction action = MakeAction(script);
        action.Inputs[0].Override = true;
        action.Inputs[0].Value.Bool = true;

        script.Inputs[0].Name = "Is Friendly";   // rename: same ID
        script.Inputs.RemoveAt(1);               // remove "who"
        Assert.IsTrue(NodeGraphBindingSync.Sync(script, action.Inputs, action.Exits));

        Assert.AreEqual("Is Friendly", action.Inputs[0].Name);
        Assert.IsTrue(action.Inputs[0].Value.Bool, "value survives a rename");
        Assert.AreEqual(2, action.Inputs.Count, "removed input is kept as an orphan");
        Assert.IsTrue(NodeGraphBindingSync.IsOrphan(script, action.Inputs[1]));

        Assert.AreEqual(1, NodeGraphBindingSync.RemoveOrphans(script, action.Inputs, action.Exits));
        Assert.AreEqual(1, action.Inputs.Count);
    }

    [Test]
    public void Sync_TypeChangeResetsValue()
    {
        NodeGraphScript script = MakeScript();
        ExecuteNodeGraphScriptAction action = MakeAction(script);
        action.Inputs[0].Override = true;
        action.Inputs[0].Value.Bool = true;

        script.Inputs[0].Type = GraphValueType.Int;
        NodeGraphBindingSync.Sync(script, action.Inputs, action.Exits);

        Assert.AreEqual(GraphValueType.Int, action.Inputs[0].Value.Type);
        Assert.IsFalse(action.Inputs[0].Override);
    }

    [Test]
    public void Inputs_UseGraphDefaultUntilOverridden()
    {
        ExecuteNodeGraphScriptAction action = MakeAction(MakeScript());
        ManualScheduler scheduler = new ManualScheduler();
        action.SchedulerOverride = scheduler;
        GameObject yes = MakeExitTarget(action, "Yes");
        GameObject no = MakeExitTarget(action, "No");

        // Value set but not overridden → default (false) → Wait → No.
        action.Inputs[0].Value.Bool = true;
        action.Initiate();
        Assert.IsFalse(no.activeSelf, "No fires only after the Wait");
        scheduler.FlushAll();
        Assert.IsTrue(no.activeSelf);
        Assert.IsFalse(yes.activeSelf);

        // Overridden → true → Yes, synchronously.
        action.Inputs[0].Override = true;
        action.Initiate();
        Assert.IsTrue(yes.activeSelf);
    }

    [Test]
    public void ObjectInput_UnassignedFallsBack_AssignedIsUsed()
    {
        ExecuteNodeGraphScriptAction action = MakeAction(MakeScript());
        Assert.IsFalse(action.TryGetInput("who", out _));

        GameObject captain = Track(new GameObject("Captain"));
        action.Inputs[1].Value.Object = captain;
        Assert.IsTrue(action.TryGetInput("who", out object value));
        Assert.AreSame(captain, value);
    }

    [Test]
    public void Stop_CancelsRun_NoExitFires()
    {
        ExecuteNodeGraphScriptAction action = MakeAction(MakeScript());
        ManualScheduler scheduler = new ManualScheduler();
        action.SchedulerOverride = scheduler;
        GameObject no = MakeExitTarget(action, "No");

        action.Initiate();
        Assert.IsTrue(action.IsRunning);
        action.Stop();
        Assert.IsFalse(action.IsRunning);
        scheduler.FlushAll();
        Assert.IsFalse(no.activeSelf);
    }

    [Test]
    public void StopAction_StopsTarget_ThenContinues()
    {
        ExecuteNodeGraphScriptAction action = MakeAction(MakeScript());
        action.SchedulerOverride = new ManualScheduler();
        action.Initiate();

        GameObject after = Track(new GameObject("After"));
        after.SetActive(false);
        SetGameObjectActiveAction next = action.gameObject.AddComponent<SetGameObjectActiveAction>();
        next.Targets = new List<GameObject> { after };
        next.SetActive = true;
        StopNodeGraphScriptAction stop = action.gameObject.AddComponent<StopNodeGraphScriptAction>();
        stop.Target = action;
        stop.NextAction = next;

        stop.Initiate();
        Assert.IsFalse(action.IsRunning);
        Assert.IsTrue(after.activeSelf);
    }

    [Test]
    public void ConcurrentRuns_AreIndependent_AndAllStop()
    {
        ExecuteNodeGraphScriptAction action = MakeAction(MakeScript());
        ManualScheduler scheduler = new ManualScheduler();
        action.SchedulerOverride = scheduler;
        action.Initiate();
        action.Initiate();
        Assert.AreEqual(2, scheduler.Pending.Count);
        action.Stop();
        Assert.IsFalse(action.IsRunning);
    }
}
