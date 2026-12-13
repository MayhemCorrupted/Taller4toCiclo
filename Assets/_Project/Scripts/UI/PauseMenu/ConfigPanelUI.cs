using UnityEngine;
using UnityEngine.UI;
public class ConfigPanelUI : MonoBehaviour
{
    [Header("Controlador Principal")]
    [SerializeField] private PauseMenuUI _pauseMenuUI;
    [SerializeField] private GameObject _configContainer;

    [Header("Secciones de Configuración")]
    [SerializeField] private GameObject _graphicsSection;
    [SerializeField] private GameObject _audioSection;
    [SerializeField] private GameObject _controlsSection;
    [SerializeField] private GameObject _accessibilitySection;

    [Header("Navegación")]
    [SerializeField] private Button _returnButton;

    [Header("LeanTween Slide Settings")]
    [SerializeField] private float _transitionDuration = 0.3f;
    [SerializeField] private bool _slideFromRight = false;
    [SerializeField] private LeanTweenType _easeIn = LeanTweenType.easeOutQuint;
    [SerializeField] private LeanTweenType _easeOut = LeanTweenType.easeInOutQuint;
    public bool IsVisible => _configContainer != null && _configContainer.activeSelf;
    public RectTransform PanelRect => _panelRect;

    private RectTransform _panelRect;
    private Vector2 _targetPos;
    private void Awake()
    {
        if (_pauseMenuUI == null) _pauseMenuUI = GetComponentInParent<PauseMenuUI>(true);

        if (_configContainer != null)
        {
            _panelRect = _configContainer.GetComponent<RectTransform>();
            _targetPos = _panelRect.anchoredPosition;
            _configContainer.SetActive(false);
        }

        if (_returnButton != null)
            _returnButton.onClick.AddListener(RequestReturnToOptions);

        HideAllSections();
    }
    private void OnDestroy()
    {
        if (_returnButton != null) _returnButton.onClick.RemoveAllListeners();
        if (_panelRect != null) LeanTween.cancel(_panelRect.gameObject);
    }
    private void RequestReturnToOptions()
    {
        if (_pauseMenuUI != null)
            _pauseMenuUI.ReturnToOptions();
    }
    public float SlideIn(OptionSelected optionToOpen)
    {
        if (_configContainer == null) return 0f;

        SwitchSection(optionToOpen);
        _configContainer.SetActive(true);

        if (_panelRect != null)
        {
            LeanTween.cancel(_panelRect.gameObject);

            float hiddenX = PauseMenuUI.GetOffscreenX(_panelRect, _slideFromRight);
            _panelRect.anchoredPosition = new Vector2(hiddenX, _targetPos.y);

            LeanTween.moveX(_panelRect, _targetPos.x, _transitionDuration)
                .setEase(_easeIn)
                .setIgnoreTimeScale(true);
        }

        return _transitionDuration;
    }
    public void SwitchSection(OptionSelected optionToOpen)
    {
        HideAllSections();
        GameObject activeSection = ActivateSection(optionToOpen);

        ConfigureSectionNavigation(activeSection);

        Selectable firstControl = activeSection != null ? FindFirstActiveControl(activeSection) : null;
        if (firstControl != null && UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(firstControl.gameObject);
        }
        else
        {
            PauseMenuUI.SelectButton(_returnButton);
        }
    }

    private void ConfigureSectionNavigation(GameObject activeSection)
    {
        if (activeSection == null) return;

        Selectable[] raw = activeSection.GetComponentsInChildren<Selectable>(false);
        System.Collections.Generic.List<Selectable> valid = new();

        for (int i = 0; i < raw.Length; i++)
        {
            Selectable s = raw[i];
            if (s == null || !s.gameObject.activeInHierarchy || !s.IsInteractable() || s.navigation.mode == Navigation.Mode.None)
                continue;

            Transform cur = s.transform;
            bool inTemplate = false;
            while (cur != null)
            {
                if (cur.name == "Template") { inTemplate = true; break; }
                cur = cur.parent;
            }
            if (!inTemplate && s != _returnButton)
                valid.Add(s);
        }

        if (_returnButton != null && _returnButton.gameObject.activeInHierarchy && _returnButton.IsInteractable())
            valid.Add(_returnButton);

        for (int i = 0; i < valid.Count; i++)
        {
            Selectable s = valid[i];
            Navigation nav = s.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = i > 0 ? valid[i - 1] : null;
            nav.selectOnDown = i < valid.Count - 1 ? valid[i + 1] : null;

            if (s is not Slider)
            {
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
            }

            s.navigation = nav;
        }
    }
    public float SlideOut()
    {
        if (_configContainer == null || !_configContainer.activeSelf || _panelRect == null)
            return 0f;

        LeanTween.cancel(_panelRect.gameObject);
        float hiddenX = PauseMenuUI.GetOffscreenX(_panelRect, _slideFromRight);

        LeanTween.moveX(_panelRect, hiddenX, _transitionDuration)
            .setEase(_easeOut)
            .setIgnoreTimeScale(true);

        return _transitionDuration;
    }
    public void HideImmediate()
    {
        if (_panelRect != null) LeanTween.cancel(_panelRect.gameObject);
        HideAllSections();
        if (_configContainer != null) _configContainer.SetActive(false);
    }
    private GameObject ActivateSection(OptionSelected optionToOpen)
    {
        switch (optionToOpen)
        {
            case OptionSelected.graphics:
                if (_graphicsSection != null) _graphicsSection.SetActive(true);
                return _graphicsSection;
            case OptionSelected.audio:
                if (_audioSection != null) _audioSection.SetActive(true);
                return _audioSection;
            case OptionSelected.controls:
                if (_controlsSection != null) _controlsSection.SetActive(true);
                return _controlsSection;
            case OptionSelected.accessibility:
                if (_accessibilitySection != null) _accessibilitySection.SetActive(true);
                return _accessibilitySection;
            default:
                return null;
        }
    }

    private static Selectable FindFirstActiveControl(GameObject section)
    {
        Selectable[] selectables = section.GetComponentsInChildren<Selectable>(false);
        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable s = selectables[i];
            if (s != null && s.gameObject.activeInHierarchy && s.IsInteractable() && s.navigation.mode != Navigation.Mode.None)
                return s;
        }
        return null;
    }
    private void HideAllSections()
    {
        if (_graphicsSection != null) _graphicsSection.SetActive(false);
        if (_audioSection != null) _audioSection.SetActive(false);
        if (_controlsSection != null) _controlsSection.SetActive(false);
        if (_accessibilitySection != null) _accessibilitySection.SetActive(false);
    }
}