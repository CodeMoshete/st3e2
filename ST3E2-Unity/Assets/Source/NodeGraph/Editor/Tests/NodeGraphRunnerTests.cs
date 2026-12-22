using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class NodeGraphRunnerTests
{
    // ---- Test doubles -----------------------------------------------------------------------

    private class ManualScheduler : INodeGraphScheduler
    {
        private readonly List<KeyValuePair<float, Action>> timers = new List<KeyValuePair<float, Action>>();
        private float now;

        public void Schedule(float seconds, Action callback)
        {
            timers.Add(new KeyValuePair<float, Action>(now + seconds, callback));
        }

        public void Advance(float seconds)
        {
            now += seconds;
            for (int i = 0; i < timers.Count; i++)
            {
                if (timers[i].Key <= now)
                {
                    Action cb = timers[i].Value;
                    timers.RemoveAt(i--);
                    cb();
                }
            }
        }
    }

    private class DictInputs : INodeGraphInputSource
    {
        public readonly Dictionary<string, object> Values = new Dictionary<string, object>();

        public bool TryGetInput(string inputId, out object value)
        {
            return Values.TryGetValue(inputId, out value);
        }
    }

    /// <summary>Appends Label to a shared log, then continues.</summary>
    [Serializable]
    private class LogNode : FlowNode
    {
        public List<string> Log;
        public string Label;
        public DataInput Value = new DataInput();
        public FlowOutput Next = new FlowOutput();

        public override void Execute(NodeGraphExecution exec)
        {
            object v = exec.Runner.Evaluate(Value);
            Log.Add(v != null ? Label + "=" + v : Label);
            exec.Continue(Next);
        }
    }

    /// <summary>Outputs an incrementing number each time it's read.</summary>
    [Serializable]
    private class CounterNode : ValueNode
    {
        public int Count;

        public override object Evaluate(NodeGraphRunner runner, int outputPort)
        {
            return ++Count;
        }
    }

    /// <summary>Reads a Transform from its input and logs its name.</summary>
    [Serializable]
    private class TransformNameNode : FlowNode
    {
        public List<string> Log;
        public DataInput Target = new DataInput();

        public override void Execute(NodeGraphExecution exec)
        {
            Transform t = exec.Read<Transform>(Target);
            Log.Add(t != null ? t.name : "null");
            exec.Finish();
        }
    }

    private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (UnityEngine.Object o in cleanup)
        {
            if (o != null) UnityEngine.Object.DestroyImmediate(o);
        }
        cleanup.Clear();
    }

    private NodeGraphScript NewScript(params GraphNode[] nodes)
    {
        NodeGraphScript script = ScriptableObject.CreateInstance<NodeGraphScript>();
        script.name = "Test";
        script.Nodes.AddRange(nodes);
        script.EntryNode = nodes.Length > 0 ? 0 : -1;
        cleanup.Add(script);
        return script;
    }

    private static FlowOutput To(int target)
    {
        return new FlowOutput { Target = target };
    }

    // ---- Tests ------------------------------------------------------------------------------

    [Test]
    public void LinearChain_RunsInOrder_FiresExit_AndFinishes()
    {
        List<string> log = new List<string>();
        NodeGraphScript script = NewScript(
            new LogNode { Log = log, Label = "a", Next = To(1) },
            new LogNode { Log = log, Label = "b", Next = To(2) },
            new ExitNode { ExitId = "done" });

        NodeGraphRunner runner = new NodeGraphRunner(script);
        List<string> exits = new List<string>();
        bool finished = false;
        runner.ExitFired += exits.Add;
        runner.Finished += () => finished = true;
        runner.Start();

        CollectionAssert.AreEqual(new[] { "a", "b" }, log);
        CollectionAssert.AreEqual(new[] { "done" }, exits);
        Assert.IsTrue(finished);
        Assert.IsFalse(runner.IsRunning);
    }

    [Test]
    public void EmptyGraph_FinishesImmediately()
    {
        NodeGraphScript script = NewScript();
        NodeGraphRunner runner = new NodeGraphRunner(script);
        bool finished = false;
        runner.Finished += () => finished = true;
        runner.Start();
        Assert.IsTrue(finished);
    }

    [Test]
    public void Branch_UsesBoundSceneInput_ElseGraphDefault()
    {
        // 0 Branch(Compare(input >= 5)) → 1 Exit("high") / 2 Exit("low")
        NodeGraphScript script = NewScript(
            new BranchNode { Condition = DataInput.Connected(3), True = To(1), False = To(2) },
            new ExitNode { ExitId = "high" },
            new ExitNode { ExitId = "low" },
            new CompareNode { Operation = GraphCompareOp.GreaterOrEqual, A = DataInput.Connected(4), B = new DataInput(5) },
            new SceneInputNode { InputId = "score" });
        script.Inputs.Add(new GraphInputDefinition { Id = "score", Name = "Score", Type = GraphValueType.Int, Default = GraphValue.From(1) });

        List<string> exits = new List<string>();

        NodeGraphRunner withDefault = new NodeGraphRunner(script);
        withDefault.ExitFired += exits.Add;
        withDefault.Start();

        DictInputs inputs = new DictInputs();
        inputs.Values["score"] = 7;
        NodeGraphRunner withBinding = new NodeGraphRunner(script, inputs);
        withBinding.ExitFired += exits.Add;
        withBinding.Start();

        CollectionAssert.AreEqual(new[] { "low", "high" }, exits);
    }

    [Test]
    public void DataInputs_AreReEvaluatedOnEveryRead()
    {
        List<string> log = new List<string>();
        NodeGraphScript script = NewScript(
            new LogNode { Log = log, Label = "x", Value = DataInput.Connected(2), Next = To(1) },
            new LogNode { Log = log, Label = "y", Value = DataInput.Connected(2) },
            new CounterNode());

        new NodeGraphRunner(script).Start();

        CollectionAssert.AreEqual(new[] { "x=1", "y=2" }, log);
    }

    [Test]
    public void Wait_UsesScheduler_ThenContinues()
    {
        List<string> log = new List<string>();
        NodeGraphScript script = NewScript(
            new WaitNode { Duration = new DataInput(2f), Next = To(1) },
            new LogNode { Log = log, Label = "after" });

        ManualScheduler scheduler = new ManualScheduler();
        NodeGraphRunner runner = new NodeGraphRunner(script) { Scheduler = scheduler };
        runner.Start();

        Assert.IsTrue(runner.IsRunning);
        scheduler.Advance(1f);
        CollectionAssert.IsEmpty(log);
        scheduler.Advance(1f);
        CollectionAssert.AreEqual(new[] { "after" }, log);
        Assert.IsFalse(runner.IsRunning);
    }

    [Test]
    public void Stop_CancelsPendingWait_AndFiresNoExit()
    {
        NodeGraphScript script = NewScript(
            new WaitNode { Duration = new DataInput(1f), Next = To(1) },
            new ExitNode { ExitId = "done" });

        ManualScheduler scheduler = new ManualScheduler();
        NodeGraphRunner runner = new NodeGraphRunner(script) { Scheduler = scheduler };
        List<string> exits = new List<string>();
        bool stopped = false, finished = false;
        runner.ExitFired += exits.Add;
        runner.Stopped += () => stopped = true;
        runner.Finished += () => finished = true;

        runner.Start();
        runner.Stop();
        scheduler.Advance(5f);

        Assert.IsTrue(stopped);
        Assert.IsFalse(finished);
        CollectionAssert.IsEmpty(exits);
        Assert.AreEqual(0, runner.ActiveExecutions.Count);
    }

    [Test]
    public void Sequence_RunsAllOutputs_FinishesAfterSlowestThread()
    {
        List<string> log = new List<string>();
        NodeGraphScript script = NewScript(
            new SequenceNode { Outputs = new[] { To(1), To(2) } },
            new WaitNode { Duration = new DataInput(1f), Next = To(3) },
            new LogNode { Log = log, Label = "fast" },
            new LogNode { Log = log, Label = "slow" });

        ManualScheduler scheduler = new ManualScheduler();
        NodeGraphRunner runner = new NodeGraphRunner(script) { Scheduler = scheduler };
        bool finished = false;
        runner.Finished += () => finished = true;
        runner.Start();

        CollectionAssert.AreEqual(new[] { "fast" }, log);
        Assert.IsFalse(finished);
        scheduler.Advance(1f);
        CollectionAssert.AreEqual(new[] { "fast", "slow" }, log);
        Assert.IsTrue(finished);
    }

    [Test]
    public void SynchronousInfiniteLoop_IsStoppedWithError()
    {
        // Branch(true) → itself, forever.
        NodeGraphScript script = NewScript(new BranchNode { Condition = new DataInput(true), True = To(0) });
        NodeGraphRunner runner = new NodeGraphRunner(script);

        LogAssert.Expect(LogType.Error, new Regex("infinite loop"));
        runner.Start();

        Assert.IsFalse(runner.IsRunning);
    }

    [Test]
    public void SameScript_RunsConcurrentlyWithIndependentState()
    {
        NodeGraphScript script = NewScript(
            new WaitNode { Duration = DataInput.Connected(2), Next = To(1) },
            new ExitNode { ExitId = "done" },
            new SceneInputNode { InputId = "delay" });
        script.Inputs.Add(new GraphInputDefinition { Id = "delay", Type = GraphValueType.Float });

        ManualScheduler scheduler = new ManualScheduler();
        List<string> exits = new List<string>();

        DictInputs shortInputs = new DictInputs();
        shortInputs.Values["delay"] = 1f;
        DictInputs longInputs = new DictInputs();
        longInputs.Values["delay"] = 3f;

        NodeGraphRunner a = new NodeGraphRunner(script, shortInputs) { Scheduler = scheduler };
        NodeGraphRunner b = new NodeGraphRunner(script, longInputs) { Scheduler = scheduler };
        a.ExitFired += id => exits.Add("a");
        b.ExitFired += id => exits.Add("b");
        a.Start();
        b.Start();

        scheduler.Advance(1f);
        CollectionAssert.AreEqual(new[] { "a" }, exits);
        Assert.IsTrue(b.IsRunning);
        scheduler.Advance(2f);
        CollectionAssert.AreEqual(new[] { "a", "b" }, exits);
    }

    [Test]
    public void GameObjectInput_ReadAsTransform()
    {
        GameObject go = new GameObject("Captain");
        cleanup.Add(go);
        List<string> log = new List<string>();
        NodeGraphScript script = NewScript(
            new TransformNameNode { Log = log, Target = DataInput.Connected(1) },
            new SceneInputNode { InputId = "who" });
        script.Inputs.Add(new GraphInputDefinition { Id = "who", Type = GraphValueType.GameObject });

        DictInputs inputs = new DictInputs();
        inputs.Values["who"] = go;
        new NodeGraphRunner(script, inputs).Start();

        CollectionAssert.AreEqual(new[] { "Captain" }, log);
    }

    [Test]
    public void Subgraph_ReceivesParentInputs_AndMapsExitsToOutputs()
    {
        // Child: Branch(input "flag") → Exit("yes") / Exit("no")
        NodeGraphScript child = NewScript(
            new BranchNode { Condition = DataInput.Connected(3), True = To(1), False = To(2) },
            new ExitNode { ExitId = "yes" },
            new ExitNode { ExitId = "no" },
            new SceneInputNode { InputId = "flag" });
        child.Inputs.Add(new GraphInputDefinition { Id = "flag", Type = GraphValueType.Bool });
        child.Exits.Add(new GraphExitDefinition { Id = "yes", Name = "Yes" });
        child.Exits.Add(new GraphExitDefinition { Id = "no", Name = "No" });

        // Parent: RunGraph(child, flag = parent input "p") → yes: Log "Y" / no: Log "N"
        List<string> log = new List<string>();
        NodeGraphScript parent = NewScript(
            new RunGraphScriptNode
            {
                Script = child,
                Inputs = { new SubgraphInputBinding { InputId = "flag", Source = DataInput.Connected(3) } },
                Exits =
                {
                    new SubgraphExitBinding { ExitId = "yes", Output = To(1) },
                    new SubgraphExitBinding { ExitId = "no", Output = To(2) }
                }
            },
            new LogNode { Log = log, Label = "Y" },
            new LogNode { Log = log, Label = "N" },
            new SceneInputNode { InputId = "p" });
        parent.Inputs.Add(new GraphInputDefinition { Id = "p", Type = GraphValueType.Bool });

        DictInputs on = new DictInputs();
        on.Values["p"] = true;
        new NodeGraphRunner(parent, on).Start();
        new NodeGraphRunner(parent).Start(); // default false

        CollectionAssert.AreEqual(new[] { "Y", "N" }, log);
    }

    [Test]
    public void StoppingParent_StopsRunningSubgraph()
    {
        NodeGraphScript child = NewScript(
            new WaitNode { Duration = new DataInput(1f), Next = To(1) },
            new ExitNode { ExitId = "done" });
        List<string> log = new List<string>();
        NodeGraphScript parent = NewScript(
            new RunGraphScriptNode { Script = child, Exits = { new SubgraphExitBinding { ExitId = "done", Output = To(1) } } },
            new LogNode { Log = log, Label = "after" });

        ManualScheduler scheduler = new ManualScheduler();
        NodeGraphRunner runner = new NodeGraphRunner(parent) { Scheduler = scheduler };
        runner.Start();
        runner.Stop();
        scheduler.Advance(2f);

        CollectionAssert.IsEmpty(log);
    }
}
