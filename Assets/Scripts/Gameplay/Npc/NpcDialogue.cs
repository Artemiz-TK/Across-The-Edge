
using System;
using System.Collections.Generic;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Callback;
using AcrossTheEdge.Dialogue;
using AcrossTheEdge.Managers;
using UnityEngine;
using UnityEngine.InputSystem;

public class NpcDialogue : MonoBehaviour
{
    private enum DialogueMode
    {
        SingleSlot,
        MultipleSlots,
        RandomSlot
    }

    [Header("Dialogue")]
    [SerializeField]
    private List<DialogueContext> m_DialogueContext = new();

    [Header("Dialogue Selection")]
    [SerializeField] private DialogueMode m_DialogueMode =
        DialogueMode.SingleSlot;

    [SerializeField, Min(0)] private int m_Slot;

    [SerializeField]
    private List<int> m_Slots = new();

    [SerializeField]
    private bool m_AvoidImmediateRandomRepeat = true;
    
    [Header("Dialogue Progression")]
    [SerializeField, Tooltip(
         "Identificador único utilizado para registrar a conclusão deste diálogo."
     )]

    private string m_ProgressId;

    private int m_LastRandomSlot = -1;

    [Header("Interaction")]
    [SerializeField]
    private InputActionReference m_Interaction;

    [SerializeField]
    private CanvasGroup m_InteractionPrompt;

    [SerializeField, Min(0.01f)]
    private float m_PromptFadeDuration = 0.2f;

    [SerializeField, Tooltip("Se ativo, só vai mostrar o dialogo 1 vez. " +
                             "Na proxima vez que for dialogar com o Npc, " +
                             "vai mostrar sempre a última mensagem.")]
    private bool m_UseFirstTimeInteract;

    [Header("Audio Settings")]
    [SerializeField] private bool m_UseAudioMusic;

    private readonly HashSet<Collider2D> m_PlayerColliders = new();

    private PlayerImpactController m_PlayerInRange;
    private PlayerImpactController m_DialoguePlayer;

    private bool m_IsDialogueInProgress;

    private bool m_PromptIsVisible;
    private bool m_PromptTargetVisible;
    private bool m_PromptFadeRunning;
    private bool m_FirstTimeInteracting;
    private bool m_PreviousDialogueInputLock;

    private IPlayerState m_State;

    public string ProgressId => m_ProgressId;

    private void Awake()
    {
        m_InteractionPrompt.alpha = 0f;
        m_InteractionPrompt.interactable = false;
        m_InteractionPrompt.blocksRaycasts = false;

        m_PromptIsVisible = false;
        m_PromptTargetVisible = false;
        if (m_UseFirstTimeInteract) m_FirstTimeInteracting = true;

        m_State = FindFirstObjectByType<PlayerStateProvider>();
    }

    private void OnEnable()
    {
        if (m_Interaction == null || m_Interaction.action == null)
        {
            return;
        }

        m_Interaction.action.started += HandleInteraction;
        if (GameManager.Singleton != null)
            GameManager.Singleton.OnDialogueStarted += HandleStartDialogue;
    }

    private void OnDisable()
    {
        if (m_Interaction != null && m_Interaction.action != null)
            m_Interaction.action.started -= HandleInteraction;

        if (GameManager.Singleton != null)
            GameManager.Singleton.OnDialogueStarted -= HandleStartDialogue;

        if (m_DialoguePlayer != null)
        {
            m_DialoguePlayer.AreInputsLocked =
                m_PreviousDialogueInputLock;

            m_DialoguePlayer = null;
        }

        m_PreviousDialogueInputLock = false;

        m_PlayerColliders.Clear();
        m_PlayerInRange = null;
        m_IsDialogueInProgress = false;

        m_PromptTargetVisible = false;

        if (m_InteractionPrompt != null)
        {
            m_InteractionPrompt.alpha = 0f;
            m_PromptIsVisible = false;
        }
    }

    private bool HandleStartDialogue() => m_IsDialogueInProgress;

