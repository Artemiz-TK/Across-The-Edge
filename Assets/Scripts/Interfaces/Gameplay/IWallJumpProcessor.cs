public interface IWallJumpProcessor
{
    void ProcessWallJump();
    bool IsWallJumping { get; }
    float ControlLockTimer { get; }
    float FlipLockTimer { get; }
}