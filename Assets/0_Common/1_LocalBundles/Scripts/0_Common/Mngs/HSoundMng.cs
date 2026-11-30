using System;
using kgsh.debug.log;
using System.Collections;
using System.Collections.Generic;
using KGSHLib;
using UnityEngine;

// =============================================================================
// 사운드 클립 이름 상수 (GameSoundList의 AudioClip.name 과 동일해야 함)
// 사용: HSoundMng.I.Play(SoundClipNames.EatBullet);
// =============================================================================
public static class SoundClipNames
{
    // =========================================================================
    // UI 사운드 (정갈한 딸깍음 및 팝업)
    // =========================================================================
    public const string ButtonClick = "UI_Click";
    public const string Open = "Open";
    public const string ScrollSound = "ScrollSound";
    public const string StageSwitch = "UI_FloorShift";
    public const string StartButton = "StartButton";

    // =========================================================================
    // 플레이어 액션 사운드 슬롯 (사용자 추가 지원: Resources/Sounds 에 넣으면 자동 인식)
    // =========================================================================
    public const string PlayerJump = "Player_Jump";
    public const string PlayerDoubleJump = "Player_DoubleJump";
    public const string PlayerLand = "Player_Land";
    public const string PlayerClimb = "Player_Climb";
    public const string CardPick = "Card_Pick";
    public const string CardPlace = "Card_Place";
    public const string CardRecall = "Card_Recall";
    public const string CardDeny = "Card_Deny";
    public const string PlatformStep = "Platform_Step";
    public const string PlatformBounce = "Platform_Bounce";
    public const string PlatformSuperBounce = "Platform_SuperBounce";
    public const string BoosterLaunch = "Booster_Launch";
    public const string PlatformTeleport = "Platform_Teleport";
    public const string CatapultLaunch = "Catapult_Launch";
    public const string MonsterStomp = "Monster_Stomp";
    public const string CheckpointActivate = "Checkpoint_Activate";
    public const string BridgeSlam = "Bridge_Slam";
    public const string SafetyNetBounce = "SafetyNet_Bounce";
    public const string UpdraftWind = "Updraft_Wind";
    public const string MagnetPull = "Magnet_Pull";
    public const string PlatformSink = "Platform_Sink";
    public const string PlayerHitSpike = "Player_HitSpike";
    public const string PlayerHitMonster = "Player_HitMonster";
    public const string PlayerRespawn = "Player_Respawn";
    public const string LavaSplash = "Lava_Splash";
    public const string WaterSplash = "Water_Splash";
    public const string StageClear = "StageClear";

    // =========================================================================
    // 스킬 / 이펙트 사운드
    // =========================================================================
    public const string ShootMagic = "etfx_shoot_magic";
    public const string ExplosionFireball = "etfx_explosion_fireball";
    public const string ExplosionMagic = "etfx_explosion_magic";
    public const string ShotBullet = "2 ShotBullet";
    public const string LandMineShot = "8 LandMine_shot";
    public const string SlimeCloneAttack = "9 Slime_CloneAttack";
    public const string Die = "10 Die";

    // =========================================================================
    // 배경음 (BGM)
    // =========================================================================
    public const string Bgm = "bgm";
    public const string BgmGame = "bgm_game";
    public const string BgmTest = "E_BGM_TESTBGM";

    // =========================================================================
    // 레거시 / 이전 호환용 상수 (어색한 액션에는 사용 제외 권장)
    // =========================================================================
    public const string EatCell1 = "1 EatCell_1";
    public const string EatCell2 = "1 EatCell_2";
    public const string EatBullet = "3 EatBullet";
    public const string SlimeEat1 = "4 SliemEat_1";
    public const string SlimeEat2 = "4 SlimeEat_2";
    public const string ChildCellEat = "5 ChildCellEat";
    public const string LandMineTouch = "6 LandMine Touch";
    public const string LandMineCellEat = "7 LandMine_CellEat";
}

// =============================================================================
// 로컬 DB에 저장할 오디오 설정 (HLocalDBMng → Settings / audio)
// =============================================================================
[Serializable]
public class AudioSettingsSave
{
    public float bgmVolume = 0.75f;
    public float sfxVolume = 0.85f;
    public bool muteBgm = false;
    public bool muteSfx = false;
}

/// <summary>
/// 사운드 매니저 (GameSoundMng DLL 확장).
/// <para>기본 재생: HSoundMng.PlayEffect(SoundClipNames.EatBullet) 또는 HSoundMng.I.Play(...)</para>
/// <para>BGM: PlayBgmTrack / PlayBgm / CrossfadeBgm / StopBgm</para>
/// <para>일시정지: PauseAll / ResumeAll</para>
/// <para>볼륨 저장: SetBgmVolume → SaveSettings()</para>
/// </summary>
public class HSoundMng : GameSoundMng<HSoundMng>
{
    // --- 볼륨·음소거 내부 상태 ---
    float _bgmVolumeSetting = 0.75f;
    float _sfxVolumeSetting = 0.85f;
    float _lastBgmVolume = 0.75f;
    float _lastSfxVolume = 0.85f;
    bool _muteBgm;
    bool _muteSfx;

    // --- 앱 백그라운드 일시정지 플래그 ---
    bool _pausedByApp;

    // --- BGM 채널 캐시·크로스페이드용 ---
    AudioSource _cachedBgmSource;
    AudioSource _fallbackBgmSource;
    AudioSource _crossfadeBgmSource;
    Coroutine _bgmFadeCoroutine;

    // --- SFX 폴백 풀 (2D 스테레오 다중 재생) ---
    private List<AudioSource> _fallbackSfxSources = new List<AudioSource>();
    private int _fallbackSfxIndex = 0;
    private AudioSource _voiceSource;
    private AudioSource _voiceFadeOutSource;
    private Coroutine _voiceFadeCoroutine;
    private Coroutine _bgmDuckCoroutine;
    private float _currentBgmDuckFactor = 1f;
    private static readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, float> _lastSfxPlayTime = new Dictionary<string, float>();

    private const float VoiceCrossfadeOutDuration = 0.10f;
    private const float VoiceFadeInDuration = 0.02f;
    private const float VoiceBgmDuckFactor = 0.68f;
    private const float VoiceBgmDuckSpeed = 2.6f;

