using System;
using Gameplay.Camera;
using Unity.Cinemachine;
using UnityEngine;

public class CameraShakeManager : MonoBehaviour
{
    private static CameraShakeManager s_Instance;

    [Header("Camera Shake Settings")]
    [SerializeField] private CinemachineImpulseListener m_ImpulseListener;
    
    [Header("Default Shake Profile")]
    [SerializeField, Tooltip("Usado caso o ImpulseListener for null.")]
    private CameraShakeAsset m_DefaultShakeProfile;

    public static CameraShakeManager Singleton => s_Instance;

    private void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        s_Instance = this;
    }

    private void Start()
    {
        if (m_ImpulseListener) return;
        
        m_ImpulseListener = FindFirstObjectByType<CinemachineImpulseListener>();
    }

    /// <summary>
    /// Configura o tremor e gera o impulso dinamicamente com base no obstáculo que chamou.
    /// </summary>
    public void Shake(CinemachineImpulseSource source, CameraShakeAsset profile)
    {
        if (source == null || profile == null)
        {
            Debug.LogError(
                "Incapaz de gerar tremor: ImpulseSource ou perfil nulo."
            );

            return;
        }

        if (m_ImpulseListener == null)
        {
            Debug.LogError(
                "CameraShakeManager: ImpulseListener não foi atribuído.",
                this
            );

            return;
        }

        m_ImpulseListener.Gain = profile.Gain;
        m_ImpulseListener.Use2DDistance = profile.Use2DDistance;
        m_ImpulseListener.UseCameraSpace = profile.UseCameraSpace;

        source.DefaultVelocity = profile.DefaultVelocity;
        source.ImpulseDefinition.CustomImpulseShape = profile.ImpulseShape;
        source.ImpulseDefinition.ImpulseDuration = profile.ImpulseDuration;

        source.GenerateImpulse();
    }
}