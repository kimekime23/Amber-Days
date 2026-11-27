using System.Collections.Generic;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Cat
{
    /// <summary>
    /// 리깅 모델이 오기 전까지 쓰는 기본 도형 고양이(프로토타입 Cat 몸과 자세 P를 그대로 옮김).
    /// CatBrain의 상태를 읽어 자세만 잡음. 자식에 Animator가 있으면 CatBrain이 이걸 붙이지 않음.
    /// 자세 값은 프로토타입(three.js) 부호 그대로 두고, Y·Z축 회전만 적용할 때 뒤집음(x 반전 좌표계).
    /// </summary>
    [RequireComponent(typeof(CatBrain))]
    public class CatPlaceholderBody : MonoBehaviour
    {
        CatBrain brain;
        Transform root, body, head, eyes;
        Transform[] legs, tail;
        float ph, eyeS = 1f;

        // 프로토타입 Cat.P
        readonly Dictionary<string, float> P = new Dictionary<string, float>
        {
            { "by", 0.12f }, { "bp", 0f }, { "hx", 0.3f }, { "hy", 0.5f }, { "hz", 0f },
            { "l0", 0f }, { "l1", 0f }, { "l2", 0f }, { "l3", 0f },
            { "tuck", 0.25f }, { "tu", -0.2f }, { "tc", 0.45f }, { "tw", 0.08f }, { "eye", 0f },
        };
        readonly Dictionary<string, float> T = new Dictionary<string, float>();
        static readonly string[] Keys = { "by", "bp", "hx", "hy", "hz", "l0", "l1", "l2", "l3", "tuck", "tu", "tc", "tw", "eye" };

        void Start()
        {
            brain = GetComponent<CatBrain>();
            Build();
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
        }

        void Build()
        {
            var ginger = ProcMesh.Lit(new Color32(0xeb, 0x9a, 0x50, 0xff));
            var gingerD = ProcMesh.Lit(new Color32(0xc9, 0x73, 0x3a, 0xff));
            var cream = ProcMesh.Lit(new Color32(0xfd, 0xee, 0xdb, 0xff));
            var dark = ProcMesh.Lit(new Color32(0x3a, 0x2a, 0x20, 0xff), 0.6f);
            var pink = ProcMesh.Lit(new Color32(0xe8, 0x8a, 0x8a, 0xff));
            var olive = ProcMesh.Lit(new Color32(0x7a, 0x86, 0x45, 0xff));
            var brass = ProcMesh.Lit(new Color32(0xc8, 0x9a, 0x48, 0xff), 0.6f);

            root = new GameObject("PlaceholderBody").transform;
            root.SetParent(transform, false);
            body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localPosition = new Vector3(0f, 0.2f, 0f);

            var torso = ProcMesh.Primitive(PrimitiveType.Capsule, "Torso", body, Vector3.zero, new Vector3(0.22f, 0.23f, 0.22f), ginger);
            torso.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Belly", body, new Vector3(0f, -0.045f, 0f), new Vector3(0.19f, 0.133f, 0.323f), cream);

            head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = new Vector3(0f, 0.11f, 0.24f);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Skull", head, Vector3.zero, new Vector3(0.286f, 0.247f, 0.26f), ginger);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Muzzle", head, new Vector3(0f, -0.045f, 0.095f), new Vector3(0.154f, 0.088f, 0.099f), cream);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Nose", head, new Vector3(0f, -0.015f, 0.135f), Vector3.one * 0.036f, pink, false);
            eyes = new GameObject("Eyes").transform;
            eyes.SetParent(head, false);
            eyes.localPosition = new Vector3(0f, 0.02f, 0.108f);
            foreach (var s in new[] { -1f, 1f })
            {
                ProcMesh.Primitive(PrimitiveType.Sphere, "Eye", eyes, new Vector3(0.055f * s, 0f, 0f), new Vector3(0.044f, 0.057f, 0.022f), dark, false);
                var ear = ProcMesh.MeshObject("Ear", ProcMesh.Cone(0.05f, 0.1f, 4), ginger, head, true);
                ear.transform.localPosition = new Vector3(0.075f * s, 0.065f, -0.01f);
                ear.transform.localRotation = Quaternion.Euler(0f, 45f, -s * 20f);
            }
            var collar = ProcMesh.MeshObject("Collar", ProcMesh.Torus(0.085f, 0.016f, 16, 6), olive, head);
            collar.transform.localPosition = new Vector3(0f, -0.02f, -0.02f);
            collar.transform.localRotation = Quaternion.Euler(-17f, 0f, 0f);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Bell", head, new Vector3(0f, -0.09f, 0.05f), Vector3.one * 0.044f, brass, false);

            // 다리: 0 앞오른, 1 앞왼, 2 뒤오른, 3 뒤왼 (프로토타입 순서, x 반전)
            var legPos = new[] { new Vector2(-0.065f, 0.13f), new Vector2(0.065f, 0.13f), new Vector2(-0.065f, -0.13f), new Vector2(0.065f, -0.13f) };
            legs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var l = new GameObject("Leg" + i).transform;
                l.SetParent(body, false);
                l.localPosition = new Vector3(legPos[i].x, -0.03f, legPos[i].y);
                ProcMesh.Primitive(PrimitiveType.Cylinder, "Shin", l, new Vector3(0f, -0.075f, 0f), new Vector3(0.06f, 0.075f, 0.06f), ginger);
                ProcMesh.Primitive(PrimitiveType.Sphere, "Paw", l, new Vector3(0f, -0.155f, 0f), Vector3.one * 0.068f, cream);
                legs[i] = l;
            }

            tail = new Transform[6];
            var parent = body;
            for (int i = 0; i < 6; i++)
            {
                var g = new GameObject("TailSeg" + i).transform;
                g.SetParent(parent, false);
                g.localPosition = i == 0 ? new Vector3(0f, 0.05f, -0.21f) : new Vector3(0f, 0f, -0.065f);
                float r = 0.03f - i * 0.002f;
                ProcMesh.Primitive(PrimitiveType.Sphere, "Fur", g, new Vector3(0f, 0f, -0.035f), new Vector3(2f * r, 2f * r, 2.8f * r),
                    i == 5 ? cream : i % 2 == 1 ? gingerD : ginger);
                tail[i] = g;
                parent = g;
            }
        }

        void Defaults()
        {
            T["by"] = 0.2f; T["bp"] = 0f; T["hx"] = 0f; T["hy"] = 0f; T["hz"] = 0f;
            T["l0"] = 0f; T["l1"] = 0f; T["l2"] = 0f; T["l3"] = 0f;
            T["tuck"] = 1f; T["tu"] = 0.55f; T["tc"] = 0f; T["tw"] = 0.25f; T["eye"] = 1f;
        }

        void Sit()
        {
            T["by"] = 0.21f; T["bp"] = -0.55f; T["l0"] = T["l1"] = 0.55f; T["l2"] = T["l3"] = -1f;
            T["tuck"] = 1f; T["tu"] = -0.15f; T["tc"] = 0.25f; T["tw"] = 0.18f;
        }

        void Look()
        {
            // 프로토타입 부호(three yaw)로: Unity 머리 각의 반대
            T["hy"] = -brain.HeadYaw * Mathf.Deg2Rad;
            T["hx"] = -0.15f;
        }

        void LateUpdate()
        {
            if (body == null) return;
            float dt = Time.deltaTime, t = Time.time;
            Defaults();
            switch (brain.state)
            {
                case CatBrain.State.Idle:
                    Sit();
                    if (brain.LookingAtPlayer) Look();
                    else T["hy"] = Mathf.Sin(t * 0.7f) * 0.5f;
                    break;
                case CatBrain.State.Groom:
                    Sit();
                    T["l0"] = -1.3f; T["hx"] = 0.45f + Mathf.Sin(t * 7f) * 0.12f; T["hy"] = -0.2f; T["hz"] = 0.2f; T["eye"] = 0.15f;
                    break;
                case CatBrain.State.Sleep:
                    T["by"] = 0.12f + Mathf.Sin(t * 1.6f) * 0.006f; T["tuck"] = 0.22f;
                    T["l0"] = T["l1"] = -1.1f; T["l2"] = T["l3"] = 1f;
                    T["hx"] = 0.32f; T["hy"] = 0.55f; T["tu"] = -0.25f; T["tc"] = 0.48f; T["tw"] = 0.05f; T["eye"] = 0f;
                    break;
                case CatBrain.State.Jump:
                    T["by"] = 0.22f; T["bp"] = -0.25f; T["l0"] = T["l1"] = -0.9f; T["l2"] = T["l3"] = 0.9f; T["tu"] = 0.3f;
                    break;
                case CatBrain.State.Follow:
                    if (brain.Pose == CatBrain.PoseKind.Sit)
                    {
                        Sit();
                        Look();
                        T["tu"] = 0.9f; T["tw"] = 0.5f;
                    }
                    break;
                case CatBrain.State.Attend:
                    Sit();
                    Look();
                    break;
                case CatBrain.State.Petted:
                    Sit();
                    T["eye"] = 0.12f; T["hz"] = Mathf.Sin(t * 2.4f) * 0.25f; T["hx"] = -0.3f;
                    T["by"] += Mathf.Sin(t * 38f) * 0.003f; T["tu"] = 0.5f; T["tw"] = 0.12f; T["bp"] -= 0.08f;
                    break;
                case CatBrain.State.Eat:
                    T["by"] = 0.2f; T["bp"] = 0.18f; T["hx"] = 0.75f + Mathf.Abs(Mathf.Sin(t * 9f)) * 0.12f; T["tu"] = 0.8f; T["tw"] = 0.45f;
                    break;
            }
            if (brain.Moving)
            {
                ph += dt * brain.Speed * 11f;
                float s = Mathf.Sin(ph), k = Mathf.Clamp(brain.Speed, 0f, 1.4f);
                T["l0"] = s * 0.65f * k; T["l3"] = s * 0.65f * k; T["l1"] = -s * 0.65f * k; T["l2"] = -s * 0.65f * k;
                T["by"] = 0.2f + Mathf.Abs(Mathf.Cos(ph)) * 0.015f; T["tu"] = 0.7f; T["tw"] = 0.15f;
            }
            foreach (var key in Keys) P[key] = Anim.Damp(P[key], T[key], 8f, dt);

            const float R = Mathf.Rad2Deg;
            body.localPosition = new Vector3(0f, P["by"], 0f);
            body.localRotation = Quaternion.Euler(P["bp"] * R, 0f, 0f);
            head.localRotation = Quaternion.Euler(P["hx"] * R, -P["hy"] * R, -P["hz"] * R);
            for (int i = 0; i < 4; i++)
            {
                legs[i].localRotation = Quaternion.Euler(-P["l" + i] * R, 0f, 0f);
                legs[i].localScale = new Vector3(1f, P["tuck"], 1f);
            }
            for (int i = 0; i < tail.Length; i++)
            {
                float rx = i > 0 ? P["tu"] * 0.12f : P["tu"];
                float ry = Mathf.Sin(t * 2.2f - i * 0.6f) * P["tw"] + P["tc"] * (i > 0 ? 1f : 0.3f);
                tail[i].localRotation = Quaternion.Euler(rx * R, -ry * R, 0f);
            }
            float eT = P["eye"] < 0.5f ? 0.12f : Mathf.Sin(t * 0.9f) > 0.985f ? 0.1f : 1f;
            eyeS = Anim.Damp(eyeS, eT, 14f, dt);
            eyes.localScale = new Vector3(1f, eyeS, 1f);
        }
    }
}
