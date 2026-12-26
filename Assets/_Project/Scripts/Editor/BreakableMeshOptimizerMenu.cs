#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BreakableMeshOptimizerMenu
{
    private const string GeneratedMeshesFolder = "Assets/_Project/Art/Generated/Breakables";

    [MenuItem("Tools/RotBound/Generar IntactVisual en Rompibles")]
    public static void GenerateIntactVisualsForBreakables()
    {
        EnsureFolderExists(GeneratedMeshesFolder);

        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" });
        int optimizedPrefabs = 0;
        int reducedRenderers = 0;
        int skippedCount = 0;

        for (int g = 0; g < prefabGuids.Length; g++)
        {
            string prefabPath = AssetDatabase.GUIDToAssetPath(prefabGuids[g]);
            GameObject assetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (assetPrefab == null) continue;

            BreakableObject breakableAsset = assetPrefab.GetComponent<BreakableObject>();
            if (breakableAsset == null) continue;

            // Los cofres tienen tapa animada (ChestController): no combinar sus mallas.
            if (assetPrefab.GetComponent<ChestController>() != null)
            {
                skippedCount++;
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) continue;

            try
            {
                BreakableObject breakable = root.GetComponent<BreakableObject>();
                SerializedObject so = new(breakable);

                SerializedProperty intactProp = so.FindProperty("_intactVisual");
                SerializedProperty fracturedProp = so.FindProperty("_fracturedContainer");
                SerializedProperty piecesProp = so.FindProperty("_meshPieces");

                if (intactProp.objectReferenceValue != null)
                {
                    skippedCount++;
                    continue;
                }

                List<MeshRenderer> pieceRenderers = new();
                for (int i = 0; i < piecesProp.arraySize; i++)
                {
                    if (piecesProp.GetArrayElementAtIndex(i).objectReferenceValue is MeshRenderer mr)
                    {
                        pieceRenderers.Add(mr);
                    }
                }

                if (pieceRenderers.Count < 2)
                {
                    skippedCount++;
                    continue;
                }

                // Verifica que las piezas no tengan hijos ni luces/componentes que deban permanecer activos.
                bool hasUnsafeHierarchy = false;
                for (int i = 0; i < pieceRenderers.Count; i++)
                {
                    Transform t = pieceRenderers[i].transform;
                    if (t == root.transform ||
                        t.childCount > 0 ||
                        t.GetComponent<Collider>() != null ||
                        t.GetComponent<Light>() != null ||
                        t.GetComponent<AudioSource>() != null ||
                        t.GetComponent<ParticleSystem>() != null)
                    {
                        hasUnsafeHierarchy = true;
                        break;
                    }
                }

                if (hasUnsafeHierarchy)
                {
                    Debug.LogWarning($"[BreakableOptimizer] Omitido '{assetPrefab.name}' por jerarquía con hijos/luces en piezas.");
                    skippedCount++;
                    continue;
                }

                // Agrupa sub-mallas por Material único (conserva materiales, texturas y UVs exactamente iguales).
                Dictionary<Material, List<CombineInstance>> byMaterial = new();
                List<Material> materialOrder = new();
                Matrix4x4 rootWorldToLocal = root.transform.worldToLocalMatrix;
                int totalVertices = 0;

                for (int i = 0; i < pieceRenderers.Count; i++)
                {
                    MeshRenderer mr = pieceRenderers[i];
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;

                    Mesh mesh = mf.sharedMesh;
                    Material[] mats = mr.sharedMaterials;
                    Matrix4x4 toRootMatrix = rootWorldToLocal * mf.transform.localToWorldMatrix;

                    int subMeshCount = Mathf.Min(mesh.subMeshCount, mats.Length);
                    for (int s = 0; s < subMeshCount; s++)
                    {
                        Material mat = mats[s];
                        if (mat == null) continue;

                        if (!byMaterial.TryGetValue(mat, out List<CombineInstance> list))
                        {
                            list = new List<CombineInstance>();
                            byMaterial.Add(mat, list);
                            materialOrder.Add(mat);
                        }

                        list.Add(new CombineInstance
                        {
                            mesh = mesh,
                            subMeshIndex = s,
                            transform = toRootMatrix
                        });
                    }

                    totalVertices += mesh.vertexCount;
                }

                if (materialOrder.Count == 0)
                {
                    skippedCount++;
                    continue;
                }

                // Paso 1: combinar cada grupo de material en 1 sub-malla.
                List<Mesh> tempSubMeshes = new(materialOrder.Count);
                CombineInstance[] finalSubCombines = new CombineInstance[materialOrder.Count];

                for (int m = 0; m < materialOrder.Count; m++)
                {
                    List<CombineInstance> group = byMaterial[materialOrder[m]];
                    Mesh subMesh = new()
                    {
                        indexFormat = totalVertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
                    };
                    subMesh.CombineMeshes(group.ToArray(), mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);
                    tempSubMeshes.Add(subMesh);

                    finalSubCombines[m] = new CombineInstance
                    {
                        mesh = subMesh,
                        subMeshIndex = 0,
                        transform = Matrix4x4.identity
                    };
                }

                // Paso 2: unir todas las sub-mallas en 1 solo Mesh asset.
                Mesh combinedMesh = new()
                {
                    name = $"{assetPrefab.name}_Intact",
                    indexFormat = totalVertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                combinedMesh.CombineMeshes(finalSubCombines, mergeSubMeshes: false, useMatrices: false, hasLightmapData: false);
                combinedMesh.RecalculateBounds();

                for (int i = 0; i < tempSubMeshes.Count; i++)
                {
                    Object.DestroyImmediate(tempSubMeshes[i]);
                }

                string safeName = SanitizeFileName(assetPrefab.name);
                string meshAssetPath = $"{GeneratedMeshesFolder}/{safeName}_Intact.asset";

                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath) != null)
                {
                    AssetDatabase.DeleteAsset(meshAssetPath);
                }
                AssetDatabase.CreateAsset(combinedMesh, meshAssetPath);

                // Crear IntactVisual (1 solo MeshRenderer visible mientras el prop está entero).
                GameObject intactVisualGo = new("IntactVisual");
                intactVisualGo.layer = root.layer;
                intactVisualGo.transform.SetParent(root.transform, false);
                intactVisualGo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                intactVisualGo.transform.localScale = Vector3.one;

                MeshFilter intactMf = intactVisualGo.AddComponent<MeshFilter>();
                intactMf.sharedMesh = combinedMesh;

                MeshRenderer intactMr = intactVisualGo.AddComponent<MeshRenderer>();
                intactMr.sharedMaterials = materialOrder.ToArray();
                intactMr.shadowCastingMode = ShadowCastingMode.On;
                intactMr.receiveShadows = true;
                intactMr.renderingLayerMask = pieceRenderers[0].renderingLayerMask;

                // Agrupar piezas fracturadas en un contenedor desactivado hasta el momento de romperse.
                GameObject fracturedContainerGo = fracturedProp.objectReferenceValue as GameObject;
                if (fracturedContainerGo == null)
                {
                    fracturedContainerGo = new("FracturedContainer");
                    fracturedContainerGo.layer = root.layer;
                    fracturedContainerGo.transform.SetParent(root.transform, false);
                    fracturedContainerGo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    fracturedContainerGo.transform.localScale = Vector3.one;
                }

                for (int i = 0; i < pieceRenderers.Count; i++)
                {
                    MeshRenderer mr = pieceRenderers[i];
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.transform.SetParent(fracturedContainerGo.transform, worldPositionStays: true);
                }

                fracturedContainerGo.SetActive(false);

                intactProp.objectReferenceValue = intactVisualGo;
                fracturedProp.objectReferenceValue = fracturedContainerGo;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

                optimizedPrefabs++;
                reducedRenderers += (pieceRenderers.Count - 1);
                Debug.Log($"[BreakableOptimizer] '{assetPrefab.name}': {pieceRenderers.Count} MeshRenderers -> 1 IntactVisual ({materialOrder.Count} mat(s)). Piezas intactas en FracturedContainer.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[BreakableOptimizer] Listo: {optimizedPrefabs} prefabs optimizados (-{reducedRenderers} MeshRenderers por instancia). Omitidos: {skippedCount}.");
    }

    private static void EnsureFolderExists(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;

        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static string SanitizeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        for (int i = 0; i < invalid.Length; i++)
        {
            name = name.Replace(invalid[i], '_');
        }
        return name;
    }
}
#endif
