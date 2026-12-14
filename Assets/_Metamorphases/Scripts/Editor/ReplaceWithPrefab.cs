using UnityEditor;
using UnityEngine;

// HERRAMIENTA DE EDITOR (14/12) · Metamorphases → Reemplazar selección por prefab
// Cambia los objetos seleccionados en la Hierarchy por copias de un prefab, en el MISMO sitio:
// misma posición, giro, escala, padre y orden en la Hierarchy (y, si quieres, el mismo nombre).
// Se puede deshacer con Ctrl+Z. No toca nada del juego: solo existe en el editor.
public class ReplaceWithPrefab : EditorWindow
{
    GameObject prefab;
    bool keepName = false;
    bool keepScale = true;

    [MenuItem("Metamorphases/Reemplazar selección por prefab")]
    static void Open() => GetWindow<ReplaceWithPrefab>("Reemplazar por prefab");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("1. Selecciona en la Hierarchy los objetos a cambiar.\n" +
                                "2. Arrastra aquí el prefab (desde el Project).\n" +
                                "3. Pulsa Reemplazar. (Ctrl+Z para deshacer)", MessageType.Info);
        prefab = (GameObject)EditorGUILayout.ObjectField("Prefab", prefab, typeof(GameObject), false);
        keepName = EditorGUILayout.Toggle("Mantener los nombres", keepName);
        keepScale = EditorGUILayout.Toggle("Mantener la escala", keepScale);

        GameObject[] sel = Selection.gameObjects;
        EditorGUILayout.LabelField($"Seleccionados en la escena: {sel.Length}");

        using (new EditorGUI.DisabledScope(prefab == null || sel.Length == 0))
        {
            if (GUILayout.Button($"Reemplazar {sel.Length} objeto(s)", GUILayout.Height(30)))
                Replace(sel);
        }
    }

    void Replace(GameObject[] targets)
    {
        if (PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.NotAPrefab)
        {
            EditorUtility.DisplayDialog("Reemplazar por prefab", "Arrastra un prefab de la ventana Project.", "Vale");
            return;
        }

        Undo.SetCurrentGroupName("Reemplazar por prefab");
        int group = Undo.GetCurrentGroup();
        var created = new System.Collections.Generic.List<Object>();

        foreach (GameObject old in targets)
        {
            if (old == null || EditorUtility.IsPersistent(old)) continue;   // solo objetos de la escena
            Transform t = old.transform;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.scene);
            Undo.RegisterCreatedObjectUndo(inst, "Reemplazar por prefab");
            inst.transform.SetParent(t.parent, false);
            inst.transform.SetSiblingIndex(t.GetSiblingIndex());
            inst.transform.localPosition = t.localPosition;
            inst.transform.localRotation = t.localRotation;
            if (keepScale) inst.transform.localScale = t.localScale;
            if (keepName) inst.name = old.name;
            inst.SetActive(old.activeSelf);

            created.Add(inst);
            Undo.DestroyObjectImmediate(old);
        }

        Undo.CollapseUndoOperations(group);
        Selection.objects = created.ToArray();
        Debug.Log($"[Reemplazar por prefab] {created.Count} objeto(s) cambiados por '{prefab.name}'.");
    }
}
