
using System.Collections.Generic;
using System.Threading;
using AcrossTheEdge.Dialogue;
using AcrossTheEdge.Managers;
using UnityEngine;

public class NpcActivatorSystem : MonoBehaviour
{
    private enum ActivationMode
    {
        OnStart,
        OnPlayerEnter,
        OnCoinThreshold,
        OnDialogueAndPlayerEnter
    }

    public enum DialogueRequirementKind
    {
        None,
        CustomId,
        Phase3Philosopher,
        SecretPhasePhilosopher
    }

    [Header("NPC Settings")]
    [SerializeField] private List<GameObject> m_NpcPrefabs = new();
    [SerializeField] private int m_TargetIndex;

    [Header("Activation Settings")]
    [SerializeField] private ActivationMode m_ActivationMode;

    [Min(1)]
    [SerializeField] private int m_RequiredCoins = 10;

    [Header("Dialogue Requirement")]
    [SerializeField]
    private DialogueRequirementKind m_DialogueRequirementKind =
        DialogueRequirementKind.None;

    [SerializeField] private bool m_RequirePreviousDialogue;
    [SerializeField] private string m_RequiredDialogueId;

    [Header("Debugging Settings")]
    [SerializeField] private bool m_UseDebugs;

    private QuantityManager m_QuantityManager;
    private DialogueProgressManager m_ProgressManager;
    private PlayerHealthController m_HealthController;

    private readonly HashSet<Collider2D> m_PlayerColliders = new();
    private bool m_TargetActivated;

    private void OnValidate()
    {
        if (m_NpcPrefabs != null && m_NpcPrefabs.Count > 0)
            m_TargetIndex = Mathf.Clamp(m_TargetIndex, 0, m_NpcPrefabs.Count - 1);

        m_RequiredCoins = Mathf.Max(1, m_RequiredCoins);
    }

    private void Awake()
    {
        // Garante que o NPC de destino comece inativo ANTES
        // de qualquer trigger disparar.
        InitializeTargetState();
    }

    private void OnEnable()
    {
        BindQuantityManager();
        BindProgressManager();
    }

    private void Start()
    {
        BindQuantityManager();
        BindProgressManager();
        TryActivateTarget();
    }

    private void OnDisable()
    {
        UnbindQuantityManager();
        UnbindProgressManager();
        UnsubscribePlayerDeath();
        m_PlayerColliders.Clear();
    }
    
    private void BindProgressManager()
    {
        DialogueProgressManager manager = DialogueProgressManager.Singleton;
        if (manager == m_ProgressManager)
            return;

        UnbindProgressManager();
        m_ProgressManager = manager;

        if (m_ProgressManager != null)
            m_ProgressManager.OnProgressChanged += HandleProgressChanged;
    }
    
    private void UnbindProgressManager()
    {
        if (m_ProgressManager == null)
            return;

        m_ProgressManager.OnProgressChanged -= HandleProgressChanged;
        m_ProgressManager = null;
    }
    
    private void HandleProgressChanged()
    {
        // Se o player já está dentro e falou com o filósofo,
        // a troca filósofo -> final acontece agora.
        TryActivateTarget();
    }

    private void InitializeTargetState()
    {
        if (m_NpcPrefabs == null ||
            m_TargetIndex <= 0 ||
            m_TargetIndex >= m_NpcPrefabs.Count)
        {
            return;
        }

        GameObject target = m_NpcPrefabs[m_TargetIndex];
        if (target != null)
            target.SetActive(false);
    }

    // ==================================================
    // QUANTITY MANAGER
    // ==================================================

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
        if (m_ActivationMode != ActivationMode.OnCoinThreshold)
            return;

