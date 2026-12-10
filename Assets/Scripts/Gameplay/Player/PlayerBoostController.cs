using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerBoostController : MonoBehaviour
{
    public enum VignetteMode { Boost, Debuff }

    [Header("Configurações Gerais")]
    [Tooltip("Quantidade inicial e máxima de cargas de empenho/boost.")]
    [SerializeField] private int m_MaxBoostCharges = 3;
    [Tooltip("Duração do efeito de Boost em segundos.")]
    [SerializeField] private float m_BoostDuration = 5.0f;
    [Tooltip("Duração do debuff pós-boost em segundos.")]
    [SerializeField] private float m_DebuffDuration = 10.0f;

    [Header("Multiplicadores de BOOST (Ativos)")]
    [SerializeField] private float m_BoostSpeedMultiplier = 1.5f;
    [SerializeField] private float m_BoostJumpMultiplier = 1.8f;
    [SerializeField] private float m_BoostWallJumpMultiplier = 1.2f;
    [SerializeField] private float m_BoostDashMultiplier = 1.5f;
    [SerializeField] private float m_BoostDoubleJumpMultiplier = 1.25f;

    [Header("Multiplicadores de DEBUFF (Exaustão)")]
    [SerializeField] private float m_DebuffSpeedMultiplier = 0.8f;
    [SerializeField] private float m_DebuffJumpMultiplier = 0.85f;
    [SerializeField] private float m_DebuffWallJumpMultiplier = 0.85f;
    [SerializeField] private float m_DebuffDashMultiplier = 0.75f;
    [SerializeField] private float m_DebuffDoubleJumpMultiplier = 0.8f;

    [Header("Efeitos da Vinheta - BOOST")]
    [SerializeField] private Color m_DiscomfortColor = new Color(0.6f, 0f, 0.1f, 1f);
    [Tooltip("Suavidade/Espalhamento da vinheta no boost. Valores menores deixam o túnel de visão mais aberto.")]
    [Range(0.1f, 1f)][SerializeField] private float m_BoostVignetteSmoothness = 0.35f;
    [Tooltip("Velocidade da oscilação senoidal do boost (mais rápido).")]
    [SerializeField] private float m_BoostPulseSpeed = 18f;

    [Header("Efeitos da Vinheta - DEBUFF")]
    [SerializeField] private Color m_ExhaustionColor = new Color(0.15f, 0.15f, 0.2f, 1f);
    [Tooltip("Suavidade/Espalhamento da vinheta na exaustão.")]
    [Range(0.1f, 1f)][SerializeField] private float m_DebuffVignetteSmoothness = 0.6f;
    [Tooltip("Velocidade da oscilação senoidal da exaustão (bem lenta, simulando respiração ofegante).")]
    [SerializeField] private float m_DebuffPulseSpeed = 3.5f;
    [Tooltip("Intensidade MÍNIMA que a vinheta pode atingir durante o cansaço.")]
    [Range(0.05f, 0.5f)][SerializeField] private float m_DebuffMinIntensity = 0.18f;
    [Tooltip("Duração do esvanecimento (fade-out) da borda até zero ao finalizar o debuff.")]
    [SerializeField] private float m_VignetteFadeOutDuration = 0.6f;

    [Header("Componentes Visuais e Efeitos")]
    [SerializeField] private ParticleSystem m_BoostParticles;
    [SerializeField] private CinemachineImpulseSource m_ImpulseSource;

    [Header("Input Action")]
    [SerializeField] private InputActionReference m_BoostActionReference;

    public float CurrentSpeedMultiplier { get; private set; } = 1.0f;
    public float CurrentJumpMultiplier { get; private set; } = 1.0f;
    public float CurrentWallJumpMultiplier { get; private set; } = 1.0f;
    public float CurrentDashMultiplier { get; private set; } = 1.0f;
    public float CurrentDoubleJumpMultiplier { get; private set; } = 1.0f;

    public int CurrentCharges { get; private set; }
    public bool IsBoostActive { get; private set; }
    public bool IsDebuffActive { get; private set; }

    private bool m_IsVignetteActive;
    private bool m_IsSequenceRunning;
    private float m_CurrentPulseSpeed;
    private float m_CurrentMaxIntensity;
    private float m_LastVignetteIntensity;

    private void Awake()
    {
        CurrentCharges = m_MaxBoostCharges;
        if (m_BoostParticles != null)
        {
            m_BoostParticles.Pause(true);
            m_BoostParticles.Stop(true);
        }
    }

    private void OnEnable()
    {
        if (m_BoostActionReference != null)
        {
            m_BoostActionReference.action.performed += OnBoostInputPerformed;
            m_BoostActionReference.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (m_BoostActionReference != null)
        {
            m_BoostActionReference.action.performed -= OnBoostInputPerformed;
        }
    }

    private void Update()
    {
        if (m_BoostActionReference == null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            _ = TryActivateBoost();
        }
    }

    private void OnBoostInputPerformed(InputAction.CallbackContext context)
    {
        _ = TryActivateBoost();
    }

    public async Awaitable TryActivateBoost()
    {
        if (CurrentCharges > 0 && !IsBoostActive && !IsDebuffActive && !m_IsSequenceRunning)
        {
            await BoostSequenceAsync();
        }
    }

    private async Awaitable BoostSequenceAsync()
    {
        m_IsSequenceRunning = true;
        CurrentCharges--;

        Time.timeScale = 0f;

        if (LightManager.Singleton != null)
        {
            LightManager.Singleton.SetVignetteColor(m_DiscomfortColor);
            LightManager.Singleton.SetVignetteSmoothness(m_BoostVignetteSmoothness);
        }

        m_CurrentPulseSpeed = m_BoostPulseSpeed;
        m_CurrentMaxIntensity = 0.48f;
        _ = OscillateVignetteRealtimeAsync(VignetteMode.Boost);

        if (m_BoostParticles != null)
        {
            var mainModule = m_BoostParticles.main;
            mainModule.useUnscaledTime = true;
            m_BoostParticles.Play(true);
        }

        await WaitForSecondsRealtimeAsync(0.35f);

        Time.timeScale = 1f;

        if (m_ImpulseSource != null)
        {
            m_ImpulseSource.GenerateImpulse();
        }

        IsBoostActive = true;
        SetMultipliers(VignetteMode.Boost);

        await Awaitable.WaitForSecondsAsync(m_BoostDuration);

        IsBoostActive = false;
        IsDebuffActive = true;

        if (m_BoostParticles != null)
        {
            m_BoostParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        // Paramos a oscilação do boost
        m_IsVignetteActive = false;
        await Awaitable.NextFrameAsync();

        if (LightManager.Singleton != null)
        {
            LightManager.Singleton.SetVignetteColor(m_ExhaustionColor);
            LightManager.Singleton.SetVignetteSmoothness(m_DebuffVignetteSmoothness);
        }

        m_CurrentPulseSpeed = m_DebuffPulseSpeed;
        m_CurrentMaxIntensity = 0.38f;

        SetMultipliers(VignetteMode.Debuff);

        _ = OscillateVignetteRealtimeAsync(VignetteMode.Debuff);

        await Awaitable.WaitForSecondsAsync(m_DebuffDuration);

        IsDebuffActive = false;
        ResetMultipliers();

        // 1. Encerra o loop de oscilação contínua
        m_IsVignetteActive = false;
        await Awaitable.NextFrameAsync(); // Garante que o loop de oscilação finalizou

        // 2. Faz a interpolação suave do valor exato em que a oscilação parou até 0
        await FadeOutVignetteAsync(m_VignetteFadeOutDuration);

        // 3. Reseta os valores padrão originais do volume no LightManager
        if (LightManager.Singleton != null)
        {
            LightManager.Singleton.ResetVignette();
        }

        m_IsSequenceRunning = false;
    }

    private async Awaitable OscillateVignetteRealtimeAsync(VignetteMode mode)
    {
        m_IsVignetteActive = true;

        while (m_IsVignetteActive)
        {
            float pulse = (Mathf.Sin(Time.unscaledTime * m_CurrentPulseSpeed) + 1f) * 0.5f;
            float finalIntensity;

            if (mode == VignetteMode.Debuff)
            {
                finalIntensity = Mathf.Lerp(m_DebuffMinIntensity, m_CurrentMaxIntensity, pulse);
            }
            else
            {
                finalIntensity = pulse * m_CurrentMaxIntensity;
            }

            ApplyVignetteIntensity(finalIntensity);

            await Awaitable.NextFrameAsync();
        }
    }

    /// <summary>
    /// Interpola linearmente a intensidade da vinheta a partir do valor atual registrado até 0.
    /// </summary>
    private async Awaitable FadeOutVignetteAsync(float duration)
    {
        if (duration <= 0f)
        {
            ApplyVignetteIntensity(0f);
            return;
        }

        float startIntensity = m_LastVignetteIntensity;
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);
            float currentIntensity = Mathf.Lerp(startIntensity, 0f, t);

            ApplyVignetteIntensity(currentIntensity);

            await Awaitable.NextFrameAsync();
        }

        ApplyVignetteIntensity(0f);
    }

    private void SetMultipliers(VignetteMode mode)
    {
        if (mode == VignetteMode.Boost)
        {
            CurrentSpeedMultiplier = m_BoostSpeedMultiplier;
            CurrentJumpMultiplier = m_BoostJumpMultiplier;
            CurrentWallJumpMultiplier = m_BoostWallJumpMultiplier;
            CurrentDashMultiplier = m_BoostDashMultiplier;
            CurrentDoubleJumpMultiplier = m_BoostDoubleJumpMultiplier;
        }
        else if (mode == VignetteMode.Debuff)
        {
            CurrentSpeedMultiplier = m_DebuffSpeedMultiplier;
            CurrentJumpMultiplier = m_DebuffJumpMultiplier;
            CurrentWallJumpMultiplier = m_DebuffWallJumpMultiplier;
            CurrentDashMultiplier = m_DebuffDashMultiplier;
            CurrentDoubleJumpMultiplier = m_DebuffDoubleJumpMultiplier;
        }
    }

    private void ResetMultipliers()
    {
        CurrentSpeedMultiplier = 1.0f;
        CurrentJumpMultiplier = 1.0f;
        CurrentWallJumpMultiplier = 1.0f;
        CurrentDashMultiplier = 1.0f;
        CurrentDoubleJumpMultiplier = 1.0f;
    }

    private async Awaitable WaitForSecondsRealtimeAsync(float seconds)
    {
        float startTime = Time.unscaledTime;
        while (Time.unscaledTime - startTime < seconds)
        {
            await Awaitable.NextFrameAsync();
        }
    }

    private void ApplyVignetteIntensity(float intensity)
    {
        m_LastVignetteIntensity = intensity;

        if (LightManager.Singleton != null)
        {
            LightManager.Singleton.SetVignetteIntensity(intensity);
        }
    }

    public void AddBoostCharge(int amount = 1)
    {
        CurrentCharges = Mathf.Clamp(CurrentCharges + amount, 0, m_MaxBoostCharges);
    }
}