using UnityEngine;
using KGSHLib;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using System;
using Random = UnityEngine.Random;

public class GameScene : Singleton<GameScene>
{
    protected GameScene() { }

    [Header("[조이스틱]")]
    public HJoyStick leftJoystick;

    [Header("[인게임 카드 HUD]")]
    public UICardInventoryHUD cardInventoryHUD;

    [Header("[스테이지 상태 HUD (스테이지명·시간·데스 수)]")]
    public HStageStatusHUD stageStatusHUD;

    [Header("[플레이어]")]
    public HPlatformerPlayer playerController;

    [Header("[UI 폰트 설정 (TMP)]")]
    [Tooltip("인스펙터에서 사용할 TMP 폰트 에셋을 지정하세요.")]
    public TMP_FontAsset fontAsset;

    [Header("[카드 드래프트 팝업 문구 설정]")]
    public string draftTitle = "퍼즐 특성 카드 선택 (3장 선택)";
    public string draftGuideText = "아래 5장 중 퍼즐 블록에 부여할 특성 카드 3장을 고르세요.";
    public string draftConfirmLabel = "선택 완료";
    public int requiredPickCount = 3;

    [Header("[후보 카드 5종 (인스펙터에서 직접 편집 가능)]")]
    [Tooltip("비어있으면 기본 5종 카드로 자동 초기화됩니다.")]
    public List<CardData> cardPool = new List<CardData>();

    [Header("[스테이지 클리어 팝업 문구 설정]")]
    public string clearTitle = "점프맵 클리어!";
    public string clearSummary = "카드 능력을 활용하여 퍼즐 점프맵을 성공적으로 완주했습니다!";
    public string clearRetryLabel = "다시 도전";
    public string clearLobbyLabel = "로비로 이동";

    private void Awake()
    {
        GotoLogoScene();

        // 한글 SDF 폰트 기본 자동 로드
        if (fontAsset == null)
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        }

