public interface IWallSlideProcessor
{
    void ApplyWallSlide();
    bool IsWallSliding { get; }
    bool CanPerformWallJump { get; }
}