using UnityEngine;
using UnityEngine.InputSystem;
using System.Threading;
using System;
using Interfaces.Gameplay;
using Unity.VisualScripting;
using NumericComplex = System.Numerics.Complex;

namespace Gameplay.Camera
{
    [RequireComponent(typeof(PlayerMovementController))]
    public class FollowPointController : MonoBehaviour
    {
        [Header("Reference Settings")]
        [SerializeField] private Transform m_FollowPointTransform;
        [SerializeField] private InputActionReference m_MoveCamera;

        [Header("Config Settings")]
        [Range(0.3f, 1.4f), SerializeField] private float m_PointPositionX;
        [Range(1f, 10f), SerializeField] private float m_SmoothSpeedValue;
        [Range(2f, 15f), SerializeField] private float m_SmoothValueIdleReturn;

        [Header("Move Camera Settings")]
        [Range(1.5f, 30f), SerializeField] private float m_MoveCameraSpeed;
        [Range(2f, 10f), Tooltip("A quantidade que a camera vai subir/descer manualmente"), SerializeField] private float m_HeightAmount;

        [Header("Hollow Knight Zone Framing Settings")]
        [SerializeField] private float m_ZoneLookUpOffset = 3f;   // Distância base padrão para cima
        [SerializeField] private float m_ZoneLookDownOffset = -3f; // Distância base padrão para baixo

        private Vector3 m_FollowPointInitialLocalPos;

        private IInputLockProvider m_InputLockProvider;
        private IMovementInputProvider m_InputControl;
        private IPlayerState m_PlayerState;

        // Propriedade para dar acesso ao gerenciador central
        public Transform FollowPointTransform => m_FollowPointTransform;

        private bool m_IsTryingMoveCamera;
        private bool m_WasTryingToMoveCamera;
        private float m_CameraInputValueY;

        // Controla a âncora vertical dinâmica baseada na sala atual
        private float m_CurrentZoneVerticalAnchorY = 0f;

        private CancellationTokenSource m_Cts;

        private void Awake()
        {
            m_InputLockProvider = GetComponent<IInputLockProvider>();
        }

        private void OnEnable()
        {
            m_MoveCamera.action.performed += OnMoveCameraPerformed;
            m_MoveCamera.action.canceled += OnMoveCameraCanceled;
        }

        private void OnDisable()
        {
            m_MoveCamera.action.performed -= OnMoveCameraPerformed;
            m_MoveCamera.action.canceled -= OnMoveCameraCanceled;
        }

        private void Start()
        {
            m_InputControl = GetComponent<IMovementInputProvider>();
            m_PlayerState = GetComponent<IPlayerState>();
            m_FollowPointInitialLocalPos = m_FollowPointTransform.localPosition;
            m_Cts = new CancellationTokenSource();
        }

        private void Update()
        {
            if (GameManager.Singleton.IsTalking) return;

            if (m_InputLockProvider.AreInputsLocked) return;

            if (GameManager.Singleton != null && GameManager.Singleton.IsInUI)
                return;

            if (m_IsTryingMoveCamera)
            {
                ExecuteCameraLookMovement();
            }
            else if (!m_WasTryingToMoveCamera)
            {
                HandleFollowPointMovement();
            }
            else
            {
                ReturnCameraToCenter();
            }
        }

        /// <summary>
        /// Atualiza o offset nativo do ponto focal baseado na zona em que entrou.
        /// </summary>
        public void SetZoneVerticalFraming(CameraVerticalFraming framing)
        {
            m_CurrentZoneVerticalAnchorY = framing switch
            {
                CameraVerticalFraming.LookUp => m_ZoneLookUpOffset,
                CameraVerticalFraming.LookDown => m_ZoneLookDownOffset,
                _ => 0f
            };
        }

        private void HandleFollowPointMovement()
        {
            if (GameManager.Singleton.IsTalking) return;

            if (m_InputLockProvider.AreInputsLocked) return;

            float smoothSpeed;
            Vector3 targetLocalPos;

            if (Mathf.Abs(m_InputControl.MoveInputX) >= 0.25f)
            {
                float directionX = Mathf.Sign(transform.localScale.x);

                targetLocalPos = new Vector3(
                    m_PointPositionX * directionX,
                    m_CurrentZoneVerticalAnchorY,
                    m_FollowPointInitialLocalPos.z
                );

                smoothSpeed =
                    m_SmoothSpeedValue * m_SmoothValueIdleReturn;
            }
            else if (m_PlayerState.IsWalking || m_PlayerState.IsJumping)
            {
                targetLocalPos = new Vector3(
                    0f,
                    m_CurrentZoneVerticalAnchorY,
                    m_FollowPointInitialLocalPos.z
                );

                smoothSpeed = m_SmoothSpeedValue;
            }
            else
            {
                return;
            }

            // Suavização exponencial: não ultrapassa o destino.
            float blendFactor =
                1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);

            m_FollowPointTransform.localPosition = Vector3.Lerp(
                m_FollowPointTransform.localPosition,
                targetLocalPos,
                blendFactor
            );
        }

        private void ExecuteCameraLookMovement()
        {
            if (GameManager.Singleton.IsTalking) return;

            if (m_InputLockProvider.AreInputsLocked) return;

            if (m_PlayerState.IsWalking || m_PlayerState.IsJumping)
                return;

            var blendFactor = 1f - Mathf.Exp(-m_SmoothSpeedValue * m_MoveCameraSpeed * Time.deltaTime);
            Vector3 target = new(m_FollowPointTransform.localPosition.x, m_CurrentZoneVerticalAnchorY + (m_CameraInputValueY * m_HeightAmount), 0f);

            m_FollowPointTransform.localPosition = Vector3.Lerp(m_FollowPointTransform.localPosition, target, blendFactor);
        }

        private void ReturnCameraToCenter()
        {
            var blendFactor = 1f - Mathf.Exp(-m_SmoothSpeedValue * m_MoveCameraSpeed * Time.deltaTime);
            Vector3 target = new(m_FollowPointTransform.localPosition.x, m_CurrentZoneVerticalAnchorY, 0f);

            m_FollowPointTransform.localPosition = Vector3.Lerp(m_FollowPointTransform.localPosition, target, blendFactor);
        }

        private void OnMoveCameraPerformed(InputAction.CallbackContext ctx)
        {
            if (GameManager.Singleton != null && GameManager.Singleton.IsInUI) return;

            m_IsTryingMoveCamera = true;
            m_WasTryingToMoveCamera = false;
            m_CameraInputValueY = ctx.ReadValue<Vector2>().y;
        }

        private void OnMoveCameraCanceled(InputAction.CallbackContext ctx)
        {
            if (GameManager.Singleton != null && GameManager.Singleton.IsInUI) return;

            m_IsTryingMoveCamera = false;
            m_WasTryingToMoveCamera = true;
            m_CameraInputValueY = 0f;

            _ = CancelMoveCameraAsync(m_Cts.Token);
        }

        private async Awaitable CancelMoveCameraAsync(CancellationToken ct)
        {
            try
            {
                if (m_WasTryingToMoveCamera)
                {
                    await Awaitable.NextFrameAsync(ct);
                    await Awaitable.NextFrameAsync(ct);
                    await Awaitable.NextFrameAsync(ct);

                    m_WasTryingToMoveCamera = false;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
