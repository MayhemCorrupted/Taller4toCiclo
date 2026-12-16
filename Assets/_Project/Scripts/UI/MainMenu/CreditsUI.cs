using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[Serializable]
public class CreditsMemberEntry
{
    [Header("Datos del Integrante")]
    public string memberName;
    public string memberRole;
    public Sprite portraitSprite;

    [Header("Referencias UI")]
    public Button cardButton;
    public Image portraitImage;
    public Image portraitFrameImage;
    public Image ornamentalFrameImage;
    public TMP_Text nameText;
    public TMP_Text roleText;
}

public class CreditsUI : MonoBehaviour, IPanel
{
    private const int MembersPerColumn = 3;

    [Header("Panel y Navegación Principal")]
    [SerializeField] private GameObject _creditsPanelContainer;
    [SerializeField] private MainMenuPanelUI _mainMenuPanelUI;
    [SerializeField] private Button _openCreditsButton;
    [SerializeField] private Button _returnButton;

    [Header("Encabezado e Ícono Central")]
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private string _titleLabel = "LOS ARTÍFICES DE LA CONDENA";
    [SerializeField] private Image _centralIconImage;
    [SerializeField] private Sprite _centralIconSprite;
    [SerializeField] private TMP_Text _focusedDetailText;

    [Header("Integrantes — Columna Izquierda")]
    [SerializeField] private CreditsMemberEntry[] _leftColumnMembers = new CreditsMemberEntry[MembersPerColumn]
    {
        new() { memberName = "Leonardo Guillen", memberRole = "Gestor y Diseñador" },
        new() { memberName = "Alexander Salazar", memberRole = "Líder de Programación y Co-gestor" },
        new() { memberName = "Omar Quiñones", memberRole = "Diseñador" }
    };

    [Header("Integrantes — Columna Derecha")]
    [SerializeField] private CreditsMemberEntry[] _rightColumnMembers = new CreditsMemberEntry[MembersPerColumn]
    {
        new() { memberName = "Nander Melendez", memberRole = "Artista 3D" },
        new() { memberName = "Alejandro Ríos", memberRole = "Artista 3D" },
        new() { memberName = "Manuel García", memberRole = "Concept Artist" }
    };

    [Header("Colores de Texto, Marco y Retrato")]
    [SerializeField] private Color _normalNameColor = new(0.84f, 0.82f, 0.78f, 1f);
    [SerializeField] private Color _highlightedNameColor = new(0.99f, 0.93f, 0.78f, 1f);
    [SerializeField] private Color _normalRoleColor = new(0.62f, 0.60f, 0.56f, 1f);
    [SerializeField] private Color _highlightedRoleColor = new(0.90f, 0.72f, 0.36f, 1f);
    [SerializeField] private Color _normalFrameColor = new(0.82f, 0.80f, 0.78f, 1f);
    [SerializeField] private Color _highlightedFrameColor = new(1.0f, 0.90f, 0.65f, 1f);
    [SerializeField] private Color _portraitAssignedColor = Color.white;
    [SerializeField] private Color _portraitPlaceholderColor = new(0.08f, 0.07f, 0.07f, 0.85f);

    private readonly CreditsMemberCard[] _leftCards = new CreditsMemberCard[MembersPerColumn];
    private readonly CreditsMemberCard[] _rightCards = new CreditsMemberCard[MembersPerColumn];
    private GameObject _previousSelectedObject;

    public GameState PanelState => GameState.Credits;
    public bool IsOpen => _creditsPanelContainer != null && _creditsPanelContainer.activeSelf;
    public bool RestrictPlayerActions => true;
    public bool HideHUDWhenOpen => true;

    private void OnValidate()
    {
        ApplyStaticVisuals();
    }

