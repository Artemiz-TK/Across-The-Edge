
using System;
using System.Threading;
using System.Threading.Tasks;
using AcrossTheEdge.Global.Transitions;
using UnityEngine;

public abstract class Transition : MonoBehaviour
{
    [Header("Overlay")]
    [SerializeField] protected CanvasGroup m_OverlayPrefab;
    [SerializeField] protected float m_TransitionDuration = 1f;

    [Header("Fade Control")]
    [SerializeField] protected FadeMode m_FadeMode = FadeMode.FadeInOut;

    protected CanvasGroup m_CurrentOverlay;
    protected CancellationTokenSource m_Cts;

    protected virtual void Awake()
    {
        m_Cts = new CancellationTokenSource();
    }

    protected virtual void OnDestroy()
    {
        if (m_Cts == null)
            return;

        m_Cts.Cancel();
        m_Cts.Dispose();
    }

    // ==================================================
    // OVERLAY CREATION
    // ==================================================

    protected virtual CanvasGroup CreateOverlay()
    {
        if (m_OverlayPrefab == null)
        {
            Debug.LogError(
                "Overlay CanvasGroup prefab não atribuído.",
                this
            );

            return null;
        }

        m_CurrentOverlay = Instantiate(
            m_OverlayPrefab,
            transform
        );

        m_CurrentOverlay.gameObject.SetActive(true);
        m_CurrentOverlay.alpha = 0f;

        return m_CurrentOverlay;
    }

    // ==================================================
    // FADE OPERATIONS
    // ==================================================

    protected async Awaitable FadeInAsync(
        CancellationToken ct,
        float? duration = null)
    {
        if (m_CurrentOverlay == null)
            return;

        ct.ThrowIfCancellationRequested();

        float fadeDuration = Mathf.Max(
            0f,
            duration ?? m_TransitionDuration
        );

        m_CurrentOverlay.alpha = 0f;

        await m_CurrentOverlay.FadeInAsync(
            fadeDuration,
            TimeState.UnscaledDeltaTime,
            0f,
            null
        );

        ct.ThrowIfCancellationRequested();
    }

    protected async Awaitable FadeOutAsync(
        CancellationToken ct,
        float? duration = null)
    {
        if (m_CurrentOverlay == null)
            return;

        ct.ThrowIfCancellationRequested();

        float fadeDuration = Mathf.Max(
            0f,
            duration ?? m_TransitionDuration
        );

        m_CurrentOverlay.alpha = 1f;

        await m_CurrentOverlay.FadeOutAsync(
            fadeDuration,
            TimeState.UnscaledDeltaTime
        );

        ct.ThrowIfCancellationRequested();
    }

    // ==================================================
    // OVERLAY DESTRUCTION
    // ==================================================

    protected virtual void DestroyOverlay()
    {
        if (m_CurrentOverlay != null)
        {
            Destroy(m_CurrentOverlay.gameObject);
            m_CurrentOverlay = null;
        }
    }

    protected async Awaitable FadeInAndHoldAsync(
        CancellationToken ct)
    {
        CreateOverlay();

        if (m_CurrentOverlay != null)
        {
            await FadeInAsync(
                ct,
                m_TransitionDuration
            );
        }
    }

    // ==================================================
    // TRANSITION STATE
    // ==================================================

    protected TransitionState GetDesiredState()
    {
        return FadeModeToState(m_FadeMode);
    }

    // ==================================================
    // PANEL CONTENT FADE
    // ==================================================

    protected async Awaitable FadeOutContentAndLockAsync(
        CanvasGroup panel,
        float duration,
        CancellationToken ct)
    {
        if (panel == null)
            return;

        // BLOQUEIO IMEDIATO: impede cliques duplos.
        panel.interactable = false;
        panel.blocksRaycasts = false;

        float time = 0f;
        float startAlpha = panel.alpha;

        while (time < duration)
        {
            ct.ThrowIfCancellationRequested();

            time += Time.unscaledDeltaTime;

            panel.alpha = Mathf.Lerp(
                startAlpha,
                0f,
                time / duration
            );

            await Awaitable.NextFrameAsync(ct);
        }

        panel.alpha = 0f;
        panel.gameObject.SetActive(false);
    }

    // ==================================================
    // EXECUTION WITH OVERLAY
    // ==================================================

    protected async Awaitable ExecuteWithOverlay(
        Func<CancellationToken, Task> action,
        CancellationToken ct)
    {
        await ExecuteWithOverlay(action, ct, null);
    }

    protected async Awaitable ExecuteWithOverlay(
        Func<CancellationToken, Task> action,
        CancellationToken ct,
        float? duration)
    {
        TransitionState state = GetDesiredState();

        bool needOverlay = state != TransitionState.None;

        if (needOverlay)
            CreateOverlay();

        try
        {
            if ((state & TransitionState.FadingIn) != 0)
                await FadeInAsync(ct, duration);

            if (action != null)
                await action(ct);

            if ((state & TransitionState.FadingOut) != 0)
                await FadeOutAsync(ct, duration);
        }
        finally
        {
            if (needOverlay)
                DestroyOverlay();
        }
    }

    protected async Awaitable ExecuteWithOverlay(
        Func<CancellationToken, Awaitable> action,
        CancellationToken ct,
        float? duration)
    {
        TransitionState state = GetDesiredState();

        bool needOverlay = state != TransitionState.None;

        if (needOverlay)
            CreateOverlay();

        try
        {
            if ((state & TransitionState.FadingIn) != 0)
                await FadeInAsync(ct, duration);

            if (action != null)
                await action(ct);

            if ((state & TransitionState.FadingOut) != 0)
                await FadeOutAsync(ct, duration);
        }
        finally
        {
            if (needOverlay)
                DestroyOverlay();
        }
    }

    // ==================================================
    // FADE MODE
    // ==================================================

    protected TransitionState FadeModeToState(FadeMode mode)
    {
        return mode switch
        {
            FadeMode.None =>
                TransitionState.None,

            FadeMode.FadeIn =>
                TransitionState.FadingIn,

            FadeMode.FadeOut =>
                TransitionState.FadingOut,

            FadeMode.FadeInOut =>
                TransitionState.FadingInOut,

            _ => TransitionState.None
        };
    }
}
