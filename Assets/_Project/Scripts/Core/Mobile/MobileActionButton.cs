using System;
using UnityEngine;
using UnityEngine.EventSystems;
public class MobileActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public event Action OnTapTriggered;
    public event Action OnHoldTriggered;
    public event Action<bool> OnPressStateChanged;
    [Header("Modo de Botón")]
    [Tooltip("Si está activo, un toque rápido dispara OnTapTriggered y mantener presionado dispara OnHoldTriggered (ideal para Ataque Ligero / Pesado).")]
    [SerializeField] private bool _useTapAndHoldSplit = false;
    [Min(0.1f)][SerializeField] private float _holdThreshold = 0.28f;
    [Header("Feedback Visual")]
    [SerializeField] private float _pressedScale = 0.9f;

    private int _activePointerId = int.MinValue;
    private float _pressTimer;
    private bool _holdFired;
    private Vector3 _initialScale;
    private void Awake()
    {
        _initialScale = transform.localScale;
    }
    private void OnDisable()
    {
        ReleaseButton(fireTapIfPending: false);
    }
    private void Update()
    {
        if (_activePointerId == int.MinValue) return;

        if (_useTapAndHoldSplit && !_holdFired)
        {
            _pressTimer += Time.unscaledDeltaTime;
            if (_pressTimer >= _holdThreshold)
            {
                _holdFired = true;
                OnHoldTriggered?.Invoke();
            }
        }
    }
    public void OnPointerDown(PointerEventData eventData)
    {
        if (_activePointerId != int.MinValue) return;

        _activePointerId = eventData.pointerId;
        _pressTimer = 0f;
        _holdFired = false;
        transform.localScale = _initialScale * _pressedScale;

        OnPressStateChanged?.Invoke(true);

        if (!_useTapAndHoldSplit)
        {
            OnTapTriggered?.Invoke();
        }
    }
    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != _activePointerId) return;
        ReleaseButton(fireTapIfPending: true);
    }
    private void ReleaseButton(bool fireTapIfPending)
    {
        bool wasPressed = _activePointerId != int.MinValue;
        _activePointerId = int.MinValue;
        transform.localScale = _initialScale;

        if (!wasPressed) return;

        OnPressStateChanged?.Invoke(false);

        if (_useTapAndHoldSplit && fireTapIfPending && !_holdFired)
        {
            OnTapTriggered?.Invoke();
        }
    }
}
