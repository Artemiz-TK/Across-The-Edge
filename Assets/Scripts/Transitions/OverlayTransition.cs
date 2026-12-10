using System.Threading;
using AcrossTheEdge.Global.Transitions;
using UnityEngine;
using UnityEngine.Events;

public class OverlayTransition : Transition
{
    [Header("Events")]
    public UnityEvent OnFadeInComplete;
    public UnityEvent OnFadeOutComplete;

    /// <summary>
    /// Executa o fade de acordo com o FadeMode e dispara os eventos.
    /// </summary>
    public async Awaitable PlayAsync(CancellationToken ct)
    {
        await ExecuteWithOverlay(async innerCt =>
        {
            TransitionState state = GetDesiredState();
            if ((state & TransitionState.FadingIn) != 0)
                OnFadeInComplete?.Invoke();

            await Awaitable.WaitForSecondsAsync(0.1f, innerCt);

            if ((state & TransitionState.FadingOut) != 0)
                OnFadeOutComplete?.Invoke();
        }, ct);
    }
}