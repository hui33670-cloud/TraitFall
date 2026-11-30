using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 닉네임 입력 모달. 게임 시작 및 환경 설정에서 닉네임 변경 시 사용됩니다.
/// 입력한 이름은 HClearRecordBoard.TrySetNickName으로 검증·저장되며,
/// 한글/영문/숫자 및 백스페이스 편집이 완벽하게 지원됩니다.
/// </summary>
public class HNicknameModal : MonoBehaviour
{
    private static HNicknameModal _instance;
    public static bool IsOpen => _instance != null && _instance._root != null && _instance._root.activeSelf;

    /// <summary>외부(무응답 자동 타이틀 복귀 등)에서 콜백 실행 없이 모달을 즉시 닫습니다.</summary>
    public static void ForceClose()
    {
        if (_instance == null) return;
        _instance._onDone = null;
        if (_instance._root != null && _instance._root.activeSelf)
            _instance._root.SetActive(false);
    }

    private GameObject _root;
    private TMP_InputField _inputField;
    private TextMeshProUGUI _errorText;
    private TMP_FontAsset _fontAsset;
    private Action _onDone;

    private GameObject _btnCloseX;
    private GameObject _btnSkip;
    private GameObject _btnCancel;

    /// <param name="isRequired">true면 기본 이름 건너뛰기 버튼을 제공하고, false면 취소 버튼을 제공합니다.</param>
    /// <param name="onDone">모달에서 확인 또는 진행을 완료했을 때 호출됩니다.</param>
    public static void Show(bool isRequired, Action onDone = null)
    {
        if (_instance == null)
        {
            var go = new GameObject("[HNicknameModal]");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<HNicknameModal>();
        }

        if (_instance._root == null)
        {
            _instance.Build(isRequired);
        }
        else
        {
            _instance.UpdateButtons(isRequired);
        }

        _instance._onDone = onDone;
        _instance._inputField.text = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : string.Empty;
        _instance._errorText.text = string.Empty;
        _instance._root.SetActive(true);
        _instance._inputField.ActivateInputField();
        _instance._inputField.Select();
    }

    private void UpdateButtons(bool isRequired)
    {
        if (_btnCloseX != null) _btnCloseX.SetActive(!isRequired);
        if (_btnSkip != null) _btnSkip.SetActive(isRequired);
        if (_btnCancel != null) _btnCancel.SetActive(!isRequired);
    }

    private void Submit()
    {
        string raw = _inputField != null ? _inputField.text : string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            if (HClearRecordBoard.HasNickName)
            {
                raw = HClearRecordBoard.NickName;
            }
            else
            {
                if (_errorText != null) _errorText.text = $"닉네임은 {HClearRecordBoard.MinNickNameLength}자 이상 입력해주세요.";
                if (_inputField != null) _inputField.ActivateInputField();
                return;
            }
        }

        if (!HClearRecordBoard.TrySetNickName(raw, out string error))
        {
            if (_errorText != null) _errorText.text = error;
            if (_inputField != null) _inputField.ActivateInputField();
            return;
        }

        // 토마스가 지휘관의 이름을 언급하며 환영하는 메시지 출력
        string registeredName = HClearRecordBoard.NickName;
        HRenewGuideDialogue.Show($"{registeredName} 님, 제 목소리가 들리십니까. 앞으로 잘 부탁드립니다.", 3.5f, false, "수습 기사 토마스", "Vo_Guide_Welcome");

