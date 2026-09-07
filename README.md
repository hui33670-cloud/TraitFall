# BasicSample

Unity 6 기반 학생용 게임 프로그래밍 예제 프로젝트입니다.

## 요구 사항

| 항목 | 버전 |
|------|------|
| Unity Editor | **6000.3.17f1** (Unity 6) |
| 렌더 파이프라인 | URP 17.4.0 |

다른 Unity 버전에서는 패키지 호환 문제가 발생할 수 있습니다.

## 프로젝트 열기

1. Unity Hub에서 **Unity 6000.3.17f1**을 설치합니다.
2. **Add** → 이 프로젝트 폴더(`BasicSample`)를 선택합니다.
3. 첫 실행 시 패키지 임포트가 완료될 때까지 기다립니다.
4. 시작 씬: `Assets/Scenes/1_LogoScene.unity`

## 씬 흐름

```
1_LogoScene → 2_LoginScene → 3_LobbyScene → 4_GameScene
```

- **LogoScene**: 앱 시작, 전역 매니저(`HGameInstance` 등) 초기화
- **LoginScene**: 게스트 또는 ID/PW 로그인
- **LobbyScene**: 게임 시작 / 종료
- **GameScene**: 실제 게임플레이 (학생 구현 영역)

## 학생 작업 경로

핵심 스크립트는 아래 폴더에 있습니다.

```
Assets/0_Common/1_LocalBundles/Scripts/
├── 0_Common/          # 공통 매니저, 플레이어, 유틸
├── 1_LogoScene/
├── 2_LoginScene/
├── 3_LobbyScene/
└── 4_GameScene/       # 게임플레이, 상태 머신, 카메라
```

코딩 가이드:

- **변수 네이밍 규칙:** [`Assets/CODING_STYLE.md`](Assets/CODING_STYLE.md)
- **싱글톤 템플릿, 디버그 출력:** [`Assets/ReadME.txt`](Assets/ReadME.txt)

## UI 프리팹 명명 규칙

- **UI 프리팹은 `UI_` 접두사**, **붙는 컴포넌트 클래스는 `UI` 접두사(언더스코어 없이)**로 맞춥니다
  (`Assets/0_Common/1_LocalBundles/Prefabs/UI/`) — 예: `UI_MsgBox.prefab` ↔ `UIMsgBox`,
  `UI_MsgBoxBtnGroup.prefab` ↔ `UIMsgBoxBtnGroup`, `UI_PopupMessage.prefab` ↔ `UIPopupMessage`.
- 이름은 담는 내용으로 짓습니다 — 메시지 전용이 아니라 결과창·선택창 등 범용 팝업이면 `Popup`.
- **기능 단위로 하위 폴더**를 만들어 관련 프리팹을 모읍니다 — 예:
  - `Prefabs/UI/Popup/` — `UI_PopupMessage`, `UI_PopupChoice`, `UI_PopupResult`, `UI_PopupReward`, `UI_PopupButton`, `UI_RewardItem`
  - `Prefabs/Keybinding/` — `KeyBindingRow.prefab`, `KeyBindingHeader.prefab`
- 프리팹 이름을 바꾸거나 옮길 때는 **`.meta` 파일을 반드시 같이** 옮겨 GUID(참조 연결)를 유지합니다.
- `Prefabs/Example/` 아래 예제 프리팹은 이 규칙에서 제외합니다 (예제 씬 단독 재생 목적).

## 주요 구현 과제 (스텁)

아래 기능은 골격만 제공되며, 학생이 직접 구현합니다.

| 파일 | 과제 내용 |
|------|-----------|
| `HRoot.cs` | `PlayerMove()` — 플레이어 이동 |
| `HJoyStick.cs` | 터치/드래그 입력 처리 (주석 해제 및 구현) |
| `HGSStage_1~7.cs` | 각 스테이지 `Enter` / `Execute` / `Exit` |
| `LobbyScene.cs` | `Initialized()` — 로비 초기화 |
| `HGameInstance.cs` | `OnDisableNetwork()` — 네트워크 끊김 UI |

## 외부 라이브러리 (KGSHLib.dll)

`Assets/Plugins/KGSHLib/{버전}/KGSHLib.dll`은 **소스 없이 제공되는 프레임워크 DLL**입니다. 폴더 이름이 지금 쓰는 빌드 버전입니다. 파일 이름은 항상 `KGSHLib.dll`입니다. 같은 폴더의 `KGSHLib.xml`이 있으면 에디터에서 API 툴팁이 보입니다. 배포본은 내부 이름을 난독화하고 `.pdb` 는 넣지 않습니다.

