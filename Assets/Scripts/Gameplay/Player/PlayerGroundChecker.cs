
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CapsuleCollider2D))]
public class PlayerGroundChecker : MonoBehaviour,
    IGroundCheckerCollidable<CapsuleCollider2D>
{
    [Header("Ground Detection")]
    [SerializeField, Min(0.01f)]
    private float m_GroundProbeDistance = 0.10f;

    [SerializeField, Range(0f, 1f)]
    private float m_MinGroundNormalY = 0.65f;

    [Tooltip("Layers que contêm pisos e plataformas.")]
    [SerializeField]
    private LayerMask m_GroundLayer;

    private Rigidbody2D m_PlayerBody;
    private CapsuleCollider2D m_PlayerCollider;

    private ContactFilter2D m_GroundFilter;
    private readonly RaycastHit2D[] m_GroundHits =
        new RaycastHit2D[16];

    private Collider2D m_ActiveGroundCollider;
    private PlatformBehaviour m_CurrentPlatformBehaviour;

    public Collider2D GroundCollider => m_ActiveGroundCollider;

    public CapsuleCollider2D Collider => m_PlayerCollider;

    public bool IsOnGround { get; private set; }

    public PlatformBehaviour CurrentPlatformBehaviour =>
        m_CurrentPlatformBehaviour;

    public bool IsOnMovingPlatform =>
        IsOnGround
        && m_CurrentPlatformBehaviour is IPlatformVelocityProvider;

    public Vector2 CurrentPlatformVelocity =>
        IsOnMovingPlatform
            && m_CurrentPlatformBehaviour
                is IPlatformVelocityProvider provider
                    ? provider.CurrentVelocity
                    : Vector2.zero;

    private void Awake()
    {
        m_PlayerBody = GetComponent<Rigidbody2D>();
        m_PlayerCollider = GetComponent<CapsuleCollider2D>();

        m_GroundFilter = new ContactFilter2D();
        m_GroundFilter.SetLayerMask(m_GroundLayer);
        m_GroundFilter.useTriggers = false;
    }

    private void FixedUpdate()
    {
        m_ActiveGroundCollider = FindGroundCollider();
        IsOnGround = m_ActiveGroundCollider != null;

        HandlePlatformDetection();
    }

    private Collider2D FindGroundCollider()
    {
        int hitCount = m_PlayerCollider.Cast(
            Vector2.down,
            m_GroundFilter,
            m_GroundHits,
            m_GroundProbeDistance,
            true
        );

        Collider2D bestCollider = null;
        float nearestDistance = float.PositiveInfinity;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = m_GroundHits[i];
            Collider2D candidate = hit.collider;

            if (!IsValidGround(candidate))
                continue;

            // Ignora paredes e superfícies quase verticais.
            if (hit.normal.y < m_MinGroundNormalY)
                continue;

            float platformVelocityY = 0f;

            PlatformBehaviour platform =
                candidate.GetComponentInParent<PlatformBehaviour>();

            if (platform is IPlatformVelocityProvider provider)
                platformVelocityY = provider.CurrentVelocity.y;

            // Compara o movimento do jogador com o da plataforma.
            // Isso permite acompanhar uma plataforma que sobe,
            // sem considerar o chão como válido durante um salto.
            float relativeVerticalVelocity =
                m_PlayerBody.linearVelocity.y - platformVelocityY;

            if (relativeVerticalVelocity > 0.05f)
                continue;

            if (hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                bestCollider = candidate;
            }
        }

        return bestCollider;
    }

    private bool IsValidGround(Collider2D candidate)
    {
        if (candidate == null || candidate == m_PlayerCollider)
            return false;

        if (candidate.attachedRigidbody == m_PlayerBody)
            return false;

        return true;
    }

    private void HandlePlatformDetection()
    {
        PlatformBehaviour detectedPlatform = null;

        if (IsOnGround && m_ActiveGroundCollider != null)
        {
            detectedPlatform =
                m_ActiveGroundCollider
                    .GetComponentInParent<PlatformBehaviour>();
        }

        if (detectedPlatform == m_CurrentPlatformBehaviour)
            return;

        if (m_CurrentPlatformBehaviour != null)
            m_CurrentPlatformBehaviour.OnPlayerLeft(gameObject);

        m_CurrentPlatformBehaviour = detectedPlatform;

        if (m_CurrentPlatformBehaviour != null)
            m_CurrentPlatformBehaviour.OnPlayerLanded(gameObject);
    }

    private void OnDisable()
    {
        if (m_CurrentPlatformBehaviour != null)
        {
            m_CurrentPlatformBehaviour.OnPlayerLeft(gameObject);
            m_CurrentPlatformBehaviour = null;
        }

        m_ActiveGroundCollider = null;
        IsOnGround = false;
    }

    public Vector2 GetPlatformMomentum()
    {
        return m_CurrentPlatformBehaviour != null
            ? m_CurrentPlatformBehaviour.ExtractJumpMomentum()
            : Vector2.zero;
    }
}
