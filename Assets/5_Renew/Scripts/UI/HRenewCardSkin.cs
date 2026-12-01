using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 카드 스킨. CardInventoryHUD(UICardInventoryHUD)와 같은 오브젝트에 붙입니다.
///
/// UICardInventoryHUD는 SetupCards 때 카드 모양(프레임 스프라이트·텍스트 배치·색)을 한 번 꾸미고,
/// 이후에는 이름/설명/아이콘만 바꿉니다. 기존 스크립트는 수정하지 않고, 이 컴포넌트가
/// 카드 프레임이 리뉴얼 스프라이트가 아니게 된 순간(=기존 스타일이 적용된 직후) 리뉴얼 스타일을 다시 입힙니다.
/// 장식(메달·리본·설명 판·사용 횟수 알약·번호 배지·호버 빛)은 씬에 미리 만든 Image를 인스펙터로 연결합니다.
/// 카드 배치·드래그·호버 확대 등 동작은 기존 스크립트가 그대로 처리합니다.
/// </summary>
public class HRenewCardSkin : MonoBehaviour
{
    // 시안 기준 카드 크기(225×300)에 대한 비율
    private const float MedallionCenterY = 1f - 82f / 300f;
    private const float MedallionSize = 132f / 225f;
    private const float IconScale = 0.8f;
    private const float RibbonCenterY = 1f - 172f / 300f;
    private const float RibbonWidth = 214f / 225f;
    private const float RibbonHeight = 44f / 300f;
    private const float PlateCenterY = 1f - 232f / 300f;
    private const float PlateWidth = 190f / 225f;
    private const float PlateHeight = 68f / 300f;
    private const float PillCenterY = 22f / 300f;
    private const float PillWidth = 78f / 225f;
    private const float PillHeight = 24f / 300f;
    private const float BadgeSize = 36f / 225f;
    private const float BadgeOffset = 10f / 225f;
    private const float GlowPadding = 26f / 225f;

    [System.Serializable]
    public class CardSkinSlot
    {
        [Header("기존 카드 요소 (UICardInventoryHUD 슬롯과 같은 것)")]
        public RectTransform rootRect;
        public Image frameImage;
        public Image iconImage;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI descText;
        public TextMeshProUGUI usesText;
        public TextMeshProUGUI keyText;

        [Header("리뉴얼 장식")]
        public Image hoverGlowImage;
        public Image medallionImage;
        public Image ribbonImage;
        public Image descPlateImage;
        public Image usesPillImage;
        public Image keyBadgeImage;
        public TextMeshProUGUI keyNumberText;

        [HideInInspector] public float shownGlowAlpha;
    }

    [SerializeField] private CardSkinSlot[] _slots = new CardSkinSlot[3];

    [Header("스프라이트")]
    [SerializeField] private Sprite _frameSprite;
    [SerializeField] private float _framePixelsPerUnitMultiplier = 1f;

    [Header("글자 색")]
    [SerializeField] private Color _nameColor = new Color32(255, 246, 220, 255);
    [SerializeField] private Color _nameOutlineColor = new Color32(74, 38, 20, 255);
    [SerializeField] private Color _descColor = new Color32(240, 228, 205, 255);
    [SerializeField] private Color _usesColor = new Color32(60, 22, 30, 255);
    [SerializeField] private Color _textOutlineColor = new Color32(27, 12, 34, 255);

    [Header("숲 챕터 테마 (2장에서만 적용, 스프라이트는 그대로 두고 색조만 입힘)")]
    [SerializeField] private Color _forestFrameTint = new Color32(176, 214, 150, 255);
    [SerializeField] private Color _forestDecorTint = new Color32(196, 232, 168, 255);
    [SerializeField] private Color _forestNameColor = new Color32(244, 255, 222, 255);
    [SerializeField] private Color _forestNameOutlineColor = new Color32(28, 58, 34, 255);
    [SerializeField] private Color _forestDescColor = new Color32(228, 244, 210, 255);
    [SerializeField] private Color _forestUsesColor = new Color32(30, 62, 36, 255);
    [SerializeField] private Color _forestGlowTint = new Color32(150, 255, 170, 255);

    [Header("호버 빛")]
    [Tooltip("UICardInventoryHUD의 hoverScale과 같은 값. 카드 크기가 이만큼 커지면 빛이 최대")]
    [SerializeField] private float _hoverScale = 1.15f;

    [Header("인스펙터 레이아웃 유지")]
    [Tooltip("켜져 있으면 시작 시 RectTransform 크기/위치와 TMP 폰트 크기를 인스펙터 값 그대로 유지합니다.")]
    [SerializeField] private bool _preserveInspectorLayout = true;

