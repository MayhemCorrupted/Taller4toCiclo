using UnityEngine;
using UnityEngine.EventSystems;
public class MobileVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Referencias UI")]
    [SerializeField] private RectTransform _background;
    [SerializeField] private RectTransform _handle;
    [Header("Configuración")]
    [Min(20f)][SerializeField] private float _handleRange = 65f;
    [Range(0f, 0.4f)][SerializeField] private float _deadzone = 0.12f;
    [Tooltip("Al superar esta magnitud (0 a 1), el personaje corre automáticamente.")]
    [Range(0.5f, 1f)][SerializeField] private float _autoRunThreshold = 0.82f;
    [Tooltip("Si está activo, el joystick aparece donde el pulgar izquierdo toque dentro de su área.")]
    [SerializeField] private bool _floatingInZone = true;
    private Vector2 _defaultAnchoredPos;
    private Vector2 _inputVector;
    private int _activePointerId = int.MinValue;
    private Canvas _parentCanvas;
    public Vector2 InputVector => _inputVector;
    public bool IsAutoRunning => _inputVector.magnitude >= _autoRunThreshold;
    private void Awake()
    {
        _parentCanvas = GetComponentInParent<Canvas>();
        if (_background != null)
        {
            _defaultAnchoredPos = _background.anchoredPosition;
        }
        ResetHandle();
    }
    private void OnDisable()
    {
        _activePointerId = int.MinValue;
        _inputVector = Vector2.zero;
        ResetHandle();
    }
    public void OnPointerDown(PointerEventData eventData)
    {
        if (_activePointerId != int.MinValue) return;
        _activePointerId = eventData.pointerId;

        if (_floatingInZone && _background != null && _background.parent is RectTransform parentRect)
        {
            Camera uiCam = (_parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _parentCanvas.worldCamera
                : null;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position, uiCam, out Vector2 localPos))
            {
                _background.anchoredPosition = localPos;
            }
        }

        OnDrag(eventData);
    }
    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != _activePointerId || _background == null) return;

        Camera uiCam = (_parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? _parentCanvas.worldCamera
            : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_background, eventData.position, uiCam, out Vector2 localPoint))
            return;

        Vector2 normalized = localPoint / _handleRange;
        normalized = Vector2.ClampMagnitude(normalized, 1f);

        float mag = normalized.magnitude;
        if (mag < _deadzone)
        {
            _inputVector = Vector2.zero;
        }
        else
        {
            float remapped = Mathf.InverseLerp(_deadzone, 1f, mag);
            _inputVector = normalized.normalized * remapped;
        }

        if (_handle != null)
        {
            _handle.anchoredPosition = normalized * _handleRange;
        }
    }
    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != _activePointerId) return;

        _activePointerId = int.MinValue;
        _inputVector = Vector2.zero;
        ResetHandle();
    }
    private void ResetHandle()
    {
        if (_handle != null)
            _handle.anchoredPosition = Vector2.zero;

        if (_floatingInZone && _background != null)
            _background.anchoredPosition = _defaultAnchoredPos;
    }
}
