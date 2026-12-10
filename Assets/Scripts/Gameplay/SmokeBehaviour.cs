
using UnityEngine;

/// <summary>
/// Classe base fornecedora de fumaça.
/// Suporta referências pelo Inspector e carregamento via Resources.
/// </summary>
public abstract class SmokeBehaviour : MonoBehaviour
{
    [Header("Smoke Supplier Settings")]

    [Tooltip("Perfil de fumaça atribuído pelo Inspector.")]
    [SerializeField]
    private SmokeAsset m_Asset;

    [Tooltip(
        "Caminho relativo à pasta Resources, sem a extensão .asset. " +
        "Utilizado somente se nenhum perfil estiver atribuído."
    )]
    [SerializeField]
    private string m_AssetResourcesPath =
        "Profiles/Smoke/SmokeProfileAsset";

    [Tooltip("Sistema de partículas filho do personagem.")]
    [SerializeField]
    private ParticleSystem m_ParticleSystem;

    [Range(1, 100), SerializeField]
    private int m_ParticlesEmission = 10;

    private GameObject m_SmokeObj;
    private bool m_AssetLoadAttempted;

    protected SmokeAsset Asset
    {
        get
        {
            EnsureAssetLoaded();
            return m_Asset;
        }
    }

    protected ParticleSystem Particle => m_ParticleSystem;
    protected GameObject SmokeGameObject => m_SmokeObj;

    private void Start()
    {
        EnsureAssetLoaded();

        m_SmokeObj = GetComponentInChildren<Transform>()?.gameObject;

        if (m_ParticleSystem == null)
            return;

        var emission = m_ParticleSystem.emission;
        emission.enabled = false;
    }

    private void EnsureAssetLoaded()
    {
        if (m_Asset != null || m_AssetLoadAttempted)
            return;

        m_AssetLoadAttempted = true;

        if (string.IsNullOrWhiteSpace(m_AssetResourcesPath))
            return;

        m_Asset = Resources.Load<SmokeAsset>(
            m_AssetResourcesPath
        );

        if (!m_Asset)
        {
            Debug.LogError(
                $"SmokeAsset não encontrado em Resources: " +
                $"'{m_AssetResourcesPath}'.",
                this
            );
        }
    }

    protected virtual void Configure()
    {
        EnsureAssetLoaded();

        if (m_ParticleSystem == null || m_Asset == null)
            return;

        var main = m_ParticleSystem.main;

        main.startColor = m_Asset.SmokeColor;
        main.startSize = m_Asset.SmokeSize * 0.01f;

        var velocity = m_ParticleSystem.velocityOverLifetime;
        velocity.enabled = true;

        velocity.x = new ParticleSystem.MinMaxCurve(
            -m_Asset.SmokeVelocity.x
        );

        velocity.y = new ParticleSystem.MinMaxCurve(
            -m_Asset.SmokeVelocity.y
        );

        velocity.z = new ParticleSystem.MinMaxCurve(0f);
    }

    protected virtual void Play()
    {
        Configure();
        m_ParticleSystem?.Emit(m_ParticlesEmission);
    }

    protected virtual void SetContinuousSmoke(bool isPlaying)
    {
        if (m_ParticleSystem == null)
            return;

        if (isPlaying)
            Configure();

        var emission = m_ParticleSystem.emission;
        emission.enabled = isPlaying;
    }
}
