using KGSHLib;

/// <summary>
/// 대기. 키가 없으면 머물고, 있으면 이동으로 바꿉니다.
/// </summary>
public class IdleState : StateRoot
{
    /// <summary>대기 색을 맞춥니다.</summary>
    public override void Enter(params object[] oParams)
    {
        var box = SingleStateBoxExample.I;
        if (box == null)
            return;

        box.ApplyIdleLook();
    }

    /// <summary>키가 들어오면 이동 상태로 바꿉니다.</summary>
    public override void Execute()
    {
        var box = SingleStateBoxExample.I;
        if (box == null)
            return;

        if (box.HasMoveInput())
            box.ChangeState(SingleStateBoxExample.MoveStateName);
    }

    /// <summary>대기에서 나갈 때 추가로 할 일은 없습니다.</summary>
    public override void Exit()
    {
    }
}
