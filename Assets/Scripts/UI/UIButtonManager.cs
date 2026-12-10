using System;
using System.Collections.Generic;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Global.Transitions;
using AcrossTheEdge.Managers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UIButtonManager : MonoBehaviour
{
    [Header("Main Menu Buttons")]
    [SerializeField] private Button m_NewGameButton;
    [SerializeField] private Button m_ContinueButton;
    [SerializeField] private CanvasGroup m_MainContent;
    
    [Header("Scene Settings")]
    [SerializeField] private string m_GuiSceneName = "GUI";

    [Header("Audio Settings")]
    [SerializeField] private bool m_UseAudio;

    private bool m_IsTransitioning;

    private void OnEnable()
    {
        if (m_NewGameButton != null)
        {
            m_NewGameButton.onClick.RemoveListener(HandleNewGame);
            m_NewGameButton.onClick.AddListener(HandleNewGame);
        }

        if (m_ContinueButton != null)
        {
            m_ContinueButton.onClick.RemoveListener(HandleContinue);
            m_ContinueButton.onClick.AddListener(HandleContinue);
        }
    }

    private void Start()
    {
        RefreshMenuButtons();
    }

    private void OnDisable()
    {
        if (m_NewGameButton != null)
            m_NewGameButton.onClick.RemoveListener(HandleNewGame);

        if (m_ContinueButton != null)
            m_ContinueButton.onClick.RemoveListener(HandleContinue);
    }

    // --------------------------------------------------
    // MENU VISIBILITY
    // --------------------------------------------------

    private void RefreshMenuButtons()
    {
        // Novo jogo sempre disponível.
        if (m_NewGameButton != null)
            m_NewGameButton.gameObject.SetActive(true);

        bool hasSave =
            SaveSystem.Singleton != null &&
            SaveSystem.Singleton.HasSave;

        // Continuar somente quando houver um save válido.
        if (m_ContinueButton != null)
            m_ContinueButton.gameObject.SetActive(hasSave);
    }

    // --------------------------------------------------
    // NEW GAME
    // --------------------------------------------------

    private void HandleNewGame()
    {
        _ = StartNewGameAsync();
    }

    private async Awaitable StartNewGameAsync()
    {
        if (m_IsTransitioning)
            return;

        SaveSystem saveSystem = SaveSystem.Singleton;

        if (saveSystem == null || GameManager.Singleton == null)
        {
            Debug.LogError("UIButtonManager: sistemas principais não encontrados.");
            return;
        }

        if (SceneTransition.Singleton == null)
        {
            Debug.LogError("UIButtonManager: SceneTransition não encontrado.");
            return;
        }

        m_IsTransitioning = true;
        LockCurrentPanel(m_MainContent);

        // Apaga o progresso anterior e cria um save novo
        // cujo destino inicial é o Tutorial 1.
        if (!saveSystem.BeginNewGame())
        {
            m_IsTransitioning = false;
            UnlockCurrentPanel(m_MainContent);
            RefreshMenuButtons();
            return;
        }

        string firstScene = saveSystem.CurrentSave.SceneName;

        await LoadGameplaySceneAsync(firstScene);
    }

    // --------------------------------------------------
    // CONTINUE GAME
    // --------------------------------------------------

    private void HandleContinue()
    {
        _ = ContinueSavedGameAsync();
    }

    private async Awaitable ContinueSavedGameAsync()
    {
        if (m_IsTransitioning)
            return;

        SaveSystem saveSystem = SaveSystem.Singleton;

        if (saveSystem == null || GameManager.Singleton == null)
        {
            Debug.LogError("UIButtonManager: sistemas principais não encontrados.");
            return;
        }

        if (!saveSystem.TryGetSave(
                out SaveSystem.SaveContext context))
        {
            Debug.LogWarning("UIButtonManager: nenhum save disponível.");
            RefreshMenuButtons();
            return;
        }

        m_IsTransitioning = true;
        LockCurrentPanel(m_MainContent);
        
        AudioManager.Singleton.StopMusic();

        await LoadGameplaySceneAsync(context.SceneName);
    }

    // --------------------------------------------------
    // SCENE LOADING
    // --------------------------------------------------

    private async Awaitable LoadGameplaySceneAsync(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                $"UIButtonManager: a cena '{sceneName}' não está disponível."
            );

            ResetTransition();
            return;
        }

        try
        {
            List<SceneLoadStep> steps = new()
            {
                // Primeira etapa: carrega a cena desejada.
                new SceneLoadStep
                {
                    SceneName = sceneName,
                    Mode = LoadSceneMode.Single,
                    AutoLoad = false,
                    OverrideFadeMode = FadeMode.FadeIn,
                    OverrideTransitionDuration = 1f
                },

                // Segunda etapa: carrega a GUI uma única vez.
                new SceneLoadStep
                {
                    SceneName = m_GuiSceneName,
                    Mode = LoadSceneMode.Additive,
                    AutoLoad = false,
                    OverrideFadeMode = FadeMode.FadeOut,
                    OverrideTransitionDuration = 3f
                }
            };

            AudioManager.Singleton.StopMusic();
            await GameManager.Singleton.GoToNextPhase(steps);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            ResetTransition();
        }
    }

    // --------------------------------------------------
    // EXISTING BUTTON METHODS
    // --------------------------------------------------

    private void LockCurrentPanel(CanvasGroup currentPanel)
    {
        if (currentPanel == null)
            return;

        currentPanel.interactable = false;
        currentPanel.blocksRaycasts = false;
    }

    private void UnlockCurrentPanel(CanvasGroup currentPanel)
    {
        if (currentPanel == null)
            return;

        currentPanel.interactable = true;
        currentPanel.blocksRaycasts = true;
    }

    private void ResetTransition()
    {
        m_IsTransitioning = false;
        UnlockCurrentPanel(m_MainContent);
        RefreshMenuButtons();
    }

    public void OnClickStartNewGameButton(CanvasGroup currentPanel)
    {
        LockCurrentPanel(currentPanel);
        _ = StartNewGameAsync();
    }

    public void OnClickContinueButton(CanvasGroup currentPanel)
    {
        if (GameManager.Singleton == null)
            return;

        if (m_UseAudio)
            AudioManager.Singleton.Play(AudioCue.UIButtonClick, fadePreviousDuration: .1f);
        LockCurrentPanel(currentPanel);
        _ = GameManager.Singleton.TogglePauseState();
    }

    public void OnClickQuitButton(CanvasGroup currentPanel)
    {
        if (GameManager.Singleton == null)
            return;

        LockCurrentPanel(currentPanel);
        _ = GameManager.Singleton.QuitApplicationAsync();
    }

    public void OnClickBackMainMenuButton(CanvasGroup currentPanel)
    {
        if (GameManager.Singleton == null)
            return;

        if (m_UseAudio)
            AudioManager.Singleton.Play(AudioCue.UIButtonClick, fadePreviousDuration: .1f);
        LockCurrentPanel(currentPanel);
        _ = GameManager.Singleton.BackToMainMenuAsync();
    }
}