    private void LateUpdate()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot == null || slot.rootRect == null || !slot.rootRect.gameObject.activeInHierarchy) continue;

            // 기존 스타일이 (다시) 적용되면 프레임 스프라이트가 바뀌므로 그때만 리뉴얼 스타일을 입힘
            if (slot.frameImage != null && slot.frameImage.sprite != _frameSprite)
                ApplySlot(slot);

            UpdateHoverGlow(slot);
        }
    }

    private void ApplySlot(CardSkinSlot slot)
    {
        if (slot.frameImage != null)
        {
            slot.frameImage.sprite = _frameSprite;
            slot.frameImage.type = Image.Type.Sliced;
            slot.frameImage.pixelsPerUnitMultiplier = _framePixelsPerUnitMultiplier;
            slot.frameImage.color = Color.white;
        }

        if (HChapterContext.IsForestScene())
            ApplyForestTheme(slot);

        if (_preserveInspectorLayout)
        {
            if (slot.hoverGlowImage != null) slot.shownGlowAlpha = -1f;
            if (slot.iconImage != null) slot.iconImage.preserveAspect = true;
            return;
        }

        Vector2 cardSize = slot.rootRect.rect.size;
        float width = cardSize.x;
        float height = cardSize.y;

        if (slot.hoverGlowImage != null)
        {
            var glowRect = slot.hoverGlowImage.rectTransform;
            glowRect.anchorMin = Vector2.zero;
            glowRect.anchorMax = Vector2.one;
            float pad = width * GlowPadding;
            glowRect.offsetMin = new Vector2(-pad, -pad);
            glowRect.offsetMax = new Vector2(pad, pad);
            slot.shownGlowAlpha = -1f;
        }

        float medallionSize = width * MedallionSize;
        Place(slot.medallionImage, MedallionCenterY, medallionSize, medallionSize);
        if (slot.iconImage != null)
        {
            Place(slot.iconImage, MedallionCenterY, medallionSize * IconScale, medallionSize * IconScale);
            slot.iconImage.preserveAspect = true;
        }

        Place(slot.ribbonImage, RibbonCenterY, width * RibbonWidth, height * RibbonHeight);
        if (slot.nameText != null)
        {
            Place(slot.nameText, RibbonCenterY, width * RibbonWidth * 0.8f, height * RibbonHeight * 0.8f);
            StyleText(slot.nameText, _nameColor, _nameOutlineColor, 10f, height * 0.06f);
        }

        Place(slot.descPlateImage, PlateCenterY, width * PlateWidth, height * PlateHeight);
        if (slot.descText != null)
        {
            Place(slot.descText, PlateCenterY, width * PlateWidth * 0.9f, height * PlateHeight * 0.86f);
            StyleText(slot.descText, _descColor, _textOutlineColor, 9f, height * 0.047f);
            slot.descText.textWrappingMode = TextWrappingModes.Normal;
        }

        Place(slot.usesPillImage, PillCenterY, width * PillWidth, height * PillHeight);
        if (slot.usesText != null)
        {
            Place(slot.usesText, PillCenterY, width * PillWidth * 0.86f, height * PillHeight * 0.9f);
            StyleText(slot.usesText, _usesColor, _usesColor, 8f, height * 0.047f);
            slot.usesText.outlineWidth = 0f;
        }

        if (slot.keyBadgeImage != null)
        {
            var badgeRect = slot.keyBadgeImage.rectTransform;
            float badgeSize = width * BadgeSize;
            badgeRect.anchorMin = new Vector2(0f, 1f);
            badgeRect.anchorMax = new Vector2(0f, 1f);
            badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(width * BadgeOffset, -width * BadgeOffset);
            badgeRect.sizeDelta = new Vector2(badgeSize, badgeSize);
        }

        if (slot.keyText != null) slot.keyText.gameObject.SetActive(false);

        // StyleText가 글자색을 덮어쓴 뒤 숲 테마 글자색을 다시 입힘
        if (HChapterContext.IsForestScene())
            ApplyForestTheme(slot);
    }

    // 숲(2장) 카드: 던전 석벽 스프라이트에 초록 색조와 이끼빛 글자색을 입힘. 던전(1장)은 기존 그대로.
    private void ApplyForestTheme(CardSkinSlot slot)
    {
        if (slot.frameImage != null) slot.frameImage.color = _forestFrameTint;
        TintImage(slot.medallionImage, _forestDecorTint);
        TintImage(slot.ribbonImage, _forestDecorTint);
        TintImage(slot.descPlateImage, _forestDecorTint);
        TintImage(slot.usesPillImage, _forestDecorTint);
        TintImage(slot.keyBadgeImage, _forestDecorTint);

        if (slot.hoverGlowImage != null)
        {
            // 알파는 UpdateHoverGlow가 관리하므로 RGB만 바꿈
            var glow = slot.hoverGlowImage.color;
            slot.hoverGlowImage.color = new Color(_forestGlowTint.r, _forestGlowTint.g, _forestGlowTint.b, glow.a);
        }

        if (slot.nameText != null)
        {
            slot.nameText.color = _forestNameColor;
            slot.nameText.outlineColor = _forestNameOutlineColor;
        }
        if (slot.descText != null) slot.descText.color = _forestDescColor;
        if (slot.usesText != null) slot.usesText.color = _forestUsesColor;
    }

    private static void TintImage(Image image, Color tint)
    {
        if (image != null) image.color = tint;
    }

    private void UpdateHoverGlow(CardSkinSlot slot)
    {
        if (slot.hoverGlowImage == null) return;
        float range = Mathf.Max(0.01f, _hoverScale - 1f);
        float alpha = Mathf.Clamp01((slot.rootRect.localScale.x - 1f) / range);
        if (Mathf.Abs(alpha - slot.shownGlowAlpha) < 0.01f) return;

        slot.shownGlowAlpha = alpha;
        var color = slot.hoverGlowImage.color;
        color.a = alpha;
        slot.hoverGlowImage.color = color;
    }

    private static void Place(Graphic graphic, float centerY, float width, float height)
    {
        if (graphic == null) return;
        var rect = graphic.rectTransform;
        rect.anchorMin = new Vector2(0.5f, centerY);
        rect.anchorMax = new Vector2(0.5f, centerY);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void StyleText(TextMeshProUGUI text, Color color, Color outlineColor, float minSize, float maxSize)
    {
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = minSize;
        text.fontSizeMax = Mathf.Max(minSize, maxSize);
        text.fontStyle = FontStyles.Bold;
        text.outlineWidth = 0.2f;
        text.outlineColor = outlineColor;
    }
}
