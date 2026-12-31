using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>테스트용 화면 표시. 출시용 UI 는 따로 만든다.</summary>
    public sealed class PrototypeHud : MonoBehaviour
    {
        const string Help =
            "WASD 이동   Shift 질주(네 발)   Ctrl 천천히 걷기   = 자동 달리기\n" +
            "Space 점프   C 앉기   Z 엎드리기   Q/E 기울이기   Alt 둘러보기\n" +
            "좌클릭 사격   우클릭 유지 어깨 조준   우클릭 짧게 1인칭 조준   R 재장전   1/2/3 탄 변경   Esc 마우스 풀기";

        [SerializeField] PlayerCharacter player;
        [SerializeField] PlayerInputReader input;

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;

            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (!input.IsFreeLooking)
                DrawCrosshair(center);

            CharacterState state = player.State;
            AmmoSlotState slot = player.Weapon.CurrentSlot;
            AmmoDefinition ammo = player.Weapon.CurrentAmmo;
            string rounds = slot.ReloadRemaining > 0f ? $"재장전 {slot.ReloadRemaining:0.0}초" : $"{slot.Rounds} / {ammo.magazineSize}";
            float speed = new Vector2(state.Velocity.x, state.Velocity.z).magnitude;

            GUI.Label(new Rect(16f, 12f, 900f, 70f), Help);
            GUI.Label(new Rect(16f, Screen.height - 60f, 500f, 50f), $"{ammo.displayName}  {rounds}\n{state.Stance}  {speed:0.0} m/s");
        }

        void DrawCrosshair(Vector2 center)
        {
            bool hit = Time.time - player.LastHitTime < 0.12f;
            Color color = hit ? new Color(1f, 0.35f, 0.25f) : Color.white;
            if (player.State.SightBlend > 0.5f)
            {
                Fill(center, 0f, 0f, 4f, 4f, color);
                return;
            }
            Fill(center, -9f, 0f, 8f, 2f, color);
            Fill(center, 9f, 0f, 8f, 2f, color);
            Fill(center, 0f, -9f, 2f, 8f, color);
            Fill(center, 0f, 9f, 2f, 8f, color);
        }

        static void Fill(Vector2 center, float x, float y, float width, float height, Color color)
        {
            var rect = new Rect(center.x + x - width * 0.5f, center.y + y - height * 0.5f, width, height);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
        }
    }
}
