using System;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace NodeGraphEditor
{
    /// <summary>
    /// Graph version of ShowLinearDialogueAction. Add DialogueLine blocks for the lines, in order.
    /// Each line field is a port with an inline value, so it can also be wired, e.g. a Sprite scene input
    /// into the icon.
    /// </summary>
    [Serializable]
    [NodeWidth(460)]
    public class ShowLinearDialogue : ScriptContextNode
    {
        protected override void DefineContextPorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
            Ports.Data(context, "LockMovement", false, "Lock Movement");
            Ports.FlowOutput(context, "OnStart", "On Start");
            Ports.FlowOutput(context, "OnComplete", "On Complete");
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            ShowLinearDialogueNode node = new ShowLinearDialogueNode
            {
                LockMovement = builder.Data(this, "LockMovement"),
                OnStart = builder.Flow(this, "OnStart"),
                OnComplete = builder.Flow(this, "OnComplete")
            };

            foreach (BlockNode block in blockNodes)
            {
                if (!(block is DialogueLine)) continue;
                node.Lines.Add(new LinearDialogueLine
                {
                    DialogueText = builder.Data(block, "Text"),
                    CharacterIcon = builder.Data(block, "Icon"),
                    ShowDelay = builder.Data(block, "ShowDelay"),
                    ShowDuration = builder.Data(block, "ShowDuration")
                });
            }

            if (node.Lines.Count == 0)
            {
                builder.Log.Warning("Show Linear Dialogue has no DialogueLine blocks.", this);
            }
            return node;
        }
    }

    /// <summary>One line of dialogue. ShowDuration &lt;= 0 waits for a trigger press.</summary>
    [Serializable]
    [UseWithContext(typeof(ShowLinearDialogue))]
    [MultilinePorts("Text")]
    public class DialogueLine : BlockNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data(context, "Text", "");
            Ports.Data<Sprite>(context, "Icon", null);
            Ports.Data(context, "ShowDelay", 0f, "Show Delay");
            Ports.Data(context, "ShowDuration", 0f, "Show Duration");
        }
    }

    /// <summary>
    /// Graph version of ShowBranchingDialogueAction. Add up to 4 DialogueChoice blocks. They map to
    /// thumbstick up, right, down and left, in block order.
    /// </summary>
    [Serializable]
    [NodeWidth(460)]
    [MultilinePorts("Prompt")]
    public class ShowBranchingDialogue : ScriptContextNode
    {
        protected override void DefineContextPorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
            Ports.Data(context, "Prompt", "");
            Ports.Data<Sprite>(context, "ProfileImage", null, "Profile Image");
            Ports.Data(context, "ShowDelay", 0f, "Show Delay");
            Ports.Data(context, "TimeLimit", 0f, "Time Limit");
            Ports.FlowOutput(context, "OnTimeRanOut", "On Time Ran Out");
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            ShowBranchingDialogueNode node = new ShowBranchingDialogueNode
            {
                Prompt = builder.Data(this, "Prompt"),
                ProfileImage = builder.Data(this, "ProfileImage"),
                ShowDelay = builder.Data(this, "ShowDelay"),
                TimeLimit = builder.Data(this, "TimeLimit"),
                OnTimeRanOut = builder.Flow(this, "OnTimeRanOut")
            };

            foreach (BlockNode block in blockNodes)
            {
                if (!(block is DialogueChoice)) continue;
                node.Options.Add(new BranchingDialogueOption
                {
                    OptionText = builder.Data(block, "OptionText"),
                    OnSelected = builder.Flow(block, "OnSelected")
                });
            }

            if (node.Options.Count == 0)
            {
                builder.Log.Error("Show Branching Dialogue needs at least one DialogueChoice block.", this);
            }
            else if (node.Options.Count > ShowBranchingDialogueNode.MaxOptions)
            {
                builder.Log.Error("Show Branching Dialogue supports at most " + ShowBranchingDialogueNode.MaxOptions +
                    " options (one per thumbstick direction). Extra options are ignored.", this);
            }
            return node;
        }
    }

    /// <summary>One choice. Its output runs when the player picks it.</summary>
    [Serializable]
    [UseWithContext(typeof(ShowBranchingDialogue))]
    [MultilinePorts("OptionText")]
    public class DialogueChoice : BlockNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data(context, "OptionText", "", "Option Text");
            Ports.FlowOutput(context, "OnSelected", "On Selected");
        }
    }
}
