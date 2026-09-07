# 구글 시트 연동 예제 (GoogleSheets)

구글 시트를 CSV로 공개 발행해서 게임에서 읽어오고, 파싱한 데이터를 화면에 표시한 뒤 로컬 SQLite에 저장하는 예제입니다.

- **씬:** `Assets/Scenes/Example/GoogleSheets.unity` — 이 씬만 단독으로 Play 합니다. 본편 빌드에는 포함하지 않습니다.
- **본편 매니저(HGameInstance, DebugMng 등) 미사용** — 다른 Example 씬들과 마찬가지로 `1_LogoScene`을 거치지 않고 이 씬 하나만 재생해도 동작하도록 순수 `Debug.Log`만 씁니다.

## 파일 구성

| 파일 | 역할 |
|---|---|
| [`GoogleSheetTest.cs`](GoogleSheetTest.cs) | 씬의 메인 컨트롤러. 구글 시트 CSV 다운로드 → 파싱 → 목록 UI 생성 → DB 저장 버튼 처리 |
| [`GoogleSheetDb.cs`](GoogleSheetDb.cs) | 이 예제 전용 SQLite 저장소(`GoogleSheetDb`)와 저장 데이터 모델(`GoogleSheetEntry`) |
| [`GoogleSheetKeyValueItem.cs`](GoogleSheetKeyValueItem.cs) | 파싱된 (키, 값) 한 줄을 스크롤 목록에 표시하는 아이템 프리팹용 뷰 |

## 구글 시트를 CSV 링크로 공개하는 법

1. 구글 시트에서 **파일 → 공유 → 웹에 게시**를 엽니다.
2. 게시할 시트를 선택하고, 형식을 **쉼표로 구분된 값(.csv)**으로 지정합니다.
3. **게시**를 누르고 생성된 URL을 복사합니다.
4. 시트의 A열은 키(예: `Gold`), B열은 값(예: `500`)으로 구성하고, **첫 번째 행은 제목 행**(예: `ID, Value`)이어야 합니다 — 파싱 시 1번째 줄(인덱스 0)은 건너뜁니다.

## 씬에서 사용하는 법

1. `GoogleSheets.unity`를 엽니다. 씬에는 `Google sheets tester`(`GoogleSheetTest` 컴포넌트), `input url`(주소 입력창), `Pull Google Sheets btn`(가져오기 버튼), `save to localdb btn`(저장 버튼), `output panel`의 `Scroll View`(결과 목록)가 이미 구성되어 있습니다.
2. Play 한 뒤 입력창에 위에서 복사한 CSV 링크를 붙여넣고 **Pull Google Sheets** 버튼을 누릅니다.
3. 성공하면 콘솔에 원본 CSV와 파싱 로그가 찍히고, 스크롤 목록에 (키, 값) 아이템이 하나씩 생깁니다.
4. **save to localdb** 버튼을 누르면 방금 가져온 데이터가 로컬 SQLite에 저장됩니다. (먼저 가져오기를 한 번 이상 해야 저장할 데이터가 있습니다.)

## 저장되는 DB

본편이 쓰는 `info.db`와는 **완전히 분리된 별도 파일** `GoogleSheet.db`를 씁니다 — 암호화 없이 단순 저장/조회만 하는 테스트 목적이라 본편 DB와 섞지 않았습니다.

- **경로:** `Application.persistentDataPath/GoogleSheet.db` (Windows 예: `%userprofile%\AppData\LocalLow\<회사명>\<제품명>\GoogleSheet.db`)
- **테이블:** `SheetData` (`key` TEXT PRIMARY KEY, `value` TEXT) — 같은 키로 다시 저장하면 `INSERT OR REPLACE`로 덮어씁니다.

[DB Browser for SQLite](https://sqlitebrowser.org/)로 파일을 열어서 확인할 수 있습니다.

```sql
-- 테이블 목록 확인
SELECT name FROM sqlite_master WHERE type = 'table';

-- 전체 조회
SELECT key, value FROM SheetData;

-- 특정 키만 조회 (문자열은 작은따옴표 필수)
SELECT key, value FROM SheetData WHERE key = 'Gold';
```

## 코드로 다시 불러오기

```csharp
var db = new GoogleSheetDb();
List<GoogleSheetEntry> entries = db.LoadEntries();
db.Close();
```
