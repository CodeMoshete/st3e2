using System;
using Unity.GraphToolkit.Editor;
using UnityEngine;

// Class names are what the Graph Toolkit item library shows, so keep them short and readable.
namespace NodeGraphEditor
{
    /// <summary>The graph's entry point. Exactly one per graph.</summary>
    [Serializable]
    public class Start : Node
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowOutput(context, Ports.Next, string.Empty);
        }
    }

    /// <summary>
    /// Ends this thread and fires the named exit. Each distinct name becomes a CustomAction field on
    /// ExecuteNodeGraphScriptAction, or an output port on a Run Graph Script node.
    /// </summary>
    [Serializable]
    public class Exit : ScriptNode
    {
        public const string NameOption = "ExitName";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<string>(NameOption)
                .WithDisplayName("Exit")
                .WithDefaultValue(NodeGraphScript.DefaultExitName)
                .Delayed()
                .Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new ExitNode { ExitId = builder.RegisterExit(Option<string>(NameOption), this) };
        }
    }

    [Serializable]
    public class Branch : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
            Ports.Data(context, "Condition", false);
            Ports.FlowOutput(context, "True");
            Ports.FlowOutput(context, "False");
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new BranchNode
            {
                Condition = builder.Data(this, "Condition"),
                True = builder.Flow(this, "True"),
                False = builder.Flow(this, "False")
            };
        }
    }

    [Serializable]
    public class Wait : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
            Ports.Data(context, "Duration", 1f);
            Ports.FlowOutput(context, Ports.Next, string.Empty);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new WaitNode { Duration = builder.Data(this, "Duration"), Next = builder.Flow(this, Ports.Next) };
        }
    }

    [Serializable]
    public class SetPlayerStat : ScriptNode
    {
        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<SetStatOperation>("Operation").Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
            Ports.Data(context, "StatName", "", "Stat");
            Ports.Data(context, "Value", 0);
            Ports.FlowOutput(context, Ports.Next, string.Empty);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new SetPlayerStatNode
            {
                Operation = Option<SetStatOperation>("Operation"),
                StatName = builder.Data(this, "StatName"),
                Value = builder.Data(this, "Value"),
                Next = builder.Flow(this, Ports.Next)
            };
        }
    }

    public enum EventCookieType
    {
        None,
        Bool,
        Int,
        Float,
        String
    }

    /// <summary>Sends an EventManager event, optionally with a typed cookie (like SendBooleanEvent/SendStringEvent).</summary>
    [Serializable]
    public class SendEvent : ScriptNode
    {
        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<EventId>("Event").Build();
            context.AddOption<EventCookieType>("CookieType").WithDisplayName("Cookie").Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
            switch (Option<EventCookieType>("CookieType"))
            {
                case EventCookieType.Bool: Ports.Data(context, "Cookie", false); break;
                case EventCookieType.Int: Ports.Data(context, "Cookie", 0); break;
                case EventCookieType.Float: Ports.Data(context, "Cookie", 0f); break;
                case EventCookieType.String: Ports.Data(context, "Cookie", ""); break;
            }
            Ports.FlowOutput(context, Ports.Next, string.Empty);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new SendEventNode
            {
                Event = Option<EventId>("Event"),
                Cookie = Option<EventCookieType>("CookieType") == EventCookieType.None ? new DataInput() : builder.Data(this, "Cookie"),
                Next = builder.Flow(this, Ports.Next)
            };
        }
    }

    /// <summary>Plays a one-shot clip, at a Transform's position if one is wired (AudioSource.PlayClipAtPoint).</summary>
    [Serializable]
    public class PlayAudioClip : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);
            Ports.Data<AudioClip>(context, "Clip", null);
            Ports.Data<Transform>(context, "Position", null);
            Ports.Data(context, "Volume", 1f);
            Ports.FlowOutput(context, Ports.Next, string.Empty);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new PlayAudioClipNode
            {
                Clip = builder.Data(this, "Clip"),
                Position = builder.Data(this, "Position"),
                Volume = builder.Data(this, "Volume"),
                Next = builder.Flow(this, Ports.Next)
            };
        }
    }
}
