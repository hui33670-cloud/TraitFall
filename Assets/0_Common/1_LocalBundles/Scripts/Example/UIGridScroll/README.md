# GridScrollView 사용 예제 (UIGridScroll)

`CircularScrollingList`(Plugins) 에셋의 구조 — "화면에 보이는 만큼만 셀을 풀링해서 재사용" — 를
격자(그리드)에 맞게 새로 구현한 `GridScrollView`(`0_Common` 재사용 컴포넌트)로 인벤토리 그리드를
만드는 예제입니다.

- **씬:** `Assets/Scenes/Example/UIGridScroll.unity` — 이 씬만 단독으로 Play 합니다. 본편 빌드에는 포함하지 않습니다.
- **본편 매니저(HGameInstance, DebugMng 등) 미사용, 로컬라이제이션 미사용** — 다른 Example 씬들과 동일한 컨벤션.

## `GridScrollView`는 왜 새로 만들었나

- `CircularScrollingList`는 세로/가로 **한 축**(1D)짜리 리스트라 그리드(N열) 개념이 없습니다.
- Unity 기본 `ScrollRect` + `GridLayoutGroup` 조합은 콘텐츠가 몇 개든 전부 Instantiate합니다 —
  화면 밖으로 넘어간 것도 계속 쌓입니다.
- `GridScrollView`는 CircularScrollingList처럼 **"보이는 행 수 × 열 수" 만큼만 셀을 풀링**해서
  재사용합니다(스크롤해도 Instantiate 횟수가 늘지 않음). 다만 커브 기반 등장 애니메이션/순환(무한 반복)은
  없고, 단순 드래그 + 상수 감쇠(관성) + 양 끝에서 멈추는 동작만 지원합니다 — 인벤토리처럼
  "끝이 있는" 콘텐츠에 맞춘 단순화입니다.

## 파일 구성

| 파일 | 위치 | 역할 |
|---|---|---|
| [`GridScrollView.cs`](../../../0_Common/1_Components/GridScroll/GridScrollView.cs) | `Scripts/0_Common/1_Components/GridScroll/` | 재사용 가능한 그리드 스크롤뷰 본체(풀링/드래그/휠/클릭 이벤트) |
| [`GridScrollCell.cs`](../../../0_Common/1_Components/GridScroll/GridScrollCell.cs) | 〃 | 셀(칸) 뷰 기반 클래스 — 상속해서 커스텀 셀을 만든다 |
| [`GridScrollBank.cs`](../../../0_Common/1_Components/GridScroll/GridScrollBank.cs) | 〃 | 데이터 제공자 추상 클래스 + `IGridScrollContent` 마커 인터페이스 |
| [`Editor/GridScrollViewEditor.cs`](../../../0_Common/1_Components/GridScroll/Editor/GridScrollViewEditor.cs) | `Scripts/0_Common/1_Components/GridScroll/Editor/` | 커스텀 인스펙터 — CircularScrollingList처럼 **"Generate Cells and Arrange"**(Play 없이 에디터에서 풀 배치 미리보기) / **"Show/Hide the Cells"** 버튼 제공 |
| [`InventoryGridBank.cs`](InventoryGridBank.cs) | `Scripts/Example/UIGridScroll/` | 예제용 인벤토리 아이템 47개(이름/개수/색상) 제공 |
| [`InventoryGridCell.cs`](InventoryGridCell.cs) | 〃 | 새로 만든 [`InventoryGridCell.prefab`](../../../../Prefabs/Example/InventoryGridCell.prefab)에 붙는 뷰 |
| [`UIGridScrollExample.cs`](UIGridScrollExample.cs) | 〃 | 씬 컨트롤러 — 셀 클릭 시 선택된 아이템 정보를 상태 텍스트에 표시 |

## 씬 구성

`Canvas` 아래:

