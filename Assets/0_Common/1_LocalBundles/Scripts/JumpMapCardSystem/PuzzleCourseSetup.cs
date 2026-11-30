using UnityEngine;

/// <summary>
/// 점프맵 퍼즐 코스 자동 구성 및 레벨 디자인 관리자.
/// 스폰 포인트(Plat_0_Start)와 첫 발판(Plat_1_Basic) 사이에 쾌적한 도약 간격을 확보하고(단차 및 밀착 제거),
/// 불필요하게 색상이 다른 임시 블록(DynamicPuzzleBlocks)을 모두 제거하여 통일된 다크 스톤 던전 톤앤매너를 유지합니다.
/// </summary>
public class PuzzleCourseSetup : MonoBehaviour
{
    [Header("[머티리얼 설정 (선택)]")]
    public Material platformMaterial;

    [Header("[레벨 리빌드 여부]")]
    public bool buildExcitingCourse = true;

    private void Awake()
    {
        if (buildExcitingCourse && !HChapterContext.IsForestScene())
        {
            SetupExcitingJumpMapCourse();
        }
    }

    /// <summary>
    /// 모든 발판에 퍼즐 상호작용 컴포넌트를 장착하고 5개 존 입체 퍼즐 점프맵 코스로 리모델링합니다.
    /// </summary>
    public void SetupExcitingJumpMapCourse()
    {
        if (HChapterContext.IsForestScene()) return;
        RemoveColoredDynamicBlocks();
        RemodelExistingPlatforms();
        AlignMarkersAndHazards();
    }

