using UnityEngine;

[RequireComponent(typeof(IGroundChecker))]
public class PlayerSafePlaceTracker : MonoBehaviour
{
    [Header("Safety Validation")]
    [SerializeField] private Collider2D m_Collider;
    [SerializeField] private LayerMask m_GroundLayer;
    [SerializeField] private float m_RequiredStabilityTime = 0.2f;

    public Vector2 InitialSafePosition { get; private set; }
    public Vector2 LastSafePosition { get; private set; }

    private IGroundChecker m_GroundChecker;
    private IHealable<PlayerHealthController> m_IHealable;
    private PlayerImpactController m_ImpactController;
    private Rigidbody2D m_Body;

    private float m_GroundStabilityTimer;

    private void Awake()
    {
        m_GroundChecker = GetComponent<IGroundChecker>();
        m_IHealable = GetComponent<IHealable<PlayerHealthController>>();
        m_ImpactController = GetComponent<PlayerImpactController>();
        m_Body = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        LastSafePosition = transform.position;
        InitialSafePosition = transform.position;
    }

    private void Update()
    {
        if (m_IHealable.IsPlayerDead)
        {
            m_GroundStabilityTimer = 0f;
            return;
        }

        // Só considera seguro se estiver no chão, com inputs liberados, e as bordas estiverem apoiadas
        if (IsPositionFullySafe())
        {
            m_GroundStabilityTimer += Time.deltaTime;

            if (m_GroundStabilityTimer >= m_RequiredStabilityTime)
            {
                LastSafePosition = transform.position;
            }
        }
        else
        {
            m_GroundStabilityTimer = 0f;
        }
    }

    private bool IsPositionFullySafe()
    {
        if (!m_GroundChecker.IsOnGround || m_ImpactController.AreInputsLocked) return false;

        if (Mathf.Abs(m_Body.linearVelocity.y) > 0.1f) return false;

        Bounds bounds = m_Collider.bounds;
        float edgeOffset = 0.05f;
        float castDistance = bounds.extents.y + 0.15f;

        Vector2 leftOrigin = new Vector2(bounds.min.x + edgeOffset, bounds.center.y);
        Vector2 rightOrigin = new Vector2(bounds.max.x - edgeOffset, bounds.center.y);

        bool isLeftSupported = Physics2D.Raycast(leftOrigin, Vector2.down, castDistance, m_GroundLayer);
        bool isRightSupported = Physics2D.Raycast(rightOrigin, Vector2.down, castDistance, m_GroundLayer);

        return isLeftSupported && isRightSupported;
    }

    public void ResetSafePositionToInitial()
    {
        LastSafePosition = InitialSafePosition;
    }
}
