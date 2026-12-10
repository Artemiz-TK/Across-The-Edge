
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(IWallChecker))]
[RequireComponent(typeof(IMovementInputProvider))]
[RequireComponent(typeof(IGroundChecker))]
[RequireComponent(typeof(IWallJumpProcessor))]
public class PlayerWallSlideController : SmokeBehaviour,
    IWallSlideProcessor
{
    [Header("Wall Slide Settings")]
    [SerializeField]
    private float m_SlideSpeed = -4.2f;
    
    [SerializeField, Min(0.1f)]
    private float m_SlideAcceleration = 40f;
    
    [SerializeField, Range(0f, 1f)]
    private float m_WallPressThreshold = 0.15f;

    [Header("Wall Jump Prevention Delay")]
    [SerializeField, Min(0f)]
    private float m_MinTimeOnWallToJump = 0.06f;

    private bool m_ForceWallSlideAfterDash;
    private int m_ForcedWallDirection;
    private float m_ForcedWallSlideGraceTimer;

    [SerializeField, Min(0.01f)]
    private float m_WallSlideRequestGrace = 0.15f;

    private float m_WallContactTimer;
    private bool m_WallSlideSFXRquested;

    private Rigidbody2D m_Body;

    private IWallChecker m_IWall;
    private IMovementInputProvider m_IInput;
    private IGroundChecker m_IGround;
    private IWallJumpProcessor m_IWallJump;
    private IDashProcessor m_IDash;

    public int ActiveWallDirection { get; private set; }

    public bool IsWallSliding { get; private set; }

    public bool CanPerformWallJump { get; private set; }

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();

        m_IWall = GetComponent<IWallChecker>();
        m_IInput = GetComponent<IMovementInputProvider>();
        m_IGround = GetComponent<IGroundChecker>();
        m_IWallJump = GetComponent<IWallJumpProcessor>();
        m_IDash = GetComponent<IDashProcessor>();
    }

    public void CancelWallSlideForDash()
    {
        StopWallSlide();

        m_WallContactTimer = 0f;
        CanPerformWallJump = false;
    }
    
    private void ApplySlideVelocity(float deltaTime)
    {
        Vector2 velocity = m_Body.linearVelocity;

        float targetVelocity = m_SlideSpeed;

        velocity.y = Mathf.MoveTowards(
            velocity.y,
            targetVelocity,
            m_SlideAcceleration * deltaTime
        );

        m_Body.linearVelocity = velocity;
    }

    public void RequestWallSlideAfterDash()
    {
        m_ForceWallSlideAfterDash = true;
    }
    
    public void RequestWallSlideAfterDash(int wallDirection)
    {
        if (wallDirection == 0)
            return;

        m_ForceWallSlideAfterDash = true;
        m_ForcedWallDirection = wallDirection;
        m_ForcedWallSlideGraceTimer = m_WallSlideRequestGrace;
    }

    public void ApplyWallSlide()
    {
        if (m_IDash is { IsDashing: true })
        {
            CancelWallSlideForDash();
            return;
        }

        bool isGrounded = m_IGround.IsOnGround;

        if (isGrounded)
        {
            StopWallSlide();

            m_WallContactTimer = 0f;
            CanPerformWallJump = false;

            m_ForceWallSlideAfterDash = false;
            m_ForcedWallDirection = 0;
            m_ForcedWallSlideGraceTimer = 0f;

            return;
        }

        bool oppositeWallCatch =
            m_IWallJump is PlayerWallJumpController wallJump &&
            wallJump.DidHitOppositeWallThisStep;

        if (m_IWallJump is { IsWallJumping: true } &&
            !oppositeWallCatch)
        {
            StopWallSlide();

            m_WallContactTimer = 0f;
            CanPerformWallJump = false;

            m_ForceWallSlideAfterDash = false;
            m_ForcedWallDirection = 0;
            m_ForcedWallSlideGraceTimer = 0f;

            return;
        }

        bool touchingWall = m_IWall.IsTouchingWall;

        if (!touchingWall && m_ForceWallSlideAfterDash)
        {
            m_ForcedWallSlideGraceTimer -= Time.fixedDeltaTime;

            if (m_ForcedWallSlideGraceTimer > 0f)
            {
                StopWallSlide();
                return;
            }

            m_ForceWallSlideAfterDash = false;
            m_ForcedWallDirection = 0;
        }

        bool forcedWallSlide =
            m_ForceWallSlideAfterDash && touchingWall;

        bool wallJumpLocked =
            m_IWallJump.ControlLockTimer > 0f
            && !forcedWallSlide;

        bool validWallContact =
            touchingWall
            && !isGrounded
            && !wallJumpLocked;

        bool pressingAgainst =
            (m_IWall.WallDirection == -1 &&
             m_IInput.MoveInputX < -m_WallPressThreshold)
            ||
            (m_IWall.WallDirection == 1 &&
             m_IInput.MoveInputX > m_WallPressThreshold);

        if (!validWallContact)
        {
            m_WallContactTimer = 0f;
            CanPerformWallJump = false;

            StopWallSlide();
            return;
        }

        if (oppositeWallCatch)
        {
            m_WallContactTimer = 0f;
            CanPerformWallJump = false;
        }

        if (pressingAgainst)
        {
            if (!CanPerformWallJump)
            {
                m_WallContactTimer += Time.fixedDeltaTime;

                if (m_WallContactTimer >= m_MinTimeOnWallToJump)
                    CanPerformWallJump = true;
            }
        }
        else if (!CanPerformWallJump && !forcedWallSlide)
        {
            m_WallContactTimer = 0f;
        }

        bool ascending = m_Body.linearVelocity.y > 0.05f;

        bool shouldSlide =
            pressingAgainst
            && (
                !ascending
                || forcedWallSlide
                || oppositeWallCatch
            );

        if (!shouldSlide)
        {
            StopWallSlide();
            return;
        }

        ActiveWallDirection =
            forcedWallSlide && m_ForcedWallDirection != 0
                ? m_ForcedWallDirection
                : m_IWall.WallDirection;

        m_ForceWallSlideAfterDash = false;
        m_ForcedWallDirection = 0;
        m_ForcedWallSlideGraceTimer = 0f;

        StartWallSlide();

        ApplySlideVelocity(Time.fixedDeltaTime);

        SetContinuousSmoke(true);
        StartWallSlideSFX();
    }

    private void StartWallSlide()
    {
        if (IsWallSliding)
            return;

        IsWallSliding = true;
        Play();
    }

    private void StartWallSlideSFX()
    {
        if (IsWallSliding && m_WallSlideSFXRquested) return;
        
        AudioManager.Singleton?.Play(AudioCue.PlayerWallSlide, transform.position);
        m_WallSlideSFXRquested = true;
    }

    private void StopWallSlide()
    {
        ActiveWallDirection = 0;

        if (!IsWallSliding)
            return;

        IsWallSliding = false;
        AudioManager.Singleton?.StopSFX(AudioCue.PlayerWallSlide, 0.15f);
        m_WallSlideSFXRquested = false;
        SetContinuousSmoke(false);
    }
}
