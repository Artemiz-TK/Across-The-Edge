using System;
using System.Threading;
using System.Threading.Tasks;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;
using UnityEngine;

public class ContentFadeManager : MonoBehaviour
{
    [Header("Canvas Group Reference")]
    [SerializeField] private CanvasGroup m_TargetCanvasGroup;

    [Header("Time Settings")]
    [SerializeField] private float m_StartDelay;
    [SerializeField] private float m_TransitionDuration;
    [Header("Audio Settings")]
    [SerializeField] private bool m_UseAudio = true;

    private CancellationTokenSource m_Cts;

    void OnEnable()
    {
        m_Cts = new CancellationTokenSource();
    }

    void OnDisable()
    {
        m_Cts?.Cancel();
        m_Cts?.Dispose();
        if (m_Cts != null) m_Cts = null;
    }

    private void OnDestroy()
    {
        m_Cts?.Cancel();
        m_Cts?.Dispose();
        if (m_Cts != null) m_Cts = null;
    }

    private void Start()
    {
        if (m_UseAudio)
            AudioManager.Singleton.Play(AudioTrack.MainMenuTrack);
        _ = FadeContentAsync();
    }

    private async Awaitable FadeContentAsync()
    {
        float targetAlpha = 1f;
        float time = 0f;

        await Task.Delay((int)(m_StartDelay * 1000));

        while (time < m_TransitionDuration)
        {
            await Task.Delay((int)(Time.unscaledDeltaTime * 1000));
            m_TargetCanvasGroup.alpha = Mathf.Lerp(0f, targetAlpha, time / m_TransitionDuration);
            time += Time.unscaledDeltaTime;
        }

        m_TargetCanvasGroup.alpha = targetAlpha;
    }
}
