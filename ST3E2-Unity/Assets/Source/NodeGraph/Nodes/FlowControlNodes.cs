using System;

/// <summary>Ends this thread and fires a named exit on the host, e.g. a bridge action's OnComplete.</summary>
[Serializable]
public class ExitNode : FlowNode
{
    public string ExitId;

    public override void Execute(NodeGraphExecution exec)
    {
        exec.Runner.FireExit(ExitId);
        exec.Finish();
    }
}

/// <summary>Follows True or False depending on a bool input.</summary>
[Serializable]
public class BranchNode : FlowNode
{
    public DataInput Condition = new DataInput(false);
    public FlowOutput True = new FlowOutput();
    public FlowOutput False = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        exec.Continue(exec.Read<bool>(Condition) ? True : False);
    }
}

/// <summary>Waits Duration seconds, then continues. Same as WaitAction.</summary>
[Serializable]
public class WaitNode : FlowNode
{
    public DataInput Duration = new DataInput(1f);
    public FlowOutput Next = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        exec.Delay(exec.Read<float>(Duration), () => exec.Continue(Next));
    }
}

/// <summary>Runs every connected output in order, as parallel threads. Same as MultiAction.</summary>
[Serializable]
public class SequenceNode : FlowNode
{
    public FlowOutput[] Outputs = new FlowOutput[0];

    public override void Execute(NodeGraphExecution exec)
    {
        for (int i = 0; i < Outputs.Length; i++)
        {
            exec.Fork(Outputs[i]);
        }
        exec.Finish();
    }
}

/// <summary>Sends an EventManager event. The cookie is whatever is wired in, or null.</summary>
[Serializable]
public class SendEventNode : FlowNode
{
    public EventId Event;
    public DataInput Cookie = new DataInput();
    public FlowOutput Next = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        Service.EventManager.SendEvent(Event, exec.Runner.Evaluate(Cookie));
        exec.Continue(Next);
    }
}

/// <summary>Plays a one-shot clip at a Transform's position, or at the main camera if none is wired.</summary>
[Serializable]
public class PlayAudioClipNode : FlowNode
{
    public DataInput Clip = new DataInput();
    public DataInput Position = new DataInput();
    public DataInput Volume = new DataInput(1f);
    public FlowOutput Next = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        UnityEngine.AudioClip clip = exec.Read<UnityEngine.AudioClip>(Clip);
        if (clip != null)
        {
            UnityEngine.Transform at = exec.Read<UnityEngine.Transform>(Position);
            if (at == null && UnityEngine.Camera.main != null) at = UnityEngine.Camera.main.transform;
            UnityEngine.AudioSource.PlayClipAtPoint(clip, at != null ? at.position : UnityEngine.Vector3.zero, exec.Read<float>(Volume));
        }
        exec.Continue(Next);
    }
}
