
using System.Collections.Generic;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Global.Transitions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;

namespace AcrossTheEdge.Managers
{
    public class CreditsBackManager : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputActionReference m_BackInput;

        [Header("Confirmation")]
        [SerializeField, Min(0.1f)]
        private float m_ConfirmationWindow = 1.5f;

        [SerializeField]
        private TMP_Text m_ConfirmationText;

        [SerializeField]
        private CanvasGroup m_ConfirmationCanvasGroup;

        [SerializeField, Min(0.01f)]
        private float m_ConfirmationFadeDuration = 0.2f;

        [SerializeField]
        private string m_ConfirmationMessage =
            "Pressione BACK novamente para voltar ao Menu.";

        [Header("Scene Transition")]
        [SerializeField]
        private string m_MenuSceneName = "Menu";

        [SerializeField, Min(0.01f)]
        private float m_TransitionDuration = 1f;
        
        [Header("Audio Settings")]
        [SerializeField] private bool m_UseAudio = true;
        
        [Header("Debugging Settings")]
        [SerializeField] private bool m_UseDebugs;

        private GameManager m_GameManager;

        private float m_ConfirmationTimer;

        private bool m_IsAwaitingConfirmation;
        private bool m_IsReturningToMenu;
        private bool m_IsConfirmationAnimating;
        private bool m_ReturnRequested;

        // ==================================================
        // UNITY LIFECYCLE
        // ==================================================

        private void Awake()
        {
            m_GameManager = GameManager.Singleton;

            if (m_ConfirmationText != null)
                m_ConfirmationText.text = m_ConfirmationMessage;

            if (m_ConfirmationCanvasGroup != null)
            {
                m_ConfirmationCanvasGroup.alpha = 0f;
                m_ConfirmationCanvasGroup.interactable = false;
                m_ConfirmationCanvasGroup.blocksRaycasts = false;
            }
            else if (m_ConfirmationText != null)
            {
                m_ConfirmationText.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (m_BackInput != null && m_BackInput.action != null)
                m_BackInput.action.started += HandleBackPressed;
        }

        private void Start()
        {
            if (m_GameManager == null)
                m_GameManager = GameManager.Singleton;

            if (!m_UseAudio) return;

            if (!AudioManager.Singleton.Play(AudioTrack.CreditsTrack) && m_UseDebugs)
                Debug.Log("[CreditsManager] Não foi possível tocar a track");
        }

        private void Update()
        {
            if (!m_IsAwaitingConfirmation || m_IsReturningToMenu)
                return;

            m_ConfirmationTimer -= Time.unscaledDeltaTime;

            if (m_ConfirmationTimer <= 0f)
            {
                m_IsAwaitingConfirmation = false;
                m_ConfirmationTimer = 0f;

                _ = HideConfirmationAsync();
            }
        }

        private void OnDisable()
        {
            if (m_BackInput != null && m_BackInput.action != null)
                m_BackInput.action.started -= HandleBackPressed;
        }

        // ==================================================
        // BACK INPUT
        // ==================================================

        private void HandleBackPressed(InputAction.CallbackContext context)
        {
            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[CreditsBackManager] BACK pressionado | " +
                    $"Awaiting: {m_IsAwaitingConfirmation} | " +
                    $"Animating: {m_IsConfirmationAnimating} | " +
                    $"Returning: {m_IsReturningToMenu}"
                );
            }

            if (m_IsReturningToMenu)
                return;

            if (m_IsConfirmationAnimating)
            {
                if (m_IsAwaitingConfirmation && m_ConfirmationTimer > 0f)
                {
                    if (m_UseDebugs)
                        Debug.Log("[CreditsBackManager] Retorno solicitado durante o Fade In.");
                    m_ReturnRequested = true;
                }

                return;
            }

            if (!m_IsAwaitingConfirmation)
            {
                if (m_UseDebugs)
                    Debug.Log("[CreditsBackManager] Primeira pressão: exibindo confirmação.");
                BeginConfirmation();
                return;
            }

