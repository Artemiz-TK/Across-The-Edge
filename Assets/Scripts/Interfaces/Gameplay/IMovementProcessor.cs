public interface IMovementProcessor
{
    float Speed { get; }
    void ApplyMovement(float moveInput);
}