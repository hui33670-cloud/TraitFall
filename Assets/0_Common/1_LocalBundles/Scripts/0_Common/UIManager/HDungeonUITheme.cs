using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 던전 UI 공통 테마. Figma(TraitFall - Dungeon UI)에서 내보낸 Resources/UI 스프라이트와
/// 횃불/청동 팔레트를 로비·인게임·모달·팝업 전체에 동일하게 적용한다.
/// </summary>
public static class HDungeonUITheme
{
    public enum ButtonStyle { Primary, Secondary, Danger, Icon }

    // ── 팔레트 ─────────────────────────────────────────────
    public static readonly Color Gold = new Color(0.98f, 0.90f, 0.70f, 1f);
    public static readonly Color Parchment = new Color(0.85f, 0.75f, 0.55f, 1f);
    public static readonly Color Ember = new Color(1.0f, 0.60f, 0.24f, 1f);
    public static readonly Color EmberLight = new Color(1.0f, 0.70f, 0.36f, 1f);
    public static readonly Color Bronze = new Color(0.54f, 0.40f, 0.20f, 1f);
    public static readonly Color Muted = new Color(0.66f, 0.59f, 0.49f, 1f);
    public static readonly Color Blood = new Color(0.91f, 0.44f, 0.35f, 1f);
    public static readonly Color TextBody = new Color(0.92f, 0.86f, 0.75f, 1f);
    public static readonly Color Dim = new Color(0.02f, 0.015f, 0.01f, 0.86f);
    public static readonly Color Inset = new Color(0.035f, 0.027f, 0.02f, 0.88f);
    public static readonly Color Track = new Color(0.10f, 0.08f, 0.063f, 1f);

    public const string GoldHex = "#FAE6B3";
    public const string ParchmentHex = "#D9BF8C";
    public const string EmberHex = "#FFB35C";
    public const string MutedHex = "#A8977E";
    public const string BloodHex = "#E8705A";

    // ── 스프라이트 ─────────────────────────────────────────
    private static Sprite _panel, _header, _primary, _secondary, _danger, _icon, _divider, _track, _fill, _handle;

    private static Sprite Load(ref Sprite cache, string name)
    {
        if (cache == null) cache = Resources.Load<Sprite>("UI/" + name);
        return cache;
    }

    public static Sprite PanelSprite => HRenewUIThemeAssets.Load()?.panelBase ?? Load(ref _panel, "panel_dungeon_stone");
    public static Sprite HeaderSprite => HRenewUIThemeAssets.Load()?.questRibbon ?? Load(ref _header, "panel_dungeon_header");
    public static Sprite RowBarSprite => HRenewUIThemeAssets.Load()?.questRowBar ?? Load(ref _secondary, "btn_back");
    public static Sprite RoundBtnSprite => HRenewUIThemeAssets.Load()?.btnRoundBlank ?? Load(ref _icon, "btn_dungeon_icon");
    public static Sprite PillSprite => HRenewUIThemeAssets.Load()?.usesPill;
    public static Sprite MedallionSprite => HRenewUIThemeAssets.Load()?.cardMedallion;
    public static Sprite DividerSprite => HRenewUIThemeAssets.Load()?.divider ?? Load(ref _divider, "banner_dungeon_header");
    public static Sprite TrackSprite => HRenewUIThemeAssets.Load()?.barTrack ?? Load(ref _track, "slider_dungeon_track");
    public static Sprite FillSprite => HRenewUIThemeAssets.Load()?.barFill ?? Load(ref _fill, "slider_dungeon_fill");
    public static Sprite HandleSprite => HRenewUIThemeAssets.Load()?.joystickKnob ?? Load(ref _handle, "slider_dungeon_handle");

    public static Sprite ButtonSprite(ButtonStyle style)
    {
        var renew = HRenewUIThemeAssets.Load();
        if (renew != null && renew.btnRoundBlank != null)
            return renew.btnRoundBlank;

        switch (style)
        {
            case ButtonStyle.Primary: return Load(ref _primary, "btn_dungeon_primary");
            case ButtonStyle.Danger: return Load(ref _danger, "btn_dungeon_danger");
            case ButtonStyle.Icon: return Load(ref _icon, "btn_dungeon_icon");
            default: return Load(ref _secondary, "btn_back");
        }
    }

    // ── 적용 헬퍼 ─────────────────────────────────────────

    /// <summary>borderScale이 클수록 9-슬라이스 테두리가 얇아진다(작은 HUD 패널용).</summary>
    public static void StylePanel(Image img, float borderScale = 1f)
    {
        ApplySliced(img, PanelSprite, borderScale, new Color(0.08f, 0.065f, 0.05f, 0.97f));
    }

    public static void StyleHeader(Image img, float borderScale = 1f)
    {
        ApplySliced(img, HeaderSprite, borderScale, new Color(0.30f, 0.21f, 0.11f, 1f));
    }

