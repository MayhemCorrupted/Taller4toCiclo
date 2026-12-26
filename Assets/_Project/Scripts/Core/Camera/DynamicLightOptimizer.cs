using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Desactiva dinámicamente luces locales (Point/Spot) que están completamente fuera del frustum
/// de la cámara (expandido por su rango + margen) para mejorar el rendimiento sin apagar luces visibles.
/// </summary>
[DefaultExecutionOrder(50)]
[DisallowMultipleComponent]
public class DynamicLightOptimizer : MonoBehaviour
{
    [Header("Configuración de Culling")]
    [Tooltip("Cámara de referencia para evaluar el frustum. Si es nula, se usa este componente o Camera.main.")]
    [SerializeField] private Camera _targetCamera;
    [Tooltip("Intervalo en segundos entre evaluaciones del frustum.")]
    [Min(0.02f)][SerializeField] private float _updateInterval = 0.12f;
    [Tooltip("Margen extra en unidades de mundo más allá del rango de cada luz para evitar pop-in al mover la cámara.")]
    [Min(0f)][SerializeField] private float _boundsPadding = 6f;
    [Tooltip("Ignora luces hijas del jugador para no afectar iluminación del personaje.")]
    [SerializeField] private bool _ignorePlayerHierarchy = true;

    public const float DefaultMinOrthoCameraDistance = 45f;
    public const float DefaultMinPositiveNearClipPlane = 0.3f;
    public const float DefaultMinFarClipPlane = 180f;

    /// <summary>
    /// Corrige clip planes y CameraDistance en cualquier escena con cámara ortográfica (Stage 1 y Stage 2)
    /// para evitar cortes de luces Forward+ Z-bins, errores de SSAO/depth y baja distancia de dibujado,
    /// y asegura que DynamicLightOptimizer esté activo en Camera.main.
    /// </summary>
    public static void ApplyToActiveOrthographicCamera(
        Unity.Cinemachine.CinemachineCamera cinemachineCamera = null,
        float minOrthoCameraDistance = DefaultMinOrthoCameraDistance,
        float minPositiveNearClipPlane = DefaultMinPositiveNearClipPlane,
        float minFarClipPlane = DefaultMinFarClipPlane,
        bool enableDynamicLightCulling = true)
    {
        Camera mainCam = Camera.main;
        if (mainCam == null || !mainCam.orthographic) return;

        if (cinemachineCamera == null)
        {
            cinemachineCamera = FindAnyObjectByType<Unity.Cinemachine.CinemachineCamera>(FindObjectsInactive.Exclude);
        }

        if (cinemachineCamera != null)
        {
            var positionComposer = cinemachineCamera.GetComponent<Unity.Cinemachine.CinemachinePositionComposer>();
            if (positionComposer != null && positionComposer.CameraDistance < minOrthoCameraDistance)
            {
                positionComposer.CameraDistance = minOrthoCameraDistance;
            }

            var lens = cinemachineCamera.Lens;
            bool lensChanged = false;

            if (lens.NearClipPlane < minPositiveNearClipPlane)
            {
                lens.NearClipPlane = minPositiveNearClipPlane;
                lensChanged = true;
            }

            if (lens.FarClipPlane < minFarClipPlane)
            {
                lens.FarClipPlane = minFarClipPlane;
                lensChanged = true;
            }

            if (lensChanged)
            {
                cinemachineCamera.Lens = lens;
            }
        }

        if (mainCam.nearClipPlane < minPositiveNearClipPlane)
            mainCam.nearClipPlane = minPositiveNearClipPlane;

        if (mainCam.farClipPlane < minFarClipPlane)
            mainCam.farClipPlane = minFarClipPlane;

        if (!enableDynamicLightCulling) return;

        DynamicLightOptimizer optimizer = mainCam.GetComponent<DynamicLightOptimizer>();
        if (optimizer == null)
        {
            mainCam.gameObject.AddComponent<DynamicLightOptimizer>();
        }
        else
        {
            optimizer.ResolveCamera();
            optimizer.ResolvePlayer();
            optimizer.CacheSceneLights();
        }
    }

    private struct ManagedLight
    {
        public Light Light;
        public Transform Transform;
    }

    private readonly List<ManagedLight> _managedLights = new(192);
    private readonly Plane[] _frustumPlanes = new Plane[6];
    private float _nextUpdateTime;
    private Transform _playerRoot;

    private void Awake()
    {
        ResolveCamera();
        ResolvePlayer();
        CacheSceneLights();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        _nextUpdateTime = 0f;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        RestoreAllLights();
    }

    private void OnDestroy()
    {
        RestoreAllLights();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResolveCamera();
        ResolvePlayer();
        CacheSceneLights();
        _nextUpdateTime = 0f;
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < _nextUpdateTime)
            return;

        _nextUpdateTime = Time.unscaledTime + _updateInterval;

        if (_targetCamera == null)
        {
            ResolveCamera();
            if (_targetCamera == null) return;
        }

        GeometryUtility.CalculateFrustumPlanes(_targetCamera, _frustumPlanes);

        for (int i = _managedLights.Count - 1; i >= 0; i--)
        {
            ManagedLight entry = _managedLights[i];
            if (entry.Light == null || entry.Transform == null)
            {
                _managedLights.RemoveAt(i);
                continue;
            }

            float diameter = (entry.Light.range + _boundsPadding) * 2f;
            Bounds bounds = new(entry.Transform.position, new Vector3(diameter, diameter, diameter));
            bool isVisible = GeometryUtility.TestPlanesAABB(_frustumPlanes, bounds);

            if (entry.Light.enabled != isVisible)
            {
                entry.Light.enabled = isVisible;
            }
        }
    }

    /// <summary>
    /// Recarga la lista de luces locales habilitadas en la escena actual.
    /// </summary>
    public void CacheSceneLights()
    {
        RestoreAllLights();
        _managedLights.Clear();

        Light[] sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sceneLights.Length; i++)
        {
            Light light = sceneLights[i];
            if (light == null || !light.enabled) continue;
            if (light.type == LightType.Directional) continue;
#if UNITY_EDITOR
            if (light.lightmapBakeType == LightmapBakeType.Baked) continue;
#endif
            if (_ignorePlayerHierarchy && _playerRoot != null && light.transform.IsChildOf(_playerRoot)) continue;

            _managedLights.Add(new ManagedLight
            {
                Light = light,
                Transform = light.transform
            });
        }
    }

    private void RestoreAllLights()
    {
        for (int i = 0; i < _managedLights.Count; i++)
        {
            if (_managedLights[i].Light != null)
            {
                _managedLights[i].Light.enabled = true;
            }
        }
    }

    private void ResolveCamera()
    {
        if (_targetCamera != null) return;

        _targetCamera = GetComponent<Camera>();
        if (_targetCamera == null)
            _targetCamera = Camera.main;
    }

    private void ResolvePlayer()
    {
        if (!_ignorePlayerHierarchy || _playerRoot != null) return;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            _playerRoot = playerObj.transform;
    }
}
