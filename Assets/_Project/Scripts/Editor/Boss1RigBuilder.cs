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
        const string WrL = ElL + "/Wrist_L", WrR = ElR + "/Wrist_R";
        const string ForearmL = ElL + "/SPR_Frontforearm", ForearmR = ElR + "/SPR_Backforearm";
        const string HipL = "Hip_L", HipR = "Hip_R";

        // Tư thế nghỉ: đọc từ prefab (sau khi ráp art) mỗi lần dựng clip
        static Vector2 SpineRest = new Vector2(0f, 3.5f);
        static float ShLRest = -15f, ShRRest = 15f;   // góc tay lúc nghỉ, 0 = chỉ thẳng xuống
        static ArmGeometry ArmL, ArmR;

        /// <summary>Đo lại hình học xương từ prefab: vị trí thân, vai, góc và chiều dài tay lúc nghỉ.</summary>
        static void LoadGeometry()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var t = root.transform;
                var spine = t.Find(Spine);
                SpineRest = spine.localPosition;
                foreach (var side in new[] { "L", "R" })
                {
                    bool front = side == "L";
                    var sh = t.Find(front ? ShL : ShR);
                    var wrist = t.Find(front ? WrL : WrR);
                    var box = wrist.Find("AttackHitbox")?.GetComponent<BoxCollider2D>();
                    var fist = wrist.Find(front ? "SPR_Frontfist" : "SPR_Backfist")?.GetComponent<SpriteRenderer>();
                    var forearm = t.Find(front ? ForearmL : ForearmR)?.GetComponent<SpriteRenderer>();
                    Vector2 fistPos = box != null ? (Vector2)box.transform.position : (Vector2)wrist.position;
                    Vector2 d = fistPos - (Vector2)sh.position;
                    float rest = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
                    float half = box != null ? box.size.y * 0.5f : 0.4f;
                    float fistBottom = fist != null ? fist.bounds.min.y : fistPos.y - half;
                    var arm = new ArmGeometry(sh.localPosition, wrist.parent.localPosition, wrist.localPosition,
                        wrist.position.y - fistBottom, d.magnitude, half, rest, forearm, front ? 13f : 8f);
                    if (front) { ShLRest = rest; ArmL = arm; }
                    else { ShRRest = rest; ArmR = arm; }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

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

            LoadGeometry();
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
                so.FindProperty("bodyHurtbox").objectReferenceValue = bodyBox;

                // Vùng chạm thân gây sát thương cho người chơi (luôn bật khi boss còn sống)
                var touch = spine.Find("BodyTouchbox");
                if (touch == null)
                {
                    touch = new GameObject("BodyTouchbox").transform;
                    touch.SetParent(spine, false);
                }
                var touchBox = touch.GetComponent<BoxCollider2D>();
                if (touchBox == null) touchBox = touch.gameObject.AddComponent<BoxCollider2D>();
                touchBox.isTrigger = true;
                so.FindProperty("bodyTouchbox").objectReferenceValue = touchBox;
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
            var refSr = spine.GetComponentInChildren<SpriteRenderer>(true);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Characters/Bosses/Boss1/SPR_Boss1_Block.png");
            pieceMaterial = refSr != null ? refSr.sharedMaterial : null;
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
            if (t != null) return t; // đã có: giữ nguyên vị trí/cỡ (có thể đã căn theo art)
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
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
            public Vector2 spine, shoulderShiftL, shoulderShiftR, frontWristShift;
            public float spineRot, head, shL, elL, wrL, shR, elR, wrR, hipL, hipR, brace;
            public static Pose Rest => new Pose { spine = SpineRest, shL = ShLRest, shR = ShRRest };
            public Pose With(System.Func<Pose, Pose> f) => f(this);
        }

        static Dictionary<string, AnimationClip> BuildClips(Boss1StatsSO s)
        {
            var rest = Pose.Rest;

            var S = SpineRest;
            // Góc tay: 0 = chỉ thẳng xuống (so với thân), âm = về phía trước (boss quay trái), dương = ra sau.

            // Khoác giáp: co người, chéo tay, rồi bung ra
            var curl = new Pose { spine = S + new Vector2(0f, -0.4f), spineRot = 6f, head = 15f,
                shL = 55f, elL = 70f, shR = -55f, elR = -70f, hipL = -5f, hipR = 5f };
            var burst = new Pose { spine = S + new Vector2(0f, 0.15f), spineRot = -4f, head = -15f,
                shL = -105f, elL = 0f, shR = 105f, elR = 0f };

            // Chết: giật lùi, sụp xuống phía trước, 2 tay đổ ra trước
            var recoil = new Pose { spine = S + new Vector2(0.2f, 0.05f), spineRot = -10f, head = -15f, shL = 20f, shR = 35f };
            var slump = new Pose { spine = S + new Vector2(-0.3f, -0.9f), spineRot = 20f, head = 30f,
                shL = -82f, elL = 10f, shR = -88f, elR = 10f, hipL = -12f, hipR = 10f };

            var clips = new Dictionary<string, AnimationClip>();
            clips[Boss1Controller.StIdle] = BuildIdleClip();
            clips[Boss1Controller.StSlamWindup] = MakeClip(Boss1Controller.StSlamWindup, false,
                K(0f, rest), K(0.24f, SlamRaised(false)), K(s.slamWindup, SlamRaised(true)));
            BuildSlamClips(s, clips);
            BuildSweepClips(s, clips);
            clips[Boss1Controller.StRoar] = BuildRoarClip(s.roarDuration);
            clips[Boss1Controller.StArmorUp] = MakeClip(Boss1Controller.StArmorUp, false,
                K(0f, rest), K(0.4f, curl), K(0.55f, burst), K(s.armorUpDuration, rest));
            clips[Boss1Controller.StDeath] = MakeClip(Boss1Controller.StDeath, false,
                K(0f, rest), K(0.3f, recoil), K(1.4f, slump), K(1.8f, slump));
            return clips;
        }

        static void BuildSweepClips(Boss1StatsSO stats, Dictionary<string, AnimationClip> clips)
        {
            Pose PunchPose(Vector2 spineShift, float lean, float head, Vector2 fistShift)
            {
                var pose = Pose.Rest;
                pose.spine += spineShift;
                pose.spineRot = lean;
                pose.head = head;
                pose.frontWristShift = fistShift;
                return pose;
            }

            // Tay gần camera lấy đà, lướt sát sàn rồi duỗi hết tầm. Tay xa tì sàn đỡ thân.
            var rest = Pose.Rest;
            var loaded = PunchPose(new Vector2(0.24f, -0.29f), -7f, 9f, new Vector2(2.60f, 0.82f));
            var passing = PunchPose(new Vector2(-0.25f, -0.46f), 3f, 8f, new Vector2(0.90f, 0.18f));
            var low = PunchPose(new Vector2(-0.56f, -0.67f), 8f, 4f, new Vector2(-0.95f, 0.12f));
            var extended = PunchPose(new Vector2(-0.78f, -0.78f), 10f, 2f, new Vector2(-2.62f, 0.23f));
            var retract = PunchPose(new Vector2(-0.32f, -0.38f), 5f, 4f, new Vector2(-1.40f, 0.67f));
            var settle = PunchPose(new Vector2(-0.08f, -0.12f), 2f, 2f, new Vector2(-0.30f, 0.47f));

            float windup = stats.sweepWindup, active = stats.sweepActive, recover = stats.sweepRecover;
            clips[Boss1Controller.StSweepWindup] = MakeSweepClip(Boss1Controller.StSweepWindup,
                K(0f, rest), K(0.08f * windup, rest), K(0.82f * windup, loaded), K(windup, loaded));
            linearKeys = true;
            try
            {
                clips[Boss1Controller.StSweep] = MakeSweepClip(Boss1Controller.StSweep,
                    K(0f, loaded), K(0.30f * active, passing), K(0.56f * active, low),
                    K(0.83f * active, extended), K(active, extended));
            }
            finally { linearKeys = false; }

            // Giữ tư thế vươn tay trước khi phát đoạn thu tay về Idle.
            float retractDuration = Mathf.Min(recover, 1.4f);
            float hold = recover - retractDuration;
            var recoverPoses = new List<Key> { K(0f, extended) };
            if (hold > 0f) recoverPoses.Add(K(hold, extended));
            recoverPoses.Add(K(hold + 0.18f * retractDuration, retract));
            recoverPoses.Add(K(hold + 0.48f * retractDuration, settle));
            recoverPoses.Add(K(recover, rest));
            clips[Boss1Controller.StSweepRecover] = MakeSweepClip(Boss1Controller.StSweepRecover,
                recoverPoses.ToArray());
        }

        static AnimationClip MakeSweepClip(string name, params Key[] poses)
        {
            var clip = MakeClip(name, false, poses);
            clip.frameRate = 30f;
            var spineX = GetSpineCurve(clip, "m_LocalPosition.x");
            var spineY = GetSpineCurve(clip, "m_LocalPosition.y");
            var spineTilt = GetSpineCurve(clip, "localEulerAnglesRaw.z");

            Key SolveAt(float time, Vector2 frontWristShift)
            {
                var pose = Pose.Rest;
                pose.spine = new Vector2(spineX.Evaluate(time), spineY.Evaluate(time));
                pose.spineRot = spineTilt.Evaluate(time);
                pose.frontWristShift = frontWristShift;
                return K(time, SolveSweepArms(pose));
            }

            var keys = new List<Key>();
            var first = poses[0];
            keys.Add(SolveAt(first.t, first.p.frontWristShift));
            for (int i = 1; i < poses.Length; i++)
            {
                var from = poses[i - 1];
                var to = poses[i];
                int samples = Mathf.CeilToInt((to.t - from.t) * 60f);
                for (int j = 1; j <= samples; j++)
                {
                    float t = j / (float)samples;
                    float blend = linearKeys ? t : Mathf.SmoothStep(0f, 1f, t);
                    float time = Mathf.Lerp(from.t, to.t, t);
                    keys.Add(SolveAt(time, Vector2.Lerp(from.p.frontWristShift, to.p.frontWristShift, blend)));
                }
            }

            var sampledKeys = keys.ToArray();
            RotZ(clip, ShL, sampledKeys, p => p.shL - ShLRest);
            RotZ(clip, ElL, sampledKeys, p => p.elL);
            RotZ(clip, WrL, sampledKeys, p => p.wrL);
            RotZ(clip, ShR, sampledKeys, p => p.shR - ShRRest);
            RotZ(clip, ElR, sampledKeys, p => p.elR);
            RotZ(clip, WrR, sampledKeys, p => p.wrR);
            return clip;
        }

        static Pose SolveSweepArms(Pose pose)
        {
            ArmL.AimWrist(pose.spine, pose.spineRot, ArmL.WristAtRest + pose.frontWristShift,
                out float frontShoulder, out pose.elL, out pose.wrL);
            ArmR.AimWrist(pose.spine, pose.spineRot, ArmR.WristAtRest,
                out float backShoulder, out pose.elR, out pose.wrR);
            pose.shL = ShLRest + frontShoulder;
            pose.shR = ShRRest + backShoulder;
            return pose;
        }

        static AnimationClip BuildRoarClip(float duration)
        {
            var rest = Pose.Rest;
            var lift = rest;
            lift.shoulderShiftL.y = lift.shoulderShiftR.y = 0.45f;

            var impact = rest;
            impact.shoulderShiftL.y = -ArmL.FistBottomAtRest;
            impact.shoulderShiftR.y = -ArmR.FistBottomAtRest;

            var roar = rest;
            roar.spine.y += 0.26f;
            roar.spineRot = -12f;
            roar.head = -36f;
            var roarPulse = roar;
            roarPulse.spine.y -= 0.04f;
            roarPulse.head += 4f;

            // Giữ nhịp đấm cũ khi kéo dài đoạn gầm.
            float frame = Mathf.Min(duration, 1.6f) / 48f;
            float lastImpactHold = 21f * frame;
            float roarStart = 25f * frame;
            float roarEnd = duration - 12f * frame;
            var punches = new[]
            {
                K(0f, rest), K(2f * frame, rest),
                K(4f * frame, lift), K(6f * frame, impact), K(7f * frame, impact),
                K(11f * frame, lift), K(13f * frame, impact), K(14f * frame, impact),
                K(18f * frame, lift), K(20f * frame, impact), K(lastImpactHold, impact),
            };
            var keys = new List<Key>(punches)
            {
                K(roarStart, roar),
                K(Mathf.Lerp(roarStart, roarEnd, 0.25f), roarPulse),
                K(Mathf.Lerp(roarStart, roarEnd, 0.50f), roar),
                K(Mathf.Lerp(roarStart, roarEnd, 0.75f), roarPulse),
                K(roarEnd, roar), K(duration - 6f * frame, Lerp(roar, rest, 0.6f)), K(duration, rest),
            };
            var bodyKeys = keys.ToArray();
            var clip = MakeClip(Boss1Controller.StRoar, false, bodyKeys);
            clip.frameRate = 30f;

            // Bù cả chuyển động và góc thân ở vai để giữ nguyên hai tay trên sàn khi gầm.
            var spineX = GetSpineCurve(clip, "m_LocalPosition.x");
            var spineY = GetSpineCurve(clip, "m_LocalPosition.y");
            var spineTilt = GetSpineCurve(clip, "localEulerAnglesRaw.z");
            const float plantSampleRate = 60f;
            int samples = Mathf.CeilToInt((duration - lastImpactHold) * plantSampleRate);
            var armKeys = new List<Key>(punches);
            for (int i = 1; i <= samples; i++)
            {
                float time = Mathf.Lerp(lastImpactHold, duration, i / (float)samples);
                var pose = rest;
                pose.spineRot = spineTilt.Evaluate(time);
                var spineShift = new Vector2(spineX.Evaluate(time), spineY.Evaluate(time)) - SpineRest;
                pose.shoulderShiftL = ArmL.PlantedShoulderShift(spineShift, pose.spineRot);
                pose.shoulderShiftR = ArmR.PlantedShoulderShift(spineShift, pose.spineRot);
                armKeys.Add(K(time, pose));
            }
            var plantedKeys = armKeys.ToArray();
            Move(clip, ShL, plantedKeys, p => ArmL.ShoulderRest + p.shoulderShiftL);
            Move(clip, ShR, plantedKeys, p => ArmR.ShoulderRest + p.shoulderShiftR);
            Curve(clip, ShL, typeof(Transform), "localEulerAnglesRaw.z", plantedKeys, p => -p.spineRot);
            Curve(clip, ShR, typeof(Transform), "localEulerAnglesRaw.z", plantedKeys, p => -p.spineRot);
            Rot(clip, WrL, bodyKeys, p => p.wrL);
            Rot(clip, WrR, bodyKeys, p => p.wrR);
            return clip;
        }

        static Pose SlamRaised(bool high) => new Pose
        {
            spine = SpineRest + new Vector2(0.25f, 0.1f),
            spineRot = high ? -14f : -10f, head = -10f,
            shL = high ? -175f : -165f, elL = -10f,
            shR = high ? -160f : -150f, elR = -10f,
        };

        static void BuildSlamClips(Boss1StatsSO stats, Dictionary<string, AnimationClip> clips)
        {
            var impact = new Pose { spine = SpineRest + new Vector2(-0.5f, -1.5f), spineRot = 24f, head = 4f, brace = 1f };
            ArmL.Level(impact.spine, impact.spineRot, out impact.shoulderShiftL, out float shoulderL, out impact.elL, out impact.wrL);
            ArmR.Level(impact.spine, impact.spineRot, out impact.shoulderShiftR, out float shoulderR, out impact.elR, out impact.wrR);
            impact.shL = ShLRest + shoulderL;
            impact.shR = ShRRest + shoulderR;

            var stuckShake = impact;
            stuckShake.head += 2f;
            var lifted = Lerp(impact, Pose.Rest, 0.5f);
            lifted.spine.y += 0.5f; // nhấc tay khỏi sàn trước khi rút khuỷu về

            clips[Boss1Controller.StSlam] = MakeSlamClip(Boss1Controller.StSlam,
                K(0f, SlamRaised(true)), K(0.08f, impact), K(stats.slamImpact, impact));
            clips[Boss1Controller.StSlamStuck] = MakeSlamClip(Boss1Controller.StSlamStuck,
                K(0f, impact), K(0.1f, stuckShake), K(0.2f, impact), K(stats.slamStuck, impact));
            clips[Boss1Controller.StSlamRecover] = MakeSlamClip(Boss1Controller.StSlamRecover,
                K(0f, impact), K(stats.slamRecover * 0.48f, lifted), K(stats.slamRecover, Pose.Rest));
        }

        static AnimationClip MakeSlamClip(string name, params Key[] keys)
        {
            var clip = MakeClip(name, false, keys);
            Move(clip, ShL, keys, p => ArmL.ShoulderRest + p.shoulderShiftL);
            Move(clip, ShR, keys, p => ArmR.ShoulderRest + p.shoulderShiftR);
            Rot(clip, WrL, keys, p => p.wrL);
            Rot(clip, WrR, keys, p => p.wrR);
            if (ArmL.HasForearmSprite)
                Move(clip, ForearmL, keys, p => ArmL.ForearmPosition(p.brace));
            if (ArmR.HasForearmSprite)
                Move(clip, ForearmR, keys, p => ArmR.ForearmPosition(p.brace));
            return clip;
        }

        static AnimationClip BuildIdleClip()
        {
            const int samplesPerSecond = 12;
            const float dipDepth = 0.06f;
            var rest = Pose.Rest;
            var idleLow = rest;
            idleLow.spine.y -= dipDepth;
            idleLow.head = -2f;
            var clip = MakeClip(Boss1Controller.StIdle, true, K(0f, rest), K(0.5f, idleLow), K(1f, rest));

            var keys = new Key[samplesPerSecond + 1];
            for (int sample = 0; sample < keys.Length; sample++)
            {
                float time = sample / (float)samplesPerSecond;
                float breath = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(2f * time - 1f));
                var pose = rest;
                ArmL.Plant(dipDepth * breath, out float shoulderL, out pose.elL, out pose.wrL);
                ArmR.Plant(dipDepth * breath, out float shoulderR, out pose.elR, out pose.wrR);
                pose.shL += shoulderL;
                pose.shR += shoulderR;
                keys[sample] = K(time, pose);
            }

            Curve(clip, ShL, typeof(Transform), "localEulerAnglesRaw.z", keys, p => p.shL - ShLRest);
            Curve(clip, ElL, typeof(Transform), "localEulerAnglesRaw.z", keys, p => p.elL);
            Curve(clip, ShR, typeof(Transform), "localEulerAnglesRaw.z", keys, p => p.shR - ShRRest);
            Curve(clip, ElR, typeof(Transform), "localEulerAnglesRaw.z", keys, p => p.elR);
            Rot(clip, WrL, keys, p => p.wrL);
            Rot(clip, WrR, keys, p => p.wrR);
            return clip;
        }

        // Các xương ở tư thế ráp sprite có cùng hệ trục với thân.
        readonly struct ArmGeometry
        {
            readonly Vector2 upper, forearm;
            readonly float wristHeight, reachX, levelAngle;
            readonly Vector2 visualRest, visualLift;
            public readonly Vector2 ShoulderRest;
            public readonly bool HasForearmSprite;

            public ArmGeometry(Vector2 shoulder, Vector2 upper, Vector2 forearm, float wristHeight,
                float armLen, float fistHalf, float restAngle, SpriteRenderer forearmSprite, float liftPixels)
            {
                ShoulderRest = shoulder;
                this.upper = upper;
                this.forearm = forearm;
                this.wristHeight = wristHeight;
                levelAngle = Vector2.SignedAngle(forearm, Vector2.left);

                // Giữ tầm với ngang của cú đập khi chuyển sang cẳng tay nằm ngang.
                const float referenceLean = 10f;
                Vector2 referenceShoulder = SpineRest + new Vector2(-0.5f, -0.8f) + Rotate(shoulder, referenceLean);
                float down = (referenceShoulder.y - fistHalf) / armLen;
                float referenceAngle = -Mathf.Acos(Mathf.Clamp(down, -1f, 1f)) * Mathf.Rad2Deg;
                reachX = referenceShoulder.x + Rotate(upper + forearm, referenceAngle - restAngle).x;

                // Ốp băng bè qua trục xương; nhấc sprite theo pixel để mép băng nằm trên sàn.
                HasForearmSprite = forearmSprite != null && forearmSprite.sprite != null;
                visualRest = HasForearmSprite ? (Vector2)forearmSprite.transform.localPosition : Vector2.zero;
                visualLift = HasForearmSprite
                    ? Rotate(Vector2.up * (liftPixels / forearmSprite.sprite.pixelsPerUnit), -levelAngle)
                    : Vector2.zero;
            }

            public Vector2 ForearmPosition(float brace) => visualRest + brace * visualLift;

            public Vector2 WristAtRest => SpineRest + ShoulderRest + upper + forearm;
            public float FistBottomAtRest => WristAtRest.y - wristHeight;

            public Vector2 PlantedShoulderShift(Vector2 spineShift, float spineTilt)
            {
                Vector2 plantedShoulder = ShoulderRest + Vector2.down * FistBottomAtRest;
                return Rotate(plantedShoulder - spineShift, -spineTilt) - ShoulderRest;
            }

            public void Level(Vector2 spine, float lean, out Vector2 shift,
                out float shoulder, out float elbow, out float wrist)
            {
                Vector2 joint = spine + Rotate(ShoulderRest, lean);
                float dx = Mathf.Clamp(reachX + forearm.magnitude - joint.x, -upper.magnitude, upper.magnitude);
                float dy = -Mathf.Sqrt(Mathf.Max(0f, upper.sqrMagnitude - dx * dx));
                float shoulderY = wristHeight + 0.001f - dy;
                shift = Rotate(Vector2.up * (shoulderY - joint.y), -lean);

                float upperAngle = Vector2.SignedAngle(upper, new Vector2(dx, dy));
                shoulder = upperAngle - lean;
                elbow = levelAngle - upperAngle;
                wrist = -levelAngle;
            }

            public void Plant(float spineDip, out float shoulder, out float elbow, out float wrist)
            {
                const float clearance = 0.001f; // giữ mép nắm đấm trên sàn cả giữa các key
                SolveWrist(upper + forearm + Vector2.up * (spineDip + clearance), out shoulder, out elbow, out float forearmAngle);
                wrist = -forearmAngle;
            }

            public void AimWrist(Vector2 spine, float lean, Vector2 target, out float shoulder, out float elbow, out float wrist)
            {
                Vector2 localTarget = Rotate(target - spine, -lean) - ShoulderRest;
                SolveWrist(localTarget, out shoulder, out elbow, out float forearmAngle);
                wrist = -lean - forearmAngle;
            }

            void SolveWrist(Vector2 target, out float shoulder, out float elbow, out float forearmAngle)
            {
                Vector2 rest = upper + forearm;
                Vector2 axis = target.normalized;
                float minReach = Mathf.Max(0.0001f, Mathf.Abs(upper.magnitude - forearm.magnitude));
                float distance = Mathf.Clamp(target.magnitude, minReach, upper.magnitude + forearm.magnitude);
                if (target == Vector2.zero) axis = rest.normalized;
                float along = (upper.sqrMagnitude - forearm.sqrMagnitude + distance * distance) / (2f * distance);
                float height = Mathf.Sqrt(Mathf.Max(0f, upper.sqrMagnitude - along * along));
                float bend = Mathf.Sign(rest.x * upper.y - rest.y * upper.x);
                Vector2 upperPlanted = along * axis + bend * height * new Vector2(-axis.y, axis.x);
                forearmAngle = Vector2.SignedAngle(forearm, distance * axis - upperPlanted);

                shoulder = Vector2.SignedAngle(upper, upperPlanted);
                elbow = forearmAngle - shoulder;
            }
        }

        static Vector2 Rotate(Vector2 v, float angle) => Quaternion.Euler(0f, 0f, angle) * v;

        static bool linearKeys;

        static Pose Lerp(Pose a, Pose b, float t) => new Pose
        {
            spine = Vector2.Lerp(a.spine, b.spine, t), spineRot = Mathf.Lerp(a.spineRot, b.spineRot, t),
            head = Mathf.Lerp(a.head, b.head, t), shL = Mathf.Lerp(a.shL, b.shL, t), elL = Mathf.Lerp(a.elL, b.elL, t),
            shR = Mathf.Lerp(a.shR, b.shR, t), elR = Mathf.Lerp(a.elR, b.elR, t),
            wrL = Mathf.Lerp(a.wrL, b.wrL, t), wrR = Mathf.Lerp(a.wrR, b.wrR, t),
            shoulderShiftL = Vector2.Lerp(a.shoulderShiftL, b.shoulderShiftL, t),
            shoulderShiftR = Vector2.Lerp(a.shoulderShiftR, b.shoulderShiftR, t),
            hipL = Mathf.Lerp(a.hipL, b.hipL, t), hipR = Mathf.Lerp(a.hipR, b.hipR, t),
            brace = Mathf.Lerp(a.brace, b.brace, t),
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
            Rot(clip, ShL, keys, p => p.shL - ShLRest); // xương tay lúc nghỉ đã nằm sẵn ở góc của art
            Rot(clip, ElL, keys, p => p.elL);
            Rot(clip, ShR, keys, p => p.shR - ShRRest);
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
            RotZ(clip, path, keys, get);
        }

        static void RotZ(AnimationClip clip, string path, Key[] keys, System.Func<Pose, float> get) =>
            Curve(clip, path, typeof(Transform), "localEulerAnglesRaw.z", keys, get);

        static AnimationCurve GetSpineCurve(AnimationClip clip, string property) =>
            AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(Spine, typeof(Transform), property));

        static void Move(AnimationClip clip, string path, Key[] keys, System.Func<Pose, Vector2> get)
        {
            Curve(clip, path, typeof(Transform), "m_LocalPosition.x", keys, p => get(p).x);
            Curve(clip, path, typeof(Transform), "m_LocalPosition.y", keys, p => get(p).y);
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
