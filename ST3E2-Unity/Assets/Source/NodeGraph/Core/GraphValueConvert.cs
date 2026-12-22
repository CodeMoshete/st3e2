using System;
using UnityEngine;

/// <summary>Lenient conversions between graph values, e.g. int → float, GameObject ↔ Transform.</summary>
public static class GraphValueConvert
{
    public static bool TryConvert<T>(object value, out T result)
    {
        if (value is T direct)
        {
            // Unity's fake-null: a destroyed object still passes "is T".
            if (value is UnityEngine.Object uo && uo == null)
            {
                result = default;
                return false;
            }
            result = direct;
            return true;
        }

        object converted = null;
        Type target = typeof(T);

        if (value == null)
        {
            result = default;
            return false;
        }

        if (target == typeof(float))
        {
            if (value is int i) converted = (float)i;
            else if (value is bool b) converted = b ? 1f : 0f;
        }
        else if (target == typeof(int))
        {
            if (value is float f) converted = Mathf.RoundToInt(f);
            else if (value is bool b) converted = b ? 1 : 0;
        }
        else if (target == typeof(bool))
        {
            if (value is int i) converted = i != 0;
            else if (value is float f) converted = f != 0f;
            else if (value is UnityEngine.Object uo) converted = uo != null;
        }
        else if (target == typeof(string))
        {
            converted = value is UnityEngine.Object uo ? (uo != null ? uo.name : "") : value.ToString();
        }
        else if (target == typeof(Transform))
        {
            if (value is GameObject go && go != null) converted = go.transform;
            else if (value is Component c && c != null) converted = c.transform;
        }
        else if (target == typeof(GameObject))
        {
            if (value is Component c && c != null) converted = c.gameObject;
        }

        if (converted is T typed)
        {
            result = typed;
            return true;
        }

        result = default;
        return false;
    }
}
