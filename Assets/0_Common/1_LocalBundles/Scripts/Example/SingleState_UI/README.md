# SingleState_UI 예제

`KGSHLib.SingleState` 로 UGUI 화면을 한 번에 하나만 켜는 예제입니다.

본편 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/SingleState_UI.unity` 만 엽니다.
2. Play 한 뒤 Game 창을 클릭합니다.
3. 처음이 홈 화면인지 봅니다.
4. 위쪽 **가방** / **상점** 탭을 눌러 가운데 패널만 바뀌는지 봅니다.
5. 한 번에 화면 하나만 켜져 있는지 봅니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `SingleStateUiExample.cs` | 따로 둔 상태를 `ChangeState` 로 전환 |
| `HomeState.cs` | 홈 패널 On/Off |
| `BagState.cs` | 가방 패널 On/Off |
| `ShopState.cs` | 상점 패널 On/Off |
| `SingleStateUiExampleHud.cs` | 탭 버튼 + 지금 화면 안내 |
| 씬 | `Assets/Scenes/Example/SingleState_UI.unity` |

각 상태가 `Enter` 에서 자기 패널을 켜고 `Exit` 에서 끕니다.

히스토리 뒤/앞은 이 씬에서 쓰지 않습니다. 그건 `SingleState` 예제에서 확인합니다.
