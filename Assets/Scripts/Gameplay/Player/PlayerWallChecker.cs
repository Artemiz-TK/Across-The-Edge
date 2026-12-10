
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CapsuleCollider2D))]
public class PlayerWallChecker : MonoBehaviour, IWallChecker
{
    [Header("Wall Detection")]
    [SerializeField, Min(0.01f)]
    private float m_CheckDistance = 0.08f;

    [SerializeField, Range(0.1f, 1f)]
    private float m_MinWallNormalX = 0.65f;

    [SerializeField]
    private LayerMask m_WallLayer;

    private Rigidbody2D m_Body;
    private CapsuleCollider2D m_Collider;

    private ContactFilter2D m_WallFilter;

    private readonly RaycastHit2D[] m_WallHits =
        new RaycastHit2D[16];

    public bool IsTouchingWall { get; private set; }

    public int WallDirection { get; private set; }

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();
        m_Collider = GetComponent<CapsuleCollider2D>();

        m_WallFilter = new ContactFilter2D();
        m_WallFilter.SetLayerMask(m_WallLayer);
        m_WallFilter.useTriggers = false;
    }

    public void CheckWall()
    {
        float leftDistance = GetWallDistance(Vector2.left);
        float rightDistance = GetWallDistance(Vector2.right);

        bool hitLeft = !float.IsPositiveInfinity(leftDistance);
        bool hitRight = !float.IsPositiveInfinity(rightDistance);

        if (!hitLeft && !hitRight)
        {
            WallDirection = 0;
            IsTouchingWall = false;
            return;
        }

        IsTouchingWall = true;

        if (hitLeft && (!hitRight || leftDistance <= rightDistance))
            WallDirection = -1;
        else
            WallDirection = 1;
    }

    private float GetWallDistance(Vector2 direction)
    {
        return GetWallDistance(
            direction,
            m_CheckDistance,
            out _
        );
    }

    public void RegisterDashWallContact(int wallDirection)
    {
        if (wallDirection == 0)
            return;

        // -1 = parede à esquerda.
        //  1 = parede à direita.
        WallDirection = wallDirection < 0 ? -1 : 1;
        IsTouchingWall = true;
    }

    public bool IsTouchingWallInDirection(float directionX)
    {
        return TryGetWallHitInDirection(
            directionX,
            m_CheckDistance,
            out _
        );
    }

    public bool IsTouchingWallInDirection(
        float directionX,
        float castDistance)
    {
        return TryGetWallHitInDirection(
            directionX,
            castDistance,
            out _
        );
    }

    public bool TryGetWallHitInDirection(
        float directionX,
        float castDistance,
        out RaycastHit2D nearestHit)
    {
        nearestHit = default;

        if (Mathf.Abs(directionX) < 0.01f)
            return false;

        Vector2 direction = directionX < 0f
            ? Vector2.left
            : Vector2.right;

        float distance = Mathf.Max(
            m_CheckDistance,
            castDistance
        );

        float wallDistance = GetWallDistance(
            direction,
            distance,
            out nearestHit
        );

        return !float.IsPositiveInfinity(wallDistance);
    }

    private float GetWallDistance(
        Vector2 direction,
        float castDistance,
        out RaycastHit2D nearestHit)
    {
        int hitCount = m_Collider.Cast(
            direction,
            m_WallFilter,
            m_WallHits,
            castDistance,
            true
        );

        float nearestDistance = float.PositiveInfinity;
        nearestHit = default;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = m_WallHits[i];

            if (hit.collider == null
                || hit.collider == m_Collider
                || hit.collider.attachedRigidbody == m_Body)
            {
                continue;
            }

            // Parede à esquerda: normal X positiva.
            // Parede à direita: normal X negativa.
            bool validNormal = direction.x < 0f
                ? hit.normal.x >= m_MinWallNormalX
                : hit.normal.x <= -m_MinWallNormalX;

            if (!validNormal)
                continue;

            if (hit.distance >= nearestDistance)
                continue;

            nearestDistance = hit.distance;
            nearestHit = hit;
        }

        return nearestDistance;
    }

    private void FixedUpdate()
    {
        CheckWall();
    }
}
