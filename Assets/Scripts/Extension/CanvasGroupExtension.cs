using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public static class CanvasGroupExtension
{
    /// <summary>
    /// Processa uma transição de aparecimento (Fade In).
    /// </summary>
    /// <param name="target">Referencia (objeto) que invoca esta extensão.</param>
    /// <param name="duration">Duração (em segundos) da animação.</param>
    /// <param name="state">Contexto de qual o tempo é usado para o processo.</param>
    /// <returns></returns>
    public static async Awaitable FadeInAsync(this CanvasGroup target, float duration, TimeState state, float extraValueAfterFadeIn = 0f)
    {
        var time = state switch
        {
            TimeState.DeltaTime => Time.deltaTime,
            TimeState.FixedDeltaTime => Time.fixedDeltaTime,
            TimeState.UnscaledDeltaTime => Time.unscaledDeltaTime,
            _ => 2e-2f
        };

        var timeCounter = 0f;
        using var cts = new CancellationTokenSource();

        while (timeCounter < duration)
        {
            await Awaitable.NextFrameAsync(cts.Token);
            target.alpha = Mathf.MoveTowards(0f, 1f, timeCounter / duration);
            timeCounter += time;
        }

        target.alpha = 1f;
        await Awaitable.WaitForSecondsAsync(extraValueAfterFadeIn, cts.Token);
    }
    
    public static async Awaitable FadeInAsync(this CanvasGroup target, float duration, TimeState state, float extraValueAfterFadeIn = 0f, Func<Awaitable> custom = null)
    {
        var time = state switch
        {
            TimeState.DeltaTime => Time.deltaTime,
            TimeState.FixedDeltaTime => Time.fixedDeltaTime,
            TimeState.UnscaledDeltaTime => Time.unscaledDeltaTime,
            _ => 2e-2f
        };

        var timeCounter = 0f;
        using var cts = new CancellationTokenSource();

        while (timeCounter < duration)
        {
            await Awaitable.NextFrameAsync(cts.Token);
            target.alpha = Mathf.MoveTowards(0f, 1f, timeCounter / duration);
            timeCounter += time;
        }

        target.alpha = 1f;
        await Awaitable.WaitForSecondsAsync(extraValueAfterFadeIn, cts.Token);
        _ = custom?.Invoke();
    }

    /// <summary>
    /// Processa uma transição suave de desaparecimento (Fade Out).
    /// </summary>
    /// <param name="target">Referência que invoca esta extensão.</param>
    /// <param name="duration">Duração (em segundos) da animação.</param>
    /// <param name="state">Contexto de qual o tempo é usado para o processo.</param>
    /// <returns>A extensão não retorna, apenas espera cada processo ser concluído.</returns>
    public static async Awaitable FadeOutAsync(this CanvasGroup target, float duration, TimeState state)
    {
        var time = state switch
        {
            TimeState.DeltaTime => Time.deltaTime,
            TimeState.FixedDeltaTime => Time.fixedDeltaTime,
            TimeState.UnscaledDeltaTime => Time.unscaledDeltaTime,
            _ => 2e-2f
        };

        var timeCounter = time;
        using var cts = new CancellationTokenSource();

        while (timeCounter < duration)
        {
            await Awaitable.NextFrameAsync(cts.Token);
            if (target != null)
                target.alpha = Mathf.MoveTowards(1f, 0f, timeCounter / duration);
            timeCounter += time;
        }

        if (target != null) target.alpha = 0f;
    }
    

    private static async Awaitable FadeInOutAsync(this CanvasGroup target, float duration, TimeState state, float extraValueAfterFadeIn = 0f)
    {
        await target.FadeInAsync(duration, state, extraValueAfterFadeIn);
        await target.FadeOutAsync(duration, state);
    }

    public static void MultipleFadeOut(this CanvasGroup[] targets, float duration, TimeState state)
    {
        if (targets == null || targets.Length <= 1) return;

        try
        {
            var t1 = targets[0].FadeOutAsync(duration, state);
            var t2 = targets[1].FadeOutAsync(duration, state);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }
    
    /// <summary>
    /// Método para uma transição de Fade In-Out usando Threads para um paralelismo.
    /// </summary>
    /// <param name="targets">Objeto que invoca esta extensão.</param>
    /// <param name="duration">Duração total do Fade (será usado essa duração para o Fade-In e Fade-Out. Então se o input for 1 segundo, o programa vai aguardar 2 segundos.</param>
    /// <param name="state">Contexto de qual o tempo é usado para o processo.</param>
    /// <param name="extraValueAfterFadeIn">Valor extra a ser aguardado após o Fade In.</param>
    /// <param name="custom">Ação personalizada a ser executada durante a transição.</param>
    public static void MultipleFadeInOut(this CanvasGroup[] targets, float duration, TimeState state, float extraValueAfterFadeIn = 0f, Func<Awaitable> custom = null)
    {
        if (targets == null || targets.Length <= 1) return;

        try
        {
            var t1 = targets[0].FadeInAsync(duration, state, extraValueAfterFadeIn);
            var t2 = targets[1].FadeInAsync(duration, state, extraValueAfterFadeIn);
            _ = custom?.Invoke();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }
}
