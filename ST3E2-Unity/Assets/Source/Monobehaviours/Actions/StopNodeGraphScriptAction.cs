/// <summary>Stops every run of a node graph script started by Target. No exits fire. Then continues.</summary>
public class StopNodeGraphScriptAction : CustomAction
{
    public ExecuteNodeGraphScriptAction Target;
    public CustomAction NextAction;

    public override void Initiate()
    {
        if (Target != null) Target.Stop();
        if (NextAction != null) NextAction.Initiate();
    }
}
