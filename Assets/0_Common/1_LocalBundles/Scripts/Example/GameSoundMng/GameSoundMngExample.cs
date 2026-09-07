using KGSHLib;
using UnityEngine;

/// <summary>
/// KGSHLib.GameSoundMng 사용 예제입니다.
/// </summary>
/// <remarks>
/// 역할:
/// 인스펙터 <c>GameSoundList</c> 의 클립 이름(<c>AudioClip.name</c>)으로 BGM/효과음을 재생합니다.
/// 볼륨은 마스터 / 배경음 / 효과음으로 나뉩니다. 실제 출력은 <c>마스터 × 채널</c> 입니다.
/// 본편 <c>HSoundMng</c> 는 쓰지 않습니다. DLL API만 보여 줍니다.
///
/// 동작:
/// 1. <c>Play(clipName, loop, isBgm)</c> — isBgm 이 true 면 BGM 채널, false 면 효과음 채널.
/// 2. <c>SetMasterVolume</c> 은 채널 슬라이더 값을 바꾸지 않고 재생 중인 출력만 다시 맞춥니다.
/// 3. <c>SetVolume(v, true/false)</c> 는 BGM 또는 SFX 슬라이더를 저장합니다.
/// 4. BGM <c>Stop</c>/<c>Pause</c> 는 서서히 줄인 뒤 끊고, <c>Resume</c> 은 이어서 다시 키웁니다. 효과음은 즉시입니다.
///
/// 이 씬에서 확인하는 것:
/// - 마스터를 내려도 BGM/SFX 슬라이더 숫자는 그대로인지
/// - 실제 출력 라벨(마스터×채널)과 귀로 들리는 크기가 같이 변하는지
/// - BGM 루프 재생/잠시 멈춤/이어 재생/정지, SFX 한 번 재생
///
/// 사용 위치:
/// 씬 <c>Assets/Scenes/Example/GameSoundMng.unity</c> 만 Play 합니다.
/// 본편 빌드에는 넣지 않습니다. HUD는 <see cref="GameSoundMngExampleHud"/> 입니다.
/// </remarks>
public class GameSoundMngExample : GameSoundMng<GameSoundMngExample>
{
    public const string BgmClipName = "E_BGM_TESTBGM";
    public const string SfxClipName = "3 EatBullet";

    /// <summary>싱글톤 생성자. 외부에서 new 하지 않습니다.</summary>
    protected GameSoundMngExample() { }

    /// <summary>Unity 생성 직후. 이 예제에서는 할 일이 없습니다.</summary>
    void Awake()
    {
    }

    /// <summary>시작 시 예제를 준비합니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>매 프레임. 이 예제에서는 할 일이 없습니다.</summary>
    void Update()
    {
    }

    /// <summary>파괴 시 DLL 캐시를 비우고 Destroy 를 호출합니다.</summary>
    protected override void OnDestroy()
    {
        base.OnDestroy();
        Destroy();
    }

    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>준비. 클립은 인스펙터 GameSoundList 에 이미 있습니다.</summary>
    public void Initialized()
    {
    }

    /// <summary>정리. 이 예제에서는 할 일이 없습니다.</summary>
    public void Destroy()
    {
    }

    /// <summary>마스터 × BGM 슬라이더의 실제 출력값을 반환합니다.</summary>
    public float GetEffectiveBgm()
    {
        return EffectiveBgmVolume;
    }

    /// <summary>마스터 × SFX 슬라이더의 실제 출력값을 반환합니다.</summary>
    public float GetEffectiveSfx()
    {
        return EffectiveSfxVolume;
    }

    //[오버라이드 함수]======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================


    //[버튼 정의 함수]=======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>테스트 BGM 을 루프로 재생합니다.</summary>
    public void PlayBgm()
    {
        Play(BgmClipName, true, true);
    }

    /// <summary>BGM 을 페이드 후 정지합니다.</summary>
    public void StopBgm()
    {
        Stop(true);
    }

    /// <summary>BGM 을 페이드 후 잠시 멈춥니다.</summary>
    public void PauseBgm()
    {
        Pause(true);
    }

    /// <summary>멈춘 BGM 을 페이드 인으로 이어 재생합니다.</summary>
    public void ResumeBgm()
    {
        Resume(true);
    }

    /// <summary>효과음을 한 번 재생합니다.</summary>
    public void PlaySfx()
    {
        Play(SfxClipName, false, false);
    }
}
