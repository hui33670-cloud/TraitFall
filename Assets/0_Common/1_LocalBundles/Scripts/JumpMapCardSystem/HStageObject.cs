using UnityEngine;

/// <summary>
/// 스테이지에 배치되는 함정/몹 등 "스테이지 소속 오브젝트"의 공통 기반.
/// - 플레이 중인 스테이지에서만 보이도록 GameScene.ApplyStageVisibility가 일괄 켜고/끕니다.
/// - 스테이지 로드/재시작 시 GameScene이 ResetObject()를 호출해 초기 상태로 되돌립니다.
/// - 프리미티브 파츠 생성과 MaterialPropertyBlock 색칠, 플레이어 즉사 처리 같은 공용 기능을 제공합니다.
/// </summary>
public class HStageObject : MonoBehaviour
{
    [Header("[머티리얼]")]
    [Tooltip("불투명 + 이미션 머티리얼(색은 코드에서 MaterialPropertyBlock으로 지정)")]
    public Material solidMaterial;
    [Tooltip("반투명 머티리얼(불꽃/빛 효과용)")]
    public Material beamMaterial;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private static float _lastKillTime = -10f;
    private MaterialPropertyBlock _block;

    public virtual void ResetObject() { }

    protected virtual void EnsureBaseMaterials()
    {
        if (solidMaterial == null)
        {
            solidMaterial = Resources.Load<Material>("Materials/M_DungeonBrickPlatform")
                ?? Resources.Load<Material>("Materials/M_DungeonAltar");
        }
        if (beamMaterial == null)
        {
            beamMaterial = Resources.Load<Material>("Materials/M_TrapFireAdditive")
                ?? Resources.Load<Material>("Materials/MT_FootDustParticle");
        }
    }

    protected Renderer CreatePart(PrimitiveType primitive, string partName, Transform parent, Vector3 localPosition, Vector3 localScale, bool isTranslucent)
    {
        EnsureBaseMaterials();

        GameObject part = GameObject.CreatePrimitive(primitive);
        part.name = partName;

        var collider = part.GetComponent<Collider>();
        if (collider != null)
        {
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
        }

        part.transform.SetParent(parent != null ? parent : transform, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;

        var rend = part.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        Material mat = isTranslucent ? beamMaterial : solidMaterial;
        if (mat != null) rend.sharedMaterial = mat;
        return rend;
    }

    protected void Paint(Renderer rend, Color color, Color emission)
    {
        if (rend == null) return;
        if (_block == null) _block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, color);
        _block.SetColor(ColorId, color);
        _block.SetColor(EmissionColorId, emission);
        rend.SetPropertyBlock(_block);
    }

    protected static bool TryGetPlayer(Collider other, out HPlatformerPlayer player)
    {
        player = other.GetComponent<HPlatformerPlayer>();
        if (player == null) player = other.GetComponentInParent<HPlatformerPlayer>();
        return player != null;
    }

    /// <summary>플레이어를 지정된 사망 연출과 함께 리스폰시킵니다. 같은 프레임 연속 트리거로 데스 수가 중복 집계되지 않도록 짧은 쿨다운을 둡니다.</summary>
    protected static void KillPlayer(HPlatformerPlayer player, string reason, HPlatformerPlayer.EDeathCause cause = HPlatformerPlayer.EDeathCause.General, Vector3 hitSource = default)
    {
        if (player == null || player.IsDying) return;
        if (Time.time - _lastKillTime < 0.3f) return;
        _lastKillTime = Time.time;
        Debug.Log($"<color=red>[함정]</color> {reason} — 플레이어가 사망합니다 ({cause}).");
        player.Die(cause, reason, hitSource);
    }
}
