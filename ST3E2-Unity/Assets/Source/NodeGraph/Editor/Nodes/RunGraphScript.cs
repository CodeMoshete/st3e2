using System;
using Unity.GraphToolkit.Editor;
using UnityEditor;

namespace NodeGraphEditor
{
    /// <summary>
    /// Runs another .nodegraph as a subgraph. Its ports are generated from the child script: one data input
    /// per scene input (port name = the input's stable ID) and one flow output per exit.
    /// Ports refresh when the node is redefined, e.g. when the Script option changes or the graph reopens.
    /// </summary>
    [Serializable]
    public class RunGraphScript : ScriptNode
    {
        public const string ScriptOption = "Script";
        private const string ExitPortPrefix = "exit:";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<NodeGraphScript>(ScriptOption).Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            Ports.FlowInput(context);

            NodeGraphScript script = Option<NodeGraphScript>(ScriptOption);
            if (script == null) return;

            foreach (GraphInputDefinition input in script.Inputs)
            {
                context.AddInputPort(input.Id)
                    .WithDisplayName(input.Name)
                    .WithDataType(GraphValue.ToSystemType(input.Type))
                    .WithDefaultValue(input.Default != null ? input.Default.Get() : null)
                    .Build();
            }

            foreach (GraphExitDefinition exit in script.Exits)
            {
                Ports.FlowOutput(context, ExitPortPrefix + exit.Id, exit.Name);
            }
        }

        public override GraphNode Build(NodeGraphBuilder builder)
        {
            NodeGraphScript script = Option<NodeGraphScript>(ScriptOption);
            RunGraphScriptNode node = new RunGraphScriptNode { Script = script };
            if (script == null)
            {
                builder.Log.Error("Run Graph Script has no Script assigned.", this);
                return node;
            }

            builder.AddDependency(script);

            foreach (GraphInputDefinition input in script.Inputs)
            {
                node.Inputs.Add(new SubgraphInputBinding { InputId = input.Id, Source = builder.Data(this, input.Id) });
            }
            foreach (GraphExitDefinition exit in script.Exits)
            {
                node.Exits.Add(new SubgraphExitBinding { ExitId = exit.Id, Output = builder.Flow(this, ExitPortPrefix + exit.Id) });
            }
            return node;
        }
    }
}
