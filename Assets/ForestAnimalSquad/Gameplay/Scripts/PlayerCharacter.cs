using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>입력 한 틱을 받아 이동과 사격을 진행한다. 입력이 어디서 왔는지는 모른다.</summary>
    [RequireComponent(typeof(CharacterMotor), typeof(Weapon))]
    public sealed class PlayerCharacter : MonoBehaviour
    {
        [SerializeField] CharacterTuning tuning;

        CharacterMotor motor;
        CharacterState previous;
        CharacterState current;

        public CharacterTuning Tuning => tuning;
        public Weapon Weapon { get; private set; }
        public CharacterState State => current;
        public float LastHitTime { get; private set; } = float.NegativeInfinity;

        void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            Weapon = GetComponent<Weapon>();
            current = motor.CreateInitialState(tuning.movement);
            previous = current;
        }

        /// <summary>이번 틱에 쐈으면 true.</summary>
        public bool Tick(in PlayerCommand command, float dt)
        {
            previous = current;
            motor.Tick(ref current, command, tuning.movement, dt);
            return Weapon.Tick(current, command, tuning, this, dt);
        }

        /// <summary>두 틱 사이를 보간한 상태. 화면 표시에만 쓴다.</summary>
        public CharacterState GetPresentationState(float alpha) => CharacterState.Lerp(previous, current, alpha);

        public void NotifyHit() => LastHitTime = Time.time;
    }
}
