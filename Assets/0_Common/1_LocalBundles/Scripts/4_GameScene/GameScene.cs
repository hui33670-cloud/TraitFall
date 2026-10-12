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

    [Header("[스테이지 데이터베이스 & 현재 스테이지]")]
    public JumpMapStageDatabase stageDatabase;
    public int currentStageNumber = 1;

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

        // 스테이지 데이터베이스 자동 로드
        if (stageDatabase == null)
        {
            stageDatabase = JumpMapStageDatabase.LoadOrCreateDatabase();
        }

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

        // 스테이지 데이터베이스 기반으로 스테이지 1 로드 & 패시브 3종 자동 지급 & 화면 배너 알림 표시
        LoadStage(currentStageNumber);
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
    /// 지정된 스테이지를 로드합니다.
    /// 해당 스테이지의 3개 패시브 카드를 드래프트 팝업 없이 즉시 지급하고,
    /// 플레이어를 스테이지 스폰 위치로 이동시키며, 화면 중앙에 "몇 스테이지"인지 알림 배너를 띄웁니다.
    /// </summary>
    public void LoadStage(int stageNumber)
    {
        if (stageDatabase == null)
        {
            stageDatabase = JumpMapStageDatabase.LoadOrCreateDatabase();
        }

        JumpMapStageData stageData = stageDatabase.GetStageByNumber(stageNumber);
        if (stageData == null)
        {
            if (stageDatabase.stages != null && stageDatabase.stages.Count > 0)
                stageData = stageDatabase.stages[0];
            else
            {
                stageDatabase.PopulateDefaultStages();
                stageData = stageDatabase.stages[0];
            }
        }

        currentStageNumber = stageData.stageNumber;
        stageDatabase.activeStageIndex = stageDatabase.stages.IndexOf(stageData);

        // 1. 임시 생성 오브젝트(소환된 구름 발판 등) 정리
        var tempPlatforms = FindObjectsByType<HTempPlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var temp in tempPlatforms)
        {
            if (temp != null)
                Destroy(temp.gameObject);
        }

        // 2. 씬 내 모든 발판 특성 초기화
        var platforms = FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var platform in platforms)
        {
            if (platform != null)
                platform.RemoveTrait();
        }

        // 3. 함정/몹 등 스테이지 소속 오브젝트 초기 상태로 복원 (처치된 몹 되살리기 등)
        foreach (var stageObject in FindObjectsByType<HStageObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (stageObject != null)
                stageObject.ResetObject();
        }

        // 3-2. 플레이 중인 스테이지의 발판·골·표식·함정만 보이게 (이웃 스테이지는 숨김)
        ApplyStageVisibility(stageDatabase.stages.IndexOf(stageData));

        // 4. 플레이어 위치를 해당 스테이지 스폰 지점으로 먼저 이동 및 물리 동기화 (골 트리거 잔류 충돌 원천 차단)
        if (playerController != null)
        {
            playerController.spawnPosition = stageData.spawnPosition;
            playerController.ResetToInitialSpawn();
        }
        Physics.SyncTransforms();

        // 4-1. 골 지점 상태 및 중간 체크포인트 표식 초기화
        _isStageCleared = false;
        var goals = FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var goal in goals)
        {
            if (goal != null)
                goal.ResetGoal();
        }

        var markers = FindObjectsByType<HStageMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var marker in markers)
        {
            if (marker != null)
                marker.ResetMarker();
        }

        // 5. 스테이지에 설정된 3개 패시브 카드를 드래프트 팝업 없이 즉시 인게임 카드 슬롯에 지급
        List<CardData> passives = stageData.CreatePassiveCards();
        if (cardInventoryHUD != null)
        {
            if (fontAsset != null)
                cardInventoryHUD.fontAsset = fontAsset;

            cardInventoryHUD.SetupCards(passives, OnCardUsed);
        }

        // 6. 스테이지 상태 HUD 갱신 & 화면 중앙에 "몇 스테이지"인지 알림 배너 표시
        if (stageStatusHUD != null)
        {
            stageStatusHUD.ResetStats();
            stageStatusHUD.SetStageName(stageData.stageName, stageData.stageSubtitle, showBanner: true);
        }

        // 7. 게임 진행 상태 시작
        if (HGameInstance.I != null)
        {
            HGameInstance.I.isGameStarted = true;
            HGameInstance.I.isPaused = false;
        }

        Debug.Log($"<color=cyan>[스테이지 로드 완료]</color> {stageData.stageName} (스폰 위치: {stageData.spawnPosition}, 패시브 3종 지급 완료: {stageData.passive1}, {stageData.passive2}, {stageData.passive3})");
    }

    private bool _isStageCleared = false;

    /// <summary>
    /// 스테이지들은 씬에 X축으로 나란히 배치되어 있으므로, 플레이 중인 스테이지의 발판/골/표식만 활성화하고
    /// 나머지 스테이지 오브젝트는 비활성화합니다. 소속 스테이지는 스폰 지점의 X좌표가 가장 가까운 스테이지로 판정합니다.
    /// </summary>
    private void ApplyStageVisibility(int activeStageIndex)
    {
        if (stageDatabase == null || stageDatabase.stages == null || stageDatabase.stages.Count == 0) return;

        var stageObjects = new HashSet<GameObject>();
        foreach (var platform in FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            stageObjects.Add(platform.gameObject);
        foreach (var marker in FindObjectsByType<HStageMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            stageObjects.Add(marker.gameObject);
        foreach (var hazard in FindObjectsByType<HJumpMapHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            stageObjects.Add(hazard.gameObject);
        foreach (var stageObj in FindObjectsByType<HStageObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            stageObjects.Add(stageObj.gameObject);
        foreach (var goal in FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // GoalDoor_Finish 내부의 HJumpMapGoal이면 최상위 골 발판(Plat_5_Goal 등)을 찾음
            Transform rootGoal = goal.transform;
            while (rootGoal.parent != null &&
                   !rootGoal.parent.name.Contains("Environment") &&
                   !rootGoal.parent.name.Contains("Platforms"))
            {
                rootGoal = rootGoal.parent;
            }
            stageObjects.Add(rootGoal.gameObject);
        }

        // 스테이지별 던전 성벽 외벽 그룹([Stage_1_DungeonMap] 등)도 현재 스테이지에 맞춰 활성화
        for (int i = 0; i < stageDatabase.stages.Count; i++)
        {
            string dungeonRootName = $"[Stage_{i + 1}_DungeonMap]";
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == dungeonRootName)
                {
                    root.SetActive(i == activeStageIndex);
                }
            }
        }

        foreach (var obj in stageObjects)
        {
            if (obj == null) continue;
            obj.SetActive(GetStageIndexAt(obj.transform.position.x) == activeStageIndex);
        }

        Physics.SyncTransforms();
    }

    private int GetStageIndexAt(float positionX)
    {
        int best = 0;
        float bestDx = float.MaxValue;
        for (int i = 0; i < stageDatabase.stages.Count; i++)
        {
            float dx = Mathf.Abs(stageDatabase.stages[i].spawnPosition.x - positionX);
            if (dx < bestDx)
            {
                bestDx = dx;
                best = i;
            }
        }
        return best;
    }

    /// <summary>
    /// 점프맵 골 도달 시 호출되는 클리어 처리 (중복 팝업 표시 완벽 차단)
    /// </summary>
    public void OnStageClear()
    {
        if (_isStageCleared) return;
        _isStageCleared = true;

        if (HGameInstance.I != null)
            HGameInstance.I.isGameStarted = false;

        var result = new PopupResultRequest
        {
            title = !string.IsNullOrEmpty(clearTitle) ? clearTitle : "점프맵 클리어!",
            summary = !string.IsNullOrEmpty(clearSummary) ? clearSummary : "지급된 3종의 패시브를 활용하여 점프맵을 성공적으로 완주했습니다!",
            cancelable = false
        };

        // 다음 스테이지가 존재하면 [다음 스테이지] 버튼 추가
        if (stageDatabase != null && currentStageNumber < stageDatabase.stages.Count)
        {
            int nextStageNumber = currentStageNumber + 1;
            result.buttons.Add(new PopupButton($"다음 스테이지 (스테이지 {nextStageNumber})", () =>
            {
                LoadStage(nextStageNumber);
            }));
        }

        result.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearRetryLabel) ? clearRetryLabel : "다시 도전", () =>
        {
            RestartStage();
        }));

        result.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearLobbyLabel) ? clearLobbyLabel : "로비로 이동", () =>
        {
            GotoLobbySceneBtn();
        }));

        UIMng.ShowPopup(result);
    }

    /// <summary>
    /// 스테이지를 처음부터 즉시 다시 시작합니다.
    /// 플레이어를 시작 스폰 위치로 리셋하고, 3개 패시브를 재지급하며 "몇 스테이지"인지 배너를 다시 띄웁니다.
    /// </summary>
    public void RestartStage(bool keepCards = false)
    {
        LoadStage(currentStageNumber);
    }

    //[버튼 정의 함수]====================================================================
    public void GotoLobbySceneBtn()
    {
        if (HSoundMng.I != null)
            HSoundMng.I.Play("3 EatBullet");

        SceneManager.LoadScene("3_LobbyScene");
    }
}

