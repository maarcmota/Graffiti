using UnityEngine;
using UnityEditor;
using Quantum;
using Unity.AI.Navigation;
using System.Collections.Generic;

public class QuantumPrefabToolsWindow : EditorWindow
{
    private float sizeIncreasePercent = 10f; // X/Z scaling
    private Vector2 scrollPosition;
    private List<string> logMessages = new List<string>();

    [MenuItem("Tools/Afallon//Create Box Collider 3D + NavMesh Setup")]
    public static void ShowWindow()
    {
        var window = GetWindow<QuantumPrefabToolsWindow>("Quantum Prefab Tools");
        window.minSize = new Vector2(400, 320);
    }

    private void OnGUI()
    {
        GUILayout.Space(10);
        GUILayout.Label("Quantum Prefab Collider Utility", EditorStyles.boldLabel);
        GUILayout.Label(
            "Processes selected prefabs to:\n" +
            "• Add or update BoxCollider\n" +
            "• Add or update Quantum Static Box Collider 3D\n" +
            "• Add or update NavMesh Modifier Volume\n" +
            "    • X Y Z scaled by slider\n" +
        
            "• Set Layer to 'Wall' and mark Static", EditorStyles.wordWrappedLabel
        );

        GUILayout.Space(10);
        sizeIncreasePercent = EditorGUILayout.Slider("NavMesh Volume X/Z Size Increase (%)", sizeIncreasePercent, 0f, 20f);

        GUILayout.Space(10);
        int selectedCount = Selection.GetFiltered(typeof(GameObject), SelectionMode.Assets).Length;
        GUILayout.Label($"Selected Prefabs: {selectedCount}", EditorStyles.miniLabel);

        GUILayout.Space(10);
        if (GUILayout.Button("▶ Process Selected Prefabs", GUILayout.Height(35)))
        {
            logMessages.Clear();
            ProcessSelectedPrefabs(sizeIncreasePercent / 100f, logMessages);
        }

        GUILayout.Space(10);
        GUILayout.Label("🧾 Log:", EditorStyles.boldLabel);

        scrollPosition = GUILayout.BeginScrollView(scrollPosition, "box", GUILayout.ExpandHeight(true));
        if (logMessages.Count == 0)
        {
            GUILayout.Label("<No logs yet>", EditorStyles.miniLabel);
        }
        else
        {
            foreach (string log in logMessages)
            {
                GUILayout.Label(log, EditorStyles.wordWrappedMiniLabel);
            }
        }
        GUILayout.EndScrollView();

        GUILayout.Space(5);
        if (GUILayout.Button("🗑 Clear Log", GUILayout.Height(25)))
        {
            logMessages.Clear();
        }

        GUILayout.Space(10);
        EditorGUILayout.HelpBox("Select prefab assets in the Project window before running.\nAll modifier volumes will be overridden with new settings.", MessageType.Info);
    }

    private static void ProcessSelectedPrefabs(float sizeIncrease, List<string> logMessages)
    {
        int wallLayer = UnityEngine.LayerMask.NameToLayer("Wall");
        int defaultLayer = UnityEngine.LayerMask.NameToLayer("Default");

        if (wallLayer == -1)
        {
            logMessages.Add("⚠️ Layer 'Wall' does not exist. Please create it in Project Settings > Tags and Layers.");
        }

        Object[] selectedAssets = Selection.GetFiltered(typeof(GameObject), SelectionMode.Assets);
        int processed = 0;

        foreach (Object asset in selectedAssets)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            logMessages.Add($"▶ Processing Prefab: {prefab.name}");

            GameObject prefabInstance = PrefabUtility.LoadPrefabContents(path);
            ProcessChildren(prefabInstance.transform, defaultLayer, wallLayer, sizeIncrease, logMessages);

            PrefabUtility.SaveAsPrefabAsset(prefabInstance, path);
            PrefabUtility.UnloadPrefabContents(prefabInstance);

            processed++;
        }

        logMessages.Add($"✅ Finished processing {processed} prefab(s).");
        Debug.Log($"✅ Processed {processed} prefab(s). Updated Quantum colliders + NavMesh volumes.");
    }

    private static void ProcessChildren(Transform parent, int defaultLayer, int wallLayer, float sizeIncrease, List<string> logMessages)
    {
        foreach (Transform child in parent)
        {
            if (child.GetComponent<MeshRenderer>() != null)
            {
                GameObject go = child.gameObject;

                // --- Mark as Static ---
                GameObjectUtility.SetStaticEditorFlags(go,
                    StaticEditorFlags.BatchingStatic |
                    StaticEditorFlags.NavigationStatic |
                    StaticEditorFlags.OccluderStatic |
                    StaticEditorFlags.OccludeeStatic |
                    StaticEditorFlags.ReflectionProbeStatic |
                    StaticEditorFlags.ContributeGI);

                // --- Change layer Default → Wall ---
                if (wallLayer != -1 && go.layer == defaultLayer)
                {
                    go.layer = wallLayer;
                }

                // --- Add or Update BoxCollider ---
                BoxCollider boxCollider = go.GetComponent<BoxCollider>();
                if (boxCollider == null)
                {
                    boxCollider = go.AddComponent<BoxCollider>();
                    logMessages.Add($"   • Added BoxCollider to {go.name}");
                }

                // --- Add or Update QuantumStaticBoxCollider3D ---
                QuantumStaticBoxCollider3D quantumCollider = go.GetComponent<QuantumStaticBoxCollider3D>();
                if (quantumCollider == null)
                {
                    quantumCollider = go.AddComponent<QuantumStaticBoxCollider3D>();
                    logMessages.Add($"   • Added QuantumStaticBoxCollider3D to {go.name}");
                }

                quantumCollider.SourceCollider = boxCollider;

                // --- Add or Update NavMeshModifierVolume ---
                NavMeshModifierVolume navVolume = go.GetComponent<NavMeshModifierVolume>();
                bool added = false;
                if (navVolume == null)
                {
                    navVolume = go.AddComponent<NavMeshModifierVolume>();
                    added = true;
                }

                // X/Z scaled by slider, Y = 2x slider-scaled BoxCollider height, center aligned
                Vector3 colliderSize = boxCollider.size;
                Vector3 colliderCenter = boxCollider.center;

                float xSize = colliderSize.x * (1f + sizeIncrease);
                float zSize = colliderSize.z * (1f + sizeIncrease);
                float ySize = colliderSize.y * (1f + sizeIncrease*xSize) ; // <-- 2x slider-scaled

                Vector3 newSize = new Vector3(xSize, ySize, zSize);
                Vector3 newCenter = colliderCenter; // Center aligned

                navVolume.size = newSize;
                navVolume.center = newCenter;
                navVolume.area = 1; // Not Walkable

                EditorUtility.SetDirty(go);

                // Logging
                if (added)
                    logMessages.Add($"   • Added NavMeshModifierVolume to {go.name}");
                else
                    logMessages.Add($"   • Updated NavMeshModifierVolume on {go.name}");
            }

            // Recursive for nested children
            ProcessChildren(child, defaultLayer, wallLayer, sizeIncrease, logMessages);
        }
    }
}
