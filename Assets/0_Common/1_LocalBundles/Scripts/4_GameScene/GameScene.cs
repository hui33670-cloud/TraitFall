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

    private Coroutine _stage5EndingDelayCoroutine;
    private Coroutine _stage2SettingsGuideCoroutine;

    public int CurrentChapter => HChapterContext.GetChapterFromStorageStage(currentStageNumber);
    public int LocalStageNumber => HChapterContext.ToLocalStageNumber(currentStageNumber);







    private void Awake()



    {



        GotoLogoScene();







        // 스테이지 데이터베이스 자동 로드



        if (stageDatabase == null)



        {



            stageDatabase = JumpMapStageDatabase.LoadOrCreateDatabase();



        }







        // 한글 SDF 폰트 기본 자동 로드



        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))



        {



            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");



            if (fontAsset == null)



            {



                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");



            }



        }







        // 최신 13종 퍼즐 특성 카드 풀로 초기화 (VineLadder 등 제거된 카드 잔존 시에도 재초기화)



        if (cardPool == null || cardPool.Count < 13 || cardPool[0].cardId == "DoubleJump"
            || cardPool.Exists(c => c != null && c.effectType == E_CardEffect.VineLadder))



        {



            cardPool = CardData.GetDefaultCardPool();



        }



    }







    private void Start()



    {



        AutoJoystickOnoff();
        HQuarterViewCamera.ApplyDarkAbyssBackground(Camera.main);
        if (!HChapterContext.IsForestScene()) HStormAbyssAtmosphere.EnsureAtmosphere();
        HSoundMng.PlayBgmTrack(SoundClipNames.BgmGame, fadeIn: 0.8f);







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







        // 퍼즐 코스 관리자 자동 확인 및 추가 (1장 마왕의 성탑 전용)
        int activeChapter = HChapterContext.GetActiveSceneChapter();
        HChapterContext.SetSelectedChapter(activeChapter);

        if (activeChapter == HChapterContext.ChapterDungeon && FindObjectOfType<PuzzleCourseSetup>() == null)
        {
            gameObject.AddComponent<PuzzleCourseSetup>();
        }

        // 스테이지 데이터베이스 기반으로 선택된 스테이지 로드 & 패시브 3종 자동 지급 & 화면 배너 알림 표시
        int selectedLocalStage = HChapterContext.GetSelectedLocalStage(activeChapter);
        currentStageNumber = HChapterContext.ToStorageStageNumber(activeChapter, selectedLocalStage);

        LoadStage(currentStageNumber);
        if (activeChapter == HChapterContext.ChapterDungeon && LocalStageNumber == 1)
        {
            BeginStage1Flow(allowIntro: true);
        }
        else if (activeChapter == HChapterContext.ChapterForest)
        {
            ShowForestStageGreeting(LocalStageNumber);
        }
        else if (LocalStageNumber != 2)
        {
            string startNick = HClearRecordBoard.NickName;
            HRenewGuideDialogue.Show($"준비를 마쳤습니다, {startNick} 님. 저 꼭대기를 향해 함께 나아가시죠.", 3.0f, false, "수습 기사 토마스", "Vo_Guide_StageStart");
        }

        PuzzleInteractableObject.PrewarmCardAssets(Camera.main);



    }







    void Update()
    {
        bool escPressed = false;
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            escPressed = true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (!escPressed)
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.Escape)) escPressed = true;
            }
            catch (System.InvalidOperationException) { }
        }
