#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class PerformanceOptimizerMenu
{
    private const string CandelabraPrefabPath = "Assets/_Project/Prefabs/Enviroment/Catedral/PropsCatedral/Light Objects/CandelabraPrefab.prefab";

    private static readonly string[] UiPrefabPaths =
    {
        "Assets/_Project/Prefabs/UI/Menu UI.prefab",
        "Assets/_Project/Prefabs/UI/Inventory UI.prefab",
        "Assets/_Project/Prefabs/UI/Stadistics UI.prefab",
        "Assets/_Project/Prefabs/UI/Mobile UI.prefab"
    };

    [MenuItem("Tools/RotBound/Optimizar CandelabraPrefab (BoxCollider)")]
    public static void OptimizeCandelabraCollider()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(CandelabraPrefabPath);
        if (root == null)
        {
            Debug.LogError($"[PerformanceOptimizer] No se pudo cargar: {CandelabraPrefabPath}");
            return;
        }

        try
        {
            if (root.GetComponentInChildren<BreakableObject>(true) != null)
            {
                Debug.LogWarning("[PerformanceOptimizer] Se omitió CandelabraPrefab porque contiene BreakableObject.");
                return;
            }

            MeshCollider[] meshColliders = root.GetComponentsInChildren<MeshCollider>(true);
            MeshFilter[] meshFilters = root.GetComponentsInChildren<MeshFilter>(true);

            bool hasBounds = false;
            Bounds combinedLocalBounds = default;

            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds meshBounds = mf.sharedMesh.bounds;
                Vector3 center = meshBounds.center;
                Vector3 extents = meshBounds.extents;

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 localCorner = center + Vector3.Scale(extents, new Vector3(sx, sy, sz));
                            Vector3 worldCorner = mf.transform.TransformPoint(localCorner);
                            Vector3 rootLocalCorner = root.transform.InverseTransformPoint(worldCorner);

                            if (!hasBounds)
                            {
                                combinedLocalBounds = new Bounds(rootLocalCorner, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                combinedLocalBounds.Encapsulate(rootLocalCorner);
                            }
                        }
                    }
                }
            }

            if (!hasBounds)
            {
                Debug.LogWarning("[PerformanceOptimizer] No se encontraron mallas válidas en CandelabraPrefab.");
                return;
            }

            for (int i = 0; i < meshColliders.Length; i++)
            {
                if (meshColliders[i] != null)
                    Object.DestroyImmediate(meshColliders[i], true);
            }

            BoxCollider box = root.GetComponent<BoxCollider>();
            if (box == null)
                box = root.AddComponent<BoxCollider>();

            box.center = combinedLocalBounds.center;
            box.size = combinedLocalBounds.size;
            box.isTrigger = false;

            PrefabUtility.SaveAsPrefabAsset(root, CandelabraPrefabPath);
            Debug.Log($"[PerformanceOptimizer] CandelabraPrefab optimizado: {meshColliders.Length} MeshColliders reemplazados por 1 BoxCollider (center={box.center}, size={box.size}).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [MenuItem("Tools/RotBound/Limpiar RaycastTarget Decorativos en UI")]
    public static void CleanDecorativeUiRaycastTargets()
    {
        int totalDisabled = 0;

        for (int p = 0; p < UiPrefabPaths.Length; p++)
        {
            string path = UiPrefabPaths[p];
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) continue;

            try
            {
                HashSet<Graphic> protectedGraphics = new();

                Selectable[] selectables = root.GetComponentsInChildren<Selectable>(true);
                for (int i = 0; i < selectables.Length; i++)
                {
                    if (selectables[i].targetGraphic != null)
                        protectedGraphics.Add(selectables[i].targetGraphic);

                    if (selectables[i].TryGetComponent(out Graphic ownGraphic))
                        protectedGraphics.Add(ownGraphic);
                }

                ScrollRect[] scrollRects = root.GetComponentsInChildren<ScrollRect>(true);
                for (int i = 0; i < scrollRects.Length; i++)
                {
                    if (scrollRects[i].TryGetComponent(out Graphic srGraphic))
                        protectedGraphics.Add(srGraphic);

                    if (scrollRects[i].viewport != null && scrollRects[i].viewport.TryGetComponent(out Graphic vpGraphic))
                        protectedGraphics.Add(vpGraphic);
                }

                int prefabDisabled = 0;
                Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);

                for (int i = 0; i < graphics.Length; i++)
                {
                    Graphic g = graphics[i];
                    if (g == null || !g.raycastTarget) continue;
                    if (protectedGraphics.Contains(g)) continue;
                    if (g.GetComponent<IEventSystemHandler>() != null) continue;
                    if (g.GetComponent<Mask>() != null) continue;

                    g.raycastTarget = false;
                    prefabDisabled++;
                }

                if (prefabDisabled > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    totalDisabled += prefabDisabled;
                    Debug.Log($"[PerformanceOptimizer] {path}: {prefabDisabled} RaycastTarget decorativos desactivados.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        Debug.Log($"[PerformanceOptimizer] Total RaycastTarget decorativos desactivados: {totalDisabled}.");
    }
}
#endif
