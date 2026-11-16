using UnityEngine;

/// <summary>Destroys a one-shot effect after its lifetime and fades an optional flash light.</summary>
public class TraitFallFXAutoDestroy : MonoBehaviour
{
    [SerializeField] float lifetime = 3f;
    [SerializeField] Light flashLight;
    [SerializeField] float flashDuration = 0.5f;

    float _t;
    float _baseIntensity;

    void Awake()
    {
        if (flashLight != null) _baseIntensity = flashLight.intensity;
    }

    void Update()
    {
        _t += Time.deltaTime;
        if (flashLight != null)
        {
            float k = Mathf.Clamp01(1f - _t / Mathf.Max(0.01f, flashDuration));
            flashLight.intensity = _baseIntensity * k * k;
            if (k <= 0f) flashLight.enabled = false;
        }
        if (_t >= lifetime) Destroy(gameObject);
    }
}
