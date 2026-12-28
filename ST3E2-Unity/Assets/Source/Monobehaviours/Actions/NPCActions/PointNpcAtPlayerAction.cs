using System;
using UnityEngine;

public class PointNpcAtPlayerAction : NpcBaseAction
{
    public CustomAction NextAction;
    private Transform player;

    public override void Initiate()
    {
        base.Initiate();

        player = GameObject.Find("OVRPlayerController").transform;

        Service.UpdateManager.AddObserver(OnUpdate);

        if (NextAction != null)
        {
            NextAction.Initiate();
        }
    }

    private void OnUpdate(float dt)
    {
        Vector3 currentRotation = TargetEntity.transform.eulerAngles;
        // currentRotation.y = TargetNode.eulerAngles.y;
        Vector3 vectorToPlayer = player.position - TargetEntity.transform.position;
        float angle = (float)Math.Atan2(vectorToPlayer.x, vectorToPlayer.z) * Mathf.Rad2Deg;
        currentRotation.y = angle;
        TargetEntity.transform.eulerAngles = currentRotation;
    }

    public void StopPointingAtPlayer()
    {
        Service.UpdateManager.RemoveObserver(OnUpdate);
    }
}
