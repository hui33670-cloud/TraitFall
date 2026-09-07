# CircularScrollingList 사용 예제 (UIScroll)

`Assets/Plugins/CircularScrollingList` 에셋으로 스크롤 리스트를 구성하는 예제입니다.
아이템을 드래그/마우스휠로 스크롤하고, 버튼으로 스크립트에서 한 칸씩 이동시키고,
아이템을 클릭해서 선택하는 사용법과, `ListType`(Circular/Linear) 차이를 보여줍니다.

씬에는 리스트가 **2개** 나란히 있습니다.

| 리스트 | ListType | 동작 |
|---|---|---|
| **Circular (무한 순환)** — 왼쪽 | `Circular` | 끝까지 스크롤해도 처음/끝이 이어져서 무한히 순환합니다. 아이템 20개, 버튼/클릭 선택 데모 전용. |
| **Linear (끝에서 멈춤)** — 오른쪽 | `Linear` | 첫 아이템/마지막 아이템에서 더 이상 못 가고 튕겨서(bounce) 멈춥니다 — "끝이 있는" 스크롤뷰. 아이템 10개(끝을 금방 확인하도록 적게). |

- **씬:** `Assets/Scenes/Example/UIScroll.unity` — 이 씬만 단독으로 Play 합니다. 본편 빌드에는 포함하지 않습니다.
- **본편 매니저(HGameInstance, DebugMng, UIMng 등) 미사용** — 다른 Example 씬들과 마찬가지로
  `1_LogoScene`을 거치지 않고 이 씬 하나만 재생해도 동작하도록 순수 `Debug.Log`만 씁니다.
  CircularScrollingList 자체는 UIMng 레이어 시스템과 무관한 독립적인 UI 컴포넌트라 여기서는 엮지 않았습니다.
- **로컬라이제이션 미사용** — 문자열은 하드코딩했습니다.

## 파일 구성

| 파일 | 역할 |
|---|---|
| [`UIScrollItemBank.cs`](UIScrollItemBank.cs) | `BaseListBank` 구현체. "아이템 001"~"아이템 020" 데이터를 제공 |
| [`UIScrollListBox.cs`](UIScrollListBox.cs) | `ListBox` 구현체. 새로 만든 [`UIScrollListItem.prefab`](../../../../../1_LocalBundles/Prefabs/Example/UIScrollListItem.prefab)에 붙어서 TMP 라벨을 표시 |
| [`UIScrollExample.cs`](UIScrollExample.cs) | 씬의 메인 컨트롤러. 위/아래 버튼 → `CircularScrollingList.MoveOneUnitUp/Down()`, 아이템 클릭 → 상태 텍스트 갱신 |

## 씬 구성

`Canvas` 아래:

- **`ScrollListPanel`**(`RectMask2D`로 클리핑, 위에 "Circular (무한 순환)" 타이틀) → 자식 **`ScrollList`**에 `CircularScrollingList` 컴포넌트.
  - `_listBank`: `ItemBank`(`UIScrollItemBank`, 20개)
  - `_boxSetting`: `BoxPrefab` = `UIScrollListItem.prefab`, `NumOfBoxes` = 5, `BoxRootTransform` = 자기 자신
  - `_listSetting`: **Circular** / Vertical / Everything(포인터+휠) / Center 포커스, `AlignAtFocusingPosition` = true(스크롤 끝나면 중앙에 스냅), `FocusSelectedBox` = true(아이템 클릭 시 중앙으로 이동)
- **`ScrollListPanel_Linear`**(위와 동일 구조, 위에 "Linear (끝에서 멈춤)" 타이틀) → 자식 **`ScrollList_Linear`**.
  - `_listBank`: `ItemBank_Linear`(`UIScrollItemBank`, 10개)
  - `_listSetting.ListType` = **Linear** (나머지는 왼쪽과 동일한 프리팹/구성 재사용), `FocusSelectedBox` = true
- **`ItemBank`** / **`ItemBank_Linear`** — `UIScrollItemBank` 컴포넌트만 있는 비시각 오브젝트(데이터 제공자)
- **`Controls`** / **`Controls_Linear`** — 각 리스트 아래에 상태 텍스트 + `▲ 위로 이동` / `▼ 아래로 이동` 버튼(각자 자기 리스트만 제어)
- **`UIScrollExample`** / **`UIScrollExample_Linear`** — 같은 `UIScrollExample.cs`를 리스트마다 하나씩 붙여서 각각의 버튼/상태 텍스트/리스트를 따로 참조

박스(리스트 아이템)들은 에디터에서 `CircularScrollingList.GenerateBoxesAndArrange()`로 미리 생성/배치해뒀습니다
(에셋 커스텀 인스펙터의 "Generate Boxes And Arrange" 버튼과 동일한 동작) — Play 시 `Initialize()`가
이 기존 박스들을 그대로 재사용합니다.

## 사용법

1. `UIScroll.unity`를 열고 Play 합니다.
2. 리스트를 마우스 드래그(또는 휠)로 스크롤합니다. `ListType = Circular`라 끝에 도달해도 계속 순환합니다.
3. **▲ 위로 이동** / **▼ 아래로 이동** 버튼으로 스크립트에서 한 칸씩 이동시켜봅니다
   (`CircularScrollingList.MoveOneUnitUp()` / `MoveOneUnitDown()`).
4. 아이템을 클릭하면 그 아이템이 중앙으로 스냅되고, 하단 상태 텍스트에 선택된 `ContentID`가 표시됩니다
   (`ListSetting.AddOnBoxSelectedCallback`으로 구독).

## 새 아이템 뷰/데이터를 만들 때

- `BaseListBank`를 상속해서 `GetListContent(index)` / `GetContentCount()`를 구현하면 새 데이터 소스를 붙일 수 있습니다.
- `ListBox`를 상속해서 `UpdateDisplayContent(IListContent content)`를 오버라이드하면 새 아이템 프리팹을 만들 수 있습니다.
  프리팹 루트에 `Button`이 있으면 클릭 시 자동으로 `OnBoxSelected`가 호출됩니다.
- 박스 프리팹의 `RectTransform`은 `VerticalLayoutGroup` 같은 레이아웃 컴포넌트가 필요 없습니다 —
  `CircularScrollingList`가 `BoxDensity`/커브 설정에 따라 위치를 직접 계산해서 배치합니다.
