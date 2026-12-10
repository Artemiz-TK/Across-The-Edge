
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;
using UnityEngine;

public class DamageControler : MonoBehaviour,
    IDamageable<PlayerHealthController>
{
    [Header("Camera Shake Profile")]

    [SerializeField]
    public CameraShakeAsset Asset;

    [Tooltip(
        "Caminho relativo à pasta Resources, sem a extensão .asset. " +
        "Utilizado caso Asset não esteja atribuído."
    )]
    [SerializeField]
    private string m_AssetResourcesPath =
        "Profiles/CameraShake/CameraShakeProfileAsset";

    [field: SerializeField]
    public int Damage { get; set; } = 1;

    private bool m_AssetLoadAttempted;

    private void Awake()
    {
        EnsureAssetLoaded();
    }

    private void EnsureAssetLoaded()
    {
        if (Asset != null || m_AssetLoadAttempted)
            return;

        m_AssetLoadAttempted = true;

        if (string.IsNullOrWhiteSpace(m_AssetResourcesPath))
            return;

        Asset = Resources.Load<CameraShakeAsset>(
            m_AssetResourcesPath
        );

        if (Asset == null)
        {
            Debug.LogError(
                $"CameraShakeAsset não encontrado em Resources: " +
                $"'{m_AssetResourcesPath}'.",
                this
            );
        }
    }

    public bool TryApplyDamage(PlayerHealthController source, int damage, out int remainingHealth)
    {
        remainingHealth = source != null ? source.CurrentHealth : 0;

        if (source == null || damage <= 0)
            return false;

        // ── Guard atômico: checa e marca ANTES de aplicar ──
        if (source.IsInvincible)
            return false;

        if (source.CurrentHealth <= source.MinHealth)
            return false;

        source.GrantInvincibility();   // marca imediatamente, sem await entre check e set

        if (damage >= source.CurrentHealth)
        {
            AudioManager.Singleton.Play(AudioCue.PlayerDamage, transform.position);
            source.CurrentHealth = source.MinHealth;
            source.OnHealthUpdated?.Invoke(source.CurrentHealth);
            source.OnPlayerDied?.Invoke();
            remainingHealth = source.CurrentHealth;
            return true;
        }

        source.CurrentHealth -= damage;
        AudioManager.Singleton.Play(AudioCue.PlayerDamage, transform.position);
        source.OnHealthUpdated?.Invoke(source.CurrentHealth);
        remainingHealth = source.CurrentHealth;
        return true;
    }
}
