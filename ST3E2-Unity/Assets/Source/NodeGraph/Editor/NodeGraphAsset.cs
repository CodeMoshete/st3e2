using System;
using Unity.GraphToolkit.Editor;
using UnityEditor;

namespace NodeGraphEditor
{
    /// <summary>
    /// The editor-side Graph Toolkit graph behind a .nodegraph file. <see cref="NodeGraphImporter"/> turns it
    /// into a runtime <see cref="NodeGraphScript"/>, which becomes the asset's main object, so the file can be
    /// dragged straight into an ExecuteNodeGraphScriptAction.
    /// </summary>
    [Serializable]
    [Graph(Extension)]
    public class NodeGraphAsset : Graph
    {
        public const string Extension = "nodegraph";

        [MenuItem("Assets/Create/ST3E2/Node Graph Script", priority = 80)]
        private static void CreateAssetFile()
        {
            GraphDatabase.PromptInProjectBrowserToCreateNewAsset<NodeGraphAsset>("New Node Graph");
        }

        /// <summary>
        /// Validation uses the same builder as the importer, so the editor shows exactly the problems an
        /// import would hit.
        /// </summary>
        public override void OnGraphChanged(GraphLogger graphLogger)
        {
            base.OnGraphChanged(graphLogger);
            NodeGraphScript scratch = NodeGraphBuilder.Build(this, new GraphLoggerSink(graphLogger), null);
            UnityEngine.Object.DestroyImmediate(scratch);
        }
    }
}
