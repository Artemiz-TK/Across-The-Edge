
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerStateProvider))]
public class PlayerFootstepController : MonoBehaviour
{
    [Header("Footstep Settings")]
    [SerializeField, Min(0.1f)]
    private float m_StepDistance = 1.8f;

    [SerializeField, Min(0f)]
    private float m_MinMovementSpeed = 0.2f;

    private Rigidbody2D m_Body;
    private PlayerStateProvider m_PlayerState;

    private PlayerImpactController m_ImpactController;

    private IDashProcessor m_IDash;
    private IWallSlideProcessor m_IWallSlide;

    private Vector2 m_LastPosition;
    private float m_TravelledDistance;
    
    private bool m_WasWalking;

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();

        m_PlayerState = GetComponent<PlayerStateProvider>();

        m_ImpactController = GetComponent<PlayerImpactController>();

        m_IDash = GetComponent<IDashProcessor>();
        m_IWallSlide = GetComponent<IWallSlideProcessor>();
    }

    private void OnEnable()
    {
        ResetFootstepTracking();
    }

    private void OnDisable()
    {
        ResetFootstepTracking();
    }

    private void ResetFootstepTracking()
    {
        if (m_Body != null)
            m_LastPosition = m_Body.position;

        m_TravelledDistance = 0f;
        m_WasWalking = false;
    }

    private void Update()
    {
        Vector2 currentPosition = m_Body.position;

        if (!CanPlayFootsteps())
        {
            m_TravelledDistance = 0f;
            m_WasWalking = false;

            m_LastPosition = currentPosition;
            return;
        }

        // Detecta o início da caminhada.
        if (!m_WasWalking)
        {
            m_WasWalking = true;
            m_TravelledDistance = 0f;

            m_LastPosition = currentPosition;

            // Primeiro passo imediato.
            PlayFootstep();

            return;
        }

        // Considera apenas o deslocamento horizontal.
        float horizontalDistance = Mathf.Abs(
            currentPosition.x - m_LastPosition.x
        );

        m_LastPosition = currentPosition;

        m_TravelledDistance += horizontalDistance;

        if (m_TravelledDistance < m_StepDistance)
            return;

        // Preserva o excedente para manter a cadência.
        m_TravelledDistance %= m_StepDistance;

        PlayFootstep();
    }

    private bool CanPlayFootsteps()
    {
        // Só reproduz passos durante o gameplay.
        if (GameManager.Singleton != null &&
            !GameManager.Singleton.IsInGameplay)
        {
            return false;
        }

        // O PlayerStateProvider já verifica se o jogador
        // está no chão, possui input de movimento e velocidade.
        if (m_PlayerState is not { IsWalking: true })
            return false;

        // Não reproduz durante diálogos ou bloqueios de input.
        if (m_ImpactController is { AreInputsLocked: true })
            return false;

        // Impede passos durante dash.
        if (m_IDash is { IsDashing: true })
            return false;

        // Impede passos durante wall slide.
        if (m_IWallSlide is { IsWallSliding: true })
            return false;

        // Proteção adicional contra deslocamentos mínimos.
        if (Mathf.Abs(m_Body.linearVelocity.x) < m_MinMovementSpeed)
            return false;

        return true;
    }

    private void PlayFootstep()
    {
        AudioManager.Singleton?.Play(
            AudioCue.PlayerWalk,
            m_Body.position
        );
    }

    private void OnValidate()
    {
        m_StepDistance = Mathf.Max(0.1f, m_StepDistance);
        m_MinMovementSpeed = Mathf.Max(0f, m_MinMovementSpeed);
    }
}
