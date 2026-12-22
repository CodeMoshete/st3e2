using System;
using Unity.GraphToolkit.Editor;

namespace NodeGraphEditor
{
    /// <summary>An editor node that compiles to one runtime <see cref="GraphNode"/>.</summary>
    public interface IRuntimeNodeSource
    {
        GraphNode Build(NodeGraphBuilder builder);
    }

    /// <summary>Port helpers shared by plain nodes, context nodes and blocks.</summary>
    public static class Ports
    {
        public const string FlowIn = "In";
        public const string Next = "Next";
        public const string Output = "Out";

        public static void FlowInput(Node.IPortDefinitionContext context)
        {
            context.AddInputPort(FlowIn)
                .WithDisplayName(string.Empty)
                .WithConnectorUI(PortConnectorUI.Arrowhead)
                .Build();
        }

        public static void FlowOutput(Node.IPortDefinitionContext context, string name, string displayName = null)
        {
            context.AddOutputPort(name)
                .WithDisplayName(displayName ?? name)
                .WithConnectorUI(PortConnectorUI.Arrowhead)
                .Build();
        }

        public static void Data<T>(Node.IPortDefinitionContext context, string name, T defaultValue, string displayName = null)
        {
            context.AddInputPort<T>(name)
                .WithDisplayName(displayName ?? name)
                .WithDefaultValue(defaultValue)
                .Build();
        }

        public static void DataOutput<T>(Node.IPortDefinitionContext context, string name = Output, string displayName = "")
        {
            context.AddOutputPort<T>(name).WithDisplayName(displayName).Build();
        }
    }

    /// <summary>Base for editor flow and value nodes.</summary>
    [Serializable]
    public abstract class ScriptNode : Node, IRuntimeNodeSource
    {
        public abstract GraphNode Build(NodeGraphBuilder builder);

        protected T Option<T>(string name, T fallback = default)
        {
            INodeOption option = GetNodeOptionByName(name);
            return option != null && option.TryGetValue(out T value) ? value : fallback;
        }
    }

    /// <summary>
    /// Base for editor context nodes (nodes that hold blocks, e.g. dialogue lines). Subclasses declare their
    /// own ports in <see cref="DefineContextPorts"/>, not OnDefinePorts.
    /// </summary>
    [Serializable]
    public abstract class ScriptContextNode : ContextNode, IRuntimeNodeSource
    {
        public abstract GraphNode Build(NodeGraphBuilder builder);

        protected abstract void DefineContextPorts(IPortDefinitionContext context);

        protected sealed override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefineContextPorts(context);

            // Workaround for Graph Toolkit 0.4.0-exp.2: UserContextNodeModelImp.OnDefineNode overrides
            // ContextNodeModel.OnDefineNode without calling base, and that base method is what re-parents and
            // (re)defines a context's blocks. Symptoms after duplicating (Cmd+D) or pasting a context:
            //  - its blocks have no ports ("Internal: port 'Text' not found on DialogueLine"), and ports added to a
            //    block class in code never reach existing blocks;
            //  - its blocks still belong to the clone's temporary context, so deleting the copy throws
            //    NullReferenceException / "ArgumentException: blockNodeModel" in ContextNodeModel.RemoveBlock.
            // Do here what the base method would.
            foreach (BlockNode block in blockNodes)
            {
                if (block == null) continue;
                GraphToolkitWorkarounds.ReparentBlock(this, block);
                block.DefineNode();
            }
        }

        protected T Option<T>(string name, T fallback = default)
        {
            INodeOption option = GetNodeOptionByName(name);
            return option != null && option.TryGetValue(out T value) ? value : fallback;
        }
    }
}
