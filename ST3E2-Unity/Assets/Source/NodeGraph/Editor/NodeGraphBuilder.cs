using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;

namespace NodeGraphEditor
{
    /// <summary>
    /// Compiles a <see cref="NodeGraphAsset"/> (Graph Toolkit, editor only) into a runtime
    /// <see cref="NodeGraphScript"/>. Used by the importer and by live validation in the graph window.
    ///
    /// Pass 1 gives every runtime-relevant node an index: our script nodes, variable nodes and constant
    /// nodes. Pass 2 builds each node, so <see cref="Flow"/> and <see cref="Data"/> can resolve wires to
    /// indices. A flow output wired to several nodes compiles to an implicit <see cref="SequenceNode"/>.
    /// </summary>
    public class NodeGraphBuilder
    {
        public NodeGraphScript Script { get; private set; }
        public IBuildMessageSink Log { get; private set; }

        private readonly Graph graph;
        private readonly Dictionary<INode, int> indices = new Dictionary<INode, int>();
        private readonly List<string> dependencies;
        private readonly List<IPort> scratchPorts = new List<IPort>();

        private NodeGraphBuilder(Graph graph, IBuildMessageSink log, List<string> dependencies)
        {
            this.graph = graph;
            this.dependencies = dependencies;
            Log = log;
            Script = ScriptableObject.CreateInstance<NodeGraphScript>();
            Script.name = graph.name;
        }

        /// <param name="dependencies">Receives the asset paths of referenced graph scripts, or null.</param>
        public static NodeGraphScript Build(Graph graph, IBuildMessageSink log, List<string> dependencies)
        {
            NodeGraphBuilder builder = new NodeGraphBuilder(graph, log, dependencies);
            builder.Run();
            return builder.Script;
        }

        private void Run()
        {
            BuildInputs();

            List<INode> nodes = graph.GetNodes().ToList();
            List<Start> starts = nodes.OfType<Start>().ToList();

            // Pass 1: indices.
            foreach (INode node in nodes)
            {
                if (node is Start) continue;
                if (node is IRuntimeNodeSource || node is IVariableNode || node is IConstantNode)
                {
                    indices[node] = Script.Nodes.Count;
                    Script.Nodes.Add(null);
                }
                else
                {
                    Log.Warning("Unsupported node type " + node.GetType().Name + " is ignored.", node);
                }
            }

            // Pass 2: build. Snapshot the keys, because Flow() may append implicit Sequence nodes.
            foreach (KeyValuePair<INode, int> entry in indices.ToList())
            {
                GraphNode runtime = BuildNode(entry.Key);
                if (runtime != null)
                {
                    runtime.EditorId = GraphToolkitIds.GetNodeId(entry.Key);
                }
                Script.Nodes[entry.Value] = runtime;
            }

            if (starts.Count == 0)
            {
                // A warning, not an error: every brand-new graph starts empty.
                Log.Warning("Add a Start node. Until then this graph does nothing.", graph);
            }
            else
            {
                for (int i = 1; i < starts.Count; i++)
                {
                    Log.Error("Only one Start node is allowed.", starts[i]);
                }
                Script.EntryNode = Flow(starts[0], Ports.Next).Target;
            }

            // A null slot means a node failed to build; give it a harmless stand-in so indices stay valid.
            for (int i = 0; i < Script.Nodes.Count; i++)
            {
                if (Script.Nodes[i] == null) Script.Nodes[i] = new ConstantNode();
            }
        }

        private GraphNode BuildNode(INode node)
        {
            try
            {
                switch (node)
                {
                    case IRuntimeNodeSource source:
                        return source.Build(this);
                    case IVariableNode variableNode:
                        return BuildVariableNode(variableNode);
                    case IConstantNode constantNode:
                        constantNode.TryGetValue(out object value);
                        return new ConstantNode { Value = ToGraphValue(value, constantNode.dataType, node) };
                }
            }
            catch (Exception e)
            {
                Log.Error(node.GetType().Name + " failed to build: " + e.Message, node);
                Debug.LogException(e);
            }
            return null;
        }

        // ---- Inputs / variables -----------------------------------------------------------------

        private void BuildInputs()
        {
            HashSet<string> names = new HashSet<string>();
            foreach (IVariable variable in graph.GetVariables())
            {
                if (variable.variableKind == VariableKind.Output)
                {
                    Log.Error("Output variables aren't supported ('" + variable.name + "'). Use Exit nodes instead.", graph);
                    continue;
                }
                if (variable.variableKind != VariableKind.Input) continue;

                GraphValueType type = GraphValue.FromSystemType(variable.dataType);
                if (type == GraphValueType.None)
                {
                    Log.Error("Scene input '" + variable.name + "' has unsupported type " + variable.dataType.Name + ".", graph);
                    continue;
                }
                if (!names.Add(variable.name))
                {
                    Log.Warning("Two scene inputs are named '" + variable.name + "'. Rename one so the inspector is unambiguous.", graph);
                }

                variable.TryGetDefaultValue(out object defaultValue);
                Script.Inputs.Add(new GraphInputDefinition
                {
                    Id = VariableId(variable),
                    Name = variable.name,
                    Type = type,
                    Default = ToGraphValue(defaultValue, variable.dataType, graph)
                });
            }
        }

