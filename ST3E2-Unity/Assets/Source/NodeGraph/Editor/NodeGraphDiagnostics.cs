using System;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace NodeGraphEditor
{
    /// <summary>Where builder errors go: the graph window (GraphLogger) or the import log.</summary>
    public interface IBuildMessageSink
    {
        void Error(string message, object context);
        void Warning(string message, object context);
    }

    public class GraphLoggerSink : IBuildMessageSink
    {
        private readonly GraphLogger logger;

        public GraphLoggerSink(GraphLogger logger)
        {
            this.logger = logger;
        }

        public void Error(string message, object context) { logger.LogError(message, context); }
        public void Warning(string message, object context) { logger.LogWarning(message, context); }
    }

    public class ImportContextSink : IBuildMessageSink
    {
        private readonly AssetImportContext ctx;
        public int ErrorCount { get; private set; }

        public ImportContextSink(AssetImportContext ctx)
        {
            this.ctx = ctx;
        }

        public void Error(string message, object context)
        {
            ErrorCount++;
            ctx.LogImportError(ctx.assetPath + ": " + message);
        }

        public void Warning(string message, object context)
        {
            ctx.LogImportWarning(ctx.assetPath + ": " + message);
        }
    }

    /// <summary>
    /// Reads the stable GUIDs Graph Toolkit keeps on its internal models. The public API (0.4.0-exp.2)
    /// doesn't expose them, but scene-input bindings need an ID that survives renames. If a future
    /// package version moves the member, this falls back to null and callers use the name instead.
    /// </summary>
    public static class GraphToolkitIds
    {
        private static readonly FieldInfo NodeImplementationField =
            typeof(Node).GetField("m_Implementation", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool warned;

        public static string GetVariableId(IVariable variable)
        {
            return ReadGuid(variable);
        }

        public static string GetNodeId(INode node)
        {
            object model = node is Node userNode && NodeImplementationField != null
                ? NodeImplementationField.GetValue(userNode)
                : node;
            return ReadGuid(model);
        }

        private static string ReadGuid(object model)
        {
            if (model == null) return null;

            PropertyInfo guid = model.GetType().GetProperty("Guid", BindingFlags.Instance | BindingFlags.Public);
            if (guid != null && guid.PropertyType == typeof(Hash128))
            {
                return ((Hash128)guid.GetValue(model)).ToString();
            }

            if (!warned)
            {
                warned = true;
                Debug.LogWarning("NodeGraph: couldn't read Graph Toolkit GUIDs (package API changed?). " +
                    "Scene inputs will be keyed by name, so renaming one will orphan its inspector binding.");
            }
            return null;
        }
    }

    /// <summary>
    /// Reflection patches for Graph Toolkit 0.4.0-exp.2 bugs. Each one is a no-op once the package
    /// behaves, and fails soft (one warning) if a package update moves the internals. Re-check these when
    /// upgrading the package.
    /// </summary>
    public static class GraphToolkitWorkarounds
    {
        private static readonly FieldInfo NodeImplementationField =
            typeof(Node).GetField("m_Implementation", BindingFlags.Instance | BindingFlags.NonPublic);

        private static FieldInfo blockContextField;
        private static bool warned;

        /// <summary>
        /// Points a block's model at its real context's model. After a duplicate or paste, blocks keep
        /// pointing at the clone's temporary context, which breaks deleting the copy. Sets the backing field
        /// directly: the ContextNodeModel property setter would also re-insert the block into the context's
        /// cached block list, duplicating it.
        /// </summary>
        public static void ReparentBlock(ContextNode context, BlockNode block)
        {
            if (NodeImplementationField == null) { Warn(); return; }
            object contextModel = NodeImplementationField.GetValue(context);
            object blockModel = NodeImplementationField.GetValue(block);
            if (contextModel == null || blockModel == null) return;

            FieldInfo field = blockContextField ??= FindField(blockModel.GetType(), "m_ContextNodeModel");
            if (field == null) { Warn(); return; }

            if (!ReferenceEquals(field.GetValue(blockModel), contextModel))
            {
                field.SetValue(blockModel, contextModel);
            }
        }

        private static FieldInfo FindField(System.Type type, string name)
        {
            for (System.Type t = type; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        private static void Warn()
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("NodeGraph: Graph Toolkit internals changed; the duplicate-context workaround is " +
                "disabled. If duplicating dialogue nodes now works without errors, remove GraphToolkitWorkarounds.");
        }
    }
}
