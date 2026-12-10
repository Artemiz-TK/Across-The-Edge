using UnityEngine;

public interface IGroundChecker
{
    bool IsOnGround { get; }
    Collider2D GroundCollider { get; }
}

public interface IGroundCheckerCollidable<T> : IGroundChecker
    where T : Collider2D
{
    T Collider { get; }
}