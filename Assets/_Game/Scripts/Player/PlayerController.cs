using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoneDash
{
    /// <summary>
    /// The knight. Moves with the on-screen joystick (or WASD/arrows in the editor),
    /// dashes with the DASH button (or Space). A dash smashes skeletons and gives
    /// a short moment of invulnerability. Touching a skeleton without dashing costs a heart.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Movement")]
        public float moveSpeed = 7f;
        public float acceleration = 45f;
        public float turnSpeed = 900f;

        [Header("Dash")]
        public float dashSpeed = 21f;
        public float dashDuration = 0.24f;
        public float dashCooldown = 0.9f;

        [Header("Damage")]
        public float invulnerableTime = 1.4f;
        public float knockbackSpeed = 9f;

        [Header("Rage power-up (star)")]
        public float rageSpeedMultiplier = 1.35f;

        [Header("References")]
        public Animator animator;
        public TrailRenderer dashTrail;
        public ParticleSystem dashBurst;
        public ParticleSystem rageAura;
        public GameObject hitFxPrefab;
        [Tooltip("Renderers that blink while invulnerable after a hit.")]
        public Renderer[] blinkRenderers;

        [Header("Weapon (forged at the campus Armory)")]
        [Tooltip("Hand bone that holds the weapon.")]
        public Transform weaponSlot;
        [Tooltip("One prefab per weapon level: [0] = level 1.")]
        public GameObject[] weaponPrefabs;

        public bool IsDashing => dashTimer > 0f;
        public bool IsRaging => rageTimer > 0f;
        /// <summary>True when skeletons that touch us get smashed instead of hurting us.</summary>
        public bool SmashesOnContact => IsDashing || IsRaging;
        public bool IsInvulnerable => invulnTimer > 0f || SmashesOnContact || dead;
        public bool IsDead => dead;
        /// <summary>0 = just dashed, 1 = dash ready. Used by the dash button's cooldown ring.</summary>
        public float DashReady01 => dashCooldown <= 0f ? 1f : 1f - Mathf.Clamp01(dashCooldownTimer / dashCooldown);

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int DashHash = Animator.StringToHash("Dash");
        static readonly int HitHash = Animator.StringToHash("Hit");
        static readonly int DeadHash = Animator.StringToHash("Dead");
        static readonly int CheerHash = Animator.StringToHash("Cheer");

        Rigidbody rb;
        Vector3 moveDir;          // desired direction in world space (length 0..1)
        Vector3 dashDir;
        Vector3 knockback;
        float dashTimer, dashCooldownTimer, invulnTimer, rageTimer;
        bool dead;
        Transform cam;

        void Awake()
        {
            Instance = this;
            rb = GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (dashTrail != null) dashTrail.emitting = false;
            ApplyWeapon();
        }

        /// <summary>
        /// Reads the weapon level from the campus save: sets dash stats and swaps the model in the hand.
        /// Called on spawn and again by the campus Armory right after forging.
        /// </summary>
        public void ApplyWeapon()
        {
            int level = Economy.WeaponLevel;
            var w = Balance.Weapon(level);
            dashCooldown = w.cooldown;
            dashSpeed = w.dashSpeed;
            dashDuration = w.dashDuration;

            if (weaponSlot == null || weaponPrefabs == null || weaponPrefabs.Length == 0) return;
            var prefab = weaponPrefabs[Mathf.Clamp(level - 1, 0, weaponPrefabs.Length - 1)];
            if (prefab == null) return;
            for (int i = weaponSlot.childCount - 1; i >= 0; i--)
            {
                var old = weaponSlot.GetChild(i);
                old.SetParent(null, false); // detach first so it is not found below
                Destroy(old.gameObject);
            }
            var weapon = Instantiate(prefab, weaponSlot, false);
            weapon.name = prefab.name;
            foreach (var t in weapon.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            blinkRenderers = GetComponentsInChildren<Renderer>(true)
                .Where(r => r is SkinnedMeshRenderer || r is MeshRenderer)
                .ToArray();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (Camera.main != null) cam = Camera.main.transform;
            if (GameManager.Instance != null) GameManager.Instance.StateChanged += OnStateChanged;
        }

        void OnStateChanged(GameState s)
        {
            if (s == GameState.GameOver && GameManager.Instance.Won && !dead)
                animator.SetTrigger(CheerHash);
        }

        /// <summary>In the arena the round must be running; in the campus (no GameManager) the knight can always walk.</summary>
        bool CanAct => !dead && (GameManager.Instance == null || GameManager.Instance.IsPlaying);

        void Update()
        {
            if (!CanAct)
            {
                moveDir = Vector3.zero;
                animator.SetFloat(SpeedHash, 0f, 0.1f, Time.deltaTime);
                StopTrailIfDone();
                return;
            }

            ReadInput();
            TickTimers(Time.deltaTime);

            Vector3 v = rb.linearVelocity; v.y = 0f;
            animator.SetFloat(SpeedHash, Mathf.Clamp01(v.magnitude / moveSpeed), 0.08f, Time.deltaTime);

            // blink while invulnerable after a hit
            bool visible = invulnTimer <= 0f || IsRaging || Mathf.Repeat(invulnTimer * 12f, 1f) > 0.35f;
            foreach (var r in blinkRenderers) if (r != null) r.enabled = visible;
        }

        /// <summary>Set by the DemoBot / automated tests to drive the knight without touch input.</summary>
        public static Vector2? BotInput { get; set; }
        /// <summary>Stick/keys input of this frame (-1..1), before it is turned to match the camera.</summary>
        public Vector2 MoveInput { get; private set; }

        void ReadInput()
        {
            Vector2 input = VirtualJoystick.Value;
            if (BotInput.HasValue) input = BotInput.Value;

            // Keyboard + gamepad fallback, so the game is testable in the Editor.
            var kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 k = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1f;
                if (k.sqrMagnitude > 0f) input = k.normalized;
                if (kb.spaceKey.wasPressedThisFrame) TryDash();
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 s = pad.leftStick.ReadValue();
                if (s.sqrMagnitude > 0.04f) input = s;
                if (pad.buttonSouth.wasPressedThisFrame) TryDash();
            }

            MoveInput = input;
            // Make "up" on the stick mean "up the screen": rotate input by the camera's yaw.
            float yaw = cam != null ? cam.eulerAngles.y : 45f;
            moveDir = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();
        }

        void TickTimers(float dt)
        {
            if (dashTimer > 0f) { dashTimer -= dt; if (dashTimer <= 0f) StopTrailIfDone(); }
            if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;
            if (invulnTimer > 0f) invulnTimer -= dt;
            if (rageTimer > 0f)
            {
                rageTimer -= dt;
                if (rageTimer <= 0f)
                {
                    if (rageAura != null) rageAura.Stop();
                    StopTrailIfDone();
                }
            }
        }

        void FixedUpdate()
        {
            Vector3 v = rb.linearVelocity;
            if (!CanAct)
            {
                rb.linearVelocity = new Vector3(0f, v.y, 0f);
                return;
            }

            Vector3 horizontal;
            if (IsDashing)
            {
                horizontal = dashDir * dashSpeed;
            }
            else
            {
                float speed = moveSpeed * (IsRaging ? rageSpeedMultiplier : 1f);
                Vector3 current = new Vector3(v.x, 0f, v.z) - knockback;
                Vector3 target = moveDir * speed;
                horizontal = Vector3.MoveTowards(current, target, acceleration * Time.fixedDeltaTime) + knockback;
                knockback = Vector3.MoveTowards(knockback, Vector3.zero, 30f * Time.fixedDeltaTime);
            }
            rb.linearVelocity = new Vector3(horizontal.x, v.y, horizontal.z);

            Vector3 face = IsDashing ? dashDir : moveDir;
            if (face.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(face, Vector3.up);
                rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, look, turnSpeed * Time.fixedDeltaTime));
            }
        }

        /// <summary>Called by the DASH button, Space key or gamepad A.</summary>
        public void TryDash()
        {
            if (!CanAct || dashCooldownTimer > 0f) return;
            dashDir = moveDir.sqrMagnitude > 0.01f ? moveDir.normalized : transform.forward;
            dashDir.y = 0f;
            dashTimer = dashDuration;
            dashCooldownTimer = dashCooldown;
            knockback = Vector3.zero;
            animator.SetTrigger(DashHash);
            if (dashTrail != null) dashTrail.emitting = true;
            if (dashBurst != null) dashBurst.Play();
            AudioManager.Play(Sfx.Dash);
        }

        void StopTrailIfDone()
        {
            if (dashTrail != null && !IsDashing && !IsRaging) dashTrail.emitting = false;
        }

        /// <summary>Little victory jump (campus upgrades, new weapon).</summary>
        public void Cheer()
        {
            if (!dead && animator != null) animator.SetTrigger(CheerHash);
        }

        /// <summary>Star pickup: a few seconds of speed + smash-on-touch.</summary>
        public void StartRage(float seconds)
        {
            rageTimer = Mathf.Max(rageTimer, seconds);
            if (rageAura != null) rageAura.Play();
            if (dashTrail != null) dashTrail.emitting = true;
        }

        /// <summary>A skeleton touched us. Returns true if we actually took damage.</summary>
        public bool TakeHit(Vector3 fromPosition)
        {
            if (IsInvulnerable || !CanAct) return false;

            invulnTimer = invulnerableTime;
            Vector3 away = transform.position - fromPosition; away.y = 0f;
            knockback = (away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward) * knockbackSpeed;

            if (GameManager.Instance == null) return false; // nothing can hurt the knight in the campus
            int heartsLeft = GameManager.Instance.LoseHeart();
            AudioManager.Play(Sfx.PlayerHit);
            if (hitFxPrefab != null) Instantiate(hitFxPrefab, transform.position + Vector3.up * 1.2f, Quaternion.identity);
            if (IsoCameraFollow.Instance != null) IsoCameraFollow.Instance.Shake(0.45f, 0.3f);
            Haptics.Buzz();

            if (heartsLeft <= 0) Die();
            else animator.SetTrigger(HitHash);
            return true;
        }

        void Die()
        {
            dead = true;
            animator.SetBool(DeadHash, true);
            foreach (var r in blinkRenderers) if (r != null) r.enabled = true;
            if (rageAura != null) rageAura.Stop();
            if (dashTrail != null) dashTrail.emitting = false;
            // give the death animation a moment before showing the results panel
            Invoke(nameof(EndAfterDeath), 1.6f);
        }

        void EndAfterDeath()
        {
            if (GameManager.Instance != null) GameManager.Instance.EndRound(false);
        }

        void OnTriggerEnter(Collider other)
        {
            var pickup = other.GetComponentInParent<Pickup>();
            if (pickup != null && CanAct) pickup.Collect(this);
        }
    }

    /// <summary>Tiny wrapper so vibration only happens on phones.</summary>
    public static class Haptics
    {
        public static void Buzz()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (!AudioManager.Muted) Handheld.Vibrate();
#endif
        }
    }
}