    private bool TryBuildDialogueSequence(out DialogueContext[] sequence)
    {
        sequence = System.Array.Empty<DialogueContext>();

        if (m_DialogueContext == null || m_DialogueContext.Count == 0)
            return false;

        switch (m_DialogueMode)
        {
            case DialogueMode.SingleSlot:
            {
                if (!IsValidSlot(m_Slot))
                    return false;

                sequence = new[] { m_DialogueContext[m_Slot] };
                return true;
            }

            case DialogueMode.MultipleSlots:
            {
                var selectedLines = new List<DialogueContext>();

                foreach (int selectedSlot in m_Slots)
                {
                    if (!IsValidSlot(selectedSlot))
                        continue;

                    selectedLines.Add(m_DialogueContext[selectedSlot]);
                }

                if (selectedLines.Count == 0)
                    return false;

                sequence = selectedLines.ToArray();
                return true;
            }

            case DialogueMode.RandomSlot:
            {
                var candidates = new List<int>();

                if (m_Slots.Count > 0)
                {
                    foreach (int selectedSlot in m_Slots)
                    {
                        if (IsValidSlot(selectedSlot) &&
                            !candidates.Contains(selectedSlot))
                        {
                            candidates.Add(selectedSlot);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < m_DialogueContext.Count; i++)
                        candidates.Add(i);
                }

                if (candidates.Count == 0)
                    return false;

                if (m_AvoidImmediateRandomRepeat &&
                    candidates.Count > 1)
                {
                    candidates.Remove(m_LastRandomSlot);
                }

                int randomSlot =
                    candidates[UnityEngine.Random.Range(0, candidates.Count)];

                m_LastRandomSlot = randomSlot;

                sequence = new[] { m_DialogueContext[randomSlot] };
                return true;
            }
        }

        return false;
    }

    private bool IsValidSlot(int index)
    {
        return m_DialogueContext != null &&
               index >= 0 &&
               index < m_DialogueContext.Count;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerImpactController player =
            other.GetComponentInParent<PlayerImpactController>();
        

        if (player == null)
        {
            return;
        }

        bool wasOutside = m_PlayerColliders.Count == 0;

        if (!m_PlayerColliders.Add(other))
            return;

        m_PlayerInRange = player;

        if (wasOutside)
        {
            RequestPromptVisibility(true);

            if (m_UseAudioMusic)
                AudioManager.Singleton?.Play(AudioTrack.NpcInteractionTrack);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!m_IsDialogueInProgress)
        {
            if (m_InteractionPrompt.alpha == 0f)
                _ = m_InteractionPrompt.FadeInAsync(m_PromptFadeDuration, TimeState.DeltaTime, 0);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!m_PlayerColliders.Remove(other))
            return;

        // Um segundo collider do jogador ainda pode estar na área.
        if (m_PlayerColliders.Count > 0)
            return;

        m_PlayerInRange = null;

        // Só inicia o fade quando o jogador sai completamente.
        RequestPromptVisibility(false);
        
        if (m_UseAudioMusic)
            AudioManager.Singleton?.StopMusic();
    }

    private void HandleInteraction(InputAction.CallbackContext context)
    {
        if (m_IsDialogueInProgress)
        {
            if (m_InteractionPrompt.alpha != 0f)
            {
                _ = m_InteractionPrompt.FadeOutAsync(m_PromptFadeDuration, TimeState.DeltaTime);
            }
            return;
        }

        if (m_State is { IsDashing: true } or
            { IsWalking: true } or
            { IsJumping: true } or
            { IsWallSliding: true } or
            { IsWallJumping: true })
            return;

        if (m_PlayerInRange == null) return;

        if (m_UseFirstTimeInteract)
        {
            if (!m_FirstTimeInteracting)
            {
                if (m_Slots.Count == 0)
                {
                    Debug.LogWarning(
                        "NpcDialogue: não há slots definidos para a última conversa.",
                        this
                    );

                    return;
                }

                m_Slot = m_Slots[^1];
                m_DialogueMode = DialogueMode.SingleSlot;
            }
        }

        _ = StartDialogueAsync();
        if (m_UseFirstTimeInteract) m_FirstTimeInteracting = false;
    }

    private async Awaitable StartDialogueAsync()
    {
        if (m_IsDialogueInProgress || m_PlayerInRange == null)
            return;

        if (!TryBuildDialogueSequence(
                out DialogueContext[] dialogueSequence))
        {
            Debug.LogWarning(
                "NpcDialogue: não foi possível montar a sequência de diálogo.",
                this
            );

            return;
        }

        PlayerImpactController player = m_PlayerInRange;

        m_IsDialogueInProgress = true;
        m_DialoguePlayer = player;

        m_PreviousDialogueInputLock = player.AreInputsLocked;
        player.AreInputsLocked = true;

        bool completedSuccessfully = false;

        try
        {
            await CallbackTrigger.StartDialogueWithPlayer(
                dialogueSequence
            );

            // Só registra quando a sequência de diálogo retorna normalmente.
            completedSuccessfully = true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }
        finally
        {
            bool shouldRegisterDialogue =
                completedSuccessfully &&
                !string.IsNullOrWhiteSpace(m_ProgressId);

            // Guarda a referência antes de limpar o estado.
            PlayerImpactController dialoguePlayer = m_DialoguePlayer;

            m_DialoguePlayer = null;

            // 1. Restaura o estado anterior dos controles.
            if (dialoguePlayer != null)
            {
                dialoguePlayer.AreInputsLocked =
                    m_PreviousDialogueInputLock;
            }

            m_PreviousDialogueInputLock = false;

            // 2. Encerra oficialmente o diálogo.
            m_IsDialogueInProgress = false;

            // 3. Só agora notifica o progresso global.
            // Isso permite que a transição comece sem competir
            // com a rotina de encerramento do diálogo.
            if (shouldRegisterDialogue)
            {
                DialogueProgressManager progress =
                    DialogueProgressManager.Singleton;

                if (progress != null)
                {
                    progress.RegisterDialogue(m_ProgressId);
                }
                else
                {
                    Debug.LogWarning(
                        "NpcDialogue: DialogueProgressManager não encontrado.",
                        this
                    );
                }
            }
        }
    }

    private void RequestPromptVisibility(bool visible)
    {
        m_PromptTargetVisible = visible;

        if (!m_PromptFadeRunning && m_InteractionPrompt != null)
            _ = UpdatePromptFadeAsync();
    }

    private async Awaitable UpdatePromptFadeAsync()
    {
        m_PromptFadeRunning = true;

        try
        {
            while (m_PromptIsVisible != m_PromptTargetVisible)
            {
                bool targetVisible = m_PromptTargetVisible;

                if (targetVisible)
                {
                    await m_InteractionPrompt.FadeInAsync(m_PromptFadeDuration, TimeState.UnscaledDeltaTime, 0);
                }
                else
                {
                    await m_InteractionPrompt.FadeOutAsync(
                        m_PromptFadeDuration,
                        TimeState.UnscaledDeltaTime
                    );
                }

                m_PromptIsVisible = targetVisible;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }
        finally
        {
            m_PromptFadeRunning = false;
        }

        // Caso a visibilidade tenha mudado durante um fade,
        // processa a nova solicitação.
        if (m_PromptIsVisible != m_PromptTargetVisible &&
            isActiveAndEnabled)
        {
            _ = UpdatePromptFadeAsync();
        }
    }
}
