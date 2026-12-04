using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Woodcutter.Bosses;
using Woodcutter.Data;

namespace Woodcutter.EditorTools
{
    /// <summary>
    /// Dựng lại xương và bộ animation khối cho Boss 1 (PF_Boss1_IceWarden).
    /// Chạy lại sẽ GHI ĐÈ các clip AN_Boss1_*: sau khi đã chỉnh tay trong cửa sổ Animation thì đừng chạy nữa.
    /// Menu: Woodcutter/Bosses/Build Boss1 Rig + Animations
    /// </summary>
    public static class Boss1RigBuilder
    {
        const string PrefabPath = "Assets/_Project/Prefabs/Bosses/PF_Boss1_IceWarden.prefab";
        const string AnimFolder = "Assets/_Project/Art/Characters/Bosses/Boss1/Animations";
        const string ControllerPath = AnimFolder + "/AC_Boss1_IceWarden.controller";
        const string StatsPath = "Assets/_Project/Data/Bosses/Boss1Stats.asset";
        const string FallingIcePath = "Assets/_Project/Prefabs/Bosses/PF_Boss1_FallingIce.prefab";
        const string IceShadowPath = "Assets/_Project/Prefabs/Bosses/PF_Boss1_IceShadow.prefab";

        // Đường dẫn xương (tính từ gốc prefab)
        const string Spine = "Spine", Head = "Spine/Head";
        const string ShL = "Spine/Shoulder_L", ElL = "Spine/Shoulder_L/Elbow_L";
        const string ShR = "Spine/Shoulder_R", ElR = "Spine/Shoulder_R/Elbow_R";
        const string HipL = "Hip_L", HipR = "Hip_R";

        // Tư thế nghỉ
        static readonly Vector2 SpineRest = new Vector2(0f, 3.5f);
        static readonly Vector2 ShoulderOffL = new Vector2(-1.61f, 0.87f);
        const float ShLRest = -15f, ShRRest = 15f;
        const float ArmLength = 1.93f; // vai → tâm nắm đấm

        [MenuItem("Woodcutter/Bosses/Build Boss1 Rig + Animations")]
        public static void Build()
        {
            EnsureFolder(AnimFolder);
            EnsureFolder("Assets/_Project/Data/Bosses");

            var stats = AssetDatabase.LoadAssetAtPath<Boss1StatsSO>(StatsPath);
            if (stats == null)
            {
                stats = ScriptableObject.CreateInstance<Boss1StatsSO>();
                AssetDatabase.CreateAsset(stats, StatsPath);
            }

            var clips = BuildClips(stats);
            var controller = BuildController(clips);
            RebuildPrefab(controller, stats);

            AssetDatabase.SaveAssets();
            Debug.Log("[Boss1RigBuilder] Đã dựng xương + " + clips.Count + " clip cho Boss 1.");
        }

        // ---------------- Prefab ----------------

        static void RebuildPrefab(AnimatorController controller, Boss1StatsSO stats)
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var bones = root.transform.Find("Bones");
                if (bones != null) Object.DestroyImmediate(bones.gameObject);

                Rename(root.transform, "Torso", "Spine");
                Rename(root.transform, "LegLeft", "Hip_L");
                Rename(root.transform, "LegRight", "Hip_R");
                var spine = root.transform.Find("Spine");
                Rename(spine, "ArmLeft", "Shoulder_L");
                Rename(spine, "ArmRight", "Shoulder_R");
                foreach (var side in new[] { "L", "R" })
                {
                    var sh = spine.Find("Shoulder_" + side);
                    Rename(sh, "ElbowJoint", "Elbow_" + side);
                    Rename(sh.Find("Elbow_" + side), "Hand", "Wrist_" + side);
                }

                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
                var oldScript = root.GetComponent("Boss1Slam"); // script khối cũ, thay bằng Boss1Controller
                if (oldScript != null) Object.DestroyImmediate(oldScript, true);

                var animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var boss = root.GetComponent<Boss1Controller>();
                if (boss == null) boss = root.AddComponent<Boss1Controller>();
                var so = new SerializedObject(boss);
                so.FindProperty("stats").objectReferenceValue = stats;
                so.FindProperty("animator").objectReferenceValue = animator;

                var wristL = root.transform.Find(ElL + "/Wrist_L");
                var wristR = root.transform.Find(ElR + "/Wrist_R");
                SetArray(so.FindProperty("attackHitboxes"),
                    wristL.Find("AttackHitbox").GetComponent<BoxCollider2D>(), wristR.Find("AttackHitbox").GetComponent<BoxCollider2D>());
                SetArray(so.FindProperty("handHurtboxes"),
                    wristL.Find("HandHurtbox").GetComponent<BoxCollider2D>(), wristR.Find("HandHurtbox").GetComponent<BoxCollider2D>());

