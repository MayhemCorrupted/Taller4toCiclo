using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
[CreateAssetMenu(fileName = "EntityRangeAttack", menuName = "Rotbound/Entity/Attack/EntityRangeAttack")]
public class EntityRangeAttack : EntityAttack
{
    [Header("Configuración de Proyectil Frontal")]
    public GameObject projectileInstance;
    [Min(0.1f)] public float projectileSpeed = 15f;
    [Min(0.1f)] public float lifetime = 5.0f;
    public float verticalOffset = 1.0f;
    [Min(0f)] public float forwardSpawnOffset = 0.6f;

    [Header("Indicador y Seguimiento en el Jugador")]
    public Vector3 targetIndicatorScale = new(1.5f, 0.1f, 1.5f);
    public bool trackTargetDuringTelegraph = true;
    [Tooltip("Si está activo, sigue al jugador también durante la anticipación de la animación hasta disparar.")]
    public bool trackUntilProjectileSpawn = true;

    public override void Prepare(Transform origin, Transform target)
    {
        Transform root = GetRootTransform(origin);
        if (root == null) return;

        ClearIndicatorsFor(root);
        if (target == null) return;

        if (trackTargetDuringTelegraph)
        {
            RotateRootTowards(root, target.position);
        }

        SpawnTargetIndicator(root, target);
    }
    public override void UpdatePreparation(Transform origin, Transform target, float normalizedTime)
    {
        Transform root = GetRootTransform(origin);
        if (root == null || target == null) return;

        bool canTrack = trackUntilProjectileSpawn || (trackTargetDuringTelegraph && normalizedTime <= trackTargetUntil);
        if (!canTrack) return;

        RotateRootTowards(root, target.position);

        List<GameObject> indicators = GetIndicatorsFor(root);
        if (indicators == null || indicators.Count == 0)
        {
            SpawnTargetIndicator(root, target);
        }
        else
        {
            UpdateTargetIndicator(root, target);
        }
    }
    public override IEnumerator Execute(Transform origin, Transform target, MonoBehaviour runner)
    {
        Transform rootTransform = GetRootTransform(origin);

        if (runner != null)
        {
            bool impactTimingReached = false;
            Coroutine waitRoutine = runner.StartCoroutine(WaitImpactRoutine(origin, () => impactTimingReached = true));

            while (!impactTimingReached)
            {
                if (rootTransform == null)
                {
                    if (waitRoutine != null) runner.StopCoroutine(waitRoutine);
                    yield break;
                }

                if (trackUntilProjectileSpawn && target != null)
                {
                    RotateRootTowards(rootTransform, target.position);
                    UpdateTargetIndicator(rootTransform, target);
                }

                yield return null;
            }
        }
        else
        {
            yield return WaitForImpactTiming(origin);
        }

        ClearIndicatorsFor(rootTransform);

        if (projectileInstance == null || rootTransform == null) yield break;

        Vector3 shootDirection = rootTransform.forward;
        if (trackUntilProjectileSpawn && target != null)
        {
            Vector3 toTarget = target.position - rootTransform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.001f)
            {
                shootDirection = toTarget.normalized;
                rootTransform.rotation = Quaternion.LookRotation(shootDirection);
            }
        }
        else
        {
            shootDirection.y = 0f;
            shootDirection = shootDirection.sqrMagnitude > 0.001f ? shootDirection.normalized : Vector3.forward;
        }

        Vector3 spawnPos = rootTransform.position + (Vector3.up * verticalOffset) + (shootDirection * forwardSpawnOffset);
        Quaternion spawnRotation = Quaternion.LookRotation(shootDirection);

        SpawnImpactVfx(spawnPos, spawnRotation);

        GameObject projectileObj = Instantiate(projectileInstance, spawnPos, spawnRotation);
        if (projectileObj.TryGetComponent(out EntityProjectile projectileComp))
        {
            projectileComp.Init(shootDirection, projectileSpeed, damage, lifetime, rootTransform);
        }
    }
    private void SpawnTargetIndicator(Transform root, Transform target)
    {
        if (indicatorPrefab == null || root == null || target == null) return;

        Vector3 groundPos = GetGroundPosition(target.position, target);
        float totalLeadDuration = telegraphDuration + (fallbackAnimationDuration * damageImpactPercent);

        SpawnIndicatorFor(root, groundPos, Quaternion.identity, targetIndicatorScale, totalLeadDuration);
    }
    private void UpdateTargetIndicator(Transform root, Transform target)
    {
        if (root == null || target == null) return;

        List<GameObject> indicators = GetIndicatorsFor(root);
        if (indicators == null || indicators.Count == 0 || indicators[0] == null) return;

        indicators[0].transform.position = GetGroundPosition(target.position, target);
    }
    private IEnumerator WaitImpactRoutine(Transform origin, Action onCompleted)
    {
        yield return WaitForImpactTiming(origin);
        onCompleted?.Invoke();
    }
}