using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Woodcutter.UI;

namespace Woodcutter.EditorTools
{
    /// <summary>Đặt PF_HUD (vạch máu + ô viên đá, T035) vào scene đang mở, thường là scene nền.</summary>
    public static class HUDTools
    {
        private const string HudPrefabPath = "Assets/_Project/Prefabs/UI/PF_HUD.prefab";

        [MenuItem("Woodcutter/UI/Add Player HUD To Open Scene")]
        private static void AddHudToScene()
        {
            if (Object.FindAnyObjectByType<PlayerHUD>(FindObjectsInactive.Include) != null)
            {
                EditorUtility.DisplayDialog("Player HUD", "Scene đã có PlayerHUD.", "OK");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[HUDTools] Không tìm thấy {HudPrefabPath}.");
                return;
            }

            var hud = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(hud, "Add Player HUD");
            Selection.activeGameObject = hud;
            EditorSceneManager.MarkSceneDirty(hud.scene);
            Debug.Log("[HUDTools] Đã thêm PF_HUD vào scene. Nhớ lưu scene.", hud);
        }
    }
}
