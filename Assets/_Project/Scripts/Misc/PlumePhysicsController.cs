using System.Collections.Generic;
using UnityEngine;
public class PlumePhysicsController : MonoBehaviour
{
    [Header("Jerarquía de Huesos")]
    [Tooltip("Hueso base fijo al casco (ej: plume0). Sus hijos se detectarán automáticamente.")]
    [SerializeField] private Transform _anchorBone;
    [Tooltip("Ignora el último hueso terminal sin hijos (ej: plume4_end).")]
    [SerializeField] private bool _excludeTipBone = true;
    [SerializeField] private List<Transform> _dynamicBones = new();

    [Header("Candado de Longitud Constante")]
    [Tooltip("Bloquea en LateUpdate la distancia exacta entre huesos para eliminar el estiramiento visual por interpolación.")]
    [SerializeField] private bool _lockLengthInLateUpdate = true;

    [Header("Rigidbody")]
    [Tooltip("Masa en kg: X = Base (plume1), Y = Punta (plume4).")]
    [SerializeField] private Vector2 _massRange = new(0.06f, 0.02f);
    [Tooltip("Fricción lineal del aire.")]
    [SerializeField] private float _linearDamping = 2.2f;
    [Tooltip("Fricción angular para evitar oscilaciones tipo muelle.")]
    [SerializeField] private float _angularDamping = 3.5f;
    [SerializeField] private bool _useGravity = true;

    [Header("Configurable Joint - Límites Angulares (Grados)")]
    [Tooltip("Ángulo máximo de doblez: X = Base (plume1, bajo para mantener el arco), Y = Punta (plume4).")]
    [SerializeField] private Vector2 _angularLimitRange = new(15f, 45f);
    [Range(0f, 1f)]
    [SerializeField] private float _limitBounciness = 0f;

    [Header("Configurable Joint - Retorno Amortiguado (Sin Rebote)")]
    [Tooltip("Rigidez angular (rad/s²): X = Base (plume1), Y = Punta (plume4).")]
    [SerializeField] private Vector2 _springAccelerationRange = new(90f, 12f);
    [Tooltip("Amortiguación angular (1/s): valores altos evitan el efecto resorte al frenar.")]
    [SerializeField] private Vector2 _damperAccelerationRange = new(22f, 8f);

    [Header("Colisión con el Entorno")]
    [Tooltip("Activa CapsuleColliders pequeños para que el penacho choque con paredes y suelo.")]
    [SerializeField] private bool _enableEnvironmentCollision = true;
    [Tooltip("Radio en metros de cada segmento (0.015 = 1.5 cm).")]
    [SerializeField] private float _colliderRadius = 0.015f;
    [Tooltip("Capas adicionales que el penacho ignorará.")]
    [SerializeField] private LayerMask _excludeCollisionLayers;

    [Header("Anti-Estiramiento PhysX")]
    [Tooltip("Distancia máxima permitida en PhysX antes de forzar corrección (0 = bloqueo duro).")]
    [SerializeField] private float _projectionDistance = 0f;
    [SerializeField] private float _projectionAngle = 2f;
    private Transform _scenePhysicsRoot;
    private Rigidbody _kinematicAnchorRb;
    private Rigidbody[] _boneRigidbodies;
    private float[] _restLengths;
    private Vector3[] _localBoneAxes;
    private bool _isRuntimeInitialized;
    private const float TELEPORT_SNAP_DISTANCE = 1.5f;
    private void Awake()
    {
        BuildAndConfigure(isInitialSetup: true);
        _isRuntimeInitialized = true;
    }

