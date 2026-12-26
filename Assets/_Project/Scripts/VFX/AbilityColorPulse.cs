using UnityEngine;
using Woodcutter.Player;
using Woodcutter.World;

namespace Woodcutter.VFX
{
    /// <summary>
    /// Dùng năng lực của viên đá thì những thứ cùng màu đá quanh đó hiện lại màu rồi phai về xám:
    /// rìu lửa = đỏ, dash = vàng, gieo hạt = xanh lá. Lửa và vệt dash nằm trong vùng này nên cũng có màu.
    /// Chỉ lắng nghe nhân vật rồi gọi <see cref="ColorRestoreController.PlayAbilityPulse"/>.
    /// Bán kính và thời gian chỉnh trong ColorRestoreSettings. Nằm trong prefab PF_VFX_ColorRestore.
    /// </summary>
    public class AbilityColorPulse : MonoBehaviour
    {
        [Tooltip("Tâm vùng màu so với chân nhân vật (ô)")]
        [SerializeField] private Vector2 playerOffset = new Vector2(0f, 0.8f);

        private CharacterContext player;
        private bool wasDashing;

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<CharacterContext>();
                if (player == null) return;
                player.OnFireAxeUsed += HandleFireAxe;
                player.OnSeedPlanted += HandleSeedPlanted;
            }

            bool dashing = player.StateMachine != null && player.StateMachine.CurrentState == player.DashState;
            if (dashing && !wasDashing) PulseAtPlayer(StoneType.Yellow);
            wasDashing = dashing;
        }

        private void OnDisable()
        {
            if (player == null) return;
            player.OnFireAxeUsed -= HandleFireAxe;
            player.OnSeedPlanted -= HandleSeedPlanted;
            player = null;
            wasDashing = false;
        }

        private void HandleFireAxe(float _) => PulseAtPlayer(StoneType.Red);
        private void HandleSeedPlanted() => PulseAtPlayer(StoneType.Green);

        private void PulseAtPlayer(StoneType stone)
        {
            if (ColorRestoreController.Instance != null)
                ColorRestoreController.Instance.PlayAbilityPulse(stone, player.transform, playerOffset);
        }
    }
}
