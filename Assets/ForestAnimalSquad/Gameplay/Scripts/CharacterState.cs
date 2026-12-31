using UnityEngine;

namespace ForestAnimalSquad
{
    public enum Stance { Stand, Crouch, Prone }

    /// <summary>
    /// 이동 시뮬레이션의 상태 전부. 온라인에서 예측이 틀렸을 때 이 값만 되돌리고 다시 계산할 수 있도록,
    /// 시뮬레이션에 영향을 주는 값은 다른 곳에 두지 않는다.
    /// </summary>
    public struct CharacterState
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public Stance Stance;
        public bool Grounded;
        public bool Sprinting;
        public float BodyYaw;
        public float PivotHeight;       // 눈높이. 자세가 바뀌면 천천히 따라간다.
        public float SprintBlend;       // 0: 두 발, 1: 네 발
        public float Lean;
        public float SightBlend;        // 0: 3인칭, 1: 1인칭 조준
        public float SprintLock;        // 사격 뒤 질주를 막는 남은 시간
        public float JumpBuffer;
        public float TimeSinceGrounded;

        public static CharacterState Lerp(in CharacterState a, in CharacterState b, float t)
        {
            CharacterState result = b;
            result.Position = Vector3.Lerp(a.Position, b.Position, t);
            result.Velocity = Vector3.Lerp(a.Velocity, b.Velocity, t);
            result.BodyYaw = Mathf.LerpAngle(a.BodyYaw, b.BodyYaw, t);
            result.PivotHeight = Mathf.Lerp(a.PivotHeight, b.PivotHeight, t);
            result.SprintBlend = Mathf.Lerp(a.SprintBlend, b.SprintBlend, t);
            result.Lean = Mathf.Lerp(a.Lean, b.Lean, t);
            result.SightBlend = Mathf.Lerp(a.SightBlend, b.SightBlend, t);
            return result;
        }
    }
}
