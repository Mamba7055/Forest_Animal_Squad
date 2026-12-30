using UnityEngine;
using UnityEngine.Rendering;

namespace ForestAnimalSquad
{
    /// <summary>시바 모델이 오기 전에 쓰는 임시 몸. 자세만 보여 주며 판정에는 관여하지 않는다.</summary>
    public sealed class PlaceholderAnimalVisual : MonoBehaviour
    {
        const float LegLength = 0.38f;
        const float PoseSharpness = 14f;

        [SerializeField] Transform hips;
        [SerializeField] Transform spine;
        [SerializeField] Transform head;
        [SerializeField] Transform armLeft;
        [SerializeField] Transform armRight;
        [SerializeField] Transform legLeft;
        [SerializeField] Transform legRight;
        [SerializeField] Transform gun;

        Renderer[] renderers;
        bool hidden;
        float hipHeight = LegLength;
        float spinePitch;
        float proneWeight;
        float phase;

        void Awake() => renderers = GetComponentsInChildren<Renderer>();

        public void Present(in CharacterState state, float aimYaw, float aimPitch, AimSettings aim, Transform self, float deltaTime)
        {
            UpdatePoseWeights(state, deltaTime);

            Quaternion body = Quaternion.Euler(0f, state.BodyYaw, 0f);
            Quaternion lean = Quaternion.Euler(0f, 0f, -state.Lean * 18f);
            transform.SetPositionAndRotation(state.Position, body * lean);

            var planar = new Vector2(state.Velocity.x, state.Velocity.z);
            float speed = planar.magnitude;
            phase = Mathf.Repeat(phase + speed * 2.6f * deltaTime, Mathf.PI * 2f);
            float stride = Mathf.Clamp01(speed / 4f);
            float four = state.SprintBlend;

            // 네 발: 앞발끼리, 뒷발끼리 거의 같이 움직인다. 두 발: 좌우가 번갈아 움직인다.
            float hop = four * stride * 0.06f * Mathf.Abs(Mathf.Sin(phase));
            hips.localPosition = new Vector3(0f, hipHeight + hop, Mathf.Lerp(0f, -0.2f, four));
            spine.localRotation = Quaternion.Euler(spinePitch, 0f, 0f);
            head.localRotation = Quaternion.Euler(-spinePitch + aimPitch * 0.5f * (1f - four), 0f, 0f);

            SetLeg(legLeft, stride, Mathf.Lerp(phase, phase + 2.8f, four));
            SetLeg(legRight, stride, Mathf.Lerp(phase + Mathf.PI, phase + 3.4f, four));
            SetArm(armLeft, four, stride, phase - 0.3f, aimPitch);
            SetArm(armRight, four, stride, phase + 0.3f, aimPitch);

            bool gunVisible = four < 0.5f;
            if (gun.gameObject.activeSelf != gunVisible)
                gun.gameObject.SetActive(gunVisible);
            if (gunVisible)
                gun.SetPositionAndRotation(AimGeometry.GetMuzzle(state, aimYaw, aim, self), Quaternion.Euler(aimPitch, aimYaw, 0f));

            SetHidden(state.SightBlend > 0.5f);
        }

        void UpdatePoseWeights(in CharacterState state, float deltaTime)
        {
            float height = LegLength;
            float pitch = 5f;
            if (state.Stance == Stance.Crouch) { height = 0.2f; pitch = 30f; }
            if (state.Stance == Stance.Prone) { height = 0.16f; pitch = 85f; }

            float t = 1f - Mathf.Exp(-PoseSharpness * deltaTime);
            hipHeight = Mathf.Lerp(hipHeight, height, t);
            proneWeight = Mathf.Lerp(proneWeight, state.Stance == Stance.Prone ? 1f : 0f, t);
            spinePitch = Mathf.Lerp(spinePitch, Mathf.Lerp(pitch, 80f, state.SprintBlend), t);
        }

        void SetLeg(Transform leg, float stride, float legPhase)
        {
            float swing = Mathf.Sin(legPhase) * 40f * stride;
            leg.localRotation = Quaternion.Euler(Mathf.Lerp(swing, 90f, proneWeight), 0f, 0f);
            float length = Mathf.Lerp(hipHeight / LegLength, 1f, proneWeight);
            leg.localScale = new Vector3(1f, length, 1f);
        }

        void SetArm(Transform arm, float four, float stride, float armPhase, float aimPitch)
        {
            float gallop = Mathf.Sin(armPhase) * 45f * stride;
            float worldPitch = Mathf.Lerp(-80f + aimPitch, gallop, four);
            arm.localRotation = Quaternion.Euler(worldPitch - spinePitch, 0f, 0f);
        }

        void SetHidden(bool value)
        {
            if (hidden == value)
                return;
            hidden = value;
            foreach (Renderer item in renderers)
                item.shadowCastingMode = value ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On; // 1인칭에서도 그림자는 남긴다.
        }
    }
}