        // 최신 14종 퍼즐 특성 카드 풀로 초기화
        if (cardPool == null || cardPool.Count < 14 || cardPool[0].cardId == "DoubleJump")
        {
            cardPool = CardData.GetDefaultCardPool();
        }
    }

    private void Start()
    {
        AutoJoystickOnoff();

        if (playerController == null)
            playerController = FindObjectOfType<HPlatformerPlayer>();

        if (cardInventoryHUD == null)
            cardInventoryHUD = FindObjectOfType<UICardInventoryHUD>();

        if (cardInventoryHUD != null && fontAsset != null)
        {
            cardInventoryHUD.fontAsset = fontAsset;
        }

        // 스테이지 상태 HUD(스테이지명/시간/데스 수) 자동 확인 및 추가 — 카드 HUD와 같은 Canvas를 그대로 사용
        if (stageStatusHUD == null && cardInventoryHUD != null)
        {
            stageStatusHUD = cardInventoryHUD.GetComponent<HStageStatusHUD>();
            if (stageStatusHUD == null)
                stageStatusHUD = cardInventoryHUD.gameObject.AddComponent<HStageStatusHUD>();
        }

        if (stageStatusHUD != null && fontAsset != null)
        {
            stageStatusHUD.fontAsset = fontAsset;
        }

        // 퍼즐 코스 관리자 자동 확인 및 추가
        if (FindObjectOfType<PuzzleCourseSetup>() == null)
        {
            gameObject.AddComponent<PuzzleCourseSetup>();
        }

        // 시작 시 카드 패 선택 팝업 표시
        StartCardDraft();
    }

    void Update()
    {

    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }

    void OnApplicationPause(bool flag)
    {
        if (Application.platform == RuntimePlatform.Android ||
            Application.platform == RuntimePlatform.IPhonePlayer ||
            Application.platform == RuntimePlatform.WebGLPlayer)
        {
            // GotoLobbySceneBtn();
        }
    }

    //[사용자 정의 함수]=====================================================================

    /// <summary>
    /// 로고씬으로 이동합니다 (빌드 환경에서 인스턴스 미존재 시).
    /// </summary>
    private void GotoLogoScene()
    {
#if !UNITY_EDITOR
        if (GameObject.Find("HGameInstance") == null)
            SceneManager.LoadScene("1_LogoScene");
#else
        if (HGameInstance.I != null)
        {
            HGameInstance.I.isGameStarted = false; // 카드 선택 전 일시정지
        }
#endif
    }

    /// <summary>
    /// 조이스틱 OnOff
    /// </summary>
    private void AutoJoystickOnoff()
    {
        if (leftJoystick == null || leftJoystick.transform.parent == null) return;
        if (HGameInstance.I == null) return;

        switch (HGameInstance.I.controlType)
        {
            case E_CONTROL.JOYSTICK:
                leftJoystick.transform.parent.gameObject.SetActive(true);
                break;
            case E_CONTROL.KEYBOARD:
                leftJoystick.transform.parent.gameObject.SetActive(false);
                break;
        }
    }

    /// <summary>
    /// 게임 시작 시 5장 중 3장을 고르는 카드 패 드래프트 팝업을 엽니다.
    /// 후보 카드는 무조건 정확히 5장을 추출하여 제시합니다.
    /// </summary>
    public void StartCardDraft()
    {
        if (HGameInstance.I != null)
            HGameInstance.I.isGameStarted = false;

        // 전체 카드 풀에서 무조건 정확히 5장만 추출 (5개 중 3개 선택 규칙 엄수)
        List<CardData> fullPool = (cardPool != null && cardPool.Count >= 5) ? cardPool : CardData.GetDefaultCardPool();
        List<CardData> draft5Cards = GetExactly5DraftCards(fullPool);
        foreach (var c in draft5Cards)
        {
            if (c != null) c.maxUses = 1;
        }

        var draftRequest = new PopupCardDraftRequest
        {
            title = !string.IsNullOrEmpty(draftTitle) ? draftTitle : "퍼즐 특성 카드 선택 (3장 선택)",
            guideText = !string.IsNullOrEmpty(draftGuideText) ? draftGuideText : "아래 5장 중 퍼즐 블록에 부여할 특성 카드 3장을 고르세요.",
            confirmLabel = !string.IsNullOrEmpty(draftConfirmLabel) ? draftConfirmLabel : "선택 완료",
            requiredPickCount = 3, // 무조건 3장 선택
            candidateCards = draft5Cards,
            fontAsset = fontAsset,
            cancelable = false,
            onDraftComplete = OnDraftFinished
        };

        UIMng.ShowPopup(draftRequest);
    }

    private List<CardData> GetExactly5DraftCards(List<CardData> pool)
    {
        if (pool == null || pool.Count == 0)
            return CardData.GetDefaultCardPool().GetRange(0, 5);

        // 셔플하여 무조건 5장 비복원 추출
        var shuffled = new List<CardData>(pool);
        for (int i = 0; i < shuffled.Count; i++)
        {
            int rnd = Random.Range(i, shuffled.Count);
            var temp = shuffled[i];
            shuffled[i] = shuffled[rnd];
            shuffled[rnd] = temp;
        }

        int count = Mathf.Min(5, shuffled.Count);
        return shuffled.GetRange(0, count);
    }

    /// <summary>
    /// 3장 선택 완료 시 호출: 인게임 HUD에 3장을 등록하고 플레이를 시작합니다.
    /// </summary>
    private void OnDraftFinished(List<CardData> selectedCards)
    {
        if (cardInventoryHUD != null)
        {
            if (fontAsset != null)
                cardInventoryHUD.fontAsset = fontAsset;

            cardInventoryHUD.SetupCards(selectedCards, OnCardUsed);
        }

        if (HGameInstance.I != null)
        {
            HGameInstance.I.isGameStarted = true;
            HGameInstance.I.isPaused = false;
        }
    }

    /// <summary>
    /// 인게임 카드 슬롯(1, 2, 3) 사용 시 플레이어에게 스킬 전달
    /// </summary>
    private void OnCardUsed(int slotIndex, CardData card)
    {
        if (playerController != null && card != null)
        {
            playerController.UseCardSkill(card);
        }
    }

    /// <summary>
    /// 점프맵 골 도달 시 호출되는 클리어 처리
    /// </summary>
    public void OnStageClear()
    {
        if (HGameInstance.I != null)
            HGameInstance.I.isGameStarted = false;

        var result = new PopupResultRequest
        {
            title = !string.IsNullOrEmpty(clearTitle) ? clearTitle : "점프맵 클리어!",
            summary = !string.IsNullOrEmpty(clearSummary) ? clearSummary : "카드 능력을 활용하여 점프맵을 성공적으로 완주했습니다!",
            cancelable = false
        };

        result.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearRetryLabel) ? clearRetryLabel : "다시 도전", () =>
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }));

        result.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearLobbyLabel) ? clearLobbyLabel : "로비로 이동", () =>
        {
            GotoLobbySceneBtn();
        }));

        UIMng.ShowPopup(result);
    }

    /// <summary>
    /// 스테이지를 처음부터 즉시 다시 시작합니다.
    /// 플레이어를 시작 스폰 위치로 리셋하고, 씬 내 모든 발판의 특성을 완전히 제거하며,
    /// 카드 5장 중 3장을 고르는 카드 패 드래프트 팝업을 다시 엽니다.
    /// </summary>
    public void RestartStage(bool keepCards = false)
    {
        // 1. 플레이어 위치 및 물리 상태 초기화
        if (playerController != null)
        {
            playerController.ResetToInitialSpawn();
        }

        // 2. 씬 내 모든 발판 특성 제거 및 원위치 복구 (비활성 오브젝트 포함 전수 탐색)
        var platforms = FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var platform in platforms)
        {
            if (platform != null)
                platform.RemoveTrait();
        }

        // 3. 소환된 구름 발판 등 임시 오브젝트 정리
        var tempPlatforms = FindObjectsByType<HTempPlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var temp in tempPlatforms)
        {
            if (temp != null)
                Destroy(temp.gameObject);
        }

        // 4. 골 지점 상태 리셋
        var goal = FindObjectOfType<HJumpMapGoal>();
        if (goal != null)
        {
            goal.ResetGoal();
        }

        // 5. 인게임 카드 슬롯 정리 및 카드 드래프트 팝업 재오픈
        if (cardInventoryHUD != null)
        {
            cardInventoryHUD.ClearAndHideSlots();
        }

        // 6. 스테이지 상태 HUD(시간/데스 수) 초기화
        if (stageStatusHUD != null)
        {
            stageStatusHUD.ResetStats();
        }

        Debug.Log("<color=yellow>[스테이지 재시작]</color> 스테이지를 초기화하고 카드 패 선택 팝업을 다시 엽니다.");
        StartCardDraft();
    }

    //[버튼 정의 함수]====================================================================
    public void GotoLobbySceneBtn()
    {
        if (HSoundMng.I != null)
            HSoundMng.I.Play("3 EatBullet");

        SceneManager.LoadScene("3_LobbyScene");
    }
}

