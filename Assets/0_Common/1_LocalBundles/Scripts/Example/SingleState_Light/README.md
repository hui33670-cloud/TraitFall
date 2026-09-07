# SingleState_Light 예제

`KGSHLib.SingleState` 로 신호등이 한 번에 불 하나만 켜는 예제입니다.

본편 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/SingleState_Light.unity` 만 엽니다.
2. Play 합니다.
3. 빨간 불이 켜졌다가 초록, 노랑으로 바뀌는지 봅니다.
4. 다시 빨강으로 돌아오는지 봅니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `SingleStateLightExample.cs` | 따로 둔 상태를 `ChangeState` 로 전환 |
| `RedState.cs` | 빨강. 기다린 뒤 초록 |
| `GreenState.cs` | 초록. 기다린 뒤 노랑 |
| `YellowState.cs` | 노랑. 기다린 뒤 빨강 |
| `SingleStateLightExampleHud.cs` | 지금 불 이름 |
| 씬 | `Assets/Scenes/Example/SingleState_Light.unity` |

히스토리 뒤/앞은 이 씬에서 쓰지 않습니다. 그건 `SingleState` 예제에서 확인합니다.