라이브러리 소스는 옆 폴더 `DLLInUnity`입니다. Rider **Build** (`Cmd+F9`) 한 번에 버전 증가, 난독화, 이 프로젝트 `Plugins` 와 `Manual/` 복사가 됩니다. Rider Play가 아닙니다. 복사 뒤에는 Unity Editor를 포커스하면 새 DLL을 읽습니다. 씬 Play는 Unity Editor에서 합니다.

로컬 문서: Finder에서 [`Manual/index.html`](Manual/index.html) 을 엽니다. 바뀐 내용은 [`Manual/changes.html`](Manual/changes.html) 입니다.

다음 기반 클래스를 제공합니다.

- `Singleton<T>` — 싱글톤 패턴 (`HGameInstance.I` 등)
- `SingleState` — 상태를 하나씩 전환하는 머신. `ChangeState` / `Back` / `Forward`
- `SingleState<T>` — 같은 머신 + `I` (`HGSStateMng`)
- `MultState` — 상태를 여러 개 동시에 켜는 머신
- `StateRoot` — 상태 머신 한 단계 (`HGSStage_N` 상속)
- `GameSoundMng` — 사운드 매니저 베이스 (`HSoundMng`)
- `SecurityMng` — 암호화 매니저 베이스 (`HSecurityMng`)

> DLL 내부 구현은 수정할 수 없습니다. 상속 클래스에서 확장하는 방식으로 사용하세요.

## 사운드 (`HSoundMng`)

- **매니저:** [`HSoundMng.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Mngs/HSoundMng.cs) (`SoundClipNames`, `AudioSettingsSave` 포함)

### 기본 재생

```csharp
HSoundMng.I.Play(SoundClipNames.EatBullet);
HSoundMng.I.Play("3 EatBullet");  // 문자열 직접 사용도 가능
```

### BGM (페이드·크로스페이드)

```csharp
HSoundMng.I.PlayBgm(SoundClipNames.BgmTest, fadeIn: 1f);
HSoundMng.I.CrossfadeBgm(SoundClipNames.BgmTest, duration: 1f);
HSoundMng.I.StopBgm(fadeOut: 0.5f);
```

### 일시정지 / 볼륨 / 저장

```csharp
HSoundMng.I.PauseAll();
HSoundMng.I.ResumeAll();

HSoundMng.I.SetBgmVolume(0.7f);
HSoundMng.I.SetSfxVolume(0.5f);
HSoundMng.I.SetMute(muteSfx: false, muteBgm: true);
HSoundMng.I.SaveSettings();  // info.db Settings/audio 에 저장
```

앱 백그라운드 진입 시 자동 일시정지, 복귀 시 재개됩니다.

## 로컬 DB (SQLite — info.db + JsonStore)

게임 데이터는 기기 로컬 `info.db`의 **`JsonStore` 테이블**에 JSON으로 저장합니다 (`Application.persistentDataPath`). Play 시 파일·테이블이 자동 생성됩니다.

- **브릿지(진입점):** [`HLocalDBMng.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Mngs/HLocalDBMng.cs) (`HLocalDBMng.I`로 접근, 저장 구현은 `ILocalStorage`로 추상화되어 교체 가능)
- **추상화 인터페이스:** [`ILocalStorage.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Mngs/ILocalStorage.cs)
- **SQLite 구현체:** [`HSQLiteLocalStorage.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Mngs/HSQLiteLocalStorage.cs) (SQL 쿼리 위치)
- **category / rowKey 상수:** [`LocalDbCategory.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Mngs/LocalDbCategory.cs) — `LocalDbCategory`(`Player`, `Settings`, `Inventory` …)와 `LocalDbRowKey`(`Main`, `Audio` …)로 분리
- **초기화:** `HGameInstance` 시작 시 `Initialize` + `LoadJson` (플레이어)
- **저장 예시:**
  ```csharp
  HLocalDBMng.I.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, HGameInstance.I.playerInfo);
  ```
- **로드 예시:**
  ```csharp
  var info = HLocalDBMng.I.LoadJson<HPlayerInfo>(LocalDbCategory.Player, LocalDbRowKey.Main);
  ```
- **데이터 종류:** category는 `LocalDbCategory`, rowKey는 `LocalDbRowKey`에 문자열 추가 후 `SaveJson`/`LoadJson` 사용 (CREATE TABLE 불필요)

### JsonUtility 주의 (로컬 저장)

- `List<T>`, `Dictionary`는 직접 직렬화되지 않음 → 래퍼 클래스 사용 (`[Serializable] class Wrapper { public List<int> items; }`)
- 필드는 `public` 또는 `[SerializeField]` 필요
- 서버 JSON 파싱은 [`JsonParser.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Etcs/JsonParser.cs) (JsonFx) — 로컬 저장과 별도

