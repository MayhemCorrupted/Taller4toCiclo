using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class BreakableStairs : MonoBehaviour
{
    [SerializeField] private Rigidbody[] _brokenPieces;
    [Min(0f)][SerializeField] private float _fallDelay = 0.15f;
    [SerializeField] private float _force = 0.85f;
    [Range(1f, 3.5f)][SerializeField] private float _gravityMultiplier = 2.0f;
    [SerializeField] private float _maxAngularSpeed = 1.6f;

    private static PhysicsMaterial s_StairDebrisMaterial;
    private bool _triggered;
    private bool _applyExtraGravity;

    private void FixedUpdate()
    {
        if (!_applyExtraGravity || _brokenPieces == null) return;

        Vector3 extraGravity = Physics.gravity * Mathf.Max(0f, _gravityMultiplier - 1f);
        bool anyAwake = false;

        for (int i = 0; i < _brokenPieces.Length; i++)
        {
            Rigidbody rb = _brokenPieces[i];
            if (rb == null || rb.isKinematic || rb.IsSleeping()) continue;

            rb.AddForce(extraGravity, ForceMode.Acceleration);
            anyAwake = true;
        }

        if (!anyAwake)
            _applyExtraGravity = false;
    }

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            col.isTrigger = true;
        }

        foreach (Rigidbody rb in _brokenPieces)
        {
            if (rb != null)
            {
                rb.isKinematic = true;
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_triggered) return;
        if (other.GetComponentInParent<PlayerHealth>() == null) return;

        _triggered = true;
        StartCoroutine(ColapseRoutine());
    }

    private IEnumerator ColapseRoutine()
    {
        if (_fallDelay > 0f)
        {
            yield return new WaitForSeconds(_fallDelay);
        }

        List<Collider> activePieceColliders = new List<Collider>();

        if (s_StairDebrisMaterial == null)
        {
            s_StairDebrisMaterial = new PhysicsMaterial("Debris_Stairs")
            {
                bounciness = 0.02f,
                dynamicFriction = 0.9f,
                staticFriction = 0.95f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
                frictionCombine = PhysicsMaterialCombine.Maximum
            };
        }

        foreach (Rigidbody rb in _brokenPieces)
        {
            if (rb == null) continue;

            foreach (MeshCollider mc in rb.GetComponentsInChildren<MeshCollider>())
            {
                mc.convex = true;
                mc.enabled = true;
                mc.sharedMaterial = s_StairDebrisMaterial;
                activePieceColliders.Add(mc);
            }

            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.mass = Mathf.Max(rb.mass, 6f);
            rb.linearDamping = 0.9f;
            rb.angularDamping = 4.5f;
            rb.maxAngularVelocity = Mathf.Max(0.5f, _maxAngularSpeed);

            if (_force > 0f)
            {
                float clampedHoriz = Mathf.Min(_force, 1.0f);
                rb.linearVelocity = new Vector3(
                    Random.Range(-clampedHoriz, clampedHoriz),
                    -Random.Range(0.2f, 0.8f),
                    Random.Range(-clampedHoriz, clampedHoriz)
                );
                rb.angularVelocity = Random.onUnitSphere * Random.Range(0.2f, _maxAngularSpeed);
            }
        }

        _applyExtraGravity = true;

        for (int i = 0; i < activePieceColliders.Count; i++)
        {
            Collider colA = activePieceColliders[i];
            if (colA == null) continue;

            for (int j = i + 1; j < activePieceColliders.Count; j++)
            {
                Collider colB = activePieceColliders[j];
                if (colB != null)
                {
                    Physics.IgnoreCollision(colA, colB, true);
                }
            }
        }
    }
}