using AcrossTheEdge.Callback;
using TMPro;
using UnityEngine;

namespace AcrossTheEdge.Managers
{
    public class UIManager : MonoBehaviour
    {
        [SerializeField] private TMP_Text m_CoinText;
        [SerializeField] private TMP_Text m_ConfirmText;

        private void OnEnable()
        {
            CallbackTrigger.OnLoadCoinUI        += UpdateCoinText;
            CallbackTrigger.OnShowUIConfirmText += ShowConfirmText;
            CallbackTrigger.OnHideUIConfirmText += HideConfirmText;

            // Sincroniza a interface mesmo se a contagem já tiver sido carregada.
            if (QuantityManager.Singleton != null)
                UpdateCoinText(QuantityManager.Singleton.Coin);
        }

        private void OnDisable()
        {
            CallbackTrigger.OnLoadCoinUI        -= UpdateCoinText;
            CallbackTrigger.OnShowUIConfirmText -= ShowConfirmText;
            CallbackTrigger.OnHideUIConfirmText -= HideConfirmText;
        }

        private void UpdateCoinText(int coin)
        {
            m_CoinText.SetText(coin.ToString());
        }

        private void ShowConfirmText(string letter)
        {
            m_ConfirmText.SetText($"Aperte a tecla {letter} para continuar");
        }

        private void HideConfirmText()
        {
            m_ConfirmText.SetText(string.Empty);
        }
    }
}