#endif

        if (escPressed)
        {
            if (HDungeonStoryIntroCutscene.IsPlaying)
                return;

            if (UICardInventoryHUD.I != null)
            {
                UICardInventoryHUD.I.ToggleSettingsMenu();
            }
            else
            {
                GotoLobbySceneBtn();
            }
        }
    }







    protected override void OnDestroy()
    {
        StopStage2SettingsGuide();
        HRenewSettingsModal.SetBeginnerGuideHighlight(false);
        HDungeonSettingsModal.SetBeginnerGuideHighlight(false);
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



        if (GameObject.Find("HGameInstance") == null && Application.CanStreamedLevelBeLoaded("1_LogoScene"))
        {
            SceneManager.LoadScene("1_LogoScene");
            return;
        }



#endif

        if (HGameInstance.I != null)
        {
            HGameInstance.I.isGameStarted = false; // 카드 선택 전 일시정지
        }



    }







    /// <summary>



    /// 모바일 가상 조이스틱 및 점프/상호작용 버튼 활성화 보장



    /// </summary>



    private void AutoJoystickOnoff()



    {



        if (leftJoystick != null)



        {



            leftJoystick.gameObject.SetActive(true);



            if (leftJoystick.transform.parent != null)



                leftJoystick.transform.parent.gameObject.SetActive(true);



        }







        var jumpBtn = FindFirstObjectByType<HMobileJumpButton>(FindObjectsInactive.Include);



        if (jumpBtn != null)



        {



            jumpBtn.gameObject.SetActive(true);



        }



    }







    /// <summary>



    /// 인게임 카드 슬롯(1, 2, 3) 사용 시 플레이어에게 스킬 전달



    /// </summary>



    private void OnCardUsed(int slotIndex, CardData card)
    {
        if (_isStageCleared) return;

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
        StopStage2SettingsGuide();
        HRenewSettingsModal.SetBeginnerGuideHighlight(false);
        HDungeonSettingsModal.SetBeginnerGuideHighlight(false);
        if (UICardInventoryHUD.I != null)
            UICardInventoryHUD.I.CloseSettingsMenu();
        else
        {
            HRenewSettingsModal.Close();
            HDungeonSettingsModal.Close();
        }

        if (_stage5EndingDelayCoroutine != null)
        {
            StopCoroutine(_stage5EndingDelayCoroutine);
            _stage5EndingDelayCoroutine = null;
            UIMng.CloseActivePopup();
        }

        if (stageNumber != 1)
        {
            HDungeonStoryIntroCutscene.ForceAbortIfPlaying();
            HStage1InteractiveTutorial.StopAndReset();
        }

        if (stageDatabase == null)



        {



            stageDatabase = JumpMapStageDatabase.LoadOrCreateDatabase();



        }







        JumpMapStageData stageData = stageDatabase.GetStageByNumber(stageNumber);



        if (stageData == null && HChapterContext.GetActiveSceneChapter() == HChapterContext.ChapterForest)
        {
            stageData = stageDatabase.GetStageByNumber(HChapterContext.ToStorageStageNumber(HChapterContext.ChapterForest, 1));
        }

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







        // 2. 씬 내 모든 발판 특성 초기화 (정적 리스트 직접 순회로 FindObjectsByType 씬 전체 탐색/가비지 제거)
        for (int i = 0; i < PuzzleInteractableObject.AllPlatforms.Count; i++)
        {
            var platform = PuzzleInteractableObject.AllPlatforms[i];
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



        ApplyStageVisibility(stageDatabase.stages.IndexOf(stageData)); RefreshMapBounds(stageDatabase.stages.IndexOf(stageData));







        // 4. 플레이어 위치를 해당 스테이지 스폰 지점으로 먼저 이동 및 물리 동기화 (골 트리거 잔류 충돌 원천 차단)



        if (playerController != null)



        {



            playerController.spawnPosition = stageData.spawnPosition;



            playerController.ResetToInitialSpawn();



        }



        Physics.SyncTransforms();
        PuzzleInteractableObject.InvalidateStageCaches();







        // 4-1. 골 지점 상태 및 중간 체크포인트 표식 초기화



        _isStageCleared = false;



        var goals = FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Include, FindObjectsSortMode.None);



        foreach (var goal in goals)
        {
            if (goal != null)
                goal.ResetGoal();
        }

        // 스테이지 클리어 순간 프레임 히칭(사운드 동기 로드·파티클 머티리얼 생성·SQLite 더미 정리)을 스테이지 진입 시점에 미리 예열
        HJumpMapGoal.PrewarmClearEffects();
        HSoundMng.PreloadClips(SoundClipNames.StageClear, SoundClipNames.Open, "Vo_Guide_StageClear");
        HClearRecordBoard.Prewarm();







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
            // 스테이지 퀘스트(별 3개 목표) 브리핑 + 실시간 추적 패널
            stageStatusHUD.SetQuestGoals(stageData.stageNumber, stageData.parTime, HStageRecordStore.MaxDeathsForStar, showBriefing: true);



        }







        // 7. 게임 진행 상태 시작



        if (HGameInstance.I != null)
        {
            if (HGameInstance.I != null) HGameInstance.I.isGameStarted = true;
            if (HGameInstance.I != null) HGameInstance.I.isPaused = false;
        }

        HBeginnerGuideController.RefreshForCurrentStage(stageData.stageNumber);

        if (stageData.stageNumber == 2)
        {
            OpenStage2SettingsGuide();
        }

        Debug.Log($"<color=cyan>[스테이지 로드 완료]</color> {stageData.stageName} (스폰 위치: {stageData.spawnPosition}, 패시브 3종 지급 완료: {stageData.passive1}, {stageData.passive2}, {stageData.passive3})");
    }

    private void StopStage2SettingsGuide()
    {
        if (_stage2SettingsGuideCoroutine == null) return;
        StopCoroutine(_stage2SettingsGuideCoroutine);
        _stage2SettingsGuideCoroutine = null;
    }

    private const string Stage2SettingsGuideShownKey = "Stage2_SettingsGuideShown";

    private void OpenStage2SettingsGuide()
    {
        if (_isStageCleared || currentStageNumber != 2) return;
        if (UIMng.IsMsgBoxOpen || HStage1InteractiveTutorial.IsActive) return;
        if (PlayerPrefs.GetInt(Stage2SettingsGuideShownKey, 0) == 1) return;

        PlayerPrefs.SetInt(Stage2SettingsGuideShownKey, 1);
        PlayerPrefs.Save();

        if (!HRenewSettingsModal.IsOpen && !HDungeonSettingsModal.IsOpen)
        {
            if (UICardInventoryHUD.I != null)
                UICardInventoryHUD.I.OpenSettingsMenu();
            else if (!HRenewSettingsModal.Open(onResume: null, onRestart: null, onExitToTitle: GotoLobbySceneBtn))
                HDungeonSettingsModal.Open(isGameScene: true, onResume: null, onRestart: null, onExitToTitle: GotoLobbySceneBtn);
        }

        if (HRenewSettingsModal.IsOpen)
            HRenewSettingsModal.SetBeginnerGuideHighlight(true);
        else if (HDungeonSettingsModal.IsOpen)
            HDungeonSettingsModal.SetBeginnerGuideHighlight(true);

        if (HSceneLoadingOverlay.IsLoadingActive)
            _stage2SettingsGuideCoroutine = StartCoroutine(CoShowStage2SettingsDialogueAfterLoading());
        else
            ShowStage2SettingsDialogue();
    }

    private System.Collections.IEnumerator CoShowStage2SettingsDialogueAfterLoading()
    {
        while (HSceneLoadingOverlay.IsLoadingActive)
            yield return null;

        _stage2SettingsGuideCoroutine = null;
        if (_isStageCleared || currentStageNumber != 2) yield break;
        if (UIMng.IsMsgBoxOpen || HStage1InteractiveTutorial.IsActive) yield break;
        if (!HRenewSettingsModal.IsOpen && !HDungeonSettingsModal.IsOpen) yield break;

        ShowStage2SettingsDialogue();
    }

    private static void ShowStage2SettingsDialogue()
    {
        HRenewGuideDialogue.Show(
            "2스테이지부터는 발판 위에 초보자 추천 배치가 표시됩니다! 여기 설정창에서 언제든 끄거나 켤 수 있어요.",
            9.5f,
            false,
            "수습 기사 토마스",
            "Vo_Stage2_SettingsGuide");
    }







    private bool _isStageCleared = false;
    public bool IsStageCleared => _isStageCleared;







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







        // 공용 배경 맵([Stage_1_DungeonMap] 또는 [Forest_Environment])은 항상 활성화하고, 각 코스의 발판 그룹만 현재 코스에 맞춰 토글
        int baseCourseIndex = ResolveActiveCourseIndex(activeStageIndex);
        var rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();

        foreach (var root in rootObjects)
        {
            if (root == null) continue;
            if (root.name == "[Stage_1_DungeonMap]" || root.name == "[Forest_Environment]")
            {
                root.SetActive(true);
                continue;
            }
            if (root.name.EndsWith("_DungeonMap]") || root.name.EndsWith("_ForestMap]"))
            {
                root.SetActive(false);
                continue;
            }
            if (root.name == "[CustomPuzzlePlatforms]" || root.name == "[Stage_1_Platforms]")
            {
                root.SetActive(baseCourseIndex == 0);
                continue;
            }
            if (TryParseStagePlatformsCourseIndex(root.name, out int platformCourseIndex))
            {
                root.SetActive(platformCourseIndex == baseCourseIndex);
            }
        }

        foreach (var obj in stageObjects)
        {
            if (obj == null) continue;
            int courseIdx = GetCourseIndexFromHierarchy(obj.transform);
            if (courseIdx < 0) continue; // [Stage_1_DungeonMap] 내 공용 용암/외벽 등은 끄지 않음
            obj.SetActive(courseIdx == baseCourseIndex);
        }







        Physics.SyncTransforms();
        PuzzleInteractableObject.InvalidateStageCaches();



    }







    /// <summary>플레이 중인 맵의 성벽 안쪽 범위(플레이어가 맵 밖으로 나가지 못하게 막는 데 사용).</summary>
    public bool HasMapBounds { get; private set; }
    public Bounds MapBounds { get; private set; }

    private int ResolveActiveCourseIndex(int activeStageIndex)
    {
        if (stageDatabase != null && stageDatabase.stages != null &&
            activeStageIndex >= 0 && activeStageIndex < stageDatabase.stages.Count)
        {
            var stage = stageDatabase.stages[activeStageIndex];
            if (stage != null)
            {
                if (TryParseStagePlatformsCourseIndex(stage.stageGroupName, out int explicitCourse))
                    return explicitCourse;
                if (string.Equals(stage.stageGroupName, "[CustomPuzzlePlatforms]", System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(stage.stageGroupName, "Environment", System.StringComparison.OrdinalIgnoreCase))
                    return 0;

                int local = HChapterContext.ToLocalStageNumber(stage.stageNumber);
                return (Mathf.Max(1, local) - 1) % CourseCount;
            }
        }
        return Mathf.Abs(activeStageIndex) % CourseCount;
    }

    private void RefreshMapBounds(int activeStageIndex)
    {
        HasMapBounds = false;
        int course = ResolveActiveCourseIndex(activeStageIndex);

        GameObject root = null;
        var rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();
        string preferredDungeonName = $"[Stage_{course + 1}_DungeonMap]";
        string preferredForestName = $"[Stage_{course + 1}_ForestMap]";
        foreach (var r in rootObjects)
        {
            if (r != null && (r.name == preferredDungeonName || r.name == preferredForestName) && r.activeInHierarchy) { root = r; break; }
        }
        if (root == null)
        {
            foreach (var r in rootObjects)
            {
                if (r != null && (r.name == "[Stage_1_DungeonMap]" || r.name == "[Forest_Environment]") && r.activeInHierarchy) { root = r; break; }
            }
        }
        if (root == null || !root.activeInHierarchy) return;

        float north = float.MaxValue, south = float.MinValue, east = float.MaxValue, west = float.MinValue, top = float.MinValue;
        foreach (var c in root.GetComponentsInChildren<Collider>(false))
        {
            string n = c.name;
            Bounds b = c.bounds;
            if (n.StartsWith("Wall_North")) north = Mathf.Min(north, b.min.z);
            else if (n.StartsWith("Wall_South")) south = Mathf.Max(south, b.max.z);
            else if (n.StartsWith("Wall_East")) east = Mathf.Min(east, b.min.x);
            else if (n.StartsWith("Wall_West")) west = Mathf.Max(west, b.max.x);
            else continue;
            top = Mathf.Max(top, b.max.y);
        }
        if (north == float.MaxValue || south == float.MinValue || east == float.MaxValue || west == float.MinValue) return;

        const float margin = 0.95f; // 외벽 몰딩/돌출부(턱)에 올라타거나 걸치지 못하도록 충분한 여유 마진 확보
        float floorY = -50f;
        var min = new Vector3(west + margin, floorY, south + margin);
        var max = new Vector3(east - margin, top + 6f, north - margin);
        var bounds = new Bounds();
        bounds.SetMinMax(min, max);
        MapBounds = bounds;
        HasMapBounds = true;
    }

    /// <summary>
    /// 층(스테이지) 데이터가 순환하며 쓰는 맵(코스) 개수 — 스폰 위치가 서로 다른 층의 수.
    /// 층 i는 (i % CourseCount)번째 맵을 사용합니다.
    /// </summary>
    private static bool TryParseStagePlatformsCourseIndex(string rootName, out int courseIndex)
    {
        courseIndex = -1;
        if (string.IsNullOrEmpty(rootName)) return false;

        const string prefix = "[Stage_";
        const string suffix = "_Platforms]";
        if (!rootName.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase) ||
            !rootName.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        int numStart = prefix.Length;
        int numLen = rootName.Length - prefix.Length - suffix.Length;
        if (numLen <= 0) return false;

        if (!int.TryParse(rootName.Substring(numStart, numLen), out int stageNum) || stageNum < 1)
        {
            return false;
        }

        courseIndex = stageNum - 1;
        return true;
    }

    private int GetCourseIndexFromHierarchy(Transform targetTransform)
    {
        Transform current = targetTransform;
        while (current != null)
        {
            string nodeName = current.name;
            if ((nodeName.StartsWith("[Stage_", System.StringComparison.OrdinalIgnoreCase) &&
                 (nodeName.EndsWith("_DungeonMap]", System.StringComparison.OrdinalIgnoreCase) ||
                  nodeName.EndsWith("_ForestMap]", System.StringComparison.OrdinalIgnoreCase))) ||
                string.Equals(nodeName, "[Forest_Environment]", System.StringComparison.OrdinalIgnoreCase))
            {
                // Shared map enclosure (dungeon walls/lava or forest cliffs/valley/water) must never be disabled during stage switches.
                return -1;
            }

            if (string.Equals(nodeName, "[CustomPuzzlePlatforms]", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nodeName, "[Stage_1_Platforms]", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nodeName, "Environment", System.StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            if (TryParseStagePlatformsCourseIndex(nodeName, out int parsedCourse))
            {
                return parsedCourse;
            }

            current = current.parent;
        }

        return GetStageIndexAt(targetTransform != null ? targetTransform.position.x : 0f);
    }

    private int CourseCount
    {
        get
        {
            if (stageDatabase == null || stageDatabase.stages == null) return 1;
            int count = 0;
            for (int i = 0; i < stageDatabase.stages.Count; i++)
            {
                string groupA = stageDatabase.stages[i].stageGroupName;
                bool hasGroupA = !string.IsNullOrEmpty(groupA);
                bool seen = false;
                for (int j = 0; j < i; j++)
                {
                    if (hasGroupA)
                    {
                        if (string.Equals(stageDatabase.stages[j].stageGroupName, groupA, System.StringComparison.OrdinalIgnoreCase))
                        {
                            seen = true;
                            break;
                        }
                    }
                    else if (string.IsNullOrEmpty(stageDatabase.stages[j].stageGroupName) &&
                             Mathf.Approximately(stageDatabase.stages[j].spawnPosition.x, stageDatabase.stages[i].spawnPosition.x))
                    {
                        seen = true;
                        break;
                    }
                }
                if (!seen) count++;
            }
            return Mathf.Max(1, count);
        }
    }

    private int GetStageIndexAt(float positionX)



    {



        int best = 0;



        float bestDx = float.MaxValue;



        for (int i = 0; i < Mathf.Min(CourseCount, stageDatabase.stages.Count); i++)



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



    /// 점프맵 골 도달 시 호출되는 클리어 처리 (중복 팝업 표시 완벽 차단 및 다음 스테이지 해금)



    /// </summary>



    public void OnStageClear()



    {



        if (_isStageCleared) return;



        _isStageCleared = true;
        HStage1InteractiveTutorial.StopAndReset();
        string clearNick = HClearRecordBoard.NickName;
        HRenewGuideDialogue.Show($"무사히 골 지점에 도착했습니다. 이끌어주신 덕분입니다, {clearNick} 님!", 3.2f, false, "수습 기사 토마스", "Vo_Guide_StageClear");







        if (HGameInstance.I != null)
            HGameInstance.I.isGameStarted = false;

        var freezeTarget = playerController != null ? playerController : FindFirstObjectByType<HPlatformerPlayer>();
        if (freezeTarget != null)
        {
            playerController = freezeTarget;
            freezeTarget.SetFreeze(true);
        }







        // 다음 스테이지 언락 로직 (Progression - 챕터별 독립 저장)
        int activeChapter = CurrentChapter;
        int localStage = LocalStageNumber;
        int currentUnlocked = HChapterContext.GetUnlockedStage(activeChapter);

        if (localStage >= currentUnlocked && localStage < HChapterContext.StagesPerChapter)
        {
            HChapterContext.SetUnlockedStage(activeChapter, localStage + 1);
            PlayerPrefs.Save();
            Debug.Log($"<color=gold>[클리어!]</color> 챕터 {activeChapter} 스테이지 {localStage} 클리어 완료 -> {localStage + 1}층 해금!");
        }







        float clearTime = HStageStatusHUD.I != null ? HStageStatusHUD.I.ElapsedTime : 0f;
        int deaths = HStageStatusHUD.I != null ? HStageStatusHUD.I.DeathCount : 0;

        var clearedStageData = stageDatabase != null ? stageDatabase.GetStageByNumber(currentStageNumber) : null;
        float parTime = clearedStageData != null ? clearedStageData.parTime : 0f;
        var clearResult = HStageRecordStore.Submit(currentStageNumber, clearTime, deaths, parTime);

        float prevOverallTime = 0f;
        if (localStage >= HClearRecordBoard.TotalOverallStages)
        {
            var prevOverall = HClearRecordBoard.GetOverallRanking(activeChapter);
            if (prevOverall != null && prevOverall.mine != null && prevOverall.mine.item != null)
                prevOverallTime = prevOverall.mine.item.totalTime;
        }

        var rankResult = HClearRecordBoard.Submit(currentStageNumber, clearTime);
        HRankingSlice<HOverallRecord> overallSlice = null;
        bool isNewOverallRecord = false;
        if (localStage >= HClearRecordBoard.TotalOverallStages)
        {
            overallSlice = HClearRecordBoard.GetOverallRanking(activeChapter);
            if (overallSlice != null && overallSlice.mine != null && overallSlice.mine.item != null)
                isNewOverallRecord = prevOverallTime <= 0f || overallSlice.mine.item.totalTime < prevOverallTime - 0.001f;
        }

        // [1장 마왕의 성탑 5층 최종 클리어 -> 기존 별/결과 팝업 후 성문 탈출 엔딩 컷신]
        if (activeChapter == HChapterContext.ChapterDungeon && localStage >= HChapterContext.StagesPerChapter)
        {
            HChapterContext.SetChapterCleared(HChapterContext.ChapterDungeon, true);
            PlayerPrefs.Save();

            var stage5Result = CreateStageClearResultPopupRequest(clearResult, overallSlice, isNewOverallRecord);
            UIMng.ShowPopup(stage5Result);

            if (_stage5EndingDelayCoroutine != null)
                StopCoroutine(_stage5EndingDelayCoroutine);
            _stage5EndingDelayCoroutine = StartCoroutine(Stage5ClearToEndingRoutine(stage5Result, clearResult, rankResult));
            return;
        }

        // [2장 신비의 고대숲 5층 최종 클리어 -> 고대숲 완주 팝업 & 순위/재도전/로비 이동]
        if (activeChapter == HChapterContext.ChapterForest && localStage >= HChapterContext.StagesPerChapter)
        {
            HChapterContext.SetChapterCleared(HChapterContext.ChapterForest, true);
            PlayerPrefs.Save();

            var forestFinalResult = CreateStageClearResultPopupRequest(clearResult, overallSlice, isNewOverallRecord);
            forestFinalResult.title = "신비의 고대숲 완주!";
            forestFinalResult.buttons.Add(new PopupButton("종합 순위 보기", () =>
            {
                PlayerPrefs.SetInt("OpenRankingOnLobby", 1);
                PlayerPrefs.SetInt("OpenRankingChapter", HChapterContext.ChapterForest);
                PlayerPrefs.Save();
                GotoLobbySceneBtn();
            }));
            forestFinalResult.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearRetryLabel) ? clearRetryLabel : "다시 도전", () =>
            {
                RestartStage();
            }));
            forestFinalResult.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearLobbyLabel) ? clearLobbyLabel : "스테이지 선택으로", () =>
            {
                GotoLobbySceneBtn();
            }));
            UIMng.ShowPopup(forestFinalResult);
            return;
        }

        var result = CreateStageClearResultPopupRequest(clearResult, overallSlice, isNewOverallRecord);

        // 다음 스테이지가 존재하면 [다음 스테이지] 버튼 추가
        if (localStage < HChapterContext.StagesPerChapter)
        {
            int nextLocalStage = localStage + 1;
            int nextStorageStage = HChapterContext.ToStorageStageNumber(activeChapter, nextLocalStage);

            result.buttons.Add(new PopupButton($"다음 층 도전 ({nextLocalStage}층)", () =>
            {
                HChapterContext.SetSelectedChapter(activeChapter);
                HChapterContext.SetSelectedLocalStage(activeChapter, nextLocalStage);
                PlayerPrefs.Save();
                LoadStage(nextStorageStage);
            }));
        }







        result.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearRetryLabel) ? clearRetryLabel : "다시 도전", () =>



        {



            RestartStage();



        }));







        result.buttons.Add(new PopupButton(!string.IsNullOrEmpty(clearLobbyLabel) ? clearLobbyLabel : "스테이지 선택으로", () =>



        {



            GotoLobbySceneBtn();



        }));







        UIMng.ShowPopup(result);



    }

    private PopupResultRequest CreateStageClearResultPopupRequest(HStageClearResult clearResult, HRankingSlice<HOverallRecord> overallSlice, bool isNewOverallRecord)
    {
        var request = new PopupResultRequest
        {
            title = "던전 클리어",
            cancelable = false,
            showStarsAnimation = true,
            // [리뉴얼 결과창] 큰 별은 이번 판에 딴 별만 표시 (예전에 딴 별 포함하지 않음)
            starMask = clearResult.runMask,
            newStarMask = clearResult.newMask
        };
        FillClearDetails(request, clearResult, overallSlice, isNewOverallRecord);
        return request;
    }

    private System.Collections.IEnumerator Stage5ClearToEndingRoutine(PopupResultRequest resultPopup, HStageClearResult clearResult, HClearRankResult rankResult)
    {
        yield return new WaitForSecondsRealtime(3.0f);

        bool isPopupClosed = false;
        if (resultPopup != null)
        {
            Action prevClosed = resultPopup.onClosed;
            resultPopup.onClosed = () =>
            {
                isPopupClosed = true;
                prevClosed?.Invoke();
            };
        }
        UIMng.CloseActivePopup();

        float closeWait = 0f;
        while (!isPopupClosed && closeWait < 0.35f)
        {
            closeWait += Time.unscaledDeltaTime;
            yield return null;
        }

        Time.timeScale = 1f;
        HSoundMng.StopVoice();
        _stage5EndingDelayCoroutine = null;

        HDungeonEndingCutscene.ShowEnding(
            clearResult,
            rankResult,
            onTitle: () => GotoLobbySceneBtn(),
            onReplay: () => RestartStage(),
            onRanking: () =>
            {
                PlayerPrefs.SetInt("OpenRankingOnLobby", 1);
                PlayerPrefs.SetInt("OpenRankingChapter", HChapterContext.ChapterDungeon);
                PlayerPrefs.Save();
                GotoLobbySceneBtn();
            }
        );
    }

    private static string FormatClearTime(float seconds)
    {
        return $"{Mathf.FloorToInt(seconds / 60):00}:{seconds % 60:00.0}";
    }

    /// <summary>[리뉴얼 결과창] 클리어 기록·목표·종합 순위(5스테이지 완주 시)를 칸별 데이터로 채웁니다 (리치텍스트 없음).</summary>
    private static void FillClearDetails(PopupResultRequest request, HStageClearResult clearResult, HRankingSlice<HOverallRecord> overallSlice, bool isNewOverallRecord)
    {
        request.stats.Add(new PopupResultStat { label = "클리어 타임", value = FormatClearTime(clearResult.clearTime) });
        request.stats.Add(new PopupResultStat { label = "낙하", value = clearResult.deaths + "회" });
        if (clearResult.bestTime > 0f)
        {
            bool isNewBest = clearResult.isNewBestTime && clearResult.previousBestTime > 0f;
            request.stats.Add(new PopupResultStat
            {
                label = "최고 기록",
                value = FormatClearTime(clearResult.bestTime),
                badge = isNewBest ? "NEW BEST" : null
            });
        }

        request.goals.Add(BuildGoal("던전 돌파", HStageRecordStore.StarClear, clearResult));
        request.goals.Add(BuildGoal($"낙하 {HStageRecordStore.MaxDeathsForStar}회 이하", HStageRecordStore.StarDeaths, clearResult));
        if (clearResult.parTime > 0f)
            request.goals.Add(BuildGoal($"기준 시간 {FormatClearTime(clearResult.parTime)} 이내", HStageRecordStore.StarTime, clearResult));

        request.ranking = BuildOverallRanking(overallSlice, isNewOverallRecord);
    }

    private static PopupResultGoal BuildGoal(string label, int bit, HStageClearResult clearResult)
    {
        // 이번 판 기준으로만 달성/실패 표시 (예전에 딴 별이어도 이번에 못 했으면 실패)
        bool isAchieved = (clearResult.runMask & bit) != 0;
        return new PopupResultGoal
        {
            label = label,
            state = isAchieved ? PopupResultGoalState.Achieved : PopupResultGoalState.NotAchieved,
            isNew = (clearResult.newMask & bit) != 0
        };
    }

    private static PopupResultRanking BuildOverallRanking(HRankingSlice<HOverallRecord> overallSlice, bool isNewOverallRecord)
    {
        if (overallSlice == null || overallSlice.mine == null || overallSlice.top == null || overallSlice.top.Count == 0)
            return null;

        var ranking = new PopupResultRanking { rank = overallSlice.mine.rank, isNewRecord = isNewOverallRecord };
        bool isMineShown = false;
        int limit = Mathf.Min(HClearRecordBoard.TopCount, overallSlice.top.Count);
        for (int i = 0; i < limit; i++)
        {
            var entry = overallSlice.top[i];
            bool isMine = entry.item.nickName == overallSlice.mine.item.nickName;
            isMineShown |= isMine;
            ranking.lines.Add(BuildOverallRankLine(entry, isMine));
        }

        // 내 기록이 상위 목록 밖이면 구분 줄 뒤에 따로 붙임
        if (!isMineShown)
        {
            ranking.lines.Add(new PopupResultRankLine { isGap = true });
            ranking.lines.Add(BuildOverallRankLine(overallSlice.mine, true));
        }
        return ranking;
    }

    private static PopupResultRankLine BuildOverallRankLine(HRanked<HOverallRecord> entry, bool isMine)
    {
        return new PopupResultRankLine
        {
            rank = entry.rank,
            name = entry.item.nickName,
            time = FormatClearTime(entry.item.totalTime),
            isMine = isMine
        };
    }







    /// <summary>



    /// 스테이지를 처음부터 즉시 다시 시작합니다.



    /// 플레이어를 시작 스폰 위치로 리셋하고, 3개 패시브를 재지급하며 "몇 스테이지"인지 배너를 다시 띄웁니다.



    /// </summary>



    public void RestartStage(bool keepCards = false)
    {
        LoadStage(currentStageNumber);
        if (CurrentChapter == HChapterContext.ChapterDungeon && LocalStageNumber == 1)
        {
            BeginStage1Flow(allowIntro: false);
        }
    }

    private static void ShowForestStageGreeting(int localStage)
    {
        string nick = HClearRecordBoard.NickName;
        string line = localStage == 1
            ? $"초록빛 바람이 흐르는 신비의 고대숲에 들어섰습니다, {nick} 님! 이끼와 나무 발판을 타고 숲의 성소를 향해 나아가시죠."
            : $"고대숲 {localStage}구역에 도착했습니다, {nick} 님. 자연의 특성 발판을 살려 꼭대기 성소까지 함께 가보죠!";
        HRenewGuideDialogue.Show(line, 4.2f, false, "수습 기사 토마스", "Vo_Guide_StageStart");
    }

    private void BeginStage1Flow(bool allowIntro)
    {
        if (allowIntro && PlayerPrefs.GetInt("IntroStorySeen", 0) == 0)
        {
            HDungeonStoryIntroCutscene.ShowCutscene(onComplete: () =>
            {
                if (this == null || !isActiveAndEnabled || currentStageNumber != 1 || _isStageCleared)
                    return;

                HStage1InteractiveTutorial.BeginForStage1();
            });
            return;
        }

        HStage1InteractiveTutorial.BeginForStage1();
    }







    //[버튼 정의 함수]====================================================================



    public void GotoLobbySceneBtn()
    {
        HSoundMng.PlayButtonClick();

        HSceneLoadingOverlay.LoadScene("3_LobbyScene");
    }



}







