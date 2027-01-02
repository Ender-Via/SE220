using System;
using System.Collections.Generic;
using UnityEngine;
using Woodcutter.Audio;
using Woodcutter.Player;

namespace Woodcutter.Bosses
{
    // Pixel-space pose tracks. Effects are anchored at the start of a move
    // so the cracks stay on the floor while the skeleton dashes back.
    public sealed class ShadowStoneMoves : MonoBehaviour
    {
        // Bốn chiêu đầu trùng thứ tự track trong StoneMoves.json. Vines và Flames ghép lại từ track Red.
        public enum Move { Red, Yellow, Green, Idle, Vines, Flames }
        /// <summary>Khung rìu chạm đất của Vines, và khung hai ngọn lửa rời lưỡi rìu của Flames.</summary>
        public const int VinesImpact=28, FlamesRelease=18;
        // Flames: giữ rìu trên đầu tới khung FlamesSwing rồi bổ xuống như chiêu đỏ, hai ngọn lửa chạy dọc sàn.
        const int FlamesSwing=80;
        /// <summary>Khung của Flames ứng với khung 0 của phần bổ rìu trong chiêu đỏ, và khung rìu lóe sáng báo trước.</summary>
        public const int FlamesSlamOffset=FlamesSwing-FlamesRelease, FlamesSlamWarn=FlamesSwing-5;

        static Move TrackOf(Move move)=>move==Move.Vines||move==Move.Flames?Move.Red:move;

        int LastFrame(Move move)=>move==Move.Vines?72:move==Move.Flames?FlamesSlamOffset+data.tracks[(int)Move.Red].frames.Length-1:data.tracks[(int)move].frames.Length-1;

        static int SourceFrame(Move move,int frame){
            if(move==Move.Vines)                      // bổ rìu, giữ rìu cắm đất ngắn hơn chiêu đỏ rồi thu về
                return frame<=52?Mathf.Min(frame,30):frame+24;
            if(move==Move.Flames){                    // giơ rìu cháy trên đầu, đứng im, rồi bổ xuống
                if(frame<=FlamesRelease)return frame;
                return frame<FlamesSwing?FlamesRelease+(frame-FlamesRelease)/2%4:frame-FlamesSlamOffset;
            }
            return frame;
        }
        static bool ShowsEffects(Move move,int frame)=>move!=Move.Vines;
        [Serializable] sealed class Motion {public string[] names; public Tile[] sprites; public Track[] tracks;}
        [Serializable] sealed class Track {public string name; public Pose[] frames;}
        [Serializable] sealed class Pose {public int dx,bg,fg; public Bone[] bones;}
        [Serializable] sealed class Bone {public float x,y,z,sx,sy,a; public int ord,s;}
        [Serializable] sealed class Tile {public int x,y,w,h,px,py,sheet;}
        public TextAsset moves;
        public Texture2D[] pages;
        public bool previewLoop;
        [Range(0,1)] public float counterChance=.3f;
        [Min(0)] public float counterCooldown=4;
        public Move Current {get; private set;}=Move.Idle;
        public int Frame {get; private set;}
        public int OffsetPixels {get; private set;}
        public event Action<Move,int> PoseChanged;
        [Header("Yellow dash counter")]
        public CharacterContext counterPlayer;
        [Min(.3f)] public float stunSeconds = 1.5f;
        [Tooltip("Khoảng cách từ hông boss tới người chơi sau khi bị đỡ, để rìu (tầm 1,5 ô) chém tới.")]
        [Min(.5f)] public float counterGap = 1.1f;
        [Tooltip("Giữ thêm tư thế giơ rìu trước cú lướt vàng (giây), cộng vào 0,4 s có sẵn trong animation.")]
        [Min(0)] public float yellowChargeHold = .5f;
        public bool IsStunned { get; private set; }
        public event Action<int,Vector3> DashCountered;
        Vector3 recoilStart, recoilEnd;
        float recovery;
        Transform torso, pelvis, hand, axe;
        SpriteRenderer core;

