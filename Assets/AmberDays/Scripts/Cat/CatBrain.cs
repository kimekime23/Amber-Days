using System.Linq;
using AmberDays.Interaction;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Cat
{
    /// <summary>
    /// 고양이. 4단계에서는 상호작용에 필요한 상태(sleep, idle, attend, petted, eat)만 동작하고,
    /// 산책·잠자리 이동·점프·따라오기(wander, toSleep, groom, follow, jump)는 5단계에서 채움.
    /// 몸은 실행 중에 기본 도형으로 만드는 임시 모델(고양이 FBX가 오면 교체).
    /// </summary>
    public class CatBrain : MonoBehaviour
    {
        public enum State { Wander, ToSleep, Sleep, Idle, Groom, Follow, Attend, Petted, Eat, Jump }

        public TextAsset layoutJson;
        public State state = State.Sleep;
        public float Yaw;
        public float radius = 0.2f;

        public float Elevation => transform.position.y;
        public Vector3 Position => transform.position;
        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

        float timer;
        Transform body, head, tail;
        Transform[] tailSegs;
        GameObject treat;
        Vector3 treatScale;
        float purr;

        void Start()
        {
            BuildBody();
            if (layoutJson != null)
            {
                var L = SceneLayout.Parse(layoutJson.text);
                radius = L.cat.radius;
                var spot = FindObjectsByType<CatSleepSpot>(FindObjectsSortMode.None).FirstOrDefault(s => s.spotName == L.cat.startSpot);
                if (spot != null) transform.position = spot.transform.position;
                if (System.Enum.TryParse<State>(L.cat.startState, true, out var st)) state = st;
            }
            Yaw = 137f;
            timer = 16f;
            // 상호작용 지점(Interact_cat)을 고양이에 붙여 같이 다니게
            var ip = FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None).FirstOrDefault(i => i.targetName == "cat");
            if (ip != null)
            {
                ip.transform.SetParent(transform, false);
                ip.transform.localPosition = Vector3.zero;
                if (ip.GetComponent<CatInteractable>() == null) ip.gameObject.AddComponent<CatInteractable>().cat = this;
                else ip.GetComponent<CatInteractable>().cat = this;
            }
        }

        void BuildBody()
        {
            var ginger = ProcMesh.Lit(new Color32(0xeb, 0x9a, 0x50, 0xff));
            var gingerD = ProcMesh.Lit(new Color32(0xc9, 0x73, 0x3a, 0xff));
            var cream = ProcMesh.Lit(new Color32(0xfd, 0xee, 0xdb, 0xff));
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Torso", body, new Vector3(0f, 0.14f, 0f), new Vector3(0.18f, 0.16f, 0.34f), ginger);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Belly", body, new Vector3(0f, 0.11f, 0.04f), new Vector3(0.14f, 0.11f, 0.22f), cream);
            for (int i = 0; i < 4; i++)
                ProcMesh.Primitive(PrimitiveType.Capsule, "Leg", body, new Vector3(i % 2 == 0 ? -0.05f : 0.05f, 0.05f, i < 2 ? 0.1f : -0.1f), new Vector3(0.045f, 0.05f, 0.045f), ginger);
            head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = new Vector3(0f, 0.24f, 0.17f);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.16f, 0.14f, 0.14f), ginger);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Muzzle", head, new Vector3(0f, -0.025f, 0.06f), new Vector3(0.07f, 0.05f, 0.04f), cream);
            foreach (var sx in new[] { -1f, 1f })
            {
                var ear = ProcMesh.MeshObject("Ear", ProcMesh.Cone(0.03f, 0.06f, 4), gingerD, head, true);
                ear.transform.localPosition = new Vector3(sx * 0.05f, 0.05f, 0f);
                ear.transform.localRotation = Quaternion.Euler(0f, 0f, -sx * 15f);
                ProcMesh.Primitive(PrimitiveType.Sphere, "Eye", head, new Vector3(sx * 0.035f, 0.01f, 0.065f), new Vector3(0.022f, 0.026f, 0.01f), ProcMesh.Lit(new Color32(0x4a, 0x5a, 0x10, 0xff)), false);
            }
            tail = new GameObject("Tail").transform;
            tail.SetParent(body, false);
            tail.localPosition = new Vector3(0f, 0.17f, -0.16f);
            tailSegs = new Transform[6];
            var parent = tail;
            for (int i = 0; i < 6; i++)
            {
                var seg = new GameObject("TailSeg" + i).transform;
                seg.SetParent(parent, false);
                seg.localPosition = i == 0 ? Vector3.zero : new Vector3(0f, 0f, -0.04f);
                ProcMesh.Primitive(PrimitiveType.Sphere, "Fur", seg, Vector3.zero, Vector3.one * (0.045f - i * 0.003f), i == 5 ? gingerD : ginger);
                tailSegs[i] = seg;
                parent = seg;
            }
        }

        public void Set(State s, float t)
        {
            state = s;
            timer = t;
        }

        /// <summary>플레이어 상호작용 시작 시 앉아서 바라봄(자는 중이면 그대로).</summary>
        public void Attend(float t)
        {
            if (state == State.Sleep || state == State.Eat || state == State.Jump) return;
            Set(State.Attend, t);
        }

        public void StartEating(GameObject treatObj)
        {
            treat = treatObj;
            treatScale = treat != null ? treat.transform.localScale : Vector3.one;
            Set(State.Eat, 3.2f);
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            timer -= dt;
            var player = PlayerController.Instance;
            float curl = state == State.Sleep ? 1f : 0f;

            switch (state)
            {
                case State.Attend:
                case State.Idle:
                    if (player != null && (state == State.Attend || Vector3.Distance(player.Position, Position) < 4.5f))
                        Yaw = Anim.AngDamp(Yaw, Anim.YawTo(Position, player.Position), 5f, dt);
                    if (timer < 0f) Set(State.Idle, Random.Range(3f, 6f));
                    break;
                case State.Petted:
                    purr = Mathf.Sin(t * 40f) * 0.004f;
                    if (timer < 0f) Set(State.Idle, Random.Range(3f, 5f));
                    break;
                case State.Eat:
                    if (treat != null)
                    {
                        Yaw = Anim.AngDamp(Yaw, Anim.YawTo(Position, treat.transform.position), 6f, dt);
                        treat.transform.localScale = treatScale * Mathf.Clamp01(timer / 3.2f);
                    }
                    if (timer < 0f)
                    {
                        if (treat != null) Destroy(treat);
                        treat = null;
                        Vfx.Heart(Position + Vector3.up * 0.5f);
                        Set(State.Idle, 4f);
                    }
                    break;
                case State.Sleep:
                    if (timer < 0f) timer = 16f; // 5단계: 잠이 끝나면 산책
                    break;
            }
            if (state != State.Petted) purr = 0f;

            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
            // 자세: 잘 때 몸을 웅크리고 꼬리를 감음, 쓰다듬으면 고개를 기울이고 골골
            body.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.72f, curl) + Mathf.Sin(t * 1.4f) * 0.01f * curl, 1f);
            body.localPosition = new Vector3(0f, purr, 0f);
            head.localRotation = state == State.Petted ? Quaternion.Euler(10f, 0f, 18f) : state == State.Sleep ? Quaternion.Euler(25f, 30f, 0f) : Quaternion.identity;
            for (int i = 0; i < tailSegs.Length; i++)
            {
                float wag = state == State.Sleep ? 0f : Mathf.Sin(t * 2f + i * 0.6f) * 8f;
                tailSegs[i].localRotation = Quaternion.Euler(state == State.Sleep ? 0f : -18f, curl * 28f + wag, 0f);
            }
        }
    }
}
