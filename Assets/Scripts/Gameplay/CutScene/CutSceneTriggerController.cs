using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AcrossTheEdge.Callback;
using AcrossTheEdge.Dialogue;
using AcrossTheEdge.Managers;
using Gameplay;
using UnityEngine;
using UnityEngine.Playables;

namespace Gameplay.CutScene
{
    [RequireComponent(typeof(BoxCollider2D))]
    public class CutSceneTriggerController : MonoBehaviour
    {
        [Header("Playable Director Reference")]
        [SerializeField]
        private PlayableDirector m_Director;

        [Header("Activation Settings")]
        [SerializeField]
        private bool m_ExternalActivationOnly;

        [Header("Progression Requirements")]
        [SerializeField]
        private bool m_RequireAllCoins = true;

        [Tooltip("Todos os NPCs obrigatórios da fase.")]
        [SerializeField]
        private List<NpcDialogue> m_RequiredNpcDialogues = new();

        [Header("Debugging Settings")]
        [SerializeField]
        private bool m_UseDebugs;

        private BoxCollider2D m_Collider;

        private Task<bool> m_PlaybackTask;
        private TaskCompletionSource<bool> m_PlaybackCompletion;

        private bool m_HasPlayedToCompletion;
        private bool m_IsStartingFromTrigger;
        private bool m_CompletionEventRaised;
        private bool m_PlaybackStarted;

        public bool HasPlayedToCompletion => m_HasPlayedToCompletion;
        
        public bool AllRequiredCoinsCollected =>
            !m_RequireAllCoins || HasCollectedAllCoins();

        public bool AllRequiredDialoguesCompleted =>
            HasCompletedAllRequiredDialogues();

        public bool HasMetRequirements =>
            AllRequiredCoinsCollected &&
            AllRequiredDialoguesCompleted;

        public event Action<bool> OnCutSceneCompleted;

        private void Awake()
        {
            m_Collider = GetComponent<BoxCollider2D>();
            m_Collider.isTrigger = true;

            if (m_Director == null)
            {
                Debug.LogError(
                    "[CutSceneTriggerController] " +
                    "PlayableDirector não atribuído.",
                    this
                );

                enabled = false;
                return;
            }

            m_Director.extrapolationMode = DirectorWrapMode.None;
            m_Director.playOnAwake = false;
        }

        private void OnEnable()
        {
            if (m_Director == null)
                return;

            m_Director.played += HandleDirectorPlayed;
            m_Director.stopped += HandleDirectorStopped;
        }

        private void OnDisable()
        {
            if (m_Director != null)
            {
                m_Director.played -= HandleDirectorPlayed;
                m_Director.stopped -= HandleDirectorStopped;
            }

            m_PlaybackStarted = false;
            m_PlaybackCompletion?.TrySetResult(false);

            if (m_Director != null &&
                m_Director.state == PlayState.Playing)
            {
                m_Director.Stop();
            }

            m_IsStartingFromTrigger = false;
        }

        // ==================================================
        // PLAYER TRIGGER
        // ==================================================

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryStartFromTrigger(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            // Permite iniciar a cutscene caso o jogador entre
            // antes de cumprir os requisitos e permaneça na área.
            TryStartFromTrigger(other);
        }

        private void TryStartFromTrigger(Collider2D other)
        {
            Debug.Log($"[CUT] TryStartFromTrigger ENTROU. " +
                      $"Other='{other.name}' Tag='{other.tag}'.", this);

            if (m_ExternalActivationOnly)
            {
                Debug.Log("[CUT] BLOQUEADO: m_ExternalActivationOnly = true.", this);
                return;
            }

            if (m_HasPlayedToCompletion)
            {
                Debug.Log("[CUT] BLOQUEADO: já foi concluída.", this);
                return;
            }

            if (m_IsStartingFromTrigger)
            {
                Debug.Log("[CUT] BLOQUEADO: já está iniciando.", this);
                return;
            }

            if (m_PlaybackTask is { IsCompleted: false })
            {
                Debug.Log("[CUT] BLOQUEADO: m_PlaybackTask pendente.", this);
                return;
            }

            PlayerImpactController impact =
                other.GetComponentInParent<PlayerImpactController>();

            if (impact == null)
            {
                Debug.Log($"[CUT] BLOQUEADO: GetComponentInParent<PlayerImpactController>() " +
                          $"em '{other.name}' retornou null.", this);
                return;
            }

            if (!impact.gameObject.CompareTag("Player"))
            {
                Debug.Log($"[CUT] BLOQUEADO: impact='{impact.gameObject.name}' " +
                          $"não tem tag Player (tag atual: '{impact.gameObject.tag}').", this);
                return;
            }

            if (!EvaluateRequirements())
            {
                Debug.Log("[CUT] BLOQUEADO: EvaluateRequirements() = false " +
                          "(coisas/requisitos).", this);
                return;
            }

            Debug.Log("[CUT] TUDO OK, disparando cutscene.", this);

            m_IsStartingFromTrigger = true;
            m_PlaybackStarted = true;

            if (m_Director.state != PlayState.Playing)
            {
                m_Director.time = 0d;
                m_Director.Play();
            }

            _ = StartFromTriggerAsync(impact);
        }

        private async Awaitable StartFromTriggerAsync(
            PlayerImpactController impact)
        {
            bool previousInputLock = impact.AreInputsLocked;
            bool completed = false;

            impact.AreInputsLocked = true;

            try
            {
                completed = await PlayAndWaitCoreAsync();
            }
            finally
            {
                if (impact != null)
                    impact.AreInputsLocked = previousInputLock;

                m_IsStartingFromTrigger = false;
            }

            if (completed)
                NotifyCutSceneCompleted();
        }

