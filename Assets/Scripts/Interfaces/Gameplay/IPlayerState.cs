public interface IPlayerState
{
    bool IsIdle { get; }
    bool IsWalking { get; }
    bool IsJumping { get; }
    bool IsWallSliding { get; }
    bool IsWallJumping { get; }
    bool IsOnGround { get; }
    bool IsDashing { get; }
}