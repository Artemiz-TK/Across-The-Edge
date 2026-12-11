using System;
using System.Collections.Generic;
using UnityEngine;

namespace AcrossTheEdge.Dialogue
{
    public class DialogueProgressManager : MonoBehaviour
    {
        private static DialogueProgressManager s_Instance;

        public static DialogueProgressManager Singleton => s_Instance;

        [Header("Secret Phase Requirements")]
        [SerializeField, Min(1)]
        private int m_RequiredTotalDialogueCount = 7;

        [SerializeField]
        private string m_FirstPhase3NpcId = "fase3.npc01";

        [SerializeField]
        private string m_PhilosopherNpcId = "fase3.filosofico";

        [SerializeField]
        private string m_FinalNpcId = "fase3.final";

        [Header("Secret Phase (Phase 4) Requirements")]
        [SerializeField]
        private string m_SecretPhasePhilosopherNpcId = "fasesecreta.filosofico";

        [SerializeField]
        private string m_SecretPhaseFinalNpcId = "fasesecreta.final";

        [Header("Debugs Settings")]
        [SerializeField] private bool m_UseDebugs;

        private readonly HashSet<string> m_CompletedDialogues = new();

        private SaveSystem m_SaveSystem;

        public int TotalCompletedDialogues => m_CompletedDialogues.Count;

        public bool HasReachedDialogueRequirement =>
            TotalCompletedDialogues >= m_RequiredTotalDialogueCount;

        public string PhilosopherNpcId => m_PhilosopherNpcId;

        public bool HasCompletedPhilosopher =>
            HasCompletedDialogue(m_PhilosopherNpcId);

        public bool CanActivateFinalNpc =>
            HasCompletedPhilosopher;
        
        public int RequiredTotalDialogueCount =>
            m_RequiredTotalDialogueCount;

        public bool IsSecretPhaseUnlocked =>
            HasReachedDialogueRequirement &&
            HasCompletedDialogue(m_FirstPhase3NpcId) &&
            HasCompletedPhilosopher &&
            HasCompletedDialogue(m_FinalNpcId);

        public string SecretPhasePhilosopherNpcId => m_SecretPhasePhilosopherNpcId;
        public string SecretPhaseFinalNpcId => m_SecretPhaseFinalNpcId;

        public bool HasCompletedSecretPhilosopher =>
            HasCompletedDialogue(m_SecretPhasePhilosopherNpcId);

        public bool CanActivateSecretFinalNpc =>
            HasCompletedSecretPhilosopher;

        public bool IsSecretPhaseCompleted =>
            HasCompletedSecretPhilosopher &&
            HasCompletedDialogue(m_SecretPhaseFinalNpcId);

        public event Action<string> OnDialogueCompleted;
        public event Action OnProgressChanged;
        public event Action OnSecretPhaseUnlocked;

        // ==================================================
        // UNITY LIFECYCLE
        // ==================================================

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        
        private void OnEnable()
        {
            SaveSystem.OnInstanceReady += HandleSaveSystemReady;

            BindSaveSystem(SaveSystem.Singleton);
        }

        private void Start()
        {
            // Segunda tentativa caso o SaveSystem tenha sido inicializado
            // depois do OnEnable deste componente.
            BindSaveSystem(SaveSystem.Singleton);
        }

        private void OnDisable()
        {
            SaveSystem.OnInstanceReady -= HandleSaveSystemReady;

            UnbindSaveSystem();
        }

        private void HandleSaveSystemReady(SaveSystem saveSystem)
        {
            BindSaveSystem(saveSystem);
        }

        private void BindSaveSystem(SaveSystem saveSystem)
        {
            if (saveSystem == m_SaveSystem)
                return;

            UnbindSaveSystem();

            m_SaveSystem = saveSystem;

            if (m_SaveSystem == null)
                return;

            m_SaveSystem.OnCampaignProgressReset += HandleCampaignProgressReset;
            m_SaveSystem.OnSaveDeleted += HandleSaveDeleted;

            // Restaura os diálogos assim que o SaveSystem estiver disponível.
            RestoreProgressFromSave();
        }

        private void UnbindSaveSystem()
        {
            if (m_SaveSystem == null)
                return;

            m_SaveSystem.OnCampaignProgressReset -= HandleCampaignProgressReset;
            m_SaveSystem.OnSaveDeleted -= HandleSaveDeleted;

            m_SaveSystem = null;
        }


        private void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        // ==================================================
        // SAVE SYSTEM
        // ==================================================

        private void BindSaveSystem()
        {
            SaveSystem saveSystem = SaveSystem.Singleton;

            if (saveSystem == m_SaveSystem)
                return;

            UnbindSaveSystem();

            m_SaveSystem = saveSystem;

            if (m_SaveSystem != null)
                m_SaveSystem.OnSaveDeleted += HandleSaveDeleted;
        }

