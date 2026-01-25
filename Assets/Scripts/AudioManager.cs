using UnityEngine;
using System.Collections;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("BGM Sources")]
    public AudioSource stealthSource;
    public AudioSource chaseSource;
    
    [Header("SFX Source")]
    public AudioSource globalSfxSource; 

    [Header("Clips")]
    public AudioClip footstepClip; 
    public AudioClip dartShotClip;
    public AudioClip gameOverClip;
    public AudioClip gameWonClip;

    [Header("Settings")]
    public float fadeDuration = 1.5f;
    private bool isChasing = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
        
        stealthSource.volume = 1f;
        chaseSource.volume = 0f;
        stealthSource.Play();
        chaseSource.Play();
    }

    // FIX: This stops the BGM when the game ends
    public void StopAllMusic()
    {
        StopAllCoroutines();
        if (stealthSource != null) stealthSource.Stop();
        if (chaseSource != null) chaseSource.Stop();
    }

    public void PlayFootstep(AudioSource source, float volume)
    {
        if (footstepClip != null && source != null)
        {
            source.PlayOneShot(footstepClip, volume);
        }
    }

    public void PlayGlobalSFX(AudioClip clip, float volume = 1f)
    {
        if (clip != null && globalSfxSource != null) 
            globalSfxSource.PlayOneShot(clip, volume);
    }

    public void SetCombatMusic(bool active)
    {
        if (isChasing == active) return;
        isChasing = active;
        StopAllCoroutines();
        StartCoroutine(Crossfade(isChasing ? stealthSource : chaseSource, isChasing ? chaseSource : stealthSource));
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
}