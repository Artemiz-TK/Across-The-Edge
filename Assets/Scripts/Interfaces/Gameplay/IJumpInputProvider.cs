public interface IJumpInputProvider
{
    bool IsPressingMove { get; }
    bool JumpReleased { get; }
    bool IsPressingJump { get; }
    float LastJumpPressedTime();
    void ConsumeJumpBuffer();
    bool WasJumpPressedThisFrame();
}
