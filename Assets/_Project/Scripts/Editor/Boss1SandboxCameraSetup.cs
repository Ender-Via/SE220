using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Sandbox_Boss1_Blockout chỉ có Main Camera thường nên rung màn hình (Cinemachine Impulse) không chạy.
    /// Menu này thêm CinemachineBrain vào Main Camera và một CinemachineCamera đứng yên đúng khung hình cũ,
    /// có CinemachineImpulseListener để nhận rung từ boss và người chơi. Chạy một lần rồi lưu scene.
    /// </summary>
    public static class Boss1SandboxCameraSetup
    {
        private const string VcamName = "CM_Boss1SandboxCamera";

        [MenuItem("Woodcutter/Bosses/Setup Boss1 Sandbox Camera (rung màn hình)")]
        private static void Setup()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                EditorUtility.DisplayDialog("Boss1", "Scene đang mở không có Main Camera (tag MainCamera).", "OK");
                return;
            }

            if (cam.GetComponent<CinemachineBrain>() == null)
                Undo.AddComponent<CinemachineBrain>(cam.gameObject);

            var existing = GameObject.Find(VcamName);
            var vcamGo = existing != null ? existing : new GameObject(VcamName);
            if (existing == null) Undo.RegisterCreatedObjectUndo(vcamGo, "Create " + VcamName);
            vcamGo.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);

            var vcam = vcamGo.GetComponent<CinemachineCamera>();
            if (vcam == null) vcam = Undo.AddComponent<CinemachineCamera>(vcamGo);
            var lens = vcam.Lens;
            lens.OrthographicSize = cam.orthographicSize;
            lens.ModeOverride = cam.orthographic ? LensSettings.OverrideModes.Orthographic : LensSettings.OverrideModes.None;
            vcam.Lens = lens;

            if (vcamGo.GetComponent<CinemachineImpulseListener>() == null)
                Undo.AddComponent<CinemachineImpulseListener>(vcamGo);

            EditorSceneManager.MarkSceneDirty(vcamGo.scene);
            Selection.activeGameObject = vcamGo;
            Debug.Log("[Boss1] Đã thêm CinemachineBrain + " + VcamName + " (có ImpulseListener). Nhớ Ctrl+S lưu scene.");
        }
    }
}
