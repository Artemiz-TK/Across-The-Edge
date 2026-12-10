using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Gameplay.Camera
{
    public class CameraZone : MonoBehaviour
    {
        [Header("Cinemachine Configurations")]
        [SerializeField] private CinemachineCamera m_ZoneCamera;
        [SerializeField] private CameraVerticalFraming m_VerticalFraming = CameraVerticalFraming.Centered;

        [Header("Zone Priority")]
        [SerializeField] private int m_Priority;
        
        private readonly HashSet<Collider2D> m_PlayerColliders = new();

        public int Priority => m_Priority;

        public CinemachineCamera ZoneCamera => m_ZoneCamera;
        public CameraVerticalFraming VerticalFraming => m_VerticalFraming;

        public Collider2D[] ZoneColliders { get; private set; }

        private void Awake()
        {
            ZoneColliders = GetComponents<Collider2D>();

            if (m_ZoneCamera != null)
            {
                m_ZoneCamera.enabled = false;

                // CORREÇÃO CRÍTICA DO SHAKE:
                // Garante que a câmera desta zona consiga escutar o Camera Shake do Cinemachine Impulses
                if (!m_ZoneCamera.TryGetComponent<CinemachineImpulseListener>(out _))
                {
                    m_ZoneCamera.gameObject.AddComponent<CinemachineImpulseListener>();
                }

                if (m_ZoneCamera.TryGetComponent<CinemachineConfiner2D>(out var confiner))
                {
                    if (TryGetComponent<PolygonCollider2D>(out var poly)) confiner.BoundingShape2D = poly;
                    else if (TryGetComponent<CompositeCollider2D>(out var comp)) confiner.BoundingShape2D = comp;
                }
            }
        }

        private void OnDisable()
        {
            if (m_PlayerColliders.Count > 0)
            {
                CameraManagerSystem.Singleton?.UnregisterZoneProximity(this);
                m_PlayerColliders.Clear();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponentInParent<FollowPointController>() == null)
                return;

            if (!m_PlayerColliders.Add(other))
                return;

            // Só registra na primeira entrada.
            if (m_PlayerColliders.Count == 1)
            {
                CameraManagerSystem.Singleton?.RegisterZoneProximity(this);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!m_PlayerColliders.Remove(other))
                return;

            // Só remove quando todos os colliders saírem.
            if (m_PlayerColliders.Count == 0)
            {
                CameraManagerSystem.Singleton?.UnregisterZoneProximity(this);
            }
        }


        public bool ContainsPoint(Vector2 point)
        {
            if (ZoneColliders == null)
                return false;

            foreach (Collider2D zoneCollider in ZoneColliders)
            {
                if (zoneCollider != null &&
                    zoneCollider.enabled &&
                    zoneCollider.OverlapPoint(point))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