    private void RemoveColoredDynamicBlocks()
    {
        var root = transform.Find("DynamicPuzzleBlocks");
        if (root != null)
        {
            if (Application.isPlaying)
                Destroy(root.gameObject);
            else
                DestroyImmediate(root.gameObject);
        }

        string[] legacyNames = {
            "Puzzle_Step_1", "Puzzle_Step_2", "Puzzle_Step_3_SkyBridge",
            "Puzzle_Step_4_Bypass", "Puzzle_Step_5_Final"
        };
        foreach (var n in legacyNames)
        {
            var go = FindPlatformByKeyword(n);
            if (go != null && go.name == n)
            {
                if (Application.isPlaying)
                    Destroy(go);
                else
                    DestroyImmediate(go);
            }
        }

        // 잔류 디딤돌/안전망 오브젝트 완전 소탕 (하늘에 떠 있는 고립 블록 원천 방지)
        foreach (var b in FindObjectsByType<HDominoBridgeFallingBlock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b != null && b.gameObject != null)
            {
                if (Application.isPlaying) Destroy(b.gameObject);
                else DestroyImmediate(b.gameObject);
            }
        }
    }

    private void RemodelExistingPlatforms()
    {
        // =========================================================================
        // [Zone 1: 동쪽 용암 협곡 진입 & 고블린 돌진 퍼즐 (Z: 0 -> 7.5)]
        // =========================================================================

        // 1. [Plat_0_Start]: 출발 안전 광장 (0, 0, 0), 상단 표면 Y = 0.50 (X: -3.25 ~ +3.25)
        var plat0 = FindPlatformByKeyword("Plat_0");
        if (plat0 != null)
        {
            plat0.SetActive(true);
            plat0.transform.position = new Vector3(0f, 0f, 0f);
            plat0.transform.localScale = new Vector3(6.5f, 1.0f, 6.5f);
            var p0 = EnsurePuzzleComponent(plat0);
            if (p0 != null)
            {
                p0.playerBounceForce = 15f;
                p0.playerSuperBounceForce = 24f;
                p0.scaleMultiplier = new Vector3(2.0f, 1.0f, 2.0f);
            }
        }

        // 2. [Plat_1_Basic]: 첫 번째 발판 (X: 7.2, Y: 0.1, Z: 1.0), 상단 표면 Y = 0.50 (X: 4.95 ~ 9.45)
        // 스폰 광장(Plat_0_Start)과 붙어있지 않고 1.70m의 깔끔한 점프 간격을 두며, 상단 높이 단차(0.0m)를 없애 쾌적하게 진입!
        // 여기서 다음 발판(Plat_2_Turn)까지 거리 10.5m (순수 허공 7.3m) 대각선 협곡 -> [카드 1 필수: 고블린의 돌진(Conveyor)]!
        var plat1 = FindPlatformByKeyword("Plat_1");
        if (plat1 != null)
        {
            plat1.SetActive(true);
            plat1.transform.position = new Vector3(7.5f, 0.2f, 1.2f);
            plat1.transform.localScale = new Vector3(3.2f, 0.8f, 2.4f);
            var p = EnsurePuzzleComponent(plat1);
            if (p != null)
            {
                p.conveyorSpeed = 13.0f;
                p.playerBounceForce = 16.5f;
                p.playerSuperBounceForce = 24f;
            }
        }

        // 3. [Plat_2_Turn]: 동쪽 외곽 보루 착지대 (X: 16.0, Y: 1.2, Z: 11.5)
        // Plat_1 -> Plat_2 가속 발판 착지 후, 일반 점프로 다음 목표 발판(Plat_3)에 여유 있게 도달할 수 있는 간격 보장
        var plat2 = FindPlatformByKeyword("Plat_2");
        if (plat2 != null)
        {
            plat2.SetActive(true);
            plat2.transform.position = new Vector3(16.0f, 1.2f, 11.5f);
            plat2.transform.localScale = new Vector3(4.2f, 0.8f, 4.6f);
            var p = EnsurePuzzleComponent(plat2);
            if (p != null)
            {
                p.playerBounceForce = 15f;
                p.playerSuperBounceForce = 24f;
            }
        }

        // =========================================================================
        // [Zone 2: 수직 고공 성벽 점프 퍼즐 (Z: 17.0 -> 31.0)]
        // =========================================================================

        // 4. [Plat_3_LongJump_Gap]: 고공 성벽 앞 도약 발판 (X: 14.5, Y: 1.5, Z: 17.0)
        // 앞쪽의 Plat_4_HighWall이 +4.6m 높은 곳에 솟아 있어 일반 점프(2.35m + 렛지 1.55m = 3.9m)로는 절대 도달 불가 -> [카드 2 필수: 슬라임 도약(Jump)]!
        var plat3 = FindPlatformByKeyword("Plat_3");
        if (plat3 != null)
        {
            plat3.SetActive(true);
            plat3.transform.position = new Vector3(14.8f, 1.5f, 17.5f);
            plat3.transform.localScale = new Vector3(2.8f, 0.8f, 2.8f);
            var p = EnsurePuzzleComponent(plat3);
            if (p != null)
            {
                p.playerBounceForce = 16.5f;
                p.playerSuperBounceForce = 24.0f;
            }
        }

        // 5. [Plat_4_HighWall]: 높은 공중 석탑 요새 (X: 17.5, Y: 6.0, Z: 23.5)
        var plat4 = FindPlatformByKeyword("Plat_4");
        if (plat4 != null)
        {
            plat4.SetActive(true);
            plat4.transform.position = new Vector3(18.0f, 6.2f, 24.2f);
            plat4.transform.localScale = new Vector3(3.2f, 1.0f, 3.2f);
            var p = EnsurePuzzleComponent(plat4);
            if (p != null)
            {
                p.playerBounceForce = 15f;
                p.playerSuperBounceForce = 24f;
            }
        }

        // 6. [S1_Hub]: 중간 세이브 체크포인트 광장 (X: 12.0, Y: 6.8, Z: 31.0)
        // 구버전 잔류 몬스터(S1_Hub_Guard, S1_Turn_Guard)는 스케일 왜곡·초반 동선 방해를 막기 위해 정리하고,
        // 1스테이지 순찰 몬스터 1마리는 S1_A3 위(S1_A3_Mob_X)에 스케일 (1,1,1)로 배치합니다.
        var hub = FindPlatformByKeyword("S1_Hub");
        if (hub != null)
        {
            hub.SetActive(true);
            hub.transform.position = new Vector3(12.0f, 6.8f, 31.0f);
            hub.transform.localScale = new Vector3(4.8f, 1.0f, 4.8f);
            EnsurePuzzleComponent(hub);
            var guard = hub.transform.Find("S1_Hub_Guard");
            if (guard != null)
            {
                if (Application.isPlaying) Destroy(guard.gameObject);
                else DestroyImmediate(guard.gameObject);
            }
        }

        string[] stage1MobNames = { "S1_Hub_Guard", "S1_Turn_Guard" };
        foreach (var mobName in stage1MobNames)
        {
            var mobObj = FindPlatformByKeyword(mobName);
            while (mobObj != null)
            {
                if (Application.isPlaying)
                {
                    mobObj.SetActive(false);
                    Destroy(mobObj);
                    break;
                }
                DestroyImmediate(mobObj);
                mobObj = FindPlatformByKeyword(mobName);
            }
        }

        // =========================================================================
        // [Zone 3: 화염·가시 복합 함정 돌파 & 고층 심연 도약 퍼즐 (Z: 36.5 -> 53.5)]
        // =========================================================================

        // 7. [S1_A3]: 중앙 가시 함정 발판 (X: 17.5, Y: 8.5, Z: 48.0)
        var a3 = FindPlatformByKeyword("S1_A3");
        if (a3 != null && !a3.name.Contains("Spikes") && !a3.name.Contains("A3b"))
        {
            a3.SetActive(true);
            a3.transform.position = new Vector3(17.5f, 8.5f, 48.0f);
            a3.transform.localScale = new Vector3(3.0f, 0.8f, 3.4f);
            EnsurePuzzleComponent(a3);
        }

        // 8. [S1_A3b]: 사다리 타워 진입 전 도약 발판 (X: 18.5, Y: 9.1, Z: 53.5)
        // 여기서 S1_A4(Y: 14.0, Z: 60.5)까지 높이차 +4.9m의 거대 단차 -> [카드 3 필수: 드래곤 슈퍼바운스(SuperBounce)]!
        var a3b = FindPlatformByKeyword("S1_A3b");
        if (a3b != null)
        {
            a3b.SetActive(true);
            a3b.transform.position = new Vector3(18.5f, 9.1f, 53.5f);
            a3b.transform.localScale = new Vector3(2.4f, 0.8f, 2.4f);
            var p = EnsurePuzzleComponent(a3b);
            if (p != null)
            {
                p.playerBounceForce = 17.0f;
                p.playerSuperBounceForce = 24.0f;
            }
        }

        // =========================================================================
        // [Zone 4: 사다리 석탑 등반 구역 — 사다리 및 기둥 주변 블록 설치 제한 (Z: 60.5)]
        // =========================================================================

        // 9. [S1_A4]: 사다리 하단 진입 발판 (X: 20.0, Y: 14.0, Z: 60.5) — 사다리 이용 구역 (블록 설치 금지)
        var a4 = FindPlatformByKeyword("S1_A4");
        if (a4 != null)
        {
            a4.SetActive(true);
            a4.transform.position = new Vector3(20.0f, 14.0f, 60.5f);
            a4.transform.localScale = new Vector3(3.2f, 0.8f, 2.8f);
            EnsurePuzzleComponent(a4);
        }

        // 10. [S1_Pillar & S1_Ladder]: 사다리 석탑 타워 (X: 24.0, Y: 19.0, Z: 60.5) — 사다리 설치 기둥 (블록 설치 금지)
        var pillar = FindPlatformByKeyword("S1_Pillar");
        if (pillar != null)
        {
            pillar.SetActive(true);
            pillar.transform.position = new Vector3(24.0f, 19.0f, 60.5f);
            var hp = pillar.GetComponent<HPillar>();
            if (hp != null)
            {
                hp.width = 3.0f;
                hp.height = 9.0f;
            }
        }
        var ladder = FindPlatformByKeyword("S1_Ladder");
        if (ladder != null)
        {
            ladder.SetActive(true);
            ladder.transform.position = new Vector3(22.5f, 14.2f, 60.5f);
            ladder.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
            var hl = ladder.GetComponent<HLadder>();
            if (hl != null) hl.height = 5.0f;
        }

        // =========================================================================
        // [Zone 5: 피날레 공중 가시 다리 & 골인 제단 (Z: 67.0 -> 73.5)]
        // =========================================================================

        // 11. [S1_A5]: 최종 가시 다리 발판 (X: 25.0, Y: 19.6, Z: 67.0)
        var a5 = FindPlatformByKeyword("S1_A5");
        if (a5 != null && !a5.name.Contains("Spikes"))
        {
            a5.SetActive(true);
            a5.transform.position = new Vector3(25.0f, 19.6f, 67.0f);
            a5.transform.localScale = new Vector3(2.8f, 0.8f, 3.6f);
            EnsurePuzzleComponent(a5);
        }

        // 12. [Plat_5_Goal]: 최종 골인 제단 (X: 25.0, Y: 20.4, Z: 73.5)
        var plat5 = FindPlatformByKeyword("Plat_5");
        if (plat5 != null)
        {
            plat5.SetActive(true);
            plat5.transform.position = new Vector3(25.0f, 20.4f, 73.5f);
            plat5.transform.localScale = new Vector3(5.0f, 1.0f, 5.0f);
            EnsurePuzzleComponent(plat5);

            var goalComp = plat5.GetComponentInChildren<HJumpMapGoal>();
            if (goalComp != null && plat5.transform.Find("GoalDoor_Finish") == null)
            {
                goalComp.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            }
        }
    }

    private void AlignMarkersAndHazards()
    {
        // 시작 마커
        var startMarker = FindPlatformByKeyword("Marker_Stage1_Start");
        if (startMarker != null)
        {
            startMarker.SetActive(true);
            startMarker.transform.position = new Vector3(0f, 0.55f, 0f);
        }

        // 체크포인트 마커 (S1_Hub 상단)
        var cpMarker = FindPlatformByKeyword("Marker_Stage1_Checkpoint");
        if (cpMarker != null)
        {
            cpMarker.SetActive(true);
            cpMarker.transform.position = new Vector3(12.0f, 7.35f, 31.0f);
        }

        // 골 마커 (Plat_5_Goal 상단)
        var goalMarker = FindPlatformByKeyword("Marker_Stage1_Goal");
        if (goalMarker != null)
        {
            goalMarker.SetActive(true);
            goalMarker.transform.position = new Vector3(25.0f, 21.05f, 74.0f);
        }

        // 낙하 판정 바닥 (용암 표면 y=-3.5 아래 보이지 않는 y=-6.0 깊이에 배치)
        var spikeFloor = FindPlatformByKeyword("S1_SpikeFloor");
        if (spikeFloor != null)
        {
            spikeFloor.SetActive(true);
            spikeFloor.transform.position = new Vector3(10.25f, -6.0f, 34.25f);
        }

        // 화염 트랩 발판 (Zone 3 첫 관문)
        var firePlat = FindPlatformByKeyword("S1_A1_Fire");
        if (firePlat != null)
        {
            firePlat.SetActive(true);
            firePlat.transform.position = new Vector3(13.5f, 7.2f, 36.5f);
            EnsurePuzzleComponent(firePlat);
        }

        // S1_A1_Fire와 겹쳐 블록 설치 오류 및 비정상 돌출을 유발하던 레거시 중복 큐브 완전 제거
        var a1 = FindPlatformByKeyword("S1_A1");
        if (a1 != null && a1 != firePlat && a1.name == "S1_A1")
        {
            if (Application.isPlaying)
                Destroy(a1);
            else
                DestroyImmediate(a1);
        }

        // 석재 징검다리 발판 (구 빙판 블록 — 이질적인 하늘색을 제거하고 통일된 던전 석재 발판으로 구성)
        var icePlat = FindPlatformByKeyword("S1_A2_Ice");
        if (icePlat != null)
        {
            icePlat.SetActive(true);
            icePlat.transform.position = new Vector3(15.5f, 7.8f, 42.0f);
            EnsurePuzzleComponent(icePlat);
        }

        // 중앙 가시 트랩 (S1_A3 상단)
        var a3Spikes = FindPlatformByKeyword("S1_A3_Spikes");
        if (a3Spikes != null)
        {
            a3Spikes.SetActive(true);
            a3Spikes.transform.position = new Vector3(17.5f, 8.9f, 48.0f);
        }

        // 피날레 가시 트랩 (S1_A5 상단)
        var a5Spikes = FindPlatformByKeyword("S1_A5_Spikes");
        if (a5Spikes != null)
        {
            a5Spikes.SetActive(true);
            a5Spikes.transform.position = new Vector3(25.0f, 20.0f, 67.0f);
        }

        AlignStage1PatrolMob();
    }

    private void AlignStage1PatrolMob()
    {
        GameObject mobObj = FindPlatformByKeyword("S1_A3_Mob_X");
        if (mobObj == null)
        {
            mobObj = new GameObject("S1_A3_Mob_X");
            mobObj.transform.SetParent(transform, false);
        }
        else if (mobObj.transform.parent != transform)
        {
            mobObj.transform.SetParent(transform, true);
        }

        mobObj.SetActive(true);
        mobObj.transform.SetPositionAndRotation(new Vector3(17.5f, 8.95f, 48.35f), Quaternion.identity);
        mobObj.transform.localScale = Vector3.one;

        var mob = mobObj.GetComponent<HPatrolMob>();
        if (mob == null) mob = mobObj.AddComponent<HPatrolMob>();
        mob.patrolRange = 0.9f;
        mob.patrolSpeed = 1.1f;
        mob.contactRadius = 0.65f;
        mob.stompBounce = 13.0f;
        if (mob.solidMaterial == null || mob.solidMaterial.name.Contains("M_DungeonBrickPlatform"))
            mob.solidMaterial = Resources.Load<Material>("Materials/M_DungeonAltar");
        if (mob.beamMaterial == null)
            mob.beamMaterial = Resources.Load<Material>("Materials/M_TrapFireAdditive")
                ?? Resources.Load<Material>("Materials/MT_FootDustParticle");

        if (Application.isPlaying)
        {
            mob.ResetObject();
        }
    }

    /// <summary>
    /// 이름에 키워드가 포함된 오브젝트를 씬 전체에서 안전하게 탐색
    /// </summary>
    private GameObject FindPlatformByKeyword(string keyword)
    {
        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (var t in allTransforms)
        {
            if (t.gameObject.scene.isLoaded && t.gameObject.name == keyword)
            {
                return t.gameObject;
            }
        }
        foreach (var t in allTransforms)
        {
            if (t.gameObject.scene.isLoaded && t.gameObject.name.Contains(keyword))
            {
                return t.gameObject;
            }
        }
        return null;
    }

    private PuzzleInteractableObject EnsurePuzzleComponent(GameObject target)
    {
        if (target == null) return null;
        var p = target.GetComponent<PuzzleInteractableObject>();
        if (p == null) p = target.AddComponent<PuzzleInteractableObject>();
        if (p != null)
        {
            p.startWithTrait = false;
            p.normalColor = Color.white;
            p.SyncBaseTransformToCurrent();
        }

        var rend = target.GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            if (platformMaterial != null)
                rend.sharedMaterial = platformMaterial;
            rend.SetPropertyBlock(null);
        }

        return p;
    }
}
