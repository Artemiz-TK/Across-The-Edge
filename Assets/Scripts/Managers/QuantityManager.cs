
using System;
using AcrossTheEdge.Callback;
using UnityEngine;

namespace AcrossTheEdge.Managers
{
    public class QuantityManager : MonoBehaviour
    {
        private static QuantityManager s_Instance;

        private int m_Coin;

        public static QuantityManager Singleton => s_Instance;
        public int Coin => m_Coin;

        public event Action<int> OnCoinCountChanged;

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
        }

        private void OnEnable()
        {
            CallbackTrigger.OnPlayerCollectedCoin += CollectHandle;
            CallbackTrigger.OnPlayerDied += HandlePlayerDeath;
        }

        private void OnDisable()
        {
            CallbackTrigger.OnPlayerCollectedCoin -= CollectHandle;
            CallbackTrigger.OnPlayerDied -= HandlePlayerDeath;
        }

        private void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        private void Start()
        {
            RestoreCoinCountFromSave();
        }

        // ==================================================
        // COIN COLLECTION
        // ==================================================

        private void CollectHandle()
        {
            m_Coin++;

            PublishCoinCount();
        }

        private void PublishCoinCount()
        {
            CallbackTrigger.LoadCoinUI(m_Coin);
            OnCoinCountChanged?.Invoke(m_Coin);
        }

        // ==================================================
        // SAVE RESTORATION
        // ==================================================

        private void RestoreCoinCountFromSave()
        {
            SaveSystem saveSystem = SaveSystem.Singleton;

            if (saveSystem != null && saveSystem.HasSave)
            {
                string sceneName = gameObject.scene.name;

                m_Coin = saveSystem.GetCollectedCoinCount(sceneName);
            }
            else
            {
                m_Coin = 0;
            }

            PublishCoinCount();
        }

        // ==================================================
        // PLAYER DEATH
        // ==================================================

        private async Awaitable HandlePlayerDeath()
        {
            // Remove do save todas as moedas da fase atual.
            SaveSystem.Singleton?.ClearCollectedCoinsForScene(
                gameObject.scene.name
            );

            ResetCoins();

            await CoinController.RestoreAllCoins();
        }

        private void ResetCoins()
        {
            m_Coin = 0;

            PublishCoinCount();
        }
    }
}
