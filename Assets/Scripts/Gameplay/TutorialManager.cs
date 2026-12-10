using System.Threading;
using AcrossTheEdge.Callback;
using UnityEngine;
using UnityEngine.InputSystem;

public class TutorialManager : MonoBehaviour
{
    private static TutorialManager s_Instance;
    public static TutorialManager Singleton => s_Instance;
    
    [Header("PlayerInput Section")]
    [SerializeField] private PlayerInput m_Input;

    [Header("Player Settings")]
    [SerializeField] private PlayerImpactController m_InputsController;

    private float m_StartDelay = 1f;
    
    public bool IsPressingAnyKey { get; private set; }

    private void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_Instance = this;
    }
    
    private async Awaitable Start()
    {
        m_Input = await GameManager.Singleton!.GetPlayerInputAsync();
        using var cts = new CancellationTokenSource();
        await Awaitable.WaitForSecondsAsync(m_StartDelay, cts.Token);
        _ = CallbackTrigger.MovementTutorialRequest(m_Input!.currentControlScheme);
    }

    private void Update()
    {
        IsPressingAnyKey = Keyboard.current.anyKey.isPressed;
    }
}
