using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// New Input System(키보드/게임패드)과 HJoyStick(터치)의 이동 입력을 하나로 합칩니다.
/// (번개 전기 기즈모 아이콘을 띄우는 PlayerInput 컴포넌트 없이도 직접 완벽 동작)
/// </summary>
public class HPlayerInputs : MonoBehaviour
{
    public Vector2 move;

    private void Update()
    {
        // 1. New Input System 키보드 직접 폴링 (WASD / 방향키)
        var kb = Keyboard.current;
        if (kb != null)
        {
            float h = 0f;
            float v = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;

            if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
            {
                move = new Vector2(h, v).normalized;
                return;
            }
        }

        // 2. 게임패드 스틱 입력 폴링
        var pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            if (stick.sqrMagnitude > 0.04f)
            {
                move = stick;
                return;
            }
        }

        // 입력이 없을 때 이동 벡터 0으로 리셋 (터치 조이스틱 등 외부 입력 유지)
        if (move.sqrMagnitude > 0f)
        {
            move = Vector2.zero;
        }
    }

    /// <summary>
    /// PlayerInput(Send Messages) 호환성 유지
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
