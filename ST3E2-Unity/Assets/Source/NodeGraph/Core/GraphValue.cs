using System;
using UnityEngine;

/// <summary>Value types a graph port, scene input or constant can carry.</summary>
public enum GraphValueType
{
    None,
    Bool,
    Int,
    Float,
    String,
    GameObject,
    Transform,
    Sprite,
    AudioClip
}

/// <summary>
/// A serializable tagged union for constants, defaults and unconnected-port values. Only the field
/// that matches <see cref="Type"/> is meaningful.
/// </summary>
[Serializable]
public class GraphValue
{
    public GraphValueType Type;
    public bool Bool;
    public int Int;
    public float Float;
    public string String = "";
    public UnityEngine.Object Object;

    public GraphValue() { }

    public GraphValue(GraphValueType type)
    {
        Type = type;
    }

    public static GraphValue From(object value)
    {
        GraphValue result = new GraphValue();
        switch (value)
        {
            case null: result.Type = GraphValueType.None; break;
            case bool b: result.Type = GraphValueType.Bool; result.Bool = b; break;
            case int i: result.Type = GraphValueType.Int; result.Int = i; break;
            case float f: result.Type = GraphValueType.Float; result.Float = f; break;
            case string s: result.Type = GraphValueType.String; result.String = s; break;
            case GameObject go: result.Type = GraphValueType.GameObject; result.Object = go; break;
            case Transform t: result.Type = GraphValueType.Transform; result.Object = t; break;
            case Sprite sp: result.Type = GraphValueType.Sprite; result.Object = sp; break;
            case AudioClip ac: result.Type = GraphValueType.AudioClip; result.Object = ac; break;
            default: throw new ArgumentException("Unsupported graph value: " + value.GetType());
        }
        return result;
    }

    /// <summary>Returns the boxed value. Unity objects that were destroyed or never set return null.</summary>
    public object Get()
    {
        switch (Type)
        {
            case GraphValueType.Bool: return Bool;
            case GraphValueType.Int: return Int;
            case GraphValueType.Float: return Float;
            case GraphValueType.String: return String ?? "";
            case GraphValueType.GameObject:
            case GraphValueType.Transform:
            case GraphValueType.Sprite:
            case GraphValueType.AudioClip:
                return Object != null ? Object : null;
            default: return null;
        }
    }

    public static Type ToSystemType(GraphValueType type)
    {
        switch (type)
        {
            case GraphValueType.Bool: return typeof(bool);
            case GraphValueType.Int: return typeof(int);
            case GraphValueType.Float: return typeof(float);
            case GraphValueType.String: return typeof(string);
            case GraphValueType.GameObject: return typeof(GameObject);
            case GraphValueType.Transform: return typeof(Transform);
            case GraphValueType.Sprite: return typeof(Sprite);
            case GraphValueType.AudioClip: return typeof(AudioClip);
            default: return typeof(object);
        }
    }

    public static GraphValueType FromSystemType(Type type)
    {
        if (type == typeof(bool)) return GraphValueType.Bool;
        if (type == typeof(int)) return GraphValueType.Int;
        if (type == typeof(float)) return GraphValueType.Float;
        if (type == typeof(string)) return GraphValueType.String;
        if (type == typeof(GameObject)) return GraphValueType.GameObject;
        if (type == typeof(Transform)) return GraphValueType.Transform;
        if (type == typeof(Sprite)) return GraphValueType.Sprite;
        if (type == typeof(AudioClip)) return GraphValueType.AudioClip;
        return GraphValueType.None;
    }
}
