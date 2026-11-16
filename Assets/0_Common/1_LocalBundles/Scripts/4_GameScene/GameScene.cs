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



        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))



        {



            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");



            if (fontAsset == null)



            {



                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");



            }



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
        HQuarterViewCamera.ApplyDarkAbyssBackground(Camera.main);
        HStormAbyssAtmosphere.EnsureAtmosphere();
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







        // 퍼즐 코스 관리자 자동 확인 및 추가



        if (FindObjectOfType<PuzzleCourseSetup>() == null)



        {



            gameObject.AddComponent<PuzzleCourseSetup>();



        }







        // 스테이지 데이터베이스 기반으로 선택된 스테이지 로드 & 패시브 3종 자동 지급 & 화면 배너 알림 표시



        currentStageNumber = PlayerPrefs.GetInt("SelectedStage", 1);



        LoadStage(currentStageNumber);
        if (PlayerPrefs.GetInt("TutorialCompleted", 0) == 0 && currentStageNumber == 1)
        {
            HDungeonGuideDialogue.ShowTutorialPopup();
        }
        else
        {
            string startNick = HClearRecordBoard.NickName;
            HRenewGuideDialogue.Show($"준비를 마쳤습니다, {startNick} 님. 저 꼭대기를 향해 함께 나아가시죠.", 3.0f, false, "수습 기사 토마스", "Vo_Guide_StageStart");
        }



    }







    void Update()
    {
        bool escPressed = false;
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            escPressed = true;
#endif
        if (!escPressed)
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.Escape)) escPressed = true;
            }
            catch (System.InvalidOperationException) { }
        }

        if (escPressed)
        {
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



            if (HGameInstance.I != null) HGameInstance.I.isGameStarted = false; // 카드 선택 전 일시정지



        }



