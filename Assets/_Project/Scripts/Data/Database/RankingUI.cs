using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class RankingUI : MonoBehaviour, IPanel
{
    public enum RankingTab
    {
        Normal,
        Testers
    }

    [Header("Panel y Botones")]
    [SerializeField] private GameObject _rankingPanelContainer;
    [SerializeField] private Button _openRankingButton;
    [SerializeField] private Button _refreshButton;
    [SerializeField] private Button _closeRankingButton;

    [Header("Pestañas de Clasificación")]
    [SerializeField] private Button _normalTabButton;
    [SerializeField] private Button _testersTabButton;
    [SerializeField] private GameObject _normalTabRoot;
    [SerializeField] private GameObject _testersTabRoot;
    [SerializeField] private Color _activeTabColor = Color.white;
    [SerializeField] private Color _inactiveTabColor = new(0.55f, 0.55f, 0.55f, 0.75f);
    [SerializeField] private Color _activeTabTextColor = Color.white;
    [SerializeField] private Color _inactiveTabTextColor = new(0.6117647f, 0.6117647f, 0.6117647f, 1f);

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
    private RankingTab _currentTab = RankingTab.Normal;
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
        if (_normalTabButton != null) _normalTabButton.onClick.AddListener(SelectNormalTab);
        if (_testersTabButton != null) _testersTabButton.onClick.AddListener(SelectTestersTab);

        ConfigureExplicitNavigation();
        SelectTab(_currentTab);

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
        if (_normalTabButton != null) _normalTabButton.onClick.RemoveListener(SelectNormalTab);
        if (_testersTabButton != null) _testersTabButton.onClick.RemoveListener(SelectTestersTab);

        if (UIManager.Instance != null)
            UIManager.Instance.UnregisterPanel(this);
    }
    public void OpenPanel()
    {
        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (_rankingPanelContainer != null && !_rankingPanelContainer.activeSelf)
            _rankingPanelContainer.SetActive(true);

        SelectTab(_currentTab);
        ConfigureExplicitNavigation();
        FocusActiveTabOrClose();

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);

        RefreshRanking();
    }
    public void ClosePanel()
    {
        GothicMenuSelectionFeedback.ResetUINavigationState();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (_rankingPanelContainer != null && _rankingPanelContainer.activeSelf)
            _rankingPanelContainer.SetActive(false);

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelClosed(this);
    }

    private void FocusActiveTabOrClose()
    {
        if (EventSystem.current == null) return;

        Button preferredTab = _currentTab == RankingTab.Testers && _testersTabButton != null
            ? _testersTabButton
            : _normalTabButton;

        Selectable target = null;
        if (preferredTab != null && preferredTab.gameObject.activeInHierarchy && preferredTab.interactable)
            target = preferredTab;
        else if (_closeRankingButton != null && _closeRankingButton.gameObject.activeInHierarchy && _closeRankingButton.interactable)
            target = _closeRankingButton;

        if (target != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target.gameObject);
        }
    }

    private void ConfigureExplicitNavigation()
    {
        bool refreshAvailable = _refreshButton != null && _refreshButton.gameObject.activeSelf && _refreshButton.interactable;
        Selectable bottomPrimary = refreshAvailable ? _refreshButton : _closeRankingButton;

        if (_normalTabButton != null)
        {
            Navigation nav = _normalTabButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = null;
            nav.selectOnDown = bottomPrimary;
            nav.selectOnLeft = null;
            nav.selectOnRight = _testersTabButton;
            _normalTabButton.navigation = nav;
        }

        if (_testersTabButton != null)
        {
            Navigation nav = _testersTabButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = null;
            nav.selectOnDown = _closeRankingButton != null ? _closeRankingButton : bottomPrimary;
            nav.selectOnLeft = _normalTabButton;
            nav.selectOnRight = null;
            _testersTabButton.navigation = nav;
        }

        if (_refreshButton != null)
        {
            Navigation nav = _refreshButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = _normalTabButton != null ? _normalTabButton : _testersTabButton;
            nav.selectOnDown = null;
            nav.selectOnLeft = null;
            nav.selectOnRight = _closeRankingButton;
            _refreshButton.navigation = nav;
        }

        if (_closeRankingButton != null)
        {
            Navigation nav = _closeRankingButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = _testersTabButton != null ? _testersTabButton : _normalTabButton;
            nav.selectOnDown = null;
            nav.selectOnLeft = refreshAvailable ? _refreshButton : null;
            nav.selectOnRight = null;
            _closeRankingButton.navigation = nav;
        }
    }
    public void OpenRanking()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.OpenPanel(GameState.Ranking, ignoreCooldown: true);
        else
            OpenPanel();
    }
    public void SelectNormalTab() => SelectTab(RankingTab.Normal);
    public void SelectTestersTab() => SelectTab(RankingTab.Testers);
    public void SelectTab(RankingTab tab)
    {
        _currentTab = tab;

        GameObject normalRoot = _normalTabRoot != null
            ? _normalTabRoot
            : (_conventionalContainer != null ? _conventionalContainer.gameObject : null);

        GameObject testersRoot = _testersTabRoot != null
            ? _testersTabRoot
            : (_testersContainer != null ? _testersContainer.gameObject : null);

        if (normalRoot != null)
            normalRoot.SetActive(tab == RankingTab.Normal);

        if (testersRoot != null)
            testersRoot.SetActive(tab == RankingTab.Testers);

        SetTabVisual(_normalTabButton, tab == RankingTab.Normal);
        SetTabVisual(_testersTabButton, tab == RankingTab.Testers);
    }
    private void SetTabVisual(Button tabButton, bool isActive)
    {
        if (tabButton == null) return;

        if (tabButton.targetGraphic != null)
            tabButton.targetGraphic.color = isActive ? _activeTabColor : _inactiveTabColor;

        TMP_Text label = tabButton.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.color = isActive ? _activeTabTextColor : _inactiveTabTextColor;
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
        bool wasRefreshSelected = EventSystem.current != null &&
                                  _refreshButton != null &&
                                  EventSystem.current.currentSelectedGameObject == _refreshButton.gameObject;

        if (_refreshButton != null) _refreshButton.interactable = false;
        ConfigureExplicitNavigation();

        if (wasRefreshSelected)
            FocusActiveTabOrClose();

        ClearContainer(_conventionalContainer);
        ClearContainer(_testersContainer);
        SetStatus("Cargando clasificaciones...");

        if (DatabaseManager.Instance == null || DatabaseManager.Instance.World == null)
        {
            SetStatus("Sin conexión con el gestor de base de datos.");
            _isLoading = false;
            if (_refreshButton != null) _refreshButton.interactable = true;
            ConfigureExplicitNavigation();
            yield break;
        }

        yield return StartCoroutine(DatabaseManager.Instance.World.GetRankings());

        RankingsResponse data = DatabaseManager.Instance.World.lastRankings;
        if (data == null || !DatabaseManager.Instance.IsServerReachable)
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
        ConfigureExplicitNavigation();
    }
    private void PopulateList(RankingEntry[] entries, Transform container, string emptyMessage)
    {
        if (container == null || _rankingEntryPrefab == null) return;

        if (entries == null || entries.Length == 0)
        {
            SpawnMessageRow(container, emptyMessage);
            return;
        }

        RankingEntry[] sortedEntries = (RankingEntry[])entries.Clone();
        Array.Sort(sortedEntries, CompareEntriesByScore);

        for (int i = 0; i < sortedEntries.Length; i++)
        {
            RankingEntry item = sortedEntries[i];
            if (item == null) continue;

            string timeFormatted = MainMenuSaveUI.FormatPlayTime(item.play_time);
            string outcomeText = item.result == "win" ? "Ganó" : "Perdió";

            TMP_Text rowInstance = Instantiate(_rankingEntryPrefab, container);
            rowInstance.gameObject.SetActive(true);
            rowInstance.text = $"{i + 1}. {item.nickname} ({item.username}) | {outcomeText} | {item.score} pts | {timeFormatted}";
        }
    }
    private static int CompareEntriesByScore(RankingEntry a, RankingEntry b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a == null) return 1;
        if (b == null) return -1;

        int scoreComparison = b.score.CompareTo(a.score);
        if (scoreComparison != 0)
            return scoreComparison;

        return a.play_time.CompareTo(b.play_time);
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