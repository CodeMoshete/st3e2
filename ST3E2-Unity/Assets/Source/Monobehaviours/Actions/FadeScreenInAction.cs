using UnityEngine;

public class FadeScreenInAction : CustomAction
{
    public OVRScreenFade ScreenFade;
    public CustomAction OnStart;
    public CustomAction OnComplete;
    public float Delay;
    public float Duration;
    private float totalDuration;
    private bool isInitialized;

    public override void Initiate()
    {
        if (ScreenFade == null)
        {
            GameObject screenFadeObj = GameObject.Find("CenterEyeAnchor");
            if (screenFadeObj != null)
            {
                ScreenFade = screenFadeObj.GetComponent<OVRScreenFade>();
            }
        }
        
        if (ScreenFade != null)
        {
            totalDuration = Duration;
            isInitialized = true;
        }

        if (OnStart != null)
        {
            OnStart.Initiate();
        }
    }

    public void Update()
    {
        if (isInitialized)
        {
            float dt = Time.deltaTime;
            if (Delay > 0)
            {
                Delay -= dt;
                return;
            }

            bool isComplete = false;
            Duration -= dt;
            if (Duration <= 0f)
            {
                Duration = 0f;
                isInitialized = false;
                if (OnComplete != null)
                {
                    OnComplete.Initiate();
                    isComplete = true;
                }
            }

            float pct = Duration / totalDuration;
            ScreenFade.SetExplicitFade(pct);

            if (isComplete)
            {
                Duration = totalDuration;
            }
        }
    }
}
