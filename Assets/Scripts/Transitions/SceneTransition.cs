using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AcrossTheEdge.Callback;
using AcrossTheEdge.Global.Transitions;
using UnityEngine;
using UnityEngine.SceneManagement;

[System.Serializable]
public class SceneLoadStep
{
    public string SceneName;
    public LoadSceneMode Mode = LoadSceneMode.Single;
    public bool AutoLoad = true;

    [Tooltip("Se None, usa o FadeMode global do Transition.")]
    public FadeMode OverrideFadeMode = FadeMode.None;

    [Tooltip("Se maior que 0, substitui a duração da transição global.")]
    public float OverrideTransitionDuration = 0f;

    [Min(0f)]
    [Tooltip("Tempo de exibição desta cena antes de carregar a próxima.")]
    public float DelayAfterLoad = 0f;
}

public class SceneTransition : Transition
{
    private static SceneTransition s_Instance;

    [Header("Scene Sequence")]
    [SerializeField] private List<SceneLoadStep> m_SceneSequence = new();
    [SerializeField] private bool m_LoadOnStart = true;

    [Header("Merge Behaviour")]
    [SerializeField] private SequenceMergeMode m_MergeMode = SequenceMergeMode.Append;

    private int m_CurrentIndex = 0;
    private bool m_IsLoading = false;

    public static SceneTransition Singleton => s_Instance;

