# GameSoundMng 예제

`KGSHLib.GameSoundMng<T>` 를 어떻게 쓰는지 보여주는 최소 예제입니다.

본편 `HSoundMng` 는 쓰지 않습니다. DLL의 BGM `Stop`/`Pause`/`Resume` 만 페이드합니다. 효과음은 즉시입니다.

## 실행

1. `Assets/Scenes/Example/GameSoundMng.unity` 만 엽니다.
2. Play 합니다.
3. 슬라이더와 버튼으로 볼륨·재생을 확인합니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `GameSoundMngExample.cs` | `GameSoundMng` 상속. BGM/SFX 재생·잠시 멈춤·이어 재생·정지 |
| `GameSoundMngExampleHud.cs` | 마스터 / 배경음 / 효과음 슬라이더 + 버튼 |
| 씬 | `Assets/Scenes/Example/GameSoundMng.unity` |

클립은 기존 Sounds를 참조합니다.

- BGM: `E_BGM_TESTBGM` (`E_BGM_TESTBGM.mp3`)
- SFX: `3 EatBullet` (`3 EatBullet.mp3`)

재생 키는 **클립의 `name`** 입니다.

## 역할

볼륨은 세 줄입니다.

```
실제 출력 = 마스터 × 채널 슬라이더
```

마스터를 내려도 BGM/SFX 슬라이더 숫자는 그대로이고, 귀로 들리는 크기만 줄어듭니다. HUD의 **실제** 값이 그 곱입니다.

```csharp
GameSoundMngExample.I.Play("E_BGM_TESTBGM", true, true);   // BGM 루프
GameSoundMngExample.I.Play("3 EatBullet", false, false);  // SFX 한 번
GameSoundMngExample.I.SetMasterVolume(0.5f);
GameSoundMngExample.I.SetVolume(0.7f, true);              // BGM 슬라이더
GameSoundMngExample.I.SetVolume(0.85f, false);            // SFX 슬라이더
GameSoundMngExample.I.Stop(true);                         // 기본 0.5초 페이드 후 정지
GameSoundMngExample.I.Pause(true);                        // 페이드 후 잠시 멈춤
GameSoundMngExample.I.Resume(true);                       // 페이드 인
GameSoundMngExample.I.Stop(true, 0f);                     // 즉시 정지
```

## HUD에서 확인할 것

| 조작 | 의미 |
|------|------|
| 전체 볼륨 슬라이더 | `SetMasterVolume` — 채널 저장값은 유지 |
| 배경음 / 효과음 슬라이더 | `SetVolume(v, true/false)` |
| 저장 / 실제 라벨 | 저장=채널 슬라이더, 실제=마스터×채널 |
| BGM 재생 / 잠시 멈춤 / 이어 재생 / 정지 | 루프 BGM만 페이드. `Stop`/`Pause` 는 서서히 줄이고, `Resume` 은 이어서 다시 키움 |
| SFX 재생 | 효과음 한 번 |

## 본편에서 쓰는 법

빈 오브젝트에 파생 컴포넌트를 하나 두고 `GameSoundList`에 클립을 넣은 뒤 `.I.Play` 를 호출합니다. 본편은 `HSoundMng` 가 그 역할을 합니다.

네이밍은 [`Assets/CODING_STYLE.md`](../../../../../CODING_STYLE.md) 를 따릅니다. DLL 필드명(`GameSoundList`, `I`)은 그대로 둡니다.
