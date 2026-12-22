using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine.UIElements;

namespace NodeGraphEditor
{
    /// <summary>
    /// Shows the named string ports' inline values as wrapping, auto-growing multi-line text boxes
    /// (Enter inserts a new line). Put it on a node or block class: [MultilinePorts("Text")].
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class MultilinePortsAttribute : Attribute
    {
        public readonly string[] PortNames;
        public MultilinePortsAttribute(params string[] portNames) { PortNames = portNames; }
    }

    /// <summary>Sets a node's width in the graph window, e.g. [NodeWidth(460)] for long dialogue text.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class NodeWidthAttribute : Attribute
    {
        public readonly float Width;
        public NodeWidthAttribute(float width) { Width = width; }
    }

    /// <summary>
    /// Applies <see cref="MultilinePortsAttribute"/> and <see cref="NodeWidthAttribute"/> to open Graph Toolkit
    /// windows. Graph Toolkit 0.4 has no public hook for port or node UI, so this finds the windows, then
    /// re-styles matching elements a few times a second (port UI is rebuilt whenever a node is redefined).
    /// Elements are matched through the public IPort / Node API; only the window type and the views'
    /// PortModel/Model properties are looked up by name, and a missing one just means no styling.
    /// </summary>
    [InitializeOnLoad]
    public static class NodeGraphViewStyler
    {
        private const string GraphWindowTypeName = "GraphViewEditorWindowImp";
        private const string StyledClass = "st3e2-styled";
        private const long RefreshMs = 250;
        private const double WindowScanSeconds = 1.0;

        private static readonly HashSet<VisualElement> hookedRoots = new HashSet<VisualElement>();
        private static readonly Dictionary<Type, PropertyInfo> portModelProps = new Dictionary<Type, PropertyInfo>();
        private static readonly Dictionary<Type, PropertyInfo> modelProps = new Dictionary<Type, PropertyInfo>();
        private static double nextScan;

        static NodeGraphViewStyler()
        {
            EditorApplication.update += ScanForWindows;
        }

        private static void ScanForWindows()
        {
            if (EditorApplication.timeSinceStartup < nextScan) return;
            nextScan = EditorApplication.timeSinceStartup + WindowScanSeconds;

            hookedRoots.RemoveWhere(r => r.panel == null);
            foreach (EditorWindow window in UnityEngine.Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.GetType().Name != GraphWindowTypeName) continue;
                VisualElement root = window.rootVisualElement;
                if (root == null || !hookedRoots.Add(root)) continue;
                root.schedule.Execute(() => Apply(root)).Every(RefreshMs);
            }
        }

        private static void Apply(VisualElement root)
        {
            root.Query<VisualElement>(className: "ge-port").ForEach(StylePort);
            root.Query<VisualElement>(className: "ge-node").ForEach(StyleNode);
        }

        // ---- Multi-line ports -------------------------------------------------------------------

        private static void StylePort(VisualElement portView)
        {
            IPort port = GetProperty(portView, "PortModel", portModelProps) as IPort;
            if (port == null || port.dataType != typeof(string)) return;

            INode node = port.GetNode();
            MultilinePortsAttribute attribute = node?.GetType().GetCustomAttribute<MultilinePortsAttribute>();
            if (attribute == null || !attribute.PortNames.Contains(port.name)) return;

            TextField field = portView.Q<TextField>();
            if (field == null || field.ClassListContains(StyledClass)) return;
            field.AddToClassList(StyledClass);

            field.multiline = true;
            field.style.height = StyleKeyword.Auto;
            VisualElement input = field.Q(className: TextField.inputUssClassName);
            if (input != null)
            {
                input.style.whiteSpace = WhiteSpace.Normal;
                input.style.height = StyleKeyword.Auto;
                input.style.minHeight = 36;
            }

            // Let the field take the row's remaining width (and no more), so long text wraps instead of
            // widening the node.
            for (VisualElement e = field; e != null && e != portView; e = e.parent)
            {
                e.style.flexGrow = 1;
                e.style.flexShrink = 1;
                e.style.minWidth = 0;
            }
        }

        // ---- Node width -------------------------------------------------------------------------

        private static void StyleNode(VisualElement nodeView)
        {
            object model = GetProperty(nodeView, "Model", modelProps);
            Node node = model?.GetType().GetProperty("Node")?.GetValue(model) as Node;
            NodeWidthAttribute attribute = node?.GetType().GetCustomAttribute<NodeWidthAttribute>();
            if (attribute == null) return;

            if (!nodeView.ClassListContains(StyledClass))
            {
                nodeView.AddToClassList(StyledClass);
                nodeView.style.width = attribute.Width;
                nodeView.style.minWidth = attribute.Width;
            }

            // Port labels are capped at 70px by default, which truncates e.g. "On Complete". Labels are rebuilt
            // with their ports, so this re-applies each pass.
            nodeView.Query<Label>(className: "ge-port__label").ForEach(label =>
            {
                if (label.style.maxWidth.keyword != StyleKeyword.None) label.style.maxWidth = StyleKeyword.None;
            });
        }

        private static object GetProperty(VisualElement view, string name, Dictionary<Type, PropertyInfo> cache)
        {
            Type type = view.GetType();
            if (!cache.TryGetValue(type, out PropertyInfo property))
            {
                property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                cache[type] = property;
            }
            return property?.GetValue(view);
        }
    }
}
