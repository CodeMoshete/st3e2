using System;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace NodeGraphEditor
{
    [Serializable]
    public class GetPlayerStat : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data(context, "StatName", "", "Stat");
            Ports.DataOutput<int>(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new GetPlayerStatNode { StatName = builder.Data(this, "StatName") };
        }
    }

    public enum CompareValueType
    {
        Int,
        Float,
        String,
        Bool
    }

    /// <summary>
    /// Compares two values. Graph Toolkit wires need exact type matches, so the Type option picks the port
    /// type (stats are ints, durations are floats).
    /// </summary>
    [Serializable]
    public class Compare : ScriptNode
    {
        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<CompareValueType>("Type").Build();
            context.AddOption<GraphCompareOp>("Operation").Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            switch (Option<CompareValueType>("Type"))
            {
                case CompareValueType.Int: Ports.Data(context, "A", 0); Ports.Data(context, "B", 0); break;
                case CompareValueType.Float: Ports.Data(context, "A", 0f); Ports.Data(context, "B", 0f); break;
                case CompareValueType.String: Ports.Data(context, "A", ""); Ports.Data(context, "B", ""); break;
                case CompareValueType.Bool: Ports.Data(context, "A", false); Ports.Data(context, "B", false); break;
            }
            Ports.DataOutput<bool>(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new CompareNode
            {
                Operation = Option<GraphCompareOp>("Operation"),
                A = builder.Data(this, "A"),
                B = builder.Data(this, "B")
            };
        }
    }

    [Serializable]
    public class And : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data(context, "A", false);
            Ports.Data(context, "B", false);
            Ports.DataOutput<bool>(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new LogicNode { Operation = GraphLogicOp.And, A = builder.Data(this, "A"), B = builder.Data(this, "B") };
        }
    }

    [Serializable]
    public class Or : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data(context, "A", false);
            Ports.Data(context, "B", false);
            Ports.DataOutput<bool>(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new LogicNode { Operation = GraphLogicOp.Or, A = builder.Data(this, "A"), B = builder.Data(this, "B") };
        }
    }

    [Serializable]
    public class Not : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data(context, "In", false, "");
            Ports.DataOutput<bool>(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new LogicNode { Operation = GraphLogicOp.Not, A = builder.Data(this, "In") };
        }
    }

    /// <summary>GameObject → its Transform. Lets a GameObject scene input feed Transform ports.</summary>
    [Serializable]
    public class GetTransform : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data<GameObject>(context, "GameObject", null);
            Ports.DataOutput<Transform>(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new ConvertNode { Target = GraphValueType.Transform, Input = builder.Data(this, "GameObject") };
        }
    }

    /// <summary>Transform → its GameObject.</summary>
    [Serializable]
    public class GetGameObject : ScriptNode
    {
        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.Data<Transform>(context, "Transform", null);
            Ports.DataOutput<GameObject>(context);
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            return new ConvertNode { Target = GraphValueType.GameObject, Input = builder.Data(this, "Transform") };
        }
    }
}
