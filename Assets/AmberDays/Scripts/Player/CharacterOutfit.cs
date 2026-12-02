using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.Player
{
    /// <summary>
    /// 캐릭터 옷 갈아입기(평상복 ↔ 잠옷). PlayerController가 모델(Animator) 오브젝트에 붙임. 고른 옷은 PlayerPrefs에 저장(씬을 옮겨도 유지).
    /// - 평상복: AmberGirl.fbx의 평상복 서브메시(코트·손·다리·구두 = M_AmberGirl_Outfit 칸, CharacterWork 17_export)
    ///   → 잠옷일 때는 이 서브메시의 삼각형을 비운 본문 메시 사본으로 바꿔 끼움(머리·얼굴·표정은 그대로)
    /// - 잠옷: Resources/Characters/AmberGirl_Pajama.fbx(같은 뼈대로 스키닝, 28_pajama/30_pajama_export)의 메시들을
    ///   플레이어 뼈대에 뼈 이름으로 다시 묶어 붙임. 텍스처 T_AmberGirl_Pajama_BaseColor
    /// - 침대에 오르면(가장자리에 앉아 다리를 올리는 순간) 슬리퍼를 그 자리 바닥에 벗어 두고 양말이 보임 → 내려오면 다시 신음
    /// </summary>
    public class CharacterOutfit : MonoBehaviour
    {
        public enum Outfit { Everyday, Pajama }

        const string Pref = "AmberDays.Outfit";
        public static Outfit Saved
        {
            get => (Outfit)Mathf.Clamp(PlayerPrefs.GetInt(Pref, 0), 0, 1);
            set { PlayerPrefs.SetInt(Pref, (int)value); PlayerPrefs.Save(); }
        }

        public PlayerController player;
        public Outfit Current { get; private set; }

        SkinnedMeshRenderer body;
        Material bodyMat;
        SkinnedMeshRenderer pajama, slippers, socks;
        GameObject floorSlippers;
        bool loaded;
        static readonly int ScootIn = Animator.StringToHash("Bed_Scoot_In");

        void Awake()
        {
            // 본문 = 블렌드셰이프(표정)가 있는 SkinnedMeshRenderer
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) { body = r; break; }
            if (body == null) body = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (body != null) bodyMat = body.sharedMaterial;
        }

        /// <summary>옷 입기. save=false면 저장값을 바꾸지 않음(시작할 때 불러오기).</summary>
        public void Wear(Outfit o, bool save = true)
        {
            if (body == null) return;
            if (o == Outfit.Pajama && !EnsurePajama()) o = Outfit.Everyday;
            Current = o;
            if (save) Saved = o;
            if (fullMesh == null) fullMesh = body.sharedMesh;
            int subs = fullMesh != null ? fullMesh.subMeshCount : 1;
            // 서브메시마다 같은 머티리얼(평상복 칸 포함)
            var mats = new Material[Mathf.Max(1, subs)];
            for (int i = 0; i < mats.Length; i++) mats[i] = bodyMat;
            body.sharedMaterials = mats;
            if (o == Outfit.Pajama && subs >= 2)
                body.sharedMesh = NoOutfitMesh();       // 평상복 삼각형을 뺀 사본(표정 블렌드셰이프·바인드포즈 그대로)
            else
                body.sharedMesh = fullMesh;
            if (o == Outfit.Pajama && subs < 2)
                Debug.LogWarning("[AmberDays] AmberGirl.fbx에 평상복 서브메시가 없음(재임포트 필요) — 잠옷이 평상복 위에 겹쳐 보일 수 있음");
            if (pajama != null)
            {
                pajama.gameObject.SetActive(o == Outfit.Pajama);
                RefreshFeet(true);
            }
        }

        Mesh fullMesh, noOutfit;

        /// <summary>
        /// 평상복 서브메시의 삼각형을 비운 본문 메시 사본. FBX 머티리얼 칸 순서가 Unity 서브메시 순서와 같다는 보장이 없어
        /// 평상복 칸은 가중치로 고름: 머리·머리카락 뼈(Head/Hair/Twintail/Ribbon/Bow)에 주로 묶인 정점이 가장 적은 서브메시.
        /// </summary>
        Mesh NoOutfitMesh()
        {
            if (noOutfit != null) return noOutfit;
            var bw = fullMesh.boneWeights;
            var bones = body.bones;
            bool HeadBone(int i) => i >= 0 && i < bones.Length && bones[i] != null &&
                                    System.Array.Exists(new[] { "Head", "Hair", "Twintail", "Ribbon", "Bow" }, k => bones[i].name.Contains(k));
            int outfit = 0;
            float best = float.MaxValue;
            for (int s = 0; s < fullMesh.subMeshCount; s++)
            {
                var tris = fullMesh.GetTriangles(s);
                int head = 0;
                foreach (var v in tris) if (HeadBone(bw[v].boneIndex0)) head++;
                float frac = tris.Length > 0 ? head / (float)tris.Length : 1f;
                if (frac < best) { best = frac; outfit = s; }
            }
            noOutfit = Instantiate(fullMesh);
            noOutfit.name = fullMesh.name + " (no outfit)";
            noOutfit.SetTriangles(new int[0], outfit, false);
            return noOutfit;
        }

        bool EnsurePajama()
        {
            if (loaded) return pajama != null;
            loaded = true;
            var prefab = Resources.Load<GameObject>("Characters/AmberGirl_Pajama");
            if (prefab == null) { Debug.LogWarning("[AmberDays] 잠옷 모델 없음: Resources/Characters/AmberGirl_Pajama"); return false; }
            // 플레이어 뼈대(이름 → Transform)
            var bones = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            var mat = new Material(bodyMat) { name = "M_AmberGirl_Pajama (runtime)" };
            var tex = Resources.Load<Texture2D>("Characters/T_AmberGirl_Pajama_BaseColor");
            if (tex != null) mat.mainTexture = tex;

            var inst = Instantiate(prefab);
            foreach (var src in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mapped = new Transform[src.bones.Length];
                bool ok = true;
                for (int i = 0; i < mapped.Length; i++)
                    if (src.bones[i] == null || !bones.TryGetValue(src.bones[i].name, out mapped[i])) { ok = false; break; }
                if (!ok) { Debug.LogWarning("[AmberDays] 잠옷 뼈 이름이 캐릭터 뼈대와 다름: " + src.name); continue; }
                // 본문 렌더러와 같은 자리에 붙임(바인드포즈가 같은 뼈대 기준)
                var go = new GameObject(src.name);
                go.layer = body.gameObject.layer;
                go.transform.SetParent(body.transform.parent, false);
                go.transform.localPosition = body.transform.localPosition;
                go.transform.localRotation = body.transform.localRotation;
                go.transform.localScale = body.transform.localScale;
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = src.sharedMesh;
                r.bones = mapped;
                r.rootBone = src.rootBone != null && bones.TryGetValue(src.rootBone.name, out var rb) ? rb : body.rootBone;
                r.sharedMaterial = mat;
                r.localBounds = body.localBounds;
                r.shadowCastingMode = body.shadowCastingMode;
                r.receiveShadows = body.receiveShadows;
                if (src.name.EndsWith("Slippers")) slippers = r;
                else if (src.name.EndsWith("Socks")) socks = r;
                else pajama = r;
            }
            Destroy(inst);
            if (pajama == null) return false;
            // 슬리퍼·양말은 잠옷 오브젝트 밑에서 같이 켜지고 꺼지게
            foreach (var r in new[] { slippers, socks })
                if (r != null) r.transform.SetParent(pajama.transform, true);
            return true;
        }

        void LateUpdate() => RefreshFeet(false);

        /// <summary>침대 위에서는 슬리퍼를 벗어 바닥에 두고 양말, 내려오면 다시 신음.</summary>
        void RefreshFeet(bool force)
        {
            if (pajama == null) return;
            bool wearing = Current == Outfit.Pajama;
            bool onBed = player != null && player.IsLying;
            if (!wearing || !onBed)
            {
                if (floorSlippers != null) Destroy(floorSlippers);
                floorSlippers = null;
                SetFeet(true);
                return;
            }
            if (floorSlippers != null) return;
            // 침대 가장자리에 앉아 다리를 올리기 시작하는 순간(Bed_Scoot_In으로 넘어가기 시작 = 발이 아직 바닥에 평평): 그 자리 바닥에 벗어 둠
            var a = player.anim != null ? player.anim.Animator : null;
            bool scoot = a != null && ((a.IsInTransition(0) && a.GetNextAnimatorStateInfo(0).shortNameHash == ScootIn) ||
                                       a.GetCurrentAnimatorStateInfo(0).shortNameHash == ScootIn);
            if (scoot && slippers != null && slippers.gameObject.activeInHierarchy)
            {
                var m = new Mesh { name = "FloorSlippers" };
                slippers.BakeMesh(m, true);
                floorSlippers = new GameObject("FloorSlippers");
                floorSlippers.transform.SetPositionAndRotation(slippers.transform.position, slippers.transform.rotation);
                floorSlippers.AddComponent<MeshFilter>().sharedMesh = m;
                floorSlippers.AddComponent<MeshRenderer>().sharedMaterial = slippers.sharedMaterial;
                // 바닥에 딱 붙게(발이 살짝 떠 있었어도)
                var wb = floorSlippers.GetComponent<MeshRenderer>().bounds;
                var floorY = World.CollisionWorld.GroundY(wb.center.x, wb.center.z);
                floorSlippers.transform.position += Vector3.up * (floorY - wb.min.y);
                SetFeet(false);
            }
            else if (force)
                SetFeet(false); // 침대 위에서 옷을 바꾼 경우: 바닥에 두지 않고 벗기만
        }

        void SetFeet(bool slippersOn)
        {
            if (slippers != null && slippers.gameObject.activeSelf != slippersOn) slippers.gameObject.SetActive(slippersOn);
            if (socks != null && socks.gameObject.activeSelf == slippersOn) socks.gameObject.SetActive(!slippersOn);
        }

        void OnDestroy()
        {
            if (floorSlippers != null) Destroy(floorSlippers);
            if (noOutfit != null) Destroy(noOutfit);
        }
    }
}
