# CamShake 예제

`KGSHLib.CamShake` 로 카메라 로컬 위치를 흔드는 최소 예제입니다.

본편 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/CamShake.unity` 만 엽니다.
2. Play 합니다.
3. 프로그레스 바로 세기를 맞춘 뒤 셰이크 버튼을 누릅니다.
4. 앞의 큐브가 카메라와 같이 흔들리는지 봅니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `CamShakeExample.cs` | `CamShake.Shake(세기, 초)` 호출 |
| `CamShakeExampleHud.cs` | 세기 슬라이더 + 셰이크 버튼 |
| 씬 | `Assets/Scenes/Example/CamShake.unity` — 카메라에 `CamShake` |

## 역할

흔들 오브젝트에 컴포넌트를 붙인 뒤 세기와 지속 시간만 넘깁니다.

```csharp
camShake.Shake(0.3f, 0.4f);
```

기준점은 호출 순간의 `localPosition` 입니다. 시간이 끝나면 그 자리로 돌아갑니다. 흔들리는 중에 다시 호출하면 그때 위치가 새 기준점이 됩니다.

## HUD에서 확인할 것

| 조작 | 의미 |
|------|------|
| 세기 슬라이더 | `Shake` 에 넘기는 `amount` (`0` ~ `1`) |
| 셰이크 | 현재 세기와 고정 지속 시간(`0.4` 초)으로 흔들기 |

## 본편에서 쓰는 법

메인 카메라에 `CamShake` 를 붙이고 피격·폭발 타이밍에 `Shake` 를 호출합니다.

네이밍은 [`Assets/CODING_STYLE.md`](../../../../../CODING_STYLE.md) 를 따릅니다.
