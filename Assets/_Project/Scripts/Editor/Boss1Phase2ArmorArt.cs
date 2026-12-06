using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Woodcutter.Bosses;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Giáp băng giai đoạn 2 của Boss 1 bằng hình thật (thay 9 khối tạm):
    /// thân (trong nhóm Spine/Armor), đầu, 2 vai, 2 cẳng tay. Mỗi mảnh gắn vào xương của bộ phận nó che,
    /// đặt đúng tâm hình bộ phận đó, vẽ ngay trên bộ phận đó. Mảnh ẩn sẵn, Boss1Controller bật khi khoác giáp.
    /// Menu: Woodcutter/Bosses/Apply Boss1 Phase2 Armor Art
    /// </summary>
    public static class Boss1Phase2ArmorArt
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Bosses/PF_Boss1_IceWarden.prefab";
        const string ArmorFolder = "Assets/_Project/Art/Characters/Bosses/Boss1/Armor";
        const float PPU = 32f;

        // Mảnh khối tạm cũ cần gỡ (giữ lại nhóm Spine/Armor vì clip Roar có khóa vào nó)
        static readonly string[] OldPieces =
        {
            "Spine/Armor/ArmorLeft", "Spine/Armor/ArmorRight",
            "Spine/Head/Armor_Helmet", "Spine/Head/Armor_HelmetSpike", "Spine/Head/Armor_CheekGuard",
            "Hip_L/Armor_Shin_L", "Hip_L/Armor_Knee_L", "Hip_R/Armor_Shin_R", "Hip_R/Armor_Knee_R",
        };

        [MenuItem("Woodcutter/Bosses/Apply Boss1 Phase2 Armor Art")]
        public static void Apply()
        {
            ConfigureImporters();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var t = root.transform;
                foreach (var path in OldPieces)
                {
                    var old = t.Find(path);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }
                foreach (var name in new[] { "Armor_Torso", "Armor_Head", "Armor_Shoulder_L", "Armor_Shoulder_R", "Armor_Forearm_L", "Armor_Forearm_R" })
                    foreach (var stale in FindAll(t, name)) Object.DestroyImmediate(stale.gameObject);

                var pieces = new List<Transform>();
                var armorGroup = t.Find("Spine/Armor") ?? t.Find("Spine");

                // Thân: che giữa ngực, vẽ trên thân
                pieces.Add(Cover(armorGroup, "Armor_Torso", "Torso", t.Find("Spine/SPR_Torso"), Vector2.zero));
                // Đầu: hơi nhích lên để gai mũ nhô khỏi đầu
                pieces.Add(Cover(t.Find("Spine/Head"), "Armor_Head", "Head", t.Find("Spine/Head/SPR_Head"), new Vector2(0f, 0.12f)));
                // Vai trước (L, gần camera) và vai sau (R)
                pieces.Add(Cover(t.Find("Spine/Shoulder_L"), "Armor_Shoulder_L", "Shoulder", t.Find("Spine/Shoulder_L/SPR_Frontshoulder"), Vector2.zero));
                pieces.Add(Cover(t.Find("Spine/Shoulder_R"), "Armor_Shoulder_R", "Shoulder", t.Find("Spine/Shoulder_R/SPR_Backshoulder"), Vector2.zero));
                // Cẳng tay: giữa khuỷu và cổ tay, xoay dọc theo cẳng tay
                pieces.Add(Forearm(t, "L", "SPR_Frontforearm"));
                pieces.Add(Forearm(t, "R", "SPR_Backforearm"));
                pieces.RemoveAll(p => p == null);

                var boss = root.GetComponent<Boss1Controller>();
                var so = new SerializedObject(boss);
                SetArray(so.FindProperty("armorPieces"), pieces.ToArray());
                var renderers = new List<Object>();
                foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true)) renderers.Add(r);
                SetArray(so.FindProperty("flashRenderers"), renderers.ToArray());
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[Boss1] Đã gắn {pieces.Count} mảnh giáp giai đoạn 2 vào {PrefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Dùng cho Unity -batchmode -executeMethod.</summary>
        public static void ApplyBatch()
        {
            Apply();
            AssetDatabase.SaveAssets();
        }

        static Transform Cover(Transform bone, string name, string spriteKey, Transform covered, Vector2 offset)
        {
            if (bone == null || covered == null) { Debug.LogWarning("[Boss1] Thiếu xương/hình cho " + name); return null; }
            var coveredSr = covered.GetComponent<SpriteRenderer>();
            var piece = MakePiece(bone, name, spriteKey, coveredSr);
            if (piece == null) return null;
            piece.position = (Vector3)((Vector2)coveredSr.bounds.center + offset);
            piece.rotation = Quaternion.identity;
            return piece;
        }

        static Transform Forearm(Transform root, string side, string spriteName)
        {
            var elbow = root.Find($"Spine/Shoulder_{side}/Elbow_{side}");
            var wrist = elbow != null ? elbow.Find("Wrist_" + side) : null;
            var covered = elbow != null ? elbow.Find(spriteName) : null;
            if (wrist == null || covered == null) { Debug.LogWarning("[Boss1] Thiếu cẳng tay " + side); return null; }
            var piece = MakePiece(elbow, "Armor_Forearm_" + side, "Forearm", covered.GetComponent<SpriteRenderer>());
            if (piece == null) return null;
            Vector2 a = elbow.position, b = wrist.position;
            Vector2 dir = (b - a).normalized;
            piece.position = (Vector3)((a + b) * 0.5f);
            // Hình vẽ cẳng tay dựng đứng (khuỷu ở trên): xoay trục -Y của hình theo hướng khuỷu → cổ tay
            piece.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg);
            return piece;
        }

        static Transform MakePiece(Transform bone, string name, string spriteKey, SpriteRenderer covered)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArmorFolder}/SPR_Boss1Armor_{spriteKey}.png");
            if (sprite == null) { Debug.LogError("[Boss1] Không thấy hình giáp " + spriteKey); return null; }
            var go = new GameObject(name);
            go.transform.SetParent(bone, false);
            var s = bone.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f); // đúng 1 px hình = 1/32 ô
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (covered != null)
            {
                sr.sortingLayerID = covered.sortingLayerID;
                sr.sortingOrder = covered.sortingOrder + 1; // ngay trên bộ phận nó che (các mảnh boss cách nhau 2)
            }
            go.SetActive(false); // Boss1Controller bật khi khoác giáp
            return go.transform;
        }

        static IEnumerable<Transform> FindAll(Transform root, string name)
        {
            var list = new List<Transform>();
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                if (tr.name == name) list.Add(tr);
            return list;
        }

        static void SetArray(SerializedProperty prop, Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        static void ConfigureImporters()
        {
            AssetDatabase.Refresh();
            foreach (var key in new[] { "Torso", "Head", "Shoulder", "Forearm" })
            {
                string path = $"{ArmorFolder}/SPR_Boss1Armor_{key}.png";
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) { Debug.LogError("[Boss1] Không thấy " + path); continue; }
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = PPU;
                ti.filterMode = FilterMode.Point;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                st.spriteAlignment = (int)SpriteAlignment.Center;
                st.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(st);
                ti.SaveAndReimport();
            }
        }
    }
}