    /// <summary>
    /// 어느 씬에서든 HSoundMng 싱글톤이 없으면 안전하게 생성 및 초기화합니다.
    /// </summary>
    public static HSoundMng EnsureInstance()
    {
        if (I != null) return I;

        var existing = FindFirstObjectByType<HSoundMng>();
        if (existing != null)
        {
            SetSingletonInstance(existing);
            return existing;
        }

        var go = new GameObject("[HSoundMng]");
        var mng = go.AddComponent<HSoundMng>();
        SetSingletonInstance(mng);
        if (Application.isPlaying) DontDestroyOnLoad(go);
        return mng;
    }

    private static void SetSingletonInstance(HSoundMng instance)
    {
        try
        {
            var field = typeof(HSoundMng).BaseType.BaseType.GetField("m_Instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (field != null) field.SetValue(null, instance);
        }
        catch { }
    }

    /// <summary>인게임 BGM(bgm_game)을 쓰는 씬 이름. 그 외 씬(로고/로그인/로비)은 타이틀 BGM(bgm)을 씁니다.</summary>
    public const string GameSceneName = "4_GameScene";

    // 이미 살아있는(DontDestroyOnLoad) 매니저가 있어 스스로 물러난 씬 배치 복제본 여부
    bool _isDuplicate;

    public void Awake()
    {
        // [중복 매니저 방지] 로비 등 씬에 배치된 HSoundMng 가 영구(DontDestroyOnLoad) 매니저의 싱글톤을 가로채면,
        // 이전 매니저가 재생하던 인게임 BGM 이 정지되지 않고 로비 BGM 과 겹쳐 계속 흘러나옵니다.
        // → 영구 매니저가 이미 있으면 그쪽에 클립만 넘기고 이 복제본은 제거합니다.
        var persistent = FindPersistentOther();
        if (persistent != null)
        {
            _isDuplicate = true;
            persistent.AdoptClips(GameSoundList);
            SetSingletonInstance(persistent);
            enabled = false;
            Destroy(gameObject);
            return;
        }

        SetSingletonInstance(this);
        if (Application.isPlaying)
        {
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
        EnsureCrossfadeSource();
        EnsureFallbackSources();
        LoadSettingsInternal();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoadedApplyBgmPolicy;
    }

    void Start()
    {
        if (_isDuplicate) return;
        ApplyBgmPolicy(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    protected override void OnDestroy()
    {
        // 물러난 복제본은 영구 매니저의 싱글톤 캐시를 비우지 않도록 base 정리를 건너뜁니다.
        if (_isDuplicate) return;
        StopAllCoroutines();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoadedApplyBgmPolicy;
        base.OnDestroy();
    }

    HSoundMng FindPersistentOther()
    {
        var all = FindObjectsByType<HSoundMng>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var other in all)
        {
            if (other == null || other == this || other._isDuplicate) continue;
            if (other.gameObject.scene.buildIndex == -1 && other.gameObject.scene != gameObject.scene)
                return other; // DontDestroyOnLoad 씬에 살아있는 매니저
        }
        return null;
    }

    void AdoptClips(List<AudioClip> clips)
    {
        if (clips == null) return;
        foreach (var clip in clips) RegisterClipInternal(clip);
    }

    void OnSceneLoadedApplyBgmPolicy(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode != UnityEngine.SceneManagement.LoadSceneMode.Single) return;
        ApplyBgmPolicy(scene.name);
    }

    /// <summary>
    /// 씬별 BGM 정책: 4_GameScene 은 GameScene.Start 에서 bgm_game 으로 전환하고,
    /// 그 외 씬(로고/로그인/타이틀·로비)은 항상 타이틀 BGM(bgm)으로 되돌립니다.
    /// </summary>
    void ApplyBgmPolicy(string sceneName)
    {
        // [리뉴얼] 5_RenewGameScene도 게임 씬으로 취급 (타이틀 BGM으로 되돌리지 않음)
        if (sceneName == GameSceneName || HRenewSceneNames.IsGameScene(sceneName)) return;
        PlayBgmInternal(SoundClipNames.Bgm, 1.0f);
    }

    // =========================================================================
    // 재생 / 정지 / 조회
    // =========================================================================

    /// <summary>효과음 단발 재생 (인스턴스가 없으면 자동 생성 후 안전 재생)</summary>
    public static void PlayEffect(string clipName) => PlayEffect(clipName, 1f);

    /// <summary>볼륨 배율을 지정해 효과음을 단발 재생합니다.</summary>
    public static void PlayEffect(string clipName, float volumeScale)
    {
        if (string.IsNullOrEmpty(clipName)) return;
        var inst = EnsureInstance();
        if (inst != null)
        {
            inst.PlayClipSafe(clipName, false, false, volumeScale);
        }
    }

    /// <summary>표준 UI 버튼 딸깍 클릭음 재생</summary>
    public static void PlayButtonClick()
    {
        PlayEffect(SoundClipNames.ButtonClick);
    }

    /// <summary>지정된 이름의 사운드 클립이 존재하는지 여부 확인</summary>
    public static bool HasClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return false;
        var inst = EnsureInstance();
        return inst != null && inst.FindClip(clipName) != null;
    }

    /// <summary>클립이 존재할 때만 안전하게 재생 (없으면 무음)</summary>
    public static void PlayEffectIfExists(string clipName) => PlayEffectIfExists(clipName, 1f);

    /// <summary>클립이 존재할 때만 지정한 볼륨 배율로 안전하게 재생 (없으면 무음)</summary>
    public static void PlayEffectIfExists(string clipName, float volumeScale)
    {
        if (string.IsNullOrEmpty(clipName)) return;
        var inst = EnsureInstance();
        if (inst != null && inst.FindClip(clipName) != null)
        {
            inst.PlayClipSafe(clipName, false, false, volumeScale);
        }
    }

    /// <summary>현재 캐릭터/내레이션 음성이 재생 중인지 반환합니다.</summary>
    public static bool IsVoicePlaying() => I != null && I._voiceSource != null && I._voiceSource.isPlaying;

    /// <summary>AudioClip 객체 직접 안전 재생</summary>
    public void PlayClipSafe(AudioClip clip)
    {
        if (clip == null) return;
        if (!TryAcquireSfxSlot(clip.name)) return;
        var src = AcquireSfxSource();
        if (src != null)
        {
            src.pitch = 1f;
            src.mute = _muteSfx;
            src.volume = _muteSfx ? 0f : _sfxVolumeSetting;
            src.PlayOneShot(clip);
        }
    }

    /// <summary>캐릭터/튜토리얼/인트로 음성 재생 (이전 음성을 부드럽게 페이드아웃하며 크로스페이드)</summary>
    public static void PlayVoice(string clipName, float volumeScale = 1f)
    {
        if (string.IsNullOrEmpty(clipName)) return;
        HSoundMng inst = EnsureInstance();
        if (inst == null || inst._muteSfx) return;

        AudioClip clip = inst.FindClip(clipName);
        if (clip == null) return;

        inst.EnsureFallbackSources();
        if (inst._voiceSource == null) return;

        if (inst._voiceFadeCoroutine != null)
        {
            inst.StopCoroutine(inst._voiceFadeCoroutine);
            inst._voiceFadeCoroutine = null;
        }

        // 이전 음성이 재생 중이면 페이드아웃 전용 소스로 넘겨 클릭음 없이 0.10초간 감쇠
        if (inst._voiceSource.isPlaying && inst._voiceFadeOutSource != null)
        {
            var prev = inst._voiceSource;
            inst._voiceSource = inst._voiceFadeOutSource;
            inst._voiceFadeOutSource = prev;
        }
        else if (inst._voiceFadeOutSource != null && inst._voiceFadeOutSource.isPlaying)
        {
            inst._voiceFadeOutSource.Stop();
        }

        float targetVol = Mathf.Clamp01(inst._sfxVolumeSetting * volumeScale);
        inst._voiceSource.Stop();
        inst._voiceSource.clip = clip;
        inst._voiceSource.volume = 0f;
        inst._voiceSource.mute = inst._muteSfx;
        inst._voiceSource.Play();

        inst._voiceFadeCoroutine = inst.StartCoroutine(inst.CrossfadeVoiceCoroutine(targetVol));
        inst.EnsureBgmDuckingRunning();
    }

    /// <summary>스테이지 클리어 등 중요한 순간의 동기 로드 지연을 막기 위해 오디오 클립을 미리 메모리에 적재합니다.</summary>
    public static void PreloadClips(params string[] clipNames)
    {
        if (clipNames == null || clipNames.Length == 0) return;
        HSoundMng inst = EnsureInstance();
        if (inst == null) return;

        for (int i = 0; i < clipNames.Length; i++)
        {
            string name = clipNames[i];
            if (string.IsNullOrEmpty(name)) continue;
            AudioClip clip = inst.FindClip(name);
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }
    }

    /// <summary>현재 재생 중인 음성을 부드럽게 페이드아웃하며 정지</summary>
    public static void StopVoice()
    {
        if (I == null) return;
        if (I._voiceFadeCoroutine != null)
        {
            I.StopCoroutine(I._voiceFadeCoroutine);
            I._voiceFadeCoroutine = null;
        }
        bool anyPlaying = (I._voiceSource != null && I._voiceSource.isPlaying) ||
                          (I._voiceFadeOutSource != null && I._voiceFadeOutSource.isPlaying);
        if (anyPlaying)
        {
            I._voiceFadeCoroutine = I.StartCoroutine(I.FadeOutAllVoicesCoroutine());
        }
    }

    /// <summary>BGM 안전 재생 (동일 트랙 재생 중이면 볼륨만 동기화)</summary>
    public static void PlayBgmTrack(string clipName = "bgm", float fadeIn = 0.5f)
    {
        var inst = EnsureInstance();
        if (inst != null)
        {
            inst.PlayBgmInternal(clipName, fadeIn);
        }
    }

    /// <summary>지정 클립이 재생 중인지 확인</summary>
    public static bool IsPlaying(string clipName, bool isBgm = false)
    {
        if (string.IsNullOrEmpty(clipName) || I == null)
            return false;

        if (isBgm)
        {
            var bgm = I.GetBgmSource();
            return bgm != null && bgm.clip != null && bgm.clip.name == clipName && bgm.isPlaying;
        }

        foreach (var src in I.GetSfxSources())
        {
            if (src != null && src.clip != null && src.clip.name == clipName && src.isPlaying)
                return true;
        }

        return false;
    }

    /// <summary>이름이 일치하는 SFX 채널만 정지 (다른 효과음은 유지)</summary>
    public static void StopSfx(string clipName)
    {
        if (string.IsNullOrEmpty(clipName) || I == null)
            return;

        foreach (var src in I.GetSfxSources())
        {
            if (src != null && src.clip != null && src.clip.name == clipName)
                src.Stop();
        }
    }

    /// <summary>BGM 즉시 정지</summary>
    public static void StopBgm()
    {
        if (I != null)
            I.StopBgmImmediate();
    }

    /// <summary>모든 SFX 채널 정지</summary>
    public static void StopAllSfx()
    {
        if (I != null)
        {
            if (I._voiceFadeCoroutine != null)
            {
                I.StopCoroutine(I._voiceFadeCoroutine);
                I._voiceFadeCoroutine = null;
            }
            try { I.Stop(false); } catch { }
            if (I._fallbackSfxSources != null)
            {
                foreach (var s in I._fallbackSfxSources)
                {
                    if (s != null) s.Stop();
                }
            }
            if (I._voiceSource != null)
            {
                I._voiceSource.Stop();
            }
            if (I._voiceFadeOutSource != null)
            {
                I._voiceFadeOutSource.Stop();
            }
        }
    }

    // =========================================================================
    // BGM 페이드·크로스페이드
    // =========================================================================

    public static void PlayBgm(string clipName, float fadeIn = 0.5f)
    {
        var inst = EnsureInstance();
        if (inst != null) inst.PlayBgmInternal(clipName, fadeIn);
    }

    public static void StopBgm(float fadeOut)
    {
        if (I != null) I.StopBgmInternal(fadeOut);
    }

    public static void CrossfadeBgm(string clipName, float duration = 1f)
    {
        var inst = EnsureInstance();
        if (inst != null) inst.CrossfadeBgmInternal(clipName, duration);
    }

    // =========================================================================
    // 일시정지 / 재개
    // =========================================================================

    public static void PauseAll()
    {
        if (I == null) return;
        I.PauseBgmInternal();
        I.PauseSfxInternal();
    }

    public static void ResumeAll()
    {
        if (I == null || I._pausedByApp) return;
        I.ResumeBgmInternal();
        I.ResumeSfxInternal();
    }

    public static void PauseBgm() => I?.PauseBgmInternal();

    public static void ResumeBgm()
    {
        if (I == null || I._pausedByApp) return;
        I.ResumeBgmInternal();
    }

    public static void PauseSfx() => I?.PauseSfxInternal();

    public static void ResumeSfx()
    {
        if (I == null || I._pausedByApp) return;
        I.ResumeSfxInternal();
    }

    // =========================================================================
    // 음소거 / 볼륨
    // =========================================================================

    public static void SetMute(bool muteSfx, bool muteBgm)
    {
        var inst = EnsureInstance();
        if (inst != null)
        {
            inst._muteSfx = muteSfx;
            inst._muteBgm = muteBgm;
            if (!muteSfx && inst._sfxVolumeSetting <= 0.001f)
                inst._sfxVolumeSetting = inst._lastSfxVolume > 0.001f ? inst._lastSfxVolume : 0.85f;
            if (!muteBgm && inst._bgmVolumeSetting <= 0.001f)
                inst._bgmVolumeSetting = inst._lastBgmVolume > 0.001f ? inst._lastBgmVolume : 0.75f;
            inst.ApplyVolumes();
            inst.SaveSettingsInternal();
        }
    }

    public static void SetBgmMute(bool mute)
    {
        var inst = EnsureInstance();
        if (inst != null)
        {
            inst._muteBgm = mute;
            if (!mute && inst._bgmVolumeSetting <= 0.001f)
                inst._bgmVolumeSetting = inst._lastBgmVolume > 0.001f ? inst._lastBgmVolume : 0.75f;
            inst.ApplyVolumes();
            inst.SaveSettingsInternal();
        }
    }

    public static void SetSfxMute(bool mute)
    {
        var inst = EnsureInstance();
        if (inst != null)
        {
            inst._muteSfx = mute;
            if (!mute && inst._sfxVolumeSetting <= 0.001f)
                inst._sfxVolumeSetting = inst._lastSfxVolume > 0.001f ? inst._lastSfxVolume : 0.85f;
            inst.ApplyVolumes();
            inst.SaveSettingsInternal();
        }
    }

    public static void ToggleMute()
    {
        var inst = EnsureInstance();
        if (inst != null)
        {
            SetMute(!inst._muteSfx, !inst._muteBgm);
        }
    }

    public static void SetBgmVolume(float volume)
    {
        var inst = EnsureInstance();
        if (inst != null)
        {
            float clamped = Mathf.Clamp01(volume);
            if (clamped > 0.001f)
            {
                inst._bgmVolumeSetting = clamped;
                inst._lastBgmVolume = clamped;
                inst._muteBgm = false;
            }
            else
            {
                inst._bgmVolumeSetting = 0f;
                inst._muteBgm = true;
            }
            inst.ApplyVolumes();
            inst.SaveSettingsInternal();
        }
    }

    public static void SetSfxVolume(float volume)
    {
        var inst = EnsureInstance();
        if (inst != null)
        {
            float clamped = Mathf.Clamp01(volume);
            if (clamped > 0.001f)
            {
                inst._sfxVolumeSetting = clamped;
                inst._lastSfxVolume = clamped;
                inst._muteSfx = false;
            }
            else
            {
                inst._sfxVolumeSetting = 0f;
                inst._muteSfx = true;
            }
            inst.ApplyVolumes();
            inst.SaveSettingsInternal();
        }
    }

    public static float GetBgmVolume()
    {
        var inst = I != null ? I : EnsureInstance();
        return inst != null ? inst._bgmVolumeSetting : 0.75f;
    }

    public static float GetSfxVolume()
    {
        var inst = I != null ? I : EnsureInstance();
        return inst != null ? inst._sfxVolumeSetting : 0.85f;
    }

    public static bool IsBgmMuted()
    {
        var inst = I != null ? I : EnsureInstance();
        return inst != null && inst._muteBgm;
    }

    public static bool IsSfxMuted()
    {
        var inst = I != null ? I : EnsureInstance();
        return inst != null && inst._muteSfx;
    }

    // =========================================================================
    // 설정 저장 / 로드 (info.db → Settings / audio 및 PlayerPrefs)
    // =========================================================================

    public static void LoadSettings()
    {
        EnsureInstance()?.LoadSettingsInternal();
    }

    public static void SaveSettings()
    {
        EnsureInstance()?.SaveSettingsInternal();
    }

    // =========================================================================
    // 내부 구현
    // =========================================================================

    void LoadSettingsInternal()
    {
        try
        {
            if (HLocalDBMng.I != null)
            {
                var saved = HLocalDBMng.I.LoadJson<AudioSettingsSave>(LocalDbCategory.Settings, LocalDbRowKey.Audio);
                if (saved != null)
                {
                    _bgmVolumeSetting = Mathf.Clamp01(saved.bgmVolume);
                    _sfxVolumeSetting = Mathf.Clamp01(saved.sfxVolume);
                    if (_bgmVolumeSetting > 0.001f) _lastBgmVolume = _bgmVolumeSetting;
                    if (_sfxVolumeSetting > 0.001f) _lastSfxVolume = _sfxVolumeSetting;
                    _muteBgm = saved.muteBgm;
                    _muteSfx = saved.muteSfx;
                    ApplyVolumes();
                    return;
                }
            }
        }
        catch { }

        // PlayerPrefs 폴백
        _bgmVolumeSetting = Mathf.Clamp01(PlayerPrefs.GetFloat("Settings_BgmVolume", 0.75f));
        _sfxVolumeSetting = Mathf.Clamp01(PlayerPrefs.GetFloat("Settings_SfxVolume", 0.85f));
        if (_bgmVolumeSetting > 0.001f) _lastBgmVolume = _bgmVolumeSetting;
        if (_sfxVolumeSetting > 0.001f) _lastSfxVolume = _sfxVolumeSetting;
        _muteBgm = PlayerPrefs.GetInt("Settings_MuteBgm", 0) == 1;
        _muteSfx = PlayerPrefs.GetInt("Settings_MuteSfx", 0) == 1;
        ApplyVolumes();
    }

    void SaveSettingsInternal()
    {
        try
        {
            if (HLocalDBMng.I != null)
            {
                HLocalDBMng.I.SaveJson(LocalDbCategory.Settings, LocalDbRowKey.Audio, new AudioSettingsSave
                {
                    bgmVolume = _bgmVolumeSetting,
                    sfxVolume = _sfxVolumeSetting,
                    muteBgm = _muteBgm,
                    muteSfx = _muteSfx
                });
            }
        }
        catch { }

        PlayerPrefs.SetFloat("Settings_BgmVolume", _bgmVolumeSetting);
        PlayerPrefs.SetFloat("Settings_SfxVolume", _sfxVolumeSetting);
        PlayerPrefs.SetInt("Settings_MuteBgm", _muteBgm ? 1 : 0);
        PlayerPrefs.SetInt("Settings_MuteSfx", _muteSfx ? 1 : 0);
        PlayerPrefs.Save();
    }

    void ApplyVolumes()
    {
        float effBgm = GetEffectiveBgmVolume();
        float effSfx = _muteSfx ? 0f : _sfxVolumeSetting;

        try { SetVolume(effBgm, true); } catch { }
        try { SetVolume(effSfx, false); } catch { }

        if (_bgmFadeCoroutine != null)
            StopFadeCoroutine();

        var bgm = GetBgmSource();
        if (bgm != null)
        {
            bgm.mute = _muteBgm;
            bgm.volume = effBgm;
        }
        if (_crossfadeBgmSource != null)
        {
            _crossfadeBgmSource.mute = _muteBgm;
            _crossfadeBgmSource.volume = effBgm;
        }

        if (_fallbackSfxSources != null)
        {
            foreach (var s in _fallbackSfxSources)
            {
                if (s != null)
                {
                    s.mute = _muteSfx;
                    s.volume = effSfx;
                }
            }
        }
        if (_voiceSource != null)
        {
            _voiceSource.mute = _muteSfx;
            if (_voiceFadeCoroutine == null) _voiceSource.volume = effSfx;
        }
        if (_voiceFadeOutSource != null)
        {
            _voiceFadeOutSource.mute = _muteSfx;
            if (_muteSfx) _voiceFadeOutSource.volume = 0f;
        }
    }

    void EnsureFallbackSources()
    {
        if (_fallbackSfxSources == null || _fallbackSfxSources.Count == 0)
        {
            _fallbackSfxSources = new List<AudioSource>();
            for (int i = 0; i < 10; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = false;
                s.spatialBlend = 0f; // 2D Stereo
                _fallbackSfxSources.Add(s);
            }
        }
        if (_voiceSource == null)
        {
            _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.playOnAwake = false;
            _voiceSource.loop = false;
            _voiceSource.spatialBlend = 0f;
            _voiceSource.volume = _sfxVolumeSetting;
            _voiceSource.mute = _muteSfx;
        }
        if (_voiceFadeOutSource == null)
        {
            _voiceFadeOutSource = gameObject.AddComponent<AudioSource>();
            _voiceFadeOutSource.playOnAwake = false;
            _voiceFadeOutSource.loop = false;
            _voiceFadeOutSource.spatialBlend = 0f;
            _voiceFadeOutSource.volume = 0f;
            _voiceFadeOutSource.mute = _muteSfx;
        }
    }

    public void PlaySafe(string clipName, bool isLoop = false, bool isBgm = false) => PlayClipSafe(clipName, isLoop, isBgm, 1f);
    public void PlayClipSafe(string clipName, bool isLoop = false, bool isBgm = false) => PlayClipSafe(clipName, isLoop, isBgm, 1f);
    public void PlayClipSafe(string clipName, bool isLoop, bool isBgm, float volumeScale)
    {
        if (string.IsNullOrEmpty(clipName)) return;

        if (isBgm)
        {
            PlayBgmInternal(clipName, 0.5f);
            return;
        }

        if (!TryAcquireSfxSlot(clipName)) return;

        var clip = FindClip(clipName);
        if (clip != null)
        {
            var src = AcquireSfxSource();
            if (src != null)
            {
                float scale = Mathf.Clamp01(volumeScale * GetNaturalSfxScale(clipName));
                src.pitch = GetNaturalSfxPitch(clipName);
                src.mute = _muteSfx;
                src.volume = _muteSfx ? 0f : Mathf.Clamp01(_sfxVolumeSetting * scale);
                src.PlayOneShot(clip);
            }
            return;
        }

        try
        {
            Play(clipName, isLoop, isBgm);
        }
        catch { }
    }

    AudioSource AcquireSfxSource()
    {
        EnsureFallbackSources();
        if (_fallbackSfxSources == null || _fallbackSfxSources.Count == 0) return null;

        for (int i = 0; i < _fallbackSfxSources.Count; i++)
        {
            int idx = (_fallbackSfxIndex + i) % _fallbackSfxSources.Count;
            var candidate = _fallbackSfxSources[idx];
            if (candidate != null && !candidate.isPlaying)
            {
                _fallbackSfxIndex = (idx + 1) % _fallbackSfxSources.Count;
                return candidate;
            }
        }

        var fallback = _fallbackSfxSources[_fallbackSfxIndex];
        _fallbackSfxIndex = (_fallbackSfxIndex + 1) % _fallbackSfxSources.Count;
        return fallback;
    }

    static bool TryAcquireSfxSlot(string clipName)
    {
        float now = Time.unscaledTime;
        float minInterval = GetSfxCooldown(clipName);
        if (_lastSfxPlayTime.TryGetValue(clipName, out float lastTime) && now - lastTime < minInterval)
        {
            return false;
        }
        _lastSfxPlayTime[clipName] = now;
        return true;
    }

    static float GetSfxCooldown(string clipName)
    {
        switch (clipName)
        {
            case SoundClipNames.PlayerLand:
            case SoundClipNames.PlatformStep:
            case SoundClipNames.PlatformBounce:
            case "Platform_Trampoline":
            case SoundClipNames.CardPick:
            case SoundClipNames.CardPlace:
                return 0.15f;
            case SoundClipNames.BridgeSlam:
                return 0.08f;
            case SoundClipNames.CardDeny:
                return 0.18f;
            case SoundClipNames.PlatformSink:
                return 0.35f;
            case SoundClipNames.UpdraftWind:
            case SoundClipNames.MagnetPull:
                return 0.45f;
            default:
                return 0.06f;
        }
    }

    static float GetNaturalSfxScale(string clipName)
    {
        switch (clipName)
        {
            case SoundClipNames.PlatformStep: return 0.42f;
            case SoundClipNames.PlayerLand: return 0.58f;
            case SoundClipNames.PlayerClimb: return 0.50f;
            case SoundClipNames.CardPick: return 0.48f;
            case SoundClipNames.CardRecall: return 0.45f;
            case SoundClipNames.ButtonClick: return 0.85f;
            case SoundClipNames.Open: return 0.90f;
            case SoundClipNames.ScrollSound: return 0.72f;
            case SoundClipNames.StageSwitch: return 0.90f;
            case SoundClipNames.CardDeny: return 0.45f;
            case SoundClipNames.StartButton: return 0.95f;
            case SoundClipNames.PlayerJump: return 0.40f;
            case SoundClipNames.PlayerDoubleJump: return 0.36f;
            case SoundClipNames.PlatformBounce: return 0.50f;
            case "Platform_Trampoline": return 0.55f;
            case SoundClipNames.CardPlace:
            case SoundClipNames.BridgeSlam: return 0.50f;
            case SoundClipNames.PlatformSink: return 0.62f;
            case SoundClipNames.UpdraftWind: return 0.42f;
            case SoundClipNames.MagnetPull: return 0.36f;
            case SoundClipNames.PlatformSuperBounce: return 0.58f;
            case SoundClipNames.SafetyNetBounce: return 0.48f;
            case SoundClipNames.MonsterStomp:
            case SoundClipNames.CheckpointActivate: return 0.55f;
            case SoundClipNames.PlayerRespawn: return 0.48f;
            case SoundClipNames.PlayerHitSpike: return 0.58f;
            case SoundClipNames.PlayerHitMonster: return 0.54f;
            case SoundClipNames.LavaSplash: return 0.58f;
            case SoundClipNames.WaterSplash: return 0.50f;
            case "Intro_BookOpen": return 0.85f;
            case "Intro_AbyssFall":
            case "Intro_CrashLand":
            case "Intro_CardAwaken": return 0.58f;
            case "Ending_GateEscape": return 0.72f;
            case "Ending_PeacefulBreeze": return 0.55f;
            default: return 1.0f;
        }
    }

    static float GetNaturalSfxPitch(string clipName)
    {
        switch (clipName)
        {
            case SoundClipNames.ButtonClick:
                return UnityEngine.Random.Range(0.96f, 1.02f);
            case SoundClipNames.Open:
                return 0.98f;
            case SoundClipNames.ScrollSound:
                return UnityEngine.Random.Range(0.88f, 0.94f);
            case SoundClipNames.StageSwitch:
                return UnityEngine.Random.Range(0.95f, 1.03f);
            case SoundClipNames.StartButton:
                return 0.98f;
            case SoundClipNames.PlayerJump:
                return UnityEngine.Random.Range(1.08f, 1.15f);
            case SoundClipNames.PlayerDoubleJump:
                return 1.14f;
            case SoundClipNames.CardPick:
                return 1.18f;
            case SoundClipNames.CardRecall:
                return 0.92f;
            case SoundClipNames.CardDeny:
                return 0.78f;
            case SoundClipNames.PlayerLand:
            case SoundClipNames.PlatformStep:
            case SoundClipNames.PlayerClimb:
            case SoundClipNames.BridgeSlam:
            case SoundClipNames.MonsterStomp:
                return UnityEngine.Random.Range(0.96f, 1.04f);
            default:
                return 1.0f;
        }
    }

    /// <summary>런타임 효과음 키를 실제 검증된 기존 음원(StarterAssets / etfx / 원본 UI)으로 매핑합니다.</summary>
    static string ResolveAliasClipName(string clipName)
    {
        switch (clipName)
        {
            case SoundClipNames.StartButton: return "UI_DungeonStart";
            case SoundClipNames.PlayerJump: return "etfx_shoot_mystic";
            case SoundClipNames.PlayerDoubleJump: return "etfx_explosion_sparkle2";
            case SoundClipNames.CardPick: return SoundClipNames.ScrollSound;
            case SoundClipNames.CardPlace: return "etfx_explosion_magic";
            case SoundClipNames.CardRecall: return SoundClipNames.ScrollSound;
            case SoundClipNames.CardDeny: return "etfx_target_hit";
            case SoundClipNames.PlatformBounce: return "etfx_explosion_slime";
            case SoundClipNames.PlatformSuperBounce:
            case "Platform_Trampoline": return "etfx_explosion_slime2";
            case SoundClipNames.BoosterLaunch: return "etfx_shoot_energy01";
            case SoundClipNames.PlatformTeleport: return "etfx_explosion_mystic";
            case SoundClipNames.CatapultLaunch: return "etfx_shoot_grenade";
            case SoundClipNames.MonsterStomp: return "etfx_explosion_poof";
            case SoundClipNames.CheckpointActivate: return "etfx_explosion_sparkle3";
            case SoundClipNames.BridgeSlam: return "etfx_explosion_dark01";
            case SoundClipNames.SafetyNetBounce: return "etfx_explosion_liquid";
            case SoundClipNames.UpdraftWind: return "etfx_shoot_magic";
            case SoundClipNames.MagnetPull: return "etfx_shoot_energybig";
            case SoundClipNames.PlatformSink: return "etfx_explosion_lava";
            case SoundClipNames.PlayerHitSpike: return "etfx_target_hit";
            case SoundClipNames.PlayerHitMonster: return "etfx_explosion_dark02";
            case SoundClipNames.PlayerRespawn: return "etfx_explosion_mystic02";
            case SoundClipNames.LavaSplash: return "etfx_explosion_fireball";
            case SoundClipNames.WaterSplash: return "etfx_explosion_liquid";
            default: return clipName;
        }
    }

    IEnumerator CrossfadeVoiceCoroutine(float targetVolume)
    {
        float outStart = _voiceFadeOutSource != null ? _voiceFadeOutSource.volume : 0f;
        bool hasFadeOut = _voiceFadeOutSource != null && _voiceFadeOutSource.isPlaying && outStart > 0.001f;
        float total = Mathf.Max(VoiceFadeInDuration, hasFadeOut ? VoiceCrossfadeOutDuration : VoiceFadeInDuration);
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;
            if (_voiceSource != null)
            {
                float inT = Mathf.Clamp01(elapsed / VoiceFadeInDuration);
                _voiceSource.volume = Mathf.Lerp(0f, _muteSfx ? 0f : targetVolume, inT);
            }
            if (hasFadeOut && _voiceFadeOutSource != null)
            {
                float outT = Mathf.Clamp01(elapsed / VoiceCrossfadeOutDuration);
                _voiceFadeOutSource.volume = Mathf.Lerp(outStart, 0f, outT);
            }
            yield return null;
        }

        if (_voiceSource != null) _voiceSource.volume = _muteSfx ? 0f : targetVolume;
        if (_voiceFadeOutSource != null)
        {
            _voiceFadeOutSource.Stop();
            _voiceFadeOutSource.volume = 0f;
        }
        _voiceFadeCoroutine = null;
    }

