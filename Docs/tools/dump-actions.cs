// Snippet for `unity command script eval`. Replace ROOTFILTER with a bool expression on root GameObject `r`.
// Prints hierarchy + each MonoBehaviour with non-default serialized fields (object refs by name).
var sb = new System.Text.StringBuilder();
System.Action<UnityEngine.Transform,int> walk = null;
walk = (t, d) => {
  string ind = new string(' ', d*2);
  sb.AppendLine(ind + "- " + t.name + (t.gameObject.activeSelf ? "" : " [inactive]"));
  foreach (var c in t.GetComponents<UnityEngine.Component>()) {
    if (c == null || c is UnityEngine.Transform) continue;
    var mb = c as UnityEngine.MonoBehaviour;
    if (mb == null) { sb.AppendLine(ind + "    <" + c.GetType().Name + ">"); continue; }
    sb.Append(ind + "    [" + c.GetType().Name + "] ");
    var so = new UnityEditor.SerializedObject(c);
    var p = so.GetIterator(); bool enter = true; var parts = new System.Collections.Generic.List<string>();
    while (p.NextVisible(enter)) { enter = true;
      if (p.name == "m_Script") continue;
      string v = null;
      switch (p.propertyType) {
        case UnityEditor.SerializedPropertyType.ObjectReference: v = p.objectReferenceValue ? p.objectReferenceValue.name : null; break;
        case UnityEditor.SerializedPropertyType.String: v = string.IsNullOrEmpty(p.stringValue) ? null : "\"" + p.stringValue.Replace("\n"," ") + "\""; break;
        case UnityEditor.SerializedPropertyType.Boolean: v = p.boolValue ? "true" : null; break;
        case UnityEditor.SerializedPropertyType.Integer: v = p.intValue != 0 ? p.intValue.ToString() : null; break;
        case UnityEditor.SerializedPropertyType.Float: v = p.floatValue != 0 ? p.floatValue.ToString() : null; break;
        case UnityEditor.SerializedPropertyType.Enum: v = p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length ? p.enumNames[p.enumValueIndex] : null; break;
      }
      if (v != null) parts.Add(p.propertyPath + "=" + v);
    }
    sb.AppendLine(string.Join(", ", parts));
  }
  foreach (UnityEngine.Transform ch in t) walk(ch, d+1);
};
foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) {
  if (ROOTFILTER) walk(r.transform, 0); else sb.AppendLine("ROOT " + r.name);
}
return sb.ToString();