    private void Awake()
    {
        if (_mainMenuPanelUI == null)
            _mainMenuPanelUI = FindAnyObjectByType<MainMenuPanelUI>(FindObjectsInactive.Include);

        BindColumnCards(_leftColumnMembers, _leftCards, columnOffset: 0);
        BindColumnCards(_rightColumnMembers, _rightCards, columnOffset: MembersPerColumn);
        ApplyStaticVisuals();

        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);
    }

    private void Start()
    {
        if (_openCreditsButton != null) _openCreditsButton.onClick.AddListener(OpenCredits);
        if (_returnButton != null) _returnButton.onClick.AddListener(CloseCredits);

        ConfigureExplicitNavigation();

        if (_creditsPanelContainer != null)
            _creditsPanelContainer.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_openCreditsButton != null) _openCreditsButton.onClick.RemoveListener(OpenCredits);
        if (_returnButton != null) _returnButton.onClick.RemoveListener(CloseCredits);

        if (UIManager.Instance != null)
            UIManager.Instance.UnregisterPanel(this);
    }

    public void OpenCredits()
    {
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            _previousSelectedObject = EventSystem.current.currentSelectedGameObject;
        else if (_openCreditsButton != null)
            _previousSelectedObject = _openCreditsButton.gameObject;

        if (UIManager.Instance != null)
            UIManager.Instance.OpenPanel(GameState.Credits, ignoreCooldown: true);
        else
            OpenPanel();
    }

    public void CloseCredits()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.OpenPanel(GameState.MainMenu, ignoreCooldown: true);
        }
        else
        {
            ClosePanel();
            if (_mainMenuPanelUI != null)
                _mainMenuPanelUI.ShowMainMenu();
        }

        RestoreMenuSelection();
    }

    public void OpenPanel()
    {
        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (_creditsPanelContainer != null && !_creditsPanelContainer.activeSelf)
            _creditsPanelContainer.SetActive(true);

        ApplyStaticVisuals();
        ResetAllMemberFocus();
        ConfigureExplicitNavigation();

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);

        FocusInitialElement();
    }

    public void ClosePanel()
    {
        GothicMenuSelectionFeedback.ResetUINavigationState();
        ResetAllMemberFocus();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (_creditsPanelContainer != null && _creditsPanelContainer.activeSelf)
            _creditsPanelContainer.SetActive(false);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelClosed(this);
    }

    internal void HandleMemberFocusChanged(int slotKey, bool isFocused)
    {
        if (!TryGetEntryAndCard(slotKey, out CreditsMemberEntry entry, out CreditsMemberCard card))
            return;

        bool activeFocus = isFocused || (card != null && card.IsFocused);
        ApplyMemberFocusVisual(entry, activeFocus, applyNameColor: false);

        if (_focusedDetailText != null)
        {
            if (activeFocus)
                _focusedDetailText.text = $"{entry.memberName} — {entry.memberRole}";
            else
                UpdateFocusedDetailFromCurrentSelection();
        }
    }

    private void BindColumnCards(CreditsMemberEntry[] entries, CreditsMemberCard[] cardBuffer, int columnOffset)
    {
        if (entries == null) return;

        for (int i = 0; i < entries.Length && i < cardBuffer.Length; i++)
        {
            CreditsMemberEntry entry = entries[i];
            if (entry == null || entry.cardButton == null) continue;

            if (!entry.cardButton.TryGetComponent<CreditsMemberCard>(out var card))
                card = entry.cardButton.gameObject.AddComponent<CreditsMemberCard>();

            card.Bind(this, columnOffset + i, entry.cardButton);
            cardBuffer[i] = card;
        }
    }

    private void ApplyStaticVisuals()
    {
        if (_titleText != null && !string.IsNullOrWhiteSpace(_titleLabel))
            _titleText.text = _titleLabel;

        if (_centralIconImage != null && _centralIconSprite != null)
        {
            _centralIconImage.sprite = _centralIconSprite;
            _centralIconImage.preserveAspect = true;
        }

        ApplyColumnStaticVisuals(_leftColumnMembers);
        ApplyColumnStaticVisuals(_rightColumnMembers);
    }

    private void ApplyColumnStaticVisuals(CreditsMemberEntry[] entries)
    {
        if (entries == null) return;

        for (int i = 0; i < entries.Length; i++)
        {
            CreditsMemberEntry entry = entries[i];
            if (entry == null) continue;

            if (entry.nameText != null)
                entry.nameText.text = entry.memberName;

            if (entry.roleText != null)
                entry.roleText.text = entry.memberRole;

            if (entry.portraitImage != null)
            {
                entry.portraitImage.sprite = entry.portraitSprite;
                entry.portraitImage.preserveAspect = true;
                entry.portraitImage.color = entry.portraitSprite != null
                    ? _portraitAssignedColor
                    : _portraitPlaceholderColor;
            }

            ApplyMemberFocusVisual(entry, isFocused: false);
        }
    }

    private void ApplyMemberFocusVisual(CreditsMemberEntry entry, bool isFocused, bool applyNameColor = true)
    {
        if (entry == null) return;

        if (entry.nameText != null && (applyNameColor || GothicMenuSelectionFeedback.Instance == null))
            entry.nameText.color = isFocused ? _highlightedNameColor : _normalNameColor;

        if (entry.roleText != null)
            entry.roleText.color = isFocused ? _highlightedRoleColor : _normalRoleColor;

        Color frameColor = isFocused ? _highlightedFrameColor : _normalFrameColor;

        if (entry.ornamentalFrameImage != null)
            entry.ornamentalFrameImage.color = frameColor;

        if (entry.portraitFrameImage != null)
            entry.portraitFrameImage.color = frameColor;
    }

    private void ResetAllMemberFocus()
    {
        ResetColumnFocus(_leftColumnMembers, _leftCards);
        ResetColumnFocus(_rightColumnMembers, _rightCards);

        if (_focusedDetailText != null)
            _focusedDetailText.text = string.Empty;
    }

    private void ResetColumnFocus(CreditsMemberEntry[] entries, CreditsMemberCard[] cards)
    {
        if (cards != null)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null)
                    cards[i].ResetFocusState();
            }
        }

        if (entries != null)
        {
            for (int i = 0; i < entries.Length; i++)
                ApplyMemberFocusVisual(entries[i], isFocused: false);
        }
    }

    private void UpdateFocusedDetailFromCurrentSelection()
    {
        if (_focusedDetailText == null) return;

        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null)
        {
            for (int i = 0; i < MembersPerColumn; i++)
            {
                if (TryGetEntryAndCard(i, out var leftEntry, out _) && leftEntry.cardButton != null && leftEntry.cardButton.gameObject == selected)
                {
                    _focusedDetailText.text = $"{leftEntry.memberName} — {leftEntry.memberRole}";
                    return;
                }

                if (TryGetEntryAndCard(MembersPerColumn + i, out var rightEntry, out _) && rightEntry.cardButton != null && rightEntry.cardButton.gameObject == selected)
                {
                    _focusedDetailText.text = $"{rightEntry.memberName} — {rightEntry.memberRole}";
                    return;
                }
            }
        }

        _focusedDetailText.text = string.Empty;
    }

    private void ConfigureExplicitNavigation()
    {
        for (int row = 0; row < MembersPerColumn; row++)
        {
            Button leftBtn = GetInteractableButton(_leftColumnMembers, row);
            Button rightBtn = GetInteractableButton(_rightColumnMembers, row);

            if (leftBtn != null)
            {
                Navigation nav = leftBtn.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = FindAdjacentButton(_leftColumnMembers, row - 1, -1);
                nav.selectOnDown = FindAdjacentButton(_leftColumnMembers, row + 1, +1) ?? _returnButton;
                nav.selectOnLeft = null;
                nav.selectOnRight = rightBtn;
                leftBtn.navigation = nav;
            }

            if (rightBtn != null)
            {
                Navigation nav = rightBtn.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = FindAdjacentButton(_rightColumnMembers, row - 1, -1);
                nav.selectOnDown = FindAdjacentButton(_rightColumnMembers, row + 1, +1) ?? _returnButton;
                nav.selectOnLeft = leftBtn;
                nav.selectOnRight = null;
                rightBtn.navigation = nav;
            }
        }

        if (_returnButton != null)
        {
            Button lastLeft = FindAdjacentButton(_leftColumnMembers, MembersPerColumn - 1, -1);
            Button lastRight = FindAdjacentButton(_rightColumnMembers, MembersPerColumn - 1, -1);

            Navigation nav = _returnButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = lastLeft != null ? lastLeft : lastRight;
            nav.selectOnDown = null;
            nav.selectOnLeft = lastLeft;
            nav.selectOnRight = lastRight;
            _returnButton.navigation = nav;
        }
    }

    private void FocusInitialElement()
    {
        if (EventSystem.current == null) return;

        Selectable initialTarget = FindAdjacentButton(_leftColumnMembers, 0, +1)
                                   ?? FindAdjacentButton(_rightColumnMembers, 0, +1)
                                   ?? _returnButton;

        if (initialTarget != null && initialTarget.gameObject.activeInHierarchy && initialTarget.IsInteractable())
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(initialTarget.gameObject);
        }
    }

    private void RestoreMenuSelection()
    {
        if (EventSystem.current == null) return;

        GameObject target = null;
        if (_openCreditsButton != null && _openCreditsButton.gameObject.activeInHierarchy && _openCreditsButton.IsInteractable())
        {
            target = _openCreditsButton.gameObject;
        }
        else if (_previousSelectedObject != null && _previousSelectedObject.activeInHierarchy)
        {
            target = _previousSelectedObject;
        }

        if (target != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target);
        }
    }

    private bool TryGetEntryAndCard(int slotKey, out CreditsMemberEntry entry, out CreditsMemberCard card)
    {
        if (slotKey >= 0 && slotKey < MembersPerColumn)
        {
            entry = _leftColumnMembers != null && slotKey < _leftColumnMembers.Length ? _leftColumnMembers[slotKey] : null;
            card = slotKey < _leftCards.Length ? _leftCards[slotKey] : null;
            return entry != null;
        }

        int rightIndex = slotKey - MembersPerColumn;
        if (rightIndex >= 0 && rightIndex < MembersPerColumn)
        {
            entry = _rightColumnMembers != null && rightIndex < _rightColumnMembers.Length ? _rightColumnMembers[rightIndex] : null;
            card = rightIndex < _rightCards.Length ? _rightCards[rightIndex] : null;
            return entry != null;
        }

        entry = null;
        card = null;
        return false;
    }

    private static Button GetInteractableButton(CreditsMemberEntry[] column, int row)
    {
        if (column == null || row < 0 || row >= column.Length) return null;
        CreditsMemberEntry entry = column[row];
        if (entry == null || entry.cardButton == null || !entry.cardButton.interactable) return null;
        return entry.cardButton;
    }

    private static Button FindAdjacentButton(CreditsMemberEntry[] column, int startRow, int step)
    {
        if (column == null) return null;

        for (int r = startRow; r >= 0 && r < column.Length; r += step)
        {
            Button btn = GetInteractableButton(column, r);
            if (btn != null)
                return btn;
        }

        return null;
    }
}