                var armor = spine.Find("Armor");
                var renderers = new List<Object>();
                foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true)) renderers.Add(r);
                SetArray(so.FindProperty("flashRenderers"), renderers.ToArray());

                // Vùng bị chém ở thân (chỉ bật khi có giáp), phủ thân + ngực
                var bodyHurt = spine.Find("BodyHurtbox");
                if (bodyHurt == null)
                {
                    bodyHurt = new GameObject("BodyHurtbox").transform;
                    bodyHurt.SetParent(spine, false);
                }
                var bodyBox = bodyHurt.GetComponent<BoxCollider2D>();
                if (bodyBox == null) bodyBox = bodyHurt.gameObject.AddComponent<BoxCollider2D>();
                bodyBox.isTrigger = true;
                bodyBox.size = new Vector2(3.1f, 2.9f);
                bodyBox.offset = Vector2.zero;
                so.FindProperty("bodyHurtbox").objectReferenceValue = bodyBox;
                var body = spine.Find("Body");
                if (body != null) so.FindProperty("flashSprite").objectReferenceValue = body.GetComponent<SpriteRenderer>().sprite;
                SetupArmorPieces(root.transform, so);
                so.FindProperty("goldStone").objectReferenceValue = spine.Find("GoldStone");
                so.FindProperty("fallingIcePrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>(FallingIcePath).GetComponent<SpriteRenderer>();
                so.FindProperty("iceShadowPrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>(IceShadowPath).GetComponent<SpriteRenderer>();
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Chỉ thêm/cập nhật mảnh giáp đầu + chân và gán danh sách armorPieces, KHÔNG đụng tới clip.
        /// Menu: Woodcutter/Bosses/Update Boss1 Armor Pieces
        /// </summary>
        [MenuItem("Woodcutter/Bosses/Update Boss1 Armor Pieces")]
        public static void UpdateArmorOnly()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var so = new SerializedObject(root.GetComponent<Boss1Controller>());
                SetupArmorPieces(root.transform, so);
                var renderers = new List<Object>();
                foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true)) renderers.Add(r);
                SetArray(so.FindProperty("flashRenderers"), renderers.ToArray());
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("[Boss1RigBuilder] Đã cập nhật mảnh giáp Boss 1.");
        }

        static Material pieceMaterial;
        static readonly Color ArmorColor = new Color32(0xC0, 0xE4, 0xEA, 0xFF);
        static readonly Color ArmorDark = new Color32(0x79, 0xB0, 0xC7, 0xFF);

        /// <summary>Giáp: 2 tấm thân (nhóm Armor) + mũ và gai trên đầu + giáp ống chân 2 bên.</summary>
        static void SetupArmorPieces(Transform root, SerializedObject so)
        {
            var spine = root.Find("Spine");
            var head = root.Find(Head);
            var bodySr = spine.Find("Body").GetComponent<SpriteRenderer>();
            var sprite = bodySr.sprite;
            pieceMaterial = bodySr.sharedMaterial;
            var pieces = new List<Object>();

            var armorGroup = spine.Find("Armor");
            if (armorGroup != null)
            {
                armorGroup.gameObject.SetActive(true); // nhóm luôn bật, script bật/tắt từng mảnh
                foreach (Transform t in armorGroup) pieces.Add(t);
            }

            pieces.Add(Piece(head, "Armor_Helmet", new Vector2(0f, 1.02f), new Vector2(2.05f, 0.32f), 0f, 9, ArmorColor, sprite));
            pieces.Add(Piece(head, "Armor_HelmetSpike", new Vector2(0.15f, 1.3f), new Vector2(0.42f, 0.42f), 45f, 8, ArmorDark, sprite));
            pieces.Add(Piece(head, "Armor_CheekGuard", new Vector2(-0.82f, 0.45f), new Vector2(0.3f, 0.75f), 0f, 9, ArmorColor, sprite));
            foreach (var side in new[] { "L", "R" })
            {
                var hip = root.Find("Hip_" + side);
                pieces.Add(Piece(hip, "Armor_Shin_" + side, new Vector2(0f, -0.9f), new Vector2(1.24f, 0.95f), 0f, 4, ArmorColor, sprite));
                pieces.Add(Piece(hip, "Armor_Knee_" + side, new Vector2(0f, -0.35f), new Vector2(0.5f, 0.5f), 45f, 5, ArmorDark, sprite));
            }
            SetArray(so.FindProperty("armorPieces"), pieces.ToArray());
        }

        static Transform Piece(Transform parent, string name, Vector2 pos, Vector2 scale, float rot, int order, Color color, Sprite sprite)
        {
            var t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
            }
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, 0f, rot);
            t.localScale = new Vector3(scale.x, scale.y, 1f);
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr == null) sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            if (pieceMaterial != null) sr.sharedMaterial = pieceMaterial;
            t.gameObject.SetActive(false);
            return t;
        }

        static void Rename(Transform parent, string from, string to)
        {
            if (parent == null) return;
            var t = parent.Find(from);
            if (t != null) t.name = to;
        }

        static void SetArray(SerializedProperty p, params Object[] items)
        {
            p.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // ---------------- Animator ----------------

        static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
                             ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = controller.layers[0].stateMachine;
            foreach (var cs in sm.states) sm.RemoveState(cs.state);

            int i = 0;
            foreach (var kv in clips)
            {
                var st = sm.AddState(kv.Key, new Vector3(300f + (i % 3) * 220f, i / 3 * 70f, 0f));
                st.motion = kv.Value;
                st.writeDefaultValues = true;
                if (kv.Key == Boss1Controller.StIdle) sm.defaultState = st;
                i++;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---------------- Clip ----------------

        /// <summary>Một tư thế: vị trí + góc xoay của thân, góc đầu, vai, khuỷu, hông.</summary>
        struct Pose
        {
            public Vector2 spine; public float spineRot, head, shL, elL, shR, elR, hipL, hipR;
            public static Pose Rest => new Pose { spine = SpineRest, shL = ShLRest, shR = ShRRest };
            public Pose With(System.Func<Pose, Pose> f) => f(this);
        }

        static Dictionary<string, AnimationClip> BuildClips(Boss1StatsSO s)
        {
            var rest = Pose.Rest;

            // Đập tay: ngả ra sau, giơ cả 2 tay; đập tay trước xuống sàn phía trước
            var raised = new Pose { spine = SpineRest + new Vector2(0.25f, 0.05f), spineRot = -12f, head = -10f,
                shL = -160f, elL = -15f, shR = -150f, elR = -15f };
            var raisedHigh = raised; raisedHigh.shL = -170f; raisedHigh.shR = -160f; raisedHigh.spineRot = -15f;
            var slamSpine = new Vector2(-0.6f, 1.7f); const float slamLean = 8f;
            var impact = new Pose { spine = slamSpine, spineRot = slamLean, head = 12f,
                shL = Aim(slamSpine, slamLean, ShoulderOffL, new Vector2(-2.9f, 0.45f)),
                shR = Aim(slamSpine, slamLean, new Vector2(-ShoulderOffL.x, ShoulderOffL.y), new Vector2(-0.2f, 0.9f)),
                hipL = -6f, hipR = 6f };
            var stuckShake = impact; stuckShake.spine += new Vector2(0.04f, 0.03f); stuckShake.spineRot += 1.5f;

            // Quét ngang: hạ thấp, kéo 2 tay ra sau rồi quét về phía trước sát sàn
            var sweepBack = new Pose { spine = new Vector2(0.25f, 1.9f), spineRot = -6f, head = -5f,
                shL = 45f, elL = 10f, shR = 55f, elR = 10f, hipL = -4f, hipR = 4f };
            var sweepLow = sweepBack; sweepLow.spine = new Vector2(-0.1f, 1.85f); sweepLow.spineRot = 2f; sweepLow.shL = 0f; sweepLow.shR = 10f; sweepLow.elL = 0f; sweepLow.elR = 0f;
            var sweepFwd = new Pose { spine = new Vector2(-0.45f, 1.8f), spineRot = 10f, head = 8f,
                shL = -80f, elL = -10f, shR = -65f, elR = -10f, hipL = -4f, hipR = 4f };

            // Gầm: đấm ngực rồi ngửa đầu, dang tay
            var poundA = new Pose { spine = SpineRest + new Vector2(0f, -0.12f), shL = 70f, elL = 60f, shR = 15f };
            var poundB = new Pose { spine = SpineRest + new Vector2(0f, -0.12f), shL = -15f, shR = -70f, elR = -60f };
            var roar = new Pose { spine = SpineRest + new Vector2(0.1f, 0.1f), spineRot = -8f, head = -25f,
                shL = -125f, elL = 20f, shR = 125f, elR = -20f };
            var roarT1 = roar; roarT1.spine.x += 0.05f; roarT1.head -= 3f;
            var roarT2 = roar; roarT2.spine.x -= 0.05f; roarT2.head += 2f;

            // Khoác giáp: co người, chéo tay, rồi bung ra
            var curl = new Pose { spine = SpineRest + new Vector2(0f, -0.6f), spineRot = 6f, head = 15f,
                shL = 55f, elL = 70f, shR = -55f, elR = -70f, hipL = -5f, hipR = 5f };
            var burst = new Pose { spine = SpineRest + new Vector2(0f, 0.15f), spineRot = -4f, head = -15f,
                shL = -105f, elL = 0f, shR = 105f, elR = 0f };

            // Chết: giật lùi, sụp xuống phía trước
            var recoil = new Pose { spine = SpineRest + new Vector2(0.2f, 0.05f), spineRot = -10f, head = -15f, shL = 20f, shR = 40f };
            var slump = new Pose { spine = new Vector2(-0.3f, 1.6f), spineRot = 25f, head = 35f,
                shL = 40f, elL = 10f, shR = -10f, elR = 10f, hipL = -12f, hipR = 10f };

            var idleLow = rest; idleLow.spine.y -= 0.06f; idleLow.shL -= 4f; idleLow.shR += 4f; idleLow.head = -2f;

            var clips = new Dictionary<string, AnimationClip>();
            clips[Boss1Controller.StIdle] = MakeClip(Boss1Controller.StIdle, true, K(0f, rest), K(0.5f, idleLow), K(1f, rest));
            clips[Boss1Controller.StSlamWindup] = MakeClip(Boss1Controller.StSlamWindup, false,
                K(0f, rest), K(0.24f, raised), K(s.slamWindup, raisedHigh));
            clips[Boss1Controller.StSlam] = MakeClip(Boss1Controller.StSlam, false,
                K(0f, raisedHigh), K(0.08f, impact), K(s.slamImpact, impact));
            clips[Boss1Controller.StSlamStuck] = MakeClip(Boss1Controller.StSlamStuck, false,
                K(0f, impact), K(0.1f, stuckShake), K(0.2f, impact), K(s.slamStuck, impact));
            clips[Boss1Controller.StSlamRecover] = MakeClip(Boss1Controller.StSlamRecover, false,
                K(0f, impact), K(s.slamRecover, rest));
            // Quét nặng nề: gồng chậm (kéo về sau, run vì sức nặng) → quét dứt khoát (tuyến tính, quá đà)
            // → hồi lâu (khựng ở cuối, chùng xuống thở rồi mới đứng dậy)
            var sweepHalf = Lerp(rest, sweepBack, 0.55f);
            var sweepStrain = sweepBack; sweepStrain.spine += new Vector2(0.15f, -0.1f); sweepStrain.spineRot -= 4f;
            sweepStrain.shL += 12f; sweepStrain.shR += 12f; sweepStrain.head -= 4f;
            var sweepStrainB = sweepStrain; sweepStrainB.spine.x -= 0.04f; sweepStrainB.shL -= 2f;
            var sweepOver = sweepFwd; sweepOver.spine += new Vector2(-0.15f, -0.05f); sweepOver.spineRot += 4f;
            sweepOver.shL -= 12f; sweepOver.shR -= 10f;
            var sweepSag = sweepFwd; sweepSag.spine.y -= 0.12f; sweepSag.spineRot += 6f; sweepSag.head += 10f;
            sweepSag.shL = -25f; sweepSag.elL = 10f; sweepSag.shR = -15f; sweepSag.elR = 10f;
            var sweepRise = Lerp(sweepSag, rest, 0.45f);

            float w = s.sweepWindup, a = s.sweepActive, r = s.sweepRecover;
            clips[Boss1Controller.StSweepWindup] = MakeClip(Boss1Controller.StSweepWindup, false,
                K(0f, rest), K(w * 0.35f, sweepHalf), K(w * 0.75f, sweepStrain), K(w * 0.87f, sweepStrainB), K(w, sweepStrain));
            linearKeys = true;
            clips[Boss1Controller.StSweep] = MakeClip(Boss1Controller.StSweep, false,
                K(0f, sweepStrain), K(a * 0.4f, sweepLow), K(a * 0.8f, sweepOver), K(a, sweepOver));
            linearKeys = false;
            clips[Boss1Controller.StSweepRecover] = MakeClip(Boss1Controller.StSweepRecover, false,
                K(0f, sweepOver), K(r * 0.15f, sweepFwd), K(r * 0.45f, sweepSag), K(r * 0.75f, sweepRise), K(r, rest));
            clips[Boss1Controller.StRoar] = MakeClip(Boss1Controller.StRoar, false,
                K(0f, rest), K(0.15f, poundA), K(0.3f, poundB), K(0.45f, poundA), K(0.6f, poundB),
                K(0.8f, roar), K(0.95f, roarT1), K(1.1f, roarT2), K(1.2f, roarT1),
                K(s.roarDuration * 0.85f, Lerp(roar, rest, 0.6f)), K(s.roarDuration, rest)); // hạ tay về tư thế nghỉ
            clips[Boss1Controller.StArmorUp] = MakeClip(Boss1Controller.StArmorUp, false,
                K(0f, rest), K(0.4f, curl), K(0.55f, burst), K(s.armorUpDuration, rest));
            clips[Boss1Controller.StDeath] = MakeClip(Boss1Controller.StDeath, false,
                K(0f, rest), K(0.3f, recoil), K(1.4f, slump), K(1.8f, slump));
            return clips;
        }

        /// <summary>Góc vai (local so với thân) để nắm đấm chỉ về điểm target (toạ độ gốc boss).</summary>
        static float Aim(Vector2 spinePos, float spineRot, Vector2 shoulderOffset, Vector2 target)
        {
            Vector2 shoulder = spinePos + (Vector2)(Quaternion.Euler(0, 0, spineRot) * shoulderOffset);
            Vector2 d = target - shoulder;
            float world = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg; // 0 = chỉ thẳng xuống
            return world - spineRot;
        }

        static bool linearKeys;

        static Pose Lerp(Pose a, Pose b, float t) => new Pose
        {
            spine = Vector2.Lerp(a.spine, b.spine, t), spineRot = Mathf.Lerp(a.spineRot, b.spineRot, t),
            head = Mathf.Lerp(a.head, b.head, t), shL = Mathf.Lerp(a.shL, b.shL, t), elL = Mathf.Lerp(a.elL, b.elL, t),
            shR = Mathf.Lerp(a.shR, b.shR, t), elR = Mathf.Lerp(a.elR, b.elR, t),
            hipL = Mathf.Lerp(a.hipL, b.hipL, t), hipR = Mathf.Lerp(a.hipR, b.hipR, t)
        };

        struct Key { public float t; public Pose p; }
        static Key K(float t, Pose p) => new Key { t = t, p = p };

        static AnimationClip MakeClip(string name, bool loop, params Key[] keys)
        {
            string path = AnimFolder + "/AN_Boss1_" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = "AN_Boss1_" + name };
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.frameRate = 12f;

            Curve(clip, Spine, typeof(Transform), "m_LocalPosition.x", keys, p => p.spine.x);
            Curve(clip, Spine, typeof(Transform), "m_LocalPosition.y", keys, p => p.spine.y);
            Rot(clip, Spine, keys, p => p.spineRot);
            Rot(clip, Head, keys, p => p.head);
            Rot(clip, ShL, keys, p => p.shL);
            Rot(clip, ElL, keys, p => p.elL);
            Rot(clip, ShR, keys, p => p.shR);
            Rot(clip, ElR, keys, p => p.elR);
            Rot(clip, HipL, keys, p => p.hipL);
            Rot(clip, HipR, keys, p => p.hipR);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static void Rot(AnimationClip clip, string path, Key[] keys, System.Func<Pose, float> get)
        {
            Curve(clip, path, typeof(Transform), "localEulerAnglesRaw.x", keys, p => 0f);
            Curve(clip, path, typeof(Transform), "localEulerAnglesRaw.y", keys, p => 0f);
            Curve(clip, path, typeof(Transform), "localEulerAnglesRaw.z", keys, get);
        }

        static void Curve(AnimationClip clip, string path, System.Type type, string prop, Key[] keys, System.Func<Pose, float> get)
        {
            var curve = new AnimationCurve();
            foreach (var k in keys) curve.AddKey(new Keyframe(k.t, get(k.p)));
            for (int i = 0; i < curve.length; i++)
            {
                var mode = linearKeys ? AnimationUtility.TangentMode.Linear : AnimationUtility.TangentMode.ClampedAuto;
                AnimationUtility.SetKeyLeftTangentMode(curve, i, mode);
                AnimationUtility.SetKeyRightTangentMode(curve, i, mode);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, prop), curve);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
