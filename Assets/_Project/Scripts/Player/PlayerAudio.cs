using UnityEngine;
using System.Collections.Generic;
public class PlayerAudio : MonoBehaviour
{
    [Header("Librería de Audio")]
    [SerializeField] private AudioLibrary _audioLibrary;
    [Header("IDs de Sonido (Deben coincidir con AudioLibrary)")]
    [SerializeField] private string _walkStepId = "FootstepWalk";
    [SerializeField] private string _runStepId = "FootstepRun";
    [SerializeField] private string _lightAttackId = "LightAttack";
    [SerializeField] private string _heavyAttackId = "HeavyAttack";
    [SerializeField] private string _blockId = "Block";
    [SerializeField] private string _blockHitId = "BlockHit";
    [SerializeField] private string _dodgeId = "Dodge";
    [SerializeField] private string _hurtId = "Hurt";
    [SerializeField] private string _deathId = "Death";
    [SerializeField] private string _skillRangedId = "SkillRanged";
    [SerializeField] private string _skillAreaId = "SkillArea";
    [SerializeField] private string _skillSwapId = "SkillSwap";
    [Header("Configuración de Pasos (Caminar / Correr)")]
    [Tooltip("Reproduce pasos automáticamente según el estado Walking/Running y la velocidad horizontal. Se desactiva solo si usas Animation Events AE_Footstep.")]
    [SerializeField] private bool _useProceduralFootsteps = true;
    [SerializeField] private float _walkStepInterval = 0.48f;
    [SerializeField] private float _runStepInterval = 0.30f;
    [SerializeField] private float _initialStepDelay = 0.12f;
    [SerializeField] private float _minHorizontalSpeedForSteps = 0.35f;
    [Header("Configuración de Habilidades")]
    [Tooltip("Si es true, en la habilidad a distancia (ráfaga) suena cada proyectil disparado; si es false, suena una sola vez al lanzar la ráfaga.")]
    [SerializeField] private bool _playSoundPerBurstProjectile = true;
    private PlayerFSM _playerFSM;
    private PlayerMovement _playerMovement;
    private PlayerHealth _playerHealth;
    private PlayerCombat _playerCombat;
    private PlayerAnimator _playerAnimator;
    private float _stepTimer;
    private bool _wasMovingLastFrame;
    private bool _usingAnimationFootsteps;
    private void Awake()
    {
        if (_audioLibrary == null)
            _audioLibrary = GetComponent<AudioLibrary>() ?? GetComponentInChildren<AudioLibrary>() ?? GetComponentInParent<AudioLibrary>();

        _playerFSM = GetComponentInParent<PlayerFSM>();
        _playerMovement = GetComponentInParent<PlayerMovement>();
        _playerHealth = GetComponentInParent<PlayerHealth>();
        _playerCombat = GetComponentInParent<PlayerCombat>();
        _playerAnimator = _playerFSM != null
            ? _playerFSM.GetComponentInChildren<PlayerAnimator>()
            : GetComponentInParent<PlayerAnimator>();
    }
    private void OnEnable()
    {
        if (_playerFSM != null)
            _playerFSM.OnStateChanged += HandleFSMStateChanged;

        if (_playerHealth != null)
        {
            _playerHealth.OnHurt += HandleHurt;
            _playerHealth.OnBlockHit += HandleBlockHit;
            _playerHealth.OnPlayerDeath += HandlePlayerDeath;
        }

        if (_playerCombat != null)
        {
            _playerCombat.OnAttackSwing += HandleAttackSwing;
            _playerCombat.OnSkillExecuted += HandleSkillExecuted;
            _playerCombat.OnRangedProjectileFired += HandleRangedProjectileFired;
            _playerCombat.OnSkillSwapped += HandleSkillSwapped;
        }
    }
    private void OnDisable()
    {
        if (_playerFSM != null)
            _playerFSM.OnStateChanged -= HandleFSMStateChanged;

        if (_playerHealth != null)
        {
            _playerHealth.OnHurt -= HandleHurt;
            _playerHealth.OnBlockHit -= HandleBlockHit;
            _playerHealth.OnPlayerDeath -= HandlePlayerDeath;
        }

        if (_playerCombat != null)
        {
            _playerCombat.OnAttackSwing -= HandleAttackSwing;
            _playerCombat.OnSkillExecuted -= HandleSkillExecuted;
            _playerCombat.OnRangedProjectileFired -= HandleRangedProjectileFired;
            _playerCombat.OnSkillSwapped -= HandleSkillSwapped;
        }
    }
    private void Update()
    {
        if (_useProceduralFootsteps && !_usingAnimationFootsteps)
        {
            UpdateProceduralFootsteps();
        }
    }
    private void UpdateProceduralFootsteps()
    {
        if (_audioLibrary == null || _playerFSM == null || _playerMovement == null)
            return;

        if (_playerAnimator != null && (_playerAnimator.IsLaying || _playerAnimator.IsStandingUp))
        {
            _wasMovingLastFrame = false;
            return;
        }

        PlayerState state = _playerFSM.CurrentState;
        bool isLocomotionState = state == PlayerState.Walking || state == PlayerState.Running;

        Vector3 vel = _playerMovement.CurrentVelocity;
        float horizontalSpeed = new Vector2(vel.x, vel.z).magnitude;
        bool isMoving = isLocomotionState && horizontalSpeed >= _minHorizontalSpeedForSteps;

        if (!isMoving)
        {
            _wasMovingLastFrame = false;
            return;
        }

        if (!_wasMovingLastFrame)
        {
            _wasMovingLastFrame = true;
            _stepTimer = _initialStepDelay;
        }

        _stepTimer -= Time.deltaTime;
        if (_stepTimer <= 0f)
        {
            bool isRunning = state == PlayerState.Running;
            PlayFootstep(isRunning);
            _stepTimer = isRunning ? _runStepInterval : _walkStepInterval;
        }
    }
    /// <summary>
    /// Llamado desde PlayerAnimator.AE_Footstep() si decides usar Animation Events en las animaciones.
    /// </summary>
    public void PlayFootstepFromAnimation()
    {
        _usingAnimationFootsteps = true;

        if (_playerFSM == null) return;
        if (_playerAnimator != null && (_playerAnimator.IsLaying || _playerAnimator.IsStandingUp)) return;

        PlayerState state = _playerFSM.CurrentState;
        if (state != PlayerState.Walking && state != PlayerState.Running)
            return;

        PlayFootstep(state == PlayerState.Running);
    }
    private void PlayFootstep(bool isRunning)
    {
        if (_audioLibrary == null) return;

        if (isRunning && _audioLibrary.HasSound(_runStepId))
        {
            _audioLibrary.Play(_runStepId);
        }
        else
        {
            _audioLibrary.Play(_walkStepId);
        }
    }
    private void HandleFSMStateChanged(PlayerState newState)
    {
        if (_audioLibrary == null) return;

        switch (newState)
        {
            case PlayerState.Blocking:
                _audioLibrary.Play(_blockId);
                break;

            case PlayerState.Dodging:
                _audioLibrary.Play(_dodgeId);
                break;
        }
    }
    private void HandleAttackSwing(bool isHeavyAttack)
    {
        if (_audioLibrary == null) return;

        if (isHeavyAttack && _audioLibrary.HasSound(_heavyAttackId))
        {
            _audioLibrary.Play(_heavyAttackId);
        }
        else
        {
            _audioLibrary.Play(_lightAttackId);
        }
    }
    private void HandleSkillExecuted(int skillId)
    {
        if (_audioLibrary == null) return;

        if (skillId == 0)
        {
            if (!_playSoundPerBurstProjectile)
            {
                _audioLibrary.Play(_skillRangedId);
            }
        }
        else if (skillId == 1)
        {
            _audioLibrary.Play(_skillAreaId);
        }
    }
    private void HandleRangedProjectileFired()
    {
        if (_audioLibrary == null || !_playSoundPerBurstProjectile) return;
        _audioLibrary.Play(_skillRangedId);
    }
    private void HandleSkillSwapped(int newSkillId)
    {
        if (_audioLibrary == null) return;
        _audioLibrary.Play(_skillSwapId);
    }
    private void HandleBlockHit()
    {
        if (_audioLibrary == null) return;
        _audioLibrary.Play(_blockHitId);
    }
    private void HandleHurt()
    {
        if (_audioLibrary == null) return;
        _audioLibrary.Play(_hurtId);
    }
    private void HandlePlayerDeath()
    {
        if (_audioLibrary == null) return;

        if (_audioLibrary.HasSound(_deathId))
            _audioLibrary.Play(_deathId);
        else
            _audioLibrary.Play(_hurtId);
    }
#if UNITY_EDITOR
    [ContextMenu("Auto-Configurar Entradas en AudioLibrary")]
    private void AutoConfigureLibraryInEditor()
    {
        if (_audioLibrary == null)
            _audioLibrary = GetComponent<AudioLibrary>() ?? GetComponentInChildren<AudioLibrary>();

        if (_audioLibrary == null)
        {
            Debug.LogWarning("PlayerAudio: Añade primero el componente AudioLibrary en este GameObject.");
            return;
        }

        AudioSource footStepSrc = FindOrCreateChildSource("FootStepAudio");
        AudioSource attackSrc = FindOrCreateChildSource("AttackAudio");
        AudioSource skillSrc = FindOrCreateChildSource("SkillAudio");
        AudioSource hurtSrc = FindOrCreateChildSource("HurtAudio");
        AudioSource blockSrc = FindOrCreateChildSource("BlockAudio");
        AudioSource blockHitSrc = FindOrCreateChildSource("BlockHitAudio");
        AudioSource dodgeSrc = FindOrCreateChildSource("DodgeAudio");

        List<SoundEntry> entries = _audioLibrary.Entries;
        entries.Clear();

        entries.Add(new SoundEntry { soundId = _walkStepId, targetSource = footStepSrc, minPitch = 0.94f, maxPitch = 1.06f });
        entries.Add(new SoundEntry { soundId = _runStepId, targetSource = footStepSrc, minPitch = 0.96f, maxPitch = 1.08f });
        entries.Add(new SoundEntry { soundId = _lightAttackId, targetSource = attackSrc, minPitch = 0.95f, maxPitch = 1.05f });
        entries.Add(new SoundEntry { soundId = _heavyAttackId, targetSource = attackSrc, minPitch = 0.92f, maxPitch = 1.02f });
        entries.Add(new SoundEntry { soundId = _blockId, targetSource = blockSrc, minPitch = 0.96f, maxPitch = 1.04f });
        entries.Add(new SoundEntry { soundId = _blockHitId, targetSource = blockHitSrc, minPitch = 0.94f, maxPitch = 1.06f });
        entries.Add(new SoundEntry { soundId = _dodgeId, targetSource = dodgeSrc, minPitch = 0.95f, maxPitch = 1.05f });
        entries.Add(new SoundEntry { soundId = _hurtId, targetSource = hurtSrc, minPitch = 0.95f, maxPitch = 1.05f });
        entries.Add(new SoundEntry { soundId = _deathId, targetSource = hurtSrc, minPitch = 0.95f, maxPitch = 1.0f });
        entries.Add(new SoundEntry { soundId = _skillRangedId, targetSource = skillSrc, minPitch = 0.96f, maxPitch = 1.06f });
        entries.Add(new SoundEntry { soundId = _skillAreaId, targetSource = skillSrc, minPitch = 0.95f, maxPitch = 1.03f });
        entries.Add(new SoundEntry { soundId = _skillSwapId, targetSource = skillSrc, minPitch = 0.98f, maxPitch = 1.04f });

        UnityEditor.EditorUtility.SetDirty(_audioLibrary);
        Debug.Log("PlayerAudio: AudioLibrary auto-configurada con los 7 AudioSources hijos.");
    }
    private AudioSource FindOrCreateChildSource(string childName)
    {
        Transform child = transform.Find(childName);
        if (child == null)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            child = go.transform;
        }

        if (!child.TryGetComponent(out AudioSource source))
        {
            source = child.gameObject.AddComponent<AudioSource>();
        }

        source.playOnAwake = false;
        return source;
    }
#endif
}
