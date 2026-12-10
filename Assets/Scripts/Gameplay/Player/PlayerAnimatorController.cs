
using System.Threading;
using Interfaces.Gameplay;
using UnityEngine;

namespace Gameplay.Player
{
    [RequireComponent(typeof(PlayerMovementController))]
    [RequireComponent(typeof(PlayerStateProvider))]
    [RequireComponent(typeof(PlayerDashController))]
    public class PlayerAnimatorController : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField]
        private Animator m_PlayerAnimatorController;

        [Tooltip("Nome do estado de animação do dash no Animator.")]
        [SerializeField]
        private string m_DashAnimationStateName = "Dash";

        [SerializeField]
        private int m_AnimationLayer;

        private static readonly int m_IsIdleHash =
            Animator.StringToHash("IsIdle");

        private static readonly int m_IsWalkingHash =
            Animator.StringToHash("IsWalking");

        private static readonly int m_IsJumpingHash =
            Animator.StringToHash("IsJumping");

        private static readonly int m_IsWallSlidingHash =
            Animator.StringToHash("IsWallSliding");

        private static readonly int m_IsWallJumpingHash =
            Animator.StringToHash("IsWallJumping");

        private static readonly int m_DashTriggerHash =
            Animator.StringToHash("Dash");

        private static readonly int m_IsDashingHash =
            Animator.StringToHash("IsDashing");

        private static readonly int m_DoubleJumpTriggerHash =
            Animator.StringToHash("DoubleJump");

        private int m_DashAnimationStateHash;

        private IPlayerState m_State;
        private IDashProcessor m_DashProcessor;
        private IInputLockProvider m_LockProvider;
        private IDoubleJumpProcessor m_DoubleJumpProcessor;

        private bool m_WasDashing;
        private bool m_DashExitTriggerSent;

        private void Awake()
        {
            m_State = GetComponent<IPlayerState>();
            m_DashProcessor = GetComponent<IDashProcessor>();
            m_LockProvider = GetComponent<IInputLockProvider>();
            m_DoubleJumpProcessor = GetComponentInChildren<IDoubleJumpProcessor>();

            m_DashAnimationStateHash =
                Animator.StringToHash(m_DashAnimationStateName);

            if (m_PlayerAnimatorController == null)
            {
                m_PlayerAnimatorController =
                    GetComponentInChildren<Animator>();
            }

            if (m_PlayerAnimatorController == null)
            {
                Debug.LogError(
                    "PlayerAnimatorController: nenhum Animator foi encontrado.",
                    this
                );
            }
        }

        private void OnEnable()
        {
            if (m_DoubleJumpProcessor != null)
            {
                m_DoubleJumpProcessor.OnDoubleJumpStarted +=
                    HandleDoubleJumpStarted;
            }
        }

        private void OnDisable()
        {
            if (m_DoubleJumpProcessor != null)
            {
                m_DoubleJumpProcessor.OnDoubleJumpStarted -=
                    HandleDoubleJumpStarted;
            }
        }

        private void Update()
        {
            Animator animator = m_PlayerAnimatorController;

            animator.SetBool(m_IsIdleHash, m_State.IsIdle);
            animator.SetBool(m_IsWalkingHash, m_State.IsWalking);
            animator.SetBool(m_IsJumpingHash, m_State.IsJumping);
            animator.SetBool(m_IsWallSlidingHash, m_State.IsWallSliding);
            animator.SetBool(m_IsWallJumpingHash, m_State.IsWallJumping);

            bool isDashing = m_DashProcessor.IsDashing;

            animator.SetBool(m_IsDashingHash, isDashing);

            // Único gatilho de entrada: dispara quando o dash começa.
            if (isDashing && !m_WasDashing)
            {
                animator.ResetTrigger(m_DashTriggerHash);
                animator.SetTrigger(m_DashTriggerHash);
            }

            // Remove eventual gatilho pendente após o término do dash.
            if (!isDashing)
                animator.ResetTrigger(m_DashTriggerHash);

            m_WasDashing = isDashing;
        }

        private void HandleDoubleJumpStarted()
        {
            if (m_PlayerAnimatorController == null)
                return;

            m_PlayerAnimatorController.ResetTrigger(
                m_DoubleJumpTriggerHash
            );

            m_PlayerAnimatorController.SetTrigger(
                m_DoubleJumpTriggerHash
            );
        }

        public void RequestTookDamageAnimation()
        {
            if (m_PlayerAnimatorController == null)
                return;

            m_PlayerAnimatorController.SetBool(m_IsWallSlidingHash, false);
            m_PlayerAnimatorController.SetBool(m_IsJumpingHash, true);
        }
    }
}
