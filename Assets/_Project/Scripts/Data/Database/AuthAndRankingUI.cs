using TMPro;
using UnityEngine;
using System.Collections;
using UnityEngine.UI;
public class AuthAndRankingUI : MonoBehaviour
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

    [Header("Panel de Rankings")]
    [SerializeField] private GameObject _rankingPanelContainer;
    [SerializeField] private Button _openRankingButton;
    [SerializeField] private Button _closeRankingButton;
    [SerializeField] private TMP_Text _conventionalRankingText;
    [SerializeField] private TMP_Text _testersRankingText;

    private bool _isBusy;

    private void Awake()
    {
        if (_mainMenuPanelUI == null)
            _mainMenuPanelUI = FindAnyObjectByType<MainMenuPanelUI>(FindObjectsInactive.Include);
    }

    private void Start()
    {
        if (_loginButton != null) _loginButton.onClick.AddListener(BtnLogin);
        if (_registerButton != null) _registerButton.onClick.AddListener(BtnRegister);
        if (_offlineButton != null) _offlineButton.onClick.AddListener(BtnOffline);
        if (_switchAccountButton != null) _switchAccountButton.onClick.AddListener(BtnChangeUser);
        if (_openRankingButton != null) _openRankingButton.onClick.AddListener(OpenRanking);
        if (_closeRankingButton != null) _closeRankingButton.onClick.AddListener(CloseRanking);

        if (_rankingPanelContainer != null)
            _rankingPanelContainer.SetActive(false);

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
            if (_mainMenuPanelUI != null) _mainMenuPanelUI.ShowMainMenu();
            if (_authPanelContainer != null) _authPanelContainer.SetActive(true);
            if (_mainMenuContainer != null) _mainMenuContainer.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_loginButton != null) _loginButton.onClick.RemoveAllListeners();
        if (_registerButton != null) _registerButton.onClick.RemoveAllListeners();
        if (_offlineButton != null) _offlineButton.onClick.RemoveAllListeners();
        if (_switchAccountButton != null) _switchAccountButton.onClick.RemoveAllListeners();
        if (_openRankingButton != null) _openRankingButton.onClick.RemoveAllListeners();
        if (_closeRankingButton != null) _closeRankingButton.onClick.RemoveAllListeners();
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
        if (_mainMenuPanelUI != null) _mainMenuPanelUI.ShowMainMenu();
        if (_mainMenuContainer != null) _mainMenuContainer.SetActive(false);
        if (_authPanelContainer != null) _authPanelContainer.SetActive(true);
    }

    private void GoOffline()
    {
        if (_authPanelContainer != null) _authPanelContainer.SetActive(false);
        if (_mainMenuContainer != null) _mainMenuContainer.SetActive(true);
        if (_mainMenuPanelUI != null) _mainMenuPanelUI.ShowMainMenu();

        if (_loggedUserLabel != null)
            _loggedUserLabel.text = "Modo Offline";

        if (_mainMenuSaveUI != null)
            _ = _mainMenuSaveUI.RefreshSlotsDataAsync();
    }

    private IEnumerator GoOnline()
    {
        yield return StartCoroutine(DatabaseManager.Instance.Characters.GetChars());

        if (_authPanelContainer != null) _authPanelContainer.SetActive(false);
        if (_mainMenuContainer != null) _mainMenuContainer.SetActive(true);
        if (_mainMenuPanelUI != null) _mainMenuPanelUI.ShowMainMenu();

        if (_loggedUserLabel != null)
            _loggedUserLabel.text = "Cuenta: " + DatabaseManager.Instance.currentUsername;

        if (_mainMenuSaveUI != null)
            _ = _mainMenuSaveUI.RefreshSlotsDataAsync();
    }

    public void OpenRanking()
    {
        if (_rankingPanelContainer != null)
            _rankingPanelContainer.SetActive(true);

        StartCoroutine(LoadRanking());
    }

    private IEnumerator LoadRanking()
    {
        if (_conventionalRankingText != null) _conventionalRankingText.text = "Cargando...";
        if (_testersRankingText != null) _testersRankingText.text = "Cargando...";

        if (DatabaseManager.Instance == null) yield break;

        yield return StartCoroutine(DatabaseManager.Instance.World.GetRankings());

        RankingsResponse data = DatabaseManager.Instance.World.lastRankings;

        if (_conventionalRankingText != null)
        {
            if (data == null || data.conventional == null || data.conventional.Length == 0)
            {
                _conventionalRankingText.text = "Sin partidas registradas aun.";
            }
            else
            {
                string lines = "";
                for (int i = 0; i < data.conventional.Length; i++)
                {
                    var item = data.conventional[i];
                    string timeFormatted = MainMenuSaveUI.FormatPlayTime(item.play_time);
                    string tag = item.result == "win" ? "[WIN]" : "[LOSE]";
                    lines += (i + 1) + ". " + item.nickname + " (" + item.username + ") " + tag + " - " + item.score + " pts | " + timeFormatted + "\n";
                }
                _conventionalRankingText.text = lines;
            }
        }

        if (_testersRankingText != null)
        {
            if (data == null || data.testers == null || data.testers.Length == 0)
            {
                _testersRankingText.text = "No hay testers.";
            }
            else
            {
                string lines = "";
                for (int i = 0; i < data.testers.Length; i++)
                {
                    var item = data.testers[i];
                    string timeFormatted = MainMenuSaveUI.FormatPlayTime(item.play_time);
                    lines += (i + 1) + ". " + item.nickname + " (" + item.username + ") - " + item.score + " pts | " + timeFormatted + "\n";
                }
                _testersRankingText.text = lines;
            }
        }
    }

    public void CloseRanking()
    {
        if (_rankingPanelContainer != null)
            _rankingPanelContainer.SetActive(false);
    }

    private void SetStatus(string msg)
    {
        if (_authStatusText != null)
            _authStatusText.text = msg;
    }
}