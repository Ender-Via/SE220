using UnityEngine;
using UnityEngine.InputSystem;
using Woodcutter.World;
using Woodcutter.Player;
using Woodcutter.UI;

namespace Woodcutter.Bosses
{
    // Local-only practice scene. No save, checkpoint, quest or room completion writes.
    public sealed class Boss2Practice : MonoBehaviour
    {
        public Boss2Battle battle;
        public PlayerHealth hero;
        public GameProgress progress;
        public SpriteRenderer forest;
        [Tooltip("vi.json, nạp nếu scene chưa có gì nạp file ngôn ngữ")]
        public TextAsset languageFile;
        [Tooltip("Máu của người chơi khi tới boss cuối: 5 vạch + 1 mỗi viên đá (SRS 5.1)")]
        [Min(1)] public int lateGameHealth=8;
        int maxFirst;
        void Start(){
            if(!Localization.IsLoaded&&languageFile)Localization.Load(languageFile);
            hero.UseExternalRespawn=true;
            // Giống lúc thật sự tới boss cuối: đủ 3 viên đá và đầy máu. Chỉ sửa trong bộ nhớ, không ghi file lưu.
            if(progress==GameProgress.Instance){
                foreach(var id in new[]{StoneId.Red,StoneId.Yellow,StoneId.Green})
                    if(!progress.HasStone(id))progress.Data.stones.Add(id);
                progress.Data.max_hp=lateGameHealth;
            }
            hero.SetMaxHealth(lateGameHealth,true);
            maxFirst=battle.GetComponent<Boss2PhaseShift>().first.Health;
        }
        // Phím tập: 1 mưa lửa, 2 hai giáo, 3 rễ mẹ (boss ra ngay ở lượt kế tiếp, không cần dưới nửa máu).
        void Update(){
            var keys=Keyboard.current;
            if(keys==null)return;
            if(keys.digit1Key.wasPressedThisFrame)battle.ForceArt(3);
            if(keys.digit2Key.wasPressedThisFrame)battle.ForceArt(4);
            if(keys.digit3Key.wasPressedThisFrame)battle.ForceArt(5);
            // Giai đoạn 2: 4 gọi hai ngọn lửa, 5 nện hàng dây leo. Phím 0 bỏ qua giai đoạn 1.
            if(keys.digit4Key.wasPressedThisFrame)battle.ForceMove(ShadowStoneMoves.Move.Flames);
            if(keys.digit5Key.wasPressedThisFrame)battle.ForceMove(ShadowStoneMoves.Move.Vines);
            // Đòn đặc biệt: 6 ba đầu cùng đánh (giai đoạn 1).
            if(keys.digit6Key.wasPressedThisFrame)battle.ForceTrio();
            if(keys.digit0Key.wasPressedThisFrame)battle.SkipFirstPhase();
        }
        void LateUpdate(){
            if(!battle.Shadow)return;
            float midpoint=(hero.transform.position.x+battle.BodyX)/2;
            var cam=GetComponent<Camera>();
            cam.orthographicSize=Mathf.MoveTowards(cam.orthographicSize,4.5f,Time.deltaTime*2);
            float x=Mathf.Clamp(midpoint,-4,4);
            transform.position=Vector3.Lerp(transform.position,new Vector3(x,cam.orthographicSize-1.1f,-10),Time.deltaTime*5);
        }
        void OnGUI(){
            if(!battle.Shift)return;
            var stage=battle.Shift;
            var previous=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1280f,Screen.height/720f,1));
            var style=new GUIStyle(GUI.skin.label){fontSize=22,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
            GUI.Box(new Rect(24,16,1232,54),"");
            GUI.Label(new Rect(36,20,295,44),$"{Localization.Get("practice.player")}   {hero.CurrentHp} / {hero.MaxHp}",style);
            string boss=stage.Ready?$"{Localization.Get("boss.boss2.phase2")}   {battle.HP} / {battle.ShadowMaxHP}":$"{Localization.Get("boss.boss2.phase1")}   {stage.first.Health} / {maxFirst}";
            GUI.Label(new Rect(854,20,384,44),boss,style);
            string hint=battle.Won?Localization.Get("practice.win"):hero.IsDead?Localization.Get("practice.lose"):stage.Shifting?Localization.Get("boss.boss2.shifting"):stage.first.CoreOpen?Localization.Get("boss.boss2.core_open"):battle.Shadow&&battle.Shadow.IsStunned?Localization.Get("boss.boss2.staggered"):"";
            GUI.Label(new Rect(384,20,512,44),hint,style);
            GUI.matrix=previous;
        }
    }
}
