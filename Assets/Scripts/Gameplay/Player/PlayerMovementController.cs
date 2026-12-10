
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovementController : SmokeBehaviour, IMovementProcessor
{
    [Header("Movement Settings")]
    [SerializeField, Min(0f)]
    private float m_Speed = 8.5f;

    [Header("Input Filtering")]
    [SerializeField, Range(0f, 1f)]
    private float m_MinimumHorizontalInput = 0.25f;

    [SerializeField, Min(0f)]
    private float m_MinimumMovementSpeed = 0.15f;
    
    [Header("Debugging")]
    [SerializeField] private bool m_DebugMovement;

    // Controle aéreo direto, sem aceleração configurável.
    private const float AirControlRatio = 0.70f;

    private Rigidbody2D m_Body;
    private PlayerImpactController m_ImpactController;
    private PlayerWallJumpController m_WallJumpController;
    private PlayerJumpController m_JumpController;
    private PlayerGroundChecker m_GroundChecker;

    private IGroundChecker m_IGround;
    private IDashProcessor m_IDash;

    private float m_LaunchLockTimer;

    public float Speed => m_Speed;

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();
        m_ImpactController = GetComponent<PlayerImpactController>();
        m_WallJumpController = GetComponent<PlayerWallJumpController>();
        m_JumpController = GetComponent<PlayerJumpController>();
        m_GroundChecker = GetComponent<PlayerGroundChecker>();

        m_IGround = GetComponent<IGroundChecker>();
        m_IDash = GetComponent<IDashProcessor>();
    }

    public void LockMovementForLaunch(float duration = 0.3f)
    {
        m_LaunchLockTimer = Mathf.Max(0f, duration);
    }

    private void Update()
    {
        m_LaunchLockTimer = Mathf.Max(
            0f,
            m_LaunchLockTimer - Time.deltaTime
        );
    }

    public void ApplyMovement(float moveInputX)
    {
        if (m_Body == null)
            return;

        if (m_IDash is { IsDashing: true })
        {
            SetContinuousSmoke(false);
            return;
        }

        if (m_WallJumpController != null &&
            m_WallJumpController.ControlLockTimer > 0f)
        {
            SetContinuousSmoke(false);
            return;
        }

        if (m_LaunchLockTimer > 0f)
        {
            SetContinuousSmoke(false);
            return;
        }

        bool grounded = m_IGround is { IsOnGround: true };

        bool jumpGroundProtection =
            m_JumpController is { IsIgnoringGround: true };

        bool canUseGroundMovement =
            grounded && !jumpGroundProtection;

        bool onMovingPlatform =
            canUseGroundMovement &&
            m_GroundChecker is { IsOnMovingPlatform: true };

        Vector2 platformVelocity = onMovingPlatform
            ? m_GroundChecker.CurrentPlatformVelocity
            : Vector2.zero;

        bool canRidePlatform =
            onMovingPlatform &&
            m_JumpController is not { IsJumping: true } &&
            m_JumpController is not { IsDoubleJumping: true };

        if (m_ImpactController is { AreInputsLocked: true })
            moveInputX = 0f;

        moveInputX = Mathf.Clamp(moveInputX, -1f, 1f);

        bool hasInput =
            Mathf.Abs(moveInputX) >= m_MinimumHorizontalInput;

        if (!hasInput)
            moveInputX = 0f;

        float maxSpeed = Mathf.Max(0f, m_Speed);

        // Movimento horizontal direto, sem aceleração ou desaceleração.
        float horizontalVelocity = hasInput
            ? moveInputX * maxSpeed
            : 0f;

        float verticalVelocity = m_Body.linearVelocity.y;

        if (canRidePlatform)
        {
            horizontalVelocity += platformVelocity.x;
            verticalVelocity = platformVelocity.y;
        }
        else if (!canUseGroundMovement && !hasInput)
        {
            // Preserva o momentum horizontal durante o movimento aéreo.
            horizontalVelocity = m_Body.linearVelocity.x;
        }
        else if (!canUseGroundMovement && hasInput)
        {
            horizontalVelocity *= AirControlRatio;
        }

        float velocityBefore = m_Body.linearVelocity.x;

        Vector2 targetVelocity = new(
            horizontalVelocity,
            verticalVelocity
        );

        m_Body.linearVelocity = targetVelocity;

        if (m_DebugMovement && hasInput)
        {
            Debug.Log(
                $"[MOVEMENT DEBUG] " +
                $"Input X: {moveInputX:F2} | " +
                $"Grounded: {grounded} | " +
                $"Ground Movement: {canUseGroundMovement} | " +
                $"Moving Platform: {onMovingPlatform} | " +
                $"Ride Platform: {canRidePlatform} | " +
                $"Impact Locked: {m_ImpactController is { AreInputsLocked: true }} | " +
                $"Velocity Before: {velocityBefore:F2} | " +
                $"Target X: {horizontalVelocity:F2} | " +
                $"Applied X: {m_Body.linearVelocity.x:F2}"
            );
        }

        bool shouldEmitSmoke =
            hasInput &&
            canUseGroundMovement &&
            Mathf.Abs(horizontalVelocity) >= m_MinimumMovementSpeed &&
            m_ImpactController is not { AreInputsLocked: true };

        SetContinuousSmoke(shouldEmitSmoke);
    }
}
