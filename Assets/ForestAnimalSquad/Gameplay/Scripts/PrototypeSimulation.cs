using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>
    /// 한 판의 진행 순서를 정한다. 입력 → 고정 간격 틱(캐릭터, 과녁, 탄) → 화면 표시.
    /// 온라인으로 바꿀 때 네트워크 라이브러리의 틱이 이 클래스의 자리를 대신한다.
    /// </summary>
    public sealed class PrototypeSimulation : MonoBehaviour
    {
        public const float TickInterval = 1f / 60f;
        const int MaxTicksPerFrame = 6;

        [SerializeField] PlayerCharacter player;
        [SerializeField] PlayerInputReader input;
        [SerializeField] PlaceholderAnimalVisual visual;
        [SerializeField] ShoulderCamera shoulderCamera;
        [SerializeField] ProjectileSystem projectiles;
        [SerializeField] TargetDummy[] targets;

        float accumulator;
        PlayerCommand lastCommand;

        void Update()
        {
            input.Sample(Time.deltaTime);

            // 심하게 끊긴 프레임 뒤에 밀린 틱을 한꺼번에 돌리지 않는다.
            accumulator = Mathf.Min(accumulator + Time.deltaTime, TickInterval * MaxTicksPerFrame);
            while (accumulator >= TickInterval)
            {
                accumulator -= TickInterval;
                Tick();
            }

            Present(accumulator / TickInterval);
        }

        void Tick()
        {
            foreach (TargetDummy target in targets)
                target.Tick(TickInterval);
            Physics.SyncTransforms(); // 방금 옮긴 과녁을 아래의 충돌 검사에 반영한다.

            lastCommand = input.ConsumeCommand();
            if (player.Tick(lastCommand, TickInterval))
                input.AddRecoil(player.Weapon.CurrentAmmo.recoilDegrees);

            projectiles.Tick(TickInterval);
        }

        void Present(float alpha)
        {
            CharacterState state = player.GetPresentationState(alpha);
            AimSettings aim = player.Tuning.aim;
            visual.Present(state, lastCommand.Yaw, lastCommand.Pitch, aim, player.transform, Time.deltaTime);
            projectiles.Present(alpha);
            shoulderCamera.Present(state, input, aim, player.transform, Time.deltaTime);
        }
    }
}
