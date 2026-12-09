using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrappleStrike
{
    /// <summary>
    /// Modo espectador com ghost: câmera livre, sem colisão nem gravidade, para explorar qualquer mapa.
    /// Fica fora da rede (carrega a cena direto) e volta ao menu pelo Esc.
    /// </summary>
    public class Spectator : MonoBehaviour
    {
        // ------------------------------------------------------------------ ajustes
        /// <summary>Velocidade inicial (m/s).</summary>
        public const float StartSpeed = 15f;
        /// <summary>Cada passo da roda do mouse multiplica a velocidade base por este valor.</summary>
        public const float WheelStep = 1.25f;
        /// <summary>Segurando Shift, a velocidade dobra a cada este tanto de segundos, sem limite.</summary>
        public const float BoostDoubling = 0.6f;
        /// <summary>Segurando Alt, a velocidade é multiplicada por isto (movimento fino).</summary>
        public const float SlowFactor = 0.2f;
        /// <summary>Rotação de Q/E (graus por segundo).</summary>
        public const float RollSpeed = 90f;
        /// <summary>Teto só para o número não estourar (m/s). Na prática não há limite.</summary>
        public const float MaxSpeed = 1e9f;

        /// <summary>Simulated input for AutoTest (null = keyboard and mouse).</summary>
        public struct TestFrame { public Vector3 move; public bool boost, slow; public float wheel, yaw, pitch, roll; }
        public static TestFrame? TestInput;

        public static bool Active { get; private set; }
        public static bool Paused;
        public static Spectator Instance { get; private set; }
        public static string MapName { get; private set; } = "";
        static string pendingScene;

        public float BaseSpeed { get; private set; } = StartSpeed;
        public float CurrentSpeed { get; private set; }
        public float BoostSeconds { get; private set; }
        public bool Inertia { get; private set; }
        public bool HudVisible { get; private set; } = true;
        public bool TimeFrozen => Time.timeScale == 0f;
        public string LastView { get; private set; } = "";

        Camera cam;
        Vector3 velocity;
        Vector3 up = Vector3.up; // "my up": yaw turns around it, Q/E rolls it
        Vector3 startPos;
        Quaternion startRot;
        float baseFov;

        // ======================= entering / leaving =======================

        /// <summary>Loads a map scene with no network and puts the ghost camera in it.</summary>
        public static void Begin(string scene, string displayName)
        {
            pendingScene = scene;
            MapName = displayName;
            Active = true;
            Paused = false;
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(scene);
        }

        static void OnLoaded(Scene s, LoadSceneMode mode)
        {
            if (s.name != pendingScene) return;
            SceneManager.sceneLoaded -= OnLoaded;
            var cam = Camera.main;
            if (cam == null) { var any = Object.FindAnyObjectByType<Camera>(); cam = any; }
            if (cam == null) { Debug.LogError("[GrappleStrike] Spectator: no camera in " + s.name); Exit(); return; }
            var orbit = cam.GetComponent<MenuCamera>();
            if (orbit != null) orbit.enabled = false;
            cam.gameObject.AddComponent<Spectator>();
        }

        public static void Exit()
        {
            Active = false;
            Paused = false;
            Time.timeScale = 1f;
            Instance = null;
            SceneManager.LoadScene(MapInfo.MenuScene);
        }

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50000f;
            baseFov = cam.fieldOfView = GameSettings.VerticalFov();
            var map = LapsoTemporalMap.Instance;
            if (map != null && map.Views.Count > 0) GoTo(map.Views.Count - 1);
            startPos = transform.position;
            startRot = transform.rotation;
            up = transform.up;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        // ======================= flying =======================

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && TestInput == null) Paused = !Paused;
            if (Paused) return;
            float dt = Time.unscaledDeltaTime; // keeps flying with time frozen
            var test = TestInput;

            // look: mouse turns around "my up" and my right; Q/E roll changes what "up" is
            float sens = GameSettings.Sensitivity * 0.22f;
            float yaw = test?.yaw ?? Input.GetAxisRaw("Mouse X") * sens;
            float pitch = test?.pitch ?? Input.GetAxisRaw("Mouse Y") * sens;
            float roll = test?.roll ?? ((Input.GetKey(KeyCode.Q) ? 1f : 0f) - (Input.GetKey(KeyCode.E) ? 1f : 0f));
            Quaternion rot = transform.rotation;
            if (roll != 0f)
            {
                var r = Quaternion.AngleAxis(roll * RollSpeed * dt, rot * Vector3.forward);
                rot = r * rot;
                up = r * up;
            }
            rot = Quaternion.AngleAxis(yaw, up) * rot;
            Vector3 fwd = rot * Vector3.forward;
            float angle = Vector3.Angle(fwd, up); // keep away from looking straight along "up" so the view never flips
            float newAngle = Mathf.Clamp(angle - pitch, 1f, 179f);
            rot = Quaternion.AngleAxis(newAngle - angle, rot * Vector3.right) * rot; // negative = nose up
            rot = Quaternion.LookRotation(rot * Vector3.forward, up);
            transform.rotation = rot;

            if (test == null)
            {
                if (Input.GetKeyDown(KeyCode.R)) { up = Vector3.up; transform.rotation = Quaternion.LookRotation(Flat(transform.forward), up); }
                if (Input.GetKeyDown(KeyCode.F)) HudVisible = !HudVisible;
                if (Input.GetKeyDown(KeyCode.G)) Inertia = !Inertia;
                if (Input.GetKeyDown(KeyCode.T)) Time.timeScale = TimeFrozen ? 1f : 0f;
                if (Input.GetKeyDown(KeyCode.N) && LapsoTemporalMap.Instance != null) { LapsoTemporalMap.Instance.Rebuild(Random.Range(1, int.MaxValue)); LastView = "Novo sorteio"; }
                if (Input.GetKeyDown(KeyCode.Backspace)) { transform.SetPositionAndRotation(startPos, startRot); up = transform.up; velocity = Vector3.zero; LastView = "Início"; }
                var map = LapsoTemporalMap.Instance;
                for (int i = 0; i < 4; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) && map != null && i < map.Views.Count) GoTo(i);
            }

            // speed: the wheel sets the base, Shift keeps doubling it while held
            float wheel = test?.wheel ?? Input.mouseScrollDelta.y;
            if (wheel != 0f) BaseSpeed = Mathf.Clamp(BaseSpeed * Mathf.Pow(WheelStep, wheel), 0.5f, MaxSpeed);
            bool boost = test?.boost ?? (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            bool slow = test?.slow ?? (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
            BoostSeconds = boost ? BoostSeconds + dt : 0f;
            float speed = BaseSpeed * Mathf.Pow(2f, BoostSeconds / BoostDoubling) * (slow ? SlowFactor : 1f);
            speed = Mathf.Min(speed, MaxSpeed);

            Vector3 wish = test?.move ?? new Vector3(
                (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f),
                (Input.GetKey(KeyCode.Space) ? 1f : 0f) - ((!NetBootstrap.IsBrowser && Input.GetKey(KeyCode.LeftControl)) || Input.GetKey(KeyCode.C) ? 1f : 0f),
                (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            Vector3 dir = rot * Vector3.ClampMagnitude(wish, 1f);
            if (Inertia) velocity += dir * (speed * 2f * dt); // space drift: keeps going until you push the other way
            else velocity = Vector3.Lerp(velocity, dir * speed, 1f - Mathf.Exp(-10f * dt));
            if (velocity.magnitude > MaxSpeed) velocity = velocity.normalized * MaxSpeed;
            transform.position += velocity * dt; // ghost: no collision, passes through everything
            CurrentSpeed = velocity.magnitude;

            bool zoom = test == null && Input.GetKey(KeyCode.Z);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, zoom ? baseFov * 0.3f : baseFov, 1f - Mathf.Exp(-12f * dt));
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        public void GoTo(int index)
        {
            if (index < 0) { up = transform.up; velocity = Vector3.zero; return; } // keep the current pose (AutoTest)
            var map = LapsoTemporalMap.Instance;
            if (map == null || index >= map.Views.Count) return;
            var v = map.Views[index];
            transform.SetPositionAndRotation(v.pos, v.rot);
            up = v.rot * Vector3.up;
            velocity = Vector3.zero;
            LastView = v.name;
        }

        /// <summary>Which level of the Lapso Temporal map is nearest (for the HUD).</summary>
        public string NearestLevel()
        {
            if (LapsoTemporalMap.Instance == null) return "";
            float y = transform.position.y;
            int l = y > LapsoLayout.LevelGap * 0.5f ? 1 : y < -LapsoLayout.LevelGap * 0.5f ? -1 : 0;
            return LapsoLayout.LevelName(l);
        }
    }
}
