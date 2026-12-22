using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The input hooks the dialogue nodes use. By default this forwards to Service.Controls. Tests swap in a
/// fake, because creating ControlsManager in edit mode spawns an "Engine" GameObject in the open scene.
/// </summary>
public static class DialogueControls
{
    public interface IControls
    {
        void SetTouchObserver(Action<TouchpadUpdate> callback);
        void RemoveTouchObserver(Action<TouchpadUpdate> callback);
        void SetTriggerObserver(Action<TriggerUpdate> callback);
        void RemoveTriggerObserver(Action<TriggerUpdate> callback);
    }

    private class ServiceControls : IControls
    {
        public void SetTouchObserver(Action<TouchpadUpdate> callback) { Service.Controls.SetTouchObserver(callback); }
        public void RemoveTouchObserver(Action<TouchpadUpdate> callback) { Service.Controls.RemoveTouchObserver(callback); }
        public void SetTriggerObserver(Action<TriggerUpdate> callback) { Service.Controls.SetTriggerObserver(callback); }
        public void RemoveTriggerObserver(Action<TriggerUpdate> callback) { Service.Controls.RemoveTriggerObserver(callback); }
    }

    public static readonly IControls Default = new ServiceControls();
    public static IControls Current = Default;
}

/// <summary>One line of a Show Linear Dialogue node. Each field is a port with an inline value.</summary>
[Serializable]
public class LinearDialogueLine
{
    public DataInput CharacterIcon = new DataInput();
    public DataInput DialogueText = new DataInput("");
    public DataInput ShowDelay = new DataInput(0f);
    public DataInput ShowDuration = new DataInput(0f);
}

/// <summary>
/// Graph version of ShowLinearDialogueAction, with the same behaviour:
/// - OnStart fires immediately on entry, alongside the dialogue.
/// - Each line waits its ShowDelay, then shows. It advances after ShowDuration, or on a trigger press
///   when ShowDuration &lt;= 0. When the next line has a delay, the panel is dismissed for the gap.
/// - LockMovement swallows touchpad input while the dialogue runs.
/// - If OnComplete leads straight into another linear dialogue node, the panel stays up.
/// Values are read from their ports each time a line is shown.
/// </summary>
[Serializable]
public class ShowLinearDialogueNode : FlowNode
{
    public DataInput LockMovement = new DataInput(false);
    public List<LinearDialogueLine> Lines = new List<LinearDialogueLine>();
    public FlowOutput OnStart = new FlowOutput();
    public FlowOutput OnComplete = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        if (Lines.Count == 0)
        {
            Debug.LogWarning(exec.Runner.Describe() + ": Show Linear Dialogue has no lines.");
            exec.Fork(OnStart);
            exec.Continue(OnComplete);
            return;
        }
        new Run(this, exec).Begin();
    }

    private bool LeadsIntoLinearDialogue(NodeGraphRunner runner)
    {
        return OnComplete.IsConnected && runner.Script.Nodes[OnComplete.Target] is ShowLinearDialogueNode;
    }

    /// <summary>Per-execution state: the mutable fields ShowLinearDialogueAction keeps on itself.</summary>
    private class Run
    {
        private readonly ShowLinearDialogueNode node;
        private readonly NodeGraphExecution exec;
        private readonly DialogueControls.IControls controls = DialogueControls.Current;
        private int index;
        private float currentDuration;
        private bool lockedMovement;
        private bool observing;
        private bool waitingForNextLine;

        public Run(ShowLinearDialogueNode node, NodeGraphExecution exec)
        {
            this.node = node;
            this.exec = exec;
            exec.Cancelled += OnCancelled;
        }

        public void Begin()
        {
            index = 0;
            exec.Delay(exec.Read<float>(node.Lines[0].ShowDelay), ShowNext);
            exec.Fork(node.OnStart);
        }

        private void ShowNext()
        {
            if (index == 0)
            {
                lockedMovement = exec.Read<bool>(node.LockMovement);
                if (lockedMovement) controls.SetTouchObserver(OnTouch);
                controls.SetTriggerObserver(OnTrigger);
                observing = true;
            }

            LinearDialogueLine line = node.Lines[index];
            LinearDialogueData data = new LinearDialogueData
            {
                CharacterIcon = exec.Read<Sprite>(line.CharacterIcon),
                DialogueText = exec.Read<string>(line.DialogueText),
                ShowDelay = exec.Read<float>(line.ShowDelay),
                ShowDuration = exec.Read<float>(line.ShowDuration)
            };
            currentDuration = data.ShowDuration;
            if (currentDuration > 0f)
            {
                exec.Delay(currentDuration, CheckNextStartTime);
            }

            Service.EventManager.SendEvent(EventId.ShowDialogueText, data);
            index++;
        }

        private void OnTouch(TouchpadUpdate update)
        {
            // Intentionally empty: swallows movement input.
        }

        private void OnTrigger(TriggerUpdate update)
        {
            // waitingForNextLine: unlike ShowLinearDialogueAction, a second press during the gap before a
            // delayed line doesn't skip ahead twice.
            if (!exec.IsDone && !waitingForNextLine && update.TriggerClicked && currentDuration <= 0f)
            {
                CheckNextStartTime();
            }
        }

        private void CheckNextStartTime()
        {
            if (index < node.Lines.Count)
            {
                float nextDelay = exec.Read<float>(node.Lines[index].ShowDelay);
                if (nextDelay > 0f)
                {
                    Service.EventManager.SendEvent(EventId.DialogueTextDismissed, null);
                    waitingForNextLine = true;
                    exec.Delay(nextDelay, () => { waitingForNextLine = false; TriggerContinue(); });
                    return;
                }
            }
            TriggerContinue();
        }

        private void TriggerContinue()
        {
            if (index < node.Lines.Count)
            {
                ShowNext();
                return;
            }

            RemoveObservers();
            if (!node.LeadsIntoLinearDialogue(exec.Runner))
            {
                Service.EventManager.SendEvent(EventId.DialogueTextDismissed, null);
            }
            exec.Continue(node.OnComplete);
        }

        private void RemoveObservers()
        {
            if (!observing) return;
            observing = false;
            if (lockedMovement) controls.RemoveTouchObserver(OnTouch);
            controls.RemoveTriggerObserver(OnTrigger);
        }

        private void OnCancelled()
        {
            RemoveObservers();
            Service.EventManager.SendEvent(EventId.DialogueTextDismissed, null);
        }
    }
}

