using System.Threading;
using AcrossTheEdge.Callback;
using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.Collections.Generic;
using AcrossTheEdge.Managers;
using UnityEngine.SceneManagement;


#if UNITY_EDITOR
using UnityEditor;
#endif

public enum GameState
{
    UI,
    Gameplay
}

public class GameManager : MonoBehaviour, IManageable<GameManager>
{
    private static GameManager s_Instance;

    [Header("State Settings")]
    [SerializeField] private GameState m_CurrentState = GameState.UI;

    [Header("Input Bindings")]
    [SerializeField] private InputActionReference m_TogglePauseAction;

    private CanvasGroup m_ContainerPausePanel;
    private CanvasGroup m_PausePanel;

    [Header("Scene Settings")]
    [SerializeField] private string m_GameplayGuiSceneName = "GUI";

    private CancellationTokenSource m_Cts;

    public static GameManager Singleton => s_Instance;
    public GameState CurrentState => m_CurrentState;

    private bool m_IsValid => s_Instance != null;
    private bool m_IsPaused;

    public bool IsInGameplay => m_IsValid && m_CurrentState == GameState.Gameplay;
    public bool IsInUI => m_IsValid && m_CurrentState == GameState.UI;

    public bool IsPaused => m_IsPaused;
    
    public CanvasGroup @ContainerPausePanel => m_ContainerPausePanel;
    
    public bool IsTalking => m_OnDialogueStarted != null && m_OnDialogueStarted.Invoke();


    private Func<bool> m_OnDialogueStarted;

    public event Func<bool> OnDialogueStarted
    {
        add    => m_OnDialogueStarted += value;
        remove => m_OnDialogueStarted -= value;
    }
    
    /// <summary>
    /// Pega a lista de elementos da interface do jogo que devem ser escondidos quando o tutorial estiver ativo. (pontuação, vida, etc.)
    /// </summary>
    private Func<List<GameObject>> m_OnGUIPlusTutorialElementsRequested;
    
    public event Func<List<GameObject>> OnGUIPlusTutorialElementsRequested
    {
        add => m_OnGUIPlusTutorialElementsRequested += value;
        remove => m_OnGUIPlusTutorialElementsRequested -= value;
    }

    private void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_Instance = this;
        DontDestroyOnLoad(gameObject);

        if (m_PausePanel != null)
        {
            m_PausePanel.alpha = 0f;
            m_PausePanel.blocksRaycasts = false;
            m_PausePanel.interactable = false;
            m_PausePanel.gameObject.SetActive(false);
        }