        // Measure from the animated pelvis, not the stationary prefab origin.
        // Both windows use the same forward reach, reflected for the return cut.
        void CheckDashCounter(){
            if(Current!=Move.Yellow || IsStunned) return;
            int cut=Frame>=14 && Frame<=20 ? 1 : Frame>=32 && Frame<=37 ? 2 : 0;
            var p=counterPlayer;
            if(cut==0 || !p || !p.isActiveAndEnabled || p.StateMachine==null ||
               p.StateMachine.CurrentState!=p.DashState || !p.IsInvulnerable || !p.HasYellowStone()) return;
            float dir=(cut==1?-1:1)*Mathf.Sign(transform.lossyScale.x);
            Vector2 delta=p.Rigidbody.position-(Vector2)pelvis.position;
            float forward=dir*delta.x;
            // The advancing edge approaches the opponent's guard during the swing.
            float reach=Mathf.Abs(transform.lossyScale.x)*88f/P;
            if(dir*p.Rigidbody.linearVelocity.x>=0 || forward<0 || forward>reach ||
               Mathf.Abs(delta.y)>1.12f) return;
            Vector3 contact=Vector3.Lerp(pelvis.position,p.transform.position,.62f);
            contact.y=transform.position.y+.88f;
            IsStunned=true;
            recovery=0;
            p.Rigidbody.linearVelocity=Vector2.zero;
            if(p.CheckGrounded()) p.StateMachine.ChangeState(p.IdleState);
            else {
                p.FallState.SetCoyoteTime(false);
                p.StateMachine.ChangeState(p.FallState);
            }
            recoilStart=transform.TransformPoint(new Vector3(OffsetPixels/P,0,0));
            turnAfterBlock=cut==2;
            // Bật lùi tới chỗ hông boss cách người chơi counterGap, thay vì lùi cố định 1,12 ô,
            // để người chơi đứng yên vẫn chém trúng trong lúc boss choáng.
            float endSign=Mathf.Sign(transform.lossyScale.x)*(turnAfterBlock?-1:1);
            float endX=p.Rigidbody.position.x-dir*counterGap-endSign*Mathf.Abs(transform.lossyScale.x)*idlePelvisX;
            recoilEnd=new Vector3(endX,recoilStart.y,recoilStart.z);
            clock=0;
            Current=Move.Idle;
            Frame=0;
            Flash(contact);
            DashCountered?.Invoke(cut,contact);
        }

        bool turnAfterBlock;
        Sprite sparkSprite;
        SpriteRenderer[] rays;
        Vector3 flashOrigin;
        void Flash(Vector3 contact){
            flashOrigin=contact;
            if(rays==null){
                var white=Texture2D.whiteTexture;
                sparkSprite=Sprite.Create(white,new Rect(0,0,white.width,white.height),Vector2.one*.5f,white.width);
                rays=new SpriteRenderer[16];
                for(int i=0;i<rays.Length;i++){
                    rays[i]=Layer("Dash spark "+i,90);
                    rays[i].sprite=sparkSprite;
                }
            }
            AnimateFlash(0);
        }

        void AnimateFlash(float t){
            for(int i=0;i<rays.Length;i++){
                var ray=rays[i];
                float u=t/(.15f+.04f*(i%5));
                ray.enabled=u<1;
                if(!ray.enabled)continue;
                float a=i*22.5f;
                var rot=Quaternion.Euler(0,0,a);
                float size=(i%4==0?.95f:.45f)*(1-u);
                ray.transform.position=flashOrigin+rot*Vector3.right*(size*.5f+u*(.85f+.15f*(i%4)));
                ray.transform.rotation=rot;
                ray.transform.localScale=new Vector3(size,(i%4==0?2:1)/P,1);
                ray.color=new Color(1,.95f-u*.31f,.48f-u*.32f,1-u);
            }
        }

