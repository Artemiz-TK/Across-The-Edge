using UnityEngine;

namespace Gameplay.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerHurtbox : MonoBehaviour
    {
        [Header("Damageable Colliders")]
        [SerializeField]
        private Collider2D[] m_HurtboxColliders;

        private Rigidbody2D m_Body;

        private void Awake()
        {
            m_Body = GetComponent<Rigidbody2D>();
        }

        /// <summary>
        /// Verifica se o collider recebido representa
        /// uma parte vulnerável do corpo do jogador.
        /// </summary>
        public bool Contains(Collider2D candidate)
        {
            if (candidate == null ||
                candidate.attachedRigidbody != m_Body ||
                m_HurtboxColliders == null)
            {
                return false;
            }

            for (int i = 0; i < m_HurtboxColliders.Length; i++)
            {
                if (m_HurtboxColliders[i] == candidate)
                    return true;
            }

            return false;
        }
    }
}
