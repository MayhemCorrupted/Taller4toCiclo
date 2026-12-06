using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class RankingUI : MonoBehaviour, IPanel
{
    [Header("Panel y Botones")]
    [SerializeField] private GameObject _rankingPanelContainer;
    [SerializeField] private Button _openRankingButton;
    [SerializeField] private Button _refreshButton;
    [SerializeField] private Button _closeRankingButton;

    [Header("Prefab y Contenedores de Lista")]
    [Tooltip("Prefab con componente TextMeshProUGUI que se instanciará por cada registro.")]
    [SerializeField] private TMP_Text _rankingEntryPrefab;
    [Tooltip("Contenedor (con Vertical Layout Group) para jugadores convencionales.")]
    [SerializeField] private Transform _conventionalContainer;
    [Tooltip("Contenedor (con Vertical Layout Group) para testers.")]
    [SerializeField] private Transform _testersContainer;

    [Header("Textos de Estado (Opcional)")]
    [SerializeField] private TMP_Text _statusText;
    [SerializeField] private string _emptyConventionalMessage = "Sin partidas registradas aún.";
    [SerializeField] private string _emptyTestersMessage = "Sin partidas de testers aún.";
    private bool _isLoading;
    public GameState PanelState => GameState.Ranking;
    public bool IsOpen => _rankingPanelContainer != null && _rankingPanelContainer.activeSelf;
    public bool RestrictPlayerActions => true;
    public bool HideHUDWhenOpen => true;
    private void Awake()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);
    }
    private void Start()
    {
        if (_openRankingButton != null) _openRankingButton.onClick.AddListener(OpenRanking);
        if (_refreshButton != null) _refreshButton.onClick.AddListener(RefreshRanking);
        if (_closeRankingButton != null) _closeRankingButton.onClick.AddListener(CloseRanking);

        if (_rankingPanelContainer != null)
            _rankingPanelContainer.SetActive(false);
    }
    private void OnDisable()
    {
        _isLoading = false;
        if (_refreshButton != null)
            _refreshButton.interactable = true;
    }
    private void OnDestroy()
    {
        if (_openRankingButton != null) _openRankingButton.onClick.RemoveListener(OpenRanking);
        if (_refreshButton != null) _refreshButton.onClick.RemoveListener(RefreshRanking);
        if (_closeRankingButton != null) _closeRankingButton.onClick.RemoveListener(CloseRanking);

        if (UIManager.Instance != null)
            UIManager.Instance.UnregisterPanel(this);
    }
    public void OpenPanel()
    {
        if (_rankingPanelContainer != null && !_rankingPanelContainer.activeSelf)
            _rankingPanelContainer.SetActive(true);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);

        RefreshRanking();
    }
    public void ClosePanel()
    {
        if (_rankingPanelContainer != null && _rankingPanelContainer.activeSelf)
            _rankingPanelContainer.SetActive(false);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelClosed(this);
    }
    public void OpenRanking()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.OpenPanel(GameState.Ranking, ignoreCooldown: true);
        else
            OpenPanel();
    }
    public void RefreshRanking()
    {
        if (_isLoading) return;
        StartCoroutine(LoadRankingRoutine());
    }
    public void CloseRanking()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.OpenPanel(GameState.MainMenu, ignoreCooldown: true);
        else
            ClosePanel();
    }
    private IEnumerator LoadRankingRoutine()
    {
        _isLoading = true;
        if (_refreshButton != null) _refreshButton.interactable = false;

        ClearContainer(_conventionalContainer);
        ClearContainer(_testersContainer);
        SetStatus("Cargando clasificaciones...");

        if (DatabaseManager.Instance == null)
        {
            SetStatus("Sin conexión con el gestor de base de datos.");
            _isLoading = false;
            if (_refreshButton != null) _refreshButton.interactable = true;
            yield break;
        }

        yield return StartCoroutine(DatabaseManager.Instance.World.GetRankings());

        RankingsResponse data = DatabaseManager.Instance.World.lastRankings;
        if (data == null)
        {
            SetStatus("No se pudieron obtener los datos del servidor.");
            SpawnMessageRow(_conventionalContainer, _emptyConventionalMessage);
            SpawnMessageRow(_testersContainer, _emptyTestersMessage);
        }
        else
        {
            SetStatus(string.Empty);
            PopulateList(data.conventional, _conventionalContainer, _emptyConventionalMessage);
            PopulateList(data.testers, _testersContainer, _emptyTestersMessage);
        }

        if (_refreshButton != null) _refreshButton.interactable = true;
        _isLoading = false;
    }
    private void PopulateList(RankingEntry[] entries, Transform container, string emptyMessage)
    {
        if (container == null || _rankingEntryPrefab == null) return;

        if (entries == null || entries.Length == 0)
        {
            SpawnMessageRow(container, emptyMessage);
            return;
        }

        for (int i = 0; i < entries.Length; i++)
        {
            RankingEntry item = entries[i];
            string timeFormatted = MainMenuSaveUI.FormatPlayTime(item.play_time);
            string outcomeText = item.result == "win" ? "Ganó" : "Perdió";

            TMP_Text rowInstance = Instantiate(_rankingEntryPrefab, container);
            rowInstance.gameObject.SetActive(true);
            rowInstance.text = $"{i + 1}. {item.nickname} ({item.username}) | {outcomeText} | {item.score} pts | {timeFormatted}";
        }
    }
    private void SpawnMessageRow(Transform container, string message)
    {
        if (container == null || _rankingEntryPrefab == null) return;

        TMP_Text rowInstance = Instantiate(_rankingEntryPrefab, container);
        rowInstance.gameObject.SetActive(true);
        rowInstance.text = message;
    }
    private static void ClearContainer(Transform container)
    {
        if (container == null) return;

        for (int i = container.childCount - 1; i >= 0; i--)
        {
            Destroy(container.GetChild(i).gameObject);
        }
    }
    private void SetStatus(string msg)
    {
        if (_statusText != null)
            _statusText.text = msg;
    }
}