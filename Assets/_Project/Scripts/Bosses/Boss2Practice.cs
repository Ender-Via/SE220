using UnityEngine;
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
        int maxFirst;
        void Start(){
            if(!Localization.IsLoaded&&languageFile)Localization.Load(languageFile);
            hero.UseExternalRespawn=true;
            if(progress==GameProgress.Instance&&!progress.HasStone(StoneId.Yellow))
                progress.Data.stones.Add(StoneId.Yellow);
            maxFirst=battle.GetComponent<Boss2PhaseShift>().first.Health;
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
