using System.Collections.Generic;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmberDays
{
    /// <summary>
    /// 소리 전체(Resources/Audio, 원본·가공은 Sound/ 와 Tools/SoundCheck). 게임 시작 때 스스로 생기고 씬을 옮겨도 남음(씬 수정 없음).
    /// - 배경음악: 오두막 = bgm_cottage(밤이 깊으면 bgm_night), 호숫가 = bgm_lake. 바뀔 때 3초 동안 서로 섞임
    /// - 환경음 루프: 벽난로(불이 켜져 있을 때, 가까울수록 크게), 바람(오두막 마당·방 안은 작게), 호숫가 물소리
    /// - 효과음: GameAudio.Play("sfx_이름") — 같은 이름의 _1, _2…가 있으면 그중 하나(발소리). 음높이 살짝 흔들어 반복감 줄임
    /// - 발소리: 걷기·달리기 클립의 OnFootstep 이벤트(CharacterSockets.Footstep) → 방 안은 나무, 밖은 풀
    /// - 음량: 음악·효과음 따로(PlayerPrefs). 테마 창의 "소리" 줄에서 바꿈
    /// 소리를 2D로 냄: 카메라가 60 m 떨어진 직교 카메라라 3D 거리 감쇠가 맞지 않음(거리는 플레이어 기준으로 직접 계산).
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        const string MusicPref = "AmberDays.MusicVolume", SfxPref = "AmberDays.SfxVolume";
        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat(MusicPref, 0.6f);
            set { PlayerPrefs.SetFloat(MusicPref, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }
        public static float SfxVolume
        {
            get => PlayerPrefs.GetFloat(SfxPref, 0.8f);
            set { PlayerPrefs.SetFloat(SfxPref, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        const float MusicFade = 3f;
        static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();

        AudioSource musicA, musicB;      // 지금 곡 / 사라지는 곡
        float musicK = 1f;               // musicA 섞임 비율(0→1)
        string musicName;
        readonly AudioSource[] voices = new AudioSource[10];
        int nextVoice;
        readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
        CharacterSockets hooked;
        FirePlace fire;
        string scene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("[GameAudio]");
            DontDestroyOnLoad(go);
            go.AddComponent<GameAudio>();
        }

        void Awake()
        {
            Instance = this;
            musicA = NewSource("MusicA", true);
            musicB = NewSource("MusicB", true);
            for (int i = 0; i < voices.Length; i++) voices[i] = NewSource("Sfx" + i, false);
        }

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        /// <summary>Resources/Audio/name(또는 name_1, name_2…) 클립들.</summary>
        static AudioClip[] Clips(string name)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            var list = new List<AudioClip>();
            var one = Resources.Load<AudioClip>("Audio/" + name);
            if (one != null) list.Add(one);
            for (int i = 1; i < 10; i++)
            {
                var v = Resources.Load<AudioClip>($"Audio/{name}_{i}");
                if (v == null) break;
                list.Add(v);
            }
            c = list.ToArray();
            clips[name] = c;
            return c;
        }

        /// <summary>효과음 한 번. volume은 효과음 음량에 곱함.</summary>
        public static void Play(string name, float volume = 1f, float pitchJitter = 0.04f)
        {
            if (Instance == null) return;
            var c = Clips(name);
            if (c.Length == 0) return;
            var s = Instance.voices[Instance.nextVoice];
            Instance.nextVoice = (Instance.nextVoice + 1) % Instance.voices.Length;
            s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            s.PlayOneShot(c[Random.Range(0, c.Length)], volume * SfxVolume);
        }

        // ------------------------------------------------------------ 진행

        void Update()
        {
            float dt = Time.deltaTime;   // 게임 시간 기준(게임은 timeScale을 안 바꿈; 오프라인 녹화 Time.captureFramerate와도 맞음)
            var active = SceneManager.GetActiveScene().name;
            if (active != scene)
            {
                scene = active;
                fire = null;
                hooked = null;
            }
            UpdateMusic(dt);
            UpdateLoops(dt);
            HookFootsteps();
        }

        string WantedMusic()
        {
            if (scene == SceneTravel.LakeScene) return "bgm_lake";
            var tod = TimeOfDay.Instance;
            // 밤이 깊으면 자장가(경계에서 왔다 갔다 하지 않게 켜고 끄는 값을 다르게)
            bool night = tod != null && (musicName == "bgm_night" ? tod.Night > 0.45f : tod.Night > 0.65f);
            return night ? "bgm_night" : "bgm_cottage";
        }

        void UpdateMusic(float dt)
        {
            var want = WantedMusic();
            if (want != musicName)
            {
                var c = Clips(want);
                if (c.Length > 0)
                {
                    // 지금 곡을 B로 넘겨 사라지게 하고 새 곡을 A에서 키움
                    (musicA, musicB) = (musicB, musicA);
                    musicA.clip = c[0];
                    musicA.time = 0f;
                    musicA.Play();
                    musicK = 0f;
                }
                musicName = want;
            }
            musicK = Mathf.MoveTowards(musicK, 1f, dt / MusicFade);
            float v = MusicVolume;
            musicA.volume = v * Mathf.Sqrt(musicK);
            musicB.volume = v * Mathf.Sqrt(1f - musicK);
            if (musicK >= 1f && musicB.isPlaying) musicB.Stop();
        }

        void SetLoop(string name, float target, float dt)
        {
            if (!loops.TryGetValue(name, out var s))
            {
                var c = Clips(name);
                if (c.Length == 0) return;
                s = NewSource("Loop_" + name, true);
                s.clip = c[0];
                s.volume = 0f;
                loops[name] = s;
            }
            target *= SfxVolume;
            s.volume = Mathf.MoveTowards(s.volume, target, dt * 0.8f);
            if (s.volume > 0.001f && !s.isPlaying) { s.time = Random.Range(0f, s.clip.length); s.Play(); }
            else if (s.volume <= 0.001f && s.isPlaying) s.Stop();
        }

        void UpdateLoops(float dt)
        {
            var p = PlayerController.Instance;
            bool lake = scene == SceneTravel.LakeScene;
            // 벽난로: 불이 켜져 있으면 가까울수록 크게(4 m 밖은 작게 깔림)
            float fireV = 0f;
            if (!lake)
            {
                if (fire == null) fire = FindFirstObjectByType<FirePlace>();
                if (fire != null && fire.lit && p != null)
                {
                    float d = Vector3.Distance(p.Position, fire.Position);
                    fireV = Mathf.Lerp(0.9f, 0.25f, Mathf.InverseLerp(1f, 5f, d));
                }
            }
            SetLoop("amb_fire", fireV, dt);
            // 바람: 오두막 마당이면 또렷하게, 방 안은 아주 작게
            bool outside = p != null && !CollisionWorld.Bounds.Contains(new Vector2(p.Position.x, p.Position.z));
            SetLoop("amb_wind", lake ? 0.2f : outside ? 0.55f : 0.12f, dt);
            SetLoop("amb_lake", lake ? 0.6f : 0f, dt);
        }

        void HookFootsteps()
        {
            var p = PlayerController.Instance;
            var s = p != null ? p.sockets : null;
            if (s == null || s == hooked) return;
            if (hooked != null) hooked.Footstep -= OnFootstep;
            s.Footstep += OnFootstep;
            hooked = s;
        }

        void OnFootstep(string foot)
        {
            var p = PlayerController.Instance;
            if (p == null || p.Seat != null) return;
            bool wood = scene != SceneTravel.LakeScene && CollisionWorld.Bounds.Contains(new Vector2(p.Position.x, p.Position.z));
            Play(wood ? "sfx_step_wood" : "sfx_step_grass", 0.45f, 0.08f);
        }

        void OnDestroy()
        {
            if (hooked != null) hooked.Footstep -= OnFootstep;
            if (Instance == this) Instance = null;
        }
    }
}
