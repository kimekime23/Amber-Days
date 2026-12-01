using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 메뉴 "Amber Days/Character/Build Cat":
    ///  1) 고양이 FBX 재임포트(클립 FBX의 take 이름·루프 기록, Generic이라 Transform 경로로 묶임)  2) URP 머티리얼
    ///  3) Animator Controller (CharacterWork/CAT_ANIMATION_SPEC.md 3: MoveSpeed, Pose, Jump, JumpUp, Elevated, Begging)
    ///  4) 프리팹 Prefabs/Characters/Cat.prefab (루트 WorldScale배, Animator)  5) 검증 리포트 CharacterWork/Cat/renders/unity_report.json
    /// 그다음 "Amber Days → Build Room From Layout"을 실행하면 임시 고양이 대신 들어감.
    /// 배치: Unity -batchmode -projectPath . -executeMethod AmberDays.EditorTools.CatCharacterBuilder.BuildFromCommandLine
    /// </summary>
    public static class CatCharacterBuilder
    {
        const string Root = CatImporter.Root;
        const string ControllerPath = Root + "Cat.controller";
        const string MaterialPath = Root + "M_Cat.mat";
        const string TexturePath = Root + "Textures/T_Cat_BaseColor.jpg";
        const string PrefabDir = "Assets/AmberDays/Prefabs/Characters";
        public const string PrefabPath = PrefabDir + "/Cat.prefab";
        /// <summary>
        /// 작업 크기(가구 FBX와 같은 사람 1.48m 기준) → 게임 배율. 캐릭터를 프로토타입 키(PlayerController.characterHeight 1.48)로
        /// 키운 뒤로는 1.0이 집·캐릭터와 맞는 크기(예전 0.676 = 캐릭터 1m 기준). 걷기 클립 재생 속도도 이 값으로 맞춰짐.
        /// </summary>
        public const float WorldScale = 1.0f;
        const float JumpSeconds = 0.55f;          // CatBrain.JumpDuration

        public static void Build()
        {
            ReimportAll();
            var mat = BuildMaterial();
            var ctrl = BuildController();
            BuildPrefab(ctrl, mat);
            AssetDatabase.SaveAssets();
            Debug.Log("[Cat] 빌드 완료: " + PrefabPath + " — 이제 Amber Days → Build Room From Layout을 실행하세요");
        }

        public static void BuildFromCommandLine()
        {
            int code = 0;
            try { Build(); WriteReport(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        static string[] ClipFbxPaths() =>
            Directory.GetFiles(Root + "Animations", "Cat@*.fbx").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();

        static void ReimportAll()
        {
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(CatImporter.ManifestPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(CatImporter.CharacterFbx, ImportAssetOptions.ForceUpdate);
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
                if (defs == null || defs.Length == 0) throw new System.Exception("take 없음: " + p);
                var clipName = Path.GetFileNameWithoutExtension(p).Substring("Cat@".Length);
                mi.clipAnimations = new[] { CatImporter.ConfigureTake(defs[0], clipName) };
                mi.SaveAndReimport();
            }
        }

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
                mat = new Material(shader) { name = "M_Cat" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.12f);
            mat.SetFloat("_Cull", 0f);    // 털 조각이 얇은 면이라 양면
            mat.doubleSidedGI = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ controller
        static Dictionary<string, AnimationClip> clips;

        static AnimatorController BuildController()
        {
            clips = LoadClips();
            if (clips.Count == 0) throw new System.Exception("고양이 클립을 찾지 못함");
            var info = CatImporter.LoadManifest().ToDictionary(c => c.name);
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "Pose", type = AnimatorControllerParameterType.Int, defaultInt = 3 });
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("JumpUp", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Elevated", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Begging", AnimatorControllerParameterType.Bool);
            // HeadYaw는 일부러 넣지 않음 → CatAnimatorDriver가 머리 본을 직접 돌림(±52°)

            var sm = ctrl.layers[0].stateMachine;
            sm.name = "Base";

            // 이동 블렌드 트리: 0 Stand_Idle → 0.8 Walk → 1.6 Trot (게임 m/s, CatBrain.Speed)
            // 클립은 작업 크기에서 nativeSpeed로 걷게 만들어져 있어, 게임 크기(×WorldScale)에 맞게 재생 배속을 맞춤 → 발 미끄러짐 최소화
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var bt, 0);
            bt.blendType = BlendTreeType.Simple1D;
            bt.blendParameter = "MoveSpeed";
            bt.useAutomaticThresholds = false;
            bt.AddChild(Clip("Cat_Stand_Idle"), 0f);
            bt.AddChild(Clip("Cat_Walk"), 0.8f);
            bt.AddChild(Clip("Cat_Trot"), 1.6f);
            var children = bt.children;
            children[1].timeScale = TimeScale(info, "Cat_Walk", 0.8f);
            children[2].timeScale = TimeScale(info, "Cat_Trot", 1.6f);
            bt.children = children;
            Place(sm, loco, 0, 0);

            var sit = State(sm, "Cat_Sit", 2, -2);
            var sitIdle = State(sm, "Cat_Sit_Idle", 3, -1);
            var beg = State(sm, "Cat_Sit_Beg", 4, -2);
            var groom = State(sm, "Cat_Groom", 3, 1);
            var petted = State(sm, "Cat_Petted", 4, 0);
            var eat = State(sm, "Cat_Eat", 2, 2);
            var sleepIn = State(sm, "Cat_Sleep_Enter", -2, -2);
            var sleep = State(sm, "Cat_Sleep_Loop", -3, -1);
            var sleepOut = State(sm, "Cat_Sleep_Exit", -2, 0);
            var jumpUp = State(sm, "Cat_Jump_Up", -1, 3);
            var jumpDown = State(sm, "Cat_Jump_Down", 1, 3);
            foreach (var j in new[] { jumpUp, jumpDown })
                j.speed = (j.motion as AnimationClip).length / JumpSeconds;
            sm.defaultState = sleep;           // CatBrain 시작 Pose = Sleep

            // 앉기
            To(loco, sit, 1, 0.12f);
            Done(sit, sitIdle, 0.1f);
            Bool(sitIdle, beg, "Begging", true, 0.25f);
            Bool(beg, sitIdle, "Begging", false, 0.3f);
            // 공통: Pose가 바뀌면 그 상태로
            var settled = new[] { loco, sit, sitIdle, beg, groom, petted, eat };
            foreach (var s in settled)
            {
                if (s != loco) To(s, loco, 0, 0.25f);
                if (s != groom) To(s, groom, 2, 0.3f);
                To(s, sleepIn, 3, 0.2f);
                if (s != petted) To(s, petted, 4, 0.3f);
                if (s != eat) To(s, eat, 5, 0.25f);
                if (s == groom || s == petted || s == eat) To(s, sitIdle, 1, 0.3f);
            }
            // 잠
            Done(sleepIn, sleep, 0.15f);
            NotPose(sleepIn, sleepOut, 3, 0.2f);
            NotPose(sleep, sleepOut, 3, 0.25f);
            DoneIf(sleepOut, sitIdle, 1, true, 0.2f);
            DoneIf(sleepOut, loco, 1, false, 0.25f);
            // 점프 (트리거, JumpUp은 트리거보다 먼저 설정됨)
            var up = sm.AddAnyStateTransition(jumpUp);
            up.AddCondition(AnimatorConditionMode.If, 0, "Jump");
            up.AddCondition(AnimatorConditionMode.If, 0, "JumpUp");
            var down = sm.AddAnyStateTransition(jumpDown);
            down.AddCondition(AnimatorConditionMode.If, 0, "Jump");
            down.AddCondition(AnimatorConditionMode.IfNot, 0, "JumpUp");
            foreach (var t in new[] { up, down })
            {
                t.hasExitTime = false; t.duration = 0.06f; t.hasFixedDuration = true; t.canTransitionToSelf = false;
            }
            Done(jumpUp, loco, 0.1f);
            Done(jumpDown, loco, 0.1f);

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static float TimeScale(Dictionary<string, CatImporter.ClipInfo> info, string clip, float gameSpeed)
        {
            if (!info.TryGetValue(clip, out var c) || c.nativeSpeed <= 0f) return 1f;
            return gameSpeed / (c.nativeSpeed * WorldScale);
        }

        static AnimationClip Clip(string n)
        {
            if (!clips.TryGetValue(n, out var c)) throw new System.Exception("클립 없음: " + n);
            return c;
        }

        static AnimatorState State(AnimatorStateMachine m, string clip, float x, float y)
        {
            var st = m.AddState(clip, new Vector3(300 + x * 230, y * 80));
            st.motion = Clip(clip);
            st.writeDefaultValues = true;
            return st;
        }

        static void Place(AnimatorStateMachine m, AnimatorState s, float x, float y)
        {
            var states = m.states;
            for (int i = 0; i < states.Length; i++)
                if (states[i].state == s) states[i].position = new Vector3(300 + x * 230, y * 80);
            m.states = states;
        }

        static AnimatorStateTransition T(AnimatorState a, AnimatorState b, float dur)
        {
            var t = a.AddTransition(b);
            t.hasExitTime = false;
            t.duration = dur;
            t.hasFixedDuration = true;
            return t;
        }

        static void To(AnimatorState a, AnimatorState b, int pose, float dur) =>
            T(a, b, dur).AddCondition(AnimatorConditionMode.Equals, pose, "Pose");

        static void NotPose(AnimatorState a, AnimatorState b, int pose, float dur) =>
            T(a, b, dur).AddCondition(AnimatorConditionMode.NotEqual, pose, "Pose");

        static void Bool(AnimatorState a, AnimatorState b, string p, bool v, float dur) =>
            T(a, b, dur).AddCondition(v ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, p);

        static AnimatorStateTransition Done(AnimatorState a, AnimatorState b, float dur)
        {
            var t = a.AddTransition(b);
            t.hasExitTime = true;
            var len = (a.motion as AnimationClip)?.length ?? 1f;
            t.exitTime = Mathf.Clamp01(1f - dur / Mathf.Max(0.1f, len / Mathf.Max(0.01f, a.speed)));
            t.duration = dur;
            t.hasFixedDuration = true;
            return t;
        }

        static void DoneIf(AnimatorState a, AnimatorState b, int pose, bool equals, float dur) =>
            Done(a, b, dur).AddCondition(equals ? AnimatorConditionMode.Equals : AnimatorConditionMode.NotEqual, pose, "Pose");

        // ------------------------------------------------------------------ prefab
        static void BuildPrefab(AnimatorController controller, Material mat)
        {
            Directory.CreateDirectory(PrefabDir);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CatImporter.CharacterFbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = "Cat";
            go.transform.localScale = Vector3.one * WorldScale;
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(CatImporter.CharacterFbx).OfType<Avatar>().First();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMaterial = mat;
                smr.updateWhenOffscreen = false;
                smr.skinnedMotionVectors = false;
                smr.quality = SkinQuality.Bone4;
                // 잠·점프 자세가 바인드 포즈 바운드를 벗어나도 잘리지 않게 여유를 둠
                var b = smr.localBounds;
                b.Expand(0.15f);
                smr.localBounds = b;
            }
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
        }

        // ------------------------------------------------------------------ report
        public static void WriteReport()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new StringBuilder("{\n");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            var b = smr.bounds;
            var head = inst.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.ToLowerInvariant().Contains("head"));
            sb.AppendFormat(inv, "\"scale\": {0:0.###},\n\"boundsMin\": [{1:0.###}, {2:0.###}, {3:0.###}],\n\"boundsMax\": [{4:0.###}, {5:0.###}, {6:0.###}],\n",
                inst.transform.localScale.x, b.min.x, b.min.y, b.min.z, b.max.x, b.max.y, b.max.z);
            sb.AppendFormat(inv, "\"headBone\": \"{0}\",\n\"headForwardWorld\": [{1:0.##}, {2:0.##}, {3:0.##}],\n",
                head ? head.name : "", head ? (head.position - inst.transform.position).x : 0, head ? (head.position - inst.transform.position).y : 0, head ? (head.position - inst.transform.position).z : 0);
            sb.AppendFormat("\"mesh\": {{\"vertices\": {0}, \"triangles\": {1}, \"bones\": {2}}},\n",
                smr.sharedMesh.vertexCount, smr.sharedMesh.triangles.Length / 3, smr.bones.Length);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            sb.AppendFormat("\"controller\": {{\"parameters\": [{0}], \"states\": {1}}},\n",
                string.Join(", ", ctrl.parameters.Select(p => "\"" + p.name + "\"")), ctrl.layers[0].stateMachine.states.Length);
            sb.Append("\"clips\": [\n");
            sb.Append(string.Join(",\n", LoadClips().OrderBy(k => k.Key).Select(kv =>
            {
                var c = kv.Value;
                var s = AnimationUtility.GetAnimationClipSettings(c);
                int tr = AnimationUtility.GetCurveBindings(c).Count(x => x.type == typeof(Transform));
                return string.Format(inv, "  {{\"name\": \"{0}\", \"length\": {1:0.###}, \"loop\": {2}, \"transformCurves\": {3}}}",
                    c.name, c.length, s.loopTime ? "true" : "false", tr);
            })));
            sb.Append("\n]\n}\n");
            Object.DestroyImmediate(inst);
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "CharacterWork", "Cat", "renders", "unity_report.json"));
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[Cat] 검증 리포트: " + path);
        }
    }
}
