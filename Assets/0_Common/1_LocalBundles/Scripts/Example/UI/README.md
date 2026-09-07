# UIRoot / UIMng 사용 예제 (UI)

`UIRoot` + `UIMng`(정적 UI 레이어 매니저)를 어떻게 쓰는지 보여주는 예제입니다. 버튼들로
NormalField, MsgBox(2버튼/3버튼), Popup(메시지/선택/결과/결과+보상)을 각각 띄워봅니다.

- **씬:** `Assets/Scenes/Example/UI.unity` — 이 씬만 단독으로 Play 합니다. 본편 빌드에는 포함하지 않습니다.
- **본편 매니저(HGameInstance, DebugMng 등) 미사용** — 다른 Example 씬들과 마찬가지로 `1_LogoScene`을
  거치지 않고 이 씬 하나만 재생해도 동작하도록 순수 `Debug.Log`만 씁니다.
- **로컬라이제이션 미사용** — 문자열은 하드코딩했습니다. 실제 게임 코드에서는
  `MsgBoxRequest.messageKey` / `PopupButton.labelKey` / `PopupMessageRequest.confirmLabelKey` 등으로
  `"Localize"` 문자열 테이블을 사용합니다(로컬라이제이션 시스템 자체 예제는 별도).

## 파일 구성

| 파일 | 역할 |
|---|---|
| [`UIExample.cs`](UIExample.cs) | 씬의 메인 컨트롤러. 버튼들에 연결되어 각 UIMng API를 호출 |
| [`InventoryExamplePanel.cs`](InventoryExamplePanel.cs) | NormalField 0에 뜨는 인벤토리 데모 프리팹(빈 패널)에 붙는 뷰 — 닫기 버튼으로 자신을 닫음 |

UIRoot/UIMng 본체는 `Assets/0_Common/1_LocalBundles/Scripts/0_Common/UIManager/`에 있는 공용
컴포넌트입니다. 이 예제는 그걸 가져다 쓰는 쪽입니다.

- `UIMng.cs`, `UIRoot.cs` — 레이어 매니저 / 씬 바인더
- `Popup/UIPopupBase.cs` — 팝업 공통 셸(CanvasGroup·등장/소멸 애니메이션·닫기 라우팅)
- `Popup/UIPopupMessage.cs` `Popup/UIPopupChoice.cs` `Popup/UIPopupResult.cs` `Popup/UIPopupReward.cs` — 팝업 변형
- `Popup/UIChoiceCard.cs` `Popup/UIRewardItem.cs` `Popup/UIPopupButtonBar.cs` `Popup/UIPopupButton.cs` — 팝업 하위 요소
- `Popup/UIPopupRequest.cs` — 요청 타입(`PopupMessageRequest` / `PopupChoiceRequest` / `PopupResultRequest` / `PopupRewardRequest`)
  + `ChoiceOption` / `ChoiceRarity` / `PopupButton` / `RewardItem`

## 씬 구성

`Canvas` 아래에:

- **`UIRoot`** — `UIRoot` 컴포넌트가 붙은 오브젝트. FixedField/NormalField 0~2(FrontField)/MsgBoxField와
  MsgBox 프리팹, 팝업 변형 프리팹 4종(`messagePopupPrefab` / `choicePopupPrefab` / `resultPopupPrefab` /
  `rewardPopupPrefab`), InputActionAsset(ESC/뒤로가기용)을 들고 있습니다.
- **`ExampleButtons`** — 데모용 버튼(인벤토리 / 메시지박스 2·3버튼 / 메시지출력 / 선택창 / 결과창 / 결과+보상창).
- **`UIExample`** — 위 버튼들의 `Button` 참조와 인벤토리 데모 프리팹·보상 더미 스프라이트 참조를 든 컨트롤러.

## 팝업 사용법 (`UIMng.ShowPopup`)

팝업은 FrontField(NormalField 2, SafeArea 안쪽) 자리에 1개씩 뜹니다. 큐로 순차 표시되고,
MsgBox가 떠 있으면 대기합니다. MsgBox와 달리 **풀링하지 않고 타입당 1개 인스턴스를 씬 로드 시
워밍업해 캐시**합니다(첫 표시 히칭 방지).