#endif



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
            // 스테이지 퀘스트(별 3개 목표) 브리핑 + 실시간 추적 패널
            stageStatusHUD.SetQuestGoals(stageData.stageNumber, stageData.parTime, HStageRecordStore.MaxDeathsForStar, showBriefing: true);



        }







        // 7. 게임 진행 상태 시작



        if (HGameInstance.I != null)



        {



            if (HGameInstance.I != null) HGameInstance.I.isGameStarted = true;



            if (HGameInstance.I != null) HGameInstance.I.isPaused = false;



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







        // 단일 던전 맵([Stage_1_DungeonMap])은 항상 활성화하고, 각 코스의 발판 그룹만 현재 코스에 맞춰 토글
        int baseCourseIndex = activeStageIndex % CourseCount;
        var rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();

        foreach (var root in rootObjects)
        {
            if (root == null) continue;
            if (root.name == "[Stage_1_DungeonMap]")
            {
                root.SetActive(true);
                continue;
            }
            if (root.name.EndsWith("_DungeonMap]"))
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



    }







    /// <summary>플레이 중인 맵의 성벽 안쪽 범위(플레이어가 맵 밖으로 나가지 못하게 막는 데 사용).</summary>
    public bool HasMapBounds { get; private set; }
    public Bounds MapBounds { get; private set; }

    private void RefreshMapBounds(int activeStageIndex)
    {
        HasMapBounds = false;
        int course = activeStageIndex % CourseCount;

        GameObject root = null;
        var rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();
        string preferredName = $"[Stage_{course + 1}_DungeonMap]";
        foreach (var r in rootObjects)
        {
            if (r != null && r.name == preferredName && r.activeInHierarchy) { root = r; break; }
        }
        if (root == null)
        {
            foreach (var r in rootObjects)
            {
                if (r != null && r.name == "[Stage_1_DungeonMap]" && r.activeInHierarchy) { root = r; break; }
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
            if (nodeName.StartsWith("[Stage_", System.StringComparison.OrdinalIgnoreCase) &&
                nodeName.EndsWith("_DungeonMap]", System.StringComparison.OrdinalIgnoreCase))
            {
                // Shared dungeon enclosure (walls/torches/lava) must never be disabled during stage switches.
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
        string clearNick = HClearRecordBoard.NickName;
        HRenewGuideDialogue.Show($"무사히 골 지점에 도착했습니다. 이끌어주신 덕분입니다, {clearNick} 님!", 3.2f, false, "수습 기사 토마스", "Vo_Guide_StageClear");







        if (HGameInstance.I != null)



            HGameInstance.I.isGameStarted = false;







        // 다음 스테이지 언락 로직 (Progression)



        int currentUnlocked = PlayerPrefs.GetInt("UnlockedStage", 1);



        if (currentStageNumber >= currentUnlocked && currentStageNumber < 5)



        {



            PlayerPrefs.SetInt("UnlockedStage", currentStageNumber + 1);



            PlayerPrefs.Save();



            Debug.Log($"<color=gold>[던전 클리어!]</color> 스테이지 {currentStageNumber} 클리어 완료 -> 스테이지 {currentStageNumber + 1} 해금!");



        }







        float clearTime = HStageStatusHUD.I != null ? HStageStatusHUD.I.ElapsedTime : 0f;
        int deaths = HStageStatusHUD.I != null ? HStageStatusHUD.I.DeathCount : 0;

        var clearedStageData = stageDatabase != null ? stageDatabase.GetStageByNumber(currentStageNumber) : null;
        float parTime = clearedStageData != null ? clearedStageData.parTime : 0f;
        var clearResult = HStageRecordStore.Submit(currentStageNumber, clearTime, deaths, parTime);
        var rankResult = HClearRecordBoard.Submit(currentStageNumber, clearTime);

        // [5스테이지 최종 클리어 -> 마왕성 탈출 엔딩 컷씬 연출]
        if (currentStageNumber >= 5)
        {
            PlayerPrefs.SetInt("DemonCastleEscaped", 1);
            PlayerPrefs.Save();

            HDungeonEndingCutscene.ShowEnding(
                clearResult,
                rankResult,
                onTitle: () => GotoLobbySceneBtn(),
                onReplay: () => RestartStage(),
                onRanking: () =>
                {
                    PlayerPrefs.SetInt("OpenRankingOnLobby", 1);
                    GotoLobbySceneBtn();
                }
            );
            return;
        }

        var result = new PopupResultRequest
        {
            title = "던전 클리어",
            cancelable = false,
            showStarsAnimation = true,
            // [리뉴얼 결과창] 큰 별은 이번 판에 딴 별만 표시 (예전에 딴 별 포함하지 않음)
            starMask = clearResult.runMask,
            newStarMask = clearResult.newMask
        };
        FillClearDetails(result, clearResult, rankResult);

        // 다음 스테이지가 존재하면 [다음 스테이지] 버튼 추가



        if (currentStageNumber < 5)



        {



            int nextStageNumber = currentStageNumber + 1;



            result.buttons.Add(new PopupButton($"다음 층 도전 ({nextStageNumber}층)", () =>



            {



                PlayerPrefs.SetInt("SelectedStage", nextStageNumber);



                PlayerPrefs.Save();



                LoadStage(nextStageNumber);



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

    private static string FormatClearTime(float seconds)
    {
        return $"{Mathf.FloorToInt(seconds / 60):00}:{seconds % 60:00.0}";
    }

    /// <summary>[리뉴얼 결과창] 클리어 기록·목표·순위를 칸별 데이터로 채웁니다 (리치텍스트 없음).</summary>
    private static void FillClearDetails(PopupResultRequest request, HStageClearResult clearResult, HClearRankResult rankResult)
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

        request.ranking = BuildRanking(rankResult);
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

    private static PopupResultRanking BuildRanking(HClearRankResult rankResult)
    {
        if (rankResult.rank <= 0 || rankResult.top == null || rankResult.top.Count == 0) return null;

        var ranking = new PopupResultRanking { rank = rankResult.rank, isNewRecord = rankResult.isNewPersonalRecord };
        bool isMineShown = false;
        int displayRank = 0;
        for (int i = 0; i < rankResult.top.Count; i++)
        {
            var record = rankResult.top[i];
            // 같은 시간은 같은 순위로 표시 (순위 계산과 동일한 규칙)
            if (i == 0 || record.clearTime > rankResult.top[i - 1].clearTime) displayRank = i + 1;
            bool isMine = record.nickName == rankResult.nickName;
            isMineShown |= isMine;
            ranking.lines.Add(BuildRankLine(displayRank, record, isMine));
        }

        // 내 기록이 상위 목록 밖이면 구분 줄 뒤에 따로 붙임
        if (!isMineShown && rankResult.myRecord != null)
        {
            ranking.lines.Add(new PopupResultRankLine { isGap = true });
            ranking.lines.Add(BuildRankLine(rankResult.rank, rankResult.myRecord, true));
        }
        return ranking;
    }

    private static PopupResultRankLine BuildRankLine(int rank, HClearRecord record, bool isMine)
    {
        return new PopupResultRankLine { rank = rank, name = record.nickName, time = FormatClearTime(record.clearTime), isMine = isMine };
    }







    /// <summary>



    /// 스테이지를 처음부터 즉시 다시 시작합니다.



    /// 플레이어를 시작 스폰 위치로 리셋하고, 3개 패시브를 재지급하며 "몇 스테이지"인지 배너를 다시 띄웁니다.



    /// </summary>



    public void RestartStage(bool keepCards = false)



    {



        LoadStage(currentStageNumber);
        if (PlayerPrefs.GetInt("TutorialCompleted", 0) == 0 && currentStageNumber == 1)
        {
            HDungeonGuideDialogue.ShowTutorialPopup();
        }



    }







    //[버튼 정의 함수]====================================================================



    public void GotoLobbySceneBtn()
    {
        HSoundMng.PlayButtonClick();

        HSceneLoadingOverlay.LoadScene("3_LobbyScene");
    }



}







