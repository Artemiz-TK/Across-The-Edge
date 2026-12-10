
using System.Collections.Generic;
using Gameplay.Player;
using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(DamageControler))]
public class Obstacle : MonoBehaviour
{
    [Header("Base Obstacle Configurations")]
    [SerializeField]
    protected ImpactType m_ObstacleType = ImpactType.Standard;

    [SerializeField]
    protected bool m_IsCeilingObstacle;

    [Header("Effects")]
    [SerializeField]
    protected CinemachineImpulseSource m_ImpulseSource;

    private DamageControler m_DamageControler;

    private readonly HashSet<Collider2D> m_PlayerCollidersInContact = new();

    protected virtual void Awake()
    {
        m_DamageControler = GetComponent<DamageControler>();

        // Obtém o ImpulseSource do próprio GameObject
        // quando nenhuma referência foi atribuída.
        m_ImpulseSource ??= GetComponent<CinemachineImpulseSource>();
    }

    protected virtual void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null)
            return;

        // Identifica o Rigidbody2D responsável pelo collider.
        Rigidbody2D playerBody = other.attachedRigidbody;

        if (playerBody == null || !playerBody.CompareTag("Player"))
            return;

        // Somente os colliders cadastrados como hurtbox
        // podem iniciar uma interação de dano.
        if (!playerBody.TryGetComponent<PlayerHurtbox>(out var hurtbox))
            return;

        if (!hurtbox.Contains(other))
            return;

        // Obtém os componentes responsáveis pela saúde e impacto.
        if (!playerBody.TryGetComponent<PlayerHealthController>(out var health) ||
            !playerBody.TryGetComponent<PlayerImpactController>(out var impact))
        {
            return;
        }

        // Garante que o dano seja processado apenas uma vez
        // durante o contato contínuo com este obstáculo.
        bool wasOutside = m_PlayerCollidersInContact.Count == 0;

        if (!m_PlayerCollidersInContact.Add(other))
            return;

        if (!wasOutside)
            return;

        // Respeita os estados de proteção do personagem.
        if (impact.AreInputsLocked || impact.IsInvincible)
            return;

        // Tenta aplicar o dano.
        bool tookDamage = m_DamageControler.TryApplyDamage(
            health,
            m_DamageControler.Damage,
            out var _
        );

        // Os efeitos só são executados quando o dano é confirmado.
        if (!tookDamage)
            return;

        if (CameraShakeManager.Singleton != null &&
            m_ImpulseSource != null &&
            m_DamageControler.Asset != null)
        {
            CameraShakeManager.Singleton.Shake(
                m_ImpulseSource,
                m_DamageControler.Asset
            );
        }

        // Calcula a direção do impacto a partir do corpo do jogador.
        Vector2 hitDirection =
            playerBody.worldCenterOfMass - (Vector2)transform.position;

        if (hitDirection.sqrMagnitude > 0.0001f)
            hitDirection.Normalize();
        else
            hitDirection = Vector2.up;

        // Processa os efeitos visuais e físicos.
        playerBody.GetComponent<PlayerAnimatorController>()
            ?.RequestTookDamageAnimation();

        impact.OnTakeImpact(
            m_ObstacleType,
            hitDirection,
            m_IsCeilingObstacle
        );
    }

    protected virtual void OnTriggerExit2D(Collider2D other)
    {
        if (other != null)
            m_PlayerCollidersInContact.Remove(other);
    }

    protected virtual void OnDisable()
    {
        // Evita conservar referências a colliders
        // caso o obstáculo seja desativado durante um contato.
        m_PlayerCollidersInContact.Clear();
    }
}
