using UnityEngine;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(IGroundChecker))]
[RequireComponent(typeof(IWallChecker))]
public class PlayerJumpController : SmokeBehaviour, IJumpProcessor, IDoubleJumpProcessor
{
    [Header("Jump Settings")]
    [SerializeField, Min(0f)]
    private float m_JumpForce = 11f;

    [SerializeField, Min(0f)]
    private float m_JumpBufferTime = 0.10f;

    [SerializeField, Min(0f)]
    private float m_CoyoteTime = 0.12f;

    [Header("Jump Arc")]

    [Tooltip("Multiplicador da gravidade durante a subida.")]
    [SerializeField, Range(1f, 2f)]
    private float m_RiseGravityMultiplier = 1.3f;

    [Header("Double Jump")]
    [SerializeField, Min(0f)]
    private float m_DoubleJumpForce = 10f;

    [Header("Ground Detection")]
    [SerializeField, Min(0f)]
    private float m_GroundIgnoreAfterJump = 0.10f;
    
    [Header("Moving Platform Jump Boost")]
    [SerializeField, Min(0f)]
    private float m_MaxMovingPlatformVerticalBoost = 0.5f;

    private Rigidbody2D m_Body;

    private IJumpInputProvider m_IInput;
    private IGroundCheckerCollidable<CapsuleCollider2D> m_IGround;
    private IWallChecker m_IWall;
    private IMovementInputProvider m_IMoveInput;
    private IWallSlideProcessor m_IWallSlide;
    private IWallJumpProcessor m_IWallJump;

    private PlayerImpactController m_ImpactController;
    private PlayerGroundChecker m_GroundChecker;

    private PlatformBehaviour m_CurrentPlatformBehaviour;

    private float m_CoyoteTimer;
    private float m_GroundIgnoreTimer;

    private bool m_CanBaseJump;
    private bool m_WasGroundedLastFrame;
    
    public event System.Action OnDoubleJumpStarted;

    public bool IsJumping { get; private set; }
    public bool IsDoubleJumping { get; private set; }
    public bool CanDoubleJump { get; private set; }

    public bool IsIgnoringGround => m_GroundIgnoreTimer > 0f;

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();

        m_IInput = GetComponent<IJumpInputProvider>();
        m_IGround =
            GetComponent<IGroundCheckerCollidable<CapsuleCollider2D>>();

        m_IMoveInput = GetComponent<IMovementInputProvider>();
        m_IWall = GetComponent<IWallChecker>();
        m_IWallSlide = GetComponent<IWallSlideProcessor>();
        m_IWallJump = GetComponent<IWallJumpProcessor>();

