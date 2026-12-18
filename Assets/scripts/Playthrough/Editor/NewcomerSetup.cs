using PixelCrushers.DialogueSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Applies the playthrough-1 ("Newcomer") scene setup to the open scene, in the Editor so unsaved work is kept:
/// - fixes Dialogue System Triggers that name conversations missing from the database (the manuals, the
///   solitary cell's vent trigger);
/// - adds "Newcomer Spawn" and "Newcomer Count Zone" under "Playthrough Spawns";
/// - adds the Newcomer option (first, as in the Outlines doc) to the PlaythroughDirector.
/// Safe to run again: anything already in place is left alone.
/// </summary>
public static class NewcomerSetup
{
    private static readonly Vector3 SpawnPosition = new Vector3(619.03f, 83.2f, 439.1f);
    private static readonly Vector3 ZonePosition = new Vector3(616.3f, 82.966f, 442f);
    private static readonly Vector3 ZoneSize = new Vector3(6.86f, 16.99f, 9.59f);

    [MenuItem("Lil Windows/Playthrough/Apply Newcomer Setup + Trigger Fixes")]
    private static void Apply()
    {
        var report = new System.Text.StringBuilder("[NewcomerSetup]\n");
        FixTriggers(report);
        Transform spawn, zoneTransform;
        BoxCollider zone = EnsureSpawnAndZone(report, out spawn, out zoneTransform);
        AddOption(spawn, zone, report);
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log(report.Append("Save the scene to keep it.").ToString());
    }

    private static void FixTriggers(System.Text.StringBuilder report)
    {
        foreach(DialogueSystemTrigger trigger in Object.FindObjectsByType<DialogueSystemTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string current = trigger.conversation ?? "";
            string fixedTitle = null;
            if(current == "Manual" || current.Contains("Prisoner Manual (PT1 Overlay)")) fixedTitle = "Lil Windows Manual";
            else if(current == "Reily") fixedTitle = "Vent Conversation";
            if(fixedTitle == null) continue;
            Undo.RecordObject(trigger, "Fix conversation title");
            trigger.conversation = fixedTitle;
            PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
            report.AppendLine("Trigger on '" + trigger.name + "': '" + current + "' -> '" + fixedTitle + "'");
        }
    }

    private static BoxCollider EnsureSpawnAndZone(System.Text.StringBuilder report, out Transform spawn, out Transform zoneTransform)
    {
        GameObject parent = GameObject.Find("Playthrough Spawns");
        if(parent == null)
        {
            parent = new GameObject("Playthrough Spawns");
            Undo.RegisterCreatedObjectUndo(parent, "Add Playthrough Spawns");
        }

        spawn = parent.transform.Find("Newcomer Spawn");
        if(spawn == null)
        {
            spawn = new GameObject("Newcomer Spawn").transform;
            Undo.RegisterCreatedObjectUndo(spawn.gameObject, "Add Newcomer Spawn");
            spawn.SetParent(parent.transform, false);
            spawn.position = SpawnPosition;
            report.AppendLine("Added Newcomer Spawn at " + SpawnPosition + " (check it's inside the cell).");
        }

        zoneTransform = parent.transform.Find("Newcomer Count Zone");
        if(zoneTransform == null)
        {
            zoneTransform = new GameObject("Newcomer Count Zone").transform;
            Undo.RegisterCreatedObjectUndo(zoneTransform.gameObject, "Add Newcomer Count Zone");
            zoneTransform.SetParent(parent.transform, false);
            zoneTransform.position = ZonePosition;
            report.AppendLine("Added Newcomer Count Zone at " + ZonePosition + ".");
        }
        BoxCollider zone = zoneTransform.GetComponent<BoxCollider>();
        if(zone == null)
        {
            zone = Undo.AddComponent<BoxCollider>(zoneTransform.gameObject);
            zone.isTrigger = true;
            zone.size = ZoneSize;
        }
        return zone;
    }

    private static void AddOption(Transform spawn, BoxCollider zone, System.Text.StringBuilder report)
    {
        PlaythroughDirector director = Object.FindFirstObjectByType<PlaythroughDirector>(FindObjectsInactive.Include);
        if(director == null)
        {
            report.AppendLine("No PlaythroughDirector in the scene; option not added.");
            return;
        }
        var so = new SerializedObject(director);
        SerializedProperty options = so.FindProperty("options");
        for(int i = 0; i < options.arraySize; i++)
        {
            if(options.GetArrayElementAtIndex(i).FindPropertyRelative("character").intValue == (int)PlayableCharacter.Newcomer)
            {
                report.AppendLine("PlaythroughDirector already has the Newcomer option.");
                return;
            }
        }
        options.InsertArrayElementAtIndex(0);
        SerializedProperty option = options.GetArrayElementAtIndex(0);
        option.FindPropertyRelative("character").intValue = (int)PlayableCharacter.Newcomer;
        option.FindPropertyRelative("displayName").stringValue = "You";
        option.FindPropertyRelative("description").stringValue = "Pulled over on the way to class. Booked, given a number, and handed a manual.";
        option.FindPropertyRelative("spawnPoint").objectReferenceValue = spawn;
        option.FindPropertyRelative("countZone").objectReferenceValue = zone;
        option.FindPropertyRelative("startConversation").stringValue = "College Playthrough Opening Sequence";
        so.ApplyModifiedProperties();
        report.AppendLine("Added the Newcomer option to the PlaythroughDirector (first).");
    }
}
