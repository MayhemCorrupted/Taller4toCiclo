#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ItemPickupNotificationEditorMenu
{
    private const string GameplayUiPrefabPath = "Assets/_Project/Prefabs/UI/Gameplay UI.prefab";
    private const string BackgroundTexturePath = "Assets/_Project/Art/Textures/HUD/Gameplay/Textura.png";

    [MenuItem("Tools/RotBound/Instalar UI de Item Recogido en Gameplay UI")]
    public static void InstallInGameplayUI()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(GameplayUiPrefabPath);
        if (root == null)
        {
            Debug.LogError($"[ItemPickupNotification] No se pudo cargar: {GameplayUiPrefabPath}");
            return;
        }

        try
        {
            if (root.GetComponentInChildren<ItemPickupNotificationUI>(true) != null)
            {
                Debug.Log("[ItemPickupNotification] Gameplay UI.prefab ya contiene ItemPickupNotificationUI.");
                return;
            }

            PlayerHUD hud = root.GetComponentInChildren<PlayerHUD>(true);
            Transform targetParent = hud != null ? hud.transform : root.transform;

            Image frameSource = null;
            Transform fastItemBg = FindChildRecursive(root.transform, "FastItemBG");
            if (fastItemBg != null)
                frameSource = fastItemBg.GetComponent<Image>();

            TMP_FontAsset fontAsset = null;
            TMP_Text existingTmp = root.GetComponentInChildren<TMP_Text>(true);
            if (existingTmp != null)
                fontAsset = existingTmp.font;

            Sprite frameSprite = frameSource != null ? frameSource.sprite : null;
            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundTexturePath);
            ItemPickupNotificationUI created = ItemPickupNotificationUI.BuildNotificationHierarchy(targetParent, frameSprite, fontAsset, bgSprite);

            if (created != null)
            {
                PrefabUtility.SaveAsPrefabAsset(root, GameplayUiPrefabPath);
                Debug.Log("[ItemPickupNotification] Instalado correctamente en Gameplay UI.prefab.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform FindChildRecursive(Transform parent, string targetName)
    {
        if (parent.name == targetName) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChildRecursive(parent.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }
}
#endif
