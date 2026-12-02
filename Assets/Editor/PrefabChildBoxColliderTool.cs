using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class PrefabChildBoxColliderTool
{
    private const string MenuPath = "Tools/Graffiti/Add Box Colliders To Mesh Children";

    [MenuItem(MenuPath)]
    private static void AddBoxCollidersToSelectedPrefabs()
    {
        GameObject[] selectedAssets = Selection.GetFiltered<GameObject>(SelectionMode.Assets);
        var prefabsToProcess = new List<GameObject>();
        var skippedAssets = new List<string>();

        foreach (GameObject asset in selectedAssets)
        {
            PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(asset);
            if (assetType == PrefabAssetType.Regular || assetType == PrefabAssetType.Variant)
                prefabsToProcess.Add(asset);
            else
                skippedAssets.Add(asset.name);
        }

        if (prefabsToProcess.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "No Editable Prefabs Selected",
                "Select one or more regular prefab assets or prefab variants in the Project window.",
                "OK");
            return;
        }

        string message = "Add default BoxColliders to child GameObjects with a MeshRenderer and save the selected prefab assets?";
        if (skippedAssets.Count > 0)
            message += "\n\nSkipped non-prefab or model assets: " + string.Join(", ", skippedAssets);

        if (!EditorUtility.DisplayDialog("Add Child BoxColliders", message, "Add Colliders", "Cancel"))
            return;

        foreach (GameObject prefabAsset in prefabsToProcess)
            ProcessPrefab(prefabAsset);
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateAddBoxCollidersToSelectedPrefabs()
    {
        foreach (GameObject asset in Selection.GetFiltered<GameObject>(SelectionMode.Assets))
        {
            PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(asset);
            if (assetType == PrefabAssetType.Regular || assetType == PrefabAssetType.Variant)
                return true;
        }

        return false;
    }

    private static void ProcessPrefab(GameObject prefabAsset)
    {
        string prefabPath = AssetDatabase.GetAssetPath(prefabAsset);
        if (string.IsNullOrEmpty(prefabPath))
        {
            Debug.LogError($"Could not resolve the asset path for prefab '{prefabAsset.name}'.");
            return;
        }

        GameObject prefabContents = PrefabUtility.LoadPrefabContents(prefabPath);
        int addedCount = 0;
        int existingCount = 0;

        try
        {
            AddCollidersToChildren(prefabContents.transform, ref addedCount, ref existingCount);

            if (addedCount == 0)
            {
                Debug.Log($"No BoxColliders added to '{prefabPath}'. Existing colliders: {existingCount}.");
                return;
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(prefabContents, prefabPath, out bool success);
            if (!success || savedPrefab == null)
            {
                Debug.LogError($"Failed to save prefab '{prefabPath}' after adding BoxColliders.");
                return;
            }

            Debug.Log($"Added {addedCount} BoxCollider(s) to child MeshRenderer object(s) in '{prefabPath}'. Existing colliders: {existingCount}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabContents);
        }
    }

    private static void AddCollidersToChildren(Transform parent, ref int addedCount, ref int existingCount)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.GetComponent<MeshRenderer>() != null)
            {
                BoxCollider collider = child.GetComponent<BoxCollider>();
                if (collider == null)
                {
                    collider = child.gameObject.AddComponent<BoxCollider>();
                    addedCount++;
                    Debug.Log($"Added BoxCollider to '{child.name}' with size {collider.size}.");
                }
                else
                {
                    existingCount++;
                }
            }

            AddCollidersToChildren(child, ref addedCount, ref existingCount);
        }
    }
}
