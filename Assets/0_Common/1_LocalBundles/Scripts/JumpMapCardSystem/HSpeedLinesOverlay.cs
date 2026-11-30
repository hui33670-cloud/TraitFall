using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 고속 도약 및 낙하 시 화면 외곽에 몰입감 넘치는 스피드 라인(Wind Streaks) 효과를 렌더링합니다.
/// 마음에 들지 않을 경우 언제든 enableSpeedLines = false 로 비활성화할 수 있습니다.
/// </summary>
public class HSpeedLinesOverlay : MonoBehaviour
{
    public static HSpeedLinesOverlay I { get; private set; }

    [Header("[스피드 라인 설정]")]
    [Tooltip("스피드 라인 효과 활성화 여부 (원치 않을 시 언제든 비활성화 가능)")]
    public bool isEnabled = true;

    [Tooltip("스피드 라인이 나타나기 시작하는 최소 속도 (m/s)")]
    public float speedThreshold = 9.5f;

    [Tooltip("급강하 시 스피드 라인이 나타나는 수직 낙하 속도 임계값")]
    public float fallSpeedThreshold = -10.5f;

    [Tooltip("최대 투명도")]
    public float maxAlpha = 0.65f;

    private RawImage _speedLinesImage;
    private Texture2D _proceduralTexture;
    private float _currentAlpha = 0f;
    private CanvasGroup _canvasGroup;

    private void Awake()
    {
        I = this;
        CreateSpeedLinesVisual();
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        if (_proceduralTexture != null)
        {
            Destroy(_proceduralTexture);
            _proceduralTexture = null;
        }
    }

    private void CreateSpeedLinesVisual()
    {
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;

        // 전체 화면 오버레이 RawImage 생성
        GameObject overlayObj = new GameObject("SpeedLinesOverlay", typeof(RectTransform), typeof(RawImage), typeof(CanvasGroup));
        overlayObj.transform.SetParent(transform, false);

        var rect = overlayObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        _speedLinesImage = overlayObj.GetComponent<RawImage>();
        _speedLinesImage.raycastTarget = false;
        _speedLinesImage.color = new Color(1f, 1f, 1f, 0f);

        _canvasGroup = overlayObj.GetComponent<CanvasGroup>();
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;
        _canvasGroup.alpha = 0f;

        // 절차적 방사형 스피드 라인 텍스처 생성 (256x256)
        _proceduralTexture = GenerateSpeedLinesTexture(256, 256);
        _speedLinesImage.texture = _proceduralTexture;
        _speedLinesImage.enabled = false;
    }

    private Texture2D GenerateSpeedLinesTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2(width * 0.5f, height * 0.5f);
        float maxRadius = width * 0.5f;

        Color[] colors = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 diff = new Vector2(x, y) - center;
                float dist = diff.magnitude;
                float normDist = dist / maxRadius;

                // 중심부는 완전히 투명하여 시야 확보 (normDist < 0.45)
                if (normDist < 0.45f)
                {
                    colors[y * width + x] = Color.clear;
                    continue;
                }

                // 각도(Angle) 기반 방사형 줄무늬 생성
                float angle = Mathf.Atan2(diff.y, diff.x);
                float streakNoise = Mathf.Sin(angle * 28f) * Mathf.Cos(angle * 14f + 1.5f);
                float streakIntensity = Mathf.Clamp01((streakNoise - 0.25f) / 0.75f);

                // 외곽으로 갈수록 선명해지는 방사형 마스크
                float edgeMask = Mathf.SmoothStep(0.45f, 0.95f, normDist);
                float finalAlpha = streakIntensity * edgeMask * 0.85f;

                colors[y * width + x] = new Color(1f, 1f, 1f, finalAlpha);
            }
        }

        tex.SetPixels(colors);
        tex.Apply();
        return tex;
    }

    private void Update()
    {
        if (_canvasGroup == null) return;

        if (!isEnabled)
        {
            if (_currentAlpha > 0f)
            {
                _currentAlpha = 0f;
                _canvasGroup.alpha = 0f;
            }
            if (_speedLinesImage != null && _speedLinesImage.enabled)
                _speedLinesImage.enabled = false;
            return;
        }

        var player = HPlatformerPlayer.I;
        float targetAlpha = 0f;

        if (player != null && !player.IsGrounded)
        {
            Vector3 vel = player.Velocity;
            float totalSpeed = vel.magnitude;
            float fallSpeed = vel.y;

            if (totalSpeed >= speedThreshold || fallSpeed <= fallSpeedThreshold)
            {
                float speedRatio = Mathf.Clamp01((totalSpeed - speedThreshold) / 8.0f);
                float fallRatio = fallSpeed < fallSpeedThreshold ? Mathf.Clamp01((fallSpeedThreshold - fallSpeed) / 10.0f) : 0f;
                targetAlpha = Mathf.Max(speedRatio, fallRatio) * maxAlpha;

                // 달리는 동안 텍스처 UV를 미세하게 진동시켜 속도감 부여
                if (_speedLinesImage != null)
                {
                    float jitter = Mathf.Sin(Time.time * 35f) * 0.02f;
                    _speedLinesImage.uvRect = new Rect(jitter, -jitter, 1f + jitter * 0.5f, 1f + jitter * 0.5f);
                }
            }
        }

        // 부드러운 페이드 인/아웃 (알파가 0일 때는 CanvasGroup/RawImage 갱신·오버드로우 생략)
        float nextAlpha = Mathf.MoveTowards(_currentAlpha, targetAlpha, Time.deltaTime * (targetAlpha > _currentAlpha ? 8.0f : 4.0f));
        if (Mathf.Abs(nextAlpha - _currentAlpha) > 0.0001f)
        {
            _currentAlpha = nextAlpha;
            _canvasGroup.alpha = _currentAlpha;
        }
        else if (nextAlpha == 0f && _currentAlpha != 0f)
        {
            _currentAlpha = 0f;
            _canvasGroup.alpha = 0f;
        }

        if (_speedLinesImage != null)
        {
            bool shouldShow = _currentAlpha > 0.001f;
            if (_speedLinesImage.enabled != shouldShow)
                _speedLinesImage.enabled = shouldShow;
        }
    }
}
