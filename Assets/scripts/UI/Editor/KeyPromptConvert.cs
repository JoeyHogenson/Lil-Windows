using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Bakes the <see cref="KeyPrompt"/> conversion into the open scenes so it's saved and editable.</summary>
public static class KeyPromptConvert
{
    [MenuItem("Lil Windows/UI/Convert Baked-Text Prompts In Open Scenes")]
    private static void ConvertOpenScenes()
    {
        int converted = 0;
        foreach(var image in Object.FindObjectsByType<UnityEngine.UI.Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if(!KeyPrompt.TryGetAction(image, out string action)) continue;
            Undo.RegisterFullObjectHierarchyUndo(image.gameObject, "Convert baked-text prompt");
            KeyPrompt prompt = KeyPrompt.Convert(image, action);
            if(prompt == null) continue;
            foreach(Transform child in prompt.transform) Undo.RegisterCreatedObjectUndo(child.gameObject, "Convert baked-text prompt");
            EditorSceneManager.MarkSceneDirty(image.gameObject.scene);
            converted++;
        }
        Debug.Log("[KeyPrompt] Converted " + converted + " baked-text prompt(s). Save the scene to keep them.");
    }
}
