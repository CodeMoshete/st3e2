using System.Collections.Generic;
using Meta.XR.MRUtilityKit.SceneDecorator;
using UnityEngine;
using UnityEngine.Video;

public class NavigateToNodeAction : NpcBaseAction
{
    private const string ICON_RESOURCE_NAME = "ObjectiveIcon";
    private const float PLAYER_HEIGHT = 1f;
    
    public string NavNetworkName;
    public List<string> NavNodeNames;
    public bool CancelIfOccupied;
    public bool ShowNavMarkerOnArrive; // For prompting the player to follow.
    public CustomAction NextAction;
    public CustomAction OnArrivedAtDestination;
    public CustomAction OnPlayerArrived;

    private bool npcArrived;
    private Vector3 targetNodePos;
    // private float sqrNavNodeRange;
    private bool playerInRange;
    private Transform player;
    private GameObject ObjectiveIcon;

    public override void Initiate()
    {
        base.Initiate();

        List<NavNode> validNodes = new List<NavNode>();
        for (int i = 0, count = NavNodeNames.Count; i < count; ++i)
        {
            NavNetwork targetNetwork =
            Service.NavWorldManager.CurrentNavWorld.GetNetworkByName(NavNetworkName);

            NavNode node = targetNetwork.GetNodeByName(NavNodeNames[i]);

            NavNodeAttribute occupied = node.GetAttribute("occupied");
            if (!CancelIfOccupied || occupied == null || !occupied.Value)
            {
                validNodes.Add(node);
            }
        }

        int numValidNodes = validNodes.Count;
        if (numValidNodes == 0)
        {
            PerformNextAction();
            return;
        }

        NavNode targetNode = validNodes[Random.Range(0, numValidNodes)];

        NavWorld navWorld = Service.NavWorldManager.CurrentNavWorld;
        NodeNavigationComponent NavComponent = TargetEntity.NavComponent;
        NavComponent.NavigationQueue = navWorld.Navigate(
            NavComponent.CurrentNavNetwork,
            NavComponent.CurrentNode.name,
            NavNetworkName,
            targetNode.name);

        NavComponent.OnFinalDestinationReached = OnFinalDestinationReached;
        NavComponent.FinalDestination = targetNode;

        if (OnPlayerArrived != null)
        {
            player = GameObject.Find("OVRPlayerController").transform;
            targetNodePos = targetNode.transform.position;
            // sqrNavNodeRange = targetNode.TriggerRadius * targetNode.TriggerRadius;
            Service.UpdateManager.AddObserver(OnUpdate);
        }

        PerformNextAction();
    }

    private void OnUpdate(float dt)
    {
        if (player == null)
        {
            // The scene may have switched mid-script.
            player = GameObject.Find("OVRPlayerController").transform;
        }
        
        Vector3 npcPosition = TargetEntity.transform.position;
        float playerDist = Vector3.SqrMagnitude(npcPosition - player.position);
        playerInRange = playerDist <= 1.3f;//sqrNavNodeRange;

        if (npcArrived && playerInRange)
        {
            PlayerArrived();
        }
    }

    private void ShowObjectiveIcon()
    {
        Vector3 spawnPos = targetNodePos;
        spawnPos.y += PLAYER_HEIGHT;
        ObjectiveIcon = Instantiate(Resources.Load<GameObject>(ICON_RESOURCE_NAME), spawnPos, Quaternion.identity);
    }

    private void HideObjectiveIcon()
    {
        if (ObjectiveIcon != null)
        {
            Destroy(ObjectiveIcon);
            ObjectiveIcon = null;
        }
    }

    private void PlayerArrived()
    {
        if (npcArrived)
        {
            HideObjectiveIcon();
            OnPlayerArrived.Initiate();
            Service.UpdateManager.RemoveObserver(OnUpdate);
        }
    }

    private void OnFinalDestinationReached()
    {
        npcArrived = true;

        if (OnArrivedAtDestination != null)
        {
            OnArrivedAtDestination.Initiate();
        }

        if (OnPlayerArrived != null)
        {
            if (playerInRange)
            {
                PlayerArrived();
            }
            else if (ShowNavMarkerOnArrive)
            {
                ShowObjectiveIcon();
            }
        }
    }

    private void PerformNextAction()
    {
        if (NextAction != null)
        {
            NextAction.Initiate();
        }
    }
}
