using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class PrefabFlattenWindow : EditorWindow
{
    private Vector2 scrollPos;
    private List<string> logList = new List<string>();

    [MenuItem("Tools/Afallon/Flatten Prefab Asset and Remove Root")]
    public static void ShowWindow()
    {
        PrefabFlattenWindow window = GetWindow<PrefabFlattenWindow>("Prefab Flattener");
        window.minSize = new Vector2(400, 300);
    }

    private void OnGUI()
    {
        GUILayout.Label("Flatten Prefabs with Prefab Instances", EditorStyles.boldLabel);

        if (GUILayout.Button("Process Selected Prefabs"))
        {
            ProcessSelectedPrefabs();
        }

        GUILayout.Space(10);
        GUILayout.Label("Log", EditorStyles.boldLabel);

        scrollPos = GUILayout.BeginScrollView(scrollPos);
        foreach (string log in logList)
        {
            GUILayout.Label(log);
        }
        GUILayout.EndScrollView();
    }

    private void ProcessSelectedPrefabs()
    {
        logList.Clear(); // Clear previous log
        Object[] selectedPrefabs = Selection.GetFiltered(typeof(GameObject), SelectionMode.Assets);

        foreach (Object obj in selectedPrefabs)
        {
            string path = AssetDatabase.GetAssetPath(obj);
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(path);

            // Check if the prefab has at least one prefab instance
            bool hasPrefabInstance = false;
            foreach (Transform child in prefabRoot.transform)
            {
                if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
                {
                    hasPrefabInstance = true;
                    break;
                }
            }

            if (!hasPrefabInstance)
            {
                logList.Add($"[IGNORED] '{prefabRoot.name}' does not contain prefab instances.");
                PrefabUtility.UnloadPrefabContents(prefabRoot);
                continue;
            }

            List<Transform> finalChildren = new List<Transform>();

            // Iterate over all root children
            foreach (Transform child in prefabRoot.transform)
            {
                if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
                {
                    PrefabUtility.UnpackPrefabInstance(child.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }

                for (int i = 0; i < child.childCount; i++)
                {
                    Transform t = child.GetChild(i);
                    t.SetParent(prefabRoot.transform, true); // Keep world transform
                    finalChildren.Add(t);
                }
            }

            // Remove original children
            foreach (Transform child in prefabRoot.transform)
            {
                GameObject.DestroyImmediate(child.gameObject);
            }

            // Move finalChildren to root
            foreach (Transform t in finalChildren)
            {
                t.SetParent(prefabRoot.transform, true);
            }

            // Save the prefab
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, path);
            PrefabUtility.UnloadPrefabContents(prefabRoot);

            logList.Add($"[UPDATED] '{obj.name}' processed successfully.");
        }
    }
}