- **`GridContent`** — 배경 `Image` + `RectMask2D`(클리핑) + `GridScrollView`가 전부 **한 오브젝트**에 있습니다.
  별도 "뷰포트" 오브젝트를 두지 않고 이 오브젝트 자신의 RectTransform 크기를 그대로 뷰포트로 씁니다
  (CircularScrollingList가 별도 뷰포트 필드 없이 자기 자신의 크기를 쓰는 것과 동일한 방식) —
  뷰포트 역할 오브젝트와 콘텐츠 오브젝트가 따로 있으면 크기/여백이 어긋나기 쉬워서 아예 하나로 합쳤습니다.
  - `Bank` = `ItemBank`(`InventoryGridBank`, 47개), `CellPrefab` = `InventoryGridCell.prefab`
  - `Direction` = Vertical, `CrossAxisCount`(=열 개수) = 10, `CellSize` = (140,140), `Spacing` = (10,10), `BufferCount` = 1
  - → 화면엔 보이는 만큼만 나오지만 실제 풀링된 셀 개수는 `CrossAxisCount × (visibleMainCount + bufferCount*2)`로
    고정. 47개 아이템을 전부 스크롤해봐도 새로 Instantiate되지 않습니다.
  - 교차축(스크롤과 수직인 축)에 남는 공간이 있으면 양쪽에 균등하게 배분해서 가운데 정렬됩니다
    (Vertical이면 좌우, Horizontal이면 상하) — `GridContent` 자신의 pivot/anchor가 뭐든 상관없이
    정확히 대칭으로 배치됩니다.
  - 읽는 순서는 방향과 무관하게 항상 **왼쪽→오른쪽, 위→아래**입니다. Horizontal에서는 한 행의 폭을
    `Ceil(콘텐츠 개수 / CrossAxisCount)`로 미리 계산해서(전체 개수를 알아야 하므로 Play 중에만 유효)
    그 폭만큼 왼쪽부터 채운 뒤 다음 행으로 넘어갑니다 — 연속 스크롤은 그대로 유지됩니다.
- **`ItemBank`** — `InventoryGridBank` 컴포넌트만 있는 비시각 오브젝트
- **`StatusText`** — 선택된 아이템 정보 표시
- **`UIGridScrollExample`** — 위 오브젝트들의 참조를 들고 있는 컨트롤러

## 사용법

1. `UIGridScroll.unity`를 열고 Play 합니다.
2. 그리드를 마우스 드래그(또는 휠)로 스크롤합니다. 47개 아이템 끝(045~047, 마지막 줄은 3개만 참)에서
   더 못 가고 멈춥니다 — 무한 순환 아님.
3. 아이템을 클릭하면 하단 상태 텍스트에 `"선택된 아이템: 아이템 XXX (x개수)"`가 표시됩니다
   (`GridScrollView.ItemSelected` 이벤트 구독).

## 새 그리드에 재사용하려면

1. `GridScrollBank`를 상속해서 `GetContent(index)` / `GetContentCount()`를 구현 — 아이템 데이터 소스.
2. `GridScrollCell`을 상속해서 `UpdateDisplayContent(IGridScrollContent content)`를 오버라이드 — 셀 프리팹 뷰.
   프리팹 루트의 `RectTransform`은 **anchorMin=anchorMax=(0,1)(좌상단), pivot=(0.5,0.5)** 이어야 합니다
   (GridScrollView가 이 기준으로 위치를 계산합니다). 루트에 `Button`이 있으면 클릭 이벤트가 자동 연결됩니다.
3. `GridScrollView`가 붙은 오브젝트 자체에 `RectMask2D`(+원하면 배경 `Image`)를 붙이고,
   `Bank`/`CellPrefab`/`Direction`/`CrossAxisCount`(Vertical=열, Horizontal=행)/`CellSize`/`Spacing`을
   지정합니다. 이 오브젝트의 RectTransform 크기가 곧 보이는 영역(뷰포트) 크기입니다 —
   별도 부모 패널을 만들 필요 없습니다.
4. 아이템이 추가/삭제되는 등 뱅크 내용이 바뀌면 `GridScrollView.Refresh()`를 호출해서 다시 표시합니다.
5. 인스펙터의 **"Generate Cells and Arrange"** 버튼으로 Play 하지 않고도 셀 풀 배치(개수/위치)를 바로
   확인할 수 있습니다 — `Bank`의 실제 콘텐츠는 보통 `Awake()`에서 채워지므로(Play 중에만 실행) 이 버튼은
   배치만 미리 보여주고 활성 상태/내용은 건드리지 않습니다(프리팹에 미리 넣어둔 기본 표시가 그대로
   보임 — CircularScrollingList의 "Generate Boxes and Arrange"와 동일한 동작). **"Show/Hide the Cells"**로
   풀링된 셀 목록(`_cells`)을 펼쳐볼 수 있습니다.