        // ==================================================
        // REQUIREMENTS
        // ==================================================

        private bool EvaluateRequirements()
        {
            bool coinsCompleted = AllRequiredCoinsCollected;
            bool dialoguesCompleted = AllRequiredDialoguesCompleted;

            bool result = coinsCompleted && dialoguesCompleted;

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[CutSceneTriggerController: {name}]\n" +
                    $"Todas as moedas: {coinsCompleted}\n" +
                    $"Todos os diálogos: {dialoguesCompleted}\n" +
                    $"Requisitos cumpridos: {result}",
                    this
                );
            }

            return result;
        }

        private bool HasCollectedAllCoins()
        {
            QuantityManager quantityManager = QuantityManager.Singleton;

            if (ScoreReacherBehaviour.Singleton == null ||
                quantityManager == null)
            {
                Debug.LogWarning(
                    "[CutSceneTrigger] ScoreReacher ou QuantityManager nulo. " +
                    "Coins considerados NÃO coletados.", this);
                return false;
            }

            bool reached = CallbackTrigger.ScoreReached(quantityManager.Coin);

            Debug.Log(
                $"[CutSceneTrigger] Moedas: {quantityManager.Coin} " +
                $"Alvo: {ScoreReacherBehaviour.Singleton} " +
                $"Reached={reached}", this);

            return reached;
        }

        private bool HasCompletedAllRequiredDialogues()
        {
            if (m_RequiredNpcDialogues == null ||
                m_RequiredNpcDialogues.Count == 0)
            {
                Debug.LogWarning(
                    "[CutSceneTrigger] Lista Required NPC Dialogues vazia. " +
                    "Cutscene nunca vai rodar.", this);
                return false;
            }

            DialogueProgressManager progress =
                DialogueProgressManager.Singleton;

            if (progress == null)
            {
                Debug.LogError("[CutSceneTrigger] DialogueProgressManager nulo.", this);
                return false;
            }

            bool allOk = true;

            foreach (NpcDialogue npc in m_RequiredNpcDialogues)
            {
                if (npc == null)
                {
                    Debug.LogWarning(
                        $"[CutSceneTrigger] Item NULO na lista Required NPC Dialogues. " +
                        $"Índice problemático. Todos os diálogos vão falhar.", this);
                    allOk = false;
                    continue;
                }

                string id = npc.ProgressId;

                if (string.IsNullOrWhiteSpace(id))
                {
                    Debug.LogWarning(
                        $"[CutSceneTrigger] NPC '{npc.name}' tem ProgressId vazio. " +
                        $"Cutscene bloqueada.", this);
                    allOk = false;
                    continue;
                }

                bool done = progress.HasCompletedDialogue(id);

                Debug.Log(
                    $"[CutSceneTrigger] Requerido: NPC='{npc.name}' " +
                    $"ProgressId='{id}' Concluído={done}", this);

                if (!done) allOk = false;
            }

            return allOk;
        }

        // ==================================================
        // EXTERNAL ACTIVATION
        // ==================================================

        public async Task<bool> PlayAndWaitAsync()
        {
            bool completed = await PlayAndWaitCoreAsync();

            if (completed)
                NotifyCutSceneCompleted();

            return completed;
        }

        private async Task<bool> PlayAndWaitCoreAsync()
        {
            if (m_Director == null ||
                m_Director.playableAsset == null)
            {
                Debug.LogError(
                    "[CutSceneTriggerController] " +
                    "PlayableDirector ou PlayableAsset inválido.",
                    this
                );

                return false;
            }

            if (m_HasPlayedToCompletion)
                return true;

            // A chamada externa também precisa respeitar
            // as exigências da cutscene.
            if (!EvaluateRequirements())
                return false;

            if (m_PlaybackTask == null ||
                m_PlaybackTask.IsCompleted)
            {
                m_PlaybackTask = ExecuteDirectorAsync();
            }

            return await m_PlaybackTask;
        }

        private async Task<bool> ExecuteDirectorAsync()
        {
            var completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            m_PlaybackCompletion = completion;

            try
            {
                if (m_Director.state != PlayState.Playing)
                {
                    m_Director.time = 0d;

                    m_PlaybackStarted = true;

                    m_Director.Play();
                }

                return await completion.Task;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return false;
            }
            finally
            {
                if (m_PlaybackCompletion == completion)
                    m_PlaybackCompletion = null;
            }
        }

        private void NotifyCutSceneCompleted()
        {
            if (!m_HasPlayedToCompletion ||
                m_CompletionEventRaised)
            {
                return;
            }

            m_CompletionEventRaised = true;

            if (m_UseDebugs)
            {
                Debug.Log(
                    "[CutSceneTriggerController] " +
                    "Cutscene concluída com sucesso.",
                    this
                );
            }

            OnCutSceneCompleted?.Invoke(true);
        }

        // ==================================================
        // DIRECTOR EVENTS
        // ==================================================

        private void HandleDirectorPlayed(PlayableDirector director)
        {
            if (!m_UseDebugs)
                return;

            Debug.Log(
                $"[CUTSCENE PLAYED] {director.name}",
                this
            );
        }

        private void HandleDirectorStopped(PlayableDirector director)
        {
            if (!m_PlaybackStarted)
                return;

            m_PlaybackStarted = false;
            m_HasPlayedToCompletion = true;

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[CUTSCENE STOPPED] {director.name}\n" +
                    $"Tempo: {director.time:F3}/{director.duration:F3}\n" +
                    $"Concluída: {m_HasPlayedToCompletion}",
                    this
                );
            }

            m_PlaybackCompletion?.TrySetResult(true);
        }
    }
}
