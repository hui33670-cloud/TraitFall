using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 닉네임 입력 모달. 첫 실행(취소 불가)과 설정에서의 변경(취소 가능)에 같이 씁니다.
/// 입력한 이름은 HClearRecordBoard.TrySetNickName으로 검증·저장됩니다.
/// </summary>
public class HNicknameModal : MonoBehaviour
{
    private static HNicknameModal _instance;
    public static bool IsOpen => _instance != null && _instance._root != null && _instance._root.activeSelf;

    private GameObject _root;
    private TMP_InputField _inputField;
    private TextMeshProUGUI _errorText;
    private TMP_FontAsset _fontAsset;
    private Action _onDone;

    /// <param name="isRequired">true면 취소 버튼 없이 반드시 입력해야 닫힙니다(첫 실행).</param>
    /// <param name="onDone">닉네임이 저장돼 닫힐 때 호출됩니다.</param>
    public static void Show(bool isRequired, Action onDone = null)
    {
        if (_instance == null)
        {
            var go = new GameObject("[HNicknameModal]");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<HNicknameModal>();
        }
        _instance.Build(isRequired);
        _instance._onDone = onDone;
        _instance._inputField.text = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : string.Empty;
        _instance._errorText.text = string.Empty;
        _instance._root.SetActive(true);
        _instance._inputField.ActivateInputField();
    }

    private void Submit()
    {
        if (!HClearRecordBoard.TrySetNickName(_inputField.text, out string error))
        {
            _errorText.text = error;
            _inputField.ActivateInputField();
            return;
        }

        _root.SetActive(false);
        var callback = _onDone;
        _onDone = null;
        callback?.Invoke();
    }

    private void Cancel()
    {
        _root.SetActive(false);
        _onDone = null;
    }

    private void Build(bool isRequired)
    {
        if (_root != null)
        {
            Destroy(_root);
            _root = null;
        }

        _fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");

        Transform canvasTransform = FindOverlayCanvas();

        _root = new GameObject("NicknameModalRoot", typeof(RectTransform), typeof(Image));
        _root.transform.SetParent(canvasTransform, false);
        var rootRect = _root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        HDungeonUITheme.StyleDim(_root.GetComponent<Image>());
        var rootCanvas = _root.AddComponent<Canvas>();
        rootCanvas.overrideSorting = true;
        rootCanvas.sortingOrder = 950;
        _root.AddComponent<GraphicRaycaster>();

        var window = CreateImage("Window", _root.transform, new Vector2(520f, 330f));
        HDungeonUITheme.StylePanel(window.GetComponent<Image>(), 1.2f);

        CreateText("Title", window.transform, "<b>닉네임 설정</b>", 28f, HDungeonUITheme.Gold, new Vector2(0f, 120f), new Vector2(460f, 44f));
        CreateText("Guide", window.transform, "순위표에 표시될 이름입니다. (2~10자)", 16f, HDungeonUITheme.Muted, new Vector2(0f, 75f), new Vector2(460f, 28f));

        BuildInputField(window.transform);

        _errorText = CreateText("Error", window.transform, string.Empty, 15f, HDungeonUITheme.Blood, new Vector2(0f, -22f), new Vector2(460f, 26f));

        if (isRequired)
        {
            CreateButton("Btn_Confirm", window.transform, "<b>확인</b>", HDungeonUITheme.ButtonStyle.Primary, new Vector2(0f, -95f), new Vector2(300f, 52f), Submit);
        }
        else
        {
            CreateButton("Btn_Confirm", window.transform, "<b>확인</b>", HDungeonUITheme.ButtonStyle.Primary, new Vector2(-110f, -95f), new Vector2(210f, 52f), Submit);
            CreateButton("Btn_Cancel", window.transform, "<b>취소</b>", HDungeonUITheme.ButtonStyle.Secondary, new Vector2(110f, -95f), new Vector2(210f, 52f), Cancel);
        }
    }

    private void BuildInputField(Transform parent)
    {
        var fieldObj = CreateImage("InputField", parent, new Vector2(400f, 54f));
        fieldObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 22f);
        HDungeonUITheme.StyleInset(fieldObj.GetComponent<Image>());
        var outline = fieldObj.AddComponent<Outline>();
        outline.effectColor = HDungeonUITheme.Bronze;
        outline.effectDistance = new Vector2(2f, -2f);

        var viewport = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(fieldObj.transform, false);
        var viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(14f, 4f);
        viewportRect.offsetMax = new Vector2(-14f, -4f);

        var placeholder = CreateText("Placeholder", viewport.transform, "닉네임을 입력하세요", 22f, new Color(0.5f, 0.45f, 0.38f, 0.8f), Vector2.zero, Vector2.zero);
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
        _inputField.fontAsset = _fontAsset;
        _inputField.pointSize = 22f;
        _inputField.lineType = TMP_InputField.LineType.SingleLine;
        _inputField.characterLimit = HClearRecordBoard.MaxNickNameLength;
        _inputField.caretColor = HDungeonUITheme.Gold;
        _inputField.customCaretColor = true;
        _inputField.selectionColor = new Color(1f, 0.6f, 0.24f, 0.35f);
        _inputField.onValidateInput = (input, index, c) => (char.IsControl(c) || c == '<' || c == '>') ? '\0' : c;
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

    private void CreateButton(string name, Transform parent, string richText, HDungeonUITheme.ButtonStyle style, Vector2 position, Vector2 size, Action onClick)
    {
        var obj = CreateImage(name, parent, size);
        obj.GetComponent<RectTransform>().anchoredPosition = position;
        HDungeonUITheme.StyleButton(obj.GetComponent<Image>(), style, 1.4f);
        var button = obj.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        var dungeonButton = obj.AddComponent<HDungeonUIButton>();
        button.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            dungeonButton.AnimateClick(() => onClick?.Invoke());
        });

        var label = CreateText("Text", obj.transform, richText, 18f, HDungeonUITheme.Gold, Vector2.zero, Vector2.zero);
        Stretch(label.rectTransform);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
