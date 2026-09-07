# SingleState_Guard 예제

`KGSHLib.SingleState` 로 경비병이 한 번에 행동 하나만 하는 예제입니다.

본편 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/SingleState_Guard.unity` 만 엽니다.
2. Play 합니다.
3. 파란 경비병이 웨이포인트를 왕복하는지 봅니다.
4. WASD 또는 방향키로 노란 상자를 원 안에 둡니다.
5. 경계(노랑) → 추적(빨강)이 이어지는지 봅니다.
6. 원 밖으로 빼면 복귀(회색) 후 다시 순찰인지 봅니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `SingleStateGuardExample.cs` | 따로 둔 상태를 `ChangeState` 로 전환 |
| `PatrolState.cs` | 순찰. 웨이포인트 왕복 |
| `AlertState.cs` | 경계. 잠깐 멈춰 쳐다봄 |
| `ChaseState.cs` | 추적. 침입자를 따라감 |
| `ReturnState.cs` | 복귀. 마지막 순찰 지점으로 |
| `SingleStateGuardExampleHud.cs` | 지금 상태 + 키보드 안내 |
| 씬 | `Assets/Scenes/Example/SingleState_Guard.unity` |

## HUD에서 확인할 것

| 조작 | 의미 |
|------|------|
| WASD / 방향키 | 노란 상자를 옮김 |

히스토리 뒤/앞은 이 씬에서 쓰지 않습니다. 그건 `SingleState` 예제에서 확인합니다.
