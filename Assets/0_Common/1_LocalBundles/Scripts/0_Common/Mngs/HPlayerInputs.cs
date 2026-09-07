using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// New Input System(키보드/게임패드)과 HJoyStick(터치)의 이동 입력을 하나로 합칩니다.
/// </summary>
public class HPlayerInputs : MonoBehaviour
{
    public Vector2 move;

    /// <summary>
    /// PlayerInput(Send Messages)이 Move 액션 입력 시 자동 호출합니다.
    /// </summary>
    public void OnMove(InputValue value)
    {
        move = value.Get<Vector2>();
    }

    /// <summary>
    /// HJoyStick 등 UI 입력이 직접 호출합니다.
    /// </summary>
    public void MoveInput(Vector2 newMoveDirection)
    {
        move = newMoveDirection;
    }
}
