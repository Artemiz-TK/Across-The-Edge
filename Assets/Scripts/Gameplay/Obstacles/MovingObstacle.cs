using UnityEngine;

public class MovingObstacle : Obstacle
{
    [Header("Movement Settings")]
    [SerializeField] private Transform m_PointA;
    [SerializeField] private Transform m_PointB;
    [SerializeField] private float m_Speed = 3f;

    private Vector3 m_TargetPosition;

    private void Start()
    {
        if (m_PointA != null && m_PointB != null)
        {
            m_TargetPosition = m_PointB.position;
        }
    }

    private void Update()
    {
        if (m_PointA == null || m_PointB == null) return;

        transform.position = Vector3.MoveTowards(transform.position, m_TargetPosition, m_Speed * Time.deltaTime);

        if (Vector3.Distance(transform.position, m_TargetPosition) < 0.05f)
        {
            m_TargetPosition = m_TargetPosition == m_PointA.position ? m_PointB.position : m_PointA.position;
        }
    }
}