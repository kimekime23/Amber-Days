using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AmberDays.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 메뉴 "Amber Days/Character/Build Player Character":
    ///  1) AmberGirl FBX 재임포트(Avatar 생성 → 클립은 Avatar 복사)  2) URP 머티리얼
    ///  3) Animator Controller (Base: 이동 블렌드트리 + 상호작용, 서브스테이트 Seated/Kneel, UpperBody 레이어)
    ///  4) 프리팹 AmberGirl_Player  5) 검증 리포트(CharacterWork/renders/unity_report.json)
    /// 배치: Unity -batchmode -projectPath . -executeMethod AmberDays.EditorTools.AmberGirlCharacterBuilder.BuildFromCommandLine
    /// </summary>
    public static class AmberGirlCharacterBuilder
    {
        const string Root = AmberGirlImporter.Root;
        const string ControllerPath = Root + "AmberGirl.controller";
        const string MaterialPath = Root + "M_AmberGirl.mat";
        const string MaskPath = Root + "AmberGirl_UpperBody.mask";
        const string TexturePath = Root + "Textures/T_AmberGirl_BaseColor.png";
        const string PrefabDir = "Assets/AmberDays/Prefabs/Characters";
        const string PrefabPath = PrefabDir + "/AmberGirl_Player.prefab";

        public static void Build()
        {
            ReimportAll();
            var mat = BuildMaterial();
            var ctrl = BuildController();
            BuildPrefab(ctrl, mat);
            AssetDatabase.SaveAssets();
            Debug.Log("[AmberGirl] 빌드 완료: " + PrefabPath);
        }

        public static void BuildFromCommandLine()
        {
            int code = 0;
            try
            {
                Build();
                WriteReport();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        public static void ValidateFromCommandLine()
        {
            int code = 0;
            try { WriteReport(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        static void ReimportAll()
        {
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(Root + "AmberGirl_animations.json", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(CharacterFbx, ImportAssetOptions.ForceUpdate);
            FixHumanDescription();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterFbx).OfType<Avatar>().First();
            var mask = FullMask();
            foreach (var p in ClipFbxPaths())
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                var defs = mi.defaultClipAnimations;
                if (defs == null || defs.Length == 0)
                {
                    AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                    mi = (ModelImporter)AssetImporter.GetAtPath(p);
                    defs = mi.defaultClipAnimations;
                }
                var clipName = Path.GetFileNameWithoutExtension(p).Substring("AmberGirl@".Length);
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = avatar;
                mi.clipAnimations = new[] { AmberGirlImporter.ConfigureTake(defs[0], clipName, mask) };
                mi.SaveAndReimport();
            }
            Object.DestroyImmediate(mask);
        }

        /// <summary>자동 매핑이 눈·턱 자리에 머리카락·리본 본을 잡는 것을 막음 (눈·입은 블렌드셰이프).</summary>
        static void FixHumanDescription()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(CharacterFbx);
            var hd = mi.humanDescription;
            var drop = new HashSet<string> { "LeftEye", "RightEye", "Jaw" };
            var list = (hd.human ?? new HumanBone[0]).Where(h => !drop.Contains(h.humanName)).ToList();
            bool changed = list.Count != (hd.human?.Length ?? 0);
            // 자동 매핑이 Chest를 건너뛰면 가슴 회전(호흡·웅크리기·안기 등)이 리타게팅에서 버려지므로 명시 매핑
            if (list.All(h => h.humanName != "Chest"))
            {
                var hb = new HumanBone { humanName = "Chest", boneName = "Chest" };
                hb.limit.useDefaultValues = true;
                list.Add(hb);
                changed = true;
            }
            if (changed)
            {
                hd.human = list.ToArray();
                mi.humanDescription = hd;
                mi.SaveAndReimport();
            }
        }

        /// <summary>휴머노이드 + 모든 Transform(보조 본 포함)을 켠 마스크.</summary>
        static AvatarMask FullMask()
        {
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, true);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFbx);
            mask.AddTransformPath(model.transform, true);
            for (int i = 0; i < mask.transformCount; i++) mask.SetTransformActive(i, true);
            return mask;
        }

        static string CharacterFbx => AmberGirlImporter.CharacterFbx;

        static string[] ClipFbxPaths() =>
            Directory.GetFiles(Root + "Animations", "AmberGirl@*.fbx").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();

        static Dictionary<string, AnimationClip> LoadClips()
        {
            var d = new Dictionary<string, AnimationClip>();
            foreach (var p in ClipFbxPaths())
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview__")) d[c.name] = c;
            return d;
        }

        static Material BuildMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_AmberGirl" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.18f);
            mat.SetFloat("_Cull", 0f);   // 의상 안쪽(치마·소매)이 보이는 얇은 면 → 양면
            mat.doubleSidedGI = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ controller
        static AnimatorController ctrl;
        static Dictionary<string, AnimationClip> clips;

        static AnimatorController BuildController()
        {
            clips = LoadClips();
            if (clips.Count == 0) throw new System.Exception("AmberGirl 클립을 찾지 못함");
            AssetDatabase.DeleteAsset(ControllerPath);
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "LocoSpeedMul", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ctrl.AddParameter("RootBlend", AnimatorControllerParameterType.Float);    // 클립 커브가 구동
            ctrl.AddParameter("Carrying", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("HoldingCat", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("HoldingPan", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("BlanketFold", AnimatorControllerParameterType.Float);   // 클립 커브가 구동
            ctrl.AddParameter("BlanketCover", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Leave", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Relax", AnimatorControllerParameterType.Trigger);
            foreach (var a in System.Enum.GetNames(typeof(PlayerAnimator.Action)))
                if (ctrl.parameters.All(p => p.name != a)) ctrl.AddParameter(a, AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            sm.name = "Base";
            // locomotion blend tree
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var bt, 0);
            bt.blendType = BlendTreeType.Simple1D;
            bt.blendParameter = "MoveSpeed";
            bt.useAutomaticThresholds = false;
            bt.AddChild(Clip("Idle"), 0f);
            bt.AddChild(Clip("Walk"), PlayerAnimator.WalkNativeSpeed);
            bt.AddChild(Clip("Run"), PlayerAnimator.RunNativeSpeed);
            loco.speedParameterActive = true;
            loco.speedParameter = "LocoSpeedMul";
            sm.defaultState = loco;
            Move(sm, loco, 0, 0);

            var relax = State(sm, "Idle_Relax", 0, -2);
            Go(loco, relax, "Relax", 0.3f);
            var toLoco = relax.AddTransition(loco); toLoco.hasExitTime = false; toLoco.duration = 0.2f;
            toLoco.AddCondition(AnimatorConditionMode.Greater, 0.05f, "MoveSpeed");
            Go(relax, loco, "Leave", 0.2f);

            // standing one-shots → back to locomotion
            string[] oneShots = { "Turn_Left", "Turn_Right", "Stretch", "Wave", "Pick_Up", "Put_Down", "Eat_Food", "Pour_Drink",
                                  "Drink", "Pet_Cat", "Feed_Cat", "Play_With_Cat", "Swing_Pan" };
            int i = 0;
            foreach (var n in oneShots)
            {
                var st = State(sm, n, 2 + (i % 3), -3 + i / 3);
                Go(loco, st, n, n.StartsWith("Turn") ? 0.1f : 0.18f);
                Done(st, loco);
                i++;
            }
            // looping standing states
            var window = State(sm, "Look_Out_Window", -3, 2);
            Go(loco, window, "Look_Out_Window", 0.35f); Go(window, loco, "Leave", 0.35f);
            var holdCat = State(sm, "Hold_Cat", -3, 3);
            Go(loco, holdCat, "Hold_Cat", 0.3f); Go(holdCat, loco, "Leave", 0.3f);
            var open = State(sm, "Open_Book", -3, -1);
            var read = State(sm, "Read_Book", -4, -1);
            var close = State(sm, "Close_Book", -3, -2);
            Go(loco, open, "Open_Book", 0.2f); Done(open, read, 0.2f);
            Go(read, close, "Close_Book", 0.2f); Go(read, close, "Leave", 0.2f); Done(close, loco);

            // seated sub-state machine (root = seat surface; Sit_Down/Stand_Up carry RootBlend)
            var seated = sm.AddStateMachine("Seated", new Vector3(500, 300));
            var sitDown = State(seated, "Sit_Down", 0, 0);
            var sitIdle = State(seated, "Sit_Idle", 1, 1);
            var standUp = State(seated, "Stand_Up", 0, 2);
            Go(loco, sitDown, "Sit_Down", 0.15f); Done(sitDown, sitIdle, 0.25f);
            Go(sitIdle, standUp, "Stand_Up", 0.2f); Done(standUp, loco);
            foreach (var n in new[] { "Sit_Drink", "Sit_Eat" })
            {
                var st = State(seated, n, 3, n == "Sit_Drink" ? 0 : 1);
                Go(sitIdle, st, n, 0.25f); Done(st, sitIdle, 0.25f);
            }
            var write = State(seated, "Write_Desk", 3, 2);
            Go(sitIdle, write, "Write_Desk", 0.3f); Go(write, sitIdle, "Leave", 0.3f);
            var lie = State(seated, "Lie_Down", 1, 3);
            var sleep = State(seated, "Sleep", 2, 4);
            var wake = State(seated, "Wake_Up", 1, 5);
            var cover = State(seated, "Cover_Blanket", 2, 3);
            Go(sitIdle, lie, "Lie_Down", 0.2f); Done(lie, cover, 0.15f); Done(cover, sleep, 0.3f);
            // 침대 옆 가장자리에 앉은 뒤: 손 짚고 다리를 올려 침대 위로(→ 자동으로 눕기), 깬 뒤: 다리를 내려 가장자리로(→ 앉은 대기)
            var scootIn = State(seated, "Bed_Scoot_In", 2, 2);
            var scootOut = State(seated, "Bed_Scoot_Out", 0, 4);
            Go(sitIdle, scootIn, "Bed_Scoot_In", 0.2f); Done(scootIn, lie, 0.15f);
            Go(sleep, wake, "Wake_Up", 0.3f); Done(wake, scootOut, 0.15f); Done(scootOut, sitIdle, 0.2f);

            // kneel sub-state machine (fireplace)
            var kneel = sm.AddStateMachine("Kneel", new Vector3(500, -300));
            var kDown = State(kneel, "Kneel_Down", 0, 0);
            var kIdle = State(kneel, "Kneel_Idle", 1, 1);
            var kUp = State(kneel, "Kneel_Up", 0, 2);
            Go(loco, kDown, "Kneel_Down", 0.15f); Done(kDown, kIdle, 0.2f);
            Go(kIdle, kUp, "Kneel_Up", 0.2f); Done(kUp, loco);
            foreach (var n in new[] { "Add_Firewood", "Light_Fire" })
            {
                var st = State(kneel, n, 3, n == "Add_Firewood" ? 0 : 1);
                Go(kIdle, st, n, 0.2f); Done(st, kIdle, 0.2f);
            }
            var roast = State(kneel, "Roast_Food", 2, 3);
            var flip = State(kneel, "Flip_Food", 3, 4);
            Go(kIdle, roast, "Roast_Food", 0.3f); Go(roast, kIdle, "Leave", 0.3f);
            Go(roast, flip, "Flip_Food", 0.1f); Done(flip, roast, 0.15f);

            // upper-body layer: hugging while walking (logs / cat)
            var mask = BuildMask();
            ctrl.AddLayer("UpperBody");
            var layers = ctrl.layers;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 0f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            ctrl.layers = layers;
            var usm = ctrl.layers[1].stateMachine;
            var empty = usm.AddState("Empty", new Vector3(250, 0));
            usm.defaultState = empty;
            var carry = State(usm, "Carry", 2, 1);
            var cat = State(usm, "Hold_Cat", 2, -1);
            Cond(empty, carry, "Carrying", true); Cond(carry, empty, "Carrying", false);
            Cond(empty, cat, "HoldingCat", true); Cond(cat, empty, "HoldingCat", false);
            var pan = State(usm, "Pan_Hold", 2, 3);
            Cond(empty, pan, "HoldingPan", true); Cond(pan, empty, "HoldingPan", false);

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static AnimationClip Clip(string n)
        {
            if (!clips.TryGetValue(n, out var c)) throw new System.Exception("클립 없음: " + n);
            return c;
        }

        static AnimatorState State(AnimatorStateMachine m, string clip, float x, float y)
        {
            var st = m.AddState(clip, new Vector3(300 + x * 230, y * 70));
            st.motion = Clip(clip);
            st.writeDefaultValues = true;
            return st;
        }

        static void Move(AnimatorStateMachine m, AnimatorState s, float x, float y)
        {
            var states = m.states;
            for (int i = 0; i < states.Length; i++)
                if (states[i].state == s) states[i].position = new Vector3(300 + x * 230, y * 70);
            m.states = states;
        }

        static void Go(AnimatorState a, AnimatorState b, string trigger, float dur)
        {
            var t = a.AddTransition(b);
            t.hasExitTime = false;
            t.duration = dur;
            t.hasFixedDuration = true;
            t.AddCondition(AnimatorConditionMode.If, 0, trigger);
        }

        static void Done(AnimatorState a, AnimatorState b, float dur = 0.15f)
        {
            var t = a.AddTransition(b);
            t.hasExitTime = true;
            var len = (a.motion as AnimationClip)?.length ?? 1f;
            t.exitTime = Mathf.Clamp01(1f - dur / Mathf.Max(0.1f, len));
            t.duration = dur;
            t.hasFixedDuration = true;
        }

        static void Cond(AnimatorState a, AnimatorState b, string param, bool v)
        {
            var t = a.AddTransition(b);
            t.hasExitTime = false;
            t.duration = 0.2f;
            t.AddCondition(v ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, param);
        }

        static AvatarMask BuildMask()
        {
            AssetDatabase.DeleteAsset(MaskPath);
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                bool on = part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                          part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, on);
            }
            // 비휴머노이드 본(머리카락·치마 등)은 베이스 레이어 것을 유지
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFbx);
            mask.AddTransformPath(model.transform, true);
            for (int i = 0; i < mask.transformCount; i++) mask.SetTransformActive(i, false);
            AssetDatabase.CreateAsset(mask, MaskPath);
            return mask;
        }

        // ------------------------------------------------------------------ prefab
        static void BuildPrefab(AnimatorController controller, Material mat)
        {
            Directory.CreateDirectory(PrefabDir);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = "AmberGirl_Player";
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterFbx).OfType<Avatar>().First();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // 서브메시마다 같은 머티리얼(0 = 머리·얼굴, 1 = 평상복; 잠옷을 입으면 CharacterOutfit이 1번을 빼서 숨김)
                int subs = smr.sharedMesh != null ? Mathf.Max(1, smr.sharedMesh.subMeshCount) : 1;
                smr.sharedMaterials = Enumerable.Repeat(mat, subs).ToArray();
                smr.updateWhenOffscreen = false;
                smr.skinnedMotionVectors = false;
                smr.quality = SkinQuality.Bone4;
            }
            if (!go.GetComponent<PlayerAnimator>()) go.AddComponent<PlayerAnimator>();
            if (!go.GetComponent<CharacterSockets>()) go.AddComponent<CharacterSockets>();
            var face = go.GetComponent<CharacterFace>() ?? go.AddComponent<CharacterFace>();
            face.face = go.GetComponentInChildren<SkinnedMeshRenderer>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
        }

        // ------------------------------------------------------------------ validation report
        public static void WriteReport()
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            var importer = (ModelImporter)AssetImporter.GetAtPath(CharacterFbx);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterFbx).OfType<Avatar>().FirstOrDefault();
            sb.AppendFormat("\"avatarValid\": {0},\n\"avatarHuman\": {1},\n", J(avatar && avatar.isValid), J(avatar && avatar.isHuman));
            var hd = importer.humanDescription;
            sb.Append("\"humanMap\": {");
            sb.Append(string.Join(", ", hd.human.Select(h => $"\"{h.humanName}\": \"{h.boneName}\"")));
            sb.Append("},\n");
            // instance checks
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var anim = inst.GetComponent<Animator>();
            var toe = anim.GetBoneTransform(HumanBodyBones.LeftToes);
            var foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var lhand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            var b = smr.bounds;
            sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                "\"toeMinusFoot\": [{0:0.###}, {1:0.###}, {2:0.###}],\n\"leftHandX\": {3:0.###},\n\"boundsMin\": [{4:0.###}, {5:0.###}, {6:0.###}],\n\"boundsMax\": [{7:0.###}, {8:0.###}, {9:0.###}],\n",
                (toe.position - foot.position).x, (toe.position - foot.position).y, (toe.position - foot.position).z, lhand.position.x,
                b.min.x, b.min.y, b.min.z, b.max.x, b.max.y, b.max.z);
            var mesh = smr.sharedMesh;
            sb.AppendFormat("\"mesh\": {{\"vertices\": {0}, \"triangles\": {1}, \"blendShapes\": [{2}], \"bones\": {3}, \"subMeshes\": {4}}},\n",
                mesh.vertexCount, mesh.triangles.Length / 3,
                string.Join(", ", Enumerable.Range(0, mesh.blendShapeCount).Select(k => "\"" + mesh.GetBlendShapeName(k) + "\"")),
                smr.bones.Length, mesh.subMeshCount);
            var sockets = inst.GetComponent<CharacterSockets>();
            sb.AppendFormat("\"sockets\": {{\"left\": {0}, \"right\": {1}, \"carry\": {2}}},\n",
                J(FindDeep(inst.transform, "LeftHand_Socket")), J(FindDeep(inst.transform, "RightHand_Socket")), J(FindDeep(inst.transform, "Carry_Socket")));
            var ctrlLoaded = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            sb.AppendFormat("\"controller\": {{\"layers\": {0}, \"parameters\": {1}, \"states\": {2}}},\n",
                ctrlLoaded.layers.Length, ctrlLoaded.parameters.Length, CountStates(ctrlLoaded.layers[0].stateMachine) + CountStates(ctrlLoaded.layers[1].stateMachine));

            // clips
            sb.Append("\"clips\": [\n");
            var lines = new List<string>();
            foreach (var kv in LoadClips().OrderBy(k => k.Key))
            {
                var c = kv.Value;
                var bindings = AnimationUtility.GetCurveBindings(c);
                int blend = bindings.Count(x => x.type == typeof(SkinnedMeshRenderer) && x.propertyName.StartsWith("blendShape."));
                int muscle = bindings.Count(x => x.type == typeof(Animator));
                int generic = bindings.Count(x => x.type == typeof(Transform));
                bool rootBlend = bindings.Any(x => x.type == typeof(Animator) && x.propertyName == "RootBlend");
                var ev = AnimationUtility.GetAnimationEvents(c);
                var s = AnimationUtility.GetAnimationClipSettings(c);
                lines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "  {{\"name\": \"{0}\", \"length\": {1:0.###}, \"loop\": {2}, \"isHumanMotion\": {3}, \"muscleCurves\": {4}, \"transformCurves\": {5}, \"blendShapeCurves\": {6}, \"rootBlendCurve\": {7}, \"events\": {8}, \"lockRootRotation\": {9}}}",
                    c.name, c.length, J(s.loopTime), J(c.humanMotion), muscle, generic, blend, J(rootBlend), ev.Length, J(s.loopBlendOrientation)));
            }
            sb.Append(string.Join(",\n", lines));
            sb.Append("\n],\n\"importWarnings\": {\n");
            var warn = new List<string>();
            foreach (var p in ClipFbxPaths())
            {
                var so = new SerializedObject(AssetImporter.GetAtPath(p));
                var w = (so.FindProperty("m_AnimationImportWarnings")?.stringValue ?? "") + " " +
                        (so.FindProperty("m_AnimationRetargetingWarnings")?.stringValue ?? "");
                w = w.Trim();
                if (w.Length > 0)
                    warn.Add($"  \"{Path.GetFileNameWithoutExtension(p)}\": \"{w.Replace("\\", "/").Replace("\"", "'").Replace("\n", " | ").Replace("\r", "")}\"");
            }
            sb.Append(string.Join(",\n", warn));
            sb.Append("\n}\n}\n");
            Object.DestroyImmediate(inst);
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "CharacterWork", "renders", "unity_report.json"));
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[AmberGirl] 검증 리포트: " + path);
        }

        static int CountStates(AnimatorStateMachine m) => m.states.Length + m.stateMachines.Sum(s => CountStates(s.stateMachine));
        static string J(bool v) => v ? "true" : "false";
        static bool J0(Object o) => o != null;
        static string J(Object o) => o != null ? "true" : "false";

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
            return null;
        }
    }
}
