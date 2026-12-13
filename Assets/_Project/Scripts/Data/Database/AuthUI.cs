using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class AuthUI : MonoBehaviour, IPanel
{
    [Header("Referencias Generales")]
    [SerializeField] private MainMenuPanelUI _mainMenuPanelUI;
    [SerializeField] private MainMenuSaveUI _mainMenuSaveUI;
    [SerializeField] private GameObject _authPanelContainer;
    [SerializeField] private GameObject _mainMenuContainer;

    [Header("Inputs de Registro y Offline")]
    [SerializeField] private TMP_InputField _usernameInput;
    [SerializeField] private TMP_InputField _passwordInput;
    [SerializeField] private Button _loginButton;
    [SerializeField] private Button _registerButton;
    [SerializeField] private Button _offlineButton;
    [SerializeField] private Button _switchAccountButton;
    [SerializeField] private TMP_Text _authStatusText;
    [SerializeField] private TMP_Text _loggedUserLabel;
    private bool _isBusy;
    public GameState PanelState => GameState.Account;
    public bool IsOpen => _authPanelContainer != null && _authPanelContainer.activeSelf;
    public bool RestrictPlayerActions => true;
    public bool HideHUDWhenOpen => true;
    private void Awake()
    {
        if (_mainMenuPanelUI == null)
            _mainMenuPanelUI = FindAnyObjectByType<MainMenuPanelUI>(FindObjectsInactive.Include);

        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);
    }
    private void Start()
    {
        if (_loginButton != null) _loginButton.onClick.AddListener(BtnLogin);
        if (_registerButton != null) _registerButton.onClick.AddListener(BtnRegister);
        if (_offlineButton != null) _offlineButton.onClick.AddListener(BtnOffline);
        if (_switchAccountButton != null) _switchAccountButton.onClick.AddListener(BtnChangeUser);

        ConfigureNavigation();

        if (DatabaseManager.Instance != null && DatabaseManager.Instance.IsOnline())
        {
            StartCoroutine(GoOnline());
        }
        else if (DatabaseManager.Instance != null && DatabaseManager.Instance.isOfflineMode)
        {
            GoOffline();
        }
        else
        {
            ShowAccountPanel();
        }
    }
    private void OnDestroy()
    {
        if (_loginButton != null) _loginButton.onClick.RemoveAllListeners();
        if (_registerButton != null) _registerButton.onClick.RemoveAllListeners();
        if (_offlineButton != null) _offlineButton.onClick.RemoveAllListeners();
        if (_switchAccountButton != null) _switchAccountButton.onClick.RemoveAllListeners();

        if (UIManager.Instance != null)
            UIManager.Instance.UnregisterPanel(this);
    }
    public void OpenPanel()
    {
        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (_authPanelContainer != null && !_authPanelContainer.activeSelf)
            _authPanelContainer.SetActive(true);

        ConfigureNavigation();
        FocusInitialControl();

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);
    }
    public void ClosePanel()
    {
        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (_authPanelContainer != null && _authPanelContainer.activeSelf)
            _authPanelContainer.SetActive(false);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelClosed(this);
    }

    private void FocusInitialControl()
    {
        if (EventSystem.current == null) return;

        Selectable target = null;
        if (_usernameInput != null && _usernameInput.gameObject.activeInHierarchy && _usernameInput.IsInteractable())
            target = _usernameInput;
        else if (_loginButton != null && _loginButton.gameObject.activeInHierarchy && _loginButton.IsInteractable())
            target = _loginButton;
        else if (_offlineButton != null && _offlineButton.gameObject.activeInHierarchy && _offlineButton.IsInteractable())
            target = _offlineButton;

        if (target != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target.gameObject);
        }
    }

    private void ConfigureNavigation()
    {
        Selectable[] chain = { _usernameInput, _passwordInput, _loginButton, _registerButton, _offlineButton };
        System.Collections.Generic.List<Selectable> active = new();
        for (int i = 0; i < chain.Length; i++)
        {
            if (chain[i] != null && chain[i].gameObject.activeSelf)
                active.Add(chain[i]);
        }

        for (int i = 0; i < active.Count; i++)
        {
            Navigation nav = active[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = i > 0 ? active[i - 1] : null;
            nav.selectOnDown = i < active.Count - 1 ? active[i + 1] : null;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            active[i].navigation = nav;
        }
    }
    private void ShowAccountPanel()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.OpenPanel(GameState.Account, ignoreCooldown: true);
        }
        else
        {
            if (_mainMenuContainer != null) _mainMenuContainer.SetActive(false);
            if (_authPanelContainer != null) _authPanelContainer.SetActive(true);
        }
    }
    private void ShowMainMenuPanel()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.OpenPanel(GameState.MainMenu, ignoreCooldown: true);
        }
        else
        {
            if (_authPanelContainer != null) _authPanelContainer.SetActive(false);
            if (_mainMenuContainer != null) _mainMenuContainer.SetActive(true);
            if (_mainMenuPanelUI != null) _mainMenuPanelUI.ShowMainMenu();
        }
    }
    private bool CheckAuht(out string user, out string pass)
    {
        user = _usernameInput != null ? _usernameInput.text.Trim() : "";
        pass = _passwordInput != null ? _passwordInput.text.Trim() : "";

        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
        {
            SetStatus("Ingresa usuario y contraseña.");
            return false;
        }
        return true;
    }
    private void BtnLogin()
    {
        if (_isBusy || DatabaseManager.Instance == null) return;
        if (!CheckAuht(out string user, out string pass)) return;
        StartCoroutine(DoLogin(user, pass));
    }
    private IEnumerator DoLogin(string user, string pass)
    {
        _isBusy = true;
        SetStatus("Conectando...");

        yield return StartCoroutine(DatabaseManager.Instance.Auth.LoginUser(user, pass));

        AuthResponse authRes = DatabaseManager.Instance.Auth.lastResponse;
        if (authRes != null && authRes.success)
        {
            SetStatus("");
            yield return StartCoroutine(GoOnline());
        }
        else
        {
            string msg = authRes != null ? authRes.message : "Error al iniciar sesion";
            SetStatus(msg);
        }

        _isBusy = false;
    }
    private void BtnRegister()
    {
        if (_isBusy || DatabaseManager.Instance == null) return;
        if (!CheckAuht(out string user, out string pass)) return;
        StartCoroutine(DoRegister(user, pass));
    }
    private IEnumerator DoRegister(string user, string pass)
    {
        _isBusy = true;
        SetStatus("Registrando cuenta...");

        yield return StartCoroutine(DatabaseManager.Instance.Auth.RegisterUser(user, pass));

        AuthResponse authRes = DatabaseManager.Instance.Auth.lastResponse;
        if (authRes != null && authRes.success)
        {
            SetStatus("");
            yield return StartCoroutine(GoOnline());
        }
        else
        {
            string msg = authRes != null ? authRes.message : "Error al registrar";
            SetStatus(msg);
        }

        _isBusy = false;
    }
    public void BtnOffline()
    {
        if (_isBusy) return;

        if (DatabaseManager.Instance != null)
            DatabaseManager.Instance.SetOffline(true);

        GoOffline();
    }
    public void BtnChangeUser()
    {
        if (_isBusy) return;

        if (DatabaseManager.Instance != null)
            DatabaseManager.Instance.ClearUser();

        SetStatus("");
        ShowAccountPanel();
    }
    private void GoOffline()
    {
        ShowMainMenuPanel();

        if (_loggedUserLabel != null)
            _loggedUserLabel.text = "Modo Offline";

        if (_mainMenuSaveUI != null)
            _ = _mainMenuSaveUI.RefreshSlotsDataAsync();
    }
    private IEnumerator GoOnline()
    {
        yield return StartCoroutine(DatabaseManager.Instance.Characters.GetChars());

        ShowMainMenuPanel();

        if (_loggedUserLabel != null)
        {
            string testerTag = DatabaseManager.Instance.IsTesterSession() ? " [Tester]" : "";
            _loggedUserLabel.text = "Cuenta: " + DatabaseManager.Instance.currentUsername + testerTag;
        }

        if (_mainMenuSaveUI != null)
            _ = _mainMenuSaveUI.RefreshSlotsDataAsync();
    }
    private void SetStatus(string msg)
    {
        if (_authStatusText != null)
            _authStatusText.text = msg;
    }
}