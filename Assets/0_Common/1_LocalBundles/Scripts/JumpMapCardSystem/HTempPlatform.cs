using System.Collections;
using UnityEngine;

/// <summary>
/// "구름 발판" 카드 사용 시 플레이어 발밑에 소환되는 임시 발판.
/// 일정 시간 유지 후 소멸합니다.
/// </summary>
public class HTempPlatform : MonoBehaviour
{
    [SerializeField] private float _lifetime = 5.0f;
    [SerializeField] private Renderer _meshRenderer;

    private void Start()
    {
        if (_meshRenderer == null)
            _meshRenderer = GetComponentInChildren<Renderer>();

        StartCoroutine(LifetimeRoutine());
    }

    private IEnumerator LifetimeRoutine()
    {
        // 일정 시간 유지
        float blinkStartTime = Mathf.Max(0.5f, _lifetime - 1.5f);
        yield return new WaitForSeconds(blinkStartTime);

        // 소멸 직전 깜빡임 연출
        float blinkDuration = _lifetime - blinkStartTime;
        float elapsed = 0f;
        while (elapsed < blinkDuration)
        {
            if (_meshRenderer != null)
                _meshRenderer.enabled = !_meshRenderer.enabled;

            yield return new WaitForSeconds(0.15f);
            elapsed += 0.15f;
        }

        Destroy(gameObject);
    }
}
