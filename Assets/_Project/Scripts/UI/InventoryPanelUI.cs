using UnityEngine;
using UnityEngine.EventSystems;
public class InventoryPanelUI : MonoBehaviour, IPanel
{
    [Header("Configuración de Panel")]
    [SerializeField] private bool _restrictPlayerActions = true;
    [SerializeField] private bool _hideHUDWhenOpen = true;

    [Header("Referencias UI")]
    [SerializeField] private GameObject _inventoryPanel;
    [SerializeField] private GameObject _firstSelectedSlot;
    [SerializeField] private GameObject _renderPreviewCamera;
    public GameState PanelState => GameState.Inventory;
    public bool IsOpen => _inventoryPanel != null && _inventoryPanel.activeSelf;
    public bool RestrictPlayerActions => _restrictPlayerActions;
    public bool HideHUDWhenOpen => _hideHUDWhenOpen;
    private PlayerInputs _playerInputs;
    private void Awake()
    {
        _playerInputs = FindAnyObjectByType<PlayerInputs>();
        if (_inventoryPanel != null) _inventoryPanel.SetActive(false);
        if (_renderPreviewCamera != null) _renderPreviewCamera.SetActive(false);
    }
    private void OnEnable()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);
    }

    public void OpenPanel()
    {
        if (_playerInputs == null)
            _playerInputs = FindAnyObjectByType<PlayerInputs>();

        if (_playerInputs != null)
            _playerInputs.ResetContinuousInputs();

        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (_inventoryPanel != null) _inventoryPanel.SetActive(true);
        if (_renderPreviewCamera != null) _renderPreviewCamera.SetActive(true);

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            bool isMobile = _playerInputs != null && _playerInputs.IsMobileMode;
            if (!isMobile && _firstSelectedSlot != null)
                EventSystem.current.SetSelectedGameObject(_firstSelectedSlot);
        }

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);
    }

    public void ClosePanel()
    {
        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (_inventoryPanel != null) _inventoryPanel.SetActive(false);
        if (_renderPreviewCamera != null) _renderPreviewCamera.SetActive(false);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelClosed(this);
    }
}