using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class GameOverUI : MonoBehaviour, IPanel
{
    [Header("Configuración de Panel")]
    [SerializeField] private bool _restrictPlayerActions = true;
    [SerializeField] private bool _hideHUDWhenOpen = true;

    [Header("Referencias de UI")]
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private GameObject _panelObject;

    [Header("Sub-Paneles de Resultado")]
    [Tooltip("Contenedor visual que se encenderá cuando el jugador gane.")]
    [SerializeField] private GameObject _victoryPanel;
    [Tooltip("Contenedor visual que se encenderá cuando el jugador pierda.")]
    [SerializeField] private GameObject _defeatPanel;

    [Header("Configuración de Fade In")]
    [Tooltip("Tiempo de espera opcional antes de empezar a oscurecer/mostrar la pantalla.")]
    [Min(0f)][SerializeField] private float _startDelay = 0f;
    [Tooltip("Duración del Fade In (Alpha 0 -> 1).")]
    [Min(0f)][SerializeField] private float _fadeInDuration = 1f;
    [Tooltip("Si es verdadero, el fade funcionará aunque Time.timeScale sea 0.")]
    [SerializeField] private bool _useUnscaledTime = true;

    [Header("Eventos")]
    [Tooltip("Se dispara justo al comenzar la secuencia de fin de partida.")]
    public UnityEvent OnGameOverOpenStart;
    [Tooltip("Se dispara cuando el Fade In termina (Alpha = 1) y los botones ya son interactuables.")]
    public UnityEvent OnGameOverFadeInComplete;
    public GameState PanelState => GameState.GameOver;
    public bool IsOpen => _isOpen;
    public bool RestrictPlayerActions => _restrictPlayerActions;
    public bool HideHUDWhenOpen => _hideHUDWhenOpen;
    private Coroutine _fadeInCoroutine;
    private bool _isOpen;
    private void Awake()
    {
        if (_canvasGroup == null)
            _canvasGroup = GetComponentInChildren<CanvasGroup>(true);

        if (_panelObject == null && _canvasGroup != null)
            _panelObject = _canvasGroup.gameObject;

        ResetPanelVisuals();
    }
    private void OnEnable()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.RegisterPanel(this);
    }
    public void OpenVictoryPanel() => OpenOutcomePanel(isVictory: true);
    public void OpenDefeatPanel() => OpenOutcomePanel(isVictory: false);
    public void OpenPanel() => OpenDefeatPanel();
    private void OpenOutcomePanel(bool isVictory)
    {
        if (_isOpen) return;

        // Asegura que el objeto y sus padres estén activos ANTES de tocar sub-paneles o iniciar corrutinas
        // (si estaba inactivo, SetActive(true) dispara Awake/ResetPanelVisuals aquí mismo).
        ActivateHierarchy();

        _isOpen = true;

        if (_victoryPanel != null) _victoryPanel.SetActive(isVictory);
        if (_defeatPanel != null) _defeatPanel.SetActive(!isVictory);

        if (isVictory && SaveManager.Instance != null)
            _ = SaveManager.Instance.HandleVictoryAsync();

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelOpened(this);

        if (_fadeInCoroutine != null)
            StopCoroutine(_fadeInCoroutine);

        _fadeInCoroutine = StartCoroutine(FadeInRoutine());
    }

    private void ActivateHierarchy()
    {
        Transform current = transform;
        while (current != null && !current.gameObject.activeInHierarchy)
        {
            if (!current.gameObject.activeSelf)
                current.gameObject.SetActive(true);
            current = current.parent;
        }
    }
    public void ClosePanel()
    {
        if (_fadeInCoroutine != null)
        {
            StopCoroutine(_fadeInCoroutine);
            _fadeInCoroutine = null;
        }

        _isOpen = false;
        ResetPanelVisuals();

        if (UIManager.Instance != null)
            UIManager.Instance.NotifyPanelClosed(this);
    }
    private IEnumerator FadeInRoutine()
    {
        if (_panelObject != null && !_panelObject.activeSelf)
            _panelObject.SetActive(true);

        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = true;
        }

        OnGameOverOpenStart?.Invoke();

        if (_startDelay > 0f)
        {
            if (_useUnscaledTime) yield return new WaitForSecondsRealtime(_startDelay);
            else yield return new WaitForSeconds(_startDelay);
        }

        if (_canvasGroup != null && _fadeInDuration > 0f)
        {
            float elapsedTime = 0f;

            while (elapsedTime < _fadeInDuration)
            {
                elapsedTime += _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                float t = Mathf.Clamp01(elapsedTime / _fadeInDuration);
                _canvasGroup.alpha = Mathf.Lerp(0f, 1f, t);
                yield return null;
            }
        }

        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 1f;
            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;
        }

        FocusActiveOutcomeButton();
        _fadeInCoroutine = null;
        OnGameOverFadeInComplete?.Invoke();
    }

    private void FocusActiveOutcomeButton()
    {
        if (EventSystem.current == null) return;

        GameObject activeOutcome = (_victoryPanel != null && _victoryPanel.activeInHierarchy)
            ? _victoryPanel
            : (_defeatPanel != null && _defeatPanel.activeInHierarchy ? _defeatPanel : _panelObject);

        if (activeOutcome == null) return;

        Selectable[] selectables = activeOutcome.GetComponentsInChildren<Selectable>(false);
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
    private void ResetPanelVisuals()
    {
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
        }

        if (_victoryPanel != null) _victoryPanel.SetActive(false);
        if (_defeatPanel != null) _defeatPanel.SetActive(false);
        if (_panelObject != null && _panelObject != gameObject) _panelObject.SetActive(false);
    }
}