using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>
    /// 조준선과 총구 위치 계산. 카메라와 사격이 같은 함수를 써서 조준점과 탄착점이 어긋나지 않게 한다.
    /// 카메라는 이 축점에서 시선 반대 방향으로만 물러나므로, 거리가 바뀌어도 화면 중앙의 직선은 같다.
    /// </summary>
    public static class AimGeometry
    {
        // 가장 큰 탄 반지름보다 커야 총구가 벽에 겹친 채로 탄이 생기지 않는다.
        const float MuzzleClearance = 0.12f;

        public static Vector3 GetPivot(in CharacterState state, float yaw, AimSettings aim, Transform self)
        {
            // 왼쪽으로 기울이면 카메라도 왼쪽 어깨로 넘어간다.
            float thirdPersonSide = SideWithLean(aim.shoulderSide, state.Lean, aim.leanSide);
            float side = Mathf.Lerp(thirdPersonSide, state.Lean * aim.leanSide, state.SightBlend);
            float lift = Mathf.Lerp(aim.shoulderLift, 0f, state.SightBlend);

            Vector3 head = state.Position + Vector3.up * state.PivotHeight;
            Vector3 offset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(side, lift, 0f);
            return MoveUntilBlocked(head, offset, aim.cameraRadius, aim.hitMask, self, out _);
        }

        public static Vector3 GetMuzzle(in CharacterState state, float yaw, AimSettings aim, Transform self)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 chest = state.Position + Vector3.up * Mathf.Max(0.18f, state.PivotHeight - aim.muzzleDrop);
            Vector3 side = rotation * new Vector3(SideWithLean(aim.muzzleSide, state.Lean, aim.leanSide), 0f, 0f);

            // 옆으로 먼저, 그다음 앞으로 검사해야 모서리에서 기울여 쏠 때 총구가 벽에 막히지 않는다.
            Vector3 shoulder = MoveUntilBlocked(chest, side, MuzzleClearance, aim.hitMask, self, out _);
            Vector3 muzzle = MoveUntilBlocked(shoulder, rotation * new Vector3(0f, 0f, aim.muzzleForward),
                MuzzleClearance, aim.hitMask, self, out bool blocked);
            return blocked ? shoulder : muzzle;
        }

        /// <summary>총구에서 화면 중앙이 가리키는 곳으로 향하는 방향. 길이 1.</summary>
        public static Vector3 GetShotDirection(in CharacterState state, float yaw, float pitch, Vector3 muzzle, AimSettings aim, Transform self)
        {
            Vector3 forward = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
            Vector3 pivot = GetPivot(state, yaw, aim, self);
            float distance = PhysicsQueries.Raycast(pivot, forward, aim.maxAimDistance, aim.hitMask, self, out RaycastHit hit)
                ? hit.distance
                : aim.maxAimDistance;

            Vector3 toTarget = pivot + forward * distance - muzzle;
            // 조준점이 총구 바로 앞이거나 뒤면 탄이 옆이나 뒤로 꺾이므로 시선 방향으로 쏜다.
            return Vector3.Dot(toTarget, forward) > 0.5f ? toTarget.normalized : forward;
        }

        static float SideWithLean(float side, float lean, float leanSide) =>
            lean >= 0f ? side + lean * leanSide : Mathf.Lerp(side, -(side + leanSide), -lean);

        static Vector3 MoveUntilBlocked(Vector3 origin, Vector3 offset, float radius, LayerMask mask, Transform self, out bool blocked)
        {
            blocked = false;
            float distance = offset.magnitude;
            if (distance < 0.0001f)
                return origin;

            Vector3 direction = offset / distance;
            blocked = PhysicsQueries.SphereCast(origin, radius, direction, distance, mask, self, out RaycastHit hit);
            return origin + direction * (blocked ? hit.distance : distance);
        }
    }
}
