using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 메인 타이틀 및 로비 화면의 풀스크린 배경 대기 연출(Atmosphere VFX) 시스템.
/// SafeArea에 잘리지 않고 노치 및 모바일 화면 전체에 걸쳐 은은하게 부유하는
/// 던전 먼지(Cave Dust), 신비로운 룬 불씨(Runic Embers), 시네마틱 비네트 및 안개 리본을 렌더링합니다.
/// </summary>
public class HDungeonAtmosphereVFX : MonoBehaviour
{
    private struct MoteData
    {
        public RectTransform rect;
        public Image img;
        public float x;
        public float y;
        public float vx;
        public float vy;
        public float baseSize;
        public float baseAlpha;
        public float sineFreq;
        public float sineAmp;
        public float phase;
        public bool isEmber;
        public Color baseColor;
    }

    [Header("[스프라이트 참조]")]
    public Sprite particleSprite;
    public Sprite vignetteSprite;

    [Header("[파티클 설정]")]
    public int dustCount = 26;
    public int emberCount = 14;

    private List<MoteData> _motes = new List<MoteData>();
    private RectTransform _containerRect;
    private Image _vignetteImg;
    private RectTransform _mistRibbonRect;
    private Image _mistRibbonImg;
    private Vector2 _screenSize = new Vector2(1920f, 1080f);

    private void Awake()
    {
        _containerRect = GetComponent<RectTransform>();
        if (_containerRect == null) _containerRect = gameObject.AddComponent<RectTransform>();

        EnsureAssets();
        BuildVignetteAndMist();
        BuildParticles();
    }

