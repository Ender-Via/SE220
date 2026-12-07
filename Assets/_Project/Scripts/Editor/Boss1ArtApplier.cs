using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Woodcutter.Bosses;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Ráp art thật của Boss 1 (các mảnh xuất từ PSD) lên xương PF_Boss1_IceWarden.
    /// Đọc Parts/boss1_parts.json (vị trí từng mảnh + điểm khớp, toạ độ pixel trong khung 256×256),
    /// đặt lại vị trí xương theo khớp, thay sprite khối bằng sprite thật, căn hitbox theo nắm đấm.
    /// Sau khi chạy, chạy tiếp "Build Boss1 Rig + Animations" để làm lại clip theo tư thế mới.
    /// Menu: Woodcutter/Bosses/Apply Boss1 Art (PSD parts)
    /// </summary>
    public static class Boss1ArtApplier
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Bosses/PF_Boss1_IceWarden.prefab";
        const string PartsFolder = "Assets/_Project/Art/Characters/Bosses/Boss1/Parts";
        const float PPU = 32f;
        const int OrderBase = 10;   // Order in Layer của mảnh dưới cùng
        const int ArmorOrder = 70;  // giáp nằm trên mọi mảnh

        [System.Serializable] class Layer { public string key, file; public int x0, y0, x1, y1; }
        [System.Serializable] class Data { public int width, height; public List<string> order; public List<Layer> layers; }

        // Mảnh → xương (đường dẫn từ gốc prefab). "" = gắn vào gốc.
        static readonly Dictionary<string, string> PartBone = new Dictionary<string, string>
        {
            { "Head", "Spine/Head" }, { "Torso", "Spine" }, { "Backspikes", "Spine" }, { "Gem", "Spine" },
            { "Frontshoulder", "Spine/Shoulder_L" }, { "Frontupperarm", "Spine/Shoulder_L" },
            { "Frontforearm", "Spine/Shoulder_L/Elbow_L" }, { "Frontfist", "Spine/Shoulder_L/Elbow_L/Wrist_L" },
            { "Backshoulder", "Spine/Shoulder_R" }, { "Backupperarm", "Spine/Shoulder_R" },
            { "Backforearm", "Spine/Shoulder_R/Elbow_R" }, { "Backfist", "Spine/Shoulder_R/Elbow_R/Wrist_R" },
            { "Pelvis", "" }, { "Frontleg", "Hip_L" }, { "Frontfoot", "Hip_L" }, { "Backleg", "Hip_R" }, { "Backfoot", "Hip_R" },
        };

        // Xương → điểm khớp trong JSON (thứ tự cha trước con)
        static readonly (string bone, string joint)[] BoneJoints =
        {
            ("Spine", "@Torso"), ("Spine/Head", "Neck"),
            ("Spine/Shoulder_L", "Shoulder_F"), ("Spine/Shoulder_L/Elbow_L", "Elbow_F"), ("Spine/Shoulder_L/Elbow_L/Wrist_L", "Wrist_F"),
            ("Spine/Shoulder_R", "Shoulder_B"), ("Spine/Shoulder_R/Elbow_R", "Elbow_B"), ("Spine/Shoulder_R/Elbow_R/Wrist_R", "Wrist_B"),
            ("Hip_L", "Hip_F"), ("Hip_R", "Hip_B"),
        };

        // Mảnh khối cũ cần gỡ
        static readonly string[] OldBlocks =
        {
            "Spine/Body", "Spine/Chest", "Spine/Head/HeadBlock", "Spine/Head/Crown", "Spine/Head/Visor",
            "Spine/Shoulder_L/Shoulder", "Spine/Shoulder_L/UpperArm", "Spine/Shoulder_L/Elbow_L/Wrist_L/Forearm", "Spine/Shoulder_L/Elbow_L/Wrist_L/Fist",
            "Spine/Shoulder_R/Shoulder", "Spine/Shoulder_R/UpperArm", "Spine/Shoulder_R/Elbow_R/Wrist_R/Forearm", "Spine/Shoulder_R/Elbow_R/Wrist_R/Fist",
            "Hip_L/Shin", "Hip_L/Foot", "Hip_R/Shin", "Hip_R/Foot",
        };

        [MenuItem("Woodcutter/Bosses/Apply Boss1 Art (PSD parts)")]
        public static void Apply()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(PartsFolder + "/boss1_parts.json");
            if (json == null) { Debug.LogError("[Boss1ArtApplier] Không thấy " + PartsFolder + "/boss1_parts.json"); return; }
            var data = JsonUtility.FromJson<Data>(json.text);
            var joints = ReadJoints(json.text);
            var layers = new Dictionary<string, Layer>();
            foreach (var l in data.layers) layers[l.key] = l;

            ConfigureImporters(data);

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var t = root.transform;
                Material mat = null;
                var oldBody = t.Find("Spine/Body");
                if (oldBody != null) mat = oldBody.GetComponent<SpriteRenderer>().sharedMaterial;

                foreach (var path in OldBlocks)
                {
                    var o = t.Find(path);
                    if (o != null) Object.DestroyImmediate(o.gameObject);
                }
                // Mảnh art cũ (nếu chạy lại)
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr != null && tr.name.StartsWith("SPR_")) Object.DestroyImmediate(tr.gameObject);

                // Giữ vị trí thế giới của những thứ không phải xương trước khi dời xương
                var keep = new List<(Transform tr, Vector3 pos)>();
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr != t && !IsBone(tr, t)) keep.Add((tr, tr.position));

                // Dời xương về đúng khớp của art (xoay 0, cỡ 1)
                foreach (var bj in BoneJoints)
                {
                    var bone = t.Find(bj.bone);
                    Vector2 px = bj.joint.StartsWith("@") ? Center(layers[bj.joint.Substring(1)]) : joints[bj.joint];
                    bone.localRotation = Quaternion.identity;
                    bone.localScale = Vector3.one;
                    bone.position = ToWorld(px);
                }
                foreach (var k in keep) if (k.tr != null) k.tr.position = k.pos;

                // Mảnh art: mỗi mảnh là con của xương, đặt đúng chỗ như trong PSD
                for (int i = 0; i < data.order.Count; i++)
                {
                    string key = data.order[i];
                    if (!PartBone.ContainsKey(key) || key == "Gem") continue;
                    var parent = PartBone[key] == "" ? t : t.Find(PartBone[key]);
                    var go = new GameObject("SPR_" + key);
                    go.transform.SetParent(parent, false);
                    go.transform.position = ToWorld(Center(layers[key]));
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PartsFolder + "/" + layers[key].file);
                    sr.sortingOrder = OrderBase + i * 2;
                    if (mat != null) sr.sharedMaterial = mat;
                }

                // Viên đá vàng: tái dùng GoldStone (script giữ lại khi chết)
                var gold = t.Find("Spine/GoldStone");
                if (gold != null && layers.ContainsKey("Gem"))
                {
                    gold.localRotation = Quaternion.identity;
                    gold.localScale = Vector3.one;
                    gold.position = ToWorld(Center(layers["Gem"]));
                    var sr = gold.GetComponent<SpriteRenderer>();
                    sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PartsFolder + "/" + layers["Gem"].file);
                    sr.color = Color.white;
                    sr.sortingOrder = OrderBase + data.order.IndexOf("Gem") * 2;
                    if (mat != null) sr.sharedMaterial = mat;
                }

                // Hitbox nắm đấm + chỗ bị chém ở tay: theo khung nắm đấm
                FitBox(t, "Spine/Shoulder_L/Elbow_L/Wrist_L", layers["Frontfist"], 0.9f);
                FitBox(t, "Spine/Shoulder_R/Elbow_R/Wrist_R", layers["Backfist"], 0.9f);

                // Chỗ bị chém ở thân (khi có giáp)
                var body = t.Find("Spine/BodyHurtbox");
                if (body != null)
                {
                    var box = body.GetComponent<BoxCollider2D>();
                    body.localScale = Vector3.one; body.localRotation = Quaternion.identity;
                    body.position = ToWorld(Center(layers["Torso"]));
                    box.offset = Vector2.zero;
                    box.size = Size(layers["Torso"]) * 0.85f;
                }

                // Vùng chạm thân gây sát thương: nhỏ hơn vùng chém thân một chút để chạm mép không bị trừ máu
                var touch = t.Find("Spine/BodyTouchbox");
                if (touch != null)
                {
                    var box = touch.GetComponent<BoxCollider2D>();
                    touch.localScale = Vector3.one; touch.localRotation = Quaternion.identity;
                    touch.position = ToWorld(Center(layers["Torso"]));
                    box.offset = Vector2.zero;
                    box.size = Size(layers["Torso"]) * 0.75f;
                }

                PlaceArmor(t, layers);

                // Danh sách nháy trắng = mọi SpriteRenderer
                var boss = root.GetComponent<Boss1Controller>();
                var so = new SerializedObject(boss);
                var list = so.FindProperty("flashRenderers");
                var rs = root.GetComponentsInChildren<SpriteRenderer>(true);
                list.arraySize = rs.Length;
                for (int i = 0; i < rs.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = rs[i];
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("[Boss1ArtApplier] Đã ráp art thật lên xương Boss 1. Chạy tiếp Build Boss1 Rig + Animations để làm lại clip.");
        }

        static bool IsBone(Transform tr, Transform root)
        {
            foreach (var bj in BoneJoints) if (root.Find(bj.bone) == tr) return true;
            return false;
        }

        static Vector2 Center(Layer l) => new Vector2((l.x0 + l.x1) * 0.5f, (l.y0 + l.y1) * 0.5f);
        static Vector2 Size(Layer l) => new Vector2((l.x1 - l.x0) / PPU, (l.y1 - l.y0) / PPU);
        // Gốc boss = giữa đáy khung PSD
        static Vector3 ToWorld(Vector2 px) => new Vector3((px.x - 128f) / PPU, (256f - px.y) / PPU, 0f);

        static void FitBox(Transform root, string wristPath, Layer fist, float k)
        {
            var wrist = root.Find(wristPath);
            foreach (var name in new[] { "AttackHitbox", "HandHurtbox" })
            {
                var tr = wrist.Find(name);
                if (tr == null) continue;
                tr.localRotation = Quaternion.identity; tr.localScale = Vector3.one;
                tr.position = ToWorld(Center(fist));
                var box = tr.GetComponent<BoxCollider2D>();
                box.offset = Vector2.zero;
                box.size = Size(fist) * k;
            }
        }

        /// <summary>Đặt lại các mảnh giáp khối cho vừa hình mới (vẫn là khối tạm, chờ art giáp thật).</summary>
        static void PlaceArmor(Transform t, Dictionary<string, Layer> L)
        {
            var torso = L["Torso"]; var head = L["Head"];
            float tw = torso.x1 - torso.x0, th = torso.y1 - torso.y0;
            SetPiece(t.Find("Spine/Armor/ArmorLeft"), new Vector2(torso.x0 + tw * 0.18f, torso.y0 + th * 0.5f), new Vector2(tw * 0.22f, th * 0.6f), 0f);
            SetPiece(t.Find("Spine/Armor/ArmorRight"), new Vector2(torso.x1 - tw * 0.18f, torso.y0 + th * 0.45f), new Vector2(tw * 0.22f, th * 0.6f), 0f);
            float hw = head.x1 - head.x0, hh = head.y1 - head.y0;
            SetPiece(t.Find("Spine/Head/Armor_Helmet"), new Vector2((head.x0 + head.x1) * 0.5f, head.y0 + 3f), new Vector2(hw * 1.05f, 8f), 0f);
            SetPiece(t.Find("Spine/Head/Armor_HelmetSpike"), new Vector2((head.x0 + head.x1) * 0.5f + 3f, head.y0 - 4f), new Vector2(12f, 12f), 45f);
            SetPiece(t.Find("Spine/Head/Armor_CheekGuard"), new Vector2(head.x0 + 3f, head.y0 + hh * 0.6f), new Vector2(7f, hh * 0.4f), 0f);
            foreach (var (side, key) in new[] { ("L", "Frontleg"), ("R", "Backleg") })
            {
                var leg = L[key];
                float lw = leg.x1 - leg.x0, lh = leg.y1 - leg.y0;
                SetPiece(t.Find("Hip_" + side + "/Armor_Shin_" + side), new Vector2((leg.x0 + leg.x1) * 0.5f, leg.y0 + lh * 0.62f), new Vector2(lw * 1.05f, lh * 0.38f), 0f);
                SetPiece(t.Find("Hip_" + side + "/Armor_Knee_" + side), new Vector2(leg.x0 + lw * 0.35f, leg.y0 + lh * 0.3f), new Vector2(14f, 14f), 45f);
            }
        }

        static void SetPiece(Transform p, Vector2 centerPx, Vector2 sizePx, float rot)
        {
            if (p == null) return;
            p.position = ToWorld(centerPx);
            p.rotation = Quaternion.Euler(0f, 0f, rot);
            var parentScale = p.parent != null ? p.parent.lossyScale : Vector3.one;
            p.localScale = new Vector3(sizePx.x / PPU / parentScale.x, sizePx.y / PPU / parentScale.y, 1f);
            var sr = p.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = ArmorOrder + (sr.sortingOrder % 10);
            p.gameObject.SetActive(false); // script bật khi khoác giáp
        }

        static void ConfigureImporters(Data data)
        {
            foreach (var l in data.layers)
            {
                string path = PartsFolder + "/" + l.file;
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = PPU;
                ti.filterMode = FilterMode.Point;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                s.spriteAlignment = (int)SpriteAlignment.Center;
                s.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(s);
                ti.SaveAndReimport();
            }
        }

        /// <summary>JsonUtility không đọc được dictionary: tự đọc mục "joints" dạng "Tên": [x, y, n].</summary>
        static Dictionary<string, Vector2> ReadJoints(string text)
        {
            var result = new Dictionary<string, Vector2>();
            int start = text.IndexOf("\"joints\"");
            int open = text.IndexOf('{', start), close = text.IndexOf('}', open);
            var body = text.Substring(open + 1, close - open - 1);
            foreach (var entry in body.Split(']'))
            {
                int q1 = entry.IndexOf('"'); if (q1 < 0) continue;
                int q2 = entry.IndexOf('"', q1 + 1);
                string name = entry.Substring(q1 + 1, q2 - q1 - 1);
                var nums = entry.Substring(entry.IndexOf('[') + 1).Split(',');
                result[name] = new Vector2(float.Parse(nums[0].Trim(), System.Globalization.CultureInfo.InvariantCulture),
                                           float.Parse(nums[1].Trim(), System.Globalization.CultureInfo.InvariantCulture));
            }
            return result;
        }
    }
}
