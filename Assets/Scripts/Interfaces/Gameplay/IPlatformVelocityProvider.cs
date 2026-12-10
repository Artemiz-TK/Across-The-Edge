using UnityEngine;

public interface IPlatformVelocityProvider
{
    Vector2 CurrentVelocity { get; }
}