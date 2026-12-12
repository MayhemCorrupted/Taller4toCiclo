using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.UI;

[Serializable]
public struct TutorialPromptEntry
{
    [Tooltip("Opcional: Entrada de la tabla de localización. Si se deja vacío, usará el Fallback Text.")]
    public LocalizedString LocalizedText;

    [Tooltip("Texto por defecto. Marcadores soportados: {move}, {run}, {light}, {heavy}, {skill}, {swap}, {dodge}, {block}, {interact}, {lockon}, {inventory}, {submit}")]
    [TextArea(1, 3)]
    public string FallbackText;
}

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    public enum TutorialPhase
    {
        None,
        Movement,
        Combat,
        Inventory
    }

    [Header("Panel Principal Compartido")]
    [SerializeField] private GameObject _tutorialPanel;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private Color _pendingTextColor = Color.white;
    [SerializeField] private Color _completedTextColor = new(0.65f, 0.65f, 0.65f, 0.85f);
    [SerializeField] private float _fadeDuration = 0.25f;
    [SerializeField] private float _hideDelayAfterComplete = 1.1f;
    [SerializeField] private float _armorReminderDuration = 4.0f;

    [Header("Parte 1: Movimiento (3 Líneas TMP)")]
    [SerializeField] private GameObject _movementContainer;
    [SerializeField] private TextMeshProUGUI[] _movementLinesTMP;
    [SerializeField]
    private TutorialPromptEntry _movePrompt = new()
    {
        FallbackText = "Muévete usando [{move}]"
    };
    [SerializeField]
    private TutorialPromptEntry _runPrompt = new()
    {
        FallbackText = "Mantén [{run}] mientras te mueves para correr"
    };
    [SerializeField]
    private TutorialPromptEntry _dodgePrompt = new()
    {
        FallbackText = "Esquiva usando [{dodge}]"
    };

    [Header("Parte 2: Combate en Enemigos (4 Líneas TMP)")]
    [SerializeField] private GameObject _combatContainer;
    [SerializeField] private TextMeshProUGUI[] _combatLinesTMP;
    [Tooltip("Enemigos de la zona del tutorial. Cuando mueren todos, el tutorial de combate se desactiva y oculta automáticamente.")]
    [SerializeField] private Health[] _tutorialEnemies;
    [Tooltip("Radio de respaldo para detectar enemigos de la zona si _tutorialEnemies no tiene referencias asignadas.")]
    [SerializeField] private float _fallbackZoneEnemyRadius = 35f;
    [Tooltip("Si está activo, exige acertar ambas habilidades especiales (ID 0 y ID 1) en los enemigos.")]
    [SerializeField] private bool _requireBothSpecials = true;
    [SerializeField]
    private TutorialPromptEntry _lightAttackPrompt = new()
    {
        FallbackText = "Golpea al enemigo con un ataque ligero [{light}]"
    };
    [SerializeField]
    private TutorialPromptEntry _heavyAttackPrompt = new()
    {
        FallbackText = "Golpea al enemigo con un ataque fuerte [{heavy}]"
    };
    [SerializeField]
    private TutorialPromptEntry _swapSkillPrompt = new()
    {
        FallbackText = "Cambia de habilidad especial con [{swap}]"
    };
    [SerializeField]
    private TutorialPromptEntry _specialSkillPrompt = new()
    {
        FallbackText = "Acierta tus habilidades especiales [{skill}] en el enemigo"
    };

    [Header("Parte 3: Inventario Flexible (2 Líneas TMP)")]
    [SerializeField] private GameObject _inventoryContainer;
    [SerializeField] private TextMeshProUGUI[] _inventoryLinesTMP;
    [SerializeField]
    private TutorialPromptEntry _openInventoryPrompt = new()
    {
        FallbackText = "Abre el inventario con [{inventory}]"
    };
    [SerializeField]
    private TutorialPromptEntry _dragSlotPrompt = new()
    {
        FallbackText = "Arrastra o haz clic en el objeto resaltado hacia el slot indicado para equiparlo"
    };
    [SerializeField]
    private TutorialPromptEntry _clickSlotPrompt = new()
    {
        FallbackText = "Selecciona el objeto resaltado con [{submit}] y equípalo en el slot indicado"
    };
    [SerializeField]
    private TutorialPromptEntry _armorReminderPrompt = new()
    {
        FallbackText = "Recuerda: Puedes mover o equipar objetos en cualquier slot permitido."
    };

    [Header("Señalización Visual Placeholder (Inventario)")]
    [SerializeField] private bool _enableVisualPlaceholders = true;
    [SerializeField] private Color _sourceHighlightColor = new(1f, 0.82f, 0.22f, 0.95f);
    [SerializeField] private Color _targetHighlightColor = new(0.28f, 0.95f, 0.55f, 0.95f);
    [SerializeField] private float _placeholderBorderThickness = 4f;

    public TutorialPhase CurrentPhase { get; private set; } = TutorialPhase.None;

    private PlayerInputs _playerInputs;
    private PlayerAnimator _playerAnimator;
    private PlayerCombat _playerCombat;
    private WeaponHitbox _weaponHitbox;
    private SlotsUI _slotsUI;

    private readonly List<Health> _trackedCombatEnemies = new(8);
    private readonly Vector3[] _worldCornersBuffer = new Vector3[4];

    private string _lastDeviceMode;
    private Coroutine _sequenceCoroutine;
    private TutorialPhase _pendingPhaseAfterStandUp = TutorialPhase.None;

    private bool _hasMoved;
    private bool _hasRan;
    private bool _hasDodged;

    private bool _hasHitLight;
    private bool _hasHitHeavy;
    private bool _hasSwappedSkill;
    private bool _hasHitSkill0;
    private bool _hasHitSkill1;
    private bool _isCombatClosing;

    private int _inventoryStep;
    private bool _inventoryTutorialCompleted;
    private bool _inventoryClosingFast;

    // Runtime visual placeholder UI elements
    private Canvas _placeholderCanvas;
    private RectTransform _highlightFrameRect;
    private readonly Image[] _highlightBorders = new Image[4];
    private RectTransform _highlightBadgeRect;
    private Image _highlightBadgeBg;
    private TextMeshProUGUI _highlightBadgeText;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        ResolveReferences();

        if (_canvasGroup == null && _tutorialPanel != null)
            _canvasGroup = _tutorialPanel.GetComponent<CanvasGroup>();

        BuildVisualPlaceholderOverlay();
        SetActivePhaseContainer(TutorialPhase.None);

        if (_tutorialPanel != null)
            _tutorialPanel.SetActive(false);
    }

    private void ResolveReferences()
    {
        if (_playerInputs == null) _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_playerAnimator == null) _playerAnimator = FindAnyObjectByType<PlayerAnimator>(FindObjectsInactive.Include);
        if (_playerCombat == null) _playerCombat = FindAnyObjectByType<PlayerCombat>();
        if (_weaponHitbox == null) _weaponHitbox = FindAnyObjectByType<WeaponHitbox>(FindObjectsInactive.Include);
        if (_slotsUI == null) _slotsUI = FindAnyObjectByType<SlotsUI>(FindObjectsInactive.Include);
    }

    private void OnEnable()
    {
        ResolveReferences();

        if (_playerInputs != null)
        {
            _playerInputs.OnSwap += HandleSwapSkill;
            _playerInputs.OnDodge += HandleDodge;
        }

        if (_playerAnimator != null)
            _playerAnimator.OnStandUpCompleted += HandlePlayerStandUpCompleted;

        if (_weaponHitbox != null)
            _weaponHitbox.OnHitTarget += HandleMeleeHitEnemy;

        if (_playerCombat != null)
            _playerCombat.OnAreaSkillHitEnemy += HandleAreaSkillHitEnemy;

        PlayerProjectile.OnAnyProjectileHitEnemy += HandleProjectileHitEnemy;

        if (_slotsUI != null)
            _slotsUI.OnSlotActionProcessed += HandleInventorySlotAction;
    }

    private void OnDisable()
    {
        if (_playerInputs != null)
        {
            _playerInputs.OnSwap -= HandleSwapSkill;
            _playerInputs.OnDodge -= HandleDodge;
        }

        if (_playerAnimator != null)
            _playerAnimator.OnStandUpCompleted -= HandlePlayerStandUpCompleted;

        if (_weaponHitbox != null)
            _weaponHitbox.OnHitTarget -= HandleMeleeHitEnemy;

        if (_playerCombat != null)
            _playerCombat.OnAreaSkillHitEnemy -= HandleAreaSkillHitEnemy;

        PlayerProjectile.OnAnyProjectileHitEnemy -= HandleProjectileHitEnemy;

        if (_slotsUI != null)
            _slotsUI.OnSlotActionProcessed -= HandleInventorySlotAction;

        UnsubscribeTrackedCombatEnemies();
        HideVisualPlaceholders();
        UnbindAllTexts();

        if (_canvasGroup != null)
            LeanTween.cancel(_canvasGroup.gameObject);
    }

    private void Update()
    {
        if (_pendingPhaseAfterStandUp != TutorialPhase.None && !ShouldWaitForStandUp())
        {
            HandlePlayerStandUpCompleted();
            return;
        }

        if (CurrentPhase == TutorialPhase.None)
        {
            HideVisualPlaceholders();
            return;
        }

        if (_playerInputs != null && _playerInputs.CurrentDeviceMode != _lastDeviceMode)
        {
            _lastDeviceMode = _playerInputs.CurrentDeviceMode;
            RefreshCurrentPhaseUI();
        }

        switch (CurrentPhase)
        {
            case TutorialPhase.Movement:
                HideVisualPlaceholders();
                EvaluateMovementTutorial();
                break;

            case TutorialPhase.Combat:
                HideVisualPlaceholders();
                EvaluateCombatZoneEnemiesState();
                break;

            case TutorialPhase.Inventory:
                EvaluateInventoryState();
                break;
        }
    }

    private void LateUpdate()
    {
        if (CurrentPhase == TutorialPhase.Inventory && _enableVisualPlaceholders)
        {
            UpdateInventoryVisualPlaceholders();
        }
        else
        {
            HideVisualPlaceholders();
        }
    }

    // =========================================================================
    // MÉTODOS PÚBLICOS DE INICIO Y CONTROL
    // =========================================================================

    public void StartMovementTutorial()
    {
        ResetRoutineAndState();

        if (ShouldWaitForStandUp())
        {
            CurrentPhase = TutorialPhase.None;
            _pendingPhaseAfterStandUp = TutorialPhase.Movement;
            return;
        }

        BeginMovementPhase();
    }

    public void StartCombatTutorial()
    {
        ResetRoutineAndState();

        if (ShouldWaitForStandUp())
        {
            CurrentPhase = TutorialPhase.None;
            _pendingPhaseAfterStandUp = TutorialPhase.Combat;
            return;
        }

        BeginCombatPhase();
    }

    public void SetTutorialEnemies(Health[] enemies)
    {
        _tutorialEnemies = enemies;
        if (CurrentPhase == TutorialPhase.Combat)
        {
            BindCombatZoneEnemies();
            EvaluateCombatZoneEnemiesState();
        }
    }

    public void StartInventoryTutorial()
    {
        // Evita repeticiones cuando múltiples eventos de diálogo/regalo invocan StartInventoryTutorial()
        if (_inventoryTutorialCompleted)
            return;

        if (CurrentPhase == TutorialPhase.Inventory || _pendingPhaseAfterStandUp == TutorialPhase.Inventory)
            return;

        ResetRoutineAndState();

        if (ShouldWaitForStandUp())
        {
            CurrentPhase = TutorialPhase.None;
            _pendingPhaseAfterStandUp = TutorialPhase.Inventory;
            return;
        }

        BeginInventoryPhase();
    }

    public void ResetTutorialsProgress()
    {
        _inventoryTutorialCompleted = false;
        HideTutorialImmediate();
    }

    public void HideTutorialImmediate()
    {
        ResetRoutineAndState();
        UnsubscribeTrackedCombatEnemies();
        HideVisualPlaceholders();
        CurrentPhase = TutorialPhase.None;
        UnbindAllTexts();
        SetActivePhaseContainer(TutorialPhase.None);

        if (_tutorialPanel != null)
            _tutorialPanel.SetActive(false);
    }

    // =========================================================================
    // CONTROL DE ANIMACIÓN DE LEVANTARSE E INICIO DE FASES
    // =========================================================================

    private bool ShouldWaitForStandUp()
    {
        if (_playerAnimator == null)
            _playerAnimator = FindAnyObjectByType<PlayerAnimator>(FindObjectsInactive.Include);

        return _playerAnimator != null && (_playerAnimator.IsLaying || _playerAnimator.IsStandingUp);
    }

    private void HandlePlayerStandUpCompleted()
    {
        if (_pendingPhaseAfterStandUp == TutorialPhase.None || ShouldWaitForStandUp()) return;

        TutorialPhase phaseToStart = _pendingPhaseAfterStandUp;
        _pendingPhaseAfterStandUp = TutorialPhase.None;

        switch (phaseToStart)
        {
            case TutorialPhase.Movement:
                BeginMovementPhase();
                break;

            case TutorialPhase.Combat:
                BeginCombatPhase();
                break;

            case TutorialPhase.Inventory:
                BeginInventoryPhase();
                break;
        }
    }

    private void BeginMovementPhase()
    {
        UnsubscribeTrackedCombatEnemies();
        HideVisualPlaceholders();

        CurrentPhase = TutorialPhase.Movement;
        _hasMoved = false;
        _hasRan = false;
        _hasDodged = false;

        ShowPanel();
        RefreshCurrentPhaseUI();
    }

    private void BeginCombatPhase()
    {
        HideVisualPlaceholders();
        BindCombatZoneEnemies();

        // Si todos los enemigos de la zona ya murieron antes de activar el tutorial, no mostrarlo
        if (_trackedCombatEnemies.Count > 0 && AreAllTrackedCombatEnemiesDead())
        {
            HideTutorialImmediate();
            return;
        }

        CurrentPhase = TutorialPhase.Combat;
        _isCombatClosing = false;
        _hasHitLight = false;
        _hasHitHeavy = false;
        _hasSwappedSkill = false;
        _hasHitSkill0 = false;
        _hasHitSkill1 = false;

        ShowPanel();
        RefreshCurrentPhaseUI();
    }

    private void BeginInventoryPhase()
    {
        if (_inventoryTutorialCompleted)
            return;

        UnsubscribeTrackedCombatEnemies();
        ResolveReferences();

        if (_slotsUI != null)
        {
            _slotsUI.OnSlotActionProcessed -= HandleInventorySlotAction;
            _slotsUI.OnSlotActionProcessed += HandleInventorySlotAction;
        }

        CurrentPhase = TutorialPhase.Inventory;
        _inventoryClosingFast = false;

        bool isInventoryOpen = IsInventoryCurrentlyOpen();
        _inventoryStep = isInventoryOpen ? 1 : 0;

        ShowPanel();
        RefreshCurrentPhaseUI();
    }

    // =========================================================================
    // VINCULACIÓN DE ENEMIGOS DE LA ZONA (TUTORIAL DE COMBATE)
    // =========================================================================

    private void BindCombatZoneEnemies()
    {
        UnsubscribeTrackedCombatEnemies();

        if (_tutorialEnemies != null && _tutorialEnemies.Length > 0)
        {
            for (int i = 0; i < _tutorialEnemies.Length; i++)
            {
                Health enemy = _tutorialEnemies[i];
                if (enemy != null && enemy is not PlayerHealth && !_trackedCombatEnemies.Contains(enemy))
                {
                    _trackedCombatEnemies.Add(enemy);
                }
            }
        }

        // Respaldo: si no se asignaron enemigos explícitos en el Inspector, buscar enemigos activos en la zona
        if (_trackedCombatEnemies.Count == 0)
        {
            Health[] allHealths = FindObjectsByType<Health>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Vector3 referencePos = _playerCombat != null ? _playerCombat.transform.position : transform.position;
            float maxDistSqr = _fallbackZoneEnemyRadius * _fallbackZoneEnemyRadius;

            for (int i = 0; i < allHealths.Length; i++)
            {
                Health h = allHealths[i];
                if (h == null || h is PlayerHealth || h.CurrentHealth <= 0f)
                    continue;

                if ((h.transform.position - referencePos).sqrMagnitude <= maxDistSqr)
                {
                    _trackedCombatEnemies.Add(h);
                }
            }
        }

        for (int i = 0; i < _trackedCombatEnemies.Count; i++)
        {
            if (_trackedCombatEnemies[i] != null)
            {
                _trackedCombatEnemies[i].OnDeath += HandleTrackedCombatEnemyDeath;
            }
        }
    }

    private void UnsubscribeTrackedCombatEnemies()
    {
        for (int i = 0; i < _trackedCombatEnemies.Count; i++)
        {
            if (_trackedCombatEnemies[i] != null)
            {
                _trackedCombatEnemies[i].OnDeath -= HandleTrackedCombatEnemyDeath;
            }
        }
        _trackedCombatEnemies.Clear();
    }

    private void HandleTrackedCombatEnemyDeath()
    {
        if (CurrentPhase != TutorialPhase.Combat || _isCombatClosing)
            return;

        if (AreAllTrackedCombatEnemiesDead())
        {
            CloseCombatTutorialOnAllEnemiesDead();
        }
    }

    private void EvaluateCombatZoneEnemiesState()
    {
        if (_isCombatClosing || _trackedCombatEnemies.Count == 0)
            return;

        if (AreAllTrackedCombatEnemiesDead())
        {
            CloseCombatTutorialOnAllEnemiesDead();
        }
    }

    private bool AreAllTrackedCombatEnemiesDead()
    {
        if (_trackedCombatEnemies.Count == 0)
            return false;

        for (int i = 0; i < _trackedCombatEnemies.Count; i++)
        {
            Health enemy = _trackedCombatEnemies[i];
            if (enemy != null && enemy.gameObject.activeInHierarchy && enemy.CurrentHealth > 0f)
            {
                return false;
            }
        }

        return true;
    }

    private void CloseCombatTutorialOnAllEnemiesDead()
    {
        if (_isCombatClosing) return;

        _isCombatClosing = true;
        UnsubscribeTrackedCombatEnemies();
        ScheduleHidePanel(0.1f);
    }

    // =========================================================================
    // EVALUACIÓN DE OBJETIVOS POR FASE
    // =========================================================================

    private void EvaluateMovementTutorial()
    {
        if (_playerInputs == null || !_playerInputs.AreGameplayInputsEnabled) return;
        if (ShouldWaitForStandUp()) return;

        bool changed = false;
        bool isMoving = _playerInputs.MoveInput.sqrMagnitude > 0.05f;

        if (!_hasMoved && isMoving)
        {
            _hasMoved = true;
            changed = true;
        }

        if (!_hasRan && isMoving && _playerInputs.InputRun)
        {
            _hasRan = true;
            changed = true;
        }

        if (changed)
        {
            RefreshCurrentPhaseUI();
            CheckMovementCompletion();
        }
    }

    private void HandleDodge()
    {
        if (CurrentPhase != TutorialPhase.Movement) return;
        if (_playerInputs == null || !_playerInputs.AreGameplayInputsEnabled) return;
        if (ShouldWaitForStandUp()) return;

        if (!_hasDodged)
        {
            _hasDodged = true;
            RefreshCurrentPhaseUI();
            CheckMovementCompletion();
        }
    }

    private void CheckMovementCompletion()
    {
        if (_hasMoved && _hasRan && _hasDodged)
        {
            ScheduleHidePanel(_hideDelayAfterComplete);
        }
    }

    private void HandleMeleeHitEnemy(Health targetHealth, bool isHeavy)
    {
        if (CurrentPhase != TutorialPhase.Combat || _isCombatClosing) return;
        if (!IsValidTutorialEnemy(targetHealth)) return;

        bool changed = false;
        if (!isHeavy && !_hasHitLight)
        {
            _hasHitLight = true;
            changed = true;
        }
        else if (isHeavy && !_hasHitHeavy)
        {
            _hasHitHeavy = true;
            changed = true;
        }

        if (changed) CheckCombatCompletion();
    }

    private void HandleProjectileHitEnemy(Health targetHealth)
    {
        if (CurrentPhase != TutorialPhase.Combat || _isCombatClosing) return;
        if (!IsValidTutorialEnemy(targetHealth)) return;

        if (!_hasHitSkill0)
        {
            _hasHitSkill0 = true;
            CheckCombatCompletion();
        }
    }

    private void HandleAreaSkillHitEnemy(Health targetHealth)
    {
        if (CurrentPhase != TutorialPhase.Combat || _isCombatClosing) return;
        if (!IsValidTutorialEnemy(targetHealth)) return;

        if (!_hasHitSkill1)
        {
            _hasHitSkill1 = true;
            CheckCombatCompletion();
        }
    }

    private void HandleSwapSkill()
    {
        if (CurrentPhase != TutorialPhase.Combat || _isCombatClosing) return;

        if (!_hasSwappedSkill)
        {
            _hasSwappedSkill = true;
            CheckCombatCompletion();
        }
    }

    private bool IsValidTutorialEnemy(Health targetHealth)
    {
        if (targetHealth == null || targetHealth is PlayerHealth) return false;

        if (_trackedCombatEnemies.Count > 0)
        {
            return _trackedCombatEnemies.Contains(targetHealth);
        }

        return true;
    }

    private bool IsSpecialObjectiveCompleted()
    {
        return _requireBothSpecials ? (_hasHitSkill0 && _hasHitSkill1) : (_hasHitSkill0 || _hasHitSkill1);
    }

    private void CheckCombatCompletion()
    {
        if (_isCombatClosing) return;

        RefreshCurrentPhaseUI();

        if (AreAllTrackedCombatEnemiesDead())
        {
            CloseCombatTutorialOnAllEnemiesDead();
            return;
        }

        if (_hasHitLight && _hasHitHeavy && _hasSwappedSkill && IsSpecialObjectiveCompleted())
        {
            _isCombatClosing = true;
            UnsubscribeTrackedCombatEnemies();
            ScheduleHidePanel(_hideDelayAfterComplete);
        }
    }

    // =========================================================================
    // TUTORIAL DE INVENTARIO (SIN BLOQUEOS NI REPETICIONES)
    // =========================================================================

    private static bool IsInventoryCurrentlyOpen()
    {
        return UIManager.Instance != null && UIManager.Instance.CurrentState == GameState.Inventory;
    }

    private void EvaluateInventoryState()
    {
        bool isOpen = IsInventoryCurrentlyOpen();

        if (_inventoryStep == 0 && isOpen)
        {
            _inventoryStep = 1;
            RefreshCurrentPhaseUI();
        }
        else if (_inventoryStep == 1 && !isOpen)
        {
            // Si el jugador cierra el inventario antes de interactuar con un slot, regresar limpiamente al paso 0
            _inventoryStep = 0;
            RefreshCurrentPhaseUI();
        }
        else if (_inventoryStep == 2 && !isOpen && !_inventoryClosingFast)
        {
            // Si ya completó el tutorial y cierra el inventario, ocultar el recordatorio de inmediato
            _inventoryClosingFast = true;
            ScheduleHidePanel(0.15f);
        }
    }

    private void HandleInventorySlotAction(SelectedSlotType source, SelectedSlotType target, bool isDrag)
    {
        if (CurrentPhase != TutorialPhase.Inventory) return;
        if (source == SelectedSlotType.None || target == SelectedSlotType.None) return;
        if (_inventoryStep >= 2) return;

        // Cualquier movimiento o equipado válido (por Submit de mando, doble clic o arrastrar) completa el objetivo sin bloqueos
        _inventoryStep = 2;
        _inventoryTutorialCompleted = true;
        HideVisualPlaceholders();
        RefreshCurrentPhaseUI();
        ScheduleHidePanel(_armorReminderDuration);
    }

    // =========================================================================
    // SEÑALIZACIÓN VISUAL PLACEHOLDER (MARCO RESALTADO + FLECHA E INDICADOR)
    // =========================================================================

    private void BuildVisualPlaceholderOverlay()
    {
        GameObject canvasObj = new("TutorialPlaceholderCanvas");
        canvasObj.transform.SetParent(transform, false);

        _placeholderCanvas = canvasObj.AddComponent<Canvas>();
        _placeholderCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _placeholderCanvas.sortingOrder = 450;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        // Marco resaltado de 4 bordes alrededor del elemento objetivo
        GameObject frameObj = new("TutorialHighlightFrame");
        frameObj.transform.SetParent(canvasObj.transform, false);
        _highlightFrameRect = frameObj.AddComponent<RectTransform>();
        _highlightFrameRect.anchorMin = Vector2.zero;
        _highlightFrameRect.anchorMax = Vector2.zero;
        _highlightFrameRect.pivot = new Vector2(0.5f, 0.5f);

        string[] borderNames = { "TopBorder", "BottomBorder", "LeftBorder", "RightBorder" };
        for (int i = 0; i < 4; i++)
        {
            GameObject border = new(borderNames[i]);
            border.transform.SetParent(frameObj.transform, false);
            RectTransform rt = border.AddComponent<RectTransform>();
            Image img = border.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = _sourceHighlightColor;
            _highlightBorders[i] = img;

            switch (i)
            {
                case 0: // Top
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.sizeDelta = new Vector2(0f, _placeholderBorderThickness);
                    break;
                case 1: // Bottom
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.sizeDelta = new Vector2(0f, _placeholderBorderThickness);
                    break;
                case 2: // Left
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 0.5f);
                    rt.sizeDelta = new Vector2(_placeholderBorderThickness, 0f);
                    break;
                case 3: // Right
                    rt.anchorMin = new Vector2(1f, 0f);
                    rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 0.5f);
                    rt.sizeDelta = new Vector2(_placeholderBorderThickness, 0f);
                    break;
            }
        }

        // Etiqueta + flecha indicadora flotante
        GameObject badgeObj = new("TutorialActionBadge");
        badgeObj.transform.SetParent(canvasObj.transform, false);
        _highlightBadgeRect = badgeObj.AddComponent<RectTransform>();
        _highlightBadgeRect.anchorMin = Vector2.zero;
        _highlightBadgeRect.anchorMax = Vector2.zero;
        _highlightBadgeRect.pivot = new Vector2(0.5f, 0f);
        _highlightBadgeRect.sizeDelta = new Vector2(260f, 38f);

        _highlightBadgeBg = badgeObj.AddComponent<Image>();
        _highlightBadgeBg.raycastTarget = false;
        _highlightBadgeBg.color = new Color(0.08f, 0.08f, 0.1f, 0.9f);

        Outline badgeOutline = badgeObj.AddComponent<Outline>();
        badgeOutline.effectColor = _sourceHighlightColor;
        badgeOutline.effectDistance = new Vector2(2f, -2f);

        GameObject textObj = new("Label");
        textObj.transform.SetParent(badgeObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(8f, 2f);
        textRect.offsetMax = new Vector2(-8f, -2f);

        _highlightBadgeText = textObj.AddComponent<TextMeshProUGUI>();
        _highlightBadgeText.raycastTarget = false;
        _highlightBadgeText.alignment = TextAlignmentOptions.Center;
        _highlightBadgeText.fontSize = 15f;
        _highlightBadgeText.fontStyle = FontStyles.Bold;
        _highlightBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
        _highlightBadgeText.overflowMode = TextOverflowModes.Ellipsis;
        _highlightBadgeText.color = Color.white;

        if (_inventoryLinesTMP != null && _inventoryLinesTMP.Length > 0 && _inventoryLinesTMP[0] != null)
        {
            _highlightBadgeText.font = _inventoryLinesTMP[0].font;
        }

        HideVisualPlaceholders();
    }

    private void UpdateInventoryVisualPlaceholders()
    {
        if (_highlightFrameRect == null || _highlightBadgeRect == null)
            return;

        if (_inventoryStep >= 2)
        {
            HideVisualPlaceholders();
            return;
        }

        float scaleFactor = Mathf.Max(0.6f, Screen.height / 1080f);
        float pulse = 1f + (Mathf.Sin(Time.unscaledTime * 6.5f) * 0.05f);
        float bounceY = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5.5f)) * (8f * scaleFactor);

        if (_inventoryStep == 0)
        {
            // Paso 0: Inventario cerrado -> resaltar el contenedor del aviso con indicador claro de tecla/botón
            RectTransform step0Target = _inventoryContainer != null
                ? _inventoryContainer.GetComponent<RectTransform>()
                : (_tutorialPanel != null ? _tutorialPanel.GetComponent<RectTransform>() : null);

            if (step0Target == null || !step0Target.gameObject.activeInHierarchy ||
                !TryGetScreenRect(step0Target, out Vector2 center, out Vector2 size))
            {
                HideVisualPlaceholders();
                return;
            }

            SetHighlightColor(_sourceHighlightColor);
            _highlightFrameRect.gameObject.SetActive(true);
            _highlightFrameRect.anchoredPosition = center;
            _highlightFrameRect.sizeDelta = (size + new Vector2(16f, 12f) * scaleFactor) * pulse;

            string invKey = _playerInputs != null && _playerInputs.InputSystemAsset != null
                ? GetBindingDisplay(_playerInputs.InputSystemAsset.UI.OpenInventory, "Tab")
                : "Tab";

            _highlightBadgeRect.gameObject.SetActive(true);
            _highlightBadgeRect.sizeDelta = new Vector2(280f * scaleFactor, 36f * scaleFactor);
            _highlightBadgeText.fontSize = 15f * scaleFactor;
            _highlightBadgeText.text = $"▼ PULSA [{invKey}] : INVENTARIO";

            Vector2 badgePos = new(center.x, center.y + (size.y * 0.5f) + (10f * scaleFactor) + bounceY);
            _highlightBadgeRect.anchoredPosition = ClampBadgeToScreen(badgePos, _highlightBadgeRect.sizeDelta);
            return;
        }

        // Paso 1: Inventario abierto -> resaltar slot de origen (objeto) o slot destino (equipar/mover)
        if (_slotsUI == null)
            _slotsUI = FindAnyObjectByType<SlotsUI>(FindObjectsInactive.Include);

        if (_slotsUI == null)
        {
            HideVisualPlaceholders();
            return;
        }

        RectTransform slotRect = _slotsUI.GetRecommendedTutorialTargetRect(out bool isDestinationStep);
        if (slotRect == null || !slotRect.gameObject.activeInHierarchy ||
            !TryGetScreenRect(slotRect, out Vector2 slotCenter, out Vector2 slotSize))
        {
            HideVisualPlaceholders();
            return;
        }

        Color activeColor = isDestinationStep ? _targetHighlightColor : _sourceHighlightColor;
        SetHighlightColor(activeColor);

        _highlightFrameRect.gameObject.SetActive(true);
        _highlightFrameRect.anchoredPosition = slotCenter;
        _highlightFrameRect.sizeDelta = (slotSize + new Vector2(14f, 14f) * scaleFactor) * pulse;

        _highlightBadgeRect.gameObject.SetActive(true);
        _highlightBadgeRect.sizeDelta = new Vector2(270f * scaleFactor, 36f * scaleFactor);
        _highlightBadgeText.fontSize = 14.5f * scaleFactor;
        _highlightBadgeText.text = BuildInventoryActionBadgeLabel(isDestinationStep);

        float topY = slotCenter.y + (slotSize.y * 0.5f) + (12f * scaleFactor) + bounceY;
        if (topY + _highlightBadgeRect.sizeDelta.y > Screen.height - 16f)
        {
            // Si el slot está muy cerca del borde superior, colocar la etiqueta debajo apuntando hacia arriba
            topY = slotCenter.y - (slotSize.y * 0.5f) - _highlightBadgeRect.sizeDelta.y - (12f * scaleFactor) - bounceY;
            _highlightBadgeText.text = _highlightBadgeText.text.Replace("▼", "▲");
        }

        Vector2 finalBadgePos = new(slotCenter.x, topY);
        _highlightBadgeRect.anchoredPosition = ClampBadgeToScreen(finalBadgePos, _highlightBadgeRect.sizeDelta);
    }

    private string BuildInventoryActionBadgeLabel(bool isDestinationStep)
    {
        bool isGamepad = _playerInputs != null && _playerInputs.IsGamepadMode;
        bool isMobile = _playerInputs != null && _playerInputs.IsMobileMode;

        if (isGamepad)
        {
            string submitKey = _playerInputs.InputSystemAsset != null
                ? GetBindingDisplay(_playerInputs.InputSystemAsset.UI.Submit, "A")
                : "A";

            return isDestinationStep
                ? $"▼ PULSA [{submitKey}] : EQUIPAR AQUÍ"
                : $"▼ PULSA [{submitKey}] : SELECCIONAR";
        }

        if (isMobile)
        {
            return isDestinationStep
                ? "▼ TOCA O SUELTA AQUÍ"
                : "▼ TOCA O ARRASTRA OBJETO";
        }

        return isDestinationStep
            ? "▼ CLIC O SUELTA AQUÍ"
            : "▼ CLIC O ARRASTRA OBJETO";
    }

    private bool TryGetScreenRect(RectTransform target, out Vector2 screenCenter, out Vector2 screenSize)
    {
        screenCenter = Vector2.zero;
        screenSize = Vector2.zero;

        Canvas parentCanvas = target.GetComponentInParent<Canvas>();
        Camera uiCam = null;
        if (parentCanvas != null)
        {
            Canvas root = parentCanvas.rootCanvas;
            if (root.renderMode != RenderMode.ScreenSpaceOverlay)
                uiCam = root.worldCamera;
        }

        target.GetWorldCorners(_worldCornersBuffer);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(uiCam, _worldCornersBuffer[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(uiCam, _worldCornersBuffer[2]);

        for (int i = 0; i < 4; i++)
        {
            Vector2 pt = RectTransformUtility.WorldToScreenPoint(uiCam, _worldCornersBuffer[i]);
            min = Vector2.Min(min, pt);
            max = Vector2.Max(max, pt);
        }

        screenSize = max - min;
        if (screenSize.x < 2f || screenSize.y < 2f)
            return false;

        screenCenter = (min + max) * 0.5f;
        return true;
    }

    private static Vector2 ClampBadgeToScreen(Vector2 pos, Vector2 badgeSize)
    {
        float halfW = badgeSize.x * 0.5f;
        pos.x = Mathf.Clamp(pos.x, halfW + 12f, Mathf.Max(halfW + 12f, Screen.width - halfW - 12f));
        pos.y = Mathf.Clamp(pos.y, 12f, Mathf.Max(12f, Screen.height - badgeSize.y - 12f));
        return pos;
    }

    private void SetHighlightColor(Color color)
    {
        float thickness = Mathf.Max(2f, _placeholderBorderThickness * Mathf.Max(0.75f, Screen.height / 1080f));
        for (int i = 0; i < _highlightBorders.Length; i++)
        {
            if (_highlightBorders[i] == null) continue;
            _highlightBorders[i].color = color;

            RectTransform rt = _highlightBorders[i].rectTransform;
            if (i < 2)
                rt.sizeDelta = new Vector2(0f, thickness);
            else
                rt.sizeDelta = new Vector2(thickness, 0f);
        }

        if (_highlightBadgeBg != null && _highlightBadgeBg.TryGetComponent<Outline>(out var outline))
        {
            outline.effectColor = color;
        }
    }

    private void HideVisualPlaceholders()
    {
        if (_highlightFrameRect != null && _highlightFrameRect.gameObject.activeSelf)
            _highlightFrameRect.gameObject.SetActive(false);

        if (_highlightBadgeRect != null && _highlightBadgeRect.gameObject.activeSelf)
            _highlightBadgeRect.gameObject.SetActive(false);
    }

    // =========================================================================
    // ACTUALIZACIÓN DE CONTENEDORES Y TEXTOS POR FASE
    // =========================================================================

    private void RefreshCurrentPhaseUI()
    {
        UnbindAllTexts();
        SetActivePhaseContainer(CurrentPhase);

        TextMeshProUGUI[] activeLines = GetLinesArrayForPhase(CurrentPhase);
        if (activeLines == null || activeLines.Length == 0) return;

        for (int i = 0; i < activeLines.Length; i++)
        {
            if (activeLines[i] != null)
            {
                activeLines[i].gameObject.SetActive(false);
                activeLines[i].text = string.Empty;
            }
        }

        switch (CurrentPhase)
        {
            case TutorialPhase.Movement:
                SetLine(activeLines, 0, _movePrompt, _hasMoved);
                SetLine(activeLines, 1, _runPrompt, _hasRan);
                SetLine(activeLines, 2, _dodgePrompt, _hasDodged);
                break;

            case TutorialPhase.Combat:
                SetLine(activeLines, 0, _lightAttackPrompt, _hasHitLight);
                SetLine(activeLines, 1, _heavyAttackPrompt, _hasHitHeavy);
                SetLine(activeLines, 2, _swapSkillPrompt, _hasSwappedSkill);
                SetLine(activeLines, 3, _specialSkillPrompt, IsSpecialObjectiveCompleted());
                break;

            case TutorialPhase.Inventory:
                if (_inventoryStep == 0)
                {
                    SetLine(activeLines, 0, _openInventoryPrompt, false);
                }
                else if (_inventoryStep == 1)
                {
                    SetLine(activeLines, 0, _openInventoryPrompt, true);
                    SetLineForInventoryInteraction(activeLines, 1, isCompleted: false);
                }
                else
                {
                    SetLineForInventoryInteraction(activeLines, 0, isCompleted: true);
                    SetLine(activeLines, 1, _armorReminderPrompt, false);
                }
                break;
        }
    }

    private void SetLineForInventoryInteraction(TextMeshProUGUI[] targetArray, int lineIndex, bool isCompleted)
    {
        bool isGamepad = _playerInputs != null && _playerInputs.IsGamepadMode;
        if (isGamepad)
        {
            TutorialPromptEntry gamepadEntry = _clickSlotPrompt;
            if (gamepadEntry.LocalizedText == null || gamepadEntry.LocalizedText.IsEmpty)
            {
                gamepadEntry.FallbackText = "Selecciona el objeto resaltado con [{submit}] y equípalo con [{submit}] en el slot marcado";
            }
            SetLine(targetArray, lineIndex, gamepadEntry, isCompleted);
            return;
        }

        TutorialPromptEntry desktopEntry = _dragSlotPrompt;
        if (desktopEntry.LocalizedText == null || desktopEntry.LocalizedText.IsEmpty)
        {
            desktopEntry.FallbackText = "Haz clic o arrastra el objeto resaltado hacia el slot marcado para moverlo o equiparlo";
        }
        SetLine(targetArray, lineIndex, desktopEntry, isCompleted);
    }

    private void SetActivePhaseContainer(TutorialPhase phase)
    {
        if (_movementContainer != null)
            _movementContainer.SetActive(phase == TutorialPhase.Movement);

        if (_combatContainer != null)
            _combatContainer.SetActive(phase == TutorialPhase.Combat);

        if (_inventoryContainer != null)
            _inventoryContainer.SetActive(phase == TutorialPhase.Inventory);
    }

    private TextMeshProUGUI[] GetLinesArrayForPhase(TutorialPhase phase)
    {
        return phase switch
        {
            TutorialPhase.Movement => _movementLinesTMP,
            TutorialPhase.Combat => _combatLinesTMP,
            TutorialPhase.Inventory => _inventoryLinesTMP,
            _ => null
        };
    }

    private void SetLine(TextMeshProUGUI[] targetArray, int lineIndex, TutorialPromptEntry entry, bool isCompleted)
    {
        if (targetArray == null || lineIndex < 0 || lineIndex >= targetArray.Length) return;

        TextMeshProUGUI tmp = targetArray[lineIndex];
        if (tmp == null) return;

        tmp.gameObject.SetActive(true);
        tmp.color = isCompleted ? _completedTextColor : _pendingTextColor;

        if (LanguageManager.Instance != null && entry.LocalizedText != null && !entry.LocalizedText.IsEmpty)
        {
            LanguageManager.Instance.BindText(tmp, entry.LocalizedText, (localizedStr) =>
            {
                if (tmp != null)
                {
                    string formatted = ReplaceKeyPlaceholders(localizedStr);
                    tmp.text = isCompleted ? $"<s>{formatted}</s>" : formatted;
                }
            });
        }
        else
        {
            string formatted = ReplaceKeyPlaceholders(entry.FallbackText);
            tmp.text = isCompleted ? $"<s>{formatted}</s>" : formatted;
        }
    }

    private void UnbindAllTexts()
    {
        if (LanguageManager.Instance == null) return;

        UnbindTextArray(_movementLinesTMP);
        UnbindTextArray(_combatLinesTMP);
        UnbindTextArray(_inventoryLinesTMP);
    }

    private static void UnbindTextArray(TextMeshProUGUI[] lines)
    {
        if (lines == null) return;

        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] != null)
                LanguageManager.Instance.UnbindText(lines[i]);
        }
    }

    // =========================================================================
    // VISIBILIDAD DEL PANEL Y REEMPLAZO DE TECLAS
    // =========================================================================

    private void ShowPanel()
    {
        if (_tutorialPanel == null) return;

        _lastDeviceMode = _playerInputs != null ? _playerInputs.CurrentDeviceMode : "PC_KeyboardMouse";
        _tutorialPanel.SetActive(true);

        if (_canvasGroup != null)
        {
            LeanTween.cancel(_canvasGroup.gameObject);
            _canvasGroup.alpha = 0f;
            LeanTween.alphaCanvas(_canvasGroup, 1f, _fadeDuration)
                     .setEaseOutCubic()
                     .setIgnoreTimeScale(true);
        }
    }

    private void ScheduleHidePanel(float delay)
    {
        if (_sequenceCoroutine != null) StopCoroutine(_sequenceCoroutine);
        _sequenceCoroutine = StartCoroutine(HidePanelRoutine(delay));
    }

    private IEnumerator HidePanelRoutine(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        if (_canvasGroup != null)
        {
            LeanTween.cancel(_canvasGroup.gameObject);
            LeanTween.alphaCanvas(_canvasGroup, 0f, _fadeDuration)
                     .setEaseInCubic()
                     .setIgnoreTimeScale(true)
                     .setOnComplete(FinalizeHidePanel);
        }
        else
        {
            FinalizeHidePanel();
        }
    }

    private void FinalizeHidePanel()
    {
        HideVisualPlaceholders();
        CurrentPhase = TutorialPhase.None;
        UnbindAllTexts();
        SetActivePhaseContainer(TutorialPhase.None);

        if (_tutorialPanel != null)
            _tutorialPanel.SetActive(false);
    }

    private void ResetRoutineAndState()
    {
        _pendingPhaseAfterStandUp = TutorialPhase.None;
        _isCombatClosing = false;
        _inventoryClosingFast = false;

        if (_sequenceCoroutine != null)
        {
            StopCoroutine(_sequenceCoroutine);
            _sequenceCoroutine = null;
        }
    }

    private string ReplaceKeyPlaceholders(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (_playerInputs == null || _playerInputs.InputSystemAsset == null) return text;

        PlayerInputActions actions = _playerInputs.InputSystemAsset;

        if (text.Contains("{move}"))
            text = text.Replace("{move}", GetBindingDisplay(actions.Gameplay.Move, "WASD"));
        if (text.Contains("{run}"))
            text = text.Replace("{run}", GetBindingDisplay(actions.Gameplay.Run, "Shift"));
        if (text.Contains("{light}"))
            text = text.Replace("{light}", GetBindingDisplay(actions.Gameplay.LightAttack, "Clic Izq."));
        if (text.Contains("{heavy}"))
            text = text.Replace("{heavy}", GetBindingDisplay(actions.Gameplay.HeavyAttack, "Mantener Clic Izq."));
        if (text.Contains("{skill}"))
            text = text.Replace("{skill}", GetBindingDisplay(actions.Gameplay.Skill, "F"));
        if (text.Contains("{swap}"))
            text = text.Replace("{swap}", GetBindingDisplay(actions.Gameplay.Swap, "Q"));
        if (text.Contains("{dodge}"))
            text = text.Replace("{dodge}", GetBindingDisplay(actions.Gameplay.Dodge, "Espacio"));
        if (text.Contains("{block}"))
            text = text.Replace("{block}", GetBindingDisplay(actions.Gameplay.Block, "Clic Der."));
        if (text.Contains("{interact}"))
            text = text.Replace("{interact}", GetBindingDisplay(actions.Gameplay.Interact, "E"));
        if (text.Contains("{lockon}"))
            text = text.Replace("{lockon}", GetBindingDisplay(actions.Gameplay.LockOn, "Clic Central"));
        if (text.Contains("{inventory}"))
            text = text.Replace("{inventory}", GetBindingDisplay(actions.UI.OpenInventory, "Tab"));
        if (text.Contains("{submit}"))
            text = text.Replace("{submit}", GetBindingDisplay(actions.UI.Submit, "A"));

        return text;
    }

    private string GetBindingDisplay(InputAction action, string fallback)
    {
        if (action == null) return fallback;

        if (_playerInputs != null && _playerInputs.IsMobileMode)
        {
            return action.name switch
            {
                "Move" => "Joystick",
                "Run" => "Joystick al máx.",
                "LightAttack" => "Botón Ataque (Toque)",
                "HeavyAttack" => "Botón Ataque (Mantener)",
                "Skill" => "Botón Habilidad",
                "Swap" => "Botón Cambiar",
                "Dodge" => "Botón Esquivar",
                "Block" => "Botón Bloqueo",
                "Interact" => "Botón Interactuar",
                "LockOn" => "Botón Fijar",
                "OpenInventory" => "Botón Inventario",
                "Submit" => "Tocar",
                _ => fallback
            };
        }

        string controlScheme = _playerInputs.CurrentDeviceMode switch
        {
            "Mobile_Touch" => "Touch",
            "PC_Gamepad" => "Gamepad",
            _ => "KeyboardMouse",
        };

        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];

            if (binding.isComposite)
            {
                if (i + 1 < action.bindings.Count &&
                    action.bindings[i + 1].isPartOfComposite &&
                    action.bindings[i + 1].groups.Contains(controlScheme))
                {
                    return action.GetBindingDisplayString(i);
                }
            }
            else if (!binding.isPartOfComposite && binding.groups.Contains(controlScheme))
            {
                return action.GetBindingDisplayString(i);
            }
        }

        return fallback;
    }
}
