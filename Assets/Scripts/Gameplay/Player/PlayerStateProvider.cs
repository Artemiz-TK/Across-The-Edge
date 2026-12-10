using UnityEngine;

public enum PlayerState
{
    OnGround,
    Jumping,
    WallSliding,
    WallJumping,
    Dashing
}

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerStateProvider : MonoBehaviour, IPlayerState
{
    [Header("Movement State Thresholds")]
    [SerializeField, Range(0f, 1f)]
    private float m_WalkInputMagnitudeThreshold = 0.25f;

    [SerializeField, Min(0f)]
    private float m_MinimumWalkingVelocity = 0.15f;

    [SerializeField, Range(0f, 1f)]
    private float m_WalkHorizontalThreshold = 0.25f;
    
    private IGroundChecker m_IGround;
    private IWallSlideProcessor m_IWallSlide;
    private IWallJumpProcessor m_IWallJump;
    private IMovementInputProvider m_IMoveInput;
    private IDashProcessor m_IDash;
    private Rigidbody2D m_Body;

    public PlayerState CurrentState { get; private set; }
        = PlayerState.OnGround;

    private bool HasWalkingInput =>
        m_IMoveInput != null &&
        m_IMoveInput.MoveInputMagnitude >= m_WalkInputMagnitudeThreshold &&
        Mathf.Abs(m_IMoveInput.MoveInputX) >= m_WalkHorizontalThreshold;

    public bool IsIdle =>
        CurrentState == PlayerState.OnGround &&
        !HasWalkingInput;

    public bool IsWalking =>
        CurrentState == PlayerState.OnGround &&
        HasWalkingInput &&
        m_Body != null &&
        Mathf.Abs(m_Body.linearVelocity.x) >= m_MinimumWalkingVelocity;

    public bool IsJumping =>
        CurrentState == PlayerState.Jumping;

    public bool IsWallSliding =>
        CurrentState == PlayerState.WallSliding;

    public bool IsWallJumping =>
        CurrentState == PlayerState.WallJumping;

    public bool IsOnGround =>
        m_IGround is { IsOnGround: true };

    public bool IsDashing =>
        m_IDash is { IsDashing: true };

    private void Awake()
    {
        m_IGround = GetComponent<IGroundChecker>();
        m_IWallSlide = GetComponent<IWallSlideProcessor>();
        m_IWallJump = GetComponent<IWallJumpProcessor>();
        m_IMoveInput = GetComponent<IMovementInputProvider>();
        m_IDash = GetComponent<IDashProcessor>();

        m_Body = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        // O dash tem prioridade sobre os demais estados.
        if (m_IDash is { IsDashing: true })
        {
            CurrentState = PlayerState.Dashing;
        }
        else if (m_IWallJump is { IsWallJumping: true })
        {
            CurrentState = PlayerState.WallJumping;
        }
        else if (m_IWallSlide is { IsWallSliding: true })
        {
            CurrentState = PlayerState.WallSliding;
        }
        else if (m_IGround is { IsOnGround: true })
        {
            CurrentState = PlayerState.OnGround;
        }
        else
        {
            CurrentState = PlayerState.Jumping;
        }
    }
}
