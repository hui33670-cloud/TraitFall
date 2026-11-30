using UnityEngine;

// Keeps the opening flipbook locked to the soundtrack: the Animator's frame is taken from the audio clock,
// so a slow first frame (scene load) cannot leave the picture behind the sound.
[RequireComponent(typeof(Animator), typeof(AudioSource))]
public class OpeningSync : MonoBehaviour
{
    [Tooltip("Silence the MP3 decoder puts before the first sample, in seconds (measured 2257 samples at 48 kHz).")]
    public float audioLeadIn = 0.047f;

    [SerializeField] string stateName = "Opening";

    Animator animator;
    AudioSource audioSource;
    int stateHash;
    float clipLength;
    bool started;

    void Awake()
    {
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();
        stateHash = Animator.StringToHash(stateName);
        animator.speed = 0f; // the audio clock drives playback
    }

    void Start()
    {
        clipLength = animator.runtimeAnimatorController.animationClips[0].length;
        if (!audioSource.isPlaying) audioSource.Play();
        started = true;
    }

    void Update()
    {
        if (!started || clipLength <= 0f) return;
        float t = audioSource.isPlaying
            ? (float)audioSource.timeSamples / audioSource.clip.frequency - audioLeadIn
            : clipLength; // sound finished: hold the last (black) frame
        animator.Play(stateHash, 0, Mathf.Clamp01(t / clipLength));
    }
}
