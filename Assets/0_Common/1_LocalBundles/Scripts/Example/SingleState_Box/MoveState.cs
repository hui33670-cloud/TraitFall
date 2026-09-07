using KGSHLib;

/// <summary>
/// 이동. 키를 누르는 동안 상자를 밀고, 떼면 대기로 돌아갑니다.
/// </summary>
public class MoveState : StateRoot
{
    /// <summary>이동 색을 맞춥니다.</summary>
    public override void Enter(params object[] oParams)
    {
        var box = SingleStateBoxExample.I;
        if (box == null)
            return;

        box.ApplyMoveLook();
    }

    /// <summary>입력 방향으로 밀다가, 키가 없으면 대기로 바꿉니다.</summary>
    public override void Execute()
    {
        var box = SingleStateBoxExample.I;
        if (box == null)
            return;

        if (!box.HasMoveInput())
        {
            box.ChangeState(SingleStateBoxExample.IdleStateName);
            return;
        }

        box.MoveBox();
    }

    /// <summary>이동에서 나갈 때 추가로 할 일은 없습니다.</summary>
    public override void Exit()
    {
    }
}
