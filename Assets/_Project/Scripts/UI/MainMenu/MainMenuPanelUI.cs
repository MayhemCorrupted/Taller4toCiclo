using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MainMenuPanelUI : MonoBehaviour, IPanel
{
    [Header("Contenedores Principales")]
    [SerializeField] private GameObject _mainMenuContainer;
    [SerializeField] private GameObject _playRootContainer;
    [SerializeField] private GameObject _optionsRootContainer;

    [Header("Sub-contenedores de Opciones")]
    [Tooltip("Opcional: Si tienes un panel intermedio solo con los botones 'Audio' y 'Gráficos'.")]
    [SerializeField] private GameObject _optionsCategorySelectorContainer;
    [SerializeField] private GameObject _audioPanelContainer;
    [SerializeField] private GameObject _graphicsPanelContainer;

    [Header("Comportamiento de Apertura")]
    [Tooltip("True: Al entrar a Opciones abre Audio por defecto. False: Muestra primero el selector de categorías.")]
    [SerializeField] private bool _openAudioByDefault = true;

    [Header("Sub-panel de Créditos (Opcional)")]
    [SerializeField] private CreditsUI _creditsUI;

    public GameState PanelState => GameState.MainMenu;
    public bool RestrictPlayerActions => true;
    public bool HideHUDWhenOpen => true;

    public bool IsOpen =>
        IsActiveSafe(_mainMenuContainer) ||
        IsActiveSafe(_playRootContainer) ||
        IsActiveSafe(_optionsRootContainer) ||
        IsActiveSafe(_optionsCategorySelectorContainer) ||
        IsActiveSafe(_audioPanelContainer) ||
        IsActiveSafe(_graphicsPanelContainer);

    private void Awake()
    {
        if (_creditsUI == null)
            _creditsUI = GetComponentInChildren<CreditsUI>(true);

        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);
    }

    private void Start()
    {
        if (UIManager.Instance == null)
        {
            ShowMainMenu();
        }
        else if (UIManager.Instance.ActivePanel == null)
        {
            UIManager.Instance.OpenPanel(GameState.MainMenu, ignoreCooldown: true);
        }
    }

    private void OnDestroy()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.UnregisterPanel(this);
    }

    public void OpenPanel()
    {
        ShowMainMenu();
    }

    public void ClosePanel()
    {
        HideAllContainers();
        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelClosed(this);
    }

    /// <summary>
    /// Muestra el menú principal y oculta los contenedores de partida y opciones.
    /// </summary>
    public void ShowMainMenu()
    {
        SetActiveSafe(_mainMenuContainer, true);
        SetActiveSafe(_playRootContainer, false);
        SetActiveSafe(_optionsRootContainer, false);
        SetActiveSafe(_optionsCategorySelectorContainer, false);
        SetActiveSafe(_audioPanelContainer, false);
        SetActiveSafe(_graphicsPanelContainer, false);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);

        FocusFirstSelectableIn(_mainMenuContainer);
    }

    /// <summary>
    /// Cambia del menú principal al panel raíz de Slots y Nombre.
    /// </summary>
    public void OpenPlayPanel()
    {
        SetActiveSafe(_mainMenuContainer, false);
        SetActiveSafe(_optionsRootContainer, false);
        SetActiveSafe(_playRootContainer, true);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);

        FocusFirstSelectableIn(_playRootContainer);
    }

    /// <summary>
    /// Cierra el panel de Slots y regresa al menú principal.
    /// </summary>
    public void ClosePlayPanelToMainMenu()
    {
        ShowMainMenu();
    }

    /// <summary>
    /// Vincula este método al botón 'Opciones' del menú principal.
    /// </summary>
    public void OpenOptions()
    {
        SetActiveSafe(_mainMenuContainer, false);
        SetActiveSafe(_playRootContainer, false);
        SetActiveSafe(_optionsRootContainer, true);

        if (_openAudioByDefault)
        {
            OpenAudioOptions();
        }
        else
        {
            ShowOptionsCategorySelector();
        }

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);
    }

    /// <summary>
    /// Muestra el selector de categorías (Audio / Gráficos) ocultando los sub-paneles.
    /// </summary>
    public void ShowOptionsCategorySelector()
    {
        SetActiveSafe(_optionsRootContainer, true);
        SetActiveSafe(_optionsCategorySelectorContainer, true);
        SetActiveSafe(_audioPanelContainer, false);
        SetActiveSafe(_graphicsPanelContainer, false);
        FocusFirstSelectableIn(_optionsCategorySelectorContainer);
    }

    /// <summary>
    /// Vincula este método al botón 'Audio' dentro de Opciones.
    /// </summary>
    public void OpenAudioOptions()
    {
        SetActiveSafe(_optionsRootContainer, true);
        if (!_openAudioByDefault)
            SetActiveSafe(_optionsCategorySelectorContainer, false);

        SetActiveSafe(_audioPanelContainer, true);
        SetActiveSafe(_graphicsPanelContainer, false);
        FocusFirstSelectableIn(_audioPanelContainer);
    }
    /// <summary>
    /// Vincula este método al botón 'Gráficos' dentro de Opciones.
    /// </summary>
    public void OpenGraphicsOptions()
    {
        SetActiveSafe(_optionsRootContainer, true);
        if (!_openAudioByDefault)
            SetActiveSafe(_optionsCategorySelectorContainer, false);

        SetActiveSafe(_audioPanelContainer, false);
        SetActiveSafe(_graphicsPanelContainer, true);
        FocusFirstSelectableIn(_graphicsPanelContainer);
    }
    /// <summary>
    /// Vincula este método al botón 'Regresar' dentro de los sub-paneles de Audio o Gráficos.
    /// </summary>
    public void BackFromSubPanel()
    {
        if (!_openAudioByDefault && _optionsCategorySelectorContainer != null)
        {
            ShowOptionsCategorySelector();
        }
        else
        {
            CloseOptionsToMainMenu();
        }
    }
    /// <summary>
    /// Vincula este método al botón 'Regresar' general de Opciones hacia el Menú Principal.
    /// </summary>
    public void CloseOptionsToMainMenu()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.SaveAudioPreferences();

        if (GraphicsManager.Instance != null)
            GraphicsManager.Instance.SaveGraphicsPreferences();

        ShowMainMenu();
    }
    /// <summary>
    /// Vincula este método al botón 'Créditos' del menú principal.
    /// </summary>
    public void OpenCredits()
    {
        if (_creditsUI == null)
            _creditsUI = FindAnyObjectByType<CreditsUI>(FindObjectsInactive.Include);

        if (_creditsUI != null)
        {
            _creditsUI.OpenCredits();
        }
        else if (UIManager.Instance != null)
        {
            UIManager.Instance.OpenPanel(GameState.Credits, ignoreCooldown: true);
        }
    }

    /// <summary>
    /// Cierra el panel de Créditos y regresa al menú principal.
    /// </summary>
    public void CloseCreditsToMainMenu()
    {
        if (_creditsUI != null && _creditsUI.IsOpen)
        {
            _creditsUI.CloseCredits();
            return;
        }

        ShowMainMenu();
    }

    private void HideAllContainers()
    {
        SetActiveSafe(_mainMenuContainer, false);
        SetActiveSafe(_playRootContainer, false);
        SetActiveSafe(_optionsRootContainer, false);
        SetActiveSafe(_optionsCategorySelectorContainer, false);
        SetActiveSafe(_audioPanelContainer, false);
        SetActiveSafe(_graphicsPanelContainer, false);
    }
    private static bool IsActiveSafe(GameObject target)
    {
        return target != null && target.activeSelf;
    }

    public static void FocusFirstSelectableIn(GameObject container)
    {
        if (container == null || EventSystem.current == null) return;

        Selectable[] selectables = container.GetComponentsInChildren<Selectable>(false);
        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable s = selectables[i];
            if (s != null && s.gameObject.activeInHierarchy && s.IsInteractable() && s.navigation.mode != Navigation.Mode.None)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(s.gameObject);
                return;
            }
        }
    }
    private static void SetActiveSafe(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
            target.SetActive(active);
    }
}