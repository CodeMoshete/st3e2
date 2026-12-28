public class StopPointingNpcAtPlayerAction : NpcBaseAction
{
    public PointNpcAtPlayerAction TargetAction;
    public CustomAction NextAction;

    public override void Initiate()
    {
        if (TargetAction != null)
        {
            TargetAction.StopPointingAtPlayer();
        }

        if (NextAction != null)
        {
            NextAction.Initiate();
        }
    }
}
