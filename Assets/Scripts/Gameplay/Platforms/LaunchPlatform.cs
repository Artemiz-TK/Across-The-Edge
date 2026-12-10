using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class LaunchPlatform : PlatformBehaviour
{
    [Header("Movement Points")]
    [SerializeField] private Transform m_StartPoint;
    [SerializeField] private Transform m_EndPoint;

    [Header("Launch Settings")]
    [SerializeField] private float m_LaunchSpeed = 16f;
    [SerializeField] private float m_ReturnSpeed = 3f;
    [SerializeField] private float m_WaitAtEndDuration = 0.5f;

    [Header("Momentum Transfer")]
    [SerializeField] private float m_MomentumMultiplier = 1.3f;
    [SerializeField] private float m_GraceMomentumWindow = 0.25f;

    [Header("Effects")]
    [SerializeField] private CinemachineImpulseSource m_ImpulseSource;

    private Vector2 m_CurrentVelocity;
    private Vector2 m_LastLaunchVelocity;
    private float m_GraceTimer;
    private bool m_IsLaunching;

    private GameObject m_Passenger;
    private Rigidbody2D m_PassengerBody; 
    private CinemachineImpulseSource m_InternalImpulseSource;

    protected override void Awake()
    {
        base.Awake();
        if (m_Body != null)
        {
            m_Body.bodyType = RigidbodyType2D.Kinematic;
        }
    }

    private void FixedUpdate()
    {
        if (m_GraceTimer > 0f) m_GraceTimer -= Time.fixedDeltaTime;
    }

    public override void OnPlayerLanded(GameObject player)
    {
        m_Passenger = player;
        _ = player.TryGetComponent<Rigidbody2D>(out m_PassengerBody);
        m_InternalImpulseSource = m_ImpulseSource;

        if (m_StartPoint == null || m_EndPoint == null) return;

        // Se a plataforma já iniciou a rotina, ela não dispara uma nova, 
        // mas o player agora será arrastado normalmente por ter atualizado o m_PassengerBody.
        if (!m_IsLaunching)
        {
            _ = LaunchSequenceAsync();
        }
    }

    public override void OnPlayerLeft(GameObject player)
    {
        // Agora permitimos que o player saia e entre livremente da referência a qualquer momento.
        // O loop assíncrono apenas checa se a referência é nula antes de arrastar.
        if (m_Passenger == player)
        {
            m_Passenger = null;
            m_PassengerBody = null;
            m_InternalImpulseSource = null;
        }
    }

    public override Vector2 ExtractJumpMomentum()
    {
        // Se o player pular voluntariamente da plataforma (mesmo na volta),
        // limpamos as referências e entregamos a velocidade atual.
        m_Passenger = null;
        m_PassengerBody = null;
        m_InternalImpulseSource = null;

        if (m_CurrentVelocity.sqrMagnitude > 0.1f) return m_CurrentVelocity * m_MomentumMultiplier;
        if (m_GraceTimer > 0f) return m_LastLaunchVelocity * m_MomentumMultiplier;

        return Vector2.zero;
    }

    private async Awaitable LaunchSequenceAsync()
    {
        m_IsLaunching = true;
        Vector2 targetPos = m_EndPoint.position;

        // 1. DISPARO EM ALTA VELOCIDADE ATÉ O PONTO FINAL
        while (Vector2.Distance(m_Body.position, targetPos) > 0.05f)
        {
            Vector2 prevPos = m_Body.position;
            Vector2 newPos = Vector2.MoveTowards(prevPos, targetPos, m_LaunchSpeed * Time.fixedDeltaTime);

            Vector2 platformDelta = newPos - prevPos;
            m_Body.MovePosition(newPos);

            // Se o player estiver em cima, move ele junto
            if (m_PassengerBody != null && m_Passenger != null)
            {
                m_PassengerBody.MovePosition(m_PassengerBody.position + platformDelta);
            }

            m_CurrentVelocity = platformDelta / Time.fixedDeltaTime;
            m_LastLaunchVelocity = m_CurrentVelocity;

            await Awaitable.FixedUpdateAsync();
        }

        // 2. PARADA ABRUPTA
        m_Body.MovePosition(targetPos);

        // Verificação exata do momento do impacto
        bool isPlayerStillOnBoard = m_Passenger != null && m_PassengerBody != null;

        if (isPlayerStillOnBoard)
        {
            m_PassengerBody.position += m_LastLaunchVelocity.normalized * 0.1f;

            Vector2 launchVelocity = m_LastLaunchVelocity * m_MomentumMultiplier;
            m_PassengerBody.linearVelocity = launchVelocity;

            if (m_Passenger.TryGetComponent<PlayerMovementController>(out var movement))
            {
                movement.LockMovementForLaunch(0.3f);
            }

            if (m_InternalImpulseSource != null)
            {
                m_InternalImpulseSource.GenerateImpulse();
            }

            // REMOVIDO: Não limpamos m_Passenger aqui! 
            // Se ele for arremessado, o PlayerGroundChecker vai disparar OnPlayerLeft naturalmente.
            // Se ele não desgrudar (ou voltar rápido), a referência continua viva ou se refaz.
        }

        m_CurrentVelocity = Vector2.zero;
        m_GraceTimer = m_GraceMomentumWindow;

        // 3. ESPERA NO PONTO FINAL (Se ele cair aqui durante a espera, já fica registrado)
        await Awaitable.WaitForSecondsAsync(m_WaitAtEndDuration);

        Vector2 startPos = m_StartPoint.position;

        // 4. RETORNO LENTO À POSIÇÃO INICIAL
        while (Vector2.Distance(m_Body.position, startPos) > 0.05f)
        {
            Vector2 prevPos = m_Body.position;
            Vector2 newPos = Vector2.MoveTowards(prevPos, startPos, m_ReturnSpeed * Time.fixedDeltaTime);

            Vector2 platformDelta = newPos - prevPos;
            m_Body.MovePosition(newPos);

            // SE O PLAYER VOLTAR: Como tiramos as travas, se ele pousar na volta, 
            // m_PassengerBody estará preenchido e ele seguirá o movimento de retorno com segurança!
            if (m_PassengerBody != null && m_Passenger != null)
            {
                m_PassengerBody.MovePosition(m_PassengerBody.position + platformDelta);
            }

            m_CurrentVelocity = platformDelta / Time.fixedDeltaTime;

            await Awaitable.FixedUpdateAsync();
        }

        m_Body.MovePosition(startPos);
        m_CurrentVelocity = Vector2.zero;
        m_IsLaunching = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (m_StartPoint == null || m_EndPoint == null) return;

        // Desenha a linha de trajetória
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(m_StartPoint.position, m_EndPoint.position);

        // Desenha esferas nos gatilhos de ponta
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(m_StartPoint.position, 0.2f);
    
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(m_EndPoint.position, 0.2f);

        // Bônus: Desenha a silhueta da plataforma no ponto de destino final
        if (TryGetComponent<BoxCollider2D>(out var boxCollider))
        {
            Gizmos.color = new Color(1f, 0.92f, 0.016f, 0.3f); // Amarelo semi-transparente
            Vector3 size = new Vector3(boxCollider.size.x, boxCollider.size.y, 1f);
            Gizmos.DrawCube(m_EndPoint.position + (Vector3)boxCollider.offset, size);
        }
    }
}
