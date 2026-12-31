using UnityEngine;

namespace ForestAnimalSquad
{
    [RequireComponent(typeof(Camera))]
    public sealed class ShoulderCamera : MonoBehaviour
    {
        const float ZoomSharpness = 16f;

        Camera view;
        float aimWeight;

        void Awake() => view = GetComponent<Camera>();

        public void Present(in CharacterState state, PlayerInputReader input, AimSettings aim, Transform self, float deltaTime)
        {
            aimWeight = Mathf.Lerp(aimWeight, input.IsShoulderAiming ? 1f : 0f, 1f - Mathf.Exp(-ZoomSharpness * deltaTime));

            Quaternion rotation = input.ViewRotation;
            Vector3 pivot = AimGeometry.GetPivot(state, input.ViewYaw, aim, self);
            Vector3 back = rotation * Vector3.back;

            float distance = Mathf.Lerp(aim.hipDistance, aim.shoulderAimDistance, aimWeight);
            distance = Mathf.Lerp(distance, 0f, state.SightBlend);
            if (distance > 0f && PhysicsQueries.SphereCast(pivot, aim.cameraRadius, back, distance, aim.hitMask, self, out RaycastHit hit))
                distance = hit.distance;

            // 시선 축으로 도는 기울임이라 화면 중앙이 가리키는 곳은 바뀌지 않는다.
            Quaternion roll = Quaternion.Euler(0f, 0f, -state.Lean * aim.leanRoll);
            transform.SetPositionAndRotation(pivot + back * distance, rotation * roll);

            float fov = Mathf.Lerp(aim.hipFov, aim.shoulderAimFov, aimWeight);
            view.fieldOfView = Mathf.Lerp(fov, aim.sightFov, state.SightBlend);
        }
    }
}