        m_ImpactController = GetComponent<PlayerImpactController>();
        m_GroundChecker = GetComponent<PlayerGroundChecker>();
    }

    public void ProcessJump()
    {
        if (m_Body == null || m_IInput == null || m_IGround == null)
            return;

        if (m_ImpactController is { AreInputsLocked: true })
            return;
        
        ApplyJumpCutOnRelease();

        float deltaTime = Time.fixedDeltaTime;
        ApplyRiseGravity(deltaTime);

        m_GroundIgnoreTimer = Mathf.Max(
            0f,
            m_GroundIgnoreTimer - deltaTime
        );

        bool wallJumping = m_IWallJump is { IsWallJumping: true };

        bool isGrounded =
            m_IGround.IsOnGround
            && m_GroundIgnoreTimer <= 0f
            && !wallJumping;

        bool isSliding =
            m_IWallSlide is { IsWallSliding: true };

        if (isGrounded)
        {
            if (!m_WasGroundedLastFrame
                && m_Body.linearVelocity.y <= 0.05f)
            {
                Play();
            }

            m_CoyoteTimer = m_CoyoteTime;
            m_CanBaseJump = true;
            CanDoubleJump = true;

            IsJumping = false;
            IsDoubleJumping = false;

            m_CurrentPlatformBehaviour =
                m_GroundChecker != null
                    ? m_GroundChecker.CurrentPlatformBehaviour
                    : null;
        }
        else if (isSliding)
        {
            IsJumping = false;
            IsDoubleJumping = false;

            m_CanBaseJump = false;
            CanDoubleJump = true;
            m_CoyoteTimer = 0f;

            m_CurrentPlatformBehaviour = null;
        }
        else
        {
            m_CoyoteTimer = Mathf.Max(
                0f,
                m_CoyoteTimer - deltaTime
            );

            if (m_CoyoteTimer <= 0f)
            {
                m_CanBaseJump = false;
                m_CurrentPlatformBehaviour = null;
            }
        }

        m_WasGroundedLastFrame = isGrounded;
        bool touchingWall = m_IWall is { IsTouchingWall: true };

        bool wallJumpArmed =
            m_IWallSlide is { CanPerformWallJump: true };

        float lastJumpPressed = m_IInput.LastJumpPressedTime();

        bool jumpBuffered =
            lastJumpPressed > -50f
            && Time.time - lastJumpPressed <= m_JumpBufferTime;

        if (!isGrounded
            && touchingWall
            && !isSliding
            && !wallJumping
            && wallJumpArmed
            && jumpBuffered)
        {
            IsJumping = false;
            IsDoubleJumping = false;

            m_CanBaseJump = false;
            m_CoyoteTimer = 0f;
            m_CurrentPlatformBehaviour = null;

            return;
        }

        if (wallJumping)
            return;

        bool wantsToJump =
            Time.time - m_IInput.LastJumpPressedTime()
            <= m_JumpBufferTime;

        if (wantsToJump)
        {
            if (m_CanBaseJump
                && (isGrounded || m_CoyoteTimer > 0f)
                && !isSliding)
            {
                StartJump();
                return;
            }

            if (CanDoubleJump && !isGrounded && !isSliding)
            {
                StartDoubleJump();
                return;
            }
        }

        if (!isGrounded && m_Body.linearVelocity.y <= 0f)
        {
            IsJumping = false;
            IsDoubleJumping = false;
        }
    }

    private void StartJump()
    {
        Vector2 platformMomentum = Vector2.zero;
        Vector2 platformVelocity = Vector2.zero;

        if (m_CurrentPlatformBehaviour != null)
        {
            platformMomentum =
                m_CurrentPlatformBehaviour.ExtractJumpMomentum();

            if (m_GroundChecker != null)
                platformVelocity = m_GroundChecker.CurrentPlatformVelocity;
        }
        
        float verticalMomentum = Mathf.Max(
            0f,
            platformMomentum.y
        );

        if (m_CurrentPlatformBehaviour is IPlatformVelocityProvider)
        {
            verticalMomentum = Mathf.Min(
                verticalMomentum,
                m_MaxMovingPlatformVerticalBoost
            );
        }

        float finalXVelocity =
            m_Body.linearVelocity.x
            + platformMomentum.x
            - platformVelocity.x;

        float finalYVelocity = m_JumpForce + verticalMomentum;

        m_Body.linearVelocity = new Vector2(
            finalXVelocity,
            finalYVelocity
        );

        IsJumping = true;
        IsDoubleJumping = false;

        AudioManager.Singleton?.Play(AudioCue.PlayerJump, m_Body.position);

        m_CanBaseJump = false;
        m_CoyoteTimer = 0f;
        m_GroundIgnoreTimer = m_GroundIgnoreAfterJump;

        m_WasGroundedLastFrame = false;
        m_CurrentPlatformBehaviour = null;

        Play();
        m_IInput.ConsumeJumpBuffer();
    }

    private void StartDoubleJump()
    {
        m_Body.linearVelocity = new Vector2(
            m_Body.linearVelocity.x,
            m_DoubleJumpForce
        );

        IsDoubleJumping = true;
        IsJumping = false;

        AudioManager.Singleton?.Play(
            AudioCue.PlayerDoubleJump,
            m_Body.position
        );

        OnDoubleJumpStarted?.Invoke();

        CanDoubleJump = false;
        m_CanBaseJump = false;

        m_CoyoteTimer = 0f;
        m_GroundIgnoreTimer = m_GroundIgnoreAfterJump;

        m_WasGroundedLastFrame = false;
        m_CurrentPlatformBehaviour = null;

        m_IInput.ConsumeJumpBuffer();
    }
    
    private void ApplyRiseGravity(float deltaTime)
    {
        if (!IsJumping && !IsDoubleJumping)
            return;

        Vector2 velocity = m_Body.linearVelocity;

        if (velocity.y <= 0f)
            return;

        float baseGravity = Mathf.Abs(
            Physics2D.gravity.y * m_Body.gravityScale
        );

        if (baseGravity <= 0f)
            return;

        float extraGravity =
            baseGravity * (m_RiseGravityMultiplier - 1f);

        velocity.y = Mathf.MoveTowards(
            velocity.y,
            0f,
            extraGravity * deltaTime
        );

        m_Body.linearVelocity = velocity;
    }
    
    private void ApplyJumpCutOnRelease()
    {
        if (m_IInput == null || m_Body == null)
            return;

        if (!m_IInput.JumpReleased)
            return;

        bool isPlayerJumping =
            IsJumping
            || IsDoubleJumping
            || m_IWallJump is { IsWallJumping: true };

        if (!isPlayerJumping || m_Body.linearVelocity.y <= 0f)
            return;

        Vector2 velocity = m_Body.linearVelocity;

        velocity.y = 0f;

        m_Body.linearVelocity = velocity;

        IsJumping = false;
        IsDoubleJumping = false;
    }
}
