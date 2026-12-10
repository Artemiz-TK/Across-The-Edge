using System.Collections.Generic;
using UnityEngine;

public class UITutorialManager : MonoBehaviour
{
    [Header("UI References Settings")]
    [SerializeField] private GameObject m_LifePanel;
    [SerializeField] private GameObject m_CoinText;

    private void OnEnable()
    {
        if (GameManager.Singleton != null)
        {
            GameManager.Singleton.OnGUIPlusTutorialElementsRequested += HandleTutorialElementsRequested;
        }
    }

    private void OnDisable()
    {
        if (GameManager.Singleton != null)
        {
            GameManager.Singleton.OnGUIPlusTutorialElementsRequested -= HandleTutorialElementsRequested;
        }
    }

    private List<GameObject> HandleTutorialElementsRequested() => new List<GameObject> { m_LifePanel, m_CoinText };
}
