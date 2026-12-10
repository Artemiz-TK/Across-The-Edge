using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class LightManager : MonoBehaviour
{
    private static LightManager s_Instance;

    [Header("Configurações do Post-Processing")]
    [Tooltip("Arraste o Global Volume da sua cena aqui.")]
    [SerializeField] private Volume m_GlobalVolume;

    private Vignette m_Vignette;
    private Color m_OriginalVignetteColor = Color.black;
    private float m_OriginalSmoothness = 0.2f;

    private bool m_IsValid => s_Instance != null;

    public static LightManager Singleton
    {
        get
        {
            if (s_Instance != null && s_Instance.m_IsValid) return s_Instance;
            return null;
        }
    }

    private void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_Instance = this;

        if (m_GlobalVolume != null && m_GlobalVolume.profile.TryGet<Vignette>(out var vignette))
        {
            m_Vignette = vignette;
            m_OriginalVignetteColor = m_Vignette.color.value;
            m_OriginalSmoothness = m_Vignette.smoothness.value;
        }
        else
        {
            Debug.LogWarning("[LightManager] Nenhum componente de Vignette foi encontrado no Global Volume!");
        }
    }

    public void SetVignetteIntensity(float intensity)
    {
        if (m_Vignette != null)
        {
            m_Vignette.intensity.Override(intensity);
        }
    }

    public void SetVignetteColor(Color color)
    {
        if (m_Vignette != null)
        {
            m_Vignette.color.Override(color);
        }
    }

    /// <summary>
    /// Modifica o smoothness (suavidade/raio da borda) da vinheta. Valores menores deixam a borda mais nítida (raio maior), maiores deixam ela mais difusa.
    /// </summary>
    public void SetVignetteSmoothness(float smoothness)
    {
        if (m_Vignette != null)
        {
            m_Vignette.smoothness.Override(smoothness);
        }
    }

    public void ResetVignette()
    {
        if (m_Vignette != null)
        {
            m_Vignette.intensity.Override(0f);
            m_Vignette.color.Override(m_OriginalVignetteColor);
            m_Vignette.smoothness.Override(m_OriginalSmoothness);
        }
    }
}