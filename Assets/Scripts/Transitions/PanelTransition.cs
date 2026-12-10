
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PanelTransition : Transition
{
    [Header("Panels")]
    [SerializeField] private CanvasGroup m_CurrentPanel;

    [Header("Content Settings")]
    [SerializeField] private float m_ContentFadeDuration = 0.25f;

    [Header("InputAction Reference")]
    [SerializeField] private InputActionReference m_BackAction;
    
    [Header("Debug Settings")]
    [SerializeField] private bool m_UseDebugLogs;
    
    [Header("Audio Settings")]
    [SerializeField] private bool m_UseAudio;

    private bool m_CanProcessInput = true;

    private int m_LastClickSoundFrame = -1;

    // Histórico dos painéis visitados.
    private readonly Stack<CanvasGroup> m_BackStack = new();

    // Apenas uma transição pode acontecer por vez.
    private static PanelTransition s_ActiveTransition;

    private static readonly HashSet<PanelTransition>
        s_EnabledTransitions = new();
    
    private CanvasGroup m_TransitionTarget;
    private string m_TransitionStage = "Idle";

    public bool IsTransitionBusy =>
        !m_CanProcessInput || s_ActiveTransition != null;

    public static bool IsAnyTransitioning =>
        s_ActiveTransition != null;

    public static bool HasActiveBackRoute
    {
        get
        {
            foreach (PanelTransition transition in s_EnabledTransitions)
            {
                if (transition != null && transition.CanHandleBack)
                    return true;
            }

            return false;
        }
    }

    private bool CanHandleBack =>
        m_CanProcessInput &&
        m_CurrentPanel != null &&
        m_CurrentPanel.gameObject.activeInHierarchy &&
        m_CurrentPanel.alpha > 0.01f &&
        m_BackStack.Count > 0;

    // ==================================================
    // OVERLAY OVERRIDES
    // ==================================================

    protected override CanvasGroup CreateOverlay()
    {
        return null;
    }

    protected override void DestroyOverlay()
    {
        m_CurrentOverlay = null;
    }

    // ==================================================
    // LIFECYCLE
    // ==================================================

    private void OnEnable()
    {
        s_EnabledTransitions.Add(this);

        if (m_BackAction != null && m_BackAction.action != null)
            m_BackAction.action.performed += OnBack;

        m_CanProcessInput = true;
    }

    private void OnDisable()
    {
        s_EnabledTransitions.Remove(this);

        if (m_BackAction != null && m_BackAction.action != null)
            m_BackAction.action.performed -= OnBack;

        if (s_ActiveTransition == this)
            s_ActiveTransition = null;
    }

    // ==================================================
    // TRANSITION ENTRY
    // ==================================================

    public void GoToPanel(CanvasGroup target)
    {
        if (m_UseDebugLogs)
        {
            Debug.Log(
                $"[PanelTransition] GoToPanel chamado. " +
                $"Atual: {m_CurrentPanel?.name}, " +
                $"Destino: {target?.name}, " +
                $"Histórico: {m_BackStack.Count}, " +
                $"Pode processar: {m_CanProcessInput}",
                this
            );
        }

        if (target == null)
            return;

        if (m_UseAudio)
            AudioManager.Singleton.Play(AudioCue.UIButtonClick);
        _ = TransitionAsync(m_Cts.Token, target);
    }

    public void GoBack()
    {
        if (IsAnyTransitioning || !CanHandleBack)
            return;

        CanvasGroup previousPanel = m_BackStack.Peek();

        PlayBackAudioCue();

        _ = TransitionToPanelAsync(
            previousPanel,
            true,
            m_Cts.Token
        );
    }

    public async Awaitable TransitionAsync<T>(
        CancellationToken ct,
        T target)
    {
        if (target is not CanvasGroup nextPanel)
            return;

        await TransitionToPanelAsync(
            nextPanel,
            false,
            ct
        );
    }

    
    private bool TryBeginTransition(CanvasGroup target)
    {
        if (!m_CanProcessInput)
        {
            if (m_UseDebugLogs)
            {
                Debug.Log(
                    $"[PanelTransition] Solicitação ignorada. " +
                    $"Transição ainda em andamento. " +
                    $"Atual: {m_CurrentPanel?.name} | " +
                    $"Destino solicitado: {target?.name} | " +
                    $"Destino ativo: {m_TransitionTarget?.name} | " +
                    $"Etapa: {m_TransitionStage}",
                    this
                );
            }

            return false;
        }

        if (s_ActiveTransition != null)
        {
            if (m_UseDebugLogs)
            {
                Debug.Log(
                    $"[PanelTransition] Outro controlador já está " +
                    $"executando uma transição: " +
                    $"{s_ActiveTransition.name}",
                    this
                );
            }

            return false;
        }

        if (m_CurrentPanel == null || target == null)
            return false;

        if (!m_CurrentPanel.gameObject.activeInHierarchy)
        {
            Debug.LogError(
                $"[PanelTransition] Painel atual inativo: " +
                $"{m_CurrentPanel.name}",
                this
            );

            return false;
        }

        if (m_CurrentPanel == target)
            return false;

        if (target.transform.IsChildOf(m_CurrentPanel.transform))
        {
            Debug.LogError(
                $"[PanelTransition] O destino é filho do painel atual.",
                this
            );

            return false;
        }

        s_ActiveTransition = this;
        m_CanProcessInput = false;

        m_TransitionTarget = target;
        m_TransitionStage = "FadingOutCurrent";

        if (m_UseDebugLogs)
        {
            Debug.Log(
                $"[PanelTransition] Iniciando: " +
                $"{m_CurrentPanel.name} -> {target.name}",
                this
            );
        }

        return true;
    }

    // ==================================================
    // TRANSITION EXECUTION
    // ==================================================

    private async Awaitable TransitionToPanelAsync(
        CanvasGroup nextPanel,
        bool isBack,
        CancellationToken ct)
    {
        if (!TryBeginTransition(nextPanel))
            return;

        CanvasGroup previousPanel = m_CurrentPanel;

        float previousAlpha = previousPanel.alpha;
        bool previousInteractable = previousPanel.interactable;
        bool previousBlocksRaycasts = previousPanel.blocksRaycasts;

        bool targetWasActive = nextPanel.gameObject.activeSelf;

        bool completed = false;

        try
        {
            // Bloqueia a origem imediatamente.
            previousPanel.interactable = false;
            previousPanel.blocksRaycasts = false;

            await FadeOutContentAndLockAsync(
                previousPanel,
                m_ContentFadeDuration,
                ct
            );

            m_TransitionStage = "FadingInDestination";

            await ExecuteWithOverlay(async innerCt =>
            {
                nextPanel.gameObject.SetActive(true);

                nextPanel.alpha = 0f;
                nextPanel.interactable = false;
                nextPanel.blocksRaycasts = false;

                await nextPanel.FadeInAsync(
                    m_TransitionDuration,
                    TimeState.UnscaledDeltaTime,
                    0f
                );

                SelectFirstInteractiveElement(nextPanel.gameObject);

                await Task.Delay(100, innerCt);

            }, ct);

            // GARANTIA DO ESTADO FINAL
            nextPanel.alpha = 1f;
            nextPanel.interactable = true;
            nextPanel.blocksRaycasts = true;

            if (m_UseDebugLogs)
                DiagnosePanelInput(nextPanel);

            // Desativa a origem.
            previousPanel.alpha = 0f;
            previousPanel.interactable = false;
            previousPanel.blocksRaycasts = false;
            previousPanel.gameObject.SetActive(false);

            m_CurrentPanel = nextPanel;

            if (!isBack)
                m_BackStack.Push(previousPanel);
            else if (m_BackStack.Count > 0)
                m_BackStack.Pop();

            completed = true;
        }
        catch (System.OperationCanceledException)
        {
            // Restaura o estado anterior se a transição for cancelada.
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }
        finally
        {
            if (!completed)
            {
                if (previousPanel != null)
                {
                    previousPanel.gameObject.SetActive(true);
                    previousPanel.alpha = previousAlpha;
                    previousPanel.interactable = previousInteractable;
                    previousPanel.blocksRaycasts = previousBlocksRaycasts;
                }

                if (!targetWasActive && nextPanel != null)
                    nextPanel.gameObject.SetActive(false);
            }

            if (m_UseDebugLogs)
            {
                Debug.Log(
                    $"[PanelTransition] Finalizado. " +
                    $"Sucesso: {completed} | " +
                    $"Atual: {m_CurrentPanel?.name} | " +
                    $"Histórico: {m_BackStack.Count}",
                    this
                );
            }

            m_TransitionTarget = null;
            m_TransitionStage = "Idle";

            m_CanProcessInput = true;

            if (s_ActiveTransition == this)
                s_ActiveTransition = null;
        }
    }

    private void DiagnosePanelInput(CanvasGroup panel)
    {
        if (panel == null)
            return;

        Debug.Log(
            $"========== DIAGNÓSTICO: {panel.name} ==========",
            panel
        );

        Transform current = panel.transform;

        while (current != null)
        {
            CanvasGroup group = current.GetComponent<CanvasGroup>();

            if (group != null)
            {
                Debug.Log(
                    $"CanvasGroup: {current.name} | " +
                    $"Active: {current.gameObject.activeInHierarchy} | " +
                    $"Alpha: {group.alpha} | " +
                    $"Interactable: {group.interactable} | " +
                    $"BlocksRaycasts: {group.blocksRaycasts} | " +
                    $"IgnoreParentGroups: {group.ignoreParentGroups}",
                    current
                );
            }

            current = current.parent;
        }

        EventSystem eventSystem = EventSystem.current;

        if (eventSystem != null)
        {
            Debug.Log(
                $"EventSystem ativo: {eventSystem.isActiveAndEnabled} | " +
                $"InputModule: {eventSystem.currentInputModule?.GetType().Name} | " +
                $"Selected: {eventSystem.currentSelectedGameObject?.name}",
                eventSystem
            );
        }

        PlayerInput playerInput = GetComponentInParent<PlayerInput>();

        Debug.Log(
            $"PlayerInput ativo: {playerInput != null && playerInput.isActiveAndEnabled} | " +
            $"ActionMap: {playerInput?.currentActionMap?.name ?? "Nenhum"}",
            this
        );

        GraphicRaycaster[] raycasters =
            FindObjectsByType<GraphicRaycaster>(
                FindObjectsSortMode.None
            );

        foreach (GraphicRaycaster raycaster in raycasters)
        {
            Debug.Log(
                $"GraphicRaycaster: {raycaster.name} | " +
                $"Enabled: {raycaster.isActiveAndEnabled}",
                raycaster
            );
        }
    }

    private void DebugPanelInputState(CanvasGroup panel)
    {
        if (panel == null)
            return;

        Debug.Log($"========== INPUT STATE: {panel.name} ==========");

        Transform current = panel.transform;

        while (current != null)
        {
            CanvasGroup group = current.GetComponent<CanvasGroup>();

            if (group != null)
            {
                Debug.Log(
                    $"Object: {current.name} | " +
                    $"Active: {current.gameObject.activeInHierarchy} | " +
                    $"Alpha: {group.alpha} | " +
                    $"Interactable: {group.interactable} | " +
                    $"BlocksRaycasts: {group.blocksRaycasts} | " +
                    $"IgnoreParentGroups: {group.ignoreParentGroups}",
                    current
                );
            }

            current = current.parent;
        }

        Debug.Log(
            $"PanelTransition Active: {isActiveAndEnabled} | " +
            $"PlayerInput Active: " +
            $"{GetComponentInParent<UnityEngine.InputSystem.PlayerInput>()?.isActiveAndEnabled}"
        );
    }

    // ==================================================
    // EVENT SYSTEM SELECTION
    // ==================================================

    private void SelectFirstInteractiveElement(GameObject panelObject)
    {
        if (panelObject == null || EventSystem.current == null)
            return;

        Selectable[] selectables =
            panelObject.GetComponentsInChildren<Selectable>(false);

        EventSystem.current.SetSelectedGameObject(null);

        foreach (Selectable selectable in selectables)
        {
            if (selectable != null &&
                selectable.interactable &&
                selectable.gameObject.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(
                    selectable.gameObject
                );

                break;
            }
        }
    }

    // ==================================================
    // BACK ACTION
    // ==================================================

    private void OnBack(InputAction.CallbackContext ctx)
    {
        if (!ctx.performed)
            return;

        GoBack();
    }

    private void PlayBackAudioCue()
    {
        if (m_LastClickSoundFrame == Time.frameCount)
            return;

        m_LastClickSoundFrame = Time.frameCount;

        AudioManager.Singleton?.Play(AudioCue.UIButtonClick);
    }
}
