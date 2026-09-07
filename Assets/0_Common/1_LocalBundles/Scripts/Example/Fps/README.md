# Fps 예제

`KGSHLib.Fps` 를 상속하면 화면에 현재/최저 FPS가 그려지는 것을 보여 줍니다.

본편 `HUserFPS` 와 **같은 뼈대**입니다. 게임 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/Fps.unity` 만 엽니다.
2. Play 합니다.
3. 왼쪽 위 시안색 숫자(DLL)와 왼쪽 UGUI 패널을 확인합니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `FpsExample.cs` | `Fps` 상속. 부하 루프로 숫자를 내려 봄 |
| `FpsExampleHud.cs` | 설명 + 부하 켜기/끄기 |
| 씬 | `Assets/Scenes/Example/Fps.unity` |

## 역할

빈 오브젝트에 파생 컴포넌트만 붙이면 OnGUI가 나옵니다.

```csharp
public class UserFps : Fps { }
```

표시 형식은 `ms  현재FPS / 최저FPS` 입니다. 최저값은 1초마다 리셋됩니다. 첫 프레임처럼 `deltaTime` 이 0이면 그리지 않습니다.

## HUD에서 확인할 것

| 표시 / 버튼 | 의미 |
|-------------|------|
| 시안색 라벨 | DLL `Fps.OnGUI` |
| 부하 켜기 | CPU를 잠시 무겁게 해서 FPS가 내려가는지 |
| 부하 끄기 | 다시 가볍게 |

## 본편에서 쓰는 법

본편은 `HUserFPS : Fps` 입니다. 씬에 하나 두면 됩니다.

네이밍은 [`Assets/CODING_STYLE.md`](../../../../../CODING_STYLE.md) 를 따릅니다.