        private static string VariableId(IVariable variable)
        {
            return GraphToolkitIds.GetVariableId(variable) ?? "name:" + variable.name;
        }

        private GraphNode BuildVariableNode(IVariableNode node)
        {
            IVariable variable = node.variable;
            switch (variable.variableKind)
            {
                case VariableKind.Input:
                    return new SceneInputNode { InputId = VariableId(variable) };
                case VariableKind.Local:
                    // Graph Toolkit locals are read-only in this system: treat them as named constants.
                    variable.TryGetDefaultValue(out object value);
                    return new ConstantNode { Value = ToGraphValue(value, variable.dataType, node) };
                default:
                    return null; // Output variables were reported in BuildInputs.
            }
        }

        // ---- Exits ------------------------------------------------------------------------------

        /// <summary>Registers an exit by name and returns its ID. The name is the ID: exits with the same name merge.</summary>
        public string RegisterExit(string name, INode context)
        {
            name = string.IsNullOrWhiteSpace(name) ? NodeGraphScript.DefaultExitName : name.Trim();
            if (Script.FindExit(name) == null)
            {
                Script.Exits.Add(new GraphExitDefinition { Id = name, Name = name });
            }
            return name;
        }

        // ---- Dependencies -----------------------------------------------------------------------

        public void AddDependency(UnityEngine.Object asset)
        {
            if (asset == null || dependencies == null) return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path) && !dependencies.Contains(path)) dependencies.Add(path);
        }

        // ---- Wires ------------------------------------------------------------------------------

        /// <summary>Resolves a flow output port on <paramref name="node"/> (a node or block) to a runtime target.</summary>
        public FlowOutput Flow(INode node, string portName)
        {
            IPort port = FindPort(node, portName, PortDirection.Output);
            if (port == null) return new FlowOutput();

            port.GetConnectedPorts(scratchPorts);
            List<int> targets = new List<int>();
            foreach (IPort connected in scratchPorts)
            {
                INode target = connected.GetNode();
                if (target != null && indices.TryGetValue(target, out int index))
                {
                    targets.Add(index);
                }
                else
                {
                    Log.Error("Flow wire from '" + portName + "' leads to a node that can't run.", node);
                }
            }

            if (targets.Count == 0) return new FlowOutput();
            if (targets.Count == 1) return new FlowOutput { Target = targets[0] };

            // Fan-out: compile to an implicit Sequence, in wire order.
            SequenceNode sequence = new SequenceNode
            {
                Outputs = targets.Select(t => new FlowOutput { Target = t }).ToArray()
            };
            Script.Nodes.Add(sequence);
            return new FlowOutput { Target = Script.Nodes.Count - 1 };
        }

        /// <summary>Resolves a data input port: a wire to a value node, or the port's embedded value.</summary>
        public DataInput Data(INode node, string portName)
        {
            IPort port = FindPort(node, portName, PortDirection.Input);
            if (port == null) return new DataInput();

            if (port.isConnected)
            {
                IPort source = port.firstConnectedPort;
                INode sourceNode = source.GetNode();
                if (sourceNode != null && indices.TryGetValue(sourceNode, out int index))
                {
                    int portIndex = sourceNode.GetOutputPorts().ToList().IndexOf(source);
                    return DataInput.Connected(index, Math.Max(0, portIndex));
                }
                Log.Error("Data wire into '" + portName + "' comes from a node that provides no value.", node);
                return new DataInput();
            }

            port.TryGetValue(out object value);
            return new DataInput { Constant = ToGraphValue(value, port.dataType, node) };
        }

        private IPort FindPort(INode node, string name, PortDirection direction)
        {
            IEnumerable<IPort> ports = direction == PortDirection.Input ? node.GetInputPorts() : node.GetOutputPorts();
            foreach (IPort port in ports)
            {
                if (port.name == name) return port;
            }
            Log.Error("Internal: port '" + name + "' not found on " + node.GetType().Name + ".", node);
            return null;
        }

        private GraphValue ToGraphValue(object value, Type declaredType, object context)
        {
            GraphValueType type = GraphValue.FromSystemType(declaredType);
            if (value == null)
            {
                return new GraphValue(type);
            }
            try
            {
                return GraphValue.From(value);
            }
            catch (ArgumentException)
            {
                Log.Error("Unsupported value type " + value.GetType().Name + ".", context);
                return new GraphValue(type);
            }
        }
    }
}
