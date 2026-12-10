using System.Threading;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class PlayerInputController : MonoBehaviour, IMovementInputProvider, IJumpInputProvider, IDashInputProvider
{
    [Header("PlayerInput Reference Section")]
    [SerializeField] private PlayerInput m_Input;
    
    [Header("Movement Input Filtering")]
    [SerializeField, Range(0f, 0.9f)]
    private float m_StickDeadzone = 0.18f;

    [SerializeField, Range(0f, 1f)]
    private float m_MinimumMoveMagnitude = 0.20f;

    [SerializeField, Range(0f, 1f)]
    private float m_HorizontalInputThreshold = 0.25f;

    [SerializeField, Range(0f, 1f)]
    private float m_VerticalLookThreshold = 0.60f;

    [Header("Debugging")]
    [SerializeField] private bool m_DebugInput;

    private ButtonControl m_JumpButtonControl;

    private Vector2 m_MoveInput;

    private readonly List<Vector2Control> m_TrackedMoveControls = new(2);

    public Vector2 MoveInput => new(MoveInputX, MoveInputY);

    public float MoveInputMagnitude => m_MoveInput.magnitude;

    public float MoveInputX =>
        IsPressingHorizontal ? m_MoveInput.x : 0f;

    public float MoveInputY =>
        IsPressingHorizontal
            ? 0f
            : IsPressingVertical ? m_MoveInput.y : 0f;

    public bool IsPressingMove =>
        MoveInputMagnitude >= m_MinimumMoveMagnitude;

    public bool IsPressingHorizontal =>
        IsPressingMove &&
        Mathf.Abs(m_MoveInput.x) >= m_HorizontalInputThreshold;

    public bool IsPressingVertical =>
        !IsPressingHorizontal &&
        IsPressingMove &&
        Mathf.Abs(m_MoveInput.y) >= m_VerticalLookThreshold;

    public bool JumpReleased { get; private set; }
    public bool IsPressingJump { get; private set; }

    public bool IsPressingDash { get; set; }

    private float m_LastJumpPressedTime = -100f;

    private async Awaitable Awake()
    {
        m_Input = await GameManager.Singleton!.GetPlayerInputAsync();
    }
    
    private async Awaitable OnEnable()
    {
        using var cts = new CancellationTokenSource();
        while (m_Input == null)
        {
            await Awaitable.NextFrameAsync(cts.Token);
        }

        m_Input.actions["Move"].performed += OnMove;
        m_Input.actions["Move"].canceled  += OnMoveCancel;
        m_Input.actions["Jump"].performed += OnJump;
        m_Input.actions["Jump"].canceled  += OnJumpCancel;
        m_Input.actions["Dash"].performed += OnDash;
        m_Input.actions["Dash"].canceled  += OnDashCancel;
    }

    private void OnDisable()
    {
        if (m_Input == null) return;
        m_Input.actions["Move"].performed -= OnMove;
        m_Input.actions["Move"].canceled  -= OnMoveCancel;
        m_Input.actions["Jump"].performed -= OnJump;
        m_Input.actions["Jump"].canceled  -= OnJumpCancel;
        m_Input.actions["Dash"].performed -= OnDash;
        m_Input.actions["Dash"].canceled  -= OnDashCancel;
        
        m_TrackedMoveControls.Clear();

        m_MoveInput = Vector2.zero;

        m_JumpButtonControl = null;

        IsPressingJump = false;
        JumpReleased = false;
        IsPressingDash = false;
    }

    private void Update()
    {
        RefreshTrackedMoveControls();

        if (!IsPressingJump || m_JumpButtonControl == null)
            return;

        if (!m_JumpButtonControl.isPressed)
            ReleaseJumpInput();
    }

    private void OnMove(InputAction.CallbackContext ctx)
    {
        Vector2Control vectorControl = FindVector2Control(ctx.control);

        if (vectorControl != null)
        {
            // D-pad ou analógico.
            m_TrackedMoveControls.Add(vectorControl);

            RefreshTrackedMoveControls();
        }
        else
        {
            // Exemplo: WASD ou teclas direcionais.
            // Nesse caso, o valor vem do composite da Action.
            m_TrackedMoveControls.Clear();

            m_MoveInput = ApplyRadialDeadzone(
                ctx.ReadValue<Vector2>()
            );
        }

        if (!m_DebugInput || m_Input == null)
            return;

        Debug.Log(
            $"[INPUT MOVE]\n" +
            $"Move: {m_MoveInput}\n" +
            $"Control: {ctx.control?.path}\n" +
            $"Device: {ctx.control?.device?.displayName}\n" +
            $"Control Scheme: {m_Input.currentControlScheme}",
            this
        );
    }

    private void OnMoveCancel(InputAction.CallbackContext ctx)
    {
        Vector2 previousInput = m_MoveInput;

        // Consulta o controle físico antes de decidir
        // se devemos realmente zerar o movimento.
        RefreshTrackedMoveControls();

        if (m_TrackedMoveControls.Count == 0)
            m_MoveInput = Vector2.zero;

        if (m_DebugInput)
        {
            Debug.LogWarning(
                $"[MOVE CANCELLED]\n" +
                $"Control: {ctx.control?.path}\n" +
                $"Device: {ctx.control?.device?.displayName}\n" +
                $"Previous Input: {previousInput}\n" +
                $"Current Input: {m_MoveInput}\n" +
                $"Scheme: {m_Input?.currentControlScheme}\n" +
                $"Preserved: {m_MoveInput.sqrMagnitude > 0.0001f}",
                this
            );
        }
    }

    private void OnJump(InputAction.CallbackContext ctx)
    {
        m_LastJumpPressedTime = Time.time;

        m_JumpButtonControl = ctx.control as ButtonControl;

        IsPressingJump = true;
        JumpReleased = false;

        if (m_DebugInput)
        {
            Debug.Log(
                $"[INPUT JUMP PRESSED] " +
                $"Control: {ctx.control?.path} | " +
                $"Device: {ctx.control?.device?.displayName} | " +
                $"Scheme: {m_Input?.currentControlScheme}",
                this
            );
        }
    }

    private void OnJumpCancel(InputAction.CallbackContext ctx)
    {
        if (ctx.control is ButtonControl button)
            m_JumpButtonControl = button;

        bool physicalButtonPressed =
            m_JumpButtonControl != null &&
            m_JumpButtonControl.isPressed;

        if (m_DebugInput)
        {
            Debug.LogWarning(
                $"[INPUT JUMP CANCELLED] " +
                $"Control: {ctx.control?.path} | " +
                $"Physical Button Pressed: {physicalButtonPressed} | " +
                $"Device: {ctx.control?.device?.displayName} | " +
                $"Scheme: {m_Input?.currentControlScheme}",
                this
            );
        }

        // A Action foi cancelada, mas o botão continua pressionado.
        // Portanto, não consideramos isso uma soltura do pulo.
        if (physicalButtonPressed)
            return;

        ReleaseJumpInput();
    }

    private void OnDash(InputAction.CallbackContext ctx)
    {
        IsPressingDash = true;
    }

    private void OnDashCancel(InputAction.CallbackContext ctx)
    {
        IsPressingDash = false;

        if (m_DebugInput)
        {
            Debug.Log(
                $"[DASH CANCELLED]\n" +
                $"Control: {ctx.control?.path}\n" +
                $"Cached Move: {m_MoveInput}\n" +
                $"Move Input X: {MoveInputX:F2}\n" +
                $"Move Pressed: {IsPressingHorizontal}",
                this
            );
        }
    }

    private void ReleaseJumpInput()
    {
        IsPressingJump = false;
        JumpReleased = true;
        m_JumpButtonControl = null;
    }

    public bool WasJumpPressedThisFrame()
    {
        return (Time.time - m_LastJumpPressedTime) <= Time.fixedDeltaTime;
    }

    public float LastJumpPressedTime() => m_LastJumpPressedTime;

    public void ConsumeJumpBuffer()
    {
        m_LastJumpPressedTime = -100f;
    }
    
    private Vector2 ApplyRadialDeadzone(Vector2 input)
    {
        float magnitude = Mathf.Clamp01(input.magnitude);

        if (magnitude <= m_StickDeadzone)
            return Vector2.zero;

        float normalizedMagnitude = Mathf.InverseLerp(
            m_StickDeadzone,
            1f,
            magnitude
        );

        return input.normalized * normalizedMagnitude;
    }
    
    private static Vector2Control FindVector2Control(InputControl control)
    {
        // Procura o controle Vector2 na hierarquia física.
        // Ex.: dpad/left -> dpad.
        for (
            InputControl current = control;
            current != null;
            current = current.parent
        )
        {
            if (current is Vector2Control vectorControl)
                return vectorControl;
        }

        return null;
    }

    private void RefreshTrackedMoveControls()
    {
        // Nenhum controle físico rastreado:
        // preservamos a entrada de teclado, caso exista.
        if (m_TrackedMoveControls.Count == 0)
            return;

        Vector2 strongestInput = Vector2.zero;

        // Percorre de trás para frente para permitir RemoveAt.
        for (int i = m_TrackedMoveControls.Count - 1; i >= 0; i--)
        {
            Vector2Control control = m_TrackedMoveControls[i];

            // Remove referências inválidas ou dispositivos desconectados.
            if (control == null ||
                control.device == null ||
                !control.device.added)
            {
                m_TrackedMoveControls.RemoveAt(i);
                continue;
            }

            Vector2 input = ApplyRadialDeadzone(control.ReadValue());

            // O controle deixou de receber uma entrada válida.
            if (input.sqrMagnitude <= 0.0001f)
            {
                m_TrackedMoveControls.RemoveAt(i);
                continue;
            }

            // Conserva a entrada de maior magnitude.
            if (input.sqrMagnitude > strongestInput.sqrMagnitude)
                strongestInput = input;
        }

        m_MoveInput = strongestInput;
    }
}