        private void HandleCampaignProgressReset()
        {
            m_CompletedDialogues.Clear();

            if (m_UseDebugs)
            {
                Debug.Log(
                    "DialogueProgressManager: progresso da campanha reiniciado.",
                    this
                );
            }

            OnProgressChanged?.Invoke();
        }

        private void RestoreProgressFromSave()
        {
            m_CompletedDialogues.Clear();

            if (m_SaveSystem != null &&
                m_SaveSystem.TryGetSave(out SaveSystem.SaveContext context))
            {
                if (context.CompletedDialogueIds != null)
                {
                    foreach (string dialogueId in context.CompletedDialogueIds)
                    {
                        if (!string.IsNullOrWhiteSpace(dialogueId))
                            m_CompletedDialogues.Add(dialogueId);
                    }
                }
            }

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"Progresso restaurado: {TotalCompletedDialogues} diálogos.",
                    this
                );
            }

            OnProgressChanged?.Invoke();

            if (IsSecretPhaseUnlocked)
                OnSecretPhaseUnlocked?.Invoke();
        }

        private void HandleSaveDeleted()
        {
            m_CompletedDialogues.Clear();

            if (m_UseDebugs)
                Debug.Log("Progresso dos diálogos reiniciado.", this);

            OnProgressChanged?.Invoke();
        }

        private void PersistProgress()
        {
            if (m_SaveSystem == null || !m_SaveSystem.HasSave)
                return;

            if (!m_SaveSystem.SaveCompletedDialogueIds(m_CompletedDialogues))
            {
                Debug.LogWarning(
                    "DialogueProgressManager: não foi possível salvar " +
                    "o progresso dos diálogos.",
                    this
                );
            }
        }

        // ==================================================
        // DIALOGUE REGISTRATION
        // ==================================================

        public bool RegisterDialogue(string dialogueId)
        {
            if (m_UseDebugs)
            {

                Debug.Log($"[PROGRESS] RegisterDialogue('{dialogueId}') — " +
                          $"já existia? {m_CompletedDialogues.Contains(dialogueId)} — " +
                          $"total antes: {m_CompletedDialogues.Count} — " +
                          $"IDs atuais: [{string.Join(", ", m_CompletedDialogues)}]", this);
            }

            if (string.IsNullOrWhiteSpace(dialogueId))
            {
                Debug.LogWarning(
                    "DialogueProgressManager: identificador inválido.",
                    this
                );

                return false;
            }

            if (dialogueId == m_FinalNpcId && !CanActivateFinalNpc)
            {
                Debug.LogWarning(
                    "DialogueProgressManager: o NPC final foi acessado " +
                    "antes de cumprir os requisitos.",
                    this
                );
                return false;
            }
            
            if (dialogueId == m_SecretPhaseFinalNpcId &&
                !CanActivateSecretFinalNpc)
            {
                Debug.LogWarning(
                    "DialogueProgressManager: o NPC final da fase secreta " +
                    "foi acessado antes de cumprir os requisitos.",
                    this
                );
                return false;
            }

            bool wasUnlocked = IsSecretPhaseUnlocked;

            // Evita contar o mesmo diálogo mais de uma vez.
            if (!m_CompletedDialogues.Add(dialogueId))
                return false;

            PersistProgress();

            if (m_UseDebugs)
            {
                Debug.Log(
                    $"Diálogo registrado: {dialogueId}. " +
                    $"Total: {TotalCompletedDialogues}",
                    this
                );
            }

            OnDialogueCompleted?.Invoke(dialogueId);
            OnProgressChanged?.Invoke();

            if (!wasUnlocked && IsSecretPhaseUnlocked)
            {
                if (m_UseDebugs)
                    Debug.Log("Fase secreta desbloqueada!", this);

                OnSecretPhaseUnlocked?.Invoke();
            }

            return true;
        }

        // ==================================================
        // PROGRESS QUERIES
        // ==================================================

        public bool HasCompletedDialogue(string dialogueId)
        {
            return !string.IsNullOrWhiteSpace(dialogueId) &&
                   m_CompletedDialogues.Contains(dialogueId);
        }

        // ==================================================
        // RESET
        // ==================================================

        public void ResetSecretPhaseProgress()
        {
            if (!string.IsNullOrWhiteSpace(m_SecretPhasePhilosopherNpcId))
                m_CompletedDialogues.Remove(m_SecretPhasePhilosopherNpcId);

            if (!string.IsNullOrWhiteSpace(m_SecretPhaseFinalNpcId))
                m_CompletedDialogues.Remove(m_SecretPhaseFinalNpcId);

            PersistProgress();
            OnProgressChanged?.Invoke();
        }
        
        public void ResetProgress()
        {
            m_CompletedDialogues.Clear();

            PersistProgress();

            OnProgressChanged?.Invoke();
        }
    }
}
