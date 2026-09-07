# SecurityMng 예제

`KGSHLib.SecurityMng<T>` 의 문자열 AES 암·복호화를 보여주는 최소 예제입니다.

**int 전용이 아닙니다.** 값 범위 0~255 제한도 없습니다. 평문은 아무 문자열이나 됩니다.

본편 `HSecurityMng` / `HGameInstance.securityKey` 는 쓰지 않습니다. 예제 전용 키를 코드에 둡니다.

## 실행

1. `Assets/Scenes/Example/SecurityMng.unity` 만 엽니다.
2. Play 합니다.
3. 왼쪽 UGUI 패널에서 평문·암호문·복원을 확인합니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `SecurityMngExample.cs` | `SecurityMng` 상속. `Initialize` / `Encrypt` / `Decrypt` |
| `SecurityMngExampleHud.cs` | 평문·암호문·왕복 결과 |
| 씬 | `Assets/Scenes/Example/SecurityMng.unity` |

## 역할

키와 IV를 넣은 뒤 문자열만 넘깁니다. 키는 32바이트, IV는 16바이트로 맞춰집니다.

```csharp
SecurityMngExample.I.Initialize(secretKey, iv);
string cipher = SecurityMngExample.I.Encrypt("KGSHLib Security 1000");
string plain = SecurityMngExample.I.Decrypt(cipher);
```

키가 없거나 복호화에 실패하면 입력 문자열을 그대로 반환합니다.

## HUD에서 확인할 것

| 표시 / 버튼 | 의미 |
|-------------|------|
| 평문 | 인스펙터 `plainText` |
| 암호문 | Base64. 원문과 달라야 함 |
| 복원 / 왕복 일치 | `Decrypt` 결과가 평문과 같은지 |
| 다시 암호화 | 인스펙터 값으로 다시 계산 |

## 본편에서 쓰는 법

본편은 `HSecurityMng` 가 `HGameInstance.I.securityKey` 로 `Initialize` 합니다.

```csharp
public class MySecurity : SecurityMng<MySecurity>
{
    protected MySecurity() { }
}
```

네이밍은 [`Assets/CODING_STYLE.md`](../../../../../CODING_STYLE.md) 를 따릅니다. DLL 필드명(`I`)은 그대로 둡니다.
