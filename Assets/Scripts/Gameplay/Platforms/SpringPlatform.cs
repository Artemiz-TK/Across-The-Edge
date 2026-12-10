using UnityEngine;

public class SpringPlatform : PlatformBehaviour
{
    [Header("Spring Impulse")]
    [SerializeField] private float m_UpwardForce = 14f;
    [SerializeField] private Vector2 m_HorizontalDirectionalForce = Vector2.zero;

    public override Vector2 ExtractJumpMomentum()
    {
        // Retorna diretamente o vetor de força completo do trampolim
        return new Vector2(m_HorizontalDirectionalForce.x, m_UpwardForce + m_HorizontalDirectionalForce.y);
    }

    public override void OnPlayerLanded(GameObject player) { }
}
