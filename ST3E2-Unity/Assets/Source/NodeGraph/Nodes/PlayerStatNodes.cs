using System;

/// <summary>Same as SetPlayerStatAction.</summary>
[Serializable]
public class SetPlayerStatNode : FlowNode
{
    public SetStatOperation Operation;
    public DataInput StatName = new DataInput("");
    public DataInput Value = new DataInput(0);
    public FlowOutput Next = new FlowOutput();

    public override void Execute(NodeGraphExecution exec)
    {
        string stat = exec.Read<string>(StatName);
        int value = exec.Read<int>(Value);
        switch (Operation)
        {
            case SetStatOperation.Set:
                Service.PlayerData.SetStat(stat, value);
                break;
            case SetStatOperation.Increment:
                Service.PlayerData.IncrementStat(stat, value);
                break;
            case SetStatOperation.Decrement:
                Service.PlayerData.IncrementStat(stat, -value);
                break;
        }
        exec.Continue(Next);
    }
}

/// <summary>Outputs a player stat's current value (0 if unset).</summary>
[Serializable]
public class GetPlayerStatNode : ValueNode
{
    public DataInput StatName = new DataInput("");

    public override object Evaluate(NodeGraphRunner runner, int outputPort)
    {
        return Service.PlayerData.GetStat(runner.Read<string>(StatName));
    }
}
