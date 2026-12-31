using System;
using UnityEngine;

namespace ForestAnimalSquad
{
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 Direction;
        public readonly PlayerCharacter Attacker;

        public DamageInfo(float amount, Vector3 direction, PlayerCharacter attacker)
        {
            Amount = amount;
            Direction = direction;
            Attacker = attacker;
        }
    }

    public sealed class Health : MonoBehaviour
    {
        [SerializeField, Min(1f)] float maximum = 100f;

        public event Action<DamageInfo> Damaged;

        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        void Awake() => Restore();

        public void Restore() => Current = maximum;

        /// <summary>피해를 실제로 받았으면 true. 온라인에서는 서버만 호출해야 한다.</summary>
        public bool TakeDamage(in DamageInfo info)
        {
            if (IsDead)
                return false;
            Current = Mathf.Max(0f, Current - info.Amount);
            Damaged?.Invoke(info);
            return true;
        }
    }
}
