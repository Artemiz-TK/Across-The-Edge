using System.Collections.Generic;
using AcrossTheEdge.Audio;
using AcrossTheEdge.Managers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MenuCursorManager : MonoBehaviour, IPointerDownHandler
{
    [Header("Hover Input")]
    [SerializeField, Min(0f)]
    private float m_MouseMoveThreshold = 1.5f;

    [SerializeField, Min(1)]
    private int m_NavigationHoverWindowFrames = 3;

    private Vector2 m_LastMousePosition;
    private bool m_HasMousePosition;

    private bool m_WasInGameplay;

    private int m_InputWarmupFrames;
    private int m_NavigationHoverFramesRemaining;

    private GameObject m_NavigationOrigin;
    
    private bool m_IsUsingMouse;

    private GameObject m_LastSelectedObject;
    private GameObject m_LastHoveredObject;

    private PointerEventData m_PointerEventData;

    private readonly List<RaycastResult> m_RaycastResults = new();

    private int m_LastClickSoundFrame = -1;

    private bool m_HasUserInteracted;

    private bool IsGameplay =>
        GameManager.Singleton != null &&
        GameManager.Singleton.IsInGameplay;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;

        ResetHoverState();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResetHoverState();
    }

    private void ResetHoverState()
    {
        m_HasUserInteracted = false;
        m_IsUsingMouse = false;

        m_NavigationHoverFramesRemaining = 0;
        m_NavigationOrigin = null;

        m_LastSelectedObject =
            EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject
                : null;

        m_LastHoveredObject = null;

        m_WasInGameplay =
            GameManager.Singleton != null &&
            GameManager.Singleton.IsInGameplay;

        m_InputWarmupFrames = 2;

        CaptureMousePosition();
    }

    private void CaptureMousePosition()
    {
        if (Mouse.current == null)
        {
            m_HasMousePosition = false;
            return;
        }

        m_LastMousePosition = Mouse.current.position.ReadValue();
        m_HasMousePosition = true;
    }

    private bool HasMouseMoved()
    {
        if (Mouse.current == null)
            return false;

        Vector2 currentPosition =
            Mouse.current.position.ReadValue();

        if (!m_HasMousePosition)
        {
            m_LastMousePosition = currentPosition;
            m_HasMousePosition = true;
            return false;
        }

        float thresholdSquared =
            m_MouseMoveThreshold * m_MouseMoveThreshold;

        bool moved =
            (currentPosition - m_LastMousePosition).sqrMagnitude >
            thresholdSquared;

        m_LastMousePosition = currentPosition;

        return moved;
    }

    private void Update()
    {
        if (EventSystem.current == null)
            return;

        bool isGameplay =
            GameManager.Singleton != null &&
            GameManager.Singleton.IsInGameplay;

        // Durante gameplay, apenas acompanha o estado do mouse.
        // Nenhum hover é processado.
        if (isGameplay)
        {
            m_WasInGameplay = true;

            CaptureMousePosition();
            SynchronizeSelectionWithoutAudio();

            return;
        }

        // Acabamos de abrir uma interface depois do gameplay.
        // Isso evita que o cursor reaparecendo seja interpretado
        // como uma movimentação real do jogador.
        if (m_WasInGameplay)
        {
            m_WasInGameplay = false;

            m_InputWarmupFrames = 3;
            m_NavigationHoverFramesRemaining = 0;

            CaptureMousePosition();
            SynchronizeSelectionWithoutAudio();

            return;
        }

        // Ignora a inicialização da interface.
        if (m_InputWarmupFrames > 0)
        {
            m_InputWarmupFrames--;

            CaptureMousePosition();
            SynchronizeSelectionWithoutAudio();

            return;
        }

        // Nenhuma navegação sonora durante transições.
        if (PanelTransition.IsAnyTransitioning)
        {
            m_NavigationHoverFramesRemaining = 0;

            CaptureMousePosition();
            SynchronizeSelectionWithoutAudio();

            return;
        }

        bool mouseMoved = HasMouseMoved();

        // O mouse só é processado quando realmente se movimenta.
        if (mouseMoved)
        {
            m_HasUserInteracted = true;
            UnlockCursor();

            UpdateSelectionOnHover();

            return;
        }

        // Sem movimento, não procura novos botões sob o cursor.
        if (m_IsUsingMouse)
            return;

        // Teclado/controle: só reproduz áudio se houver uma
        // navegação recente associada à mudança de seleção.
        UpdateNavigationSelection();
    }

    // ==================================================
    // INPUT SYSTEM
    // ==================================================

    public void OnNavigate(InputAction.CallbackContext context)
    {
        if (!context.performed)
            return;

        if (m_InputWarmupFrames > 0)
            return;

        if (PanelTransition.IsAnyTransitioning)
            return;

        // O mouse será acompanhado por HasMouseMoved().
        // Não precisamos tocar hover neste callback.
        if (IsInputFromMouse(context))
        {
            UnlockCursor();
            return;
        }

        m_HasUserInteracted = true;

        // Guarda a seleção anterior para verificar se a mudança
        // realmente aconteceu depois desta entrada.
        m_NavigationOrigin =
            m_LastSelectedObject != null
                ? m_LastSelectedObject
                : EventSystem.current?.currentSelectedGameObject;

        m_NavigationHoverFramesRemaining =
            m_NavigationHoverWindowFrames;

        m_IsUsingMouse = false;
        m_LastHoveredObject = null;

        LockCursor(true);
    }

    public void OnClick(InputAction.CallbackContext context)
    {
        if (IsGameplay)
            return;

        if (!context.performed)
            return;

        if (PanelTransition.IsAnyTransitioning)
            return;

        m_HasUserInteracted = true;

        if (IsInputFromMouse(context))
        {
            Button button = GetInteractableButtonUnderMouse();

            if (!IsValidButton(button))
            {
                UnlockCursor();
                return;
            }

            UnlockCursor();
            PlayClickSoundOnce(button);

            return;
        }

        if (GetSelectedSelectable() is not Button selectedButton)
            return;

        if (!IsValidButton(selectedButton))
            return;

        LockCursor(true);
        PlayClickSoundOnce(selectedButton);
    }

    // ==================================================
    // POINTER
    // ==================================================

    public void OnPointerDown(PointerEventData eventData)
    {
        // Nenhum evento de interface deve ser processado durante Gameplay.
        if (IsGameplay)
        {
            eventData.Use();
            return;
        }

        if (PanelTransition.IsAnyTransitioning)
        {
            eventData.Use();
            return;
        }

        if (!m_IsUsingMouse)
        {
            if (eventData.pointerId == -1 || eventData.pointerId == -2)
            {
                m_IsUsingMouse = true;
                return;
            }

            TriggerSelectedButton();

            eventData.Use();
            return;
        }

        Selectable selectable =
            eventData.pointerCurrentRaycast.gameObject != null
                ? eventData.pointerCurrentRaycast.gameObject
                    .GetComponentInParent<Selectable>()
                : null;

        if (selectable == null || !IsValidSelectable(selectable))
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }
    }

    // ==================================================
    // VALIDATION
    // ==================================================
    
    private bool IsValidButton(Button button)
    {
        return button &&
               button.isActiveAndEnabled &&
               button.interactable &&
               button.gameObject.activeInHierarchy;
    }

    // ==================================================
    // NAVIGATION SELECTION
    // ==================================================

    private void UpdateNavigationSelection()
    {
        EventSystem eventSystem = EventSystem.current;

        if (eventSystem == null)
            return;

        GameObject selectedObject =
            eventSystem.currentSelectedGameObject;

        if (selectedObject == null)
        {
            if (IsValidSelectable(m_LastSelectedObject))
            {
                eventSystem.SetSelectedGameObject(
                    m_LastSelectedObject
                );
            }

            if (m_NavigationHoverFramesRemaining > 0)
                m_NavigationHoverFramesRemaining--;

            return;
        }

        Selectable selectable =
            selectedObject.GetComponentInParent<Selectable>();

        if (!IsValidSelectable(selectable))
        {
            m_LastSelectedObject = selectedObject;
            m_NavigationHoverFramesRemaining = 0;
            return;
        }

        GameObject currentObject = selectable.gameObject;

        if (currentObject != m_LastSelectedObject)
        {
            bool changedThroughNavigation =
                m_HasUserInteracted &&
                m_NavigationHoverFramesRemaining > 0 &&
                currentObject != m_NavigationOrigin;

            m_LastSelectedObject = currentObject;

            if (changedThroughNavigation)
            {
                if (selectable is Button button)
                    PlayHoverSound(button);

                m_NavigationHoverFramesRemaining = 0;
            }
        }

        if (m_NavigationHoverFramesRemaining > 0)
            m_NavigationHoverFramesRemaining--;
    }

    // ==================================================
    // MOUSE HOVER
    // ==================================================

    private void UpdateSelectionOnHover()
    {
        EventSystem eventSystem = EventSystem.current;

        if (eventSystem == null || Mouse.current == null)
            return;

        if (!m_HasUserInteracted || PanelTransition.IsAnyTransitioning)
            return;

        Selectable selectable =
            GetInteractableSelectableUnderMouse();

        if (selectable == null)
        {
            m_LastHoveredObject = null;
            return;
        }

        GameObject hoveredObject = selectable.gameObject;

        if (hoveredObject != m_LastHoveredObject)
        {
            m_LastHoveredObject = hoveredObject;

            if (selectable is Button button)
                PlayHoverSound(button);
        }

        if (eventSystem.currentSelectedGameObject != hoveredObject)
        {
            eventSystem.SetSelectedGameObject(hoveredObject);
        }
    }
    
    private void SynchronizeSelectionWithoutAudio()
    {
        if (EventSystem.current == null)
            return;

        Selectable selected = GetSelectedSelectable();

        m_LastSelectedObject =
            selected != null
                ? selected.gameObject
                : EventSystem.current.currentSelectedGameObject;

        Selectable hovered = GetInteractableSelectableUnderMouse();

        m_LastHoveredObject =
            hovered != null
                ? hovered.gameObject
                : null;
    }

    private Selectable GetInteractableSelectableUnderMouse()
    {
        if (EventSystem.current == null || Mouse.current == null)
            return null;

        m_PointerEventData ??= new PointerEventData(EventSystem.current);

        m_PointerEventData.position =
            Mouse.current.position.ReadValue();

        m_RaycastResults.Clear();

        EventSystem.current.RaycastAll(
            m_PointerEventData,
            m_RaycastResults
        );

        foreach (RaycastResult result in m_RaycastResults)
        {
            Selectable selectable =
                result.gameObject.GetComponentInParent<Selectable>();

            if (IsValidSelectable(selectable))
                return selectable;
        }

        return null;
    }

    private Button GetInteractableButtonUnderMouse()
    {
        if (EventSystem.current == null || Mouse.current == null)
            return null;

        m_PointerEventData ??=
            new PointerEventData(EventSystem.current);

        m_PointerEventData.position =
            Mouse.current.position.ReadValue();

        m_RaycastResults.Clear();

        EventSystem.current.RaycastAll(
            m_PointerEventData,
            m_RaycastResults
        );

        foreach (RaycastResult result in m_RaycastResults)
        {
            Button button =
                result.gameObject.GetComponentInParent<Button>();

            if (IsValidButton(button))
                return button;
        }

        return null;
    }

    // ==================================================
    // VALIDATION
    // ==================================================

    private Selectable GetSelectedSelectable()
    {
        if (EventSystem.current == null)
            return null;

        GameObject selected =
            EventSystem.current.currentSelectedGameObject;

        if (selected == null)
            return null;

        Selectable selectable =
            selected.GetComponentInParent<Selectable>();

        return IsValidSelectable(selectable)
            ? selectable
            : null;
    }

    private bool IsValidSelectable(GameObject target)
    {
        if (target == null)
            return false;

        Selectable selectable =
            target.GetComponentInParent<Selectable>();

        return IsValidSelectable(selectable);
    }

    private bool IsValidSelectable(Selectable selectable)
    {
        return selectable != null &&
               selectable.isActiveAndEnabled &&
               selectable.interactable &&
               selectable.gameObject.activeInHierarchy;
    }

    private bool IsInputFromMouse(InputAction.CallbackContext context)
    {
        if (context.control == null)
            return false;

        string deviceName =
            context.control.device.name.ToLowerInvariant();

        return deviceName.Contains("mouse") ||
               deviceName.Contains("touchpad") ||
               deviceName.Contains("pointer");
    }

    // ==================================================
    // AUDIO
    // ==================================================

    private void PlayHoverSound(Button button)
    {
        if (!IsValidButton(button))
            return;

        if (!m_HasUserInteracted || m_InputWarmupFrames > 0)
            return;

        if (PanelTransition.IsAnyTransitioning)
            return;

        if (GameManager.Singleton != null &&
            GameManager.Singleton.IsInGameplay)
        {
            return;
        }

        AudioManager.Singleton?.Play(AudioCue.UIButtonHover);
    }

    private void PlayClickSoundOnce(Button button)
    {
        if (!IsValidButton(button))
            return;

        if (m_LastClickSoundFrame == Time.frameCount)
            return;

        m_LastClickSoundFrame = Time.frameCount;

        AudioManager.Singleton?.Play(AudioCue.UIButtonClick);
    }

    // ==================================================
    // SELECTED BUTTON
    // ==================================================

    private void TriggerSelectedButton()
    {
        if (IsGameplay || PanelTransition.IsAnyTransitioning)
            return;

        Selectable selectable = GetSelectedSelectable();

        if (selectable is not Button button)
            return;

        button.onClick.Invoke();

        PlayClickSoundOnce(button);
    }

    // ==================================================
    // CURSOR
    // ==================================================

    private void LockCursor(bool hide)
    {
        if (GameManager.Singleton != null &&
            GameManager.Singleton.IsInGameplay)
        {
            return;
        }

        if (!hide)
            return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        m_IsUsingMouse = false;
        m_LastHoveredObject = null;
    }

    private void UnlockCursor()
    {
        if (GameManager.Singleton != null &&
            GameManager.Singleton.IsInGameplay)
        {
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        m_IsUsingMouse = true;
    }
}
