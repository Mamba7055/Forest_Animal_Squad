using UnityEngine;

namespace ForestAnimalSquad
{
    [CreateAssetMenu(menuName = "Forest Animal Squad/Ammo Definition")]
    public sealed class AmmoDefinition : ScriptableObject
    {
        public string displayName;
        public Material material;

        [Header("발사")]
        public bool automatic;
        [Min(0.1f)] public float shotsPerSecond = 3f;
        [Min(1)] public int magazineSize = 10;
        public float reloadTime = 1.5f;
        public float spreadDegrees;
        [Tooltip("한 발마다 화면이 위로 튀는 각도")]
        public float recoilDegrees = 0.6f;

        [Header("탄")]
        public float speed = 60f;
        public float gravity = 9.8f;
        [Range(0.01f, 0.1f)] public float radius = 0.05f; // AimGeometry 의 총구 여유 0.12 보다 작아야 한다.
        public float lifetime = 4f;

        [Header("명중")]
        public float damage = 25f;
        [Tooltip("0 이면 맞은 대상에게만 피해를 준다")]
        public float splashRadius;
        public float markSize = 0.12f;
    }
}
