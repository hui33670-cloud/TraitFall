# SingleState_Box 예제

`KGSHLib.SingleState` 로 상자가 대기 또는 이동 하나만 하는 예제입니다.

본편 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/SingleState_Box.unity` 만 엽니다.
2. Play 한 뒤 Game 창을 클릭합니다.
3. 가만히 있으면 회색 대기인지 봅니다.
4. WASD 또는 방향키를 누르면 파란 이동이 되며 상자가 움직이는지 봅니다.
5. 키를 떼면 대기로 돌아가는지 봅니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `SingleStateBoxExample.cs` | 따로 둔 상태를 `ChangeState` 로 전환 |
| `IdleState.cs` | 대기. 키가 오면 이동 |
| `MoveState.cs` | 이동. 키를 떼면 대기 |
| `SingleStateBoxExampleHud.cs` | 지금 상태 + 키보드 안내 |
| 씬 | `Assets/Scenes/Example/SingleState_Box.unity` |

한 번에 상태 하나라서 앞/뒤/좌/우를 동시에 켜지 않습니다. 이동 하나가 입력 벡터로 밉니다.

히스토리 뒤/앞은 이 씬에서 쓰지 않습니다. 그건 `SingleState` 예제에서 확인합니다.
