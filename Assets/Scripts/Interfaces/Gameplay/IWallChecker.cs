using UnityEngine;

public interface IWallChecker
{
    bool IsTouchingWall { get; }
    int WallDirection { get; }
}
