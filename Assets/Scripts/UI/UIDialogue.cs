
using System.Collections.Generic;
using System.Threading;
using AcrossTheEdge.Callback;
using AcrossTheEdge.Dialogue;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UI
{
    public class UIDialogue : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private CanvasGroup m_TargetCanvasGroup;
        [SerializeField] private TMP_Text m_TargetText;

        [Header("Speaker UI")]
        [SerializeField] private TMP_Text m_SpeakerNameText;
        [SerializeField] private CanvasGroup m_SpeakerNameCanvasGroup;
        [SerializeField] private Image m_SpeakerImage;

        [Header("Speaker Name Fade")]
        [SerializeField, Min(0.01f)]
        private float m_NameFadeDuration = 0.3f;

        [Header("Typewriter")]
        [SerializeField, Min(1f)]
        private float m_CharactersPerSecond = 20f;

        [Header("Interaction Binding Settings")]
        [SerializeField] private InputActionReference m_InteractionAction;

        private CancellationTokenSource m_DialogueCts;

        private bool m_IsDialogueActive;
        private bool m_IsTyping;

        private bool m_FinishCurrentLineRequested;
        private bool m_AdvanceRequested;

        private bool m_IgnoreInteractionUntilRelease;

        private int m_DialogueStartedFrame;

        private void Awake()
        {
            if (m_TargetCanvasGroup == null || m_TargetText == null)
            {
                Debug.LogError(
                    "UIDialogue: CanvasGroup ou TMP_Text não foi atribuído.",
                    this
                );

                enabled = false;
                return;
            }

            SetDialogueVisible(false);
            ClearSpeaker();
        }

        private void OnEnable()
        {
            CallbackTrigger.OnDialogueWithPlayerStarted += HandleDialogue;

            if (m_InteractionAction != null &&
                m_InteractionAction.action != null)
            {
                m_InteractionAction.action.started += HandleInteraction;
                m_InteractionAction.action.canceled +=
                    HandleInteractionCanceled;
            }
        }

        private void OnDisable()
        {
            CallbackTrigger.OnDialogueWithPlayerStarted -= HandleDialogue;

            if (m_InteractionAction != null &&
                m_InteractionAction.action != null)
            {
                m_InteractionAction.action.started -= HandleInteraction;
                m_InteractionAction.action.canceled -=
                    HandleInteractionCanceled;
            }

            m_DialogueCts?.Cancel();
        }

        private void HandleInteraction(InputAction.CallbackContext context)
        {
            if (!m_IsDialogueActive)
                return;

            if (m_IgnoreInteractionUntilRelease)
                return;

            if (Time.frameCount == m_DialogueStartedFrame)
                return;

            if (m_IsTyping)
            {
                m_FinishCurrentLineRequested = true;
                return;
            }

            m_AdvanceRequested = true;
        }

        private void HandleInteractionCanceled(
            InputAction.CallbackContext context)
        {
            if (m_IsDialogueActive)
                m_IgnoreInteractionUntilRelease = false;
        }

        private async Awaitable HandleDialogue(
            IReadOnlyList<DialogueContext> contexts)
        {
            if (contexts == null || contexts.Count == 0)
                return;

            if (m_IsDialogueActive || m_DialogueCts != null)
                return;

            var cts = new CancellationTokenSource();
            m_DialogueCts = cts;

            CancellationToken token = cts.Token;

            m_IsDialogueActive = true;
            m_DialogueStartedFrame = Time.frameCount;

            m_IsTyping = false;
            m_FinishCurrentLineRequested = false;
            m_AdvanceRequested = false;

            m_IgnoreInteractionUntilRelease =
                m_InteractionAction != null &&
                m_InteractionAction.action != null &&
                m_InteractionAction.action.IsPressed();

            try
            {
                SetDialogueVisible(true);

                for (int i = 0; i < contexts.Count; i++)
                {
                    token.ThrowIfCancellationRequested();

                    m_AdvanceRequested = false;

                    await DisplayLineAsync(contexts[i], token);

                    // Aguarda o jogador avançar para a próxima fala.
                    while (!m_AdvanceRequested)
                    {
                        token.ThrowIfCancellationRequested();
                        await Awaitable.NextFrameAsync(token);
                    }
                }
            }
            catch (System.OperationCanceledException)
            {
                // O diálogo foi interrompido.
            }
            finally
            {
                if (m_DialogueCts == cts)
                {
                    m_DialogueCts = null;

                    m_IsDialogueActive = false;
                    m_IsTyping = false;

                    SetDialogueVisible(false);
                    ClearSpeaker();
                }

                cts.Dispose();
            }
        }

        private async Awaitable DisplayLineAsync(
            DialogueContext line,
            CancellationToken token)
        {
            // Atualiza os dados do personagem que está falando.
            await UpdateSpeakerAsync(line, token);

            // Atualiza o texto da fala.
            m_TargetText.text = line.Text ?? string.Empty;
            m_TargetText.maxVisibleCharacters = 0;
            m_TargetText.ForceMeshUpdate();

            int characterCount = m_TargetText.textInfo.characterCount;
            int visibleCharacters = 0;

            float timer = 0f;

            float characterInterval =
                1f / Mathf.Max(1f, m_CharactersPerSecond);

            m_IsTyping = visibleCharacters < characterCount;

            while (visibleCharacters < characterCount)
            {
                token.ThrowIfCancellationRequested();

                if (m_FinishCurrentLineRequested)
                {
                    visibleCharacters = characterCount;
                    break;
                }

                timer += Time.unscaledDeltaTime;

                while (timer >= characterInterval &&
                       visibleCharacters < characterCount)
                {
                    visibleCharacters++;
                    timer -= characterInterval;
                }

                m_TargetText.maxVisibleCharacters = visibleCharacters;

                if (visibleCharacters < characterCount)
                    await Awaitable.NextFrameAsync(token);
            }

            m_TargetText.maxVisibleCharacters = characterCount;

            m_IsTyping = false;
            m_FinishCurrentLineRequested = false;
        }

        private async Awaitable UpdateSpeakerAsync(
            DialogueContext line,
            CancellationToken token)
        {
            string speakerName = line.SpeakerName?.Trim();

            bool hasSpeakerName = !string.IsNullOrEmpty(speakerName);

            // Atualiza o nome.
            if (m_SpeakerNameText != null)
            {
                m_SpeakerNameText.text =
                    hasSpeakerName ? speakerName : string.Empty;
            }

            // Atualiza o retrato independentemente da presença do nome.
            if (m_SpeakerImage != null)
            {
                m_SpeakerImage.sprite = line.SpeakerSprite;
                m_SpeakerImage.enabled = line.SpeakerSprite != null;
            }

            if (m_SpeakerNameCanvasGroup == null)
                return;

            // Sem nome recebido, mantém o elemento oculto.
            if (!hasSpeakerName)
            {
                m_SpeakerNameCanvasGroup.alpha = 0f;
                return;
            }

            // Primeira aparição do nome: executa Fade In.
            if (line.IsFirstTimeNameComeUp)
            {
                m_SpeakerNameCanvasGroup.alpha = 0f;

                await m_SpeakerNameCanvasGroup.FadeInAsync(
                    m_NameFadeDuration,
                    TimeState.UnscaledDeltaTime,
                    0f
                );

                token.ThrowIfCancellationRequested();
            }
            else
            {
                // Nome já apresentado anteriormente: exibe sem animação.
                m_SpeakerNameCanvasGroup.alpha = 1f;
            }
        }

        private void ClearSpeaker()
        {
            if (m_SpeakerNameText != null)
                m_SpeakerNameText.text = string.Empty;

            if (m_SpeakerImage != null)
            {
                m_SpeakerImage.sprite = null;
                m_SpeakerImage.enabled = false;
            }
        }

        private void SetDialogueVisible(bool visible)
        {
            m_TargetCanvasGroup.alpha = visible ? 1f : 0f;
            m_TargetCanvasGroup.interactable = false;
            m_TargetCanvasGroup.blocksRaycasts = false;
        }
    }
}
