#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class SetupJumpMapGameScene
{
    [MenuItem("BasicSample/Setup Jump Map GameScene")]
    public static void Setup()
    {
        Debug.Log("[SetupJumpMapGameScene] Starting setup...");

        string scenePath = "Assets/Scenes/4_GameScene.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // 기본 폰트 에셋 로드
        TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/0_Common/1_LocalBundles/Fonts/NotoSansKR-Medium SDF.asset");

        // 1. 캔버스 및 CanvasScaler를 표준 1920 x 1080 (Match 0.5)으로 설정
        // 1920x1080은 PC 화면비(16:9, 16:10) 및 모바일 전반에서 UI가 화면 중앙에 가장 안정적으로 꽉 차는 표준 해상도입니다.
        var canvasObj = GameObject.Find("Canvas");
        if (canvasObj != null)
        {
            var canvas = canvasObj.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            var scaler = canvasObj.GetComponent<CanvasScaler>();
            if (scaler == null)
                scaler = canvasObj.AddComponent<CanvasScaler>();

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Debug.Log("[SetupJumpMapGameScene] Configured Canvas to ScreenSpaceOverlay, 1920x1080 (Match 0.5)");
        }

        // 2. UIRoot 및 SafeAreaPanel RectTransform 정상화 (화면 전체 스트레치)
        var uiRootObj = GameObject.Find("Canvas/UIRoot");
        if (uiRootObj != null)
        {
            var r = uiRootObj.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
        }

        var safeAreaObj = GameObject.Find("Canvas/UIRoot/SafeAreaPanel");
        if (safeAreaObj != null)
        {
            var r = safeAreaObj.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);

            // SafeArea 컴포넌트가 PC 에디터에서 좌하단으로 찌그러뜨리지 않도록 비활성화
            var safeAreaComp = safeAreaObj.GetComponent<Crystal.SafeArea>();
            if (safeAreaComp != null)
            {
                safeAreaComp.enabled = false;
            }
        }

        // NormalField 슬롯들도 전체화면 스트레치 보장
        for (int i = 0; i <= 2; i++)
        {
            string fieldName = (i == 2) ? "FrontField" : $"NormalField {i}";
            var fieldObj = GameObject.Find($"Canvas/UIRoot/SafeAreaPanel/{fieldName}");
            if (fieldObj != null)
            {
                var r = fieldObj.GetComponent<RectTransform>();
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = Vector2.zero;
                r.offsetMax = Vector2.zero;
                r.pivot = new Vector2(0.5f, 0.5f);
            }
        }

        // 3. 임시 발판 프리팹 확인/생성
        string gimmickDir = "Assets/0_Common/1_LocalBundles/Prefabs/Gimmicks";
        if (!AssetDatabase.IsValidFolder(gimmickDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/0_Common/1_LocalBundles/Prefabs"))
                AssetDatabase.CreateFolder("Assets/0_Common/1_LocalBundles", "Prefabs");
            AssetDatabase.CreateFolder("Assets/0_Common/1_LocalBundles/Prefabs", "Gimmicks");
        }

        string tempPlatPrefabPath = $"{gimmickDir}/PF_TempPlatform.prefab";
        GameObject tempPlatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(tempPlatPrefabPath);
        if (tempPlatPrefab == null)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "PF_TempPlatform";
            cube.transform.localScale = new Vector3(3.0f, 0.5f, 3.0f);
            cube.AddComponent<HTempPlatform>();

            string matPath = $"{gimmickDir}/M_TempPlatform.mat";
            Material platMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (platMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                platMat = new Material(s);
                platMat.color = new Color(0.2f, 0.85f, 1.0f, 0.9f);
                AssetDatabase.CreateAsset(platMat, matPath);
            }
            var rend = cube.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = platMat;

            tempPlatPrefab = PrefabUtility.SaveAsPrefabAsset(cube, tempPlatPrefabPath);
            Object.DestroyImmediate(cube);
        }

        // 4. UI_DraftChoiceCard 프리팹 (5장 카드에 최적화된 개별 카드) 생성/갱신
        string draftCardPrefabPath = "Assets/0_Common/1_LocalBundles/Prefabs/UI/Popup/UI_DraftChoiceCard.prefab";
        string choiceCardOriginalPath = "Assets/0_Common/1_LocalBundles/Prefabs/UI/Popup/UI_ChoiceCard.prefab";
        GameObject choiceCardOrig = AssetDatabase.LoadAssetAtPath<GameObject>(choiceCardOriginalPath);

        GameObject draftCardPrefab = null;
        if (choiceCardOrig != null)
        {
            GameObject cardInst = Object.Instantiate(choiceCardOrig);
            cardInst.name = "UI_DraftChoiceCard";
            var cardRect = cardInst.GetComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(250f, 380f); // 1920x1080 비율에 맞춤

            var le = cardInst.GetComponent<LayoutElement>();
            if (le == null) le = cardInst.AddComponent<LayoutElement>();
            le.preferredWidth = 250f;
            le.preferredHeight = 380f;

            foreach (var tmp in cardInst.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (fontAsset != null) tmp.font = fontAsset;
                if (tmp.name.Contains("Title"))
                {
                    tmp.fontSize = 24f;
                    tmp.fontStyle = FontStyles.Bold;
                }
                else if (tmp.name.Contains("Desc"))
                {
                    tmp.fontSize = 17f;
                }
            }

            draftCardPrefab = PrefabUtility.SaveAsPrefabAsset(cardInst, draftCardPrefabPath);
            Object.DestroyImmediate(cardInst);
            Debug.Log($"[SetupJumpMapGameScene] Updated {draftCardPrefabPath}");
        }

        // 5. UI_PopupCardDraft 프리팹 (화면 중앙에 완벽 배치되는 5장 선택 팝업) 생성/갱신
        string popupDraftPrefabPath = "Assets/0_Common/1_LocalBundles/Prefabs/UI/Popup/UI_PopupCardDraft.prefab";
        string choicePopupOrigPath = "Assets/0_Common/1_LocalBundles/Prefabs/UI/Popup/UI_PopupChoice.prefab";
        GameObject choicePopupOrig = AssetDatabase.LoadAssetAtPath<GameObject>(choicePopupOrigPath);

        GameObject popupDraftPrefab = null;
        if (choicePopupOrig != null)
        {
            GameObject draftInst = Object.Instantiate(choicePopupOrig);
            draftInst.name = "UI_PopupCardDraft";

            // 루트 RectTransform: 전체 화면 스트레치 (배경 Dim)
            var rootRect = draftInst.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootRect.pivot = new Vector2(0.5f, 0.5f);

            var oldComp = draftInst.GetComponent<UIPopupChoice>();
            var soOld = new SerializedObject(oldComp);

            var titleText = soOld.FindProperty("_titleText").objectReferenceValue as TextMeshProUGUI;
            var cardRoot = soOld.FindProperty("_cardRoot").objectReferenceValue as Transform;
            var confirmBtn = soOld.FindProperty("_confirmButton").objectReferenceValue as Button;
            var confirmLabel = soOld.FindProperty("_confirmLabelText").objectReferenceValue as TextMeshProUGUI;

            // 메인 윈도우 "Panel"을 화면 중앙에 1440 x 680 크기로 완벽 정렬!
            Transform panel = draftInst.transform.Find("Panel");
            if (panel != null)
            {
                var pRect = panel.GetComponent<RectTransform>();
                pRect.anchorMin = new Vector2(0.5f, 0.5f);
                pRect.anchorMax = new Vector2(0.5f, 0.5f);
                pRect.pivot = new Vector2(0.5f, 0.5f);
                pRect.anchoredPosition = Vector2.zero;
                pRect.sizeDelta = new Vector2(1440f, 680f);
            }

            // 카드 영역 CardLayout 설정
            if (cardRoot != null)
            {
                var cRect = cardRoot.GetComponent<RectTransform>();
                cRect.anchorMin = new Vector2(0.5f, 0.5f);
                cRect.anchorMax = new Vector2(0.5f, 0.5f);
                cRect.pivot = new Vector2(0.5f, 0.5f);
                cRect.anchoredPosition = new Vector2(0f, 15f);
                cRect.sizeDelta = new Vector2(1380f, 420f);

                var hlg = cardRoot.GetComponent<HorizontalLayoutGroup>();
                if (hlg == null) hlg = cardRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 20f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }

            // 스킵/리롤 버튼 숨김
            var skipBtnProp = soOld.FindProperty("_skipButton").objectReferenceValue as Button;
            if (skipBtnProp != null) skipBtnProp.gameObject.SetActive(false);
            var rerollBtnProp = soOld.FindProperty("_rerollButton").objectReferenceValue as Button;
            if (rerollBtnProp != null) rerollBtnProp.gameObject.SetActive(false);

            // 헤더 폰트 및 위치
            if (titleText != null)
            {
                if (fontAsset != null) titleText.font = fontAsset;
                titleText.fontSize = 38f;
                titleText.fontStyle = FontStyles.Bold;
            }

            // 카운트 텍스트 생성 또는 갱신
            TextMeshProUGUI countText = null;
            Transform existingCount = panel != null ? panel.Find("Count_TMP") : null;
            if (existingCount != null)
            {
                countText = existingCount.GetComponent<TextMeshProUGUI>();
            }
            else if (titleText != null && panel != null)
            {
                GameObject countObj = new GameObject("Count_TMP", typeof(RectTransform), typeof(TextMeshProUGUI));
                countObj.transform.SetParent(panel, false);
                var cntRect = countObj.GetComponent<RectTransform>();
                cntRect.anchorMin = new Vector2(0.5f, 1f);
                cntRect.anchorMax = new Vector2(0.5f, 1f);
                cntRect.pivot = new Vector2(0.5f, 1f);
                cntRect.anchoredPosition = new Vector2(0f, -65f);
                cntRect.sizeDelta = new Vector2(400f, 35f);

                countText = countObj.GetComponent<TextMeshProUGUI>();
                if (fontAsset != null) countText.font = fontAsset;
                countText.fontSize = 24f;
                countText.alignment = TextAlignmentOptions.Center;
                countText.color = new Color(1f, 0.85f, 0.3f);
                countText.text = "선택 현황: 0 / 3";
            }

            // 하단 확인 버튼
            if (confirmBtn != null)
            {
                var bRect = confirmBtn.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(0.5f, 0f);
                bRect.anchorMax = new Vector2(0.5f, 0f);
                bRect.pivot = new Vector2(0.5f, 0f);
                bRect.anchoredPosition = new Vector2(0f, 25f);
                bRect.sizeDelta = new Vector2(300f, 65f);
            }
            if (confirmLabel != null)
            {
                if (fontAsset != null) confirmLabel.font = fontAsset;
                confirmLabel.fontSize = 26f;
                confirmLabel.fontStyle = FontStyles.Bold;
                confirmLabel.text = "선택 완료";
            }

            Object.DestroyImmediate(oldComp, true);

            var newDraftComp = draftInst.AddComponent<UIPopupCardDraft>();
            var soNew = new SerializedObject(newDraftComp);
            soNew.FindProperty("_titleText").objectReferenceValue = titleText;
            soNew.FindProperty("_countText").objectReferenceValue = countText;
            soNew.FindProperty("_cardRoot").objectReferenceValue = cardRoot;
            soNew.FindProperty("_cardPrefab").objectReferenceValue = (draftCardPrefab ?? choiceCardOrig).GetComponent<UIChoiceCard>();
            soNew.FindProperty("_confirmButton").objectReferenceValue = confirmBtn;
            soNew.FindProperty("_confirmLabelText").objectReferenceValue = confirmLabel;
            soNew.FindProperty("_customFont").objectReferenceValue = fontAsset;
            soNew.ApplyModifiedPropertiesWithoutUndo();

            popupDraftPrefab = PrefabUtility.SaveAsPrefabAsset(draftInst, popupDraftPrefabPath);
            Object.DestroyImmediate(draftInst);
            Debug.Log($"[SetupJumpMapGameScene] Rebuilt {popupDraftPrefabPath} centered at 1440x680");
        }

        // 6. UIRoot에 UI_PopupCardDraft 등록
        var uiRoot = Object.FindObjectOfType<UIRoot>();
        if (uiRoot != null && popupDraftPrefab != null)
        {
            var soUIRoot = new SerializedObject(uiRoot);
            var draftProp = soUIRoot.FindProperty("_cardDraftPopupPrefab");
            if (draftProp != null)
            {
                draftProp.objectReferenceValue = popupDraftPrefab.GetComponent<UIPopupCardDraft>();
                soUIRoot.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 7. 인게임 카드 인벤토리 HUD UI 생성 (화면 하단 중앙 800 x 130)
        Transform normalField0 = GameObject.Find("Canvas/UIRoot/SafeAreaPanel/NormalField 0")?.transform;
        Transform hudParent = normalField0 != null ? normalField0 : (uiRootObj != null ? uiRootObj.transform : canvasObj.transform);

        UICardInventoryHUD cardHUD = null;
        if (hudParent != null)
        {
            Transform existingHUD = hudParent.Find("CardInventoryHUD");
            if (existingHUD != null)
                Object.DestroyImmediate(existingHUD.gameObject);

            GameObject hudObj = new GameObject("CardInventoryHUD", typeof(RectTransform), typeof(UICardInventoryHUD));
            hudObj.transform.SetParent(hudParent, false);

            var hudRect = hudObj.GetComponent<RectTransform>();
            hudRect.anchorMin = new Vector2(0.5f, 0f);
            hudRect.anchorMax = new Vector2(0.5f, 0f);
            hudRect.pivot = new Vector2(0.5f, 0f);
            hudRect.anchoredPosition = new Vector2(0f, 30f);
            hudRect.sizeDelta = new Vector2(800f, 130f);

            var hLayout = hudObj.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 20f;
            hLayout.childAlignment = TextAnchor.MiddleCenter;
            hLayout.childControlWidth = false;
            hLayout.childControlHeight = false;
            hLayout.childForceExpandWidth = false;
            hLayout.childForceExpandHeight = false;

            cardHUD = hudObj.GetComponent<UICardInventoryHUD>();
            cardHUD.fontAsset = fontAsset;
            cardHUD.cardSize = new Vector2(135f, 180f);
            cardHUD.cardBorderThickness = 4f;
            cardHUD.fanOverlapX = 76f;
            cardHUD.fanArcDropY = 24f;
            cardHUD.centerCardExtraDropY = 12f;
            cardHUD.cardHandBottomMargin = 15f;
            cardHUD.hoverLiftY = 20f;
            cardHUD.hoverScale = 1.15f;
            cardHUD.dragScale = 0.9f;

            var soHUD = new SerializedObject(cardHUD);
            var slotsProp = soHUD.FindProperty("_slots");

            for (int i = 0; i < 3; i++)
            {
                GameObject slotObj = new GameObject($"CardSlot_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotObj.transform.SetParent(hudObj.transform, false);

                var slotRect = slotObj.GetComponent<RectTransform>();
                slotRect.sizeDelta = new Vector2(240f, 115f);

                var slotBg = slotObj.GetComponent<Image>();
                slotBg.color = new Color(0.12f, 0.14f, 0.18f, 0.92f);

                // 프레임
                GameObject frameObj = new GameObject("Frame", typeof(RectTransform), typeof(Image));
                frameObj.transform.SetParent(slotObj.transform, false);
                var frameRect = frameObj.GetComponent<RectTransform>();
                frameRect.anchorMin = Vector2.zero;
                frameRect.anchorMax = Vector2.one;
                frameRect.sizeDelta = Vector2.zero;
                var frameImg = frameObj.GetComponent<Image>();
                frameImg.color = new Color(0.3f, 0.65f, 1.0f);
                frameImg.raycastTarget = false;

                // 카드 이름
                GameObject nameObj = new GameObject("Name_TMP", typeof(RectTransform), typeof(TextMeshProUGUI));
                nameObj.transform.SetParent(slotObj.transform, false);
                var nameRect = nameObj.GetComponent<RectTransform>();
                nameRect.anchorMin = new Vector2(0f, 0.45f);
                nameRect.anchorMax = new Vector2(1f, 1f);
                nameRect.sizeDelta = new Vector2(-12f, -8f);
                nameRect.anchoredPosition = new Vector2(0f, -6f);
                var nameTMP = nameObj.GetComponent<TextMeshProUGUI>();
                if (fontAsset != null) nameTMP.font = fontAsset;
                nameTMP.fontSize = 22f;
                nameTMP.fontStyle = FontStyles.Bold;
                nameTMP.alignment = TextAlignmentOptions.Center;
                nameTMP.text = $"스킬 {i + 1}";

                // 남은 횟수
                GameObject usesObj = new GameObject("Uses_TMP", typeof(RectTransform), typeof(TextMeshProUGUI));
                usesObj.transform.SetParent(slotObj.transform, false);
                var usesRect = usesObj.GetComponent<RectTransform>();
                usesRect.anchorMin = new Vector2(0f, 0f);
                usesRect.anchorMax = new Vector2(1f, 0.45f);
                usesRect.sizeDelta = new Vector2(-12f, -8f);
                usesRect.anchoredPosition = new Vector2(0f, 6f);
                var usesTMP = usesObj.GetComponent<TextMeshProUGUI>();
                if (fontAsset != null) usesTMP.font = fontAsset;
                usesTMP.fontSize = 17f;
                usesTMP.color = new Color(0.85f, 0.85f, 0.85f);
                usesTMP.alignment = TextAlignmentOptions.Center;
                usesTMP.text = "남음: 3/3";

                // 단축키 배지
                GameObject keyObj = new GameObject("Key_TMP", typeof(RectTransform), typeof(TextMeshProUGUI));
                keyObj.transform.SetParent(slotObj.transform, false);
                var keyRect = keyObj.GetComponent<RectTransform>();
                keyRect.anchorMin = new Vector2(0f, 1f);
                keyRect.anchorMax = new Vector2(0f, 1f);
                keyRect.pivot = new Vector2(0f, 1f);
                keyRect.anchoredPosition = new Vector2(6f, -4f);
                keyRect.sizeDelta = new Vector2(36f, 22f);
                var keyTMP = keyObj.GetComponent<TextMeshProUGUI>();
                if (fontAsset != null) keyTMP.font = fontAsset;
                keyTMP.fontSize = 16f;
                keyTMP.fontStyle = FontStyles.Bold;
                keyTMP.color = new Color(1f, 0.85f, 0.2f);
                keyTMP.text = $"[{i + 1}]";

                // 쿨다운 오버레이
                GameObject cdObj = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(Image));
                cdObj.transform.SetParent(slotObj.transform, false);
                var cdRect = cdObj.GetComponent<RectTransform>();
                cdRect.anchorMin = Vector2.zero;
                cdRect.anchorMax = Vector2.one;
                cdRect.sizeDelta = Vector2.zero;
                var cdImg = cdObj.GetComponent<Image>();
                cdImg.color = new Color(0f, 0f, 0f, 0.75f);
                cdImg.type = Image.Type.Filled;
                cdImg.fillMethod = Image.FillMethod.Radial360;
                cdObj.SetActive(false);

                // 쿨다운 텍스트
                GameObject cdTextObj = new GameObject("CooldownText", typeof(RectTransform), typeof(TextMeshProUGUI));
                cdTextObj.transform.SetParent(slotObj.transform, false);
                var cdTextRect = cdTextObj.GetComponent<RectTransform>();
                cdTextRect.anchorMin = Vector2.zero;
                cdTextRect.anchorMax = Vector2.one;
                cdTextRect.sizeDelta = Vector2.zero;
                var cdTMP = cdTextObj.GetComponent<TextMeshProUGUI>();
                if (fontAsset != null) cdTMP.font = fontAsset;
                cdTMP.fontSize = 24f;
                cdTMP.fontStyle = FontStyles.Bold;
                cdTMP.alignment = TextAlignmentOptions.Center;
                cdTMP.color = Color.white;
                cdTextObj.SetActive(false);

                var elem = slotsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("rootObject").objectReferenceValue = slotObj;
                elem.FindPropertyRelative("frameImage").objectReferenceValue = frameImg;
                elem.FindPropertyRelative("nameText").objectReferenceValue = nameTMP;
                elem.FindPropertyRelative("usesText").objectReferenceValue = usesTMP;
                elem.FindPropertyRelative("keyText").objectReferenceValue = keyTMP;
                elem.FindPropertyRelative("cooldownOverlay").objectReferenceValue = cdImg;
                elem.FindPropertyRelative("cooldownText").objectReferenceValue = cdTMP;
                elem.FindPropertyRelative("useButton").objectReferenceValue = slotObj.GetComponent<Button>();
            }

            soHUD.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[SetupJumpMapGameScene] Created CardInventoryHUD at 800x130");
        }

        // 8. 플레이어 및 카메라 설정
        GameObject playerObj = GameObject.Find("HPlayer");
        if (playerObj != null)
        {
            playerObj.transform.position = new Vector3(0f, 1.5f, 0f);
            playerObj.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

            var capCol = playerObj.GetComponent<CapsuleCollider>();
            if (capCol != null) Object.DestroyImmediate(capCol);

            var rootMr = playerObj.GetComponent<MeshRenderer>();
            if (rootMr != null) Object.DestroyImmediate(rootMr);
            var rootMf = playerObj.GetComponent<MeshFilter>();
            if (rootMf != null) Object.DestroyImmediate(rootMf);

            GameObject chPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ch.fbx");
            if (chPrefab != null)
            {
                Transform existingCh = playerObj.transform.Find("ch");
                if (existingCh != null) Object.DestroyImmediate(existingCh.gameObject);

                GameObject chInst = (GameObject)PrefabUtility.InstantiatePrefab(chPrefab, playerObj.transform);
                chInst.name = "ch";
                chInst.transform.localPosition = new Vector3(0f, -1.269f, 0.037f);
                chInst.transform.localRotation = Quaternion.identity;
                chInst.transform.localScale = new Vector3(0.78f, 0.78f, 0.78f);

                foreach (Transform b in chInst.GetComponentsInChildren<Transform>(true))
                {
                    switch (b.name)
                    {
                        case "Shoulder.L": b.localRotation = Quaternion.Euler(0f, 0f, 97.91f) * Quaternion.Euler(0f, 0f, 18f); break;
                        case "UpperArm.L": b.localRotation = Quaternion.Euler(0f, 0f, 9.04f) * Quaternion.Euler(6f, 0f, 44f); break;
                        case "Forearm.L":  b.localRotation = Quaternion.Euler(0f, 0f, 4.05f) * Quaternion.Euler(12f, 0f, 10f); break;
                        case "Shoulder.R": b.localRotation = Quaternion.Euler(0f, 0f, 263.97f) * Quaternion.Euler(0f, 0f, -18f); break;
                        case "UpperArm.R": b.localRotation = Quaternion.Euler(0f, 0f, 350.96f) * Quaternion.Euler(6f, 0f, -44f); break;
                        case "Forearm.R":  b.localRotation = Quaternion.Euler(0f, 0f, 355.95f) * Quaternion.Euler(12f, 0f, -10f); break;
                    }
                }

                var smr = chInst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null)
                {
                    smr.updateWhenOffscreen = true;
                    smr.enabled = false;
                    smr.enabled = true;
                }
            }

            var oldRoot = playerObj.GetComponent<HRoot>();
            if (oldRoot != null && !(oldRoot is HPlatformerPlayer))
                Object.DestroyImmediate(oldRoot);

            var charCtrl = playerObj.GetComponent<CharacterController>();
            if (charCtrl == null)
                charCtrl = playerObj.AddComponent<CharacterController>();
            charCtrl.center = Vector3.zero; // 캐릭터 콜라이더(-1.0 ~ +1.0)에 맞춰 발바닥과 정렬
            charCtrl.radius = 0.5f;
            charCtrl.height = 2.0f;
            charCtrl.minMoveDistance = 0.001f;

            var platformerPlayer = playerObj.GetComponent<HPlatformerPlayer>();
            if (platformerPlayer == null)
                platformerPlayer = playerObj.AddComponent<HPlatformerPlayer>();

            platformerPlayer.moveSpeed = 8.5f;
            platformerPlayer.groundAcceleration = 32.0f;
            platformerPlayer.groundDeceleration = 18.0f;
            platformerPlayer.groundBrakeDeceleration = 46.0f;
            platformerPlayer.airControl = 0.85f;
            platformerPlayer.airAcceleration = 16.0f;
            platformerPlayer.airDeceleration = 2.0f;
            platformerPlayer.standingJumpBoost = 0.75f;
            platformerPlayer.jumpHeight = 2.4f;
            platformerPlayer.gravity = -22.0f;
            platformerPlayer.fallThresholdY = -12.0f;
            platformerPlayer.spawnPosition = new Vector3(0f, 1.5f, 0f);
            platformerPlayer.tempPlatformPrefab = tempPlatPrefab;
        }

        GameObject camObj = GameObject.Find("HCam");
        if (camObj != null)
        {
            var oldCamCtrl = camObj.GetComponent<HCameraCtrl>();
            if (oldCamCtrl != null) Object.DestroyImmediate(oldCamCtrl);

            var qCam = camObj.GetComponent<HQuarterViewCamera>();
            if (qCam == null)
                qCam = camObj.AddComponent<HQuarterViewCamera>();

            qCam.targetTransform = playerObj != null ? playerObj.transform : null;
            qCam.pitchAngle = 40.0f;
            qCam.yawAngle = 45.0f;
            qCam.distance = 18.0f;
            qCam.heightOffset = 1.2f;
            qCam.followSpeed = 0.12f;
            qCam.SnapToTarget();
        }

        // 9. GameScene 싱글톤 설정 (인스펙터 폰트, 문구, 카드 풀 기본값 할당)
        var gameScene = Object.FindObjectOfType<GameScene>();
        if (gameScene != null)
        {
            var soGS = new SerializedObject(gameScene);

            // 폰트 필드
            var fontProp = soGS.FindProperty("fontAsset");
            if (fontProp != null && fontAsset != null)
                fontProp.objectReferenceValue = fontAsset;

            // HUD & Player 연결
            var hudProp = soGS.FindProperty("cardInventoryHUD");
            if (hudProp != null && cardHUD != null)
                hudProp.objectReferenceValue = cardHUD;

            var playerProp = soGS.FindProperty("playerController");
            if (playerProp != null && playerObj != null)
                playerProp.objectReferenceValue = playerObj.GetComponent<HPlatformerPlayer>();

            // 스테이지 데이터베이스 자동 바인딩
            var dbProp = soGS.FindProperty("stageDatabase");
            if (dbProp != null && dbProp.objectReferenceValue == null)
            {
                dbProp.objectReferenceValue = JumpMapStageDatabase.LoadOrCreateDatabase();
            }

            // 문구 기본값
            soGS.FindProperty("draftTitle").stringValue = "카드 패 선택 (3장 선택)";
            soGS.FindProperty("draftGuideText").stringValue = "점프맵을 돌파하기 위해 사용할 카드 3장을 고르세요.";
            soGS.FindProperty("draftConfirmLabel").stringValue = "선택 완료";
            soGS.FindProperty("requiredPickCount").intValue = 3;

            soGS.FindProperty("clearTitle").stringValue = "점프맵 클리어!";
            soGS.FindProperty("clearSummary").stringValue = "카드 능력을 활용하여 점프맵을 성공적으로 완주했습니다!";
            soGS.FindProperty("clearRetryLabel").stringValue = "다시 도전";
            soGS.FindProperty("clearLobbyLabel").stringValue = "로비로 이동";

            soGS.ApplyModifiedPropertiesWithoutUndo();

            // 카드 풀 초기화
            if (gameScene.cardPool == null || gameScene.cardPool.Count == 0)
            {
                gameScene.cardPool = CardData.GetDefaultCardPool();
                EditorUtility.SetDirty(gameScene);
            }

            Debug.Log("[SetupJumpMapGameScene] Fully configured GameScene with inspector text & font fields");
        }

        // 10. 점프 코스 확인/보장
        GameObject envObj = GameObject.Find("Environment");
        if (envObj != null && envObj.transform.childCount == 0)
        {
            string platMatPath = "Assets/0_Common/1_LocalBundles/Materials/MT_JumpPlatform.mat";
            Material platMat = AssetDatabase.LoadAssetAtPath<Material>(platMatPath);
            string goalMatPath = "Assets/0_Common/1_LocalBundles/Materials/MT_GoalPlatform.mat";
            Material goalMat = AssetDatabase.LoadAssetAtPath<Material>(goalMatPath);

            CreatePlatform(envObj.transform, "Plat_0_Start", new Vector3(0f, 0f, 0f), new Vector3(6f, 1f, 6f), platMat);
            CreatePlatform(envObj.transform, "Plat_1_Basic", new Vector3(4f, 1.2f, 4f), new Vector3(3.5f, 0.8f, 3.5f), platMat);
            CreatePlatform(envObj.transform, "Plat_2_Turn", new Vector3(8.5f, 2.4f, 8.5f), new Vector3(3.5f, 0.8f, 3.5f), platMat);
            CreatePlatform(envObj.transform, "Plat_3_LongJump_Gap", new Vector3(17f, 3.2f, 17f), new Vector3(4.5f, 0.8f, 4.5f), platMat);
            CreatePlatform(envObj.transform, "Plat_4_HighWall", new Vector3(22f, 7.5f, 22f), new Vector3(3.5f, 0.8f, 3.5f), platMat);

            GameObject goalPlat = CreatePlatform(envObj.transform, "Plat_5_Goal", new Vector3(29f, 8.5f, 29f), new Vector3(6f, 1f, 6f), goalMat);

            GameObject goalTrigger = new GameObject("GoalTrigger", typeof(BoxCollider), typeof(HJumpMapGoal));
            goalTrigger.transform.SetParent(goalPlat.transform, false);
            goalTrigger.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var col = goalTrigger.GetComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(5.5f, 2.5f, 5.5f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 새로 작성한 모든 스크립트를 한 전용 폴더(JumpMapCardSystem)로 정리
        OrganizeScripts();

        Debug.Log("[SetupJumpMapGameScene] Setup completed successfully!");
    }

    [MenuItem("BasicSample/Organize Scripts to Single Folder")]
    public static void OrganizeScripts()
    {
        string targetFolder = "Assets/0_Common/1_LocalBundles/Scripts/JumpMapCardSystem";
        if (!AssetDatabase.IsValidFolder(targetFolder))
        {
            AssetDatabase.CreateFolder("Assets/0_Common/1_LocalBundles/Scripts", "JumpMapCardSystem");
        }

        string[] scriptsToMove = new string[]
        {
            "Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/Card/CardData.cs",
            "Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/Card/UIPopupCardDraft.cs",
            "Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/Card/UICardInventoryHUD.cs",
            "Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/Camera/HQuarterViewCamera.cs",
            "Assets/0_Common/1_LocalBundles/Scripts/Players/HPlatformerPlayer.cs",
            "Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/Gimmick/HTempPlatform.cs",
            "Assets/0_Common/1_LocalBundles/Scripts/4_GameScene/Gimmick/HJumpMapGoal.cs"
        };

        foreach (var oldPath in scriptsToMove)
        {
            if (File.Exists(oldPath))
            {
                string fileName = Path.GetFileName(oldPath);
                string newPath = $"{targetFolder}/{fileName}";
                string result = AssetDatabase.MoveAsset(oldPath, newPath);
                if (string.IsNullOrEmpty(result))
                {
                    Debug.Log($"[OrganizeScripts] Moved {fileName} -> {newPath}");
                }
                else
                {
                    Debug.LogWarning($"[OrganizeScripts] Could not move {fileName}: {result}");
                }
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[OrganizeScripts] All custom scripts have been organized to: " + targetFolder);
    }

    private static GameObject CreatePlatform(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject plat = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plat.name = name;
        plat.transform.SetParent(parent, false);
        plat.transform.position = pos;
        plat.transform.localScale = size;
        var rend = plat.GetComponent<Renderer>();
        if (rend != null && mat != null)
            rend.sharedMaterial = mat;
        return plat;
    }
}
#endif
