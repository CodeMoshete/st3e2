using UnityEngine;
using System;
using System.Collections.Generic;

[Serializable]
public struct StorySegment
{
    public string CheckpointName;
    public GameObject ScriptActionSequence;
}

public class StoryManager : MonoBehaviour
{
    private const string STORY_CHECKPOINT_KEY = "StoryCheckpoint";
    [SerializeField]
    public List<StorySegment> StorySegments;
    private GameObject currentStorySegment;

    private static StoryManager _instance;
    public static StoryManager Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject storyManagerObj = GameObject.Instantiate(Resources.Load<GameObject>("Story/StoryManager"));
                _instance = storyManagerObj.GetComponent<StoryManager>();
            }
            return _instance;
        }
    }

    private void Start()
    {
        DontDestroyOnLoad(gameObject);

        if (StorySegments.Count > 0)
        {
            string currentCheckpoint = Service.PlayerData.GetString(STORY_CHECKPOINT_KEY);
            if (string.IsNullOrEmpty(currentCheckpoint))
            {
                currentCheckpoint = StorySegments[0].CheckpointName;
            }

            LoadNewStorySegment(currentCheckpoint);
        }
    }

    public void LoadNewStorySegment(string newSegmentName)
    {
        for (int i = 0, count = StorySegments.Count; i < count; ++i)
        {
            StorySegment segment = StorySegments[i];
            if (segment.CheckpointName == newSegmentName)
            {
                GameObject.Destroy(currentStorySegment); // Destroy the old segment.
                currentStorySegment = GameObject.Instantiate(segment.ScriptActionSequence);
            }
        }
    }
}
