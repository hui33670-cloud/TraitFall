using UnityEngine;

/// <summary>Simple cartoon torch light flicker (intensity + slight range wobble).</summary>
[RequireComponent(typeof(Light))]
public class TraitFallTorchFlicker : MonoBehaviour
{
    [SerializeField] float intensityVariation = 0.6f;
    [SerializeField] float speed = 7f;

    Light _light;
    float _baseIntensity;
    float _seed;

    void Awake()
    {
        _light = GetComponent<Light>();
        _baseIntensity = _light.intensity;
        _seed = Random.value * 100f;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(_seed, Time.time * speed) - 0.5f;
        _light.intensity = _baseIntensity + n * 2f * intensityVariation;
    }
}
