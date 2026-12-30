using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ForestAnimalSquad
{
    /// <summary>
    /// 배틀그라운드 PC 기본 키를 따른다.
    /// 프레임마다 읽은 입력을 모아 두었다가 틱마다 PlayerCommand 로 넘긴다.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        const float MaxPitch = 80f;
        const float MaxFreeLookYaw = 160f;

        [Tooltip("마우스 1 카운트당 도")]
        [SerializeField] float sensitivity = 0.08f;
        [SerializeField, Range(0.1f, 1f)] float shoulderAimSensitivityScale = 0.75f;
        [SerializeField, Range(0.1f, 1f)] float sightSensitivityScale = 0.5f;
        [Tooltip("우클릭을 이 시간 안에 떼면 1인칭 조준 전환으로 본다")]
        [SerializeField] float sightTapTime = 0.2f;

        PlayerButtons pressed; // 아직 틱에 전달되지 않은 눌림
        PlayerButtons held;
        Vector2 move;
        float lean;
        float yaw;
        float pitch;
        Vector2 freeLook;
        bool freeLooking;
        bool sight;
        bool autoRun;
        float aimStartTime;
        bool aimStartedInSight;
        int ammoSlot;

        public Quaternion ViewRotation => Quaternion.Euler(Mathf.Clamp(pitch + freeLook.y, -MaxPitch, MaxPitch), yaw + freeLook.x, 0f);
        public float ViewYaw => yaw + freeLook.x;
        public bool IsShoulderAiming => (held & PlayerButtons.Aim) != 0;
        public bool IsFreeLooking => freeLooking;

        void Start()
        {
            yaw = transform.eulerAngles.y;
            SetCursorLocked(true);
        }

        void OnDisable() => SetCursorLocked(false);

        /// <summary>프레임마다 한 번 부른다.</summary>
        public void Sample(float deltaTime)
        {
            RawInput input = ReadDevices();

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (input.FireDown)
                    SetCursorLocked(true);
                ClearHeldInput();
                return;
            }
            if (input.ReleaseCursor)
            {
                SetCursorLocked(false);
                ClearHeldInput();
                return;
            }

            SampleMove(input);
            SampleAim(input);
            SampleLook(input, deltaTime);

            lean = (input.LeanRight ? 1f : 0f) - (input.LeanLeft ? 1f : 0f);
            if (input.AmmoSlot >= 0)
                ammoSlot = input.AmmoSlot;

            Press(input.JumpDown, PlayerButtons.JumpPressed);
            Press(input.CrouchDown, PlayerButtons.CrouchPressed);
            Press(input.ProneDown, PlayerButtons.PronePressed);
            Press(input.ReloadDown, PlayerButtons.ReloadPressed);
            Press(input.FireDown, PlayerButtons.FirePressed);
        }

        /// <summary>틱마다 한 번 부른다. 눌림은 한 번만 전달된다.</summary>
        public PlayerCommand ConsumeCommand()
        {
            var command = new PlayerCommand
            {
                Move = move,
                Lean = lean,
                Yaw = yaw,
                Pitch = pitch,
                Buttons = held | pressed,
                AmmoSlot = ammoSlot,
            };
            pressed = PlayerButtons.None;
            return command;
        }

        public void AddRecoil(float degrees) => pitch = Mathf.Max(-MaxPitch, pitch - degrees);

        void SampleMove(in RawInput input)
        {
            move = new Vector2((input.Right ? 1f : 0f) - (input.Left ? 1f : 0f), (input.Forward ? 1f : 0f) - (input.Back ? 1f : 0f));
            if (input.AutoRunDown)
                autoRun = !autoRun;
            if (input.Forward || input.Back)
                autoRun = false;
            if (autoRun)
                move.y = 1f;
            move = Vector2.ClampMagnitude(move, 1f);

            held = PlayerButtons.None;
            if (input.Sprint) held |= PlayerButtons.Sprint;
            if (input.Walk) held |= PlayerButtons.Walk;
            if (input.Fire) held |= PlayerButtons.Fire;
        }

        void SampleAim(in RawInput input)
        {
            if (input.AimDown)
            {
                aimStartTime = Time.unscaledTime;
                aimStartedInSight = sight;
                sight = false;
            }
            if (input.AimUp && !aimStartedInSight && Time.unscaledTime - aimStartTime <= sightTapTime)
                sight = true;
            if (input.Sprint && input.Forward && !input.Aim)
                sight = false; // 질주를 누르면 1인칭 조준이 풀린다.

            if (sight) held |= PlayerButtons.Sight;
            else if (input.Aim) held |= PlayerButtons.Aim;
        }

        void SampleLook(in RawInput input, float deltaTime)
        {
            float scale = sight ? sightSensitivityScale : IsShoulderAiming ? shoulderAimSensitivityScale : 1f;
            Vector2 delta = input.Look * (sensitivity * scale);

            freeLooking = input.FreeLook && !sight && !IsShoulderAiming;
            if (freeLooking)
            {
                freeLook.x = Mathf.Clamp(freeLook.x + delta.x, -MaxFreeLookYaw, MaxFreeLookYaw);
                freeLook.y = Mathf.Clamp(freeLook.y - delta.y, -MaxPitch - pitch, MaxPitch - pitch);
                return;
            }

            // Alt 를 떼면 원래 조준 방향으로 빠르게 돌아온다.
            freeLook = Vector2.Lerp(freeLook, Vector2.zero, 1f - Mathf.Exp(-18f * deltaTime));
            if (freeLook.sqrMagnitude < 0.0001f)
                freeLook = Vector2.zero;
            yaw = Mathf.Repeat(yaw + delta.x, 360f);
            pitch = Mathf.Clamp(pitch - delta.y, -MaxPitch, MaxPitch);
        }

        void Press(bool down, PlayerButtons button)
        {
            if (down)
                pressed |= button;
        }

        void ClearHeldInput()
        {
            held = pressed = PlayerButtons.None;
            move = Vector2.zero;
            lean = 0f;
            autoRun = false;
            freeLooking = false;
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        struct RawInput
        {
            public bool Forward, Back, Left, Right, LeanLeft, LeanRight, Sprint, Walk, FreeLook;
            public bool Fire, FireDown, Aim, AimDown, AimUp;
            public bool JumpDown, CrouchDown, ProneDown, ReloadDown, AutoRunDown, ReleaseCursor;
            public Vector2 Look; // 마우스 카운트
            public int AmmoSlot; // 누르지 않았으면 -1
        }

#if ENABLE_INPUT_SYSTEM
        static RawInput ReadDevices()
        {
            var input = new RawInput { AmmoSlot = -1 };
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard != null)
            {
                input.Forward = keyboard.wKey.isPressed;
                input.Back = keyboard.sKey.isPressed;
                input.Left = keyboard.aKey.isPressed;
                input.Right = keyboard.dKey.isPressed;
                input.LeanLeft = keyboard.qKey.isPressed;
                input.LeanRight = keyboard.eKey.isPressed;
                input.Sprint = keyboard.leftShiftKey.isPressed;
                input.Walk = keyboard.leftCtrlKey.isPressed;
                input.FreeLook = keyboard.leftAltKey.isPressed;
                input.JumpDown = keyboard.spaceKey.wasPressedThisFrame;
                input.CrouchDown = keyboard.cKey.wasPressedThisFrame;
                input.ProneDown = keyboard.zKey.wasPressedThisFrame;
                input.ReloadDown = keyboard.rKey.wasPressedThisFrame;
                input.AutoRunDown = keyboard.equalsKey.wasPressedThisFrame;
                input.ReleaseCursor = keyboard.escapeKey.wasPressedThisFrame;
                if (keyboard.digit1Key.wasPressedThisFrame) input.AmmoSlot = 0;
                if (keyboard.digit2Key.wasPressedThisFrame) input.AmmoSlot = 1;
                if (keyboard.digit3Key.wasPressedThisFrame) input.AmmoSlot = 2;
            }
            if (mouse != null)
            {
                input.Fire = mouse.leftButton.isPressed;
                input.FireDown = mouse.leftButton.wasPressedThisFrame;
                input.Aim = mouse.rightButton.isPressed;
                input.AimDown = mouse.rightButton.wasPressedThisFrame;
                input.AimUp = mouse.rightButton.wasReleasedThisFrame;
                input.Look = mouse.delta.ReadValue();
            }
            return input;
        }
