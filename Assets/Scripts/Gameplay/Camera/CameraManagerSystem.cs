using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gameplay.Camera
{
    public class CameraManagerSystem : MonoBehaviour
    {
        private static CameraManagerSystem s_Instance;
        public static CameraManagerSystem Singleton => s_Instance;

        [Header("Predictive Settings")]
        [Tooltip("O quanto o sensor lê à frente com base na velocidade de queda do jogador")]
        [SerializeField] private float m_VerticalLeadFactor = 0.35f;
        [SerializeField] private float m_MaxVerticalOffset = 4.0f;

        private CameraZone m_CurrentActiveZone;
        private FollowPointController m_PlayerFollowPoint;
        private Rigidbody2D m_PlayerRigidbody;

        // OTIMIZAÇÃO: Lista restrita apenas às zonas que o player está tocando no momento
        private readonly List<CameraZone> m_NearbyZones = new();

        private float p_VerticalLeadFactor => m_VerticalLeadFactor;
        private float p_MaxVerticalOffset => m_MaxVerticalOffset;

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A GUI e outras cenas aditivas não devem reinicializar
            // o sistema de câmeras da fase atual.
            if (mode != LoadSceneMode.Single)
                return;

            m_CurrentActiveZone = null;
            m_NearbyZones.Clear();

            m_PlayerFollowPoint =
                FindFirstObjectByType<FollowPointController>();

            m_PlayerRigidbody =
                m_PlayerFollowPoint != null
                    ? m_PlayerFollowPoint.GetComponent<Rigidbody2D>()
                    : null;
        }

        public void RegisterZoneProximity(CameraZone zone)
        {
            if (!m_NearbyZones.Contains(zone)) m_NearbyZones.Add(zone);
        }

        public void UnregisterZoneProximity(CameraZone zone)
        {
            if (m_NearbyZones.Contains(zone)) m_NearbyZones.Remove(zone);
        }

        private void Update()
        {
            // Se houver 50 câmeras no mapa, mas o player só toca em 1 ou 2, o laço roda apenas 1 ou 2 vezes. Gargalo ZERO.
            if (m_PlayerFollowPoint == null || m_NearbyZones.Count == 0) return;

            EvaluateBestCameraZone();
        }

        private void EvaluateBestCameraZone()
        {
            Vector2 playerPos = m_PlayerFollowPoint.transform.position;

            // Enquanto o jogador continuar dentro da zona atual,
            // não permitimos alternâncias entre zonas de mesma prioridade.
            if (m_CurrentActiveZone != null &&
                m_CurrentActiveZone.ContainsPoint(playerPos))
            {
                CameraZone overrideZone = FindBestCameraZone(
                    playerPos,
                    m_CurrentActiveZone.Priority
                );

                if (overrideZone != null &&
                    overrideZone != m_CurrentActiveZone)
                {
                    SetActiveZone(overrideZone);
                }

                return;
            }

            // O jogador saiu da zona atual.
            CameraZone bestZone = FindBestCameraZone(playerPos);

            if (bestZone != null && bestZone != m_CurrentActiveZone)
            {
                SetActiveZone(bestZone);
            }
        }

        private CameraZone FindBestCameraZone(
            Vector2 playerPos,
            int minimumPriority = int.MinValue)
        {
            CameraZone bestZone = null;

            int bestPriority = int.MinValue;
            float bestDistance = float.MaxValue;

            foreach (CameraZone zone in m_NearbyZones)
            {
                if (zone == null || !zone.ContainsPoint(playerPos))
                    continue;

                if (zone.Priority <= minimumPriority)
                    continue;

                // Considera o centro dos colliders que realmente contêm o jogador.
                float distance = GetDistanceToZoneCenter(zone, playerPos);

                bool hasHigherPriority = zone.Priority > bestPriority;

                bool hasEqualPriorityButCloser =
                    zone.Priority == bestPriority &&
                    distance < bestDistance;

                if (hasHigherPriority || hasEqualPriorityButCloser)
                {
                    bestZone = zone;
                    bestPriority = zone.Priority;
                    bestDistance = distance;
                }
            }

            return bestZone;
        }

        private float GetDistanceToZoneCenter(
            CameraZone zone,
            Vector2 playerPos)
        {
            float closestDistance = float.MaxValue;

            foreach (Collider2D zoneCollider in zone.ZoneColliders)
            {
                if (zoneCollider == null ||
                    !zoneCollider.enabled ||
                    !zoneCollider.OverlapPoint(playerPos))
                {
                    continue;
                }

                float distance =
                    ((Vector2)zoneCollider.bounds.center - playerPos).sqrMagnitude;

                if (distance < closestDistance)
                    closestDistance = distance;
            }

            return closestDistance;
        }

        private void SetActiveZone(CameraZone targetZone)
        {
            if (m_CurrentActiveZone != null && m_CurrentActiveZone.ZoneCamera != null)
            {
                m_CurrentActiveZone.ZoneCamera.enabled = false;
            }

            m_CurrentActiveZone = targetZone;

            if (m_CurrentActiveZone.ZoneCamera != null && m_PlayerFollowPoint != null)
            {
                m_CurrentActiveZone.ZoneCamera.Follow = m_PlayerFollowPoint.FollowPointTransform;
                m_CurrentActiveZone.ZoneCamera.enabled = true;
                m_PlayerFollowPoint.SetZoneVerticalFraming(m_CurrentActiveZone.VerticalFraming);
            }
        }
        
        public CinemachineCamera GetCurrentCinemachineCamera()
        {
            return m_CurrentActiveZone != null ? m_CurrentActiveZone.ZoneCamera : null;
        }
    }
}