### 암호화

`info.db`는 앱 내부 고정 키로 암호화되어 있습니다 (`com.gilzoide.sqlite-net`이 번들한 SQLite3MultipleCiphers, ChaCha20 cipher). 리버스 엔지니어링 방지 목적이 아니라, DB 파일을 텍스트/DB 뷰어로 열어 값을 열람·수정하는 걸 막는 수준입니다.

- **키:** `HSQLiteLocalStorage.cs`의 `DbEncryptionKey` 상수
- **평문 DB 자동 마이그레이션:** 암호화 키를 바꾸거나, 암호화 적용 전 평문 `info.db`가 남아있으면 `Initialize()`가 열기에 실패한 파일을 자동으로 지우고 새 암호화 DB로 재생성합니다. **이 시점에 기존 저장 데이터는 모두 사라집니다.**
- **DB 뷰어로 열기:** 일반 [DB Browser for SQLite](https://sqlitebrowser.org/)나 SQLCipher 전용 빌드로는 열리지 않습니다(암호화 방식이 다름). 아래 도구를 사용하세요.
  - [TkSQLite-Cipher](https://github.com/yyamasak/TkSQLite-Cipher/releases) (GUI, Windows) — 파일 열 때 비밀번호 칸에 `DbEncryptionKey` 값 입력
  - [sqlite3mc 공식 CLI 셸](https://github.com/utelle/SQLite3MultipleCiphers/releases) — 실행 후 `PRAGMA key = '<DbEncryptionKey 값>';` 먼저 입력, `.tables` / `SELECT * FROM JsonStore;`로 확인

## 테이블 데이터 (`TableMng`)

아이템/상점 같은 기획 데이터를 JSON으로 관리합니다. 에디터에서는 `Assets/0_Common/1_LocalBundles/TableDataJ/*.json`을 그대로 읽고, 빌드에서는 **Tools → Table → Bin Generator**로 만든 암호화된 바이너리(`TableData/bin_*.bytes`, Addressable)를 읽습니다.

- **스크립트 위치:** `Assets/0_Common/1_LocalBundles/Scripts/0_Common/0_DataTableManager/`
- **테이블 전체 조회:**
  ```csharp
  var item = TableMng.Get<ItemData>();
  foreach (var row in item.KG_ITEM_CONSUMABLE)
      Debug.Log($"{row.iID} {row.name}");
  ```
- **행 하나만 iID로 조회:**
  ```csharp
  var row = TableMng.Get<ItemConsumableRow>(10000);
  ```
- 모든 row 클래스는 `TableRowBase`(`public int iID`)를 상속하고, `iID <= 0`인 행은 로드 시 자동 제외됩니다. JSON에 없는 계산/파생 필드가 필요하면 `TableRowBase.OnParsed()`를 오버라이드하세요.

새 테이블 추가, JSON 구조 규칙, `OnParsed()` 후처리 훅, bin 생성 방법, 암호화 방식 등 자세한 내용은 **[Assets/TABLE_SYSTEM.md](Assets/TABLE_SYSTEM.md)** 참고.

## 로컬라이제이션 (다국어)

[Unity Localization](https://docs.unity3d.com/Packages/com.unity.localization@latest) 패키지를 사용합니다. 기본 언어는 한국어, 추가 언어는 영어입니다.

- **String Table Collection:** `Assets/0_Common/1_LocalBundles/Localization/Localize.asset` (테이블: `Localize_ko-KR`, `Localize_en`)
- **정적 UI 텍스트:** [`TextLocalizer.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/3_Localization/TextLocalizer.cs) (`kgsh.localization.TextLocalizer`)를 `TMP_Text`가 붙은 오브젝트에 추가하고, Inspector의 `String Reference`에서 테이블/키를 지정. `Editor Preview Locale`로 Play 전 미리보기 언어 선택 가능
- **런타임에 코드로 생성하는 텍스트**는 `textLocalizer.SetKey(key)` 로 지정 (테이블 이름은 `LocalizeTable` enum으로 관리, 기본값 `Localize`). 예: `KeyBindingRowView`, `KeyBindingHeaderView`
- **언어 전환:** `LocalizationSettings.SelectedLocale`을 바꾸면 구독 중인 텍스트가 자동 갱신됨 (`HLanguagePanel.cs`가 드롭다운으로 제공)

새 UI 텍스트를 추가할 때는 하드코딩하지 말고, 위 방식 중 하나로 String Table에 키를 등록해서 사용하세요.

### 번역 CSV Import / Export

번역은 에디터 안에서 값을 직접 치는 대신, **CSV로 내보내서 수정한 뒤 다시 가져오는 방식**을 씁니다(번역가에게 CSV만 넘기면 되는 방식). 구글 스프레드시트 연동 기능도 패키지에 있지만 이 프로젝트에서는 사용하지 않습니다 — CSV import/export를 직접 해보는 것도 과제 범위입니다.

**내보내기(Export):**

1. **Window → Asset Management → Localization Tables**를 엽니다.
2. `Localize` 컬렉션을 선택합니다.
3. 오른쪽 위 점 세 개(⋮) 메뉴 → **Export → CSV** (댓글/메타데이터까지 포함하려면 **CSV (With Comments)**).
4. 저장 위치를 지정하면 로케일별 컬럼(`Key`, `Id`, `한국어(ko-KR)`, `English(en)` …)이 있는 `.csv`가 생성됩니다.

**수정 후 가져오기(Import):**

1. CSV를 엑셀/구글시트 등에서 열어 로케일 컬럼(값) 부분만 수정합니다 — **Key**/**Id** 컬럼은 건드리지 마세요.
2. 같은 ⋮ 메뉴 → **Import → CSV**(전체 덮어쓰기) 또는 **CSV (Merge)**(CSV에 있는 항목만 갱신, 나머지는 유지).
3. 수정한 CSV 파일을 선택하면 반영됩니다.

**새 키를 CSV에서 추가하려면** 해당 행의 **Id를 0 또는 빈 칸**으로 두고 Import하면 새 Id가 자동 발급됩니다.

Export/Import는 **String Table 창**(로케일 하나만), **String Table Collection 창**, **Localization Tables 창**(둘 다 전체 로케일) 어디서나 가능합니다.

## 키 바인딩 설정 (`KeyBindingPanel`)

`2_LoginScene`의 `HOption_Btn` → 설정 패널에서 Player 액션맵의 키보드 바인딩을 리바인딩할 수 있습니다. 게임패드/조이스틱/XR/터치 바인딩은 대상에서 제외됩니다.

- **대상 에셋:** [`HPlayerControls.inputactions`](Assets/0_Common/1_LocalBundles/InputActions/HPlayerControls.inputactions)의 Player 액션맵 — 실제 게임플레이 `PlayerInput`(`4_GameScene`)도 같은 에셋을 사용하므로, 여기서 리바인딩한 키가 게임에도 그대로 반영됩니다.
- **매니저(저장/로드/중복검사):** [`KeyBindingMng.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/Mngs/KeyBindingMng.cs) — `KeyBindingMng.I`. 저장은 `HLocalDBMng`(`LocalDbCategory.Settings` / `LocalDbRowKey.KeyBindings`)를 통해 `info.db`에 저장
- **UI 컨트롤러:** [`KeyBindingPanel.cs`](Assets/0_Common/1_LocalBundles/Scripts/2_LoginScene/KeyBindingPanel.cs) — Player 액션맵의 액션을 런타임에 순회하며 액션별 헤더 + 리바인딩 행을 자동 생성합니다. **새 액션이나 키를 `.inputactions`에 추가해도 씬이나 코드를 다시 손댈 필요가 없습니다.**
- **행 / 헤더 프리팹:** `Assets/0_Common/1_LocalBundles/Prefabs/Keybinding/KeyBindingRow.prefab`, `KeyBindingHeader.prefab`
- **로컬라이제이션 키 규칙** (String Table에 아래 규칙으로 키만 등록하면 자동 반영):
  - 액션 헤더: `key_binding_header_<액션명 소문자>` (예: Move → `key_binding_header_move`)
  - 합성 바인딩의 방향 파트(Up/Down/Left/Right 등): `key_binding_<파트명 소문자>` (예: Up → `key_binding_up`)

## 디버그 출력

`Debug.Log` 대신 아래를 사용합니다. (`kgsh.debug.log.DebugMng`)

```csharp
using kgsh.debug.log;

DebugMng.I.D("에러 내용");
```

호출 위치(파일명/함수명/줄번호)는 `CallerMemberName`/`CallerFilePath`/`CallerLineNumber`로 자동 기록.

## 문자열 확장 메서드 (StringEx)

- **파일:** [`StringEx.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/2_Extensions/StringEx.cs) (`kgsh.extensions` 네임스페이스 — 사용하려면 `using kgsh.extensions;` 필요)

```csharp
using kgsh.extensions;

"Player(Clone)".RemoveClone();                // "Player"
"a1b2c3".GetDigitNumber();                    // [1, 2, 3]
"#ffffff".ToColor();                          // Color.white
```

## Color 확장 메서드 (ColorEx)

- **파일:** [`ColorEx.cs`](Assets/0_Common/1_LocalBundles/Scripts/0_Common/2_Extensions/ColorEx.cs) (`kgsh.extensions` 네임스페이스 — 사용하려면 `using kgsh.extensions;` 필요)

```csharp
using kgsh.extensions;

Color.white.ToHexString();                    // "#FFFFFF"
Color.red.Grayscale();                        // 밝기 기준 흑백 변환 (복구 불가 — 원본은 따로 저장해서 쓸 것)
```

## 빌드

1. **File → Build Settings**
2. 아래 4개 씬이 포함되어 있는지 확인
   - `1_LogoScene`
   - `2_LoginScene`
   - `3_LobbyScene`
   - `4_GameScene`
3. 플랫폼 선택 후 **Build**

## 배포 / Git 사용 시 주의

아래 폴더는 **공유·배포하지 마세요** (Unity가 자동 생성).

- `Library/` — 캐시 (용량 매우 큼)
- `Logs/`
- `UserSettings/`
- `obj/`

`.gitignore`가 포함되어 있으므로 Git 사용 시 위 폴더는 자동 제외됩니다.

## 커밋 메시지 접두사

커밋 메시지 맨 앞에 대괄호로 종류를 표시합니다. 예: `[ADD] HKeyBindingPanel 추가`

**주로 사용:**

| 접두사 | 의미 |
|--------|------|
| `[ADD]` | 새로운 파일, 기능, 컴포넌트를 처음으로 추가 |
| `[CHG]` 또는 `[MOD]` | 기존 코드의 기능이나 로직을 변경/수정 |
| `[FIX]` | 버그나 오류를 수정 |
| `[DEL]` | 쓸모없는 파일이나 코드를 삭제 |

**이런 것도 있다 정도만 알아두면 되는 것:**

| 접두사 | 의미 |
|--------|------|
| `[REFACTOR]` | 결과의 변경 없이 코드 구조만 개선(가독성, 성능 향상 등) |
| `[DOCS]` | README, 위키 등 문서 추가/수정 |
| `[TEST]` | 테스트 코드 추가/수정 |
| `[CHORE]` | 빌드 업무, 패키지 매니저 설정 등 소스 코드 외적인 자잘한 작업 |

### 한 커밋에 여러 종류가 섞일 때

원칙적으로는 **커밋을 쪼개는 게 맞습니다**(`git add -p`로 나눠서 각각 단일 접두사로 커밋). add/del/chg가 섞여 있다는 건 독립적인 작업 여러 개가 한 커밋에 묶여 있다는 신호이고, 나중에 `git log`/`git blame`으로 추적하기도 어려워집니다.

정말 분리할 수 없는 하나의 작업(예: 리팩터링하면서 옛날 코드를 지우고 새 코드를 추가하고 기존 코드도 같이 고친 경우)이라면, **가장 핵심 의도를 나타내는 접두사 하나만 summary에 쓰고**, 나머지는 본문(description)에 나열합니다.

```
[ADD] 키바인딩 프리팹 시스템 도입

- 코드로 UI 생성하던 방식 제거 (DEL)
- HKeyBindingPanel 리팩터링 (CHG)
```

기준은 "가장 줄 수 많이 바뀐 것"이 아니라 "이 커밋을 한 문장으로 설명하면 뭐가 목적인가"입니다.

## 기타 Plugins

| 파일 | 용도 |
|------|------|
| DOTween | UI/오브젝트 트위닝 |
| JsonFx.Json.dll | JSON 파싱 |
| BitmapFontImporter | 비트맵 폰트 |
