public interface IDoubleJumpProcessor
{
    bool CanDoubleJump { get; }
    bool IsDoubleJumping { get; }

    event System.Action OnDoubleJumpStarted;
}