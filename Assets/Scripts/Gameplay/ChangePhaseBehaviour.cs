
using System.Collections.Generic;
using AcrossTheEdge.Callback;
using AcrossTheEdge.Dialogue;
using AcrossTheEdge.Global.Transitions;
using Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Gameplay.CutScene;

namespace AcrossTheEdge.Managers
{
    public enum PhaseChangeMode
    {
        Interaction,
        OnPlayerEnter
    }

    [RequireComponent(typeof(Collider2D))]
    public class ChangePhaseBehaviour : MonoBehaviour
    {
        private GameManager m_GameManager;
        private DialogueProgressManager m_DialogueProgressManager;
        private QuantityManager m_QuantityManager;

        [Header("Transition Mode")]
        [SerializeField]
        private PhaseChangeMode m_ChangeMode =
            PhaseChangeMode.Interaction;

        [Header("Input Action")]
        [SerializeField]
        private InputActionReference m_ConfirmInput;

        [Header("Transition Settings")]
        [SerializeField]
        private bool m_CanTransition;

        [SerializeField]
        private string m_TargetSceneName;

        [SerializeField]
        private string m_SecretTargetSceneName;

        [Tooltip("Utilizado somente no modo Interaction.")]
        [SerializeField]
        private CanvasGroup m_TargetCanvasGroup;
        
        [Header("On Player Enter Requirements")]

        [SerializeField]
        private CutSceneTriggerController m_CutSceneController;

        [SerializeField]
        private float m_Delay;

        [Header("Debug Settings")]
        [SerializeField]
        private bool m_UseDebugs;

        private PlayerImpactController m_TransitionPlayerImpact;
        private bool m_PreviousInputLock;

        private string m_DefaultTargetSceneName;

        private bool m_IsTransitioning;
        private bool m_IsPreparingInteraction;

        private readonly HashSet<Collider2D> m_PlayerCollidersInside = new();

        private void Awake()
        {
            m_GameManager = GameManager.Singleton;

            m_DefaultTargetSceneName = m_TargetSceneName;
        }

        private void OnEnable()
        {
            if (m_ChangeMode == PhaseChangeMode.Interaction &&
                m_ConfirmInput?.action != null)
            {
                m_ConfirmInput.action.started += HandlePhaseTransition;
            }
            
            if (m_CutSceneController != null)
            {
                m_CutSceneController.OnCutSceneCompleted +=
                    HandleCutSceneCompleted;
            }

            BindDialogueProgressManager();
            BindQuantityManager();
        }

        private void Start()
        {
            if (m_GameManager == null)
                m_GameManager = GameManager.Singleton;

            BindDialogueProgressManager();
            BindQuantityManager();

            if (m_ChangeMode == PhaseChangeMode.Interaction &&
                m_TargetCanvasGroup == null &&
                m_UseDebugs)
            {
                Debug.LogWarning(
                    "[ChangePhase] Interaction está sem CanvasGroup. " +
                    "A interação continuará funcionando sem o fade.",
                    this
                );
            }
        }

        private void OnDisable()
        {
            if (m_ConfirmInput?.action != null)
                m_ConfirmInput.action.started -= HandlePhaseTransition;
            
            if (m_CutSceneController != null)
            {
                m_CutSceneController.OnCutSceneCompleted -=
                    HandleCutSceneCompleted;
            }

            UnbindDialogueProgressManager();
            UnbindQuantityManager();

            m_PlayerCollidersInside.Clear();

            m_CanTransition = false;
            m_IsPreparingInteraction = false;
        }
        
        private void HandleCutSceneCompleted(bool completed)
        {
            if (!completed)
                return;

            TryBeginAutomaticTransition();
        }

        private void BindDialogueProgressManager()
        {
            DialogueProgressManager manager =
                DialogueProgressManager.Singleton;

            if (manager == m_DialogueProgressManager)
            {
                RefreshTargetSceneName();
                return;
            }

            UnbindDialogueProgressManager();

            m_DialogueProgressManager = manager;

            if (m_DialogueProgressManager != null)
            {
                m_DialogueProgressManager.OnProgressChanged +=
                    HandleDialogueProgressChanged;
            }

            RefreshTargetSceneName();
        }