    private void FixedUpdate()
    {
        if (_anchorBone == null || _kinematicAnchorRb == null)
            return;

        if (Vector3.Distance(_anchorBone.position, _kinematicAnchorRb.position) > TELEPORT_SNAP_DISTANCE)
        {
            SnapPhysicsChainToAnchor();
            return;
        }

        _kinematicAnchorRb.MovePosition(_anchorBone.position);
        _kinematicAnchorRb.MoveRotation(_anchorBone.rotation);
    }
    private void LateUpdate()
    {
        if (!_isRuntimeInitialized || !_lockLengthInLateUpdate || _anchorBone == null)
            return;

        EnforceConstantSegmentLengths();
        AlignBoneRotationsToSegments();
    }
    private void OnValidate()
    {
        if (Application.isPlaying && _isRuntimeInitialized)
        {
            BuildAndConfigure(isInitialSetup: false);
        }
    }
    private void OnDestroy()
    {
        if (_scenePhysicsRoot != null)
        {
            Destroy(_scenePhysicsRoot.gameObject);
        }
    }
    [ContextMenu("1. Detectar Cadena de Huesos")]
    public void DetectBoneChain()
    {
        _dynamicBones.Clear();
        if (_anchorBone == null) return;

        Transform current = _anchorBone;
        while (current.childCount > 0)
        {
            Transform next = current.GetChild(0);
            if (_excludeTipBone && next.childCount == 0)
                break;

            _dynamicBones.Add(next);
            current = next;
        }
    }
    [ContextMenu("2. Limpiar Componentes Físicos en Huesos")]
    public void ClearPhysicsComponents()
    {
        if (_dynamicBones == null || _dynamicBones.Count == 0)
            DetectBoneChain();

        for (int i = _dynamicBones.Count - 1; i >= 0; i--)
        {
            RemovePhysicsFromBone(_dynamicBones[i]);
        }

        RemovePhysicsFromBone(_anchorBone);
    }
    public void BuildAndConfigure(bool isInitialSetup)
    {
        if (_anchorBone == null) return;

        if (_dynamicBones == null || _dynamicBones.Count == 0)
            DetectBoneChain();

        int count = _dynamicBones.Count;
        if (count == 0) return;

        Physics.SyncTransforms();

        if (isInitialSetup)
        {
            ClearPhysicsComponents();
            CreateSceneRootAnchor();
            _boneRigidbodies = new Rigidbody[count];
            _restLengths = new float[count];
            _localBoneAxes = new Vector3[count];
        }

        Rigidbody previousBody = _kinematicAnchorRb;
        if (previousBody == null) return;

        List<CapsuleCollider> createdColliders = new();
        Vector3 prevJointWorldPos = _anchorBone.position;

        for (int i = 0; i < count; i++)
        {
            Transform bone = _dynamicBones[i];
            if (bone == null) continue;

            if (isInitialSetup)
            {
                float rawDistance = Vector3.Distance(prevJointWorldPos, bone.position);
                _restLengths[i] = rawDistance <= 0.0001f ? 0f : rawDistance;
                prevJointWorldPos = bone.position;
            }

            Vector3 nextWorldPos;
            if (i + 1 < count && _dynamicBones[i + 1] != null)
                nextWorldPos = _dynamicBones[i + 1].position;
            else if (bone.childCount > 0)
                nextWorldPos = bone.GetChild(0).position;
            else
                nextWorldPos = bone.position + (bone.position - previousBody.position);

            if (isInitialSetup)
            {
                Vector3 segDir = nextWorldPos - bone.position;
                _localBoneAxes[i] = segDir.sqrMagnitude > 1e-8f
                    ? bone.InverseTransformDirection(segDir.normalized).normalized
                    : Vector3.up;

                bone.SetParent(_scenePhysicsRoot, worldPositionStays: true);
            }

            float t = count > 1 ? (float)i / (count - 1) : 0f;
            float flex = t * t;

            float mass = Mathf.Max(0.01f, Mathf.Lerp(_massRange.x, _massRange.y, t));
            float angleLimit = Mathf.Clamp(Mathf.Lerp(_angularLimitRange.x, _angularLimitRange.y, flex), 1f, 175f);
            float springAcc = Mathf.Max(0f, Mathf.Lerp(_springAccelerationRange.x, _springAccelerationRange.y, flex));
            float damperAcc = Mathf.Max(0f, Mathf.Lerp(_damperAccelerationRange.x, _damperAccelerationRange.y, flex));

            if (_enableEnvironmentCollision)
            {
                CapsuleCollider col = ConfigureBoneCollider(bone, nextWorldPos);
                createdColliders.Add(col);
            }
            else if (bone.TryGetComponent(out CapsuleCollider existingCol))
            {
                DestroyImmediateOrRuntime(existingCol);
            }

            Rigidbody rb = GetOrAddComponent<Rigidbody>(bone.gameObject);
            rb.mass = mass;
            rb.linearDamping = Mathf.Max(0f, _linearDamping);
            rb.angularDamping = Mathf.Max(0f, _angularDamping);
            rb.useGravity = _useGravity;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = 24;
            rb.solverVelocityIterations = 8;
            rb.excludeLayers = _excludeCollisionLayers;

            if (isInitialSetup)
                _boneRigidbodies[i] = rb;

            ConfigurableJoint joint = GetOrAddComponent<ConfigurableJoint>(bone.gameObject);
            joint.connectedBody = previousBody;

            if (isInitialSetup)
            {
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = previousBody.transform.InverseTransformPoint(bone.position);
                joint.axis = Vector3.right;
                joint.secondaryAxis = Vector3.up;
            }

            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;

            joint.angularXMotion = ConfigurableJointMotion.Limited;
            joint.angularYMotion = ConfigurableJointMotion.Limited;
            joint.angularZMotion = ConfigurableJointMotion.Limited;

            joint.lowAngularXLimit = new SoftJointLimit { limit = -angleLimit, bounciness = _limitBounciness };
            joint.highAngularXLimit = new SoftJointLimit { limit = angleLimit, bounciness = _limitBounciness };
            joint.angularYLimit = new SoftJointLimit { limit = angleLimit, bounciness = _limitBounciness };
            joint.angularZLimit = new SoftJointLimit { limit = angleLimit, bounciness = _limitBounciness };

            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.slerpDrive = new JointDrive
            {
                positionSpring = springAcc,
                positionDamper = damperAcc,
                maximumForce = float.MaxValue,
                useAcceleration = true
            };

            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = _projectionDistance;
            joint.projectionAngle = _projectionAngle;
            joint.configuredInWorldSpace = false;
            joint.enableCollision = false;
            joint.enablePreprocessing = false;

            previousBody = rb;
        }

        if (isInitialSetup && createdColliders.Count > 0)
        {
            IgnorePlayerAndSelfCollisions(createdColliders);
        }
    }
    private void EnforceConstantSegmentLengths()
    {
        if (_restLengths == null) return;

        Vector3 parentPos = _anchorBone.position;
        int count = _dynamicBones.Count;

        for (int i = 0; i < count; i++)
        {
            Transform bone = _dynamicBones[i];
            if (bone == null) continue;

            float targetLength = _restLengths[i];
            if (targetLength <= 0.0001f)
            {
                bone.position = parentPos;
            }
            else
            {
                Vector3 delta = bone.position - parentPos;
                Vector3 dir = delta.sqrMagnitude > 1e-8f
                    ? delta.normalized
                    : bone.TransformDirection(_localBoneAxes[i]).normalized;

                bone.position = parentPos + dir * targetLength;
            }

            parentPos = bone.position;
        }
    }
    private void AlignBoneRotationsToSegments()
    {
        if (_localBoneAxes == null) return;

        int count = _dynamicBones.Count;
        for (int i = 0; i < count; i++)
        {
            Transform bone = _dynamicBones[i];
            if (bone == null) continue;

            Vector3 nextPos;
            if (i + 1 < count && _dynamicBones[i + 1] != null)
                nextPos = _dynamicBones[i + 1].position;
            else if (bone.childCount > 0)
                nextPos = bone.GetChild(0).position;
            else
                continue;

            Vector3 actualSegment = nextPos - bone.position;
            if (actualSegment.sqrMagnitude <= 1e-8f || _localBoneAxes[i].sqrMagnitude <= 1e-8f)
                continue;

            Vector3 currentAxisWorld = bone.TransformDirection(_localBoneAxes[i]).normalized;
            Vector3 targetAxisWorld = actualSegment.normalized;
            bone.rotation = Quaternion.FromToRotation(currentAxisWorld, targetAxisWorld) * bone.rotation;
        }
    }
    public void SnapPhysicsChainToAnchor()
    {
        if (_anchorBone == null || _kinematicAnchorRb == null || _boneRigidbodies == null)
            return;

        Vector3 offset = _anchorBone.position - _kinematicAnchorRb.position;
        _kinematicAnchorRb.position = _anchorBone.position;
        _kinematicAnchorRb.rotation = _anchorBone.rotation;

        for (int i = 0; i < _boneRigidbodies.Length; i++)
        {
            Rigidbody rb = _boneRigidbodies[i];
            if (rb == null) continue;

            rb.position += offset;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }
    private void CreateSceneRootAnchor()
    {
        GameObject rootObj = new($"{transform.root.name}_PlumePhysics");
        _scenePhysicsRoot = rootObj.transform;
        _scenePhysicsRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        _scenePhysicsRoot.localScale = Vector3.one;

        GameObject anchorObj = new($"Anchor_{_anchorBone.name}");
        anchorObj.transform.SetParent(_scenePhysicsRoot, worldPositionStays: false);
        anchorObj.transform.SetPositionAndRotation(_anchorBone.position, _anchorBone.rotation);

        _kinematicAnchorRb = anchorObj.AddComponent<Rigidbody>();
        _kinematicAnchorRb.isKinematic = true;
        _kinematicAnchorRb.useGravity = false;
        _kinematicAnchorRb.interpolation = RigidbodyInterpolation.Interpolate;
        _kinematicAnchorRb.excludeLayers = _excludeCollisionLayers;
    }
    private CapsuleCollider ConfigureBoneCollider(Transform bone, Vector3 nextWorldPos)
    {
        CapsuleCollider capsule = GetOrAddComponent<CapsuleCollider>(bone.gameObject);
        capsule.excludeLayers = _excludeCollisionLayers;

        float worldLength = Mathf.Max(0.01f, Vector3.Distance(bone.position, nextWorldPos));
        Vector3 localDir = bone.InverseTransformDirection((nextWorldPos - bone.position).normalized);

        float absX = Mathf.Abs(localDir.x);
        float absY = Mathf.Abs(localDir.y);
        float absZ = Mathf.Abs(localDir.z);

        int direction = 1;
        Vector3 axis = Vector3.up;
        float sign = Mathf.Sign(localDir.y == 0f ? 1f : localDir.y);

        if (absX >= absY && absX >= absZ)
        {
            direction = 0;
            axis = Vector3.right;
            sign = Mathf.Sign(localDir.x == 0f ? 1f : localDir.x);
        }
        else if (absZ >= absX && absZ >= absY)
        {
            direction = 2;
            axis = Vector3.forward;
            sign = Mathf.Sign(localDir.z == 0f ? 1f : localDir.z);
        }

        capsule.direction = direction;
        capsule.radius = _colliderRadius;
        capsule.height = Mathf.Max(worldLength, _colliderRadius * 2f);
        capsule.center = axis * (sign * worldLength * 0.5f);
        return capsule;
    }
    private void IgnorePlayerAndSelfCollisions(List<CapsuleCollider> plumeColliders)
    {
        Collider[] rootColliders = transform.root.GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < plumeColliders.Count; i++)
        {
            CapsuleCollider pCol = plumeColliders[i];
            if (pCol == null || !pCol.enabled) continue;

            for (int j = i + 1; j < plumeColliders.Count; j++)
            {
                if (plumeColliders[j] != null && plumeColliders[j].enabled)
                    Physics.IgnoreCollision(pCol, plumeColliders[j], true);
            }

            for (int k = 0; k < rootColliders.Length; k++)
            {
                Collider rCol = rootColliders[k];
                if (rCol == null || rCol == pCol || !rCol.enabled || !rCol.gameObject.activeInHierarchy)
                    continue;

                Physics.IgnoreCollision(pCol, rCol, true);
            }
        }
    }
    private static void RemovePhysicsFromBone(Transform bone)
    {
        if (bone == null) return;

        if (bone.TryGetComponent(out ConfigurableJoint joint))
            DestroyImmediateOrRuntime(joint);
        if (bone.TryGetComponent(out CharacterJoint charJoint))
            DestroyImmediateOrRuntime(charJoint);
        if (bone.TryGetComponent(out Rigidbody rb))
            DestroyImmediateOrRuntime(rb);
        if (bone.TryGetComponent(out CapsuleCollider col))
            DestroyImmediateOrRuntime(col);
    }
    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T existing) ? existing : target.AddComponent<T>();
    }
    private static void DestroyImmediateOrRuntime(Object obj)
    {
        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }
}