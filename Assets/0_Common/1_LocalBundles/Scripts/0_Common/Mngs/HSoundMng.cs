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
    public const string EatCell1 = "1 EatCell_1";
    public const string EatCell2 = "1 EatCell_2";
    public const string ShotBullet = "2 ShotBullet";
    public const string EatBullet = "3 EatBullet";
    public const string SlimeEat1 = "4 SliemEat_1";
    public const string SlimeEat2 = "4 SlimeEat_2";
    public const string ChildCellEat = "5 ChildCellEat";
    public const string LandMineTouch = "6 LandMine Touch";
    public const string LandMineCellEat = "7 LandMine_CellEat";
    public const string LandMineShot = "8 LandMine_shot";
    public const string SlimeCloneAttack = "9 Slime_CloneAttack";
    public const string Die = "10 Die";
    public const string BgmTest = "E_BGM_TESTBGM";
    public const string Open = "Open";
    public const string ScrollSound = "ScrollSound";
    public const string StartButton = "StartButton";
}

// =============================================================================
// 로컬 DB에 저장할 오디오 설정 (HLocalDBMng → Settings / audio)
// =============================================================================
[Serializable]
public class AudioSettingsSave
{
    public float bgmVolume = 1f;
    public float sfxVolume = 1f;
    public bool muteBgm;
    public bool muteSfx;
}

/// <summary>
/// 사운드 매니저 (GameSoundMng DLL 확장).
/// <para>기본 재생: HSoundMng.I.Play(SoundClipNames.EatBullet)</para>
/// <para>BGM: PlayBgm / CrossfadeBgm / StopBgm</para>
/// <para>일시정지: PauseAll / ResumeAll</para>
/// <para>볼륨 저장: SetBgmVolume → SaveSettings()</para>
/// </summary>
public class HSoundMng : GameSoundMng<HSoundMng>
{
    // --- 볼륨·음소거 내부 상태 ---
    float _bgmVolume = 1f;
    float _sfxVolume = 1f;
    bool _muteBgm;
    bool _muteSfx;

    // --- 앱 백그라운드 일시정지 플래그 ---
    bool _pausedByApp;

    // --- BGM 채널 캐시·크로스페이드용 ---
    AudioSource _cachedBgmSource;
    AudioSource _crossfadeBgmSource;
    Coroutine _bgmFadeCoroutine;

    public void Awake()
    {
        EnsureCrossfadeSource();
        LoadSettingsInternal();
    }

    // =========================================================================
    // 재생 / 정지 / 조회
    // =========================================================================

    /// <summary>지정 클립이 재생 중인지 확인</summary>
    /// <param name="clipName">AudioClip.name</param>
    /// <param name="isBgm">true면 BGM 채널만 확인</param>
    public static bool IsPlaying(string clipName, bool isBgm = false)
    {
        if (string.IsNullOrEmpty(clipName))
            return false;

        if (isBgm)
        {
            var bgm = I.GetBgmSource();
            return bgm != null && bgm.clip != null && bgm.clip.name == clipName && bgm.isPlaying;
        }

        foreach (var src in I.GetSfxSources())
        {
            if (src.clip != null && src.clip.name == clipName && src.isPlaying)
                return true;
        }

        return false;
    }

