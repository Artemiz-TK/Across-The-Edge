
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(IWallSlideProcessor))]
[RequireComponent(typeof(IWallJumpProcessor))]
public class PlayerGravityController : MonoBehaviour, IGravityModifier
{
    [Header("Gravity Settings")]
    [Tooltip("Multiplicador de gravidade durante a queda.")]
    [SerializeField, Min(1f)]
    private float m_FallMultiplier = 2.6f;

    [Tooltip("Velocidade máxima de queda.")]
    [SerializeField, Min(1f)]
    private float m_MaxFallSpeed = 22f;

    [Header("Wall Jump")]
    [Tooltip("Gravidade relativa durante a subida do wall jump.")]
    [SerializeField, Range(0.1f, 1f)]
    private float m_WallJumpRiseGravityMultiplier = 0.85f;

    private Rigidbody2D m_Body;
    private float m_DefaultGravity;

    private IWallSlideProcessor m_IWallSlide;
    private IWallJumpProcessor m_IWallJump;
    private IDashProcessor m_IDash;
    private IGroundChecker m_IGround;

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();
        m_DefaultGravity = m_Body.gravityScale;

        m_IWallSlide = GetComponent<IWallSlideProcessor>();
        m_IWallJump = GetComponent<IWallJumpProcessor>();
        m_IDash = GetComponent<IDashProcessor>();
        m_IGround = GetComponent<IGroundChecker>();
    }

    public void UpdateGravity()
    {
        if (m_Body == null)
            return;

        float verticalSpeed = m_Body.linearVelocity.y;

        if (m_IDash is { IsDashing: true })
        {
            m_Body.gravityScale = 0f;
            return;
        }

        if (m_IGround is { IsOnGround: true }
            && verticalSpeed <= 0.05f)
        {
            m_Body.gravityScale = m_DefaultGravity;
            return;
        }

        if (m_IWallSlide is { IsWallSliding: true }
            && verticalSpeed <= 0.05f)
        {
            m_Body.gravityScale = 0f;
            LimitFallSpeed(m_MaxFallSpeed);
            return;
        }

        if (verticalSpeed < -0.01f)
        {
            m_Body.gravityScale =
                m_DefaultGravity * m_FallMultiplier;
        }
        else if (m_IWallJump is { IsWallJumping: true }
                 && verticalSpeed > 0f)
        {
            m_Body.gravityScale =
                m_DefaultGravity * m_WallJumpRiseGravityMultiplier;
        }
        else
        {
            m_Body.gravityScale = m_DefaultGravity;
        }

        LimitFallSpeed(m_MaxFallSpeed);
    }

    private void LimitFallSpeed(float maxSpeed)
    {
        if (m_Body.linearVelocity.y < -maxSpeed)
        {
            m_Body.linearVelocity = new Vector2(
                m_Body.linearVelocity.x,
                -maxSpeed
            );
        }
    }
}
