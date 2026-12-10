using System;
using AcrossTheEdge.Callback;
using UnityEngine;

public class PlayerHealthController : MonoBehaviour, IHealable<PlayerHealthController>
{
    [SerializeField] private int m_MaxHealth;
    [SerializeField] private int m_CurrentHealth;

    // PlayerHealthController
    [Header("Invincibility")]
    [SerializeField, Min(0f)]
    private float m_InvincibilityDuration = 0.75f;

    private float m_InvincibleUntil;

    public int MaxHealth { get; private set; } = 5;

    public int CurrentHealth
    {
        get => m_CurrentHealth;
        set => m_CurrentHealth = value;
    }

    public int MinHealth => 0;

    public float InvincibilityDuration => m_InvincibilityDuration;
    public bool IsInvincible => Time.time < m_InvincibleUntil;

    public bool IsPlayerDead { get; set; }

    public Func<int, Awaitable> OnHealthUpdated;
    public Action<float> OnMaxHealthUpdated;
    public Func<Awaitable> OnPlayerDied;

    public void GrantInvincibility() => m_InvincibleUntil = Time.time + m_InvincibilityDuration;

    private void Start()
    {
        m_MaxHealth = MaxHealth;
        m_CurrentHealth = MaxHealth;
    }

    private void OnEnable()
    {
        OnPlayerDied += HandlePlayerDie;
    }

    private void OnDisable()
    {
        OnPlayerDied -= HandlePlayerDie;
    }

    public async Awaitable ApplyHealth(int health)
    {
        if (CurrentHealth < MaxHealth)
        {
            CurrentHealth++;
            await OnHealthUpdated?.Invoke(CurrentHealth)!;
        }
    }

    private async Awaitable HandlePlayerDie()
    {
        IsPlayerDead = true;

        await CallbackTrigger.NotifyPlayerDied();
    }

    private void UpdateHealthAfterIncursion()
    {
        MaxHealth++;
        OnMaxHealthUpdated?.Invoke(MaxHealth);
    }
}