    /// <summary>이름이 일치하는 SFX 채널만 정지 (다른 효과음은 유지)</summary>
    public static void StopSfx(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return;

        foreach (var src in I.GetSfxSources())
        {
            if (src.clip != null && src.clip.name == clipName)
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
        I.Stop(false);
    }

    // =========================================================================
    // BGM 페이드·크로스페이드
    // =========================================================================

    /// <summary>BGM 재생 (페이드 인)</summary>
    /// <param name="fadeIn">0이면 즉시 재생</param>
    public static void PlayBgm(string clipName, float fadeIn = 0.5f)
    {
        I.PlayBgmInternal(clipName, fadeIn);
    }

    /// <summary>BGM 정지 (페이드 아웃 후 Stop)</summary>
    /// <param name="fadeOut">0이면 즉시 정지</param>
    public static void StopBgm(float fadeOut)
    {
        I.StopBgmInternal(fadeOut);
    }

    /// <summary>현재 BGM에서 새 BGM으로 크로스페이드 전환</summary>
    public static void CrossfadeBgm(string clipName, float duration = 1f)
    {
        I.CrossfadeBgmInternal(clipName, duration);
    }

    // =========================================================================
    // 일시정지 / 재개
    // =========================================================================

    public static void PauseAll()
    {
        I.PauseBgmInternal();
        I.PauseSfxInternal();
    }

    public static void ResumeAll()
    {
        if (I._pausedByApp)
            return;

        I.ResumeBgmInternal();
        I.ResumeSfxInternal();
    }

    public static void PauseBgm() => I.PauseBgmInternal();

    public static void ResumeBgm()
    {
        if (I._pausedByApp)
            return;

        I.ResumeBgmInternal();
    }

    public static void PauseSfx() => I.PauseSfxInternal();

    public static void ResumeSfx()
    {
        if (I._pausedByApp)
            return;

        I.ResumeSfxInternal();
    }

    // =========================================================================
    // 음소거 / 볼륨
    // =========================================================================

    /// <summary>BGM·SFX 음소거 설정 (내부 볼륨 값은 유지)</summary>
    public static void SetMute(bool muteSfx, bool muteBgm)
    {
        I._muteSfx = muteSfx;
        I._muteBgm = muteBgm;
        I.ApplyVolumes();
    }

    public static void ToggleMute()
    {
        I._muteSfx = !I._muteSfx;
        I._muteBgm = !I._muteBgm;
        I.ApplyVolumes();
    }

    public static void SetBgmVolume(float volume)
    {
        I._bgmVolume = Mathf.Clamp01(volume);
        I.ApplyVolumes();
    }

    public static void SetSfxVolume(float volume)
    {
        I._sfxVolume = Mathf.Clamp01(volume);
        I.ApplyVolumes();
    }

    public static float GetBgmVolume() => I._bgmVolume;
    public static float GetSfxVolume() => I._sfxVolume;
    public static bool IsBgmMuted() => I._muteBgm;
    public static bool IsSfxMuted() => I._muteSfx;

    // =========================================================================
    // 설정 저장 / 로드 (info.db → Settings / audio)
    // =========================================================================

    public static void LoadSettings()
    {
        if (I != null)
            I.LoadSettingsInternal();
    }

    public static void SaveSettings()
    {
        if (I != null)
            I.SaveSettingsInternal();
    }

    // =========================================================================
    // 앱 생명주기 (백그라운드 진입 시 자동 일시정지)
    // =========================================================================

    void OnApplicationPause(bool pause)
    {
        HandleAppPauseState(pause);
    }

    void OnApplicationFocus(bool hasFocus)
    {
        // 모바일은 OnApplicationPause만 사용
        if (Application.isMobilePlatform)
            return;

        HandleAppPauseState(!hasFocus);
    }

    // =========================================================================
    // 내부 구현
    // =========================================================================

    void LoadSettingsInternal()
    {
        var saved = HLocalDBMng.I.LoadJson<AudioSettingsSave>(LocalDbCategory.Settings, LocalDbRowKey.Audio);
        if (saved == null)
            return;

        _bgmVolume = Mathf.Clamp01(saved.bgmVolume);
        _sfxVolume = Mathf.Clamp01(saved.sfxVolume);
        _muteBgm = saved.muteBgm;
        _muteSfx = saved.muteSfx;
        ApplyVolumes();
    }

    void SaveSettingsInternal()
    {
        HLocalDBMng.I.SaveJson(LocalDbCategory.Settings, LocalDbRowKey.Audio, new AudioSettingsSave
        {
            bgmVolume = _bgmVolume,
            sfxVolume = _sfxVolume,
            muteBgm = _muteBgm,
            muteSfx = _muteSfx
        });
    }

    void ApplyVolumes()
    {
        SetVolume(_muteBgm ? 0f : _bgmVolume, true);
        SetVolume(_muteSfx ? 0f : _sfxVolume, false);
    }

    void HandleAppPauseState(bool shouldPause)
    {
        if (shouldPause)
        {
            if (_pausedByApp)
                return;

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
        if (bgm != null && bgm.isPlaying)
            bgm.Pause();

        if (_crossfadeBgmSource != null && _crossfadeBgmSource.isPlaying)
            _crossfadeBgmSource.Pause();
    }

    void ResumeBgmInternal()
    {
        var bgm = GetBgmSource();
        if (bgm != null)
            bgm.UnPause();

        if (_crossfadeBgmSource != null)
            _crossfadeBgmSource.UnPause();
    }

    void PauseSfxInternal()
    {
        foreach (var src in GetSfxSources())
        {
            if (src.isPlaying)
                src.Pause();
        }
    }

    void ResumeSfxInternal()
    {
        foreach (var src in GetSfxSources())
            src.UnPause();
    }

    /// <summary>DLL BGM 채널. 없으면 한 번만 캐시합니다.</summary>
    AudioSource GetBgmSource()
    {
        if (_cachedBgmSource != null)
            return _cachedBgmSource;

        _cachedBgmSource = GetBgmAudioSource();
        return _cachedBgmSource;
    }

    /// <summary>BGM·크로스페이드용 소스를 제외한 SFX 채널 목록</summary>
    IEnumerable<AudioSource> GetSfxSources()
    {
        var sources = GetEffectAudioSources();
        if (sources == null)
            yield break;

        foreach (var src in sources)
        {
            if (src == null || src == _crossfadeBgmSource)
                continue;

            yield return src;
        }
    }

    void EnsureCrossfadeSource()
    {
        if (_crossfadeBgmSource != null)
            return;

        _crossfadeBgmSource = gameObject.AddComponent<AudioSource>();
        _crossfadeBgmSource.playOnAwake = false;
        _crossfadeBgmSource.loop = true;
    }

    AudioClip FindClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName) || GameSoundList == null)
            return null;

