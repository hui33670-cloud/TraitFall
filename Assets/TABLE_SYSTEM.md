# 테이블 데이터 (TableMng)

아이템/상점 같은 기획 데이터를 JSON으로 관리하고, 에디터에서는 JSON을 그대로, 빌드에서는 암호화된 바이너리를 Addressable로 로드하는 시스템입니다.

- **스크립트 위치:** `Assets/0_Common/1_LocalBundles/Scripts/0_Common/0_DataTableManager/`
- **원본 JSON:** `Assets/0_Common/1_LocalBundles/TableDataJ/*.json` (에디터 전용, 빌드에 포함 안 됨)
- **암호화된 바이너리(빌드용):** `Assets/0_Common/1_LocalBundles/TableData/bin_*.bytes` (Addressable `TableData` 그룹)

## 사용법

[`LogoScene.cs`](0_Common/1_LocalBundles/Scripts/1_LogoScene/LogoScene.cs)의 `Start()`가 앱 시작 시 `TableMng.LoadAllAsync()`를 `await`해서 전체 테이블을 로드한 뒤 로그인씬으로 이동합니다. 로드가 끝난 뒤에는 아무 데서나 조회하면 됩니다 — 조회는 두 가지 방식이 있습니다.

**테이블 전체 조회** (카테고리별 리스트를 직접 순회):

```csharp
var item = TableMng.Get<ItemData>();
foreach (var row in item.KG_ITEM_CONSUMABLE)
    Debug.Log($"{row.iID} {row.name} {row.explain}");
```

**행 하나만 iID로 조회** (어느 테이블/카테고리에 있는지 몰라도 됨 — 로드된 모든 테이블을 뒤져서 찾음):

```csharp
var row = TableMng.Get<ItemConsumableRow>(10000);
if (row != null)
    Debug.Log(row.name);
```

`TableMng`는 다른 `*Mng`들과 달리 `Singleton<T>`(MonoBehaviour)이 아니라 **순수 `static class`**입니다. 씬 배치나 GameObject 라이프사이클과 무관한 전역 데이터 캐시라 이 형태가 더 단순하다고 판단해서 의도적으로 프로젝트 컨벤션에서 예외를 뒀습니다.

## 구조

| 파일 | 역할 |
|------|------|
| `TableMng.cs` | 진입점. `LoadAllAsync(onProgress)`로 전체 로드, `Get<T>()`로 테이블 조회, `Get<TRow>(iID)`로 행 조회 |
| `TableManifest.cs` | 로드할 테이블 목록(파일명, 별칭, 데이터 타입). **새 테이블 추가 시 여기 등록** |
| `TableEntry.cs` | 목록 항목 하나(파일명/별칭/타입) |
| `TableLoadProgress.cs` | 진행률(`currentIndex`/`totalCount`/`alias`/`Percent`) |
| `TableLoader.cs` | 원본 텍스트 로드. `#if UNITY_EDITOR`로 에디터(TableDataJ 직접 읽기)/빌드(Addressable+복호화) 분기 |
| `TableParser.cs` | `JsonUtility.FromJson` 파싱 + 행 후처리(`OnParsed()` 호출 + `iID` 필터링, 아래 참고) |
| `TableRowBase.cs` | 모든 row 클래스의 공통 베이스(`iID` 필드 + `OnParsed()` 훅, 아래 참고) |
| `TableCrypto.cs` | AES 암호화/복호화 (bin 생성·로드 양쪽에서 공용) |
| `Table/ItemData.cs`, `Table/ShopData.cs` | JSON 파일 하나당 대응하는 데이터 클래스 + row 클래스들 |
| `Editor/TableBinGenerator.cs` | JSON → 암호화된 bin 생성 에디터 도구 |

## 새 테이블 추가하기

1. `TableDataJ/`에 JSON 파일 추가 (예: `Skill.json`)
2. JSON 구조에 맞는 데이터 클래스 작성 (`[Serializable]`, `ITableData` 구현, row는 `TableRowBase` 상속) — 아래 "JSON 구조" 참고
3. `TableManifest.cs`에 등록:
   ```csharp
   new TableEntry("Skill", "스킬 데이터", typeof(SkillData)),
   ```
4. 로컬라이제이션 키 추가(선택) — 로딩 화면에서 `{별칭}` 대신 다국어 텍스트를 쓰고 싶다면 [README의 로컬라이제이션 섹션](../README.md) 참고
5. Play 하면 자동으로 로드됩니다. 빌드 전에는 **bin 생성**을 잊지 마세요(아래).

`TableLoader`/`TableParser`/`TableMng`는 코드 수정 없이 새 테이블을 그대로 처리합니다.

## JSON 구조 / row 클래스

JSON은 카테고리 키마다 배열을 갖는 구조입니다(`JsonUtility`는 최상위가 배열/딕셔너리인 걸 지원하지 않아서 이런 형태를 씁니다).