        TryActivateTarget();
    }

    // ==================================================
    // PLAYER DETECTION
    // ==================================================

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!TryGetPlayer(other, out PlayerHealthController health))
            return;

        bool wasOutside = m_PlayerColliders.Count == 0;

        if (!m_PlayerColliders.Add(other))
            return;

        if (!wasOutside)
            return;

        m_HealthController = health;

        m_HealthController.OnPlayerDied -= HandlePlayerDied;
        m_HealthController.OnPlayerDied += HandlePlayerDied;

        // A tentativa acontece somente na entrada inicial
        // do jogador no trigger.
        TryActivateTarget();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!m_PlayerColliders.Remove(other))
            return;

        if (m_PlayerColliders.Count > 0)
            return;

        UnsubscribePlayerDeath();
    }

    private bool TryGetPlayer(
        Collider2D other,
        out PlayerHealthController health)
    {
        health = null;

        if (other == null)
            return false;

        Rigidbody2D playerBody = other.attachedRigidbody;

        if (playerBody != null)
        {
            health = playerBody.GetComponent<PlayerHealthController>();
        }

        if (health == null)
        {
            health = other.GetComponentInParent<PlayerHealthController>();
        }

        if (health == null)
            return false;

        GameObject playerRoot = playerBody != null
            ? playerBody.gameObject
            : health.gameObject;

        return playerRoot.CompareTag("Player");
    }

    // ==================================================
    // ACTIVATION REQUIREMENTS
    // ==================================================

    private bool MeetsActivationRequirements()
    {
        switch (m_ActivationMode)
        {
            case ActivationMode.OnStart:
                return true;

            case ActivationMode.OnPlayerEnter:
                return m_PlayerColliders.Count > 0;

            case ActivationMode.OnCoinThreshold:
                return m_QuantityManager != null &&
                       m_QuantityManager.Coin >= m_RequiredCoins &&
                       MeetsDialogueRequirement(false);

            case ActivationMode.OnDialogueAndPlayerEnter:
                // Este modo SEMPRE exige um ID válido e concluído.
                return m_PlayerColliders.Count > 0 &&
                       MeetsDialogueRequirement(true);

            default:
                return false;
        }
    }

    private bool MeetsDialogueRequirement(bool forceRequired)
    {
        if (!forceRequired && !m_RequirePreviousDialogue)
            return true;

        if (string.IsNullOrWhiteSpace(m_RequiredDialogueId))
        {
            if (m_UseDebugs)
            {
                Debug.LogError(
                    $"[NpcActivatorSystem: {name}] " +
                    "O ID do diálogo obrigatório está vazio.",
                    this
                );
            }

            return false;
        }

        DialogueProgressManager progress =
            DialogueProgressManager.Singleton;

        bool completed =
            progress != null &&
            progress.HasCompletedDialogue(m_RequiredDialogueId);

        if (m_UseDebugs)
        {
            Debug.Log(
                $"[NpcActivatorSystem: {name}]\n" +
                $"Modo: {m_ActivationMode}\n" +
                $"NPC de destino: {m_TargetIndex}\n" +
                $"Diálogo exigido: {m_RequiredDialogueId}\n" +
                $"Diálogo concluído: {completed}\n" +
                $"Jogador dentro do trigger: " +
                $"{m_PlayerColliders.Count > 0}",
                this
            );
        }

        if (m_UseDebugs)
        {
            Debug.Log($"[ACTIVATOR: {name}] Requerido='{m_RequiredDialogueId}' Concluído={completed} ", this);
        }

        return completed;
    }

    // ==================================================
    // NPC ACTIVATION
    // ==================================================

    private void TryActivateTarget()
    {
        if (m_TargetActivated)
            return;

        if (!MeetsActivationRequirements())
        {
            if (m_UseDebugs)
            {
                Debug.Log(
                    $"[NpcActivatorSystem: {name}] " +
                    "Ativação ignorada. Requisitos não cumpridos.",
                    this
                );
            }

            return;
        }

        if (m_NpcPrefabs == null ||
            m_TargetIndex < 0 ||
            m_TargetIndex >= m_NpcPrefabs.Count)
        {
            Debug.LogWarning(
                $"[NpcActivatorSystem: {name}] " +
                "Índice de NPC inválido.",
                this
            );

            return;
        }

        GameObject targetNpc = m_NpcPrefabs[m_TargetIndex];

        if (targetNpc == null)
        {
            Debug.LogWarning(
                $"[NpcActivatorSystem: {name}] " +
                "NPC de destino não atribuído.",
                this
            );

            return;
        }

        GameObject previousNpc = null;

        if (m_TargetIndex > 0)
        {
            previousNpc = m_NpcPrefabs[m_TargetIndex - 1];
        }

        if (previousNpc != null && previousNpc != targetNpc)
        {
            previousNpc.SetActive(false);
        }

        targetNpc.SetActive(true);

        m_TargetActivated = true;

        if (m_UseDebugs)
        {
            Debug.Log(
                $"[NpcActivatorSystem: {name}] " +
                $"SWITCH CONCLUÍDO\n" +
                $"Anterior: {previousNpc?.name ?? "Nenhum"}\n" +
                $"Ativado: {targetNpc.name}\n" +
                $"Índice: {m_TargetIndex}",
                this
            );
        }
    }

    // ==================================================
    // PLAYER DEATH
    // ==================================================

    private async Awaitable HandlePlayerDied()
    {
        using var ct = new CancellationTokenSource();

        await Awaitable.NextFrameAsync(ct.Token);

        m_PlayerColliders.Clear();

        UnsubscribePlayerDeath();
    }

    private void UnsubscribePlayerDeath()
    {
        if (m_HealthController == null)
            return;

        m_HealthController.OnPlayerDied -= HandlePlayerDied;
        m_HealthController = null;
    }
    
    private string ResolveRequiredDialogueId()
    {
        switch (m_DialogueRequirementKind)
        {
            case DialogueRequirementKind.CustomId:
                return m_RequiredDialogueId;

            case DialogueRequirementKind.Phase3Philosopher:
                return m_ProgressManager?.PhilosopherNpcId;

            case DialogueRequirementKind.SecretPhasePhilosopher:
                return m_ProgressManager?.SecretPhasePhilosopherNpcId;

            default:
                return null;
        }
    }
}
