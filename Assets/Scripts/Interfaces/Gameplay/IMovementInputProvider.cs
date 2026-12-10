using UnityEngine;

public interface IMovementInputProvider
{
    float MoveInputX { get; }
    bool IsPressingMove { get; }
    
    Vector2 MoveInput { get; }
    float MoveInputY { get; }
    float MoveInputMagnitude { get; }

    bool IsPressingHorizontal { get; }
    bool IsPressingVertical { get; }
}