        void StaggerPose(float t){
            if(t<.067f){AnimateFlash(t);return;}
            if(turnAfterBlock){
                var scale=transform.localScale;
                scale.x=-scale.x;
                transform.localScale=scale;
                turnAfterBlock=false;
            }
            float drop=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.33f,t))*
                       Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.28f,stunSeconds-t));
            float kick=1-Mathf.SmoothStep(0,1,t/.24f);
            transform.position=Vector3.Lerp(recoilStart,recoilEnd,Mathf.SmoothStep(0,1,t/.25f));
            Sample(Move.Idle,0);
            torso.localRotation*=Quaternion.Euler(0,0,-21*kick+29*drop);
            torso.localPosition+=Vector3.down*(.2f*drop);
            axe.position=hand.position;
            axe.localRotation*=Quaternion.Euler(0,0,53*drop-12*kick);
            AnimateFlash(t);
            core.color=Color.Lerp(Color.white,new Color(1f,.8f,.2f),.6f+.35f*Mathf.Sin(t*21));
        }

        Motion data;
        SpriteRenderer[] parts;
        Sprite[] images;
        SpriteRenderer front,back;
        float clock,available;
        int preview;
        bool turnInPreview;
        const float P=32;
        Sprite Get(int i){
            if(images[i])return images[i];
            var t=data.sprites[i];
            var pic=Sprite.Create(pages[t.sheet],new Rect(t.x,t.y,t.w,t.h),new Vector2(.5f,.5f),P,0,SpriteMeshType.FullRect);
            pic.name="Stone"+i;return images[i]=pic;
        }
        SpriteRenderer Layer(string label,int order){
            var s=new GameObject(label).AddComponent<SpriteRenderer>();
            s.transform.SetParent(transform,false);s.sortingOrder=order;
            s.sortingLayerID=parts[0].sortingLayerID;return s;
        }
        public void Prepare(){
            if(data!=null)return;
            data=JsonUtility.FromJson<Motion>(moves.text);
            var bones=new Dictionary<string,SpriteRenderer>();
            foreach(var r in GetComponentsInChildren<SpriteRenderer>(true))bones.Add(r.name,r);
            torso=bones["Torso"].transform;pelvis=bones["Pelvis"].transform;
            hand=bones["RHand"].transform;axe=bones["Axe"].transform;core=bones["Core"];
            parts=Array.ConvertAll(data.names,n=>bones[n]);
            images=new Sprite[data.sprites.Length];
            back=Layer("Trail",3);front=Layer("Strike",58);
            for(int i=0;i<images.Length;i++){
                var t=data.sprites[i];
                if(t.px<0||t.px>t.w||t.py<0||t.py>t.h)continue;
                images[i]=Sprite.Create(pages[t.sheet],new Rect(t.x,t.y,t.w,t.h),new Vector2(t.px/(float)t.w,1-t.py/(float)t.h),P,0,SpriteMeshType.FullRect);
            }
            Sample(Move.Idle,0);
            idlePelvisX=transform.InverseTransformPoint(pelvis.position).x;
        }
        float idlePelvisX;
        void Awake(){Prepare();}
        void OnDestroy(){
            if(ash){if(Application.isPlaying)Destroy(ash);else DestroyImmediate(ash);}
            if(sparkSprite)Destroy(sparkSprite);
            if(images!=null)foreach(var s in images)if(s){
                if(Application.isPlaying)Destroy(s);else DestroyImmediate(s);
            }
        }
        [Header("Defeat")]
        public Shader dissolveShader;
        public const float DefeatDuration=5.6f;
        Material ash;
        Vector3[] fromPositions;
        Quaternion[] fromRotations;
        SpriteRenderer[] motes;
        readonly Dictionary<string,Transform> joints=new Dictionary<string,Transform>();
        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static Quaternion Z(float a)=>Quaternion.Euler(0,0,a);

        public void BeginDefeat(){
            Prepare();
            enabled=false;
            previewLoop=false;
            if(rays!=null)foreach(var r in rays)r.enabled=false;
            fromPositions=new Vector3[parts.Length];
            fromRotations=new Quaternion[parts.Length];
            Vector3 anchor=pelvis.position;
            for(int i=0;i<parts.Length;i++){
                var tr=parts[i].transform;
                joints[tr.name]=tr;
                fromPositions[i]=tr.localPosition;
                fromRotations[i]=tr.localRotation;
            }
            Sample(Move.Idle,0);
            var shift=Vector3.right*(anchor.x-pelvis.position.x);
            transform.position+=shift;
            for(int i=0;i<parts.Length;i++)
                if(parts[i].transform.parent==transform)fromPositions[i]-=transform.InverseTransformVector(shift);
            if(dissolveShader)ash=new Material(dissolveShader);
            if(!sparkSprite){
                var white=Texture2D.whiteTexture;
                sparkSprite=Sprite.Create(white,new Rect(0,0,white.width,white.height),Vector2.one*.5f,white.width);
            }
            motes=new SpriteRenderer[68];
            for(int i=0;i<motes.Length;i++){
                var r=Layer("Ash "+i,55);
                r.sprite=sparkSprite;
                r.sharedMaterial=parts[0].sharedMaterial;
                r.enabled=false;
                motes[i]=r;
            }
            SampleDefeat(0);
        }

        // Local rig coordinates are pixels, facing left. The weapon has a separate
        // root so the blade can stay on the floor as the fingers release the haft.
        public void SampleDefeat(float t){
            float settle=Ease(t,0,.36f), kneel=Ease(t,.38f,1.32f);
            float bow=Ease(t,1.48f,2.44f), release=Ease(t,2.56f,2.78f);
            float rest=Ease(t,2.83f,3.28f);
            float lean=-9*Mathf.Sin(settle*Mathf.PI)+17*kneel+30*bow-12*rest;
            pelvis.localPosition=new Vector3(-3*kneel,30-10*kneel-.8f*Mathf.Sin(kneel*Mathf.PI),0)/P;
            joints["LThigh"].localRotation=Z(-51*kneel);
            joints["LShin"].localRotation=Z(59*kneel);
            joints["LBoot"].localRotation=Z(-8*kneel);
            joints["RThigh"].localRotation=Z(-41*kneel);
            joints["RShin"].localRotation=Z(115*kneel);
            joints["RBoot"].localRotation=Z(-35*kneel);
            torso.localRotation=Z(lean);
            torso.localPosition=Vector3.up*((5-5*bow+4*rest)/P);
            joints["Head"].localRotation=Z(16*Ease(t,.22f,1.1f)+6*rest-8*bow);
            joints["ScarfUpper"].localRotation=Z(-lean-19*kneel);
            joints["ScarfLower"].localRotation=Z(-lean-23*kneel);
            joints["LUpper"].localRotation=Z(-lean+13*kneel+20*bow);
            joints["LForearm"].localRotation=Z(-28*kneel);
            joints["RShoulder"].localPosition=new Vector3(5-3*bow,22-5*bow,0)/P;
            joints["RUpper"].localRotation=Z(-lean+9*kneel+2*bow-8*rest);
            joints["RForearm"].localRotation=Z(-20*kneel-21*bow-24*rest);
            hand.localRotation=Z(15*kneel+18*bow+18*rest);
            var grip=transform.InverseTransformPoint(hand.position)*P;
            // Lowest corner of the axe head is 36 px along and 12 px below the grip.
            float angle=-Mathf.Asin(Mathf.Clamp(grip.y/38f,0,1))*Mathf.Rad2Deg+18.4f;
            float held=Mathf.Max(-36,angle);
            float laid=Mathf.Lerp(held,13.5f,release);
            float floor=12*Mathf.Cos(laid*Mathf.Deg2Rad)-36*Mathf.Sin(laid*Mathf.Deg2Rad);
            axe.localRotation=Z(laid);
            axe.localPosition=new Vector3(grip.x,Mathf.Max(floor,grip.y*(1-release)),0)/P;
            if(rest==0)laidX=grip.x;
            if(release>=1)axe.localPosition=new Vector3(laidX,3.3f,0)/P;
            if(settle<1){
                for(int i=0;i<parts.Length;i++){
                    var tr=parts[i].transform;
                    tr.localPosition=Vector3.Lerp(fromPositions[i],tr.localPosition,settle);
                    tr.localRotation=Quaternion.Slerp(fromRotations[i],tr.localRotation,settle);
                }
            }
            float fade=Ease(t,3.05f,5.25f);
            if(ash)ash.SetFloat("_Dissolve",fade);
            foreach(var r in parts){
                if(r.transform==axe)continue;
                if(ash&&r.sharedMaterial!=ash)r.sharedMaterial=ash;
                r.color=new Color(1,1,1,1-fade*(ash ? .65f : 1));
                r.enabled=fade<1;
            }
            for(int i=0;i<motes.Length;i++){
                var r=motes[i];
                float age=(t-3.12f-(i*29%71)*.025f)/(.55f+.08f*(i%4));
                r.enabled=age>0&&age<1;
                if(!r.enabled)continue;
                float x=(i*13%37)-23+age*(9+5*Mathf.Sin(i+age*4));
                float y=6+(i*19%39)+age*(13+i%16);
                r.transform.localPosition=new Vector3(Mathf.Round(x),Mathf.Round(y),0)/P;
                r.transform.localScale=Vector3.one*((i%5==0?2:1)/P);
                r.color=new Color(.65f,.84f,1,.87f*Mathf.Sin(age*Mathf.PI));
            }
        }
        float laidX;
        void DrawLayer(SpriteRenderer sr,int id){
            sr.enabled=id>=0;if(id<0)return;
            var t=data.sprites[id];
            var sprite=Get(id);sr.sprite=sprite;
            sr.transform.localPosition=new Vector3(sprite.pivot.x-t.px,t.py-t.h+sprite.pivot.y,0)/P;
        }
        public void Sample(Move move,int frame){
            frame=Mathf.Clamp(frame,0,LastFrame(move));
            var pose=data.tracks[(int)TrackOf(move)].frames[SourceFrame(move,frame)]; OffsetPixels=pose.dx;
            for(int i=0;i<parts.Length;i++){
                var b=pose.bones[i];var s=parts[i];var tr=s.transform;
                tr.SetLocalPositionAndRotation(new Vector3(b.x,b.y,0)/P,Quaternion.Euler(0,0,b.z));
                tr.localScale=new Vector3(b.sx,b.sy,1);
                s.sprite=Get(b.s);s.sortingOrder=b.ord;
                s.color=new Color(1,1,1,b.a);
            }
            bool effects=ShowsEffects(move,frame);
            DrawLayer(back,effects?pose.bg:-1);DrawLayer(front,effects?pose.fg:-1);
            if(move==Move.Vines){
                // Track đỏ có vân lửa vẽ sẵn trên thân: nhuộm cả người sang xanh lá để không nhầm với đòn bổ lửa.
                float glow=Mathf.Clamp01(Mathf.Min(frame/5f,(64-frame)/10f));
                var tint=Color.Lerp(Color.white,new Color(.22f,1f,.5f),glow);
                foreach(var part in parts)part.color=new Color(tint.r,tint.g,tint.b,part.color.a);
            }
            Frame=frame;Current=move;
            PoseChanged?.Invoke(move,frame);
        }
        public bool TryMove(Move move){
            if(IsStunned||Current!=Move.Idle||move==Move.Idle)return false;
            if (move == Move.Yellow)
            {
                if (!counterPlayer) counterPlayer = FindAnyObjectByType<CharacterContext>();
                dashSfxPlayed = false;
                returnDashSfxPlayed = false;
            }
            if (move==Move.Green){
                if(Time.time<available)return false;
                available=Time.time+counterCooldown;
            }
            clock=0;Sample(move,0);return true;
        }
        // Call only when a player attack is detected. The preview triggers Green directly.
        public bool TryCounter(){
            return !IsStunned&&Current==Move.Idle&&Time.time>=available&&UnityEngine.Random.value<counterChance&&TryMove(Move.Green);
        }
        [ContextMenu("Red • Fire waves")] void Red(){if(Application.isPlaying)TryMove(Move.Red);}
        [ContextMenu("Yellow • Twin slash")] void Yellow(){if(Application.isPlaying)TryMove(Move.Yellow);}
        [ContextMenu("Green • Thorn backstep")] void Green(){if(Application.isPlaying)TryMove(Move.Green);}
        const int ChargeFrame=11;   // khung cuối trước khi lướt đi
        bool dashSfxPlayed, returnDashSfxPlayed;
        void Update(){
            if(IsStunned){
                recovery+=Time.deltaTime;
                if(recovery>=stunSeconds){
                    StaggerPose(stunSeconds);
                    AnimateFlash(1);
                    transform.position=recoilEnd;
                    IsStunned=false;
                    clock=0;
                    Sample(Move.Idle,0);
                }else StaggerPose(recovery);
                return;
            }
            clock+=Time.deltaTime;
            int frame=Mathf.FloorToInt(clock*30+.0001f);
            if(Current==Move.Yellow&&frame>ChargeFrame){
                // Dừng ở tư thế nạp, đổi qua lại hai khung cuối để ánh rìu vẫn lấp lánh.
                int resumed=Mathf.FloorToInt((clock-yellowChargeHold)*30+.0001f);
                if (resumed > ChargeFrame)
                {
                    if (!dashSfxPlayed)
                    {
                        dashSfxPlayed = true;
                        GameAudioManager.Instance?.PlayBossFinalShadowDash(); // Phát đúng lúc bắt đầu lướt
                    }
                    frame = resumed;
                }
                else
                {
                    frame = ChargeFrame - frame / 3 % 2;
                }
            }
            int n=LastFrame(Current);
            if(Current==Move.Idle){
                if(turnInPreview&&frame>=15){
                    turnInPreview=false;
                    if(previewLoop){
                        var scale=transform.localScale;
                        scale.x=-scale.x;
                        transform.localScale=scale;
                    }
                }
                if(previewLoop&&frame>=30&&TryMove((Move)(preview%3))){preview++;return;}
                frame%=n;
            }else if(frame>=n){
                int distance=data.tracks[(int)TrackOf(Current)].frames[SourceFrame(Current,n)].dx;
                transform.position=transform.TransformPoint(new Vector3(distance/P,0,0));
                // Alternate preview directions so repeated backsteps stay within the stage.
                turnInPreview=previewLoop&&Current==Move.Green;
                clock=0;Sample(Move.Idle,0);return;
            }
            if (frame != Frame)
            {
                Sample(Current, frame);
                if (Current == Move.Yellow && frame >= 32 && !returnDashSfxPlayed)
                {
                    returnDashSfxPlayed = true;
                    GameAudioManager.Instance?.PlayBossFinalShadowDash();
                }
            }
            CheckDashCounter();
        }
    }
}
