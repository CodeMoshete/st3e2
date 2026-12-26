using UnityEngine;

public class OnEnabledAction : MonoBehaviour
{
    public CustomAction NextAction;

    public void OnEnable()
    {
        if (NextAction != null)
        {
            NextAction.Initiate();
        }
    }
}
