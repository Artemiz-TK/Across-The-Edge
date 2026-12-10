using UnityEngine;

public interface IHealable<T>
{
    int MaxHealth { get; }
    int CurrentHealth { get; set; }
    int MinHealth { get; }

    bool IsPlayerDead { get; set; }

    Awaitable ApplyHealth(int health);
}