using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SetGameObjectActiveAction : CustomAction
{
    public List<GameObject> Targets;
    public List<string> DynamicTargets;
    public CustomAction OnDone;
    public bool SetActive;

    public override void Initiate()
    {
        for (int i = 0, count = Targets.Count; i < count; ++i)
        {
            Targets[i].SetActive(SetActive);
        }

        for (int i = 0, count = DynamicTargets.Count; i < count; ++i)
        {
            GameObject dynamicTarget = GameObject.Find(DynamicTargets[i]);
            if (dynamicTarget == null)
            {
                // Really bad, but the only real easy way to find inactive GameObjects.
                dynamicTarget = 
                    Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.name == DynamicTargets[i]);
            }
            
            if (dynamicTarget != null)
            {
                dynamicTarget.SetActive(SetActive);
            }
        }

        if (OnDone != null)
        {
            OnDone.Initiate();
        }
    }
}
