#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Stage2BakeSetupMenu
{
    private const string AutoProbeObjectName = "AutoBake_LightProbes";
    private const float ProbeSpacing = 8.0f;
    private const float ProbeHeightLow = 0.65f;
    private const float ProbeHeightHigh = 2.65f;
    private const float MinProbeDistance3D = 2.4f;
    private const float ProbeJitter = 0.14f;
    private const int MaxProbesPerAxisPerMesh = 20;

    private static readonly string[] StaticArchitecturePrefabs =
    {
        "Assets/_Project/Prefabs/Enviroment/Catedral/Map.prefab",
        "Assets/_Project/Prefabs/Enviroment/Vileutch Zone.prefab",
        "Assets/_Project/Prefabs/Enviroment/Catedral/PropsCatedral/PropsIglesia/Windows.prefab",
        "Assets/_Project/Prefabs/Enviroment/Catedral/PropsCatedral/Zone Vileutch/Trono.prefab",
        "Assets/_Project/Prefabs/Enviroment/Catedral/PropsCatedral/PropsIglesia/Pilar.prefab",
        "Assets/_Project/Prefabs/Enviroment/Catedral/PropsCatedral/PropsIglesia/FuentePrefab.prefab",
        "Assets/_Project/Prefabs/Enviroment/Catedral/PropsCatedral/PropsIglesia/CalizPrefab.prefab",
        "Assets/_Project/Prefabs/Enviroment/Catedral/PropsCatedral/LibroAbierto.prefab"
    };

    private static readonly string[] MovingTrapKeywords =
    {
        "axes_low",
        "pendulum",
        "trapszonevile"
    };

    private static readonly string[] WalkableKeywords =
    {
        "floor",
        "path"
    };

    private static readonly StaticEditorFlags BaseStaticFlags =
        StaticEditorFlags.ContributeGI |
        StaticEditorFlags.OccludeeStatic |
        StaticEditorFlags.BatchingStatic |
        StaticEditorFlags.ReflectionProbeStatic;

    [MenuItem("Tools/RotBound/Preparar Stage2 para Bake de Luces")]
    public static void PrepareStage2ForBakedLighting()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid() || !activeScene.name.Contains("Stage2", StringComparison.OrdinalIgnoreCase))
        {
            bool proceed = EditorUtility.DisplayDialog(
                "Preparar Bake de Luces",
                $"La escena activa es '{activeScene.name}'. Se recomienda abrir 'Stage2_Catedral' primero.\n\n¿Continuar de todas formas?",
                "Continuar",
                "Cancelar");
            if (!proceed) return;
        }

        int prefabsUpdated = 0;
        int renderersMarkedStatic = 0;

        for (int p = 0; p < StaticArchitecturePrefabs.Length; p++)
        {
            string prefabPath = StaticArchitecturePrefabs[p];
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) continue;

            try
            {
                bool changed = false;
                MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);

                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null) continue;
                    GameObject go = mr.gameObject;

                    if (ShouldExcludeFromStatic(go))
                        continue;

                    bool isFloor = IsWalkableSurface(go.name);
                    StaticEditorFlags desiredFlags = isFloor
                        ? BaseStaticFlags
                        : (BaseStaticFlags | StaticEditorFlags.OccluderStatic);

                    StaticEditorFlags currentFlags = GameObjectUtility.GetStaticEditorFlags(go);
                    if ((currentFlags & desiredFlags) != desiredFlags)
                    {
                        GameObjectUtility.SetStaticEditorFlags(go, currentFlags | desiredFlags);
                        renderersMarkedStatic++;
                        changed = true;
                    }
                }

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    prefabsUpdated++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        int trapsUnmarked = UnmarkMovingObjectsInScene(activeScene);
        int lightsSetMixed = EnsureSceneLocalLightsAreMixed(activeScene);
        int probesCreated = GenerateWalkableLightProbes(activeScene);

        if (activeScene.IsValid())
            EditorSceneManager.MarkSceneDirty(activeScene);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"[Stage2BakeSetup] Listo!\n" +
            $"- Prefabs de arquitectura actualizados: {prefabsUpdated} ({renderersMarkedStatic} mallas marcadas Static/ContributeGI).\n" +
            $"- Trampas/objetos móviles limpiados de Static: {trapsUnmarked}.\n" +
            $"- Luces locales ajustadas de Baked a Mixed: {lightsSetMixed}.\n" +
            $"- Light Probes generados en pasillos y arenas: {probesCreated} (objeto '{AutoProbeObjectName}').\n" +
            $"- Siguiente paso: Window -> Rendering -> Lighting -> Clear Baked Data (o Generate Lighting), esperar a que termine y guardar con Ctrl+S.");
    }

    private static int EnsureSceneLocalLightsAreMixed(Scene scene)
    {
        int updated = 0;
        GameObject[] roots = scene.GetRootGameObjects();

        for (int r = 0; r < roots.Length; r++)
        {
            Light[] lights = roots[r].GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light == null || light.type == LightType.Directional) continue;

                if (light.lightmapBakeType == LightmapBakeType.Baked)
                {
                    light.lightmapBakeType = LightmapBakeType.Mixed;
                    EditorUtility.SetDirty(light);
                    updated++;
                }
            }
        }

        return updated;
    }

    private static bool ShouldExcludeFromStatic(GameObject go)
    {
        if (go == null) return true;
        if (IsMovingTrapName(go.name)) return true;

        if (go.GetComponent<Light>() != null ||
            go.GetComponent<Animator>() != null ||
            go.GetComponent<Rigidbody>() != null ||
            go.GetComponent<ParticleSystem>() != null ||
            go.GetComponent<AudioSource>() != null ||
            go.GetComponent<BreakableObject>() != null)
        {
            return true;
        }

        return false;
    }

    private static int UnmarkMovingObjectsInScene(Scene scene)
    {
        int unmarked = 0;
        GameObject[] roots = scene.GetRootGameObjects();

        for (int r = 0; r < roots.Length; r++)
        {
            Transform[] transforms = roots[r].GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                GameObject go = transforms[i].gameObject;
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
                if (flags == 0) continue;

                bool isMoving = IsMovingTrapName(go.name) ||
                                go.GetComponent<Animator>() != null ||
                                go.GetComponent<Rigidbody>() != null ||
                                go.GetComponent<BreakableObject>() != null;

                if (isMoving)
                {
                    GameObjectUtility.SetStaticEditorFlags(go, 0);
                    EditorUtility.SetDirty(go);
                    unmarked++;
                }
            }
        }

        return unmarked;
    }

    [MenuItem("Tools/RotBound/Regenerar Solo Light Probes (Stage2)")]
    public static void RegenerateLightProbesOnly()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return;

        int probesCreated = GenerateWalkableLightProbes(activeScene);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Debug.Log($"[Stage2BakeSetup] Light Probes regenerados limpiamente: {probesCreated} puntos en '{AutoProbeObjectName}' (el LightProbeGroup antiguo quedó desactivado). Guarda con Ctrl+S, haz Clear Baked Data y pulsa Generate Lighting.");
    }

    private static int GenerateWalkableLightProbes(Scene scene)
    {
        GameObject probeGo = FindRootObjectByName(scene, AutoProbeObjectName);
        if (probeGo == null)
        {
            probeGo = new GameObject(AutoProbeObjectName);
            SceneManager.MoveGameObjectToScene(probeGo, scene);
        }

        probeGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        probeGo.transform.localScale = Vector3.one;

        LightProbeGroup probeGroup = probeGo.GetComponent<LightProbeGroup>();
        if (probeGroup == null)
            probeGroup = probeGo.AddComponent<LightProbeGroup>();

        List<Vector3> positions = new(512);
        System.Random rng = new(42);
        float minDistSqr = MinProbeDistance3D * MinProbeDistance3D;
        GameObject[] roots = scene.GetRootGameObjects();

        for (int r = 0; r < roots.Length; r++)
        {
            MeshRenderer[] renderers = roots[r].GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || !mr.enabled) continue;
                if (!IsWalkableSurface(mr.gameObject.name)) continue;

                Bounds b = mr.bounds;
                if (b.size.x < 3f || b.size.z < 3f) continue;

                int countX = Mathf.Clamp(Mathf.CeilToInt(b.size.x / ProbeSpacing), 1, MaxProbesPerAxisPerMesh);
                int countZ = Mathf.Clamp(Mathf.CeilToInt(b.size.z / ProbeSpacing), 1, MaxProbesPerAxisPerMesh);
                float stepX = b.size.x / countX;
                float stepZ = b.size.z / countZ;

                Collider col = mr.GetComponent<Collider>();
                float topY = b.max.y;

                for (int ix = 0; ix <= countX; ix++)
                {
                    float x = b.min.x + (ix * stepX);
                    for (int iz = 0; iz <= countZ; iz++)
                    {
                        float z = b.min.z + (iz * stepZ);
                        float surfaceY = topY;

                        if (col != null)
                        {
                            Ray downRay = new(new Vector3(x, topY + 2.0f, z), Vector3.down);
                            if (!col.Raycast(downRay, out RaycastHit hit, b.size.y + 4.0f))
                                continue;
                            surfaceY = hit.point.y;
                        }

                        TryAddSafeProbe(positions, ApplyJitter(new Vector3(x, surfaceY + ProbeHeightLow, z), rng), minDistSqr);
                        TryAddSafeProbe(positions, ApplyJitter(new Vector3(x, surfaceY + ProbeHeightHigh, z), rng), minDistSqr);
                    }
                }
            }
        }

        // Desactiva cualquier otro LightProbeGroup antiguo (ej. 'Light Probe Group') para evitar duplicados.
        LightProbeGroup[] existingGroups = UnityEngine.Object.FindObjectsByType<LightProbeGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < existingGroups.Length; i++)
        {
            if (existingGroups[i] != null && existingGroups[i].gameObject != probeGo && existingGroups[i].gameObject.activeSelf)
            {
                existingGroups[i].gameObject.SetActive(false);
                EditorUtility.SetDirty(existingGroups[i].gameObject);
            }
        }

        probeGroup.probePositions = positions.ToArray();
        EditorUtility.SetDirty(probeGroup);
        return positions.Count;
    }

    private static Vector3 ApplyJitter(Vector3 pos, System.Random rng)
    {
        float jx = (float)(rng.NextDouble() * 2.0 - 1.0) * ProbeJitter;
        float jy = (float)(rng.NextDouble() * 2.0 - 1.0) * (ProbeJitter * 0.6f);
        float jz = (float)(rng.NextDouble() * 2.0 - 1.0) * ProbeJitter;
        return new Vector3(pos.x + jx, pos.y + jy, pos.z + jz);
    }

    private static void TryAddSafeProbe(List<Vector3> list, Vector3 candidate, float minDistSqr)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if ((list[i] - candidate).sqrMagnitude < minDistSqr)
                return;
        }
        list.Add(candidate);
    }

    private static GameObject FindRootObjectByName(Scene scene, string targetName)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == targetName)
                return roots[i];
        }
        return null;
    }

    private static bool IsMovingTrapName(string objName)
    {
        if (string.IsNullOrEmpty(objName)) return false;
        string lower = objName.ToLowerInvariant();
        for (int i = 0; i < MovingTrapKeywords.Length; i++)
        {
            if (lower.Contains(MovingTrapKeywords[i]))
                return true;
        }
        return false;
    }

    private static bool IsWalkableSurface(string objName)
    {
        if (string.IsNullOrEmpty(objName)) return false;
        string lower = objName.ToLowerInvariant();
        for (int i = 0; i < WalkableKeywords.Length; i++)
        {
            if (lower.Contains(WalkableKeywords[i]))
                return true;
        }
        return false;
    }
}
#endif
