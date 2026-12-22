using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Behaviour-parity tests for the graph dialogue nodes, against ShowLinearDialogueAction and
/// ShowBranchingDialogueAction. They watch the real EventManager events the HUD panels listen to, and
/// drive input through a fake DialogueControls.
/// </summary>
public class DialogueNodeTests
{
    private class FakeControls : DialogueControls.IControls
    {
        public readonly List<Action<TouchpadUpdate>> Touch = new List<Action<TouchpadUpdate>>();
        public readonly List<Action<TriggerUpdate>> Trigger = new List<Action<TriggerUpdate>>();
        public void SetTouchObserver(Action<TouchpadUpdate> c) { Touch.Add(c); }
        public void RemoveTouchObserver(Action<TouchpadUpdate> c) { Touch.Remove(c); }
        public void SetTriggerObserver(Action<TriggerUpdate> c) { Trigger.Add(c); }
        public void RemoveTriggerObserver(Action<TriggerUpdate> c) { Trigger.Remove(c); }

        // Like ControlsManager: only the most recent observer receives input.
        public void Press() { Trigger[Trigger.Count - 1](new TriggerUpdate { TriggerClicked = true, TriggerPressState = true }); }
    }

    private class ManualScheduler : INodeGraphScheduler
    {
        public readonly List<Action> Pending = new List<Action>();
        public void Schedule(float seconds, Action callback) { Pending.Add(callback); }
        public void FlushAll() { Action[] p = Pending.ToArray(); Pending.Clear(); foreach (Action a in p) a(); }
    }

    private FakeControls controls;
    private ManualScheduler scheduler;
    private List<string> events;
    private ChoiceDialogueData lastChoice;
    private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();

    private bool OnShowText(object cookie) { events.Add("show:" + ((LinearDialogueData)cookie).DialogueText); return false; }
    private bool OnDismissText(object cookie) { events.Add("dismiss"); return false; }
    private bool OnShowChoice(object cookie) { lastChoice = (ChoiceDialogueData)cookie; events.Add("choice"); return false; }
    private bool OnDismissChoice(object cookie) { events.Add("dismissChoice"); return false; }

    [SetUp]
    public void SetUp()
    {
        controls = new FakeControls();
        DialogueControls.Current = controls;
        scheduler = new ManualScheduler();
        events = new List<string>();
        lastChoice = null;
        Service.EventManager.AddListener(EventId.ShowDialogueText, OnShowText);
        Service.EventManager.AddListener(EventId.DialogueTextDismissed, OnDismissText);
        Service.EventManager.AddListener(EventId.ShowChoiceDialogue, OnShowChoice);
        Service.EventManager.AddListener(EventId.ChoiceDialogueDismissed, OnDismissChoice);
    }

    [TearDown]
    public void TearDown()
    {
        DialogueControls.Current = DialogueControls.Default;
        Service.EventManager.RemoveListener(EventId.ShowDialogueText, OnShowText);
        Service.EventManager.RemoveListener(EventId.DialogueTextDismissed, OnDismissText);
        Service.EventManager.RemoveListener(EventId.ShowChoiceDialogue, OnShowChoice);
        Service.EventManager.RemoveListener(EventId.ChoiceDialogueDismissed, OnDismissChoice);
        foreach (UnityEngine.Object o in cleanup) if (o != null) UnityEngine.Object.DestroyImmediate(o);
        cleanup.Clear();
    }

    private static LinearDialogueLine Line(string text, float delay = 0f, float duration = 0f)
    {
        return new LinearDialogueLine { DialogueText = new DataInput(text), ShowDelay = new DataInput(delay), ShowDuration = new DataInput(duration) };
    }

    private NodeGraphRunner Run(params GraphNode[] nodes)
    {
        NodeGraphScript script = ScriptableObject.CreateInstance<NodeGraphScript>();
        cleanup.Add(script);
        script.Nodes.AddRange(nodes);
        script.EntryNode = 0;
        NodeGraphRunner runner = new NodeGraphRunner(script) { Scheduler = scheduler };
        runner.ExitFired += id => events.Add("exit:" + id);
        runner.Start();
        return runner;
    }

    [Test]
    public void Linear_TriggerAdvances_ThenDismissesAndCompletes()
    {
        Run(new ShowLinearDialogueNode { Lines = { Line("A"), Line("B") }, OnComplete = new FlowOutput { Target = 1 } },
            new ExitNode { ExitId = "done" });

        CollectionAssert.AreEqual(new[] { "show:A" }, events);
        controls.Press();
        controls.Press();
        CollectionAssert.AreEqual(new[] { "show:A", "show:B", "dismiss", "exit:done" }, events);
        Assert.AreEqual(0, controls.Trigger.Count, "trigger observer removed");
    }

    [Test]
    public void Linear_OnStartFiresImmediately()
    {
        Run(new ShowLinearDialogueNode { Lines = { Line("A") }, OnStart = new FlowOutput { Target = 1 } },
            new ExitNode { ExitId = "started" });
        CollectionAssert.AreEqual(new[] { "show:A", "exit:started" }, events);
    }

    [Test]
    public void Linear_TimedLine_AdvancesWithoutTrigger()
    {
        Run(new ShowLinearDialogueNode { Lines = { Line("A", duration: 2f) } });
        controls.Press(); // ignored: ShowDuration > 0
        CollectionAssert.AreEqual(new[] { "show:A" }, events);
        scheduler.FlushAll();
        CollectionAssert.AreEqual(new[] { "show:A", "dismiss" }, events);
    }

    [Test]
    public void Linear_SingleLineDelay_IsHonoured()
    {
        Run(new ShowLinearDialogueNode { Lines = { Line("A", delay: 1f) } });
        CollectionAssert.IsEmpty(events, "the 2026-11-16 fix: first-line delay applies to single-line dialogue");
        scheduler.FlushAll();
        CollectionAssert.AreEqual(new[] { "show:A" }, events);
    }

    [Test]
    public void Linear_DelayedNextLine_DismissesForGap_AndIgnoresExtraPresses()
    {
        Run(new ShowLinearDialogueNode { Lines = { Line("A"), Line("B", delay: 1f) } });
        controls.Press();
        controls.Press(); // during the gap: must not skip ahead
        CollectionAssert.AreEqual(new[] { "show:A", "dismiss" }, events);
        scheduler.FlushAll();
        CollectionAssert.AreEqual(new[] { "show:A", "dismiss", "show:B" }, events);
    }

    [Test]
    public void Linear_ChainedIntoLinear_KeepsPanelUp()
    {
        Run(new ShowLinearDialogueNode { Lines = { Line("A") }, OnComplete = new FlowOutput { Target = 1 } },
            new ShowLinearDialogueNode { Lines = { Line("B") } });
        controls.Press();
        CollectionAssert.AreEqual(new[] { "show:A", "show:B" }, events, "no dismiss between chained dialogues");
        controls.Press();
        CollectionAssert.AreEqual(new[] { "show:A", "show:B", "dismiss" }, events);
    }

    [Test]
    public void Linear_LockMovement_SwallowsTouchUntilDone()
    {
        Run(new ShowLinearDialogueNode { LockMovement = new DataInput(true), Lines = { Line("A") } });
        Assert.AreEqual(1, controls.Touch.Count);
        controls.Press();
        Assert.AreEqual(0, controls.Touch.Count);
    }

    [Test]
    public void Linear_Stop_RemovesObservers_AndDismisses()
    {
        NodeGraphRunner runner = Run(new ShowLinearDialogueNode { LockMovement = new DataInput(true), Lines = { Line("A"), Line("B") } });
        runner.Stop();
        Assert.AreEqual(0, controls.Trigger.Count);
        Assert.AreEqual(0, controls.Touch.Count);
        CollectionAssert.AreEqual(new[] { "show:A", "dismiss" }, events);
    }

    [Test]
    public void Branching_SendsChoiceData_AndFollowsSelectedOption()
    {
        Run(new ShowBranchingDialogueNode
            {
                Prompt = new DataInput("Well?"),
                TimeLimit = new DataInput(5f),
                Options =
                {
                    new BranchingDialogueOption { OptionText = new DataInput("Yes"), OnSelected = new FlowOutput { Target = 1 } },
                    new BranchingDialogueOption { OptionText = new DataInput("No"), OnSelected = new FlowOutput { Target = 2 } }
                }
            },
            new ExitNode { ExitId = "yes" },
            new ExitNode { ExitId = "no" });

        Assert.IsNotNull(lastChoice);
        Assert.AreEqual("Well?", lastChoice.Prompt);
        Assert.AreEqual(5f, lastChoice.TimeLimit);
        CollectionAssert.AreEqual(new[] { "Yes", "No" }, lastChoice.OptionTexts);

        lastChoice.OnOptionSelected(1);
        lastChoice.OnOptionSelected(0); // late or duplicate callbacks are ignored
        CollectionAssert.AreEqual(new[] { "choice", "dismissChoice", "exit:no" }, events);
    }

    [Test]
    public void Branching_TimeOut_FollowsOnTimeRanOut()
    {
        Run(new ShowBranchingDialogueNode
            {
                ShowDelay = new DataInput(1f),
                Options = { new BranchingDialogueOption { OptionText = new DataInput("Yes") } },
                OnTimeRanOut = new FlowOutput { Target = 1 }
            },
            new ExitNode { ExitId = "timeout" });

        CollectionAssert.IsEmpty(events, "waits ShowDelay");
        scheduler.FlushAll();
        lastChoice.OnTimeOut();
        CollectionAssert.AreEqual(new[] { "choice", "dismissChoice", "exit:timeout" }, events);
    }

    [Test]
    public void BranchingAction_StillDrivesPanelThroughChoiceData()
    {
        GameObject go = new GameObject("Branching");
        cleanup.Add(go);
        ShowBranchingDialogueAction action = go.AddComponent<ShowBranchingDialogueAction>();
        action.Prompt = "Legacy?";
        action.Options = new List<DialogueOption> { new DialogueOption("One", null), new DialogueOption("Two", null) };
        action.Initiate();

        Assert.IsNotNull(lastChoice);
        Assert.AreEqual("Legacy?", lastChoice.Prompt);
        CollectionAssert.AreEqual(new[] { "One", "Two" }, lastChoice.OptionTexts);
        lastChoice.OnOptionSelected(0);
        CollectionAssert.AreEqual(new[] { "choice", "dismissChoice" }, events);
    }
}
