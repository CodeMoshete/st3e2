using System.Collections.Generic;
using Unity.GraphToolkit.Editor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace NodeGraphEditor
{
    /// <summary>
    /// Imports a .nodegraph file. The runtime <see cref="NodeGraphScript"/> becomes the main asset, so the
    /// file itself is what you drag into ExecuteNodeGraphScriptAction.Script or a Run Graph Script node.
    /// Bump the version when the build output changes, so existing graphs re-import.
    /// </summary>
    [ScriptedImporter(1, NodeGraphAsset.Extension)]
    public class NodeGraphImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            NodeGraphAsset graph = GraphDatabase.LoadGraphForImporter<NodeGraphAsset>(ctx.assetPath);
            NodeGraphScript script;
            List<string> dependencies = new List<string>();

            if (graph == null)
            {
                ctx.LogImportError("Couldn't load node graph: " + ctx.assetPath);
                script = ScriptableObject.CreateInstance<NodeGraphScript>();
            }
            else
            {
                script = NodeGraphBuilder.Build(graph, new ImportContextSink(ctx), dependencies);
            }

            foreach (string path in dependencies)
            {
                if (path == ctx.assetPath)
                {
                    ctx.LogImportError(ctx.assetPath + ": a Run Graph Script node references this same graph.");
                    continue;
                }
                // Re-import when a child's inputs or exits change, so the bindings stay in step.
                ctx.DependsOnArtifact(path);
            }

            ctx.AddObjectToAsset("Script", script);
            ctx.SetMainObject(script);
        }
    }
}
