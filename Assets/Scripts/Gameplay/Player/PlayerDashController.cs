using System;
using System.Threading;
using UnityEngine;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;

public class PlayerDashController : SmokeBehaviour, IDashProcessor
{
    [Header("Dash Settings")]
    [SerializeField] private float m_DashVelocity = 25f;
    [SerializeField] private float m_DashDuration = 0.15f;
    [SerializeField] private float m_DashCooldown = 0.2f;

    [Header("Wall Collision")]
    [SerializeField, Min(0.001f)]
    private float m_WallContactSkin = 0.005f;

    private bool m_WasDashPressed;
    private bool m_HasAirDash = true;
    private float m_CooldownTimer;

    private float m_BoostDashSpeed;

    private PlayerWallChecker m_WallChecker;
    private PlayerFlipController m_FlipController;
    private Rigidbody2D m_Body;
    private PlayerImpactController m_Impact;
    private CancellationTokenSource m_Cts;

    private IGroundChecker m_IGround;
    private IWallSlideProcessor m_IWallSlide;
    private IDashInputProvider m_IDashInput;
    private IMovementInputProvider m_IMoveInput;

    private Animator m_Animator;
    

    public bool IsDashing { get; private set; }

    private void Awake()
    {
        m_IGround = GetComponent<IGroundChecker>();
        m_IWallSlide = GetComponent<IWallSlideProcessor>();
        m_IDashInput = GetComponent<IDashInputProvider>();
        m_IMoveInput = GetComponent<IMovementInputProvider>();
        m_Body = GetComponent<Rigidbody2D>();
        m_Impact = GetComponent<PlayerImpactController>();
        m_WallChecker = GetComponent<PlayerWallChecker>();
        m_FlipController = GetComponent<PlayerFlipController>();
        m_Cts = new CancellationTokenSource();
        m_Animator = GetComponent<Animator>();
    }

    private void Start()
    {
        m_BoostDashSpeed = 1f;
    }

    private void Update()
    {
        bool dashPressed = m_IDashInput is { IsPressingDash: true };

        bool dashJustPressed =
            dashPressed && !m_WasDashPressed;

        m_WasDashPressed = dashPressed;

        if (m_Impact is { AreInputsLocked: true })
            return;

        bool isOnGround = m_IGround is { IsOnGround: true };
        bool isWallSliding = m_IWallSlide is { IsWallSliding: true };

        if (isOnGround || isWallSliding)
            m_HasAirDash = true;

        if (m_CooldownTimer > 0f)
        {
            m_CooldownTimer = Mathf.Max(
                0f,
                m_CooldownTimer - Time.deltaTime
            );
        }

        if (!dashJustPressed || IsDashing)
            return;

        if (CanPerformDash(isOnGround))
            Dash();
    }

    /// <summary>
    /// Avalia se o player atende às condições físicas e de tempo para dar dash.
    /// </summary>
    private bool CanPerformDash(bool isOnGround)
    {
        if (m_CooldownTimer > 0f) return false;

        if (!isOnGround && !m_HasAirDash) return false;

        return true;
    }

    public void Dash()
    {
        m_Cts?.Cancel();
        m_Cts?.Dispose();
        m_Cts = new CancellationTokenSource();

        _ = DashAsync(m_Cts.Token);
    }

    private async Awaitable DashAsync(CancellationToken token)
    {
        float originalGravity = 0f;
        bool gravityOverridden = false;
        bool hitWall = false;
        int hitWallDirection = 0;
        bool facingLockStarted = false;
        bool wallPositioned = false;

        if (m_Body == null)
            return;
        m_Body.linearVelocity = Vector2.zero;

        try
        {
            float inputX = m_IMoveInput != null
                ? m_IMoveInput.MoveInputX
                : 0f;

            float facingDirection =
                m_FlipController != null
                    ? (m_FlipController.CurrentDirection
                        == PlayerFlipController.Direction.Left ? -1f : 1f)
                    : (transform.localScale.x < 0f ? -1f : 1f);

            float dashDirection = Mathf.Abs(inputX) > 0.01f
                ? Mathf.Sign(inputX)
                : facingDirection;

            if (m_FlipController != null)
            {
                m_FlipController.BeginDashFacingLock(dashDirection);
                facingLockStarted = true;
            }

            IsDashing = true;

            AudioManager.Singleton?.Play(AudioCue.PlayerDash, m_Body.position);

            m_CooldownTimer = m_DashCooldown + m_DashDuration;

            if (m_IGround is not { IsOnGround: true })
                m_HasAirDash = false;

            originalGravity = m_Body.gravityScale;
            m_Body.gravityScale = 0f;
            gravityOverridden = true;

            float elapsed = 0f;

            Play();
            SetContinuousSmoke(true);

            float dashSpeed = m_DashVelocity * m_BoostDashSpeed;

            while (elapsed < m_DashDuration)
            {
                token.ThrowIfCancellationRequested();

                if (!wallPositioned && m_WallChecker != null)
                {
                    float stepDuration = Mathf.Max(
                        Time.deltaTime,
                        Time.fixedDeltaTime
                    );

                    float castDistance =
                        dashSpeed * stepDuration + m_WallContactSkin;

                    if (m_WallChecker.TryGetWallHitInDirection(
                            dashDirection,
                            castDistance,
                            out RaycastHit2D wallHit))
                    {
                        float approachDistance = Mathf.Max(
                            0f,
                            wallHit.distance - m_WallContactSkin
                        );

                        Vector2 position = m_Body.position;
                        position.x += Mathf.Sign(dashDirection)
                            * approachDistance;
                        m_Body.position = position;

                        hitWallDirection = wallHit.normal.x < 0f ? 1 : -1;
                        hitWall = true;
                        wallPositioned = true;

                        m_WallChecker.RegisterDashWallContact(hitWallDirection);

                        if (m_IWallSlide is PlayerWallSlideController wallSlide)
                        {
                            wallSlide.RequestWallSlideAfterDash(
                                hitWallDirection);
                        }
                    }
                }

                m_Body.linearVelocity = hitWall
                    ? Vector2.zero
                    : new Vector2(dashDirection * dashSpeed, 0f);

                elapsed += Time.deltaTime;
                await Awaitable.NextFrameAsync(token);
            }

            m_Body.linearVelocity = new Vector2(
                0f,
                m_Body.linearVelocity.y
            );

            if (hitWall)
            {
                m_Body.linearVelocity = Vector2.zero;
                m_WallChecker?.CheckWall();
            }
            else if (m_IMoveInput is not { IsPressingHorizontal: true })
            {
                m_Body.linearVelocity = new Vector2(
                    0f,
                    m_Body.linearVelocity.y
                );
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (gravityOverridden && m_Body != null)
                m_Body.gravityScale = originalGravity;

            IsDashing = false;

            if (facingLockStarted)
                m_FlipController?.EndDashFacingLock();

            SetContinuousSmoke(false);
        }
    }

    private void OnDestroy()
    {
        m_Cts?.Cancel();
        m_Cts?.Dispose();
        m_Cts = null;
    }
}
