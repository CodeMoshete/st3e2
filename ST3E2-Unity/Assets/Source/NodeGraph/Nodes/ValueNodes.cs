using System;
using UnityEngine;

/// <summary>Outputs a scene input's value: the inspector binding, or the graph default.</summary>
[Serializable]
public class SceneInputNode : ValueNode
{
    public string InputId;

    public override object Evaluate(NodeGraphRunner runner, int outputPort)
    {
        return runner.GetInputValue(InputId);
    }
}

/// <summary>Outputs a fixed value.</summary>
[Serializable]
public class ConstantNode : ValueNode
{
    public GraphValue Value = new GraphValue();

    public override object Evaluate(NodeGraphRunner runner, int outputPort)
    {
        return Value.Get();
    }
}

public enum GraphCompareOp
{
    Equal,
    NotEqual,
    Greater,
    GreaterOrEqual,
    Less,
    LessOrEqual
}

/// <summary>
/// Compares A and B and outputs a bool. Two strings compare as strings (Equal/NotEqual only).
/// Anything else compares as numbers.
/// </summary>
[Serializable]
public class CompareNode : ValueNode
{
    public GraphCompareOp Operation;
    public DataInput A = new DataInput(0f);
    public DataInput B = new DataInput(0f);

    public override object Evaluate(NodeGraphRunner runner, int outputPort)
    {
        object a = runner.Evaluate(A);
        object b = runner.Evaluate(B);

        if (a is string sa && b is string sb)
        {
            switch (Operation)
            {
                case GraphCompareOp.Equal: return sa == sb;
                case GraphCompareOp.NotEqual: return sa != sb;
                default:
                    Debug.LogWarning(runner.Describe() + ": CompareNode can only test strings for (in)equality.");
                    return false;
            }
        }

        GraphValueConvert.TryConvert(a, out float fa);
        GraphValueConvert.TryConvert(b, out float fb);
        switch (Operation)
        {
            case GraphCompareOp.Equal: return Mathf.Approximately(fa, fb);
            case GraphCompareOp.NotEqual: return !Mathf.Approximately(fa, fb);
            case GraphCompareOp.Greater: return fa > fb;
            case GraphCompareOp.GreaterOrEqual: return fa >= fb;
            case GraphCompareOp.Less: return fa < fb;
            case GraphCompareOp.LessOrEqual: return fa <= fb;
            default: return false;
        }
    }
}

public enum GraphLogicOp
{
    And,
    Or,
    Not
}

/// <summary>Boolean logic. Not uses only A.</summary>
[Serializable]
public class LogicNode : ValueNode
{
    public GraphLogicOp Operation;
    public DataInput A = new DataInput(false);
    public DataInput B = new DataInput(false);

    public override object Evaluate(NodeGraphRunner runner, int outputPort)
    {
        // Short-circuits, so B isn't evaluated when it can't change the result.
        switch (Operation)
        {
            case GraphLogicOp.And: return runner.Read<bool>(A) && runner.Read<bool>(B);
            case GraphLogicOp.Or: return runner.Read<bool>(A) || runner.Read<bool>(B);
            case GraphLogicOp.Not: return !runner.Read<bool>(A);
            default: return false;
        }
    }
}

/// <summary>Converts its input to another graph type, e.g. GameObject → Transform.</summary>
[Serializable]
public class ConvertNode : ValueNode
{
    public GraphValueType Target;
    public DataInput Input = new DataInput();

    public override object Evaluate(NodeGraphRunner runner, int outputPort)
    {
        object value = runner.Evaluate(Input);
        switch (Target)
        {
            case GraphValueType.Transform: return GraphValueConvert.TryConvert(value, out Transform t) ? t : null;
            case GraphValueType.GameObject: return GraphValueConvert.TryConvert(value, out GameObject go) ? go : null;
            case GraphValueType.Bool: return GraphValueConvert.TryConvert(value, out bool b) && b;
            case GraphValueType.Int: return GraphValueConvert.TryConvert(value, out int i) ? i : 0;
            case GraphValueType.Float: return GraphValueConvert.TryConvert(value, out float f) ? f : 0f;
            case GraphValueType.String: return GraphValueConvert.TryConvert(value, out string s) ? s : "";
            default: return value;
        }
    }
}
