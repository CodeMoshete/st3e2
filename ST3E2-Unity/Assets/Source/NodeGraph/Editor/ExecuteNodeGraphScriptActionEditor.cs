using UnityEditor;
using UnityEngine;

namespace NodeGraphEditor
{
    /// <summary>
    /// Shows one field per scene input and one CustomAction field per exit of the assigned script.
    /// Bindings are keyed by stable ID. Ones the script no longer declares stay visible as orphans
    /// until you click Clean Up, so renaming or removing something in the graph never silently loses data.
    /// </summary>
    [CustomEditor(typeof(ExecuteNodeGraphScriptAction))]
    [CanEditMultipleObjects]
    public class ExecuteNodeGraphScriptActionEditor : UnityEditor.Editor
    {
        private SerializedProperty scriptProp;
        private SerializedProperty inputsProp;
        private SerializedProperty exitsProp;

        private void OnEnable()
        {
            scriptProp = serializedObject.FindProperty("Script");
            inputsProp = serializedObject.FindProperty("Inputs");
            exitsProp = serializedObject.FindProperty("Exits");
            SyncTargets();
        }

        /// <summary>Picks up graph changes (re-imports) made since the bindings were last synced.</summary>
        private void SyncTargets()
        {
            foreach (Object t in targets)
            {
                ExecuteNodeGraphScriptAction action = (ExecuteNodeGraphScriptAction)t;
                if (action.Script == null) continue;

                // RecordObject only produces an undo step if Sync actually changed something.
                Undo.RecordObject(action, "Sync Node Graph Bindings");
                if (NodeGraphBindingSync.Sync(action.Script, action.Inputs, action.Exits))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(action);
                    EditorUtility.SetDirty(action);
                }
            }
            serializedObject.Update();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(scriptProp);
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                SyncTargets();
            }

            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.HelpBox("Select one object at a time to edit inputs and exits.", MessageType.Info);
                serializedObject.ApplyModifiedProperties();
                return;
            }

            ExecuteNodeGraphScriptAction action = (ExecuteNodeGraphScriptAction)target;
            NodeGraphScript script = action.Script;
            if (script == null)
            {
                EditorGUILayout.HelpBox("Assign a .nodegraph script to see its inputs and exits.", MessageType.Info);
                serializedObject.ApplyModifiedProperties();
                return;
            }

            bool hasOrphans = false;

            // ---- Inputs ----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Scene Inputs", EditorStyles.boldLabel);
            if (inputsProp.arraySize == 0) EditorGUILayout.LabelField("This graph has no scene inputs.", EditorStyles.miniLabel);
            for (int i = 0; i < inputsProp.arraySize; i++)
            {
                NodeGraphInputBinding binding = action.Inputs[i];
                bool orphan = NodeGraphBindingSync.IsOrphan(script, binding);
                hasOrphans |= orphan;
                DrawInput(inputsProp.GetArrayElementAtIndex(i), binding, script, orphan);
            }

            // ---- Exits ----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Exits", EditorStyles.boldLabel);
            if (exitsProp.arraySize == 0) EditorGUILayout.LabelField("This graph has no Exit nodes.", EditorStyles.miniLabel);
            for (int i = 0; i < exitsProp.arraySize; i++)
            {
                NodeGraphExitBinding binding = action.Exits[i];
                bool orphan = NodeGraphBindingSync.IsOrphan(script, binding);
                hasOrphans |= orphan;
                SerializedProperty actionProp = exitsProp.GetArrayElementAtIndex(i).FindPropertyRelative("Action");
                using (new EditorGUI.DisabledScope(orphan))
                {
                    EditorGUILayout.PropertyField(actionProp, new GUIContent(Label(binding.Name, orphan), orphan ? "This exit no longer exists in the graph." : null));
                }
            }

            serializedObject.ApplyModifiedProperties();

            if (hasOrphans)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Greyed-out entries no longer exist in the graph (removed, renamed exit, " +
                    "or changed type). Their values are kept until you clean up.", MessageType.Warning);
                if (GUILayout.Button("Clean Up Orphaned Entries"))
                {
                    Undo.RecordObject(action, "Clean Up Node Graph Bindings");
                    NodeGraphBindingSync.RemoveOrphans(script, action.Inputs, action.Exits);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(action);
                    serializedObject.Update();
                }
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.Space();
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(action.IsRunning ? "Running" : "Idle", EditorStyles.miniBoldLabel);
                    if (GUILayout.Button("Run", GUILayout.Width(60))) action.Initiate();
                    using (new EditorGUI.DisabledScope(!action.IsRunning))
                    {
                        if (GUILayout.Button("Stop", GUILayout.Width(60))) action.Stop();
                    }
                }
            }
        }

        private static string Label(string name, bool orphan)
        {
            return orphan ? name + " (missing)" : name;
        }

        private static void DrawInput(SerializedProperty element, NodeGraphInputBinding binding, NodeGraphScript script, bool orphan)
        {
            SerializedProperty valueProp = element.FindPropertyRelative("Value");
            GUIContent label = new GUIContent(Label(binding.Name, orphan), binding.Type.ToString());
            GraphInputDefinition def = script.FindInput(binding.InputId);

            using (new EditorGUI.DisabledScope(orphan))
            {
                if (binding.IsObjectType)
                {
                    SerializedProperty objectProp = valueProp.FindPropertyRelative("Object");
                    System.Type type = GraphValue.ToSystemType(binding.Type);
                    objectProp.objectReferenceValue = EditorGUILayout.ObjectField(label, objectProp.objectReferenceValue, type, true);
                    if (objectProp.objectReferenceValue == null && def != null && def.Default.Object != null)
                    {
                        EditorGUILayout.LabelField(" ", "Unassigned: uses graph default '" + def.Default.Object.name + "'", EditorStyles.miniLabel);
                    }
                    return;
                }

                SerializedProperty overrideProp = element.FindPropertyRelative("Override");
                Rect rect = EditorGUILayout.GetControlRect(true);
                float labelWidth = EditorGUIUtility.labelWidth;
                Rect labelRect = new Rect(rect.x, rect.y, labelWidth - 20, rect.height);
                Rect toggleRect = new Rect(rect.x + labelWidth - 18, rect.y, 16, rect.height);
                Rect fieldRect = new Rect(rect.x + labelWidth, rect.y, rect.width - labelWidth, rect.height);

                EditorGUI.LabelField(labelRect, label);
                overrideProp.boolValue = EditorGUI.Toggle(toggleRect, new GUIContent("", "Override the graph default"), overrideProp.boolValue);

                if (overrideProp.boolValue || def == null)
                {
                    DrawValueField(fieldRect, GUIContent.none, valueProp, binding.Type);
                }
                else
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUI.LabelField(fieldRect, FormatDefault(def.Default) + "  (graph default)");
                    }
                }
            }
        }

        private static void DrawValueField(Rect rect, GUIContent label, SerializedProperty valueProp, GraphValueType type)
        {
            switch (type)
            {
                case GraphValueType.Bool:
                    SerializedProperty b = valueProp.FindPropertyRelative("Bool");
                    b.boolValue = EditorGUI.Toggle(rect, label, b.boolValue);
                    break;
                case GraphValueType.Int:
                    SerializedProperty i = valueProp.FindPropertyRelative("Int");
                    i.intValue = EditorGUI.IntField(rect, label, i.intValue);
                    break;
                case GraphValueType.Float:
                    SerializedProperty f = valueProp.FindPropertyRelative("Float");
                    f.floatValue = EditorGUI.FloatField(rect, label, f.floatValue);
                    break;
                case GraphValueType.String:
                    SerializedProperty s = valueProp.FindPropertyRelative("String");
                    s.stringValue = EditorGUI.TextField(rect, label, s.stringValue);
                    break;
                default:
                    EditorGUI.LabelField(rect, label, new GUIContent("Unsupported type " + type));
                    break;
            }
        }

        private static string FormatDefault(GraphValue value)
        {
            object v = value != null ? value.Get() : null;
            if (v is string s) return "\"" + s + "\"";
            return v != null ? v.ToString() : "none";
        }
    }
}