    public static void StyleInset(Image img, float borderScale = 1f)
    {
        if (img == null) return;
        ApplySliced(img, RowBarSprite, borderScale, Inset);
    }

    public static void StyleDim(Image img)
    {
        if (img == null) return;
        img.sprite = null;
        img.color = Dim;
    }

    public static void StyleButton(Image img, ButtonStyle style, float borderScale = 1f)
    {
        if (img == null) return;
        var sprite = ButtonSprite(style);
        ApplySliced(img, sprite, borderScale, new Color(0.16f, 0.12f, 0.09f, 1f));
        if (sprite != null)
        {
            if (style == ButtonStyle.Secondary)
                img.color = new Color(0.92f, 0.90f, 0.96f, 1f);
            else if (style == ButtonStyle.Danger)
                img.color = new Color(1.0f, 0.78f, 0.76f, 1f);
            else
                img.color = Color.white;
        }

        var btn = img.GetComponent<Button>();
        if (btn != null && btn.transition == Selectable.Transition.ColorTint)
        {
            var c = btn.colors;
            c.normalColor = Color.white;
            c.selectedColor = Color.white;
            c.highlightedColor = new Color(1.12f, 1.06f, 0.95f, 1f);
            c.pressedColor = new Color(0.78f, 0.72f, 0.64f, 1f);
            c.disabledColor = new Color(0.45f, 0.42f, 0.40f, 0.8f);
            c.colorMultiplier = 1f;
            btn.colors = c;
        }
    }

    public static void StyleSlider(Slider slider)
    {
        if (slider == null) return;
        var bg = slider.transform.Find("Background");
        if (bg != null) ApplySliced(bg.GetComponent<Image>(), TrackSprite, 1f, Track);

        if (slider.fillRect != null)
            ApplySliced(slider.fillRect.GetComponent<Image>(), FillSprite, 1f, Ember);

        if (slider.handleRect != null)
        {
            var h = slider.handleRect.GetComponent<Image>();
            var hs = HandleSprite;
            if (h != null && hs != null)
            {
                h.sprite = hs;
                h.type = Image.Type.Simple;
                h.preserveAspect = true;
                h.color = Color.white;
            }
        }
    }

    /// <summary>프리팹 기반 팝업(UIPopupBase 계열)을 런타임에 던전 테마로 통일한다.</summary>
    /// <summary>팝업은 UIRoot 하위라 뒤에 생성된 카드 핸드 등에 가려지므로 정렬을 분리한다.</summary>
    public static void EnsurePopupSorting(Transform root)
    {
        if (root == null || root.GetComponent<Canvas>() != null) return;

        var popupCanvas = root.gameObject.AddComponent<Canvas>();
        popupCanvas.overrideSorting = true;
        popupCanvas.sortingOrder = 800;
        root.gameObject.AddComponent<GraphicRaycaster>();
    }

    public static void ApplyToPopup(Transform root)
    {
        if (root == null) return;

        EnsurePopupSorting(root);

        var dim = root.Find("Dim");
        if (dim != null) StyleDim(dim.GetComponent<Image>());

        var panel = root.Find("Panel");
        var panelImg = panel != null ? panel.GetComponent<Image>() : root.GetComponent<Image>();
        StylePanel(panelImg, 1f);

        foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (tmp.GetComponentInParent<Button>() != null) continue;
            tmp.color = tmp.name == "Title" ? Gold : TextBody;
            if (tmp.name == "Title" && tmp.fontSize < 24f)
                tmp.fontSize = 26f;
            else if (tmp.fontSize < 18f)
                tmp.fontSize = 18f;
        }

        bool primaryAssigned = false;
        foreach (var btn in root.GetComponentsInChildren<Button>(true))
        {
            var img = btn.targetGraphic as Image ?? btn.GetComponent<Image>();
            if (img == null || !IsUnstyled(img.sprite)) continue;

            StyleButton(img, primaryAssigned ? ButtonStyle.Secondary : ButtonStyle.Primary, 1f);
            primaryAssigned = true;

            foreach (var label in btn.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                label.color = Gold;
                if (!label.enableAutoSizing)
                {
                    label.fontSizeMax = Mathf.Max(label.fontSize, 19f);
                    label.fontSizeMin = 14f;
                    label.enableAutoSizing = true;
                }
            }
        }
    }

    private static bool IsUnstyled(Sprite s)
    {
        if (s == null) return true;
        string n = s.name;
        return n == "UISprite" || n == "Background" || n == "InputFieldBackground"
            || n.StartsWith("btn_dungeon_") || n == "btn_back";
    }

    private static void ApplySliced(Image img, Sprite sprite, float borderScale, Color fallback)
    {
        if (img == null) return;
        if (sprite == null)
        {
            img.color = fallback;
            return;
        }
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.fillCenter = true;
        img.pixelsPerUnitMultiplier = borderScale;
        img.color = Color.white;
    }
}
