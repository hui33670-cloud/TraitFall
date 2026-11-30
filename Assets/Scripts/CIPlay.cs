using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(VideoPlayer))]
public class CIPlay : MonoBehaviour
{
    [Header("씬 설정")]
    [Tooltip("영상 종료 후 이동할 씬 이름 (비워두면 씬 이동 없이 대기)")]
    public string nextSceneName;

    [Header("페이드 아웃 설정")]
    [Tooltip("페이드 아웃 색상 (기본: 검은색)")]
    public Color fadeColor = Color.black;
    [Tooltip("페이드 아웃에 걸리는 시간(초)")]
    public float fadeDuration = 1.0f;

    [Header("오디오 설정")]
    [Tooltip("비디오 시작 시 함께 재생할 오디오 소스 (비어 있으면 같은 오브젝트에서 탐색)")]
    [SerializeField] private AudioSource _audioSource;
    [Tooltip("MP3 디코더 앞부분 무음 오프셋(초) — OpeningSync와 동일")]
    [SerializeField] private float _audioLeadIn = 0.047f;

    [Header("옵션")]
    [Tooltip("스페이스바나 마우스 클릭으로 스킵 허용 여부")]
    public bool allowSkip = true;

    private VideoPlayer videoPlayer;
    private Image fadeImage;
    private bool isTransitioning = false;
    private bool _hasStartedAudio = false;
    private float _lastSyncTime = -1f;

    void Awake()
    {
        videoPlayer = GetComponent<VideoPlayer>();
        if (_audioSource == null) _audioSource = GetComponent<AudioSource>();
        // 비디오 첫 프레임 준비·초기 로드 스파이크 전에 오디오가 먼저 흘러 싱크가 어긋나지 않도록 대기합니다.
        if (_audioSource != null && _audioSource.playOnAwake)
        {
            _audioSource.playOnAwake = false;
            _audioSource.Stop();
        }
    }

    void OnEnable()
    {
        videoPlayer.loopPointReached += OnVideoEnd;
        videoPlayer.errorReceived += OnVideoError;
    }

    void OnDisable()
    {
        videoPlayer.loopPointReached -= OnVideoEnd;
        videoPlayer.errorReceived -= OnVideoError;
    }

    void Update()
    {
        SyncIntroAudio();

        if (!allowSkip || isTransitioning) return;

        bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        bool pointerPressed = Pointer.current != null && Pointer.current.press.wasPressedThisFrame;
        if (spacePressed || pointerPressed)
        {
            StartSceneTransition();
        }
    }

    private void SyncIntroAudio()
    {
        if (isTransitioning || _audioSource == null || _audioSource.clip == null) return;
        if (!videoPlayer.isPlaying) return;

        if (!_hasStartedAudio)
        {
            // 초기 씬 로드/디코더 첫 프레임 스파이크가 지나 화면이 실제로 진행되기 시작한 직후 사운드를 맞춥니다.
            if (videoPlayer.frame <= 0 && videoPlayer.time <= 0.001) return;

            _hasStartedAudio = true;
            float startAudioTime = (float)videoPlayer.time + Mathf.Max(0f, _audioLeadIn);
            float clipLength = _audioSource.clip.length;
            _audioSource.time = clipLength > 0.01f ? Mathf.Clamp(startAudioTime, 0f, clipLength - 0.01f) : 0f;
            _audioSource.Play();
            return;
        }

        if (!_audioSource.isPlaying) return;

        // 일시적 프리징/백그라운드 복귀 등으로 크게 어긋났을 때만 사운드 위치를 영상에 맞춰 WebM 디코더 튐을 방지합니다.
        float leadIn = Mathf.Max(0f, _audioLeadIn);
        double audioElapsed = (double)_audioSource.timeSamples / _audioSource.clip.frequency - leadIn;
        if (Mathf.Abs((float)(audioElapsed - videoPlayer.time)) > 0.35f && Time.unscaledTime - _lastSyncTime >= 0.5f)
        {
            _lastSyncTime = Time.unscaledTime;
            float targetAudioTime = (float)videoPlayer.time + leadIn;
            float clipLength = _audioSource.clip.length;
            if (targetAudioTime >= 0f && targetAudioTime < clipLength - 0.05f)
            {
                _audioSource.time = targetAudioTime;
            }
        }
    }

    void OnVideoEnd(VideoPlayer vp)
    {
        StartSceneTransition();
    }

    void OnVideoError(VideoPlayer vp, string message)
    {
        Debug.LogWarning($"[CIPlay] 비디오 재생 오류로 다음 씬으로 이동합니다: {message}");
        StartSceneTransition();
    }

    public void StartSceneTransition()
    {
        if (isTransitioning) return;
        if (string.IsNullOrWhiteSpace(nextSceneName)) return;

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogWarning($"'{nextSceneName}' 씬을 찾을 수 없습니다. Build Settings를 확인해주세요.");
            return;
        }

        isTransitioning = true;
        StartCoroutine(FadeOutAndLoadScene());
    }

    private void CreateFadeOverlay()
    {
        // 최상단 렌더링을 위한 임시 캔버스 생성
        GameObject canvasObj = new GameObject("AutoFadeCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999; // 모든 UI보다 위에 표시

        // 화면 전체를 덮는 단색 Image 생성
        GameObject imageObj = new GameObject("FadePanel");
        imageObj.transform.SetParent(canvasObj.transform, false);

        fadeImage = imageObj.AddComponent<Image>();
        fadeImage.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);
        fadeImage.raycastTarget = false;

        RectTransform rect = fadeImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private IEnumerator FadeOutAndLoadScene()
    {
        if (fadeImage == null)
        {
            CreateFadeOverlay();
        }

        Color c = fadeColor;
        float startVolume = _audioSource != null ? _audioSource.volume : 0f;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            c.a = t;
            fadeImage.color = c;
            if (_audioSource != null && _audioSource.isPlaying)
            {
                _audioSource.volume = Mathf.Lerp(startVolume, 0f, t);
            }
            yield return null;
        }

        c.a = 1f;
        fadeImage.color = c;
        if (_audioSource != null)
        {
            _audioSource.volume = 0f;
            _audioSource.Stop();
        }

        ReleaseVideoResources();
        SceneManager.LoadScene(nextSceneName);
    }

    private void ReleaseVideoResources()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoEnd;
            videoPlayer.errorReceived -= OnVideoError;
            RenderTexture rt = videoPlayer.targetTexture;
            if (videoPlayer.isPlaying)
                videoPlayer.Stop();
            videoPlayer.targetTexture = null;
            if (rt != null)
                rt.Release();
        }
    }

    private void OnDestroy()
    {
        ReleaseVideoResources();
    }
}