#else
        static RawInput ReadDevices()
        {
            var input = new RawInput
            {
                Forward = Input.GetKey(KeyCode.W),
                Back = Input.GetKey(KeyCode.S),
                Left = Input.GetKey(KeyCode.A),
                Right = Input.GetKey(KeyCode.D),
                LeanLeft = Input.GetKey(KeyCode.Q),
                LeanRight = Input.GetKey(KeyCode.E),
                Sprint = Input.GetKey(KeyCode.LeftShift),
                Walk = Input.GetKey(KeyCode.LeftControl),
                FreeLook = Input.GetKey(KeyCode.LeftAlt),
                JumpDown = Input.GetKeyDown(KeyCode.Space),
                CrouchDown = Input.GetKeyDown(KeyCode.C),
                ProneDown = Input.GetKeyDown(KeyCode.Z),
                ReloadDown = Input.GetKeyDown(KeyCode.R),
                AutoRunDown = Input.GetKeyDown(KeyCode.Equals),
                ReleaseCursor = Input.GetKeyDown(KeyCode.Escape),
                Fire = Input.GetMouseButton(0),
                FireDown = Input.GetMouseButtonDown(0),
                Aim = Input.GetMouseButton(1),
                AimDown = Input.GetMouseButtonDown(1),
                AimUp = Input.GetMouseButtonUp(1),
                // 기본 축 설정에서는 Input Manager 가 마우스 이동량에 0.05 를 곱해서 준다. 카운트로 되돌린다.
                Look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 20f,
                AmmoSlot = -1,
            };
            if (Input.GetKeyDown(KeyCode.Alpha1)) input.AmmoSlot = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) input.AmmoSlot = 1;
            if (Input.GetKeyDown(KeyCode.Alpha3)) input.AmmoSlot = 2;
            return input;
        }
#endif
    }
}
