using UnityEngine;

public abstract class PlatformBehaviour : MonoBehaviour
{
    protected Rigidbody2D m_Body;

    protected virtual void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();
    }

    /// <summary>
    /// Retorna o vetor de inércia/momentum transmitido ao jogador durante um pulo.
    /// </summary>
    public abstract Vector2 ExtractJumpMomentum();

    public virtual void OnPlayerLanded(GameObject player) { }
    public virtual void OnPlayerLeft(GameObject player) { }
}
