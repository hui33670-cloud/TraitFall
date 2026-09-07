# 코딩 스타일 — 변수 네이밍 규칙

BasicSample 프로젝트에서 **신규 코드**에 적용하는 변수·필드 네이밍 규칙입니다.

> 클래스 템플릿(싱글톤, `Awake`/`Start` 구조)은 [`Assets/ReadME.txt`](Assets/ReadME.txt)를 참고하세요.

---

## 1. 기본 원칙

| 대상 | 규칙 | 예시 |
|------|------|------|
| 변수·필드 | camelCase | `followSpeed`, `targetTransform` |
| private 멤버 | `_` + camelCase | `_damage`, `_isTouching` |
| 클래스·메서드·프로퍼티 | PascalCase | `HGameInstance`, `PlayerMove()` |
| 열거형 타입 | `E_` + PascalCase | `E_CONTROL`, `E_NETWORK` |
| 상수 | PascalCase | `MaxHealth` |

**핵심 규칙**

1. 타입 접두사(`n`, `f`, `b`, `m_`)를 **쓰지 않습니다.**
2. 이름만으로 의미를 전달하고, bool은 `is` / `has` / `can`을 사용합니다.
3. Unity·컴포넌트 참조는 **의미 + 타입명**을 이름에 포함합니다. (`targetTransform`, `backRect`)

---

## 2. 필드 종류별 규칙

```mermaid
flowchart TD
    subgraph fields [필드 종류]
        pub["public 필드"]
        ser["SerializeField private"]
        pri["private 필드"]
        loc["지역 변수"]
    end

    pub --> rule1["camelCase\nfollowSpeed, targetTransform"]
    ser --> rule2["_camelCase\n_moveVector, _isTouching"]
    pri --> rule2
    loc --> rule3["camelCase\ndamage, elapsed"]
```

| 구분 | 규칙 | 예시 |
|------|------|------|
| public 필드 | camelCase | `followSpeed`, `curStage` |
| `[SerializeField] private` | `_` + camelCase | `_moveVector`, `_followSpeed` |
| private 멤버 | `_` + camelCase | `_damage`, `_startPosition` |
| 지역 변수 | camelCase | `int damage = 0` |
| bool | `is` / `has` / `can` | `isGameStarted`, `hasTarget` |
| 루프 | `i`, `j` | 예외 허용 |

```csharp
[Header("[플레이어]")]
public Transform targetTransform;
public float followSpeed = 0.2f;

[SerializeField] private Vector3 _moveVector;

private bool _isTouching;
private float _radius;
private Vector3 _startPosition;

void Update()
{
    int damage = 10;
    float elapsed = 0f;
    bool isAlive = true;
}
```

---

## 3. Unity / 컴포넌트 참조 이름

짧은 접미사(`Tfm`, `Go`) 대신 **읽기 쉬운 이름**을 사용합니다.

| 타입 | 권장 예시 |
|------|-----------|
| `GameObject` | `playerObject`, `bulletObject` |
| `Transform` | `targetTransform`, `cameraTransform` |
| `RectTransform` | `backRect`, `stickRect` |
| `Rigidbody` | `playerRigidbody` |
| `Collider` | `hitCollider` |
| `Animator` | `playerAnimator` |
| `Button` | `startButton`, `loginButton` |
| `TextMeshProUGUI` | `stageText` |
| 프로젝트 스크립트 | `leftJoystick`, `cameraCtrl` |

```csharp
public GameObject playerObject;
public Transform targetTransform;
public RectTransform backRect;
public HJoyStick leftJoystick;
public HCameraCtrl cameraCtrl;
```

---

## 4. 좋은 예 / 나쁜 예

```csharp
// Good
[SerializeField] private Vector3 _moveVector;
private float _followSpeed;
public Transform targetTransform;
int damage = CalculateDamage();
bool isGrounded = true;

// Bad
int nDamage;                              // 헝가리안 (신규 코드 금지)
int ndamage;                              // camelCase 위반
[SerializeField] private Vector3 moveVector;  // SerializeField인데 _ 없음
private float followSpeed;                // private인데 _ 없음
public float m_fSpeed;                    // public에 m_ + 헝가리안
private bool m_bTouch;                    // 구식 m_ + b 접두사
```

---

## 5. 예외 (DLL 내부만)

[`KGSHLib.dll`](Assets/Plugins/KGSHLib.dll) 내부 네이밍은 수정할 수 없습니다.

- `Singleton<T>.I`, `m_Instance`, `cStateList`, `StateList` 등
- 상속·호출 시 DLL API 이름은 그대로 사용

학생 작성 코드([`Assets/0_Common/1_LocalBundles/Scripts/`](Assets/0_Common/1_LocalBundles/Scripts/))는 이 문서 규칙을 따릅니다.

---

## 6. 프로젝트 내 참고 예시

| 파일 | 주요 필드 |
|------|-----------|
| [`HGameInstance.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Mngs/HGameInstance.cs) | `fixedFrame`, `isGameStarted`, `controlType`, `playerInfo` |
| [`HPlayerInfo.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Players/HPlayerInfo.cs) | `nickName`, `id`, `gold` |
| [`HCameraCtrl.cs`](Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/Camera/HCameraCtrl.cs) | `targetTransform`, `followSpeed`, `_startPosition` |
| [`HBillboard.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Etcs/HBillboard.cs) | `cameraTransform` |
| [`HJoyStick.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Etcs/HJoyStick.cs) | `backRect`, `stickRect`, `_moveVector`, `_isTouching`, `_radius` |
| [`LoginScene.cs`](Assets/0_Common/1_LocalBundles/Scripts/2_LoginScene/LoginScene.cs) | `idInput`, `passwordInput` |
| [`LobbyScene.cs`](Assets/0_Common/1_LocalBundles/Scripts/3_LobbyScene/LobbyScene.cs) | `lobbyCameraCtrl` |
| [`GameScene.cs`](Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/GameScene.cs) | `leftJoystick` |

---

## 7. 빠른 참조 치트시트

```
public                   →  followSpeed, targetTransform
private / SerializeField →  _damage, _moveVector, _isTouching
지역 변수                →  damage, elapsed
bool                     →  isAlive, hasTarget, canMove
Unity 참조               →  targetTransform, backRect, leftJoystick

신규 코드에서 금지       →  n_, f_, b_, s_, e_, m_ 접두사
```
