public class SetTimeOfDayAction : CustomAction
{
    public string TimeOfDay;
    public bool PauseTime;
    public bool UnpauseTime;
    public CustomAction NextAction;

    public override void Initiate()
    {
        base.Initiate();

        if (!string.IsNullOrEmpty(TimeOfDay))
        {
            Service.TimeOfDay.CurrentFormattedTime = TimeOfDay;
        }

        if (PauseTime)
        {
            Service.TimeOfDay.Pause();
        }

        if (UnpauseTime)
        {
            Service.TimeOfDay.Unpause();
        }

        if (NextAction != null)
        {
            NextAction.Initiate();
        }
    }
}
