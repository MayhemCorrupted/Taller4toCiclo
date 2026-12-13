using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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

    public enum ArrowSpriteOrientation
    {
        PointsDown = 0,
        PointsUp = 1,
        PointsRight = 2,
        PointsLeft = 3
    }

    [Header("Panel Principal y Tiempos")]
    [SerializeField] private GameObject _tutorialPanel;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private float _fadeDuration = 0.25f;
    [SerializeField] private float _hideDelayAfterComplete = 1.1f;
    [SerializeField] private float _armorReminderDuration = 4.0f;

    [Header("Tipografía Gótica del Tutorial")]
    [Tooltip("Fuente gótica para títulos de sección y cartelas de señalización (ej. CinzelRework).")]
    [SerializeField] private TMP_FontAsset _headerFontAsset;
    [Tooltip("Fuente gótica para las líneas de instrucción del tutorial (ej. TrajanPro-Regular SDF).")]
    [SerializeField] private TMP_FontAsset _bodyFontAsset;
    [SerializeField] private string _movementHeaderTitle = "MOVIMIENTO";
    [SerializeField] private string _combatHeaderTitle = "COMBATE";
    [SerializeField] private string _inventoryHeaderTitle = "INVENTARIO";
    [SerializeField] private float _headerFontSize = 19f;
    [SerializeField] private float _headerCharacterSpacing = 12f;
    [SerializeField] private float _calloutFontSize = 14.5f;

    [Header("Colores y Opacidad - Panel del Tutorial")]
    [Tooltip("Tinte base oscuro del fondo de las tarjetas del tutorial.")]
    [SerializeField] private Color _panelBaseTintColor = new(0.05f, 0.04f, 0.04f, 0.88f);
    [Tooltip("Tinte metálico/oro envejecido para el marco gótico y divisor del panel.")]
    [SerializeField] private Color _panelFrameTintColor = new(0.86f, 0.75f, 0.54f, 0.92f);
    [Tooltip("Color del encabezado gótico de la sección activa.")]
    [SerializeField] private Color _headerTitleColor = new(0.95f, 0.84f, 0.60f, 1.0f);
    [Tooltip("Color base para las instrucciones pendientes/activas.")]
    [SerializeField] private Color _pendingTextColor = new(0.92f, 0.88f, 0.80f, 1.0f);
    [Tooltip("Color de resaltado para teclas y botones de acción entre corchetes.")]
    [SerializeField] private Color _activeKeyHighlightColor = new(0.97f, 0.80f, 0.45f, 1.0f);
    [Tooltip("Color atenuado de ceniza/hierro para objetivos ya completados.")]
    [SerializeField] private Color _completedTextColor = new(0.54f, 0.51f, 0.46f, 0.72f);
    [Tooltip("Opacidad máxima del CanvasGroup principal del tutorial.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float _panelMaxOpacity = 1.0f;

    [Header("Colores y Opacidad - Señalización del Inventario")]
    [SerializeField] private bool _enableVisualPlaceholders = true;
    [Tooltip("Tinte base oscuro de la placa/cartela flotante de indicación.")]
    [SerializeField] private Color _calloutBaseTintColor = new(0.06f, 0.05f, 0.04f, 0.94f);
    [Tooltip("Color de resaltado gótico al señalar el objeto origen a seleccionar o abrir inventario.")]
    [SerializeField] private Color _sourceHighlightColor = new(0.90f, 0.75f, 0.44f, 0.96f);
    [Tooltip("Color de resaltado incandescente al señalar el slot destino donde equipar o soltar.")]
    [SerializeField] private Color _targetHighlightColor = new(1.00f, 0.90f, 0.66f, 1.00f);
    [Tooltip("Color de estado completado para elementos de señalización.")]
    [SerializeField] private Color _completedSignalColor = new(0.54f, 0.51f, 0.46f, 0.65f);
    [Tooltip("Tinte de brasa interior difuminada sobre el slot resaltado.")]
    [SerializeField] private Color _slotEmberGlowColor = new(0.84f, 0.58f, 0.22f, 0.28f);
    [Tooltip("Color del texto en la cartela indicadora del inventario.")]
    [SerializeField] private Color _calloutTextColor = new(0.96f, 0.91f, 0.80f, 1.00f);
    [Tooltip("Tinte de la flecha direccional e icono de acción (se modula con el color activo).")]
    [SerializeField] private Color _indicatorIconTintColor = new(0.98f, 0.86f, 0.58f, 1.00f);
    [Tooltip("Opacidad global de toda la capa de señalización visual del tutorial.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float _signalingOpacity = 0.96f;

    [Header("Sprites - Marcos, Iconos, Flechas y Ornamentos")]
    [Tooltip("Sprite opcional para el fondo interior de las tarjetas del tutorial.")]
    [SerializeField] private Sprite _panelBackgroundSprite;
    [Tooltip("Sprite del marco gótico de las tarjetas del tutorial (ej. StatsBG).")]
    [SerializeField] private Sprite _panelFrameSprite;
    [Tooltip("Sprite del divisor horizontal gótico bajo el encabezado (ej. StatsScreenIcons_32).")]
    [SerializeField] private Sprite _headerDividerSprite;
    [Tooltip("Sprite del marco gótico que envuelve el slot resaltado en el inventario (ej. InventoryRotboundv2_4).")]
    [SerializeField] private Sprite _slotHighlightFrameSprite;
    [Tooltip("Sprite del resplandor interior de brasa sobre el slot resaltado.")]
    [SerializeField] private Sprite _slotEmberGlowSprite;
    [Tooltip("Sprite de los remates laterales góticos en punta de lanza a izquierda y derecha del slot.")]
    [SerializeField] private Sprite _sideFinialSprite;
    [Tooltip("Sprite opcional de fondo para la cartela flotante de indicación.")]
    [SerializeField] private Sprite _calloutBackgroundSprite;
    [Tooltip("Sprite del marco gótico con filigrana de la cartela flotante (ej. MenuRotbound_12).")]
    [SerializeField] private Sprite _calloutFrameSprite;
    [Tooltip("Sprite de la flecha direccional que apunta hacia el slot o panel objetivo.")]
    [SerializeField] private Sprite _arrowIndicatorSprite;
    [Tooltip("Dirección hacia la que apunta originalmente el Sprite asignado en _arrowIndicatorSprite.")]
    [SerializeField] private ArrowSpriteOrientation _arrowSpriteBaseOrientation = ArrowSpriteOrientation.PointsRight;
    [Tooltip("Sprite del icono o emblema gótico junto al texto de la acción a realizar.")]
    [SerializeField] private Sprite _actionIconSprite;

    [Header("Referencias UI Image - Panel y Señalización (Editables)")]
    [Tooltip("Image de fondo del contenedor de Movimiento (se autodetecta si se deja vacío).")]
    [SerializeField] private Image _movementBackgroundImage;
    [SerializeField] private Image _movementFrameImage;
    [SerializeField] private Image _movementDividerImage;
    [Tooltip("Image de fondo del contenedor de Combate (se autodetecta si se deja vacío).")]
    [SerializeField] private Image _combatBackgroundImage;
    [SerializeField] private Image _combatFrameImage;
    [SerializeField] private Image _combatDividerImage;
    [Tooltip("Image de fondo del contenedor de Inventario (se autodetecta si se deja vacío).")]
    [SerializeField] private Image _inventoryBackgroundImage;
    [SerializeField] private Image _inventoryFrameImage;
    [SerializeField] private Image _inventoryDividerImage;
    [Tooltip("Referencias Image de la señalización de slots (puedes asignar Images propias o dejar que se generen automáticamente).")]
    [SerializeField] private Image _slotEmberGlowImage;
    [SerializeField] private Image _slotHighlightFrameImage;
    [SerializeField] private Image _leftFinialImage;
    [SerializeField] private Image _rightFinialImage;
    [SerializeField] private Image _calloutBackgroundImage;
    [SerializeField] private Image _calloutFrameImage;
    [SerializeField] private Image _directionalArrowImage;
    [SerializeField] private Image _actionIconImage;
    [SerializeField] private TextMeshProUGUI _calloutLabelTMP;

    [Header("Dimensiones y Animación de Señalización")]
    [SerializeField] private Vector2 _slotFramePadding = new(16f, 16f);
    [SerializeField] private Vector2 _calloutSize = new(330f, 44f);
    [SerializeField] private Vector2 _arrowSize = new(22f, 22f);
    [SerializeField] private Vector2 _finialSize = new(24f, 24f);
    [SerializeField] private Vector2 _actionIconSize = new(18f, 18f);
    [SerializeField] private float _pulseSpeed = 4.2f;
    [SerializeField] private float _arrowBobAmplitude = 6f;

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

    public TutorialPhase CurrentPhase { get; private set; } = TutorialPhase.None;

    private PlayerInputs _playerInputs;
    private PlayerAnimator _playerAnimator;
    private PlayerCombat _playerCombat;
    private WeaponHitbox _weaponHitbox;
    private SlotsUI _slotsUI;

    private readonly List<Health> _trackedCombatEnemies = new(8);
    private readonly Vector3[] _worldCornersBuffer = new Vector3[4];
    private static readonly Regex BracketKeyRegex = new(@"\[([^\[\]]+)\]", RegexOptions.Compiled);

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

    // Contenedores runtime de la capa de señalización gótica
    private Canvas _signalingCanvas;
    private CanvasGroup _signalingCanvasGroup;
    private RectTransform _slotHighlightRoot;
    private RectTransform _calloutRoot;
    private RectTransform _arrowRect;
    private RectTransform _leftFinialRect;
    private RectTransform _rightFinialRect;

    private TextMeshProUGUI _movementHeaderTMP;
    private TextMeshProUGUI _combatHeaderTMP;
    private TextMeshProUGUI _inventoryHeaderTMP;

    // Texturas y Sprites procedurales góticos de respaldo (usados solo si un Sprite en el Inspector está vacío)
    private Texture2D _fallbackVignetteTex;
    private Texture2D _fallbackFrameTex;
    private Texture2D _fallbackDividerTex;
    private Texture2D _fallbackFinialTex;
    private Texture2D _fallbackCrestTex;
    private Texture2D _fallbackArrowTex;

    private Sprite _fallbackVignetteSprite;
    private Sprite _fallbackFrameSprite;
    private Sprite _fallbackDividerSprite;
    private Sprite _fallbackFinialSprite;
    private Sprite _fallbackCrestSprite;
    private Sprite _fallbackArrowSprite;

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

        if (_canvasGroup != null)
        {
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
        }

        GenerateFallbackGothicSprites();
        ApplyGothicStylingToPhaseContainers();
        BuildOrBindSignalingOverlay();
        ApplySerializedVisualSettings();

        SetActivePhaseContainer(TutorialPhase.None);

        if (_tutorialPanel != null)
            _tutorialPanel.SetActive(false);
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            SyncSerializedContainerBackgroundsInEditor();
            return;
        }

        ApplySerializedVisualSettings();
        if (CurrentPhase != TutorialPhase.None)
            RefreshCurrentPhaseUI();
    }

    private void OnDestroy()
    {
        if (_fallbackVignetteTex != null) Destroy(_fallbackVignetteTex);
        if (_fallbackFrameTex != null) Destroy(_fallbackFrameTex);
        if (_fallbackDividerTex != null) Destroy(_fallbackDividerTex);
        if (_fallbackFinialTex != null) Destroy(_fallbackFinialTex);
        if (_fallbackCrestTex != null) Destroy(_fallbackCrestTex);
        if (_fallbackArrowTex != null) Destroy(_fallbackArrowTex);

        if (Instance == this)
            Instance = null;
    }

    private void ResolveReferences()
    {
        if (_playerInputs == null) _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_playerAnimator == null) _playerAnimator = FindAnyObjectByType<PlayerAnimator>(FindObjectsInactive.Include);
        if (_playerCombat == null) _playerCombat = FindAnyObjectByType<PlayerCombat>();
        if (_weaponHitbox == null) _weaponHitbox = FindAnyObjectByType<WeaponHitbox>(FindObjectsInactive.Include);
        if (_slotsUI == null) _slotsUI = FindAnyObjectByType<SlotsUI>(FindObjectsInactive.Include);

        ResolveDefaultTypographyIfUnassigned();
    }

    private void ResolveDefaultTypographyIfUnassigned()
    {
        if (_bodyFontAsset == null)
        {
            if (_movementLinesTMP != null && _movementLinesTMP.Length > 0 && _movementLinesTMP[0] != null)
                _bodyFontAsset = _movementLinesTMP[0].font;
            else if (_inventoryLinesTMP != null && _inventoryLinesTMP.Length > 0 && _inventoryLinesTMP[0] != null)
                _bodyFontAsset = _inventoryLinesTMP[0].font;
        }

        if (_headerFontAsset == null)
            _headerFontAsset = _bodyFontAsset;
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
    // TUTORIAL DE INVENTARIO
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
            _inventoryStep = 0;
            RefreshCurrentPhaseUI();
        }
        else if (_inventoryStep == 2 && !isOpen && !_inventoryClosingFast)
        {
            _inventoryClosingFast = true;
            ScheduleHidePanel(0.15f);
        }
    }

    private void HandleInventorySlotAction(SelectedSlotType source, SelectedSlotType target, bool isDrag)
    {
        if (CurrentPhase != TutorialPhase.Inventory) return;
        if (source == SelectedSlotType.None || target == SelectedSlotType.None) return;
        if (_inventoryStep >= 2) return;

        _inventoryStep = 2;
        _inventoryTutorialCompleted = true;
        HideVisualPlaceholders();
        RefreshCurrentPhaseUI();
        ScheduleHidePanel(_armorReminderDuration);
    }

    // =========================================================================
    // UNIFICACIÓN DE ESTÉTICA GÓTICA EN PANELES Y SEÑALIZACIÓN DEL TUTORIAL
    // =========================================================================

    private void SyncSerializedContainerBackgroundsInEditor()
    {
        if (_movementContainer != null && _movementBackgroundImage == null)
            _movementBackgroundImage = _movementContainer.GetComponent<Image>();
        if (_combatContainer != null && _combatBackgroundImage == null)
            _combatBackgroundImage = _combatContainer.GetComponent<Image>();
        if (_inventoryContainer != null && _inventoryBackgroundImage == null)
            _inventoryBackgroundImage = _inventoryContainer.GetComponent<Image>();
    }

    private void ApplyGothicStylingToPhaseContainers()
    {
        DecoratePhaseContainer(
            _movementContainer,
            _movementHeaderTitle,
            ref _movementBackgroundImage,
            ref _movementFrameImage,
            ref _movementDividerImage,
            out _movementHeaderTMP);

        DecoratePhaseContainer(
            _combatContainer,
            _combatHeaderTitle,
            ref _combatBackgroundImage,
            ref _combatFrameImage,
            ref _combatDividerImage,
            out _combatHeaderTMP);

        DecoratePhaseContainer(
            _inventoryContainer,
            _inventoryHeaderTitle,
            ref _inventoryBackgroundImage,
            ref _inventoryFrameImage,
            ref _inventoryDividerImage,
            out _inventoryHeaderTMP);
    }

    private void DecoratePhaseContainer(
        GameObject container,
        string headerTitle,
        ref Image bgImage,
        ref Image frameImage,
        ref Image dividerImage,
        out TextMeshProUGUI headerTMP)
    {
        headerTMP = null;
        if (container == null) return;

        if (bgImage == null)
            bgImage = container.GetComponent<Image>();

        if (bgImage != null)
            bgImage.raycastTarget = false;

        if (container.TryGetComponent<VerticalLayoutGroup>(out var layout))
        {
            layout.padding = new RectOffset(
                Mathf.Max(layout.padding.left, 22),
                Mathf.Max(layout.padding.right, 22),
                Mathf.Max(layout.padding.top, 46),
                Mathf.Max(layout.padding.bottom, 20));
            layout.spacing = Mathf.Max(layout.spacing, 8f);
        }

        // Marco gótico exterior (ignora el VerticalLayoutGroup)
        if (frameImage == null)
        {
            GameObject frameObj = new("GothicPanelFrame");
            frameObj.transform.SetParent(container.transform, false);

            LayoutElement le = frameObj.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            RectTransform rt = frameObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-4f, -4f);
            rt.offsetMax = new Vector2(4f, 4f);

            frameImage = frameObj.AddComponent<Image>();
            frameImage.raycastTarget = false;
        }

        // Encabezado gótico + divisor con diamante central (eco del menú principal y estadísticas)
        GameObject headerRoot = new("GothicHeaderOrnament");
        headerRoot.transform.SetParent(container.transform, false);
        LayoutElement headerLE = headerRoot.AddComponent<LayoutElement>();
        headerLE.ignoreLayout = true;

        RectTransform headerRect = headerRoot.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.anchoredPosition = new Vector2(0f, -10f);
        headerRect.sizeDelta = new Vector2(-28f, 34f);

        GameObject titleObj = new("HeaderTitleTMP");
        titleObj.transform.SetParent(headerRoot.transform, false);
        RectTransform titleRect = titleObj.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.25f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.offsetMin = Vector2.zero;
        titleRect.offsetMax = Vector2.zero;

        headerTMP = titleObj.AddComponent<TextMeshProUGUI>();
        headerTMP.raycastTarget = false;
        headerTMP.alignment = TextAlignmentOptions.Center;
        headerTMP.text = headerTitle;
        headerTMP.textWrappingMode = TextWrappingModes.NoWrap;

        if (dividerImage == null)
        {
            GameObject divObj = new("GothicHeaderDivider");
            divObj.transform.SetParent(headerRoot.transform, false);
            RectTransform divRect = divObj.AddComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0.08f, 0f);
            divRect.anchorMax = new Vector2(0.92f, 0f);
            divRect.pivot = new Vector2(0.5f, 0.5f);
            divRect.anchoredPosition = new Vector2(0f, 3f);
            divRect.sizeDelta = new Vector2(0f, 6f);

            dividerImage = divObj.AddComponent<Image>();
            dividerImage.raycastTarget = false;
        }
    }

    private void BuildOrBindSignalingOverlay()
    {
        GameObject canvasObj = new("TutorialGothicSignalingCanvas");
        canvasObj.transform.SetParent(transform, false);

        _signalingCanvas = canvasObj.AddComponent<Canvas>();
        _signalingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _signalingCanvas.sortingOrder = 450;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        _signalingCanvasGroup = canvasObj.AddComponent<CanvasGroup>();
        _signalingCanvasGroup.interactable = false;
        _signalingCanvasGroup.blocksRaycasts = false;
        _signalingCanvasGroup.alpha = _signalingOpacity;

        // 1. Contenedor de resaltado gótico del slot/objetivo
        GameObject slotRootObj = new("GothicSlotHighlightRoot");
        slotRootObj.transform.SetParent(canvasObj.transform, false);
        _slotHighlightRoot = slotRootObj.AddComponent<RectTransform>();
        _slotHighlightRoot.anchorMin = Vector2.zero;
        _slotHighlightRoot.anchorMax = Vector2.zero;
        _slotHighlightRoot.pivot = new Vector2(0.5f, 0.5f);

        if (_slotEmberGlowImage == null)
        {
            GameObject glowObj = new("SlotEmberGlow");
            glowObj.transform.SetParent(_slotHighlightRoot, false);
            RectTransform rt = glowObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);

            _slotEmberGlowImage = glowObj.AddComponent<Image>();
            _slotEmberGlowImage.raycastTarget = false;
        }

        if (_slotHighlightFrameImage == null)
        {
            GameObject frameObj = new("SlotGothicFiligreeFrame");
            frameObj.transform.SetParent(_slotHighlightRoot, false);
            RectTransform rt = frameObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _slotHighlightFrameImage = frameObj.AddComponent<Image>();
            _slotHighlightFrameImage.raycastTarget = false;
        }

        if (_leftFinialImage == null)
        {
            GameObject leftObj = new("LeftGothicFinial");
            leftObj.transform.SetParent(_slotHighlightRoot, false);
            _leftFinialRect = leftObj.AddComponent<RectTransform>();
            _leftFinialRect.anchorMin = new Vector2(0f, 0.5f);
            _leftFinialRect.anchorMax = new Vector2(0f, 0.5f);
            _leftFinialRect.pivot = new Vector2(1f, 0.5f);
            _leftFinialRect.sizeDelta = _finialSize;

            _leftFinialImage = leftObj.AddComponent<Image>();
            _leftFinialImage.raycastTarget = false;
            _leftFinialImage.preserveAspect = true;
        }
        else
        {
            _leftFinialRect = _leftFinialImage.rectTransform;
        }

        if (_rightFinialImage == null)
        {
            GameObject rightObj = new("RightGothicFinial");
            rightObj.transform.SetParent(_slotHighlightRoot, false);
            _rightFinialRect = rightObj.AddComponent<RectTransform>();
            _rightFinialRect.anchorMin = new Vector2(1f, 0.5f);
            _rightFinialRect.anchorMax = new Vector2(1f, 0.5f);
            _rightFinialRect.pivot = new Vector2(0f, 0.5f);
            _rightFinialRect.localScale = new Vector3(-1f, 1f, 1f);
            _rightFinialRect.sizeDelta = _finialSize;

            _rightFinialImage = rightObj.AddComponent<Image>();
            _rightFinialImage.raycastTarget = false;
            _rightFinialImage.preserveAspect = true;
        }
        else
        {
            _rightFinialRect = _rightFinialImage.rectTransform;
        }

        // 2. Cartela / placa gótica flotante con emblema y texto
        GameObject calloutObj = new("GothicCalloutPlaque");
        calloutObj.transform.SetParent(canvasObj.transform, false);
        _calloutRoot = calloutObj.AddComponent<RectTransform>();
        _calloutRoot.anchorMin = Vector2.zero;
        _calloutRoot.anchorMax = Vector2.zero;
        _calloutRoot.pivot = new Vector2(0.5f, 0.5f);
        _calloutRoot.sizeDelta = _calloutSize;

        if (_calloutBackgroundImage == null)
        {
            GameObject bgObj = new("CalloutObsidianBacking");
            bgObj.transform.SetParent(_calloutRoot, false);
            RectTransform rt = bgObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(10f, 3f);
            rt.offsetMax = new Vector2(-10f, -3f);

            _calloutBackgroundImage = bgObj.AddComponent<Image>();
            _calloutBackgroundImage.raycastTarget = false;
        }

        if (_calloutFrameImage == null)
        {
            GameObject plaqueFrameObj = new("CalloutGothicFrame");
            plaqueFrameObj.transform.SetParent(_calloutRoot, false);
            RectTransform rt = plaqueFrameObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _calloutFrameImage = plaqueFrameObj.AddComponent<Image>();
            _calloutFrameImage.raycastTarget = false;
        }

        if (_actionIconImage == null)
        {
            GameObject iconObj = new("CalloutActionCrestIcon");
            iconObj.transform.SetParent(_calloutRoot, false);
            RectTransform rt = iconObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(28f, 0f);
            rt.sizeDelta = _actionIconSize;

            _actionIconImage = iconObj.AddComponent<Image>();
            _actionIconImage.raycastTarget = false;
            _actionIconImage.preserveAspect = true;
        }

        if (_calloutLabelTMP == null)
        {
            GameObject labelObj = new("CalloutGothicLabelTMP");
            labelObj.transform.SetParent(_calloutRoot, false);
            RectTransform rt = labelObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(42f, 4f);
            rt.offsetMax = new Vector2(-22f, -4f);

            _calloutLabelTMP = labelObj.AddComponent<TextMeshProUGUI>();
            _calloutLabelTMP.raycastTarget = false;
            _calloutLabelTMP.alignment = TextAlignmentOptions.Center;
            _calloutLabelTMP.textWrappingMode = TextWrappingModes.NoWrap;
            _calloutLabelTMP.overflowMode = TextOverflowModes.Ellipsis;
        }

        // 3. Flecha direccional gótica independiente entre la placa y el slot
        if (_directionalArrowImage == null)
        {
            GameObject arrowObj = new("GothicDirectionalArrow");
            arrowObj.transform.SetParent(canvasObj.transform, false);
            _arrowRect = arrowObj.AddComponent<RectTransform>();
            _arrowRect.anchorMin = Vector2.zero;
            _arrowRect.anchorMax = Vector2.zero;
            _arrowRect.pivot = new Vector2(0.5f, 0.5f);
            _arrowRect.sizeDelta = _arrowSize;

            _directionalArrowImage = arrowObj.AddComponent<Image>();
            _directionalArrowImage.raycastTarget = false;
            _directionalArrowImage.preserveAspect = true;
        }
        else
        {
            _arrowRect = _directionalArrowImage.rectTransform;
        }

        HideVisualPlaceholders();
    }

    /// <summary>
    /// Aplica todos los Sprites, Colores, Fuentes y Opacidades serializados en el Inspector.
    /// Permite reemplazar cualquier Sprite o Color sin tocar código (incluso en caliente en Play Mode).
    /// </summary>
    public void ApplySerializedVisualSettings()
    {
        ResolveDefaultTypographyIfUnassigned();

        Sprite panelBgSpr = _panelBackgroundSprite != null ? _panelBackgroundSprite : _fallbackVignetteSprite;
        Sprite panelFrameSpr = _panelFrameSprite != null ? _panelFrameSprite : _fallbackFrameSprite;
        Sprite dividerSpr = _headerDividerSprite != null ? _headerDividerSprite : _fallbackDividerSprite;

        ApplyContainerVisuals(_movementBackgroundImage, _movementFrameImage, _movementDividerImage, _movementHeaderTMP, _movementHeaderTitle, panelBgSpr, panelFrameSpr, dividerSpr);
        ApplyContainerVisuals(_combatBackgroundImage, _combatFrameImage, _combatDividerImage, _combatHeaderTMP, _combatHeaderTitle, panelBgSpr, panelFrameSpr, dividerSpr);
        ApplyContainerVisuals(_inventoryBackgroundImage, _inventoryFrameImage, _inventoryDividerImage, _inventoryHeaderTMP, _inventoryHeaderTitle, panelBgSpr, panelFrameSpr, dividerSpr);

        ApplyBodyFontToLines(_movementLinesTMP);
        ApplyBodyFontToLines(_combatLinesTMP);
        ApplyBodyFontToLines(_inventoryLinesTMP);

        if (_signalingCanvasGroup != null)
            _signalingCanvasGroup.alpha = _signalingOpacity;

        if (_slotEmberGlowImage != null)
        {
            _slotEmberGlowImage.sprite = _slotEmberGlowSprite != null ? _slotEmberGlowSprite : _fallbackVignetteSprite;
            _slotEmberGlowImage.color = _slotEmberGlowColor;
        }

        if (_slotHighlightFrameImage != null)
        {
            _slotHighlightFrameImage.sprite = _slotHighlightFrameSprite != null ? _slotHighlightFrameSprite : _fallbackFrameSprite;
        }

        Sprite finialSpr = _sideFinialSprite != null ? _sideFinialSprite : _fallbackFinialSprite;
        if (_leftFinialImage != null) _leftFinialImage.sprite = finialSpr;
        if (_rightFinialImage != null) _rightFinialImage.sprite = finialSpr;

        if (_calloutBackgroundImage != null)
        {
            _calloutBackgroundImage.sprite = _calloutBackgroundSprite != null ? _calloutBackgroundSprite : _fallbackVignetteSprite;
            _calloutBackgroundImage.color = _calloutBaseTintColor;
        }

        if (_calloutFrameImage != null)
        {
            _calloutFrameImage.sprite = _calloutFrameSprite != null ? _calloutFrameSprite : _fallbackFrameSprite;
        }

        if (_directionalArrowImage != null)
        {
            _directionalArrowImage.sprite = _arrowIndicatorSprite != null ? _arrowIndicatorSprite : _fallbackArrowSprite;
        }

        if (_actionIconImage != null)
        {
            _actionIconImage.sprite = _actionIconSprite != null ? _actionIconSprite : _fallbackCrestSprite;
        }

        if (_calloutLabelTMP != null)
        {
            if (_headerFontAsset != null)
                _calloutLabelTMP.font = _headerFontAsset;
            _calloutLabelTMP.color = _calloutTextColor;
        }
    }

    private void ApplyContainerVisuals(
        Image bgImage,
        Image frameImage,
        Image dividerImage,
        TextMeshProUGUI headerTMP,
        string headerTitle,
        Sprite bgSprite,
        Sprite frameSprite,
        Sprite dividerSprite)
    {
        if (bgImage != null)
        {
            if (bgSprite != null) bgImage.sprite = bgSprite;
            bgImage.color = _panelBaseTintColor;
            bgImage.raycastTarget = false;
        }

        if (frameImage != null)
        {
            frameImage.sprite = frameSprite;
            frameImage.color = _panelFrameTintColor;
            frameImage.raycastTarget = false;
        }

        if (dividerImage != null)
        {
            dividerImage.sprite = dividerSprite;
            dividerImage.color = _panelFrameTintColor;
            dividerImage.raycastTarget = false;
        }

        if (headerTMP != null)
        {
            if (_headerFontAsset != null)
                headerTMP.font = _headerFontAsset;
            headerTMP.fontSize = _headerFontSize;
            headerTMP.characterSpacing = _headerCharacterSpacing;
            headerTMP.color = _headerTitleColor;
            headerTMP.text = headerTitle;
        }
    }

    private void ApplyBodyFontToLines(TextMeshProUGUI[] lines)
    {
        if (lines == null || _bodyFontAsset == null) return;

        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] != null)
            {
                lines[i].font = _bodyFontAsset;
                lines[i].raycastTarget = false;
            }
        }
    }

    private void UpdateInventoryVisualPlaceholders()
    {
        if (_slotHighlightRoot == null || _calloutRoot == null)
            return;

        if (_inventoryStep >= 2)
        {
            HideVisualPlaceholders();
            return;
        }

        if (_signalingCanvasGroup != null)
            _signalingCanvasGroup.alpha = _signalingOpacity;

        float scale = Mathf.Max(0.6f, Screen.height / 1080f);
        float wave = Mathf.Sin(Time.unscaledTime * _pulseSpeed);
        float wave01 = (wave + 1f) * 0.5f;
        float framePulse = 1f + (wave * 0.035f);
        float bobOffset = Mathf.Abs(wave) * (_arrowBobAmplitude * scale);

        if (_inventoryStep == 0)
        {
            RectTransform step0Target = _inventoryContainer != null
                ? _inventoryContainer.GetComponent<RectTransform>()
                : (_tutorialPanel != null ? _tutorialPanel.GetComponent<RectTransform>() : null);

            if (step0Target == null || !step0Target.gameObject.activeInHierarchy ||
                !TryGetScreenRect(step0Target, out Vector2 panelCenter, out Vector2 panelSize))
            {
                HideVisualPlaceholders();
                return;
            }

            string invKey = _playerInputs != null && _playerInputs.InputSystemAsset != null
                ? GetBindingDisplay(_playerInputs.InputSystemAsset.UI.OpenInventory, "Tab")
                : "Tab";

            PositionGothicSignalingElements(
                targetCenter: panelCenter,
                targetSize: panelSize,
                accentColor: _sourceHighlightColor,
                labelRichText: FormatCalloutActionText($"Pulsa [{invKey}] · Inventario"),
                scale: scale,
                framePulse: 1f + (wave * 0.015f),
                wave: wave,
                wave01: wave01,
                bobOffset: bobOffset,
                showSlotFrame: false);
            return;
        }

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

        Color activeAccent = isDestinationStep ? _targetHighlightColor : _sourceHighlightColor;
        string rawActionLabel = BuildInventoryActionBadgeLabel(isDestinationStep);

        PositionGothicSignalingElements(
            targetCenter: slotCenter,
            targetSize: slotSize,
            accentColor: activeAccent,
            labelRichText: FormatCalloutActionText(rawActionLabel),
            scale: scale,
            framePulse: framePulse,
            wave: wave,
            wave01: wave01,
            bobOffset: bobOffset,
            showSlotFrame: true);
    }

    private void PositionGothicSignalingElements(
        Vector2 targetCenter,
        Vector2 targetSize,
        Color accentColor,
        string labelRichText,
        float scale,
        float framePulse,
        float wave,
        float wave01,
        float bobOffset,
        bool showSlotFrame)
    {
        // 1. Marco gótico y halo de brasa alrededor del slot
        if (_slotHighlightRoot.gameObject.activeSelf != showSlotFrame)
            _slotHighlightRoot.gameObject.SetActive(showSlotFrame);

        if (showSlotFrame)
        {
            _slotHighlightRoot.anchoredPosition = targetCenter;
            _slotHighlightRoot.sizeDelta = (targetSize + (_slotFramePadding * scale)) * framePulse;

            if (_slotHighlightFrameImage != null)
            {
                _slotHighlightFrameImage.sprite = _slotHighlightFrameSprite != null ? _slotHighlightFrameSprite : _fallbackFrameSprite;
                _slotHighlightFrameImage.color = accentColor;
            }

            if (_slotEmberGlowImage != null)
            {
                _slotEmberGlowImage.sprite = _slotEmberGlowSprite != null ? _slotEmberGlowSprite : _fallbackVignetteSprite;
                Color glow = _slotEmberGlowColor;
                glow.a *= Mathf.Lerp(0.75f, 1.15f, wave01);
                _slotEmberGlowImage.color = glow;
            }

            float finialBreath = wave * (3.5f * scale);
            Vector2 scaledFinial = _finialSize * scale;
            Sprite finialSpr = _sideFinialSprite != null ? _sideFinialSprite : _fallbackFinialSprite;

            if (_leftFinialRect != null && _leftFinialImage != null)
            {
                _leftFinialRect.sizeDelta = scaledFinial;
                _leftFinialRect.anchoredPosition = new Vector2(-(5f * scale) - finialBreath, 0f);
                _leftFinialImage.sprite = finialSpr;
                _leftFinialImage.color = accentColor;
            }

            if (_rightFinialRect != null && _rightFinialImage != null)
            {
                _rightFinialRect.sizeDelta = scaledFinial;
                _rightFinialRect.anchoredPosition = new Vector2((5f * scale) + finialBreath, 0f);
                _rightFinialImage.sprite = finialSpr;
                _rightFinialImage.color = accentColor;
            }
        }

        // 2. Placa gótica flotante + Flecha direccional
        Vector2 scaledCalloutSize = _calloutSize * scale;
        Vector2 scaledArrowSize = _arrowSize * scale;
        float arrowGap = 8f * scale;
        float plaqueGapFromArrow = 6f * scale;

        float topArrowY = targetCenter.y + (targetSize.y * 0.5f) + arrowGap + (scaledArrowSize.y * 0.5f) + bobOffset;
        float topPlaqueCenterY = topArrowY + (scaledArrowSize.y * 0.5f) + plaqueGapFromArrow + (scaledCalloutSize.y * 0.5f);

        bool placeAbove = (topPlaqueCenterY + (scaledCalloutSize.y * 0.5f)) <= (Screen.height - 14f);
        float finalArrowY;
        float finalPlaqueY;

        if (placeAbove)
        {
            finalArrowY = topArrowY;
            finalPlaqueY = topPlaqueCenterY;
        }
        else
        {
            finalArrowY = targetCenter.y - (targetSize.y * 0.5f) - arrowGap - (scaledArrowSize.y * 0.5f) - bobOffset;
            finalPlaqueY = finalArrowY - (scaledArrowSize.y * 0.5f) - plaqueGapFromArrow - (scaledCalloutSize.y * 0.5f);
        }

        // Cartela gótica
        if (!_calloutRoot.gameObject.activeSelf)
            _calloutRoot.gameObject.SetActive(true);

        _calloutRoot.sizeDelta = scaledCalloutSize;
        Vector2 clampedPlaqueCenter = ClampCenterToScreen(new Vector2(targetCenter.x, finalPlaqueY), scaledCalloutSize);
        _calloutRoot.anchoredPosition = clampedPlaqueCenter;

        if (_calloutBackgroundImage != null)
        {
            _calloutBackgroundImage.sprite = _calloutBackgroundSprite != null ? _calloutBackgroundSprite : _fallbackVignetteSprite;
            _calloutBackgroundImage.color = _calloutBaseTintColor;
        }

        if (_calloutFrameImage != null)
        {
            _calloutFrameImage.sprite = _calloutFrameSprite != null ? _calloutFrameSprite : _fallbackFrameSprite;
            _calloutFrameImage.color = accentColor;
        }

        Color iconColor = Color.Lerp(_indicatorIconTintColor, accentColor, 0.5f);
        if (_actionIconImage != null)
        {
            _actionIconImage.sprite = _actionIconSprite != null ? _actionIconSprite : _fallbackCrestSprite;
            _actionIconImage.color = iconColor;
            _actionIconImage.rectTransform.sizeDelta = _actionIconSize * scale;
            _actionIconImage.rectTransform.anchoredPosition = new Vector2(28f * scale, 0f);
        }

        if (_calloutLabelTMP != null)
        {
            if (_headerFontAsset != null)
                _calloutLabelTMP.font = _headerFontAsset;
            _calloutLabelTMP.fontSize = _calloutFontSize * scale;
            _calloutLabelTMP.characterSpacing = 3.5f;
            _calloutLabelTMP.color = _calloutTextColor;
            _calloutLabelTMP.text = labelRichText;
        }

        // Flecha direccional gótica apuntando al objetivo
        if (_directionalArrowImage != null && _arrowRect != null)
        {
            if (!_directionalArrowImage.gameObject.activeSelf)
                _directionalArrowImage.gameObject.SetActive(true);

            bool usingCustomArrow = _arrowIndicatorSprite != null;
            _directionalArrowImage.sprite = usingCustomArrow ? _arrowIndicatorSprite : _fallbackArrowSprite;
            _directionalArrowImage.color = iconColor;

            _arrowRect.sizeDelta = scaledArrowSize;
            _arrowRect.anchoredPosition = new Vector2(Mathf.Clamp(targetCenter.x, 24f, Screen.width - 24f), finalArrowY);

            ArrowSpriteOrientation baseOrientation = usingCustomArrow
                ? _arrowSpriteBaseOrientation
                : ArrowSpriteOrientation.PointsDown;

            float zAngle = GetArrowRotationZ(baseOrientation, pointDownward: placeAbove);
            _arrowRect.localRotation = Quaternion.Euler(0f, 0f, zAngle);
        }
    }

    private static float GetArrowRotationZ(ArrowSpriteOrientation baseOrientation, bool pointDownward)
    {
        // Queremos apuntar hacia ABAJO (-Y) cuando la placa está arriba del slot, o hacia ARRIBA (+Y) cuando está debajo
        float angleToPointDown = baseOrientation switch
        {
            ArrowSpriteOrientation.PointsDown => 0f,
            ArrowSpriteOrientation.PointsUp => 180f,
            ArrowSpriteOrientation.PointsRight => -90f,
            ArrowSpriteOrientation.PointsLeft => 90f,
            _ => 0f
        };

        return pointDownward ? angleToPointDown : (angleToPointDown + 180f);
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
                ? $"Pulsa [{submitKey}] · Equipar Aquí"
                : $"Pulsa [{submitKey}] · Seleccionar";
        }

        if (isMobile)
        {
            return isDestinationStep
                ? "Suelta o Toca · Equipar Aquí"
                : "Toca o Arrastra · Objeto";
        }

        return isDestinationStep
            ? "Clic o Suelta · Equipar Aquí"
            : "Clic o Arrastra · Objeto";
    }

    private string FormatCalloutActionText(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        string keyHex = ColorUtility.ToHtmlStringRGBA(_activeKeyHighlightColor);
        return BracketKeyRegex.Replace(raw, $"<color=#{keyHex}>[$1]</color>");
    }

    private string FormatGothicInstructionLine(string rawText, bool isCompleted)
    {
        if (string.IsNullOrEmpty(rawText)) return string.Empty;

        if (isCompleted)
        {
            return $"✦  <s>{rawText}</s>";
        }

        string keyHex = ColorUtility.ToHtmlStringRGBA(_activeKeyHighlightColor);
        string highlightedKeys = BracketKeyRegex.Replace(rawText, $"<color=#{keyHex}>[$1]</color>");
        return $"<color=#{keyHex}>❖</color>  {highlightedKeys}";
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

    private static Vector2 ClampCenterToScreen(Vector2 center, Vector2 boxSize)
    {
        float halfW = boxSize.x * 0.5f;
        float halfH = boxSize.y * 0.5f;
        center.x = Mathf.Clamp(center.x, halfW + 12f, Mathf.Max(halfW + 12f, Screen.width - halfW - 12f));
        center.y = Mathf.Clamp(center.y, halfH + 12f, Mathf.Max(halfH + 12f, Screen.height - halfH - 12f));
        return center;
    }

    private void HideVisualPlaceholders()
    {
        if (_slotHighlightRoot != null && _slotHighlightRoot.gameObject.activeSelf)
            _slotHighlightRoot.gameObject.SetActive(false);

        if (_calloutRoot != null && _calloutRoot.gameObject.activeSelf)
            _calloutRoot.gameObject.SetActive(false);

        if (_directionalArrowImage != null && _directionalArrowImage.gameObject.activeSelf)
            _directionalArrowImage.gameObject.SetActive(false);
    }

    // =========================================================================
    // GENERACIÓN DE SPRITES GÓTICOS DE RESPALDO (SI UN CAMPO SPRITE ESTÁ VACÍO)
    // =========================================================================

    private void GenerateFallbackGothicSprites()
    {
        _fallbackVignetteTex = BuildSoftObsidianBackingTexture(64, 64);
        _fallbackVignetteSprite = Sprite.Create(_fallbackVignetteTex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));

        _fallbackFrameTex = BuildGothicFiligreeFrameTexture(96, 96);
        _fallbackFrameSprite = Sprite.Create(_fallbackFrameTex, new Rect(0, 0, 96, 96), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));

        _fallbackDividerTex = BuildGothicDividerTexture(128, 12);
        _fallbackDividerSprite = Sprite.Create(_fallbackDividerTex, new Rect(0, 0, 128, 12), new Vector2(0.5f, 0.5f));

        _fallbackFinialTex = BuildGothicSpearFinialTexture(48);
        _fallbackFinialSprite = Sprite.Create(_fallbackFinialTex, new Rect(0, 0, 48, 48), new Vector2(0.5f, 0.5f));

        _fallbackCrestTex = BuildGothicFourPointCrestTexture(32);
        _fallbackCrestSprite = Sprite.Create(_fallbackCrestTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));

        _fallbackArrowTex = BuildGothicDownArrowTexture(48);
        _fallbackArrowSprite = Sprite.Create(_fallbackArrowTex, new Rect(0, 0, 48, 48), new Vector2(0.5f, 0.5f));
    }

    private static Texture2D BuildSoftObsidianBackingTexture(int w, int h)
    {
        Texture2D tex = CreateCleanTexture(w, h);
        Color[] pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float ey = Mathf.Min(y, h - 1 - y) / 6f;
            for (int x = 0; x < w; x++)
            {
                float ex = Mathf.Min(x, w - 1 - x) / 6f;
                float edgeAlpha = Mathf.Clamp01(Mathf.Min(ex, ey));
                pixels[(y * w) + x] = new Color(1f, 1f, 1f, edgeAlpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildGothicFiligreeFrameTexture(int w, int h)
    {
        Texture2D tex = CreateCleanTexture(w, h);
        Color[] pixels = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int distL = x;
                int distR = w - 1 - x;
                int distB = y;
                int distT = h - 1 - y;
                int minEdge = Mathf.Min(Mathf.Min(distL, distR), Mathf.Min(distB, distT));
                int cornerDist = Mathf.Min(distL, distR) + Mathf.Min(distB, distT);

                float alpha = 0f;
                // Línea exterior fina + segunda filigrana interior estilo herrería gótica
                if (minEdge >= 2 && minEdge <= 3)
                    alpha = 0.95f;
                else if (minEdge == 6 && cornerDist > 12)
                    alpha = 0.42f;

                // Ornamento romboidal en las 4 esquinas
                int cx = distL < distR ? 5 : w - 6;
                int cy = distB < distT ? 5 : h - 6;
                float dCorner = Mathf.Abs(x - cx) + Mathf.Abs(y - cy);
                if (dCorner <= 5f && dCorner >= 2.5f)
                    alpha = Mathf.Max(alpha, 1f);

                pixels[(y * w) + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildGothicDividerTexture(int w, int h)
    {
        Texture2D tex = CreateCleanTexture(w, h);
        Color[] pixels = new Color[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs(x - cx) / cx;
                float dy = Mathf.Abs(y - cy);
                float lineAlpha = Mathf.Clamp01(1.3f - dy) * Mathf.SmoothStep(1f, 0f, nx);

                float diamond = (Mathf.Abs(x - cx) / 5.5f) + (dy / 4.5f);
                float starAlpha = Mathf.Clamp01((1.05f - diamond) / 0.25f);

                pixels[(y * w) + x] = new Color(1f, 1f, 1f, Mathf.Max(lineAlpha, starAlpha));
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildGothicSpearFinialTexture(int size)
    {
        Texture2D tex = CreateCleanTexture(size, size);
        Color[] pixels = new Color[size * size];
        float cx = size * 0.42f;
        float cy = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - cx) / (size * 0.5f);
                float dy = Mathf.Abs(y - cy) / (size * 0.5f);
                float alpha = 0f;

                float halfLen = dx >= 0f ? 1.0f : 0.65f;
                float nx = Mathf.Abs(dx) / halfLen;
                if (nx <= 1f)
                {
                    float halfThick = Mathf.Lerp(0.20f, 0f, Mathf.Pow(nx, 0.7f));
                    if (dy <= halfThick + 0.04f)
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((halfThick + 0.04f - dy) / 0.06f));
                }

                float ny = dy / 0.70f;
                if (ny <= 1f)
                {
                    float vThick = Mathf.Lerp(0.14f, 0f, Mathf.Pow(ny, 0.65f));
                    if (Mathf.Abs(dx) <= vThick + 0.04f)
                        alpha = Mathf.Max(alpha, Mathf.Clamp01((vThick + 0.04f - Mathf.Abs(dx)) / 0.06f));
                }

                float diamond = (Mathf.Abs(dx) * 1.2f) + (dy * 1.35f);
                if (diamond < 0.16f)
                    alpha *= 0.2f;

                pixels[(y * size) + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildGothicFourPointCrestTexture(int size)
    {
        Texture2D tex = CreateCleanTexture(size, size);
        Color[] pixels = new Color[size * size];
        float c = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - c) / c;
                float dy = Mathf.Abs(y - c) / c;
                float star = Mathf.Pow(dx, 0.55f) + Mathf.Pow(dy, 0.55f);
                float alpha = Mathf.Clamp01((1.02f - star) / 0.18f);
                pixels[(y * size) + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildGothicDownArrowTexture(int size)
    {
        Texture2D tex = CreateCleanTexture(size, size);
        Color[] pixels = new Color[size * size];
        float cx = (size - 1) * 0.5f;

        // Punta de lanza gótica calada apuntando hacia abajo (y = 0)
        for (int y = 0; y < size; y++)
        {
            float ny = y / (float)(size - 1); // 0 = punta inferior, 1 = cola superior
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - cx) / (size * 0.5f);
                float maxHalfW = ny <= 0.72f
                    ? Mathf.Lerp(0.02f, 0.62f, Mathf.Pow(ny / 0.72f, 0.8f))
                    : Mathf.Lerp(0.62f, 0.16f, (ny - 0.72f) / 0.28f);

                float alpha = 0f;
                if (dx <= maxHalfW + 0.05f)
                {
                    alpha = Mathf.Clamp01((maxHalfW + 0.05f - dx) / 0.07f);
                    // Calado interior gótico
                    float innerW = maxHalfW * 0.45f;
                    if (ny > 0.28f && ny < 0.75f && dx < innerW)
                        alpha *= 0.22f;
                }

                pixels[(y * size) + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateCleanTexture(int width, int height)
    {
        return new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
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
        if (_bodyFontAsset != null)
            tmp.font = _bodyFontAsset;

        tmp.color = isCompleted ? _completedTextColor : _pendingTextColor;

        if (LanguageManager.Instance != null && entry.LocalizedText != null && !entry.LocalizedText.IsEmpty)
        {
            LanguageManager.Instance.BindText(tmp, entry.LocalizedText, (localizedStr) =>
            {
                if (tmp != null)
                {
                    string formatted = ReplaceKeyPlaceholders(localizedStr);
                    tmp.text = FormatGothicInstructionLine(formatted, isCompleted);
                }
            });
        }
        else
        {
            string formatted = ReplaceKeyPlaceholders(entry.FallbackText);
            tmp.text = FormatGothicInstructionLine(formatted, isCompleted);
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
            LeanTween.alphaCanvas(_canvasGroup, _panelMaxOpacity, _fadeDuration)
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
