using System;
using UnityEngine;

namespace ForestAnimalSquad
{
    [CreateAssetMenu(menuName = "Forest Animal Squad/Character Tuning")]
    public sealed class CharacterTuning : ScriptableObject
    {
        public MovementSettings movement = new MovementSettings();
        public AimSettings aim = new AimSettings();
    }

    [Serializable]
    public sealed class MovementSettings
    {
        [Header("속도 (m/s)")]
        public float sprintSpeed = 6.3f;
        public float runSpeed = 4.7f;
        public float walkSpeed = 1.7f;
        public float crouchSprintSpeed = 4.8f;
        public float crouchSpeed = 3.4f;
        public float crouchWalkSpeed = 1.3f;
        public float proneSpeed = 1.2f;
        public float aimSpeed = 2.4f;

        [Header("가속 (m/s²)")]
        public float groundAcceleration = 28f;
        public float groundDeceleration = 36f;
        public float airAcceleration = 4f;

        [Header("점프")]
        [Min(0f)] public float jumpHeight = 0.9f;
        [Min(0.1f)] public float gravity = 18f;
        [Tooltip("발이 떨어진 직후에도 점프를 받아 주는 시간")]
        public float coyoteTime = 0.1f;
        [Tooltip("착지 직전에 누른 점프를 기억하는 시간")]
        public float jumpBufferTime = 0.1f;

        [Header("몸 크기 (m)")]
        public float radius = 0.28f;
        public float standHeight = 1.2f;
        public float crouchHeight = 0.85f;
        public float proneHeight = 0.56f;
        public float slopeLimit = 45f;
        public float stepOffset = 0.3f;

        [Header("눈높이 (m)")]
        public float standPivot = 1.0f;
        public float sprintPivot = 0.85f;
        public float crouchPivot = 0.7f;
        public float pronePivot = 0.35f;
        [Tooltip("자세가 바뀔 때 눈높이가 움직이는 속도 (m/s)")]
        public float pivotSpeed = 1.8f;

        [Header("전환 시간 (초)")]
        [Min(0.01f)] public float sprintBlendTime = 0.2f;
        [Min(0.01f)] public float leanTime = 0.15f;
        [Min(0.01f)] public float sightTime = 0.12f;
        public float sprintLockAfterFire = 0.35f;
        [Tooltip("몸이 도는 속도 (도/초)")]
        public float turnSpeed = 720f;

        public float HeightOf(Stance stance) =>
            stance == Stance.Stand ? standHeight : stance == Stance.Crouch ? crouchHeight : proneHeight;

        public float PivotOf(Stance stance) =>
            stance == Stance.Stand ? standPivot : stance == Stance.Crouch ? crouchPivot : pronePivot;
    }

    [Serializable]
    public sealed class AimSettings
    {
        [Header("카메라 위치 (m)")]
        public float shoulderSide = 0.42f;
        public float shoulderLift = 0.2f;
        public float leanSide = 0.35f;
        public float hipDistance = 2.4f;
        public float shoulderAimDistance = 1.3f;
        public float cameraRadius = 0.15f;

        [Header("시야각 (세로, 도)")]
        public float hipFov = 60f;
        public float shoulderAimFov = 48f;
        public float sightFov = 35f;

        [Header("총구 (m)")]
        public float muzzleSide = 0.18f;
        public float muzzleForward = 0.5f;
        [Tooltip("눈높이에서 총구까지 내려가는 거리")]
        public float muzzleDrop = 0.2f;

        public float leanRoll = 6f;
        public float maxAimDistance = 200f;
        public LayerMask hitMask = Physics.DefaultRaycastLayers;
    }
}
