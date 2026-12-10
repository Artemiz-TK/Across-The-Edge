
using System.Collections.Generic;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Callback;
using AcrossTheEdge.Managers;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CoinController : MonoBehaviour
{
    private static readonly HashSet<CoinController> s_RegisteredCoins = new();

    [Header("Persistence")]
    [SerializeField] private string m_CoinId;

    private Vector3 m_StartPosition;
    private string m_SceneName;

    private bool m_IsCollected;

    private void Awake()
    {
        m_StartPosition = transform.position;
        m_SceneName = gameObject.scene.name;

        s_RegisteredCoins.Add(this);
    }

    private void Start()
    {
        if (string.IsNullOrWhiteSpace(m_CoinId))
        {
            Debug.LogError(
                "CoinController: configure um ID único para esta moeda.",
                this
            );

            return;
        }

        SaveSystem saveSystem = SaveSystem.Singleton;

        // Se a moeda já foi coletada anteriormente, permanece desativada.
        if (saveSystem != null &&
            saveSystem.HasCollectedCoin(m_SceneName, m_CoinId))
        {
            m_IsCollected = true;
            gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (m_IsCollected)
            return;

        float yOffset = Mathf.Sin(Time.time * 6f) * 0.1f + 0.5f;

        transform.position = new Vector3(
            m_StartPosition.x,
            m_StartPosition.y + yOffset,
            m_StartPosition.z
        );
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") || m_IsCollected)
            return;

        if (string.IsNullOrWhiteSpace(m_CoinId))
            return;

        SaveSystem saveSystem = SaveSystem.Singleton;

        // Proteção contra coleta duplicada.
        if (saveSystem != null &&
            saveSystem.HasCollectedCoin(m_SceneName, m_CoinId))
        {
            m_IsCollected = true;
            gameObject.SetActive(false);
            return;
        }

        // Registra a moeda antes de desativá-la.
        if (saveSystem != null && saveSystem.HasSave)
        {
            bool saved = saveSystem.RegisterCollectedCoin(
                m_SceneName,
                m_CoinId
            );

            if (!saved)
            {
                Debug.LogWarning(
                    $"CoinController: não foi possível persistir " +
                    $"a moeda '{m_CoinId}'.",
                    this
                );
            }
        }

        m_IsCollected = true;
        gameObject.SetActive(false);

        AudioManager.Singleton?.Play(
            AudioCue.CoinCollect,
            transform.position
        );

        CallbackTrigger.PlayerCollectedCoin();
    }

    // ==================================================
    // COIN RESTORATION
    // ==================================================

    public static async Awaitable RestoreAllCoins(float delayToRestore = 1.2f)
    {
        await Awaitable.WaitForSecondsAsync(delayToRestore);

        foreach (CoinController coin in s_RegisteredCoins)
        {
            if (coin != null)
                coin.Restore();
        }
    }

    private void Restore()
    {
        m_IsCollected = false;

        transform.position = m_StartPosition;
        gameObject.SetActive(true);
    }

    private void OnDestroy()
    {
        s_RegisteredCoins.Remove(this);
    }
}