    IEnumerator FadeOutAllVoicesCoroutine()
    {
        float startA = _voiceSource != null && _voiceSource.isPlaying ? _voiceSource.volume : 0f;
        float startB = _voiceFadeOutSource != null && _voiceFadeOutSource.isPlaying ? _voiceFadeOutSource.volume : 0f;
        float elapsed = 0f;

        while (elapsed < VoiceCrossfadeOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / VoiceCrossfadeOutDuration);
            if (_voiceSource != null && startA > 0f) _voiceSource.volume = Mathf.Lerp(startA, 0f, t);
            if (_voiceFadeOutSource != null && startB > 0f) _voiceFadeOutSource.volume = Mathf.Lerp(startB, 0f, t);
            yield return null;
        }

        if (_voiceSource != null) { _voiceSource.Stop(); _voiceSource.volume = 0f; }
        if (_voiceFadeOutSource != null) { _voiceFadeOutSource.Stop(); _voiceFadeOutSource.volume = 0f; }
        _voiceFadeCoroutine = null;
    }

    void EnsureBgmDuckingRunning()
    {
        if (_bgmDuckCoroutine == null)
        {
            _bgmDuckCoroutine = StartCoroutine(BgmDuckCoroutine());
        }
    }

    IEnumerator BgmDuckCoroutine()
    {
        while (true)
        {
            bool speaking = (_voiceSource != null && _voiceSource.isPlaying) ||
                            (_voiceFadeOutSource != null && _voiceFadeOutSource.isPlaying);
            float targetDuck = speaking ? VoiceBgmDuckFactor : 1f;
            _currentBgmDuckFactor = Mathf.MoveTowards(_currentBgmDuckFactor, targetDuck, Time.unscaledDeltaTime * VoiceBgmDuckSpeed);

            if (_bgmFadeCoroutine == null)
            {
                var bgm = GetBgmSource();
                if (bgm != null) bgm.volume = GetEffectiveBgmVolume();
            }

            if (!speaking && Mathf.Approximately(_currentBgmDuckFactor, 1f))
            {
                _currentBgmDuckFactor = 1f;
                break;
            }
            yield return null;
        }
        _bgmDuckCoroutine = null;
    }

    void HandleAppPauseState(bool shouldPause)
    {
        if (shouldPause)
        {
            if (_pausedByApp) return;
            _pausedByApp = true;
            PauseBgmInternal();
            PauseSfxInternal();
        }
        else if (_pausedByApp)
        {
            _pausedByApp = false;
            ResumeBgmInternal();
            ResumeSfxInternal();
        }
    }

    void PauseBgmInternal()
    {
        var bgm = GetBgmSource();
        if (bgm != null && bgm.isPlaying) bgm.Pause();
        if (_crossfadeBgmSource != null && _crossfadeBgmSource.isPlaying) _crossfadeBgmSource.Pause();
    }

    void ResumeBgmInternal()
    {
        var bgm = GetBgmSource();
        if (bgm != null) bgm.UnPause();
        if (_crossfadeBgmSource != null) _crossfadeBgmSource.UnPause();
    }

    void PauseSfxInternal()
    {
        foreach (var src in GetSfxSources())
        {
            if (src != null && src.isPlaying) src.Pause();
        }
    }

    void ResumeSfxInternal()
    {
        foreach (var src in GetSfxSources())
        {
            if (src != null) src.UnPause();
        }
    }

    AudioSource GetBgmSource()
    {
        if (_cachedBgmSource != null) return _cachedBgmSource;

        try { _cachedBgmSource = GetBgmAudioSource(); } catch { }

        if (_cachedBgmSource == null)
        {
            if (_fallbackBgmSource == null)
            {
                _fallbackBgmSource = gameObject.AddComponent<AudioSource>();
                _fallbackBgmSource.playOnAwake = false;
                _fallbackBgmSource.loop = true;
                _fallbackBgmSource.spatialBlend = 0f; // 2D Stereo
            }
            _cachedBgmSource = _fallbackBgmSource;
        }
        return _cachedBgmSource;
    }

    IEnumerable<AudioSource> GetSfxSources()
    {
        List<AudioSource> sources = null;
        try { sources = GetEffectAudioSources(); } catch { }

        if (sources != null)
        {
            foreach (var src in sources)
            {
                if (src == null || src == _crossfadeBgmSource || src == _cachedBgmSource) continue;
                yield return src;
            }
        }

        if (_fallbackSfxSources != null)
        {
            foreach (var s in _fallbackSfxSources)
            {
                if (s != null) yield return s;
            }
        }
        if (_voiceSource != null) yield return _voiceSource;
        if (_voiceFadeOutSource != null) yield return _voiceFadeOutSource;
    }

    void EnsureCrossfadeSource()
    {
        if (_crossfadeBgmSource != null) return;
        _crossfadeBgmSource = gameObject.AddComponent<AudioSource>();
        _crossfadeBgmSource.playOnAwake = false;
        _crossfadeBgmSource.loop = true;
        _crossfadeBgmSource.spatialBlend = 0f; // 2D Stereo
    }

    public AudioClip FindClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return null;

        if (_clipCache.TryGetValue(clipName, out var cached) && cached != null)
            return cached;

        string resolvedName = ResolveAliasClipName(clipName);

        if (GameSoundList != null)
        {
            foreach (var clip in GameSoundList)
            {
                if (clip != null && clip.name == resolvedName)
                {
                    _clipCache[clipName] = clip;
                    return clip;
                }
            }
        }

        var resClip = Resources.Load<AudioClip>("Sounds/" + resolvedName);
        if (resClip != null)
        {
            RegisterClipInternal(resClip);
            _clipCache[clipName] = resClip;
            return resClip;
        }

        #if UNITY_EDITOR
        string[] exts = new string[] { ".ogg", ".mp3", ".wav" };
        foreach (var ext in exts)
        {
            var p = "Assets/0_Common/1_LocalBundles/Sounds/" + resolvedName + ext;
            var edClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (edClip != null)
            {
                RegisterClipInternal(edClip);
                _clipCache[clipName] = edClip;
                return edClip;
            }
        }
        #endif

        return null;
    }

    void RegisterClipInternal(AudioClip clip)
    {
        if (clip == null) return;
        if (GameSoundList == null) GameSoundList = new List<AudioClip>();
        if (!GameSoundList.Contains(clip))
        {
            GameSoundList.Add(clip);
        }

        try
        {
            var dictField = typeof(HSoundMng).BaseType.GetField("GameSoundObjectList", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (dictField != null)
            {
                var dict = dictField.GetValue(this) as Dictionary<string, AudioClip>;
                if (dict != null)
                {
                    dict[clip.name] = clip;
                }
            }
        }
        catch { }
    }

    float GetEffectiveBgmVolume() => _muteBgm ? 0f : _bgmVolumeSetting * _currentBgmDuckFactor;

    void PlayBgmInternal(string clipName, float fadeIn)
    {
        StopFadeCoroutine();

        var clip = FindClip(clipName);
        if (clip == null)
        {
            DebugMng.I.D($"[HSoundMng] PlayBgm clip not found: {clipName}");
            return;
        }

        // 진행 중이던 크로스페이드 보조 채널이 이전 곡(예: bgm_game)을 계속 재생하지 않도록 정리
        if (_crossfadeBgmSource != null && _crossfadeBgmSource.isPlaying)
        {
            _crossfadeBgmSource.Stop();
            _crossfadeBgmSource.clip = null;
        }

        var bgm = GetBgmSource();
        if (bgm != null)
        {
            bgm.mute = _muteBgm;
            if (bgm.clip == clip && bgm.isPlaying)
            {
                ApplyBgmSourceVolume(bgm, GetEffectiveBgmVolume());
                return;
            }

            bgm.clip = clip;
            bgm.loop = true;
            bgm.spatialBlend = 0f;

            if (fadeIn <= 0f)
            {
                bgm.volume = GetEffectiveBgmVolume();
                bgm.Play();
            }
            else
            {
                bgm.volume = 0f;
                bgm.Play();
                _bgmFadeCoroutine = StartCoroutine(FadeVolumeCoroutine(bgm, 0f, GetEffectiveBgmVolume(), fadeIn));
            }
            return;
        }

        try
        {
            Play(clipName, true, true);
            ApplyBgmSourceVolume(GetBgmSource(), GetEffectiveBgmVolume());
        }
        catch { }
    }

    void StopBgmInternal(float fadeOut)
    {
        StopFadeCoroutine();

        var bgm = GetBgmSource();
        if (bgm == null || !bgm.isPlaying)
        {
            StopBgmImmediate();
            return;
        }

        if (fadeOut <= 0f)
        {
            StopBgmImmediate();
            return;
        }

        _bgmFadeCoroutine = StartCoroutine(FadeOutAndStopCoroutine(bgm, fadeOut));
    }

    void StopBgmImmediate()
    {
        StopFadeCoroutine();

        if (_crossfadeBgmSource != null) _crossfadeBgmSource.Stop();

        var bgm = GetBgmSource();
        if (bgm != null) bgm.Stop();
        _cachedBgmSource = null;
    }

    void CrossfadeBgmInternal(string clipName, float duration)
    {
        StopFadeCoroutine();

        var clip = FindClip(clipName);
        if (clip == null)
        {
            DebugMng.I.D($"[HSoundMng] CrossfadeBgm clip not found: {clipName}");
            return;
        }

        EnsureCrossfadeSource();

        var currentBgm = GetBgmSource();
        var targetVolume = GetEffectiveBgmVolume();

        if (currentBgm == null || !currentBgm.isPlaying)
        {
            PlayBgmInternal(clipName, duration);
            return;
        }

        _crossfadeBgmSource.clip = clip;
        _crossfadeBgmSource.volume = 0f;
        _crossfadeBgmSource.loop = true;
        _crossfadeBgmSource.Play();

        _bgmFadeCoroutine = StartCoroutine(CrossfadeCoroutine(currentBgm, _crossfadeBgmSource, targetVolume, duration));
    }

    void StopFadeCoroutine()
    {
        if (_bgmFadeCoroutine == null) return;
        StopCoroutine(_bgmFadeCoroutine);
        _bgmFadeCoroutine = null;
    }

    IEnumerator FadeVolumeCoroutine(AudioSource source, float from, float to, float duration)
    {
        if (source == null) yield break;

        float elapsed = 0f;
        source.volume = from;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }

        source.volume = to;
        _bgmFadeCoroutine = null;
    }

    IEnumerator FadeOutAndStopCoroutine(AudioSource source, float duration)
    {
        if (source == null) yield break;

        float startVolume = source.volume;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(startVolume, 0f, elapsed / duration);
            yield return null;
        }

        source.Stop();
        source.volume = GetEffectiveBgmVolume();
        _cachedBgmSource = null;
        _bgmFadeCoroutine = null;
    }

    IEnumerator CrossfadeCoroutine(AudioSource fromSource, AudioSource toSource, float targetVolume, float duration)
    {
        float fromStart = fromSource != null ? fromSource.volume : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;

            if (fromSource != null) fromSource.volume = Mathf.Lerp(fromStart, 0f, t);
            if (toSource != null) toSource.volume = Mathf.Lerp(0f, targetVolume, t);

            yield return null;
        }

        var clipName = toSource != null && toSource.clip != null ? toSource.clip.name : null;

        if (fromSource != null) fromSource.Stop();
        if (toSource != null) toSource.Stop();

        _cachedBgmSource = null;

        if (!string.IsNullOrEmpty(clipName))
        {
            PlayBgmInternal(clipName, 0f);
        }

        _bgmFadeCoroutine = null;
    }

    void ApplyBgmSourceVolume(AudioSource source, float volume)
    {
        if (source != null) source.volume = volume;
    }
}
