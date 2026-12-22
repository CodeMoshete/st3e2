using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The cookie for EventId.ShowChoiceDialogue: everything MultiDialoguePanel needs, independent of who
/// asked. Sent by ShowBranchingDialogueAction and by the node graph's Show Branching Dialogue node.
/// The panel calls exactly one of <see cref="OnOptionSelected"/> or <see cref="OnTimeOut"/>.
/// </summary>
public class ChoiceDialogueData
{
    public string Prompt;
    public Sprite ProfileImage;
    public float TimeLimit;
    /// <summary>Up to 4, mapped to thumbstick up/right/down/left.</summary>
    public List<string> OptionTexts = new List<string>();
    public Action<int> OnOptionSelected;
    public Action OnTimeOut;
}
