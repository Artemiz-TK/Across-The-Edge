
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class MovingPlatform : PlatformBehaviour,
    IPlatformVelocityProvider
{
    [Header("Waypoints")]
    [SerializeField]
    private Transform[] m_Waypoints;

    [SerializeField, Min(0f)]
    private float m_Speed = 4f;

    [Header("Jump Momentum")]
    [Tooltip("Bônus adicional aplicado somente enquanto a plataforma se move.")]
    [SerializeField]
    private Vector2 m_ExtraMomentumBoost = Vector2.zero;

    private int m_CurrentWaypointIndex;

    public Vector2 CurrentVelocity { get; private set; }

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
        if (m_Body == null
            || m_Waypoints == null
            || m_Waypoints.Length == 0)
        {
            CurrentVelocity = Vector2.zero;
            return;
        }

        Transform target = m_Waypoints[m_CurrentWaypointIndex];

        if (target == null)
        {
            CurrentVelocity = Vector2.zero;
            AdvanceWaypoint();
            return;
        }

        Vector2 currentPosition = m_Body.position;
        Vector2 targetPosition = target.position;

        Vector2 nextPosition = Vector2.MoveTowards(
            currentPosition,
            targetPosition,
            m_Speed * Time.fixedDeltaTime
        );

        CurrentVelocity =
            (nextPosition - currentPosition) / Time.fixedDeltaTime;

        m_Body.MovePosition(nextPosition);

        if ((nextPosition - targetPosition).sqrMagnitude <= 0.0001f)
        {
            AdvanceWaypoint();
        }
    }

    private void AdvanceWaypoint()
    {
        if (m_Waypoints == null || m_Waypoints.Length == 0)
            return;

        m_CurrentWaypointIndex =
            (m_CurrentWaypointIndex + 1) % m_Waypoints.Length;
    }

    public override Vector2 ExtractJumpMomentum()
    {
        // Não reutiliza o vetor de velocidade de um movimento antigo.
        if (CurrentVelocity.sqrMagnitude <= 0.01f)
            return Vector2.zero;

        return CurrentVelocity + m_ExtraMomentumBoost;
    }

    private void OnDrawGizmosSelected()
    {
        if (m_Waypoints == null || m_Waypoints.Length == 0) return;

        Gizmos.color = Color.cyan;
        for (int i = 0; i < m_Waypoints.Length; i++)
        {
            if (m_Waypoints[i] == null) continue;

            // Desenha uma esfera em cada Waypoint
            Gizmos.DrawSphere(m_Waypoints[i].position, 0.2f);

            // Desenha a linha para o próximo Waypoint (fechando o loop)
            int nextIndex = (i + 1) % m_Waypoints.Length;
            if (m_Waypoints[nextIndex] != null)
            {
                Gizmos.DrawLine(m_Waypoints[i].position, m_Waypoints[nextIndex].position);
            }
        }
    }
}
