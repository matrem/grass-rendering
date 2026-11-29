using UnityEditor;
using UnityEngine;

namespace GaiaGames.Diagnostics.Editor
{
    /// <summary>
    /// Editor menu entries of the diagnostics package. Unity finds <see cref="MenuItem"/> methods in internal classes too.
    /// </summary>
    internal static class DiagnosticsMenuItems
    {
        private const string DebugHudPrefabPath = "Packages/com.gaiagames.diagnostics/Runtime/DebugHud.prefab";

        /// <summary>Adds the debug HUD prefab to the open scene, under the selected object if any.</summary>
        // One company submenu for every GaiaGames package; a package submenu only once it has several entries (CodingRules 1).
        [MenuItem("GameObject/GaiaGames/Debug HUD", false, 10)]
        public static void CreateDebugHud(MenuCommand command)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DebugHudPrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            GameObjectUtility.SetParentAndAlign(instance, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(instance, "Create Debug HUD");
            Selection.activeObject = instance;
        }
    }
}
