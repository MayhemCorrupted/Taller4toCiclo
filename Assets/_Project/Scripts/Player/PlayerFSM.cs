using System;
using UnityEngine;
public enum PlayerState { Idle, Walking, Running, Dodging, Attacking, Skill, Blocking, UsingItem, Hurt, Knockout, Death, StandUp }
[RequireComponent(typeof(PlayerStamina))]
[RequireComponent(typeof(PlayerInputs))]
[RequireComponent(typeof(PlayerCombat))]
public class PlayerFSM : MonoBehaviour
{
    public PlayerState CurrentState { get; private set; }
    public event Action<PlayerState> OnStateChanged;
    public float LastDodgeEndTime { get; private set; } = -999f;

    [Header("Responsividad de Combate")]
    [Tooltip("Ventana (en segundos) para guardar en cola Esquivar o Habilidad si se pulsan poco antes de terminar otra acción.")]
    [Min(0f)][SerializeField] private float _inputBufferWindow = 0.22f;
    [SerializeField] private bool _allowDashCancelAttackRecovery = true;

    private float _bufferedDodgeTimer;
    private float _bufferedSkillTimer;
    private PlayerInputs _playerInputs;
    private PlayerStamina _playerStamina;
    private PlayerCombat _playerCombat;
    private PlayerAnimator _playerAnimator;
    private void Awake()
    {
        _playerInputs = GetComponent<PlayerInputs>();
        _playerStamina = GetComponent<PlayerStamina>();
        _playerCombat = GetComponent<PlayerCombat>();
        _playerAnimator = GetComponentInChildren<PlayerAnimator>();
    }
    private void OnEnable()
    {
        _playerInputs.OnDodge += CallDodgeRequest;
        _playerInputs.OnSkill += CallSkillRequest;
    }
    private void OnDisable()
    {
        _playerInputs.OnDodge -= CallDodgeRequest;
        _playerInputs.OnSkill -= CallSkillRequest;
    }
    private void Update()
    {
        if (_bufferedDodgeTimer > 0f) _bufferedDodgeTimer -= Time.deltaTime;
        if (_bufferedSkillTimer > 0f) _bufferedSkillTimer -= Time.deltaTime;

        StateEvaluations();
        TryConsumeBufferedActions();
    }
    private void TryConsumeBufferedActions()
    {
        if (IsBlockedByLayingOrStandUp()) return;

        bool canAct = CurrentState == PlayerState.Idle ||
                      CurrentState == PlayerState.Walking ||
                      CurrentState == PlayerState.Running;

        if (_bufferedDodgeTimer > 0f && (canAct || CurrentState == PlayerState.Blocking || CanDashCancelAttack()))
        {
            if (ExecuteDodge())
            {
                _bufferedDodgeTimer = 0f;
                return;
            }
        }

        if (_bufferedSkillTimer > 0f && canAct)
        {
            if (_playerCombat != null && _playerCombat.IsWeaponActive && _playerCombat.TrySkillAttack())
            {
                _bufferedSkillTimer = 0f;
            }
        }
    }
    private bool CanDashCancelAttack()
    {
        return _allowDashCancelAttackRecovery &&
               CurrentState == PlayerState.Attacking &&
               _playerCombat != null &&
               _playerCombat.CanDashCancelAttack();
    }
    private bool CanCancelAttackIntoBlock()
    {
        return _allowDashCancelAttackRecovery &&
               _playerInputs.InputBlock &&
               _playerCombat != null &&
               _playerCombat.IsWeaponActive &&
               _playerCombat.CanDashCancelAttack();
    }
    private bool ExecuteDodge()
    {
        if (!_playerStamina.TryConsumeDodgeStamina()) return false;

        if (CurrentState == PlayerState.Attacking && _playerCombat != null)
        {
            _playerCombat.DeactivateWeapon();
        }

        ChangeState(PlayerState.Dodging);
        return true;
    }
    private bool IsBlockedByLayingOrStandUp()
    {
        return _playerAnimator != null && (_playerAnimator.IsLaying || _playerAnimator.IsStandingUp);
    }
    private void StateEvaluations()
    {
        if (IsBlockedByLayingOrStandUp() ||
            (CurrentState == PlayerState.Attacking && !CanCancelAttackIntoBlock()) ||
            CurrentState == PlayerState.Dodging ||
            CurrentState == PlayerState.Skill ||
            CurrentState == PlayerState.UsingItem ||
            CurrentState == PlayerState.Hurt ||
            CurrentState == PlayerState.Knockout ||
            CurrentState == PlayerState.Death ||
            CurrentState == PlayerState.StandUp)
        {
            return;
        }

        if (CurrentState == PlayerState.Blocking && _playerAnimator != null && _playerAnimator.IsBlockHitPlaying)
        {
            return;
        }

        bool canBlock = _playerCombat == null || _playerCombat.IsWeaponActive;

        if (_playerInputs.InputBlock && canBlock)
        {
            if (CurrentState == PlayerState.Attacking && _playerCombat != null)
            {
                _playerCombat.DeactivateWeapon();
            }
            ChangeState(PlayerState.Blocking);
        }
        else if (_playerInputs.MoveInput.magnitude > 0.1f)
        {
            ChangeState(_playerInputs.InputRun && _playerStamina.CurrentStamina > 0 ? PlayerState.Running : PlayerState.Walking);
        }
        else
        {
            ChangeState(PlayerState.Idle);
        }
    }
    private void CallDodgeRequest()
    {
        if (IsBlockedByLayingOrStandUp()) return;

        if (CurrentState == PlayerState.Idle ||
            CurrentState == PlayerState.Walking ||
            CurrentState == PlayerState.Running ||
            CurrentState == PlayerState.Blocking ||
            CanDashCancelAttack())
        {
            if (!ExecuteDodge() && _inputBufferWindow > 0f)
            {
                _bufferedDodgeTimer = _inputBufferWindow;
            }
        }
        else if (_inputBufferWindow > 0f &&
                 CurrentState != PlayerState.Knockout &&
                 CurrentState != PlayerState.Death)
        {
            _bufferedDodgeTimer = _inputBufferWindow;
        }
    }
    private void CallSkillRequest()
    {
        if (IsBlockedByLayingOrStandUp()) return;
        if (_playerCombat != null && !_playerCombat.IsWeaponActive) return;

        if (CurrentState == PlayerState.Idle || CurrentState == PlayerState.Walking || CurrentState == PlayerState.Running)
        {
            if (_playerCombat != null && !_playerCombat.TrySkillAttack() && _inputBufferWindow > 0f)
            {
                _bufferedSkillTimer = _inputBufferWindow;
            }
        }
        else if (_inputBufferWindow > 0f &&
                 CurrentState != PlayerState.Knockout &&
                 CurrentState != PlayerState.Death)
        {
            _bufferedSkillTimer = _inputBufferWindow;
        }
    }
    public void ChangeState(PlayerState newState)
    {
        if (CurrentState == newState) return;
        if (CurrentState == PlayerState.Dodging)
        {
            LastDodgeEndTime = Time.time;
        }
        CurrentState = newState;
        OnStateChanged?.Invoke(newState);
    }
}