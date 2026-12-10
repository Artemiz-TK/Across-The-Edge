using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public class UIPlayerHealth : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private List<Image> m_LifeImage;

        [Header("Life Settings")]
        [SerializeField] private int m_LifeMax;
        
        private PlayerHealthController m_HealthController;

        private void Awake()
        {
            m_HealthController = FindFirstObjectByType<PlayerHealthController>();
            if (m_LifeImage == null)
            {
                Debug.LogError("UI LifeImage is NULL");
            }

            if (m_LifeMax > 0) return;

            Debug.LogError("UI LifeMax is less than or equal to 0");
            Debug.Log("Setting UI LifeMax to 5");
            m_LifeMax = 5;
        }

        private void OnEnable()
        {
            m_HealthController.OnHealthUpdated += UpdateHealthDisplay;
            m_HealthController.OnPlayerDied += HandlePlayerDied;
        }

        private void OnDisable()
        {
            m_HealthController.OnHealthUpdated -= UpdateHealthDisplay;
            m_HealthController.OnPlayerDied -= HandlePlayerDied;
        }

        private async Awaitable UpdateHealthDisplay(int life)
        {
            // FadeOutAsync is an extension method that fades out the CanvasGroup over time.
            // FadeInAsync is an extension method that fades in the CanvasGroup over time.
            await m_LifeImage[life].GetComponent<CanvasGroup>().FadeOutAsync(0.7f, TimeState.DeltaTime);
        }
        
        private async Awaitable HandlePlayerDied()
        {
            using var ct = new CancellationTokenSource();
            await Awaitable.WaitForSecondsAsync(0.8f, ct.Token);
            for (var i = 0; i < m_LifeMax; i++)
            {
                await m_LifeImage[i].GetComponent<CanvasGroup>().FadeInAsync(0.4f, TimeState.DeltaTime, 0);
            }
        }
    }
}
