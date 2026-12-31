using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>충돌과 무관한 이동 규칙. 같은 상태와 입력이면 항상 같은 결과가 나온다.</summary>
    public static class MovementRules
    {
        /// <summary>이번 틱에 원하는 자세. 실제로 일어설 공간이 있는지는 CharacterMotor 가 본다.</summary>
        public static Stance GetDesiredStance(in CharacterState state, in PlayerCommand command)
        {
            if (command.Has(PlayerButtons.PronePressed))
                return state.Stance == Stance.Prone ? Stance.Stand : state.Grounded ? Stance.Prone : state.Stance;
            if (command.Has(PlayerButtons.CrouchPressed))
                return state.Stance == Stance.Crouch ? Stance.Stand : Stance.Crouch;
            if (command.Has(PlayerButtons.JumpPressed) && state.Stance != Stance.Stand)
                return Stance.Stand; // 앉거나 엎드린 상태의 점프 키는 일어서기다.
            return state.Stance;
        }

        public static void UpdatePose(ref CharacterState state, in PlayerCommand command, MovementSettings settings, float dt)
        {
            bool firing = command.Has(PlayerButtons.Fire) || command.Has(PlayerButtons.FirePressed);
            state.SprintLock = firing ? settings.sprintLockAfterFire : Mathf.Max(0f, state.SprintLock - dt);

            bool aiming = command.Has(PlayerButtons.Aim) || command.Has(PlayerButtons.Sight);
            state.Sprinting = command.Has(PlayerButtons.Sprint)
                && command.Move.y > 0.1f
                && !aiming
                && state.SprintLock <= 0f
                && state.Stance != Stance.Prone
                && (state.Grounded || state.Sprinting);

            bool onFourLegs = IsOnFourLegs(state);
            state.SprintBlend = Mathf.MoveTowards(state.SprintBlend, onFourLegs ? 1f : 0f, dt / settings.sprintBlendTime);
            state.PivotHeight = Mathf.MoveTowards(state.PivotHeight, TargetPivot(state, settings), settings.pivotSpeed * dt);

            float lean = state.Sprinting || state.Stance == Stance.Prone ? 0f : Mathf.Clamp(command.Lean, -1f, 1f);
            state.Lean = Mathf.MoveTowards(state.Lean, lean, dt / settings.leanTime);

            bool sight = command.Has(PlayerButtons.Sight) && !state.Sprinting;
            state.SightBlend = Mathf.MoveTowards(state.SightBlend, sight ? 1f : 0f, dt / settings.sightTime);

            // 질주할 때만 달리는 방향으로 몸을 돌리고, 그 외에는 조준 방향을 본다.
            float targetYaw = command.Yaw;
            if (onFourLegs)
                targetYaw += Mathf.Atan2(command.Move.x, command.Move.y) * Mathf.Rad2Deg; // Move.y > 0.1 이라 (0,0) 이 아니다.
            state.BodyYaw = Mathf.MoveTowardsAngle(state.BodyYaw, targetYaw, settings.turnSpeed * dt);
        }

        public static void UpdateVelocity(ref CharacterState state, in PlayerCommand command, MovementSettings settings, float dt)
        {
            Vector2 move = Vector2.ClampMagnitude(command.Move, 1f);
            Vector3 wish = Quaternion.Euler(0f, command.Yaw, 0f) * new Vector3(move.x, 0f, move.y);
            Vector3 target = wish * GetSpeed(state, command, settings);

            var horizontal = new Vector3(state.Velocity.x, 0f, state.Velocity.z);
            if (state.Grounded)
            {
                bool slowing = target.sqrMagnitude < horizontal.sqrMagnitude;
                float rate = slowing ? settings.groundDeceleration : settings.groundAcceleration;
                horizontal = Vector3.MoveTowards(horizontal, target, rate * dt);
            }
            else if (move.sqrMagnitude > 0f)
            {
                horizontal = Vector3.MoveTowards(horizontal, target, settings.airAcceleration * dt);
            }

            state.Velocity.x = horizontal.x;
            state.Velocity.z = horizontal.z;
        }

        /// <summary>점프가 시작된 틱에 true.</summary>
        public static bool TryJump(ref CharacterState state, in PlayerCommand command, Stance stanceBeforeInput, MovementSettings settings, float dt)
        {
            state.TimeSinceGrounded = state.Grounded ? 0f : state.TimeSinceGrounded + dt;
            state.JumpBuffer = Mathf.Max(0f, state.JumpBuffer - dt);
            if (command.Has(PlayerButtons.JumpPressed) && stanceBeforeInput == Stance.Stand)
                state.JumpBuffer = settings.jumpBufferTime;

            if (state.JumpBuffer <= 0f || state.Stance != Stance.Stand || state.TimeSinceGrounded > settings.coyoteTime)
                return false;

            state.JumpBuffer = 0f;
            state.TimeSinceGrounded = settings.coyoteTime + dt; // 공중에서 한 번 더 뛰지 못하게 한다.
            state.Grounded = false;
            state.Velocity.y = Mathf.Sqrt(2f * settings.gravity * settings.jumpHeight); // v² = 2gh
            return true;
        }

        /// <summary>네 발에서 일어서거나 자세를 바꾸는 동안에는 쏠 수 없다.</summary>
        public static bool CanFire(in CharacterState state, MovementSettings settings) =>
            state.SprintBlend <= 0f && Mathf.Abs(state.PivotHeight - TargetPivot(state, settings)) < 0.02f;

        static bool IsOnFourLegs(in CharacterState state) => state.Sprinting && state.Stance == Stance.Stand;

        static float TargetPivot(in CharacterState state, MovementSettings settings) =>
            IsOnFourLegs(state) ? settings.sprintPivot : settings.PivotOf(state.Stance);

        static float GetSpeed(in CharacterState state, in PlayerCommand command, MovementSettings settings)
        {
            bool aiming = command.Has(PlayerButtons.Aim) || command.Has(PlayerButtons.Sight);
            if (state.Stance == Stance.Prone)
                return aiming || command.Has(PlayerButtons.Fire) ? 0f : settings.proneSpeed;

            // 엎드렸다가 일어나는 중에는 몸이 앉은 높이에 올 때까지 기는 속도로 제한한다.
            if (state.PivotHeight < settings.crouchPivot - 0.05f)
                return settings.proneSpeed;

            bool crouching = state.Stance == Stance.Crouch;
            if (state.Sprinting)
                return crouching ? settings.crouchSprintSpeed : settings.sprintSpeed;

            float speed = command.Has(PlayerButtons.Walk)
                ? crouching ? settings.crouchWalkSpeed : settings.walkSpeed
                : crouching ? settings.crouchSpeed : settings.runSpeed;
            return aiming ? Mathf.Min(speed, settings.aimSpeed) : speed;
        }
    }
}
