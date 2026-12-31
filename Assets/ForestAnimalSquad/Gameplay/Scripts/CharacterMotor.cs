using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>MovementRules 가 정한 속도로 CharacterController 를 움직이고 충돌 결과를 상태에 적는다.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class CharacterMotor : MonoBehaviour
    {
        const float SkinWidth = 0.03f;

        readonly Collider[] overlaps = new Collider[16];
        CharacterController controller;

        public CharacterState CreateInitialState(MovementSettings settings)
        {
            controller = GetComponent<CharacterController>();
            controller.radius = settings.radius;
            controller.skinWidth = SkinWidth;
            controller.minMoveDistance = 0f; // 기본값이면 아주 작은 이동에서 isGrounded 가 갱신되지 않는다.
            controller.slopeLimit = settings.slopeLimit;
            ApplyHeight(Stance.Stand, settings);

            return new CharacterState
            {
                Position = transform.position,
                BodyYaw = transform.eulerAngles.y,
                PivotHeight = settings.standPivot,
                TimeSinceGrounded = settings.coyoteTime + 1f,
            };
        }

        public void Tick(ref CharacterState state, in PlayerCommand command, MovementSettings settings, float dt)
        {
            SyncTo(state, settings);

            Stance previousStance = state.Stance;
            Stance desired = MovementRules.GetDesiredStance(state, command);
            if (desired != previousStance)
            {
                state.Stance = FindFittingStance(state, desired, settings);
                ApplyHeight(state.Stance, settings);
            }

            MovementRules.UpdatePose(ref state, command, settings, dt);
            MovementRules.UpdateVelocity(ref state, command, settings, dt);
            MovementRules.TryJump(ref state, command, previousStance, settings, dt);
            Move(ref state, settings, dt);
        }

        void Move(ref CharacterState state, MovementSettings settings, float dt)
        {
            var horizontal = new Vector3(state.Velocity.x, 0f, state.Velocity.z);
            Vector3 displacement = horizontal * dt;
            bool wasGrounded = state.Grounded;
            float snap = 0f;

            if (wasGrounded)
            {
                // 내리막에서 공중에 뜨지 않도록, 오를 수 있는 최대 경사만큼 아래로 눌러 준다.
                snap = displacement.magnitude * Mathf.Tan(settings.slopeLimit * Mathf.Deg2Rad) + SkinWidth;
                displacement.y = -snap;
            }
            else
            {
                displacement.y = state.Velocity.y * dt - 0.5f * settings.gravity * dt * dt;
                state.Velocity.y -= settings.gravity * dt;
            }

            CollisionFlags flags = controller.Move(displacement);
            state.Grounded = controller.isGrounded && state.Velocity.y <= 0f;

            if (state.Grounded)
                state.Velocity.y = 0f;
            else if (wasGrounded)
                controller.Move(Vector3.up * snap); // 턱에서 떨어졌으니 눌러 준 만큼 되돌린다.

            if ((flags & CollisionFlags.Above) != 0 && state.Velocity.y > 0f)
                state.Velocity.y = 0f;

            Vector3 position = transform.position;
            if ((flags & CollisionFlags.Sides) != 0)
            {
                // 벽에 막힌 만큼 속도도 줄인다. 그러지 않으면 벽이 끝나는 순간 튀어 나간다.
                Vector3 actual = (position - state.Position) / dt;
                actual.y = 0f;
                actual = Vector3.ClampMagnitude(actual, horizontal.magnitude);
                state.Velocity.x = actual.x;
                state.Velocity.z = actual.z;
            }
            state.Position = position;
        }

        /// <summary>리스폰이나 서버 보정으로 상태가 바뀌었으면 컨트롤러를 그 상태에 맞춘다.</summary>
        void SyncTo(in CharacterState state, MovementSettings settings)
        {
            if (transform.position != state.Position)
            {
                controller.enabled = false; // 켜진 채로 위치를 바꾸면 컨트롤러가 무시할 수 있다.
                transform.position = state.Position;
                controller.enabled = true;
            }
            if (!Mathf.Approximately(controller.height, settings.HeightOf(state.Stance)))
                ApplyHeight(state.Stance, settings);
        }

        void ApplyHeight(Stance stance, MovementSettings settings)
        {
            float height = settings.HeightOf(stance);
            controller.stepOffset = Mathf.Min(settings.stepOffset, height * 0.4f);
            controller.height = height;
            controller.center = Vector3.up * (height * 0.5f + SkinWidth);
        }

        Stance FindFittingStance(in CharacterState state, Stance desired, MovementSettings settings)
        {
            // enum 순서가 Stand, Crouch, Prone 이라 낮은 자세로 갈수록 값이 커진다.
            for (Stance stance = desired; stance < state.Stance; stance++)
            {
                if (HasRoom(state.Position, settings.HeightOf(stance), settings.radius))
                    return stance;
            }
            return desired > state.Stance ? desired : state.Stance;
        }

        bool HasRoom(Vector3 feet, float height, float radius)
        {
            float testRadius = radius * 0.9f; // 옆 벽과 바닥에 닿아 있는 것은 막힌 것으로 보지 않는다.
            Vector3 bottom = feet + Vector3.up * (radius + 0.1f);
            Vector3 top = feet + Vector3.up * (height + SkinWidth - testRadius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, testRadius, overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (overlaps[i] != controller)
                    return false;
            }
            return true;
        }
    }
}