            if (m_ConfirmationTimer > 0f)
            {
                _ = ReturnToMenuAsync();
            }
        }

        // ==================================================
        // CONFIRMATION
        // ==================================================

        private void BeginConfirmation()
        {
            m_IsAwaitingConfirmation = true;
            m_ConfirmationTimer = m_ConfirmationWindow;

            if (m_ConfirmationText != null)
                m_ConfirmationText.text = m_ConfirmationMessage;

            if (m_ConfirmationCanvasGroup != null)
            {
                _ = ShowConfirmationAsync();
            }
            else if (m_ConfirmationText != null)
            {
                m_ConfirmationText.enabled = true;
            }
        }

        private async Awaitable ShowConfirmationAsync()
        {
            if (m_ConfirmationCanvasGroup == null)
                return;

            m_IsConfirmationAnimating = true;

            try
            {
                await m_ConfirmationCanvasGroup.FadeInAsync(
                    m_ConfirmationFadeDuration,
                    TimeState.UnscaledDeltaTime, 0f
                );
            }
            finally
            {
                m_IsConfirmationAnimating = false;
            }

            // O segundo pressionamento pode ter acontecido
            // enquanto o Fade In ainda estava sendo executado.
            if (m_ReturnRequested)
            {
                m_ReturnRequested = false;
                _ = ReturnToMenuAsync();
            }
        }

        private async Awaitable HideConfirmationAsync()
        {
            if (m_ConfirmationCanvasGroup == null)
            {
                if (m_ConfirmationText != null)
                    m_ConfirmationText.enabled = false;

                return;
            }

            // Evita dois fades simultâneos no mesmo CanvasGroup.
            while (m_IsConfirmationAnimating)
                await Awaitable.NextFrameAsync();

            m_IsConfirmationAnimating = true;

            try
            {
                await m_ConfirmationCanvasGroup.FadeOutAsync(
                    m_ConfirmationFadeDuration,
                    TimeState.UnscaledDeltaTime
                );
            }
            finally
            {
                m_IsConfirmationAnimating = false;
            }
        }

        // ==================================================
        // RETURN TO MENU
        // ==================================================

        private async Awaitable ReturnToMenuAsync()
        {
            if (m_IsReturningToMenu)
                return;

            if (m_GameManager == null)
                m_GameManager = GameManager.Singleton;

            if (m_GameManager == null)
            {
                Debug.LogError(
                    "CreditsBackManager: GameManager não encontrado.",
                    this
                );

                return;
            }

            if (string.IsNullOrWhiteSpace(m_MenuSceneName) ||
                !Application.CanStreamedLevelBeLoaded(m_MenuSceneName))
            {
                Debug.LogError(
                    "CreditsBackManager: cena Menu inválida ou " +
                    "não disponível nas Build Settings.",
                    this
                );

                return;
            }

            m_IsReturningToMenu = true;
            m_IsAwaitingConfirmation = false;
            m_ReturnRequested = false;

            // Aguarda o Fade In terminar antes de executar o Fade Out.
            while (m_IsConfirmationAnimating)
                await Awaitable.NextFrameAsync();

            await HideConfirmationAsync();

            // Reinicia o progresso da campanha concluída.
            SaveSystem saveSystem = SaveSystem.Singleton;

            if (saveSystem == null ||
                !saveSystem.RestartCampaignAtFirstPhase())
            {
                Debug.LogError(
                    "CreditsBackManager: não foi possível reiniciar " +
                    "o progresso da campanha.",
                    this
                );

                m_IsReturningToMenu = false;
                return;
            }

            _ = m_GameManager.GoToNextPhase(
                new List<SceneLoadStep>
                {
                    new SceneLoadStep
                    {
                        SceneName = m_MenuSceneName,
                        Mode = LoadSceneMode.Single,
                        AutoLoad = false,
                        OverrideFadeMode = FadeMode.FadeInOut,
                        OverrideTransitionDuration = m_TransitionDuration
                    }
                }
            );
        }
    }
}