        CloseModal(invokeCallback: true);
    }

    private void Cancel()
    {
        // 취소 또는 X 버튼: 모달만 닫고 이전 화면(타이틀 등)에 머무름
        CloseModal(invokeCallback: false);
    }

    private void SkipWithDefault()
    {
        // 기본 이름이 이미 랭킹에 존재하면 통과시키지 않고 새 이름을 입력하도록 안내
        if (!HClearRecordBoard.TrySetNickName(HClearRecordBoard.DefaultNickName, out string error))
        {
            if (_errorText != null)
            {
                _errorText.text = string.IsNullOrEmpty(error)
                    ? "이미 존재하는 닉네임입니다. 다른 이름을 입력해주세요."
                    : $"기본 이름('{HClearRecordBoard.DefaultNickName}')이 {error} 새 이름을 입력해주세요.";
            }
            if (_inputField != null) _inputField.ActivateInputField();
            return;
        }

        string defaultName = HClearRecordBoard.NickName;
        HRenewGuideDialogue.Show($"{defaultName} 님, 제 목소리가 들리십니까. 앞으로 잘 부탁드립니다.", 3.5f, false, "수습 기사 토마스", "Vo_Guide_Welcome");
        CloseModal(invokeCallback: true);
    }

    private void CloseModal(bool invokeCallback)
    {
        if (_root != null) _root.SetActive(false);
        var callback = _onDone;
        _onDone = null;
        if (invokeCallback)
        {
            callback?.Invoke();
        }
        else
        {
            if (HDungeonStageSelectHUD.Instance != null)
            {
                HDungeonStageSelectHUD.Instance.ShowTitle();
            }
        }
    }

    private void Build(bool isRequired)
    {
        if (_root != null)
        {
            if (Application.isPlaying) Destroy(_root);
            else DestroyImmediate(_root);
            _root = null;
        }

        _fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (_fontAsset == null) _fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Maplestory Bold SDF");
        if (_fontAsset == null) _fontAsset = TMP_Settings.defaultFontAsset;

        Transform canvasTransform = FindOverlayCanvas();

        _root = new GameObject("NicknameModalRoot", typeof(RectTransform), typeof(Image));
        _root.transform.SetParent(canvasTransform, false);
        _root.layer = LayerMask.NameToLayer("UI");
        var rootRect = _root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        _root.GetComponent<Image>().color = new Color(0.05f, 0.04f, 0.03f, 0.92f);
        var rootCanvas = _root.AddComponent<Canvas>();
        rootCanvas.overrideSorting = true;
        rootCanvas.sortingOrder = 9999;
        _root.AddComponent<GraphicRaycaster>();

        var window = CreateImage("Window", _root.transform, new Vector2(720f, 480f));
        HDungeonUITheme.StylePanel(window.GetComponent<Image>(), 1f);

        var ribbonObj = CreateImage("TitleRibbon", window.transform, new Vector2(360f, 56f));
        var ribbonRect = ribbonObj.GetComponent<RectTransform>();
        ribbonRect.anchorMin = new Vector2(0.5f, 1f);
        ribbonRect.anchorMax = new Vector2(0.5f, 1f);
        ribbonRect.pivot = new Vector2(0.5f, 0.5f);
        ribbonRect.anchoredPosition = new Vector2(0f, -6f);
        HDungeonUITheme.StyleHeader(ribbonObj.GetComponent<Image>(), 1f);

        var ribbonTitle = CreateText("Title", ribbonObj.transform, "<b>지휘관 이름 설정</b>", 28f, new Color(1f, 0.961f, 0.839f, 1f), Vector2.zero, Vector2.zero);
        Stretch(ribbonTitle.rectTransform);
        CreateText("Guide", window.transform, "수습 기사 토마스를 조종할 지휘관님의 이름을 알려주세요. (1~10자)", 21f, HDungeonUITheme.Parchment, new Vector2(0f, 128f), new Vector2(620f, 36f));

        // 닫기 X 버튼 (인게임 PF_R_SettingsModal과 동일 위치/크기, 필수 등록 상태에서는 우회 방지를 위해 숨김)
        _btnCloseX = CreateButton("Btn_CloseX", window.transform, "<b><color=#FFE7B3>X</color></b>", HDungeonUITheme.ButtonStyle.Icon, new Vector2(315f, 196f), new Vector2(62f, 60f), Cancel, 26f);

        BuildInputField(window.transform);

        _errorText = CreateText("Error", window.transform, string.Empty, 17f, HDungeonUITheme.Blood, new Vector2(0f, -34f), new Vector2(560f, 28f));

        CreateButton("Btn_Confirm", window.transform, "<b><color=#FFF5D6>확인</color></b>", HDungeonUITheme.ButtonStyle.Primary, new Vector2(-132f, -142f), new Vector2(240f, 70f), Submit, 26f);
        _btnSkip = CreateButton("Btn_Skip", window.transform, "<b><color=#FFF5D6>기본 이름 쓰기</color></b>", HDungeonUITheme.ButtonStyle.Secondary, new Vector2(132f, -142f), new Vector2(240f, 70f), SkipWithDefault, 22f);
        _btnCancel = CreateButton("Btn_Cancel", window.transform, "<b><color=#FFF5D6>취소</color></b>", HDungeonUITheme.ButtonStyle.Secondary, new Vector2(132f, -142f), new Vector2(240f, 70f), Cancel, 24f);

        UpdateButtons(isRequired);
    }

    private void BuildInputField(Transform parent)
    {
        var fieldObj = CreateImage("InputField", parent, new Vector2(580f, 78f));
        fieldObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 28f);
        var fieldImg = fieldObj.GetComponent<Image>();
        fieldImg.raycastTarget = true;
        HDungeonUITheme.StyleInset(fieldImg, 1f);

        var viewport = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(fieldObj.transform, false);
        var viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(16f, 4f);
        viewportRect.offsetMax = new Vector2(-16f, -4f);

        var placeholder = CreateText("Placeholder", viewport.transform, "지휘관 이름을 입력하세요 (1~10자)", 21f, new Color(0.5f, 0.45f, 0.38f, 0.8f), Vector2.zero, Vector2.zero);
        placeholder.alignment = TextAlignmentOptions.MidlineLeft;
        placeholder.fontStyle = FontStyles.Italic;
        Stretch(placeholder.rectTransform);

        var text = CreateText("Text", viewport.transform, string.Empty, 22f, HDungeonUITheme.TextBody, Vector2.zero, Vector2.zero);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(text.rectTransform);

        _inputField = fieldObj.AddComponent<TMP_InputField>();
        _inputField.textViewport = viewportRect;
        _inputField.textComponent = text;
        _inputField.placeholder = placeholder;
        _inputField.targetGraphic = fieldImg;
        _inputField.interactable = true;
        _inputField.fontAsset = _fontAsset;
        _inputField.pointSize = 22f;
        _inputField.lineType = TMP_InputField.LineType.SingleLine;
        _inputField.characterLimit = HClearRecordBoard.MaxNickNameLength;
        _inputField.caretColor = HDungeonUITheme.Gold;
        _inputField.customCaretColor = true;
        _inputField.selectionColor = new Color(1f, 0.6f, 0.24f, 0.35f);
        _inputField.keyboardType = TouchScreenKeyboardType.Default;
        _inputField.shouldHideMobileInput = false;

        // 태그 기호만 차단하고 백스페이스(\b) 등 제어 문자는 허용하여 자유로운 편집 보장
        _inputField.onValidateInput = (inputStr, index, c) => (c == '<' || c == '>') ? '\0' : c;
        _inputField.onSubmit.AddListener(_ => Submit());
        _inputField.onValueChanged.AddListener(_ => { if (_errorText != null) _errorText.text = string.Empty; });
    }

    private static Transform FindOverlayCanvas()
    {
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay && canvas.enabled && canvas.gameObject.activeInHierarchy)
                return canvas.transform;
        }

        var canvasObj = new GameObject("NicknameCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObj.transform.SetParent(_instance.transform, false);
        var newCanvas = canvasObj.GetComponent<Canvas>();
        newCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        newCanvas.sortingOrder = 9998;
        var scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvasObj.transform;
    }

    private static GameObject CreateImage(string name, Transform parent, Vector2 size)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        obj.layer = LayerMask.NameToLayer("UI");
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        return obj;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string richText, float fontSize, Color color, Vector2 position, Vector2 size)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        obj.layer = LayerMask.NameToLayer("UI");
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var text = obj.GetComponent<TextMeshProUGUI>();
        text.text = richText;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        if (_fontAsset != null) text.font = _fontAsset;
        return text;
    }

    private GameObject CreateButton(string name, Transform parent, string richText, HDungeonUITheme.ButtonStyle style, Vector2 position, Vector2 size, Action onClick, float fontSize = 18f)
    {
        var obj = CreateImage(name, parent, size);
        obj.GetComponent<RectTransform>().anchoredPosition = position;
        HDungeonUITheme.StyleButton(obj.GetComponent<Image>(), style, 1f);
        var button = obj.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        var dungeonButton = obj.AddComponent<HDungeonUIButton>();
        button.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            dungeonButton.AnimateClick(() => onClick?.Invoke());
        });

        var label = CreateText("Text", obj.transform, richText, fontSize, HDungeonUITheme.Gold, Vector2.zero, Vector2.zero);
        Stretch(label.rectTransform);
        return obj;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
