using UnityEngine;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(IWallChecker))]
[RequireComponent(typeof(IGroundChecker))]
[RequireComponent(typeof(IMovementInputProvider))]
public class PlayerWallJumpController : SmokeBehaviour,
    IWallJumpProcessor
{
    [Header("Wall Jump Settings")]
    [SerializeField]
    private Vector2 m_WallJumpOff = new(9.5f, 9.5f);

    [SerializeField]
    private Vector2 m_WallJumpPush = new(12f, 10.5f);

    [Header("Control Locks")]
    [SerializeField, Min(0f)]
    private float m_PushLockTime = 0.14f;

    [SerializeField, Min(0f)]
    private float m_OffLockTime = 0.05f;

    [SerializeField, Min(0f)]
    private float m_AirControlDuringLock = 22f;

    [SerializeField, Min(0f)]
    private float m_WallJumpFlipLockBonus = 0.08f;

    [SerializeField, Min(0f)]
    private float m_WallJumpBufferTime = 0.12f;
    
    [Header("Wall Jump Arc")]

    [Tooltip("Multiplicador da gravidade durante a subida do wall jump.")]
    [SerializeField, Range(1f, 2f)]
    private float m_WallJumpRiseGravityMultiplier = 1.3f;

    private bool m_IsWallJumpArcActive;

    public bool IsWallJumpArcActive => m_IsWallJumpArcActive;

    private Rigidbody2D m_Body;

    private IWallChecker m_IWall;
    private IGroundChecker m_IGround;
    private IJumpInputProvider m_IJumpInput;
    private IMovementInputProvider m_IMoveInput;
    private IWallSlideProcessor m_IWallSlide;

    private PlayerImpactController m_ImpactController;

    private float m_WallJumpHorizontalSpeed;

    public float ControlLockTimer { get; private set; }
    public float FlipLockTimer { get; private set; }

    public bool IsWallJumping { get; private set; }

    public int LastWallJumpedFromDirection { get; private set; }

    public bool DidHitOppositeWallThisStep { get; private set; }

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();

        m_IWall = GetComponent<IWallChecker>();
        m_IGround = GetComponent<IGroundChecker>();
        m_IJumpInput = GetComponent<IJumpInputProvider>();
        m_IMoveInput = GetComponent<IMovementInputProvider>();
        m_IWallSlide = GetComponent<IWallSlideProcessor>();

        m_ImpactController = GetComponent<PlayerImpactController>();
    }

    public void ProcessWallJump()
    {
        DidHitOppositeWallThisStep = false;

        float deltaTime = Time.fixedDeltaTime;

        ApplyWallJumpRiseGravity(deltaTime);

        ControlLockTimer = Mathf.Max(
            0f,
            ControlLockTimer - deltaTime
        );

        FlipLockTimer = Mathf.Max(
            0f,
            FlipLockTimer - deltaTime
        );

        if (IsWallJumping &&
            LastWallJumpedFromDirection != 0 &&
            m_IWall is { IsTouchingWall: true } &&
            m_IWall.WallDirection == -LastWallJumpedFromDirection)
        {
            IsWallJumping = false;

            ControlLockTimer = 0f;
            FlipLockTimer = 0f;

            // m_WallJumpDurationTimerActive = false;

            DidHitOppositeWallThisStep = true;

            return;
        }

        if (IsWallJumping)
        {
            if (ControlLockTimer > 0f)
            {
                ApplyAirControlDuringLock(deltaTime);
                return;
            }

            IsWallJumping = false;
        }

        if (m_ImpactController is { AreInputsLocked: true })
            return;

        if (m_IWall == null
            || m_IGround == null
            || m_IJumpInput == null
            || m_IMoveInput == null)
        {
            return;
        }

        bool canJumpFromWall =
            m_IWallSlide is { CanPerformWallJump: true };

        if (!m_IWall.IsTouchingWall
            || m_IGround.IsOnGround
            || !canJumpFromWall)
        {
            return;
        }

        float lastJumpPressed = m_IJumpInput.LastJumpPressedTime();

        bool jumpBuffered =
            lastJumpPressed > -50f
            && Time.time - lastJumpPressed <= m_WallJumpBufferTime;

        if (!jumpBuffered)
            return;

        StartWallJump();
    }

    private void StartWallJump()
    {
        int wallDirection = m_IWall.WallDirection;
        LastWallJumpedFromDirection = wallDirection;

        if (wallDirection == 0)
            return;

        float moveX = m_IMoveInput.MoveInputX;

        bool pushingAway =
            (wallDirection == -1 && moveX > 0.1f)
            || (wallDirection == 1 && moveX < -0.1f);

        Vector2 force;
        float lockTime;

        if (pushingAway)
        {
            force = new Vector2(
                -wallDirection * m_WallJumpPush.x,
                m_WallJumpPush.y
            );

            lockTime = m_PushLockTime;
        }
        else
        {
            force = new Vector2(
                -wallDirection * m_WallJumpOff.x,
                m_WallJumpOff.y
            );

            lockTime = m_OffLockTime;
        }

        m_Body.linearVelocity = force;
        m_IsWallJumpArcActive = true;

        m_WallJumpHorizontalSpeed = Mathf.Abs(force.x);

        ControlLockTimer = lockTime;
        FlipLockTimer = lockTime + m_WallJumpFlipLockBonus;

        IsWallJumping = lockTime > 0f;

        m_IJumpInput.ConsumeJumpBuffer();

        AudioManager.Singleton?.Play(AudioCue.PlayerWallJump, m_Body.position);

        Play();
    }

    private void ApplyAirControlDuringLock(float deltaTime)
    {
        if (m_AirControlDuringLock <= 0f ||
            m_IMoveInput == null)
        {
            return;
        }

        float inputX = m_IMoveInput.MoveInputX;

        if (Mathf.Abs(inputX) <= 0.1f)
            return;

        float jumpDirection = -LastWallJumpedFromDirection;

        if (inputX * jumpDirection <= 0f)
            return;

        float targetX = inputX * m_WallJumpHorizontalSpeed;

        float newX = Mathf.MoveTowards(
            m_Body.linearVelocity.x,
            targetX,
            m_AirControlDuringLock * deltaTime
        );

        m_Body.linearVelocity = new Vector2(
            newX,
            m_Body.linearVelocity.y
        );
    }

    private void ApplyWallJumpRiseGravity(float deltaTime)
    {
        if (!m_IsWallJumpArcActive)
            return;

        Vector2 velocity = m_Body.linearVelocity;

        if (velocity.y <= 0f)
        {
            m_IsWallJumpArcActive = false;
            return;
        }

        float baseGravity = Mathf.Abs(
            Physics2D.gravity.y * m_Body.gravityScale
        );

        if (baseGravity <= 0f)
            return;

        float extraGravity =
            baseGravity * (m_WallJumpRiseGravityMultiplier - 1f);

        velocity.y = Mathf.MoveTowards(
            velocity.y,
            0f,
            extraGravity * deltaTime
        );

        m_Body.linearVelocity = velocity;
    }
}
