# Zip 예제

`KGSHLib.Zip` 의 LZF 압축/해제를 보여주는 최소 예제입니다.

API는 전부 **static** 입니다. `Zip` 컴포넌트를 붙일 필요는 없습니다. 본편 매니저·로컬라이즈는 쓰지 않습니다.

## 실행

1. `Assets/Scenes/Example/Zip.unity` 만 엽니다.
2. Play 합니다.
3. 왼쪽 UGUI 패널로 원문/압축 크기를 확인합니다.

이 씬은 `1_LogoScene` ~ `4_GameScene` **Build Settings에 넣지 않습니다.**

## 파일

| 파일 | 역할 |
|------|------|
| `ZipExample.cs` | `Zip.Compress` / `Zip.ZipWebDecompress` 호출 |
| `ZipExampleHud.cs` | 바이트 수와 왕복 결과 |
| 씬 | `Assets/Scenes/Example/Zip.unity` |

## 역할

문자열을 UTF-8로 만든 뒤 LZF로 줄입니다. 네트워크 페이로드를 줄일 때 씁니다.

```csharp
byte[] zipped = Zip.Compress("hello hello hello");
string text = Zip.ZipWebDecompress(zipped);
```

짧은 문자열은 헤더 때문에 원문보다 커질 수 있습니다. 반복이 많은 긴 문자열이 줄어듭니다. 손상된 데이터는 원본을 그대로 반환합니다.

## HUD에서 확인할 것

| 표시 / 버튼 | 의미 |
|-------------|------|
| 원문 바이트 | `Zip.StringToByte` 길이 |
| 압축 바이트 | `Zip.Compress` 결과 길이 |
| 왕복 일치 | 풀었을 때 원문과 같은지 |
| 다시 압축 | 인스펙터 `sampleText` 로 다시 계산 |

## 본편에서 쓰는 법

빈 스크립트에서 static 만 호출합니다.

```csharp
byte[] payload = Zip.Compress(json);
string json = Zip.ZipWebDecompress(payload);
```

네이밍은 [`Assets/CODING_STYLE.md`](../../../../../CODING_STYLE.md) 를 따릅니다.