        m_Cts = new CancellationTokenSource();
    }

    private void OnEnable()
    {
        m_TogglePauseAction.action.performed += OnTogglePausePerformed;
        CallbackTrigger.OnGameplaySceneLoadFinished += OnGameplaySceneLoaded;
        CallbackTrigger.OnChangedGameplayToUI += OnGameplayChangedToUI;
    }

    private void OnDisable()
    {
        m_TogglePauseAction.action.performed -= OnTogglePausePerformed;
        CallbackTrigger.OnGameplaySceneLoadFinished -= OnGameplaySceneLoaded;
        CallbackTrigger.OnChangedGameplayToUI -= OnGameplayChangedToUI;
    }

    private async Awaitable OnGameplaySceneLoaded()
    {
        AudioManager.Singleton.StopMusic();

        ChangeStateDirectly(GameState.Gameplay);

        var pausePanel = FindFirstObjectByType<PausePanel>();
        var containerPausePanel = FindFirstObjectByType<ContainerPausePanel>();

        if (pausePanel == null || containerPausePanel == null)
            return;

        m_ContainerPausePanel = containerPausePanel.GetComponent<CanvasGroup>();
        m_PausePanel = pausePanel.GetComponent<CanvasGroup>();

        // Garante que somente o Action Map do jogador esteja ativo.
        SwitchPlayerActionMap("Player");

        m_ContainerPausePanel.alpha = 0f;

        await Awaitable.WaitForSecondsAsync(1f, m_Cts.Token);
    }

    public async Awaitable<PlayerInput> GetPlayerInputAsync()
    {
        using var cts = new CancellationTokenSource();

        try
        {
            while (m_ContainerPausePanel == null)
            {
                await Awaitable.NextFrameAsync(cts.Token);
            }

            return m_ContainerPausePanel.GetComponent<PlayerInput>();
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public async Awaitable<PlayerImpactController> GetPlayerImpactController()
    {
        PlayerImpactController ret = null;
        
        try
        {
            while (FindAnyObjectByType<PlayerImpactController>() == null)
            {
                await Awaitable.NextFrameAsync(m_Cts.Token);
            }

            ret = FindAnyObjectByType<PlayerImpactController>();
        }
        catch (OperationCanceledException)
        {
        }

        return ret;
    }

    public async Awaitable QuitApplicationAsync()
    {
        await CallbackTrigger.OverlayWithoutSceneOrPanelLoadAsync();
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public async Awaitable BackToMainMenuAsync()
    {
        m_PausePanel.alpha = await FadeAlphaAsync(m_PausePanel, 1f, 1f, 0f);
        m_PausePanel.blocksRaycasts = false;
        m_PausePanel.interactable = false;
        await CallbackTrigger.BackButtonPressedAsync();
    }

    private void OnGameplayChangedToUI()
    {
        ChangeStateDirectly(GameState.UI);
        Time.timeScale = 1f;
    }

    public async Awaitable GoToNextPhase(List<SceneLoadStep> steps)
    {
        if (steps == null || steps.Count == 0)
        {
            Debug.LogError(
                "GameManager: nenhuma etapa de transição foi fornecida.",
                this
            );

            return;
        }

        if (SceneTransition.Singleton == null)
        {
            Debug.LogError(
                "GameManager: SceneTransition não encontrado.",
                this
            );

            return;
        }

        using var ct = new CancellationTokenSource();

        await SceneTransition.Singleton.LoadScenesWithMergedOverlayAsync(
            steps,
            ct.Token,
            OnGenericSceneLoaded
        );
    }
    
    private static bool IsGameplayOrTutorialScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return false;

        return sceneName.StartsWith(
                   "Fase",
                   StringComparison.OrdinalIgnoreCase
               ) ||
               sceneName.StartsWith(
                   "Tutorial",
                   StringComparison.OrdinalIgnoreCase
               );
    }

    private async Awaitable OnGenericSceneLoaded(
        List<SceneLoadStep> steps)
    {
        bool isGameplayTransition =
            steps != null &&
            steps.Exists(step =>
                IsGameplayOrTutorialScene(step.SceneName)
            );

        // Menus, créditos e outras cenas que não são gameplay.
        if (!isGameplayTransition)
        {
            OnGameplayChangedToUI();
            return;
        }

        // Somente transições para gameplay interrompem
        // a música que estava tocando anteriormente.
        AudioManager.Singleton?.StopMusic();

        ChangeStateDirectly(GameState.Gameplay);

        var pausePanel = FindFirstObjectByType<PausePanel>();
        var containerPausePanel =
            FindFirstObjectByType<ContainerPausePanel>();

        if (pausePanel == null || containerPausePanel == null)
            return;

        m_ContainerPausePanel =
            containerPausePanel.GetComponent<CanvasGroup>();

        m_PausePanel =
            pausePanel.GetComponent<CanvasGroup>();

        SwitchPlayerActionMap("Player");

        m_ContainerPausePanel.alpha = 0f;

        foreach (var step in steps)
        {
            switch (step.SceneName)
            {
                case "Tutorial1":
                case "Tutorial2":
                case "Tutorial3":
                case "Tutorial4":
                case "Tutorial5":
                    m_OnGUIPlusTutorialElementsRequested?
                        .Invoke()[0].SetActive(false);

                    m_OnGUIPlusTutorialElementsRequested?
                        .Invoke()[1].SetActive(false);
                    break;
                case "Tutorial6":
                    m_OnGUIPlusTutorialElementsRequested?
                        .Invoke()[0].SetActive(true);

                    m_OnGUIPlusTutorialElementsRequested?
                        .Invoke()[1].SetActive(false);
                    break;

                case "Fase1":
                case "Fase2":
                case "Fase3":
                case "FaseSecreta":
                    m_OnGUIPlusTutorialElementsRequested?
                        .Invoke()[0].SetActive(true);

                    m_OnGUIPlusTutorialElementsRequested?
                        .Invoke()[1].SetActive(true);
                    break;
            }
        }

        await Awaitable.WaitForSecondsAsync(1f, m_Cts.Token);
    }
    
    private async Awaitable OnGameplaySceneReadyAsync()
    {
        await EnsureSingleGuiSceneLoadedAsync();

        // Só procura os elementos da interface depois de garantir
        // que existe exatamente uma cena GUI carregada.
        await OnGameplaySceneLoaded();
    }

    private async Awaitable EnsureSingleGuiSceneLoadedAsync()
    {
        List<Scene> loadedGuiScenes = new();

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);

            if (scene.isLoaded && scene.name == m_GameplayGuiSceneName)
                loadedGuiScenes.Add(scene);
        }

        // Nenhuma GUI foi carregada pela transição.
        // Nesse caso, carregamos exatamente uma.
        if (loadedGuiScenes.Count == 0)
        {
            if (!Application.CanStreamedLevelBeLoaded(m_GameplayGuiSceneName))
            {
                throw new InvalidOperationException(
                    $"A cena GUI '{m_GameplayGuiSceneName}' não está disponível."
                );
            }

            AsyncOperation loadOperation = SceneManager.LoadSceneAsync(
                m_GameplayGuiSceneName,
                LoadSceneMode.Additive
            );

            if (loadOperation == null)
                throw new InvalidOperationException("Falha ao carregar a cena GUI.");

            while (!loadOperation.isDone)
                await Awaitable.NextFrameAsync();

            return;
        }

        // Se houver mais de uma instância, mantém a primeira
        // e descarrega todas as restantes.
        for (int i = loadedGuiScenes.Count - 1; i >= 1; i--)
        {
            AsyncOperation unloadOperation =
                SceneManager.UnloadSceneAsync(loadedGuiScenes[i]);

            if (unloadOperation == null)
                continue;

            while (!unloadOperation.isDone)
                await Awaitable.NextFrameAsync();
        }

        Debug.Log(
            $"GameManager: {loadedGuiScenes.Count - 1} GUI duplicada(s) removida(s)."
        );
    }

    public async Awaitable TogglePauseState()
    {
        if (m_OnDialogueStarted != null)
        {
            if (m_OnDialogueStarted.Invoke())
                return;
        }

        if (PanelTransition.IsAnyTransitioning ||
            PanelTransition.HasActiveBackRoute)
            return;

        // O input só deve interromper a música quando
        // realmente estiver abrindo o menu de pausa.
        if (m_CurrentState == GameState.Gameplay)
        {
            if (AudioManager.Singleton != null &&
                AudioManager.Singleton.IsPlayingMusic)
            {
                AudioManager.Singleton.StopMusic();
            }

            PlayerInput playerInput = await GetPlayerInputAsync();
            playerInput.SwitchCurrentActionMap("UI");
            _ = SetPauseState(true);
            return;
        }

        // Fecha o menu de pausa quando ele estiver aberto.
        if (m_PausePanel != null &&
            m_PausePanel.gameObject.activeSelf)
        {
            PlayerInput playerInput = await GetPlayerInputAsync();
            playerInput.SwitchCurrentActionMap("Player");
            _ = SetPauseState(false);
        }
    }

    private void OnTogglePausePerformed(InputAction.CallbackContext ctx)
    {
        _ = TogglePauseState();
    }

    /// <summary>
    /// Altera o estado do jogo de forma segura entre UI (Pausa/Menus) e Gameplay.
    /// </summary>
    private async Awaitable SetPauseState(bool isPausing)
    {
        if (m_PausePanel == null || m_ContainerPausePanel == null)
        {
            return;
        }

        m_IsPaused = isPausing;
        if (isPausing)
        {
            m_CurrentState = GameState.UI;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (m_PausePanel != null)
            {
                m_PausePanel.alpha = await FadeAlphaAsync(m_PausePanel, .1f, 0f, 1f, () => Time.timeScale = 0f);
                m_PausePanel.blocksRaycasts = true;
                m_PausePanel.interactable = true;
            }

            if (m_ContainerPausePanel != null)
            {
                m_ContainerPausePanel.alpha = await FadeAlphaAsync(m_ContainerPausePanel, .1f);
                m_ContainerPausePanel.blocksRaycasts = true;
                m_ContainerPausePanel.interactable = true;
            }
        }
        else
        {
            m_CurrentState = GameState.Gameplay;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (m_PausePanel != null)
            {
                m_PausePanel.alpha = await FadeAlphaAsync(m_PausePanel, .1f, 1f, 0f);
                m_PausePanel.blocksRaycasts = false;
                m_PausePanel.interactable = false;
            }

            if (m_ContainerPausePanel != null)
            {
                m_ContainerPausePanel.alpha = await FadeAlphaAsync(m_ContainerPausePanel, .1f, 1f, 0f);
                m_ContainerPausePanel.blocksRaycasts = false;
                m_ContainerPausePanel.interactable = false;
            }
            Time.timeScale = 1f;
        }
    }

    private void SwitchPlayerActionMap(string actionMapName)
    {
        if (m_ContainerPausePanel == null)
        {
            Debug.LogError(
                "GameManager: ContainerPausePanel não foi inicializado.",
                this
            );

            return;
        }

        PlayerInput playerInput =
            m_ContainerPausePanel.GetComponent<PlayerInput>();

        if (playerInput == null)
        {
            Debug.LogError(
                "GameManager: PlayerInput não encontrado no ContainerPausePanel.",
                this
            );

            return;
        }

        if (playerInput.currentActionMap != null &&
            playerInput.currentActionMap.name == actionMapName)
            return;

        playerInput.SwitchCurrentActionMap(actionMapName);
    }

    /// <summary>
    /// Permite que o SceneLoaderManager defina o estado inicial ao carregar novas cenas.
    /// </summary>
    public void ChangeStateDirectly(GameState newState)
    {
        m_CurrentState = newState;
        Time.timeScale = newState == GameState.Gameplay ? 1f : 0f;

        if (newState == GameState.Gameplay)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private async Awaitable<float> FadeAlphaAsync(CanvasGroup target, float duration, float from = 0f, float to = 1f, Callback action = null)
    {
        if (target == null)
            return to;

        float time = 0f;

        try
        {
            bool actionInvoked = false;
            while (time < duration)
            {
                if (target == null)
                    return to;

                if (!actionInvoked)
                {
                    action?.Invoke();
                    actionInvoked = true;
                }

                await Awaitable.NextFrameAsync(m_Cts.Token);
                if (target == null)
                    return to;
                target.alpha = Mathf.Lerp(from, to, time / duration);
                time += Time.unscaledDeltaTime;
            }

            target.alpha = to;
        }
        catch (OperationCanceledException) { }

        return target.alpha;
    }
}
