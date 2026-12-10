using UnityEngine;

public class PlayerController : MonoBehaviour
{
    private IMovementInputProvider m_IInput;
    private IMovementProcessor m_IMovement;
    private IJumpProcessor m_IJump;
    private IWallSlideProcessor m_IWallSlide;
    private IWallJumpProcessor m_IWallJump;
    private IGravityModifier m_IGravity;
    private IFlipProcessor m_IFlip;
    private IWallChecker m_IWall;
    private IDashProcessor m_IDash;

    private bool m_WasWallJumping;

    private void Awake()
    {
        m_IInput = GetComponent<IMovementInputProvider>();
        m_IMovement = GetComponent<IMovementProcessor>();
        m_IJump = GetComponent<IJumpProcessor>();
        m_IWallSlide = GetComponent<IWallSlideProcessor>();
        m_IWallJump = GetComponent<IWallJumpProcessor>();
        m_IGravity = GetComponent<IGravityModifier>();
        m_IFlip = GetComponent<IFlipProcessor>();
        m_IWall = GetComponent<IWallChecker>();
        m_IDash = GetComponent<IDashProcessor>();
    }

    private void FixedUpdate()
    {
        if (GameManager.Singleton != null && GameManager.Singleton.IsInUI)
        {
            GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
            return;
        }

        if (m_IWall is PlayerWallChecker wallChecker)
            wallChecker.CheckWall();

        if (m_IDash is { IsDashing: true })
        {
            if (m_IWallSlide is PlayerWallSlideController wallSlide)
                wallSlide.CancelWallSlideForDash();

            return;
        }

        m_IWallJump.ProcessWallJump();

        // Detecta o início do wall jump, uma única vez.
        bool isWallJumping = m_IWallJump.IsWallJumping;

        if (isWallJumping &&
            !m_WasWallJumping &&
            m_IFlip is PlayerFlipController flipController)
        {
            flipController.FaceAwayFromWall(
                m_IWall.WallDirection
            );
        }

        m_WasWallJumping = isWallJumping;

        if (!m_IWallJump.IsWallJumping)
            m_IMovement.ApplyMovement(m_IInput.MoveInputX);

        m_IJump.ProcessJump();
        m_IWallSlide.ApplyWallSlide();
        m_IGravity.UpdateGravity();

        int wallDirection = m_IWall.WallDirection;

        if (m_IWallSlide is PlayerWallSlideController neoWallSlide
            && neoWallSlide.IsWallSliding
            && neoWallSlide.ActiveWallDirection != 0)
        {
            wallDirection = neoWallSlide.ActiveWallDirection;
        }

        m_IFlip.UpdateFlip(
            m_IInput.MoveInputX,
            m_IWallSlide.IsWallSliding,
            wallDirection
        );
    }
}
