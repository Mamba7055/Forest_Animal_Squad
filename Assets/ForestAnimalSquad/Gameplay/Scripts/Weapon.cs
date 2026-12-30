using UnityEngine;

namespace ForestAnimalSquad
{
    public struct AmmoSlotState
    {
        public int Rounds;
        public float ReloadRemaining;
    }

    /// <summary>발사 간격, 탄창, 재장전을 틱 단위로 계산한다. 탄의 비행과 명중은 ProjectileSystem 이 맡는다.</summary>
    public sealed class Weapon : MonoBehaviour
    {
        const float FireBufferTime = 0.4f; // 네 발에서 일어서는 동안 누른 클릭을 기억한다.

        [SerializeField] AmmoDefinition[] ammo;
        [SerializeField] ProjectileSystem projectiles;

        AmmoSlotState[] slots;
        int current;
        float cooldown;
        float fireBuffer;
        int shotCount;

        public int SlotCount => ammo.Length;
        public AmmoDefinition CurrentAmmo => ammo[current];
        public AmmoSlotState CurrentSlot => slots[current];

        void Awake()
        {
            slots = new AmmoSlotState[ammo.Length];
            for (int i = 0; i < ammo.Length; i++)
                slots[i].Rounds = ammo[i].magazineSize;
        }

        /// <summary>이번 틱에 쐈으면 true.</summary>
        public bool Tick(in CharacterState state, in PlayerCommand command, CharacterTuning tuning, PlayerCharacter owner, float dt)
        {
            int wanted = Mathf.Clamp(command.AmmoSlot, 0, ammo.Length - 1);
            if (wanted != current)
            {
                slots[current].ReloadRemaining = 0f; // 탄을 바꾸면 재장전은 취소된다.
                current = wanted;
                fireBuffer = 0f;
            }

            AmmoDefinition definition = ammo[current];
            ref AmmoSlotState slot = ref slots[current];

            cooldown = Mathf.Max(0f, cooldown - dt);
            fireBuffer = command.Has(PlayerButtons.FirePressed) ? FireBufferTime : Mathf.Max(0f, fireBuffer - dt);

            if (slot.ReloadRemaining > 0f)
            {
                slot.ReloadRemaining -= dt;
                if (slot.ReloadRemaining > 0f)
                    return false;
                slot.ReloadRemaining = 0f;
                slot.Rounds = definition.magazineSize;
            }

            bool wantsFire = fireBuffer > 0f || (definition.automatic && command.Has(PlayerButtons.Fire));
            bool wantsReload = command.Has(PlayerButtons.ReloadPressed) && slot.Rounds < definition.magazineSize;
            if (wantsReload || (wantsFire && slot.Rounds == 0))
            {
                slot.ReloadRemaining = definition.reloadTime;
                fireBuffer = 0f;
                return false;
            }

            if (!wantsFire || cooldown > 0f || !MovementRules.CanFire(state, tuning.movement))
                return false;

            fireBuffer = 0f;
            cooldown = 1f / definition.shotsPerSecond;
            slot.Rounds--;
            shotCount++;

            Vector3 muzzle = AimGeometry.GetMuzzle(state, command.Yaw, tuning.aim, owner.transform);
            Vector3 direction = AimGeometry.GetShotDirection(state, command.Yaw, command.Pitch, muzzle, tuning.aim, owner.transform);
            direction = ApplySpread(direction, definition.spreadDegrees, shotCount);
            projectiles.Spawn(definition, muzzle, direction * definition.speed, owner);
            return true;
        }

        /// <summary>몇 번째 발인지로 정해지는 퍼짐. 서버와 클라이언트가 같은 값을 얻도록 Random 을 쓰지 않는다.</summary>
        static Vector3 ApplySpread(Vector3 direction, float degrees, int shotIndex)
        {
            if (degrees <= 0f)
                return direction;

            // 황금각으로 돌리면 연사 탄이 한쪽으로 몰리지 않는다.
            float angle = shotIndex * 137.508f;
            float amount = Mathf.Sqrt(Mathf.Repeat(shotIndex * 0.618034f, 1f)) * degrees;
            return Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, angle) * Quaternion.Euler(amount, 0f, 0f) * Vector3.forward;
        }
    }
}
