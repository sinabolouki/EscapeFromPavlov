 using UnityEngine;
using System.Collections;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("BGM Sources")]
    public AudioSource stealthSource;
    public AudioSource chaseSource;
    
    [Header("SFX Sources")]
    // Dedicated source for things like footsteps or hits
    public AudioSource sfxSource; 

    [Header("Settings")]
    public float fadeDuration = 1.5f;
    private bool isChasing = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
        
        // Initialize Music
        stealthSource.volume = 1f;
        chaseSource.volume = 0f;
        
        if (!stealthSource.isPlaying) stealthSource.Play();
        if (!chaseSource.isPlaying) chaseSource.Play();
    }

    public void SetCombatMusic(bool active)
    {
        if (isChasing == active) return;
        isChasing = active;

        StopAllCoroutines();
        StartCoroutine(Crossfade(isChasing ? stealthSource : chaseSource, 
                                 isChasing ? chaseSource : stealthSource));
    }

    private IEnumerator Crossfade(AudioSource fadeOut, AudioSource fadeIn)
    {
        float time = 0;
        float startOutVol = fadeOut.volume;
        float startInVol = fadeIn.volume;

        while (time < fadeDuration)
        {
            time += Time.deltaTime;
            float percent = time / fadeDuration;
            fadeOut.volume = Mathf.Lerp(startOutVol, 0f, percent);
            fadeIn.volume = Mathf.Lerp(startInVol, 1f, percent);
            yield return null;
        }
        fadeOut.volume = 0f;
        fadeIn.volume = 1f;
    }

    // NEW: Helper for SFX (like getting hit or walking)
    public void PlaySFX(AudioClip clip, float volume = 1f)
    {
        if (clip != null) sfxSource.PlayOneShot(clip, volume);
    }
}