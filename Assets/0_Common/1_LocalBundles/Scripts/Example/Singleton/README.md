# Singleton 예제

`KGSHLib.Singleton<T>` 를 어떻게 쓰는지 보여주는 최소 예제입니다.

본편의 `HGameInstance.I`, `HSoundMng.I` 와 **같은 뼈대**입니다. 게임 매니저나 테이블/로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/Singleton.unity` 만 엽니다.
2. Play 합니다.
3. 왼쪽 UGUI 패널로 동작을 확인합니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `SingletonExample.cs` | `Singleton<SingletonExample>` 상속. `status` 를 들고 `.I` 로 접근 |
| `SingletonExampleHud.cs` | Destroy 후에도 남는 HUD. `.I` 있음/없음과 버튼을 그림 |
| 씬 | `Assets/Scenes/Example/Singleton.unity` |

## 역할

씬에 이 컴포넌트가 **하나** 있을 때, 다른 스크립트에서 `new` 하지 않고 정적 프로퍼티로 같은 인스턴스를 씁니다.

```csharp
SingletonExample.I.SetStatus("clicked");
string current = SingletonExample.I.status;
```

## 동작

1. `I` 를 처음 쓰면 정적 캐시가 비어 있으면 씬에서 `SingletonExample` 을 찾습니다.
2. 오브젝트를 Destroy 하면 DLL의 `OnDestroy` 가 캐시를 비웁니다. 그 직후 `I` 는 `null` 입니다.
3. 다시 컴포넌트를 붙인 뒤 `I` 를 쓰면 씬에서 새로 찾습니다.

파생 클래스에서 `OnDestroy` 를 쓰면 **반드시** `base.OnDestroy()` 를 호출하세요. 빼면 캐시가 파괴된 객체를 가리킬 수 있습니다.

## HUD에서 확인할 것

| 버튼 / 표시 | 의미 |
|-------------|------|
| `SingletonExample.I` 있음/없음 | 캐시(또는 재탐색) 결과 |
| `status` | 같은 인스턴스의 필드인지 |
| 상태 문자열 변경 | `I.SetStatus` 로 같은 객체를 바꿈 |
| 싱글톤 오브젝트 Destroy | 캐시가 비는지 (HUD는 남음) |
| 싱글톤 다시 생성 | 새 오브젝트를 붙인 뒤 `I` 가 다시 잡히는지 |

## 본편에서 쓰는 법

빈 오브젝트에 파생 컴포넌트를 하나 붙이고, 다른 코드에서는 `.I` 만 호출합니다.

```csharp
public class MyMng : Singleton<MyMng>
{
    protected MyMng() { }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }
}
```

새 스크립트는 **BasicSample → 새 스크립트 (Singleton)...** 으로 만들 수 있습니다. Project 창에서 폴더를 고른 뒤 실행합니다.

네이밍은 [`Assets/CODING_STYLE.md`](../../../../../CODING_STYLE.md) 를 따릅니다. (`I`, `m_Instance` 같은 DLL 이름은 그대로 둡니다.)