        foreach (var clip in GameSoundList)
        {
            if (clip != null && clip.name == clipName)
                return clip;
        }

        return null;
    }

    float GetEffectiveBgmVolume() => _muteBgm ? 0f : _bgmVolume;

    void PlayBgmInternal(string clipName, float fadeIn)
    {
        StopFadeCoroutine();

        if (fadeIn <= 0f)
        {
            Play(clipName, true, true);
            ApplyBgmSourceVolume(GetBgmSource(), GetEffectiveBgmVolume());
            return;
        }

        Play(clipName, true, true);
        var bgm = GetBgmSource();
        if (bgm == null)
            return;

        _bgmFadeCoroutine = StartCoroutine(FadeVolumeCoroutine(bgm, 0f, GetEffectiveBgmVolume(), fadeIn));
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

        if (_crossfadeBgmSource != null)
            _crossfadeBgmSource.Stop();

        var bgm = GetBgmSource();
        if (bgm != null)
            bgm.Stop();
        _cachedBgmSource = null;
    }

    void CrossfadeBgmInternal(string clipName, float duration)
    {
        StopFadeCoroutine();

        var clip = FindClip(clipName);
        if (clip == null)
        {
            //Debug.LogWarning($"[HSoundMng] CrossfadeBgm clip not found: {clipName}");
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
        if (_bgmFadeCoroutine == null)
            return;

        StopCoroutine(_bgmFadeCoroutine);
        _bgmFadeCoroutine = null;
    }

    IEnumerator FadeVolumeCoroutine(AudioSource source, float from, float to, float duration)
    {
        if (source == null)
            yield break;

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
        if (source == null)
            yield break;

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

            if (fromSource != null)
                fromSource.volume = Mathf.Lerp(fromStart, 0f, t);

            if (toSource != null)
                toSource.volume = Mathf.Lerp(0f, targetVolume, t);

            yield return null;
        }

        // 크로스페이드 완료 후 메인 BGM 채널로 이전 (이후 PauseBgm 등이 정상 동작)
        var clipName = toSource != null && toSource.clip != null ? toSource.clip.name : null;

        if (fromSource != null)
            fromSource.Stop();

        if (toSource != null)
            toSource.Stop();

        _cachedBgmSource = null;

        if (!string.IsNullOrEmpty(clipName))
        {
            Play(clipName, true, true);
            ApplyBgmSourceVolume(GetBgmSource(), targetVolume);
        }

        _bgmFadeCoroutine = null;
    }

    void ApplyBgmSourceVolume(AudioSource source, float volume)
    {
        if (source != null)
            source.volume = volume;
    }
}