/// <summary>One option of a Show Branching Dialogue node.</summary>
[Serializable]
public class BranchingDialogueOption
{
    public DataInput OptionText = new DataInput("");
    public FlowOutput OnSelected = new FlowOutput();
}

/// <summary>
/// Graph version of ShowBranchingDialogueAction, with the same behaviour: after ShowDelay it raises
/// ShowChoiceDialogue for MultiDialoguePanel, with up to 4 options (thumbstick up/right/down/left) and an
/// optional TimeLimit. Selecting an option or timing out dismisses the panel, then follows that option's
/// output or OnTimeRanOut.
/// </summary>
[Serializable]
public class ShowBranchingDialogueNode : FlowNode
{
    public const int MaxOptions = 4;

    public DataInput Prompt = new DataInput("");
    public DataInput ProfileImage = new DataInput();
    public DataInput ShowDelay = new DataInput(0f);
    public DataInput TimeLimit = new DataInput(0f);
    public List<BranchingDialogueOption> Options = new List<BranchingDialogueOption>();
    public FlowOutput OnTimeRanOut = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        bool shown = false;
        exec.Cancelled += () =>
        {
            if (shown) Service.EventManager.SendEvent(EventId.ChoiceDialogueDismissed, null);
        };

        exec.Delay(exec.Read<float>(ShowDelay), () =>
        {
            ChoiceDialogueData data = new ChoiceDialogueData
            {
                Prompt = exec.Read<string>(Prompt),
                ProfileImage = exec.Read<Sprite>(ProfileImage),
                TimeLimit = exec.Read<float>(TimeLimit),
                OnOptionSelected = optionIndex =>
                {
                    if (exec.IsDone || optionIndex < 0 || optionIndex >= Options.Count) return;
                    Service.EventManager.SendEvent(EventId.ChoiceDialogueDismissed, null);
                    exec.Continue(Options[optionIndex].OnSelected);
                },
                OnTimeOut = () =>
                {
                    if (exec.IsDone) return;
                    Service.EventManager.SendEvent(EventId.ChoiceDialogueDismissed, null);
                    exec.Continue(OnTimeRanOut);
                }
            };
            int count = Mathf.Min(Options.Count, MaxOptions);
            for (int i = 0; i < count; i++)
            {
                data.OptionTexts.Add(exec.Read<string>(Options[i].OptionText));
            }

            shown = true;
            Service.EventManager.SendEvent(EventId.ShowChoiceDialogue, data);
        });
    }
}