```csharp
// 메시지출력 — 확인 버튼 1개
UIMng.ShowPopup(new PopupMessageRequest {
    message = "저장되었습니다.", confirmLabel = "확인",
    onConfirm = () => { /* ... */ },
});

// 선택창 — 로그라이크식 카드/특성 선택. 카드를 고르고 하단 확인 버튼으로 확정.
var choice = new PopupChoiceRequest { title = "특성을 선택하세요" };
choice.options.Add(new ChoiceOption("공격력 +15%", "기본 공격 피해 증가", atkSprite, ChoiceRarity.Common));
choice.options.Add(new ChoiceOption("이동속도 +20%", "더 빠르게 이동", spdSprite, ChoiceRarity.Rare));
choice.onSelect = opt => { /* opt.title / opt.payload 로 적용 */ };
choice.onSkip   = () => { /* null 아니면 '건너뛰기' 버튼 노출 */ };
choice.onReroll = () => { /* null 아니면 '다시뽑기' — 보통 새 요청을 다시 ShowPopup */ };
UIMng.ShowPopup(choice);

// 결과창 — 타이틀 + 요약 + 버튼들
var result = new PopupResultRequest { title = "스테이지 클리어", summary = "점수 4,500" };
result.buttons.Add(new PopupButton("다시하기", () => { /* ... */ }));
result.buttons.Add(new PopupButton("다음", () => { /* ... */ }));
UIMng.ShowPopup(result);

// 결과+보상창 — 결과창 + 보상 아이템 목록. 수령은 명시적으로(cancelable=false)
var reward = new PopupRewardRequest { title = "클리어", summary = "보상 수령", cancelable = false };
reward.rewards.Add(new RewardItem { icon = goldSprite, name = "골드", count = 500 });
reward.buttons.Add(new PopupButton("수령", () => { /* 지급 처리 */ }));
UIMng.ShowPopup(reward);
```

- 버튼(`PopupButton.onClick`)이나 확인 버튼을 누르면 콜백 실행 후 팝업이 닫힙니다.
- `cancelable`(기본 true)이 true면 ESC/뒤로가기로도 닫힙니다. 보상 수령처럼 명시적 확인이 필요하면 false.
- `onClosed`는 어떤 경로로든 닫힐 때 1회 호출됩니다.
- 보상 아이콘은 호출부가 `Sprite`를 직접 넘깁니다. 예제는 `Assets/0_Common/1_LocalBundles/Sprites/DummyReward/`의
  더미 스프라이트를 씁니다 — 아이템 테이블에 아이콘 필드가 생기면 그때 테이블에서 채우면 됩니다.

**새 팝업 변형을 추가하려면** `UIPopupRequest` 서브클래스 + `UIPopupBase` 서브클래스(+ `RequestType` 오버라이드) +
프리팹 + `UIRoot` 필드 1개 + `Awake`의 `Bind` 배열에 추가.

## 새 NormalField 콘텐츠를 만들 때

- 프리팹 루트에 `UIMng.CloseField(fieldIndex)`를 호출하는 닫기 버튼(또는 로직)을 넣어야
  ESC/뒤로가기 없이도 스스로 닫을 수 있습니다(`InventoryExamplePanel.cs` 참고).
- `UIMng.ShowField(index, prefab)`은 같은 인덱스에 이미 떠 있는 콘텐츠를 먼저
  `CloseField`로 정리한 뒤 새로 Instantiate합니다 — 직접 Destroy를 신경 쓸 필요 없습니다.

## 등장·소멸 애니메이션 구조

MsgBox(`UIMsgBox`)와 팝업(`UIPopupBase`)은 루트에 `CanvasGroup`을 두고, 표시 시점에 스케일
0.85→1 + 알파 0→1(`Ease.OutBack`)로 등장합니다. 팝업은 내용을 채운 뒤
`Canvas.ForceUpdateCanvases()` → **1프레임 대기** → 등장 애니메이션 순서로 재생해서, 레이아웃/TMP
리빌드 비용을 화면이 안 바뀌는 프레임에 소진합니다.

닫기는 `UIMng.CloseActiveMsgBox()` / `CloseActivePopup()`가 곧바로 뷰를 비활성화하지 않고,
`PlayExitAnimation(onComplete)`(스케일 1→0.85 + 알파 1→0, `Ease.InBack`)를 먼저 재생한 뒤
그 콜백에서 정리합니다. MsgBox는 풀에 반환(`Pooling.Release()`), 팝업은 캐시 인스턴스를
`SetActive(false)`로 되돌립니다.