```json
{
  "KG_ITEM_CONSUMABLE": [
    { "iID": 10000, "name": "나무 몽둥이", "explain": "초반에 사용하기 적합하다." }
  ]
}
```

row 클래스는 `TableRowBase`를 상속해서 `iID`를 자동으로 갖고, 카테고리 키와 **정확히 같은 이름**의 `public List<T>` 필드를 데이터 클래스에 둡니다.

```csharp
[Serializable]
public class ItemConsumableRow : TableRowBase   // iID는 TableRowBase가 이미 갖고 있음
{
    public string name;
    public string explain;
}

[Serializable]
public class ItemData : ITableData
{
    public List<ItemConsumableRow> KG_ITEM_CONSUMABLE;
    // 카테고리가 늘어나면 여기에 필드만 추가 (예: KG_ITEM_GEAR, KG_ITEM_WEAPON)
}
```

**`iID`가 0 이하인 행은 파싱 후 자동으로 제거됩니다**(`TableParser`가 `List<T>` 필드 중 `T : TableRowBase`인 것들을 리플렉션으로 순회 — row 클래스마다 별도 코드 불필요). 기획 데이터에서 특정 행을 비활성화하고 싶으면 `iID`를 0 이하로 두면 됩니다.

## 파생/계산 필드 — `OnParsed()`

JSON에는 없지만 다른(파싱된) 필드로 계산해서 채우고 싶은 필드가 있다면 `TableRowBase.OnParsed()`를 오버라이드하세요. JsonUtility는 JSON에 없는 필드를 그냥 기본값으로 두고 건드리지 않으므로, row 클래스에 그런 필드를 추가로 둬도 안전합니다.

```csharp
[Serializable]
public class ItemConsumableRow : TableRowBase
{
    public string name;
    public string explain;
    public int basePrice;
    public float discountRate;

    public int finalPrice;   // JSON에 없음 — 파싱 후 계산

    public override void OnParsed()
    {
        finalPrice = Mathf.RoundToInt(basePrice * (1f - discountRate));
    }
}
```

`OnParsed()`는 **`iID <= 0`으로 제거되는 행에는 호출되지 않습니다** — 어차피 버려질 행에 계산 비용을 들이지 않기 위함입니다(`TableParser`에서 iID 체크 → 제거 → `continue` 순서, 유효한 행만 `OnParsed()` 호출).

## bin 생성 (빌드 전 필수)

**Tools → Table → Bin Generator** 메뉴로 엽니다.

- 체크박스로 특정 JSON만 선택 가능, **아무것도 선택 안 하면 전체 진행**
- `TableDataJ/{name}.json` → 암호화 → `TableData/bin_{name}.bytes` 생성
- 생성된 파일은 Addressable `TableData` 그룹에 **자동 등록**됩니다(주소: `bin_{name}`, 압축: Uncompressed — 이미 암호화된 바이트라 압축 효율이 없음). 수동으로 Addressable 설정할 필요 없음.
- **JSON을 수정했으면 반드시 다시 생성해야** 빌드에 반영됩니다. 에디터에서는 `TableDataJ`를 직접 읽기 때문에 bin을 안 만들어도 잘 되는 것처럼 보이니 주의하세요.

## 암호화

`TableCrypto.cs`가 `System.Security.Cryptography.Aes`(AES-256, CBC)를 사용합니다. 키는 **원본 파일명**(`"{fileName}.json"`)을 SHA256으로 해싱해서 파생합니다 — 파일마다 키가 다릅니다.

`info.db`([README의 "로컬 DB" 섹션 참고](../README.md))와 마찬가지로 **리버스 엔지니어링 방지 목적이 아니라**, bin 파일을 텍스트 에디터로 열어 값을 바로 읽지 못하게 하는 수준입니다.

## 스레딩 / 프로그레스

파일이 많아지거나 데이터가 커져도 로딩 화면이 끊기지 않도록:

- `TableLoader`의 파일 읽기(에디터: `File.ReadAllText`, 빌드: `TableCrypto.Decrypt`)와 `TableParser.Parse`(JsonUtility + iID 필터링)는 전부 `Task.Run(...)`으로 백그라운드 스레드에서 처리합니다.
- 매 파일 처리 후 `await Task.Yield();`로 최소 한 프레임을 양보합니다.
- `Addressables.LoadAssetAsync`(빌드 경로)는 Unity 엔진 레벨에서 이미 비동기라 별도로 스레드를 넘길 필요가 없습니다 — 오히려 메인 스레드에서 호출해야 합니다.
- 진행률(`onProgress` 콜백)은 Unity의 SynchronizationContext 덕분에 항상 메인 스레드에서 호출되므로, UI(`loadingBar.value = progress.Percent` 등)를 콜백 안에서 바로 갱신해도 안전합니다.
