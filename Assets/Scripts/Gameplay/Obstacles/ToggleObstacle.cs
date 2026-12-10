using UnityEngine;

public class ToggleObstacle : Obstacle
{
    [Header("Toggle Timings")]
    [SerializeField] private float m_ActiveDuration = 2f;
    [SerializeField] private float m_InactiveDuration = 1.5f;

    private Collider2D m_ObstacleCollider;
    private SpriteRenderer m_SpriteRenderer;
    private float m_Timer;
    private bool m_IsActive = true;

    protected override void Awake()
    {
        base.Awake();
        m_ObstacleCollider = GetComponent<Collider2D>();
        m_SpriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        m_Timer += Time.deltaTime;

        if (m_IsActive && m_Timer >= m_ActiveDuration)
        {
            SetObstacleState(false);
        }
        else if (!m_IsActive && m_Timer >= m_InactiveDuration)
        {
            SetObstacleState(true);
        }
    }

    private void SetObstacleState(bool active)
    {
        m_IsActive = active;
        m_Timer = 0f;

        if (m_ObstacleCollider != null) m_ObstacleCollider.enabled = active;
        if (m_SpriteRenderer != null) m_SpriteRenderer.color = active ? Color.white : new Color(1f, 1f, 1f, 0.3f);
    }
}