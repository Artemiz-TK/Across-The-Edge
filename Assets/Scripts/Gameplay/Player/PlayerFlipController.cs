
using UnityEngine;

[RequireComponent(typeof(IWallJumpProcessor))]
[RequireComponent(typeof(IWallSlideProcessor))]
[RequireComponent(typeof(IMovementInputProvider))]
public class PlayerFlipController : MonoBehaviour, IFlipProcessor
{
    public enum Direction
    {
        Left,
        Right
    }

    private IWallJumpProcessor m_IWallJump;
    private IDashProcessor m_IDash;
    private PlayerImpactController m_ImpactController;

    private int m_StableWallDirection;

    private bool m_DashFacingLocked;
    private Direction m_DashLockedDirection;

    public Direction CurrentDirection { get; private set; }
        = Direction.Right;

    private bool IsDashActive =>
        m_IDash is { IsDashing: true };

    private void Awake()
    {
        m_IWallJump = GetComponent<IWallJumpProcessor>();
        m_IDash = GetComponent<IDashProcessor>();
        m_ImpactController = GetComponent<PlayerImpactController>();

        // Sincroniza a direção lógica com a orientação inicial.
        CurrentDirection = transform.localScale.x < 0f
            ? Direction.Left
            : Direction.Right;
    }

    public void UpdateFlip(
        float moveInputX,
        bool isWallSliding,
        int wallDirection)
    {
        // Nunca altera a orientação durante o dash.
        if (m_DashFacingLocked || IsDashActive)
            return;

        if (m_IWallJump != null &&
            m_IWallJump.FlipLockTimer > 0f)
        {
            return;
        }

        if (m_ImpactController is { AreInputsLocked: true })
            return;
        
        if (isWallSliding)
        {
            if (wallDirection != 0)
                m_StableWallDirection = wallDirection;

            // O wall slide usa a orientação oposta à da parede,
            // conforme a orientação da sprite da animação.

            // Parede à direita: sprite virada para a esquerda.
            if (m_StableWallDirection == 1)
                SetDirection(Direction.Left);

            // Parede à esquerda: sprite virada para a direita.
            else if (m_StableWallDirection == -1)
                SetDirection(Direction.Right);

            return;
        }

        if (moveInputX > 0.1f)
            SetDirection(Direction.Right);
        else if (moveInputX < -0.1f)
            SetDirection(Direction.Left);
    }

    public void BeginDashFacingLock(float dashDirection)
    {
        if (m_DashFacingLocked)
            return;

        // Define a orientação do dash antes de ativar o lock.
        if (Mathf.Abs(dashDirection) > 0.01f)
        {
            ApplyDirectionVisual(
                dashDirection < 0f
                    ? Direction.Left
                    : Direction.Right
            );
        }

        // Captura a orientação já definida.
        m_DashLockedDirection = CurrentDirection;
        m_DashFacingLocked = true;

        ApplyDirectionVisual(m_DashLockedDirection);
    }

    public void EndDashFacingLock()
    {
        m_DashFacingLocked = false;
    }

    private void LateUpdate()
    {
        // Protege a orientação contra outros scripts que
        // possam modificar a escala durante o dash.
        if (m_DashFacingLocked)
            ApplyDirectionVisual(m_DashLockedDirection);
    }

    public void FaceAwayFromWall(int wallDirection)
    {
        if (wallDirection == 0)
            return;

        m_StableWallDirection = wallDirection;

        // Parede à direita: olhar para a esquerda.
        // Parede à esquerda: olhar para a direita.
        SetDirection(
            wallDirection == 1
                ? Direction.Left
                : Direction.Right
        );
    }

    public void SetFacingForDash(float directionX)
    {
        // Mantido por compatibilidade, mas não deve ser
        // chamado pelo PlayerDashController ao iniciar o dash.
        if (m_DashFacingLocked ||
            m_IDash is { IsDashing: true })
        {
            return;
        }

        if (Mathf.Abs(directionX) <= 0.01f)
            return;

        SetDirection(
            directionX < 0f
                ? Direction.Left
                : Direction.Right
        );
    }

    private void SetDirection(Direction direction)
    {
        if (m_DashFacingLocked ||
            IsDashActive ||
            m_ImpactController is { AreInputsLocked: true })
        {
            return;
        }

        ApplyDirectionVisual(direction);
    }

    private void ApplyDirectionVisual(Direction direction)
    {
        CurrentDirection = direction;

        Vector3 scale = transform.localScale;
        float absoluteX = Mathf.Abs(scale.x);

        if (absoluteX < 0.001f)
            absoluteX = 1f;

        scale.x = direction == Direction.Right
            ? absoluteX
            : -absoluteX;

        transform.localScale = scale;
    }
}