        private void UnbindDialogueProgressManager()
        {
            if (m_DialogueProgressManager == null)
                return;

            m_DialogueProgressManager.OnProgressChanged -=
                HandleDialogueProgressChanged;

            m_DialogueProgressManager = null;
        }
        
        private void BindQuantityManager()
        {
            QuantityManager manager = QuantityManager.Singleton;

            if (manager == m_QuantityManager)
                return;

            UnbindQuantityManager();

            m_QuantityManager = manager;

            if (m_QuantityManager != null)
            {
                m_QuantityManager.OnCoinCountChanged +=
                    HandleCoinCountChanged;
            }
        }

        private void UnbindQuantityManager()
        {
            if (m_QuantityManager == null)
                return;

            m_QuantityManager.OnCoinCountChanged -=
                HandleCoinCountChanged;

            m_QuantityManager = null;
        }

        private void HandleCoinCountChanged(int coinCount)
        {
            if (m_ChangeMode != PhaseChangeMode.OnPlayerEnter)
                return;

            TryBeginAutomaticTransition();
        }

        private void HandleDialogueProgressChanged()
        {
            RefreshTargetSceneName();

            if (m_ChangeMode == PhaseChangeMode.OnPlayerEnter)
                TryBeginAutomaticTransition();
        }

        private void RefreshTargetSceneName()
        {
            bool canEnterSecretPhase =
                m_DialogueProgressManager != null &&
                m_DialogueProgressManager.IsSecretPhaseUnlocked &&
                !string.IsNullOrWhiteSpace(m_SecretTargetSceneName);

            m_TargetSceneName = canEnterSecretPhase
                ? m_SecretTargetSceneName
                : m_DefaultTargetSceneName;

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[ChangePhase]\n" +
                    $"Diálogos concluídos: " +
                    $"{m_DialogueProgressManager?.TotalCompletedDialogues ?? 0}/" +
                    $"{m_DialogueProgressManager?.RequiredTotalDialogueCount ?? 0}\n" +
                    $"Requisitos da fase secreta: " +
                    $"{m_DialogueProgressManager?.IsSecretPhaseUnlocked ?? false}\n" +
                    $"Destino: {m_TargetSceneName}",
                    this
                );
            }
        }

        private void LockPlayerForCutScene()
        {
            m_TransitionPlayerImpact = null;
            m_PreviousInputLock = false;

            foreach (Collider2D playerCollider in m_PlayerCollidersInside)
            {
                if (playerCollider == null)
                    continue;

                Rigidbody2D body = playerCollider.attachedRigidbody;

                if (body == null)
                    continue;

                PlayerImpactController impact =
                    body.GetComponent<PlayerImpactController>();

                if (impact == null)
                    continue;

                m_TransitionPlayerImpact = impact;
                m_PreviousInputLock = impact.AreInputsLocked;

                impact.AreInputsLocked = true;
                return;
            }
        }

        private void RestorePlayerInputLock()
        {
            if (m_TransitionPlayerImpact != null &&
                !m_PreviousInputLock)
            {
                m_TransitionPlayerImpact.AreInputsLocked = false;
            }

            m_TransitionPlayerImpact = null;
        }

        private bool HasCollectedAllCoins()
        {
            if (m_QuantityManager == null)
                BindQuantityManager();

            if (ScoreReacherBehaviour.Singleton == null ||
                m_QuantityManager == null)
            {
                if (m_UseDebugs)
                {
                    Debug.LogWarning(
                        "[ChangePhase] Não foi possível verificar " +
                        "o requisito de todas as moedas.",
                        this
                    );
                }

                return false;
            }

            return CallbackTrigger.ScoreReached(
                m_QuantityManager.Coin
            );
        }

        private bool MeetsOnPlayerEnterRequirements()
        {
            if (m_CutSceneController == null)
            {
                if (m_UseDebugs)
                {
                    Debug.LogError(
                        "[ChangePhase] CutSceneController não atribuído.",
                        this
                    );
                }

                return false;
            }

            bool coinsCompleted =
                m_CutSceneController.AllRequiredCoinsCollected;

            bool dialoguesCompleted =
                m_CutSceneController.AllRequiredDialoguesCompleted;

            bool cutSceneCompleted =
                m_CutSceneController.HasPlayedToCompletion;

            bool result =
                coinsCompleted &&
                dialoguesCompleted &&
                cutSceneCompleted;

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[ChangePhase: {name}]\n" +
                    $"Todas as moedas: {coinsCompleted}\n" +
                    $"Todos os diálogos: {dialoguesCompleted}\n" +
                    $"Cutscene concluída: {cutSceneCompleted}\n" +
                    $"Pode trocar de fase: {result}",
                    this
                );
            }

            return result;
        }

        private void TryBeginAutomaticTransition()
        {
            if (m_ChangeMode != PhaseChangeMode.OnPlayerEnter)
                return;

            if (m_IsTransitioning)
                return;

            if (m_PlayerCollidersInside.Count == 0)
                return;

            if (!MeetsOnPlayerEnterRequirements())
                return;

            BeginPhaseTransition();
        }

        private static bool IsPlayerCollider(Collider2D other)
        {
            if (other == null)
                return false;

            Rigidbody2D playerBody = other.attachedRigidbody;

            if (playerBody != null)
                return playerBody.CompareTag("Player");

            return other.CompareTag("Player");
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (m_IsTransitioning || !IsPlayerCollider(other))
                return;

            bool wasOutside = m_PlayerCollidersInside.Count == 0;

            if (!m_PlayerCollidersInside.Add(other))
                return;

            if (!wasOutside)
                return;

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[ChangePhase] Player entrou no trigger. " +
                    $"Mode: {m_ChangeMode}",
                    this
                );
            }

            switch (m_ChangeMode)
            {
                case PhaseChangeMode.Interaction:
                    _ = PrepareInteractionAsync();
                    break;

                case PhaseChangeMode.OnPlayerEnter:
                    TryBeginAutomaticTransition();
                    break;
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (m_ChangeMode != PhaseChangeMode.OnPlayerEnter)
                return;

            if (!IsPlayerCollider(other))
                return;

            if (!m_PlayerCollidersInside.Contains(other))
                return;

            TryBeginAutomaticTransition();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!IsPlayerCollider(other))
                return;

            if (!m_PlayerCollidersInside.Remove(other))
                return;

            if (m_PlayerCollidersInside.Count > 0)
                return;

            if (m_IsTransitioning)
                return;

            m_CanTransition = false;

            if (m_ChangeMode == PhaseChangeMode.Interaction &&
                !m_IsPreparingInteraction &&
                m_TargetCanvasGroup != null)
            {
                _ = m_TargetCanvasGroup.FadeOutAsync(
                    m_Delay,
                    TimeState.DeltaTime
                );
            }
        }

        private async Awaitable PrepareInteractionAsync()
        {
            if (m_IsPreparingInteraction || m_IsTransitioning)
                return;

            m_IsPreparingInteraction = true;
            m_CanTransition = false;

            try
            {
                if (m_TargetCanvasGroup != null)
                {
                    await m_TargetCanvasGroup.FadeInAsync(
                        m_Delay,
                        TimeState.DeltaTime,
                        0f
                    );
                }

                if (m_PlayerCollidersInside.Count == 0)
                {
                    await FadeOutInteractionCanvasAsync();
                    return;
                }

                if (!HasReachedScoreRequirement())
                {
                    await FadeOutInteractionCanvasAsync();
                    return;
                }

                m_CanTransition = true;

                if (m_UseDebugs)
                {
                    Debug.Log(
                        "[ChangePhase] Interação habilitada. " +
                        "Aguardando confirmação do jogador.",
                        this
                    );
                }
            }
            finally
            {
                m_IsPreparingInteraction = false;

                if (m_PlayerCollidersInside.Count == 0)
                    m_CanTransition = false;
            }
        }

        private async Awaitable FadeOutInteractionCanvasAsync()
        {
            if (m_TargetCanvasGroup == null)
                return;

            await m_TargetCanvasGroup.FadeOutAsync(
                m_Delay,
                TimeState.DeltaTime
            );
        }

        private bool HasReachedScoreRequirement()
        {
            if (ScoreReacherBehaviour.Singleton == null)
                return true;

            QuantityManager quantityManager = QuantityManager.Singleton;

            bool reached =
                quantityManager != null &&
                CallbackTrigger.ScoreReached(quantityManager.Coin);

            if (m_UseDebugs && !reached)
            {
                Debug.Log(
                    "[ChangePhase] Requisito de moedas não alcançado.",
                    this
                );
            }

            return reached;
        }

        private void HandlePhaseTransition(
            InputAction.CallbackContext context)
        {
            if (m_ChangeMode != PhaseChangeMode.Interaction)
                return;

            if (!m_CanTransition || m_IsTransitioning)
                return;

            BeginPhaseTransition();
        }

        private void BeginPhaseTransition()
        {
            if (m_IsTransitioning)
                return;

            if (m_GameManager == null)
                m_GameManager = GameManager.Singleton;

            if (m_GameManager == null)
                return;

            BindDialogueProgressManager();
            RefreshTargetSceneName();

            if (m_ChangeMode == PhaseChangeMode.OnPlayerEnter)
            {
                if (m_PlayerCollidersInside.Count == 0)
                    return;

                if (!MeetsOnPlayerEnterRequirements())
                {
                    if (m_UseDebugs)
                    {
                        Debug.Log(
                            "[ChangePhase] Transição bloqueada " +
                            "pelos requisitos de moedas ou diálogos.",
                            this
                        );
                    }

                    return;
                }

                if (m_CutSceneController == null)
                {
                    Debug.LogError(
                        "[ChangePhase] CutSceneController não atribuído.",
                        this
                    );

                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(m_TargetSceneName))
            {
                Debug.LogError(
                    "ChangePhaseBehaviour: destino da fase não configurado.",
                    this
                );

                return;
            }

            m_IsTransitioning = true;

            if (m_ChangeMode == PhaseChangeMode.OnPlayerEnter &&
                m_CutSceneController != null)
            {
                LockPlayerForCutScene();
            }

            List<SceneLoadStep> steps = BuildSceneLoadSteps();

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[ChangePhase] Iniciando transição para: " +
                    $"{m_TargetSceneName} | Mode: {m_ChangeMode}",
                    this
                );
            }

            if (m_ChangeMode == PhaseChangeMode.Interaction &&
                m_TargetCanvasGroup != null)
            {
                _ = m_TargetCanvasGroup.FadeOutAsync(
                    m_Delay,
                    TimeState.DeltaTime
                );
            }

            _ = ExecutePhaseTransitionAsync(steps);
        }

        private List<SceneLoadStep> BuildSceneLoadSteps()
        {
            if (m_TargetSceneName == "Credits")
            {
                return new List<SceneLoadStep>
                {
                    new()
                    {
                        SceneName = m_TargetSceneName,
                        Mode = LoadSceneMode.Single,
                        AutoLoad = false,
                        OverrideFadeMode = FadeMode.FadeIn,
                        OverrideTransitionDuration = 1f
                    }
                };
            }

            return new List<SceneLoadStep>
            {
                new()
                {
                    SceneName = m_TargetSceneName,
                    Mode = LoadSceneMode.Single,
                    AutoLoad = false,
                    OverrideFadeMode = FadeMode.FadeIn,
                    OverrideTransitionDuration = 1f
                },

                new()
                {
                    SceneName = "GUI",
                    Mode = LoadSceneMode.Additive,
                    AutoLoad = false,
                    OverrideFadeMode = FadeMode.FadeOut,
                    OverrideTransitionDuration = 3f
                }
            };
        }

        private async Awaitable ExecutePhaseTransitionAsync(
            List<SceneLoadStep> steps)
        {
            try
            {
                await m_GameManager.GoToNextPhase(steps);
            }
            catch (System.OperationCanceledException)
            {
                m_IsTransitioning = false;
                RestorePlayerInputLock();
            }
            catch (System.Exception exception)
            {
                m_IsTransitioning = false;
                RestorePlayerInputLock();

                Debug.LogException(exception, this);
            }
        }
    }
}