    protected override void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        s_Instance = this;
        base.Awake();
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        CallbackTrigger.OnOverlayWithoutSceneOrPanelLoaded += HandleQuitOverlay;
        CallbackTrigger.OnBackMenuButtonPressed += HandleBackToMenu;
    }

    private void OnDisable()
    {
        CallbackTrigger.OnOverlayWithoutSceneOrPanelLoaded -= HandleQuitOverlay;
        CallbackTrigger.OnBackMenuButtonPressed -= HandleBackToMenu;
    }

    private void Start()
    {
        if (m_LoadOnStart && m_SceneSequence.Count > 0 && m_CurrentIndex == 0)
            _ = LoadNextSceneAsync();
    }

    private async Awaitable HandleBackToMenu()
    {
        await LoadSceneAsync("Menu", m_Cts.Token, LoadSceneMode.Single, CallbackTrigger.ChangedGameplayToUI);
    }

    private async Awaitable HandleQuitOverlay()
    {
        await FadeInAndHoldAsync(m_Cts.Token);
    }

    // Agora aceita opcionalmente o painel atual para fazer o FadeOut dele antes da troca de cena
    public async Awaitable StartGameplayAsync(CanvasGroup currentPanel = null)
    {
        if (currentPanel != null)
        {
            await FadeOutContentAndLockAsync(currentPanel, m_TransitionDuration, m_Cts.Token);
        }

        await LoadScenesWithMergedOverlayAsync(m_SceneSequence, m_Cts.Token, () => CallbackTrigger.GameplaySceneLoadFinishedAsync());
    }

    public void MergeFrom(SceneTransition other)
    {
        if (other == null) return;

        switch (other.m_MergeMode)
        {
            case SequenceMergeMode.Replace:
                m_SceneSequence = new List<SceneLoadStep>(other.m_SceneSequence);
                m_CurrentIndex = 0;
                break;
            case SequenceMergeMode.Append:
                m_SceneSequence.AddRange(other.m_SceneSequence);
                break;
            case SequenceMergeMode.InsertAfterCurrent:
                int insertIndex = Mathf.Min(m_CurrentIndex + 1, m_SceneSequence.Count);
                m_SceneSequence.InsertRange(insertIndex, other.m_SceneSequence);
                break;
        }

        if (other.m_LoadOnStart && !m_IsLoading && m_CurrentIndex < m_SceneSequence.Count)
        {
            _ = LoadNextSceneAsync();
        }
    }

    public async Awaitable LoadScenesWithMergedOverlayAsync(List<SceneLoadStep> steps, CancellationToken ct, Callback<Awaitable> callback = null)
    {
        if (steps == null || steps.Count == 0)
        {
            steps = m_SceneSequence;
        }

        FadeMode effectiveMode = ResolveEffectiveFadeMode(steps);
        float effectiveDuration = ResolveEffectiveDuration(steps);

        TransitionState state = FadeModeToState(effectiveMode);
        bool needOverlay = state != TransitionState.None;

        if (needOverlay)
            CreateOverlay();

        try
        {
            if ((state & TransitionState.FadingIn) != 0)
                await FadeInAsync(ct, effectiveDuration);

            await Task.Delay(500, ct);

            foreach (var step in steps)
            {
                await LoadSceneOperationAsync(step.SceneName, step.Mode, ct);
            }

            callback?.Invoke();

            if ((state & TransitionState.FadingOut) != 0)
                await FadeOutAsync(ct, effectiveDuration);
        }
        finally
        {
            if (needOverlay)
                DestroyOverlay();
        }
    }

    public async Awaitable LoadScenesWithMergedOverlayAsync(List<SceneLoadStep> steps, CancellationToken ct, Callback<Awaitable, List<SceneLoadStep>> callback = null)
    {
        if (steps == null || steps.Count == 0)
        {
            steps = m_SceneSequence;
        }

        FadeMode effectiveMode = ResolveEffectiveFadeMode(steps);
        float effectiveDuration = ResolveEffectiveDuration(steps);

        TransitionState state = FadeModeToState(effectiveMode);
        bool needOverlay = state != TransitionState.None;

        if (needOverlay)
            CreateOverlay();

        try
        {
            if ((state & TransitionState.FadingIn) != 0)
                await FadeInAsync(ct, effectiveDuration);

            await Task.Delay(500, ct);

            foreach (var step in steps)
            {
                await LoadSceneOperationAsync(step.SceneName, step.Mode, ct);
            }

            callback?.Invoke(steps);

            if ((state & TransitionState.FadingOut) != 0)
                await FadeOutAsync(ct, effectiveDuration);
        }
        finally
        {
            if (needOverlay)
                DestroyOverlay();
        }
    }

    public async Awaitable LoadScenesWithMergedOverlayAsync(List<SceneLoadStep> steps, CancellationToken ct, Callback<Awaitable, List<SceneLoadStep>> callback = null, Action<List<SceneLoadStep>> anotherCustomumAction = null)
    {
        if (steps == null || steps.Count == 0)
        {
            steps = m_SceneSequence;
        }

        FadeMode effectiveMode = ResolveEffectiveFadeMode(steps);
        float effectiveDuration = ResolveEffectiveDuration(steps);

        TransitionState state = FadeModeToState(effectiveMode);
        bool needOverlay = state != TransitionState.None;

        if (needOverlay)
            CreateOverlay();

        try
        {
            if ((state & TransitionState.FadingIn) != 0)
                await FadeInAsync(ct, effectiveDuration);

            await Task.Delay(500, ct);

            foreach (var step in steps)
            {
                await LoadSceneOperationAsync(step.SceneName, step.Mode, ct);
            }

            callback?.Invoke(steps);
            anotherCustomumAction?.Invoke(steps);

            if ((state & TransitionState.FadingOut) != 0)
                await FadeOutAsync(ct, effectiveDuration);
        }
        finally
        {
            if (needOverlay)
                DestroyOverlay();
        }
    }

    public async Awaitable LoadSceneOperationAsync(
        int sceneIndex,
        LoadSceneMode mode = LoadSceneMode.Single,
        CancellationToken ct = default,
        Callback callback = null)
    {
        AsyncOperation operation =
            SceneManager.LoadSceneAsync(sceneIndex, mode);

        if (operation == null)
        {
            Debug.LogError(
                $"Cena com índice '{sceneIndex}' não encontrada.",
                this
            );

            return;
        }

        await WaitForSceneOperationAsync(
            operation,
            ct,
            callback
        );
    }

    public async Awaitable LoadSceneOperationAsync(
        string sceneName,
        LoadSceneMode mode = LoadSceneMode.Single,
        CancellationToken ct = default,
        Callback callback = null)
    {
        AsyncOperation operation =
            SceneManager.LoadSceneAsync(sceneName, mode);

        if (operation == null)
        {
            Debug.LogError(
                $"Cena '{sceneName}' não encontrada.",
                this
            );

            return;
        }

        await WaitForSceneOperationAsync(
            operation,
            ct,
            callback
        );
    }

    private async Awaitable LoadSceneStepAsync(SceneLoadStep step, CancellationToken ct)
    {
        float duration = step.OverrideTransitionDuration > 0f ? step.OverrideTransitionDuration : m_TransitionDuration;
        FadeMode mode = step.OverrideFadeMode != FadeMode.None ? step.OverrideFadeMode : m_FadeMode;
        TransitionState state = FadeModeToState(mode);

        bool needOverlay = state != TransitionState.None;
        if (needOverlay)
            CreateOverlay();

        try
        {
            if ((state & TransitionState.FadingIn) != 0)
                await FadeInAsync(ct, duration);

            await LoadSceneOperationAsync(step.SceneName, step.Mode, ct);

            if ((state & TransitionState.FadingOut) != 0)
                await FadeOutAsync(ct, duration);
        }
        finally
        {
            if (needOverlay)
                DestroyOverlay();
        }
    }

    public async Awaitable LoadNextSceneAsync()
    {
        var ct = m_Cts.Token;

        if (m_IsLoading)
            return;

        m_IsLoading = true;

        try
        {
            while (m_CurrentIndex < m_SceneSequence.Count)
            {
                SceneLoadStep currentStep =
                    m_SceneSequence[m_CurrentIndex];

                await LoadSceneStepAsync(currentStep, ct);

                m_CurrentIndex++;

                if (m_CurrentIndex >= m_SceneSequence.Count)
                    break;

                SceneLoadStep nextStep =
                    m_SceneSequence[m_CurrentIndex];

                if (!nextStep.AutoLoad)
                    break;

                if (currentStep.DelayAfterLoad > 0f)
                {
                    await DelaySecondsAsync(currentStep.DelayAfterLoad, ct);
                }
            }
        }
        finally
        {
            m_IsLoading = false;
        }
    }

    public async Awaitable LoadSceneAsync(string sceneName, CancellationToken ct, LoadSceneMode mode = LoadSceneMode.Single, Callback callback = null)
    {
        await ExecuteWithOverlay(async innerCt =>
        {
            await LoadSceneOperationAsync(sceneName, mode, innerCt, callback);
        }, ct);
    }

    public async Awaitable PlayManualFadeCycleAsync(Callback<Awaitable> middleAction, CancellationToken ct, float? customDuration = null)
    {
        float duration = customDuration ?? m_TransitionDuration;
        CreateOverlay();

        try
        {
            await FadeInAsync(ct, duration);

            if (middleAction != null)
            {
                await middleAction();
            }

            await Task.Delay(150, ct);

            await FadeOutAsync(ct, duration);
        }
        finally
        {
            DestroyOverlay();
        }
    }

    private FadeMode ResolveEffectiveFadeMode(List<SceneLoadStep> steps)
    {
        foreach (var step in steps)
        {
            if (step.OverrideFadeMode != FadeMode.None)
                return step.OverrideFadeMode;
        }
        return m_FadeMode;
    }

    private float ResolveEffectiveDuration(List<SceneLoadStep> steps)
    {
        foreach (var step in steps)
        {
            if (step.OverrideTransitionDuration > 0f)
                return step.OverrideTransitionDuration;
        }
        return m_TransitionDuration;
    }
    
    private const int SceneOperationPollIntervalMs = 16;

    /// <summary>
    /// Aguarda um intervalo antes de consultar novamente o AsyncOperation.
    /// </summary>
    private static Task WaitForSceneOperationUpdateAsync(
        CancellationToken ct)
    {
        return Task.Delay(SceneOperationPollIntervalMs, ct);
    }

    private async Awaitable WaitForSceneOperationAsync(
        AsyncOperation operation,
        CancellationToken ct,
        Callback callback = null)
    {
        if (operation == null)
            return;

        operation.allowSceneActivation = false;

        try
        {
            // Aguarda o carregamento atingir 90%.
            while (operation.progress < 0.9f)
            {
                await WaitForSceneOperationUpdateAsync(ct);
            }

            ct.ThrowIfCancellationRequested();

            callback?.Invoke();
        }
        finally
        {
            // Uma operação iniciada não pode simplesmente ser cancelada.
            // Liberamos sua ativação para não bloquear outros carregamentos.
            operation.allowSceneActivation = true;
        }

        // Aguarda a ativação e conclusão efetiva da cena.
        while (!operation.isDone)
        {
            await WaitForSceneOperationUpdateAsync(ct);
        }

        await WaitForSceneOperationUpdateAsync(ct);
    }

    /// <summary>
    /// Converte segundos para milissegundos corretamente.
    /// </summary>
    private static Task DelaySecondsAsync(
        float seconds,
        CancellationToken ct)
    {
        if (seconds <= 0f)
            return Task.CompletedTask;

        int milliseconds = Mathf.Max(
            1,
            Mathf.CeilToInt(seconds * 1000f)
        );

        return Task.Delay(milliseconds, ct);
    }

    public enum SequenceMergeMode
    {
        Replace,
        Append,
        InsertAfterCurrent
    }
}
