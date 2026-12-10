using UnityEngine;

public class StaticPlatform : PlatformBehaviour
{
    public override Vector2 ExtractJumpMomentum() => Vector2.zero;
}
