using System;
using UnityEngine;

namespace ForestAnimalSquad
{
    [Flags]
    public enum PlayerButtons
    {
        None = 0,
        Sprint = 1 << 0,
        Walk = 1 << 1,
        Aim = 1 << 2,          // 우클릭 유지: 어깨 조준
        Sight = 1 << 3,        // 우클릭 짧게: 1인칭 조준
        Fire = 1 << 4,
        FirePressed = 1 << 5,  // 이하 Pressed 계열은 눌린 틱에만 켜진다.
        JumpPressed = 1 << 6,
        CrouchPressed = 1 << 7,
        PronePressed = 1 << 8,
        ReloadPressed = 1 << 9,
    }

    /// <summary>
    /// 한 틱의 입력 전부. 시뮬레이션은 이 값과 이전 상태만 읽는다.
    /// 온라인에서는 이 구조체를 서버로 보내고, 서버가 같은 계산을 다시 해서 판정한다.
    /// </summary>
    public struct PlayerCommand
    {
        public Vector2 Move;   // x: 오른쪽, y: 앞. 길이 1 이하.
        public float Lean;     // -1: 왼쪽(Q), 1: 오른쪽(E)
        public float Yaw;
        public float Pitch;    // 위가 음수
        public PlayerButtons Buttons;
        public int AmmoSlot;

        public readonly bool Has(PlayerButtons button) => (Buttons & button) != 0;
    }
}
