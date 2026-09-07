# SingleState 예제

`KGSHLib.SingleState` 로 대기 / 플레이 / 결과 방을 하나씩 켜는 예제입니다.

본편 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/SingleState.unity` 만 엽니다.
2. Play 합니다.
3. 대기 / 플레이 / 결과 버튼으로 앞 큐브 색이 바뀌는지 봅니다.
4. 뒤로 / 앞으로로 히스토리가 움직이는지 봅니다.
5. 뒤로 간 뒤 다른 방을 누르면 앞길이 사라지는지 봅니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `SingleStateExample.cs` | `ChangeState` / `Back` / `Forward` |
| `IdleRoom.cs` | 대기. 큐브 흔들림 + 대기 UI |
| `PlayRoom.cs` | 플레이. 회전 + 초 세기 UI |
| `ResultRoom.cs` | 결과. 크기 변화 + 결과 UI |
| `SingleStateExampleHud.cs` | 방 버튼 + 히스토리 라벨 |
| 씬 | `Assets/Scenes/Example/SingleState.unity` |

## HUD에서 확인할 것

| 조작 | 의미 |
|------|------|
| 대기 / 플레이 / 결과 | `ChangeState` — 히스토리에 쌓임 |
| 뒤로 | `Back` — 안 쌓임 |
| 앞으로 | `Forward` — 안 쌓임 |

현재 칸은 히스토리에서 `[이름]` 으로 표시됩니다.
