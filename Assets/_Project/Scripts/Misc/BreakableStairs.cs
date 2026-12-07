using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class BreakableStairs : MonoBehaviour
{
    [SerializeField] private Rigidbody[] _brokenPieces;
    [Min(0f)][SerializeField] private float _fallDelay = 0.15f;
    [SerializeField] private float _force = 1.5f;

    private bool _triggered;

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

        foreach (Rigidbody rb in _brokenPieces)
        {
            if (rb == null) continue;

            foreach (MeshCollider mc in rb.GetComponentsInChildren<MeshCollider>())
            {
                mc.convex = true;
                mc.enabled = true;
                activePieceColliders.Add(mc);
            }

            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.isKinematic = false;
            rb.useGravity = true;

            if (_force > 0f)
            {
                Vector3 randomPush = new Vector3(
                    Random.Range(-_force, _force),
                    -Random.Range(0.5f, _force),
                    Random.Range(-_force, _force)
                );
                rb.AddForce(randomPush, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * _force, ForceMode.Impulse);
            }
        }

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