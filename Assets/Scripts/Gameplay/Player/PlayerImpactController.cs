using System;
using System.Threading;
using Interfaces.Gameplay;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerSafePlaceTracker))]
public class PlayerImpactController : MonoBehaviour, IInputLockProvider
{
    [Header("Knockback Forces")]
    [SerializeField] private float m_GroundKnockbackUpForce = 9f;
    [SerializeField] private float m_GroundKnockbackHorizontalForce = 7f;
    [SerializeField] private float m_CeilingKnockbackForce = 3f;

    [Header("Durations")]
    [SerializeField] private float m_KnockbackInputLockDuration = 0.22f;
    [SerializeField] private float m_InvincibilityDuration = 1.5f;

    [Header("Transition Settings")]
    [SerializeField] private float m_SafePlaceFadeDuration = 0.25f;
    [SerializeField] private float m_DeathFadeDuration = 0.75f;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer m_SpriteRenderer;
    [SerializeField] private float m_FlashInterval = 0.05f;

    private Rigidbody2D m_Body;
    private PlayerSafePlaceTracker m_SafePlaceTracker;
    private IHealable<PlayerHealthController> m_IHealable;
    private CancellationTokenSource m_Cts;

    private bool m_ImpactInputLocked;
    private bool m_LandingInputLocked;

    public bool AreInputsLocked
    {
        get => m_ImpactInputLocked || m_LandingInputLocked;
        set => m_ImpactInputLocked = value;
    }

    public void SetLandingInputLock(bool locked)
    {
        m_LandingInputLocked = locked;
    }

    public bool IsInvincible { get; private set; }

    private void Awake()
    {
        m_Body = GetComponent<Rigidbody2D>();
        m_SafePlaceTracker = GetComponent<PlayerSafePlaceTracker>();
        m_IHealable = GetComponent<IHealable<PlayerHealthController>>();
    }

    public void OnTakeImpact(ImpactType impactType, Vector2 hitDirection, bool isCeiling)
    {
        if (m_IHealable.IsPlayerDead && AreInputsLocked) return;

        m_Cts?.Cancel();
        m_Cts?.Dispose();
        m_Cts = new CancellationTokenSource();

        _ = ProcessImpactAsync(impactType, hitDirection, isCeiling, m_Cts.Token);
    }

    private async Awaitable ProcessImpactAsync(ImpactType impactType, Vector2 hitDirection, bool isCeiling, CancellationToken token)
    {
        try
        {
            AreInputsLocked = true;
            m_Body.linearVelocity = Vector2.zero;

            float lookDirection = hitDirection.x != 0 ? Mathf.Sign(hitDirection.x) : -Mathf.Sign(transform.localScale.x);

            Vector2 force = isCeiling
                ? new Vector2(lookDirection * m_CeilingKnockbackForce, -m_CeilingKnockbackForce * 0.5f)
                : new Vector2(lookDirection * m_GroundKnockbackHorizontalForce, m_GroundKnockbackUpForce);

            m_Body.linearVelocity = force;

            if (m_IHealable.IsPlayerDead)
            {
                await Awaitable.WaitForSecondsAsync(0.15f, token);

                m_Body.linearVelocity = Vector2.zero;
                m_Body.simulated = false;

                if (SceneTransition.Singleton != null)
                {
                    await SceneTransition.Singleton.PlayManualFadeCycleAsync(async () =>
                    {
                        ResetPlayerState(m_SafePlaceTracker.InitialSafePosition);
                        await Awaitable.NextFrameAsync(token);
                    }, CancellationToken.None, m_DeathFadeDuration);
                }
                else
                {
                    ResetPlayerState(m_SafePlaceTracker.InitialSafePosition);
                }
                return;
            }

            float flashTime = impactType == ImpactType.HazardReset
                ? (m_SafePlaceFadeDuration * 2) + 0.5f + m_InvincibilityDuration
                : m_InvincibilityDuration;

            Awaitable flashTask = FlashSpriteAsync(flashTime, token);

            if (impactType == ImpactType.Standard)
            {
                float timer = 0f;
                while (timer < m_KnockbackInputLockDuration)
                {
                    token.ThrowIfCancellationRequested();
                    m_Body.linearVelocity = new Vector2(lookDirection * m_GroundKnockbackHorizontalForce, m_Body.linearVelocity.y);
                    await Awaitable.NextFrameAsync(token);
                    timer += Time.deltaTime;
                }
            }
            else if (impactType == ImpactType.HazardReset)
            {
                await Awaitable.WaitForSecondsAsync(0.12f, token);

                m_Body.linearVelocity = Vector2.zero;
                m_Body.simulated = false;

                if (SceneTransition.Singleton != null)
                {
                    await SceneTransition.Singleton.PlayManualFadeCycleAsync(async () =>
                    {
                        transform.position = m_SafePlaceTracker.LastSafePosition;
                        m_Body.linearVelocity = Vector2.zero;
                        await Awaitable.NextFrameAsync(token);
                        m_Body.simulated = true;
                    }, token, m_SafePlaceFadeDuration);
                }
                else
                {
                    transform.position = m_SafePlaceTracker.LastSafePosition;
                    m_Body.simulated = true;
                }

                await flashTask;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Debug.LogException(e); }
        finally
        {
            if (!m_IHealable.IsPlayerDead)
            {
                AreInputsLocked = false;
            }
        }
    }

    private void ResetPlayerState(Vector2 position)
    {
        transform.position = position;
        m_Body.linearVelocity = Vector2.zero;
        m_IHealable.IsPlayerDead = false;
        m_IHealable.CurrentHealth = m_IHealable.MaxHealth;
        m_SafePlaceTracker.ResetSafePositionToInitial();
        m_Body.simulated = true;
    }

    private async Awaitable FlashSpriteAsync(float duration, CancellationToken token)
    {
        IsInvincible = true;

        if (m_SpriteRenderer == null)
        {
            await Awaitable.WaitForSecondsAsync(duration, token);
            IsInvincible = false;
            return;
        }

        float elapsed = 0f;
        bool isVisible = true;

        try
        {
            while (elapsed < duration)
            {
                token.ThrowIfCancellationRequested();

                isVisible = !isVisible;
                m_SpriteRenderer.enabled = isVisible;

                await Awaitable.WaitForSecondsAsync(m_FlashInterval, token);
                elapsed += m_FlashInterval;
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (m_SpriteRenderer != null)
            {
                m_SpriteRenderer.enabled = true;
            }
            IsInvincible = false;
        }
    }

    private void OnDestroy()
    {
        m_Cts?.Cancel();
        m_Cts?.Dispose();
    }
}