    private void EnsureAssets()
    {
        if (particleSprite == null)
        {
            particleSprite = Resources.Load<Sprite>("Materials/T_ConfettiParticle");
            if (particleSprite == null)
            {
                var tex = Resources.Load<Texture2D>("Materials/T_ConfettiParticle");
                if (tex != null)
                {
                    particleSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
            }
        }

        if (vignetteSprite == null)
        {
            vignetteSprite = Resources.Load<Sprite>("UI/tex_vignette_overlay");
        }
    }

    private void BuildVignetteAndMist()
    {
        // 1. 시네마틱 비네트 (화면 모서리를 어둡게 감싸 던전 깊이감 연출)
        if (vignetteSprite != null && transform.Find("VignetteOverlay") == null)
        {
            var vigObj = new GameObject("VignetteOverlay", typeof(RectTransform), typeof(Image));
            vigObj.transform.SetParent(transform, false);
            var vRect = vigObj.GetComponent<RectTransform>();
            vRect.anchorMin = Vector2.zero;
            vRect.anchorMax = Vector2.one;
            vRect.offsetMin = Vector2.zero;
            vRect.offsetMax = Vector2.zero;

            _vignetteImg = vigObj.GetComponent<Image>();
            _vignetteImg.sprite = vignetteSprite;
            _vignetteImg.color = new Color(1f, 1f, 1f, 0.85f);
            _vignetteImg.raycastTarget = false;

            // 은은한 비네트 숨쉬기
            _vignetteImg.DOFade(0.70f, 4.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        // 2. 하단 드리프트 던전 안개 리본 (Drifting Mist)
        if (transform.Find("DriftingMistRibbon") == null)
        {
            var mistObj = new GameObject("DriftingMistRibbon", typeof(RectTransform), typeof(Image));
            mistObj.transform.SetParent(transform, false);
            _mistRibbonRect = mistObj.GetComponent<RectTransform>();
            _mistRibbonRect.anchorMin = new Vector2(0f, 0f);
            _mistRibbonRect.anchorMax = new Vector2(1f, 0.35f);
            _mistRibbonRect.offsetMin = new Vector2(-200f, 0f);
            _mistRibbonRect.offsetMax = new Vector2(200f, 0f);

            _mistRibbonImg = mistObj.GetComponent<Image>();
            _mistRibbonImg.raycastTarget = false;
            if (vignetteSprite != null) _mistRibbonImg.sprite = vignetteSprite;
            _mistRibbonImg.color = new Color(0.08f, 0.08f, 0.12f, 0.18f);

            // 안개 좌우 미세 이동 및 부드러운 알파 펄스
            _mistRibbonRect.DOLocalMoveX(80f, 9.0f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
            _mistRibbonImg.DOFade(0.28f, 6.0f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }
    }

    private void BuildParticles()
    {
        var particleRoot = transform.Find("AtmosphereParticles");
        if (particleRoot != null) DestroyImmediate(particleRoot.gameObject);

        var pRootObj = new GameObject("AtmosphereParticles", typeof(RectTransform));
        pRootObj.transform.SetParent(transform, false);
        var prRect = pRootObj.GetComponent<RectTransform>();
        prRect.anchorMin = Vector2.zero;
        prRect.anchorMax = Vector2.one;
        prRect.offsetMin = Vector2.zero;
        prRect.offsetMax = Vector2.zero;

        _motes.Clear();

        // CanvasScaler 해상도 감지 (기본 1920x1080)
        var canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null && scaler.referenceResolution.x > 100)
            {
                _screenSize = scaler.referenceResolution;
            }
        }

        // A. 은은한 동굴 부유 먼지 (Cave Dust Motes) - 촛불 빛을 머금은 부드러운 원형
        for (int i = 0; i < dustCount; i++)
        {
            SpawnMote(pRootObj.transform, isEmber: false);
        }

        // B. 신비로운 룬 불씨 (Mystic Runic Embers) - 따뜻한 황금빛 반짝임
        for (int i = 0; i < emberCount; i++)
        {
            SpawnMote(pRootObj.transform, isEmber: true);
        }
    }

    private void SpawnMote(Transform parent, bool isEmber)
    {
        var moteObj = new GameObject(isEmber ? "EmberMote" : "DustMote", typeof(RectTransform), typeof(Image));
        moteObj.transform.SetParent(parent, false);

        var rect = moteObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        var img = moteObj.GetComponent<Image>();
        img.raycastTarget = false;
        if (particleSprite != null) img.sprite = particleSprite;

        float size = isEmber ? Random.Range(3.5f, 8.5f) : Random.Range(6.0f, 15.0f);
        rect.sizeDelta = new Vector2(size, size);

        // 색상 및 알파
        Color baseCol;
        float baseA;
        if (isEmber)
        {
            // 신비로운 황금빛 룬 불씨
            baseCol = new Color(1.0f, Random.Range(0.75f, 0.90f), Random.Range(0.25f, 0.45f), 1f);
            baseA = Random.Range(0.40f, 0.85f);
        }
        else
        {
            // 부드러운 고대 던전 부유 먼지
            baseCol = new Color(0.92f, 0.89f, 0.82f, 1f);
            baseA = Random.Range(0.12f, 0.38f);
        }
        img.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseA);

        float halfW = _screenSize.x * 0.55f;
        float halfH = _screenSize.y * 0.55f;

        var data = new MoteData
        {
            rect = rect,
            img = img,
            x = Random.Range(-halfW, halfW),
            y = Random.Range(-halfH, halfH),
            vx = isEmber ? Random.Range(-18f, 18f) : Random.Range(-8f, 8f),
            vy = isEmber ? Random.Range(24f, 65f) : Random.Range(10f, 26f),
            baseSize = size,
            baseAlpha = baseA,
            sineFreq = Random.Range(0.8f, 2.2f),
            sineAmp = isEmber ? Random.Range(12f, 32f) : Random.Range(6f, 18f),
            phase = Random.Range(0f, Mathf.PI * 2f),
            isEmber = isEmber,
            baseColor = baseCol
        };

        rect.anchoredPosition = new Vector2(data.x, data.y);
        _motes.Add(data);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float time = Time.unscaledTime;

        float halfW = _screenSize.x * 0.55f;
        float halfH = _screenSize.y * 0.55f;

        for (int i = 0; i < _motes.Count; i++)
        {
            var m = _motes[i];

            // 1. 수직/수평 이동 및 정현파(Sin) 흔들림
            m.y += m.vy * dt;
            m.x += m.vx * dt;

            float swayX = m.x + Mathf.Sin(time * m.sineFreq + m.phase) * m.sineAmp;
            m.rect.anchoredPosition = new Vector2(swayX, m.y);

            // 2. 화면 상단 또는 측면 이탈 시 부드러운 래핑(Wrap) 리스폰
            if (m.y > halfH + 40f)
            {
                m.y = -halfH - Random.Range(10f, 60f);
                m.x = Random.Range(-halfW, halfW);
                m.phase = Random.Range(0f, Mathf.PI * 2f);
            }
            if (m.x < -halfW - 50f) m.x = halfW + 40f;
            else if (m.x > halfW + 50f) m.x = -halfW - 40f;

            // 3. 알파 페이드 및 불씨 반짝임(Twinkle)
            float edgeDistY = Mathf.Min(halfH - Mathf.Abs(m.y), 100f) / 100f;
            float fadeFactor = Mathf.Clamp01(edgeDistY);

            float currentAlpha = m.baseAlpha * fadeFactor;
            if (m.isEmber)
            {
                // 불씨 반짝임 효과
                float twinkle = 0.72f + 0.28f * Mathf.Sin(time * (m.sineFreq * 2.8f) + m.phase);
                currentAlpha *= twinkle;
            }

            m.img.color = new Color(m.baseColor.r, m.baseColor.g, m.baseColor.b, currentAlpha);
            _motes[i] = m;
        }
    }
}
