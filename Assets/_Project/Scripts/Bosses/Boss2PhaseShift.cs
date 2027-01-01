using System;
using UnityEngine;
using System.Collections.Generic;

namespace Woodcutter.Bosses
{
    // All local art positions are in the same 32 PPU space as the two source rigs.
    [DefaultExecutionOrder(240)]
    public sealed class Boss2PhaseShift : MonoBehaviour
    {
        public Boss2Struggle first;
        public Animator second;
        public AnimationClip landing;
        public Sprite axe, fist;
        public Material ash;
        public event Action ShadowReady;
        public bool Ready { get; private set; }
        public bool Shifting { get; private set; }
        public int Frame { get; private set; }
        const int End=147;
        float elapsed;
        const float P=32f;
        sealed class Joint
        {
            public SpriteRenderer sr;
            public Transform tr;
            public Sprite sprite;
            public Vector3 pos;
            public Quaternion q;
            public Material old;
            public int order;
            public Joint(SpriteRenderer r) { sr=r; tr=r.transform; old=r.sharedMaterial; Save(); }
            public void Save() { pos=tr.localPosition; q=tr.localRotation; sprite=sr.sprite; order=sr.sortingOrder; }
            public void RestorePose() { tr.localPosition=pos; tr.localRotation=q; sr.sprite=sprite; sr.sortingOrder=order; }
        }
        readonly List<Joint> one=new List<Joint>(),two=new List<Joint>();
        readonly Dictionary<string,Joint> byName=new Dictionary<string,Joint>();
        MaterialPropertyBlock block;
        readonly Vector2[] eyes = {new Vector2(-66,150),new Vector2(69,150),new Vector2(2,190)};
        readonly Color32[] colors = {new Color32(255,71,56,255),new Color32(255,184,43,255),new Color32(61,255,166,255)};
        static readonly Color32 Ice=new Color32(140,235,255,255),White=new Color32(247,255,255,255),Ink=new Color32(10,15,29,255);
        SpriteRenderer weapon,hand,fx;
        Transform core;
        Color32[] pixels;
        Texture2D texture;
        Sprite canvas;
        const int W=448,H=272;
        static float S(float f,float a,float b) {return Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,f));}
        static Vector3 Pt(float x,float y) {return new Vector3(Mathf.Round(x),Mathf.Round(y),0)/P;}
        static Vector2 Polar(float a,float r) {return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;}
        static float R(int i) {unchecked{uint x=(uint)(i*134775813+1);x^=x>>13;x*=1597334677u;x^=x>>16;return (x&65535)/65535f;}}
        void Awake()
        {
            if(!first||!second||!ash||!landing||!fist||!axe) {Debug.LogError("Incomplete Boss2 phase references.",this);enabled=false;return;}
            block=new MaterialPropertyBlock();
            foreach(var r in first.transform.Find("Base").GetComponentsInChildren<SpriteRenderer>(true)){
                if(r.name=="Exposed core"||r.name=="Clash sparks")continue;
                var j=new Joint(r);one.Add(j);byName[r.name]=j;
            }
            foreach(var r in second.GetComponentsInChildren<SpriteRenderer>(true)){
                if(r.name=="Axe")continue;
                two.Add(new Joint(r));
                if(r.name=="RHand")hand=r;
                if(r.name=="Core")core=r.transform;
            }
            weapon=new GameObject("Resting axe").AddComponent<SpriteRenderer>();
            weapon.transform.SetParent(second.transform,false);
            weapon.sprite=axe;weapon.flipY=true;weapon.sortingOrder=hand.sortingOrder-1;
            weapon.sortingLayerID=hand.sortingLayerID;
            weapon.transform.localRotation=Quaternion.Euler(0,0,-37);
            weapon.transform.localScale=Vector3.one*.775f;
            weapon.enabled=false;
            second.gameObject.SetActive(false);
            first.PhaseCleared+=Begin;
        }
        void OnDestroy()
        {
            if(first)first.PhaseCleared-=Begin;
            ReleaseFx();
        }
        void ReleaseFx()
        {
            if(fx)Destroy(fx.gameObject);
            if(canvas)Destroy(canvas);
            if(texture)Destroy(texture);
            pixels=null;
        }
        void Begin()
        {
            if(Ready||Shifting)return;
            Shifting=true;
            elapsed=0;
            // Struggle.Finish() restores idle before raising PhaseCleared. Use the
            // last rendered pose to keep the wrists locked through the impact.
            first.GetComponent<Animator>().enabled=false;
            var aim=first.GetComponent<Boss2SpearAim>();if(aim)aim.enabled=false;
            foreach(var j in one){j.RestorePose();j.sr.sharedMaterial=ash;}
            pixels=new Color32[W*H];
            texture=new Texture2D(W,H,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            canvas=Sprite.Create(texture,new Rect(0,0,W,H),new Vector2(.5f,8f/H),P,0,SpriteMeshType.FullRect);
            fx=new GameObject("Soul trails").AddComponent<SpriteRenderer>();
            fx.transform.SetParent(transform,false);fx.sprite=canvas;fx.sortingOrder=80;
            fx.sortingLayerID=hand.sortingLayerID;
            Frame=-1;
            Draw(0);
        }
        void LateUpdate()
        {
            if(Ready){
                var info=second.GetCurrentAnimatorStateInfo(0);
                bool idle=info.IsName("Idle")&&!second.IsInTransition(0);
                weapon.enabled=idle;
                if(idle)HoldAxe();
                return;
            }
            if(!Shifting){
                if(first.CoreOpen)foreach(var j in one)j.Save();
                return;
            }
            int k=Mathf.FloorToInt(elapsed*30+.0001f);
            elapsed+=Time.deltaTime;
            if(k>=End){
                if(Frame<End-1)Draw(End-1);
                foreach(var j in two){j.sr.sharedMaterial=j.old;j.sr.SetPropertyBlock(null);}
                second.enabled=true;second.Play("Idle",0,0);second.Update(0f);
                HoldAxe();
                ReleaseFx();
                Frame=End;Ready=true;Shifting=false;
                ShadowReady?.Invoke();
            }else if(k!=Frame)Draw(k);
        }
        void HoldAxe()
        {
            hand.sprite=fist;
            var p=second.transform.InverseTransformPoint(hand.transform.position);
            weapon.transform.localPosition=p;
            weapon.enabled=true;
        }
        void Shade(SpriteRenderer s,float cut,Color32 c,float energy,float flash)
        {
            block.Clear();block.SetColor("_Edge",c);block.SetFloat("_Cut",cut);
            block.SetFloat("_Flash",flash);block.SetFloat("_Power",energy);
            block.SetMatrix("_WorldToRig",transform.worldToLocalMatrix);
            s.SetPropertyBlock(block);
        }
        void BreakApart(int f)
        {
            float impact=S(f,3,10)*(1-S(f,10,19)),release=S(f,5,24),drop=S(f,22,52);
            float tremble=f<25?Mathf.Sin(f*2.35f)*1.4f:0;
            foreach(var j in one){
                string n=j.tr.name;
                int group=n=="Warrior"||n.StartsWith("L")?0:n=="Hunter"||(n.StartsWith("R")&&n!="Root")?1:n=="Elder"||n=="Root"||n=="Slam"?2:3;
                bool face=n=="Warrior"||n=="Hunter"||n=="Elder";
                float side=group==0?-1:1;
                float cut=S(f,17,84)*1.19f-.09f;
                if(face)cut=S(f,29,63)*1.14f-.08f;
                if(n=="Slam")cut=S(f,18,71)*1.19f-.09f;
                if(n=="Root"||n=="Base")cut=S(f,32,85)*1.18f-.11f;
                Color32 c=group==3?Ice:colors[group];
                Shade(j.sr,cut,c,1-S(f,18,48),.72f*(1-S(f,0,5)));
                if(face){
                    float dx=group==2?0:side*(7*impact+11*release);
                    j.tr.localPosition=j.pos+Pt(dx,6*impact+release*(group==2?10:4)+17*drop+tremble);
                    j.tr.localRotation=j.q*Quaternion.Euler(0,0,group==2?0:side*(9*release+8*drop));
                }else if(n=="Chest"){
                    j.tr.localPosition=j.pos+Pt(tremble,6*impact+3*release-18*drop);
                }else if(n=="Slam"){
                    j.tr.localRotation=j.q*Quaternion.Euler(0,0,-29*impact-11*release-39*drop);
                }else if(n.EndsWith("Upper")||n.EndsWith("Forearm")||n.EndsWith("Hand")){
                    bool fore=n.EndsWith("Forearm"),upper=n.EndsWith("Upper");
                    float k=S(f,upper?5:fore?7:9,upper?20:fore?24:26);
                    float dest=side*(upper?27:fore?-32:14);
                    float rot=Mathf.Lerp(Mathf.DeltaAngle(0,j.q.eulerAngles.z),dest,k);
                    rot+=side*(upper?-63:fore?13:-33)*drop;
                    j.tr.localRotation=Quaternion.Euler(0,0,rot);
                }
            }
            if(f<=33){
                for(int i=0;i<3;i++){
                    var h=byName[i==0?"Warrior":i==1?"Hunter":"Elder"];
                    Vector3 offset=i==0?Pt(-9,35):i==1?Pt(10,37):Pt(1,58);
                    eyes[i]=transform.InverseTransformPoint(h.tr.TransformPoint(offset))*P;
                }
            }
        }
        void Form(int f)
        {
            if(!second.gameObject.activeSelf){
                second.enabled=false;second.gameObject.SetActive(true);
                foreach(var j in two)j.sr.sharedMaterial=ash;
            }
            float rise=S(f,116,145);
            landing.SampleAnimation(second.gameObject,Mathf.Lerp(41,60,rise)/30f);
            HoldAxe();
            float cut=1.07f-1.16f*S(f,94,123);
            foreach(var j in two)Shade(j.sr,cut,Ice,S(f,103,120),.34f*S(f,98,105)*(1-S(f,105,114)));
            weapon.color=new Color(1,1,1,S(f,109,121));
        }
        void Dot(int x,int y,Color32 c,float a=1,int size=1)
        {
            x+=W/2;y+=8;
            if(x<0||y<0||x+size>W||y+size>H||a<=0)return;
            c.a=(byte)(255*Mathf.Clamp01(a));
            for(int dy=0;dy<size;dy++)for(int dx=0;dx<size;dx++){
                int index=(y+dy)*W+x+dx;
                if(c.a>=pixels[index].a)pixels[index]=c;
            }
        }
        void D(Vector2 q,Color32 c,float a=1,int s=1){Dot(Mathf.RoundToInt(q.x),Mathf.RoundToInt(q.y),c,a,s);}
        void Line(Vector2 a,Vector2 b,Color32 c,float opacity,int size=1)
        {
            int count=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)));
            for(int i=0;i<=count;i++)D(Vector2.Lerp(a,b,i/(float)count),c,opacity,size);
        }
        void Star(Vector2 p,int r,Color32 c,float opacity)
        {
            if(opacity<=0||r<=0)return;
            int u=Mathf.RoundToInt(p.x),v=Mathf.RoundToInt(p.y);
            for(int j=-r;j<=r;j++)for(int i=-r;i<=r;i++){
                float d=Mathf.Sqrt(i*i+j*j)/r;
                if(d>=1)continue;
                float m=1-d;
                Dot(u+i,v+j,c,m*m*opacity*.82f);
                if(Mathf.Abs(i)*2+Mathf.Abs(j)<r*.44f)Dot(u+i,v+j,White,opacity);
                if(i==0||j==0)Dot(u+i,v+j,White,m*opacity);
            }
        }
        void Sparks(Vector2 p,float age,int count,float life,Color32 c,float speed)
        {
            if(age<0||age>life)return;
            for(int j=0;j<count;j++){
                float f=age/life,u=(1-(1-f)*(1-f)),r=R(5*j+15),a=j*2.4f;
                Vector2 dir=Polar(a,(.28f+r)*speed);
                Vector2 tip=p+u*dir-Vector2.up*(f*f*speed*.43f);
                if(tip.y<0)continue;
                Line(tip,tip-dir*.13f*(1-f),j%3==0?White:c,1-f*f,j%6==0?2:1);
            }
        }
        Vector2 Path(int j,float t)
        {
            var start=eyes[j];
            var mid=new Vector2(0,93);
            float a=j==0?2.65f:j==1?.42f:1.5f;
            float u=S(t,0,.38f), spiral=S(t,.25f,1);
            float angle=a+spiral*4.3f;
            Vector2 ring=mid+new Vector2((j==2?89:143)*Mathf.Cos(angle),(j==2?130:94)*Mathf.Sin(angle))*(1-spiral);
            return Vector2.Lerp(start,ring,u);
        }
        void Wisps(int f)
        {
            for(int j=0;j<3;j++){
                float t=(f-31-j*3)/(49f-3*j);
                var c=colors[j];var p=Path(j,t);
                if(t<0){Star(p,14,c,S(f,14,30));continue;}
                if(t>1.4f)continue;
                float power=1-S(t,.98f,1.15f);
                for(int i=0;i<84;i++){
                    float tail=i/84f,z=t-tail*.32f;
                    if(z<0||z>1)continue;
                    var q=Path(j,z);var b=Path(j,z-.005f);
                    var tangent=(q-b).normalized;
                    Vector2 n=new Vector2(-tangent.y,tangent.x);
                    float width=(1-tail)*3.3f;
                    for(int h=-4;h<=4;h++)if(Mathf.Abs(h)<width+.8f)
                        Line(q+n*h,b+n*h,h==0&&i<30?White:c,1-tail);
                    Vector2 curl=n*(7+4*Mathf.Sin(tail*9+t*12))*Mathf.Sin(tail*4.1f);
                    Line(q+curl,b+curl,c,(1-tail)*.84f);
                    if(i%2==0)D(q+n*((R(i+f/3)-.5f)*29),i%3==0?White:c,1-tail,2);
                }
                Star(p,21,c,power);Star(p,9,White,power);
            }
        }
        void Draw(int f)
        {
            Frame=f;
            Array.Clear(pixels,0,pixels.Length);
            if(f<85)BreakApart(f);
            else if(first.gameObject.activeSelf)first.gameObject.SetActive(false);
            if(f>=94)Form(f);
            var src=new Vector2(1,70);
            float drop=S(f,85,103);
            Vector2 p=Vector2.Lerp(src,new Vector2(0,93),S(f,9,66));
            p=Vector2.Lerp(p,new Vector2(-6,37),drop);
            if(f>=103)p=transform.InverseTransformPoint(core.position)*P;
            if(f<20){
                float k=1-S(f,3,17);
                var diag=new Vector2(48,35);
                Line(src-diag,src+diag,Ice,k,3);
                Line(src-diag,src+diag,White,k);
                Sparks(src,f,54,18,Ice,94);
            }
            if(f>3&&f<52){
                float fade=1-S(f,19,52);
                for(int j=0;j<13;j++){
                    var dir=Polar(j*.483f,1);Vector2 a=src;
                    for(int k=1;k<=12;k++){
                        float d=k*9*S(f,3,18);
                        Vector2 b=src+d*dir+new Vector2((R(j*66+k)-.5f)*13,(R(k*99+j)-.5f)*16)*S(f,3,16);
                        if(b.y<8)break;
                        Line(a,b,k>5?Ice:White,fade*(1-k/14f),k<4?2:1);a=b;
                    }
                }
            }
            if(f>=18&&f<126){
                // Coarse splinters detach first, then run into the same point as the light.
                for(int i=1;i<=780;i++){
                    float age=f-18-R(i)*46,u=age/(22+R(i*13)*21);
                    if(u<=0||u>1)continue;
                    float side=R(2*i+61)*2-1;
                    Vector2 origin=new Vector2(side*160,5+R(i*19+7)*(176-107*Mathf.Abs(side)));
                    if(i%5==0)origin.y=6;
                    Vector2 v=Vector2.Lerp(origin,p,S(u,.28f,1));
                    v+=new Vector2(side*30,38+R(i*21)*46)*Mathf.Sin(u*Mathf.PI);
                    float a=S(u,0,.25f)*(1-S(u,.75f,1));
                    var color=i%12==0?colors[i%5%3]:i%7==0?Ice:Ink;
                    int sz=i%6==0?3:i%2+1;
                    D(v,color,a,sz);if(i%4==0)D(v+new Vector2(1,2),color,a*.76f,sz);
                }
            }
            Wisps(f);
            float flash=1-S(f,0,7)+S(f,72,80)*(1-S(f,80,90));
            Star(p,Mathf.RoundToInt(17+flash*47+6*Mathf.Sin(.3f*f)),Ice,1-S(f,110,131));
            if(f<80){
                float size=12+5*Mathf.Sin(f*.22f);
                for(int s=-1;s<=1;s+=2){
                    var tip=p+new Vector2(s*size,0);
                    Line(p+Vector2.up*(size*1.58f),tip,Ice,.94f);
                    Line(tip,p-Vector2.up*(size*1.58f),Ice,.94f);
                }
            }
            if(f>=80){
                Sparks(new Vector2(0,93),f-80,72,23,Ice,129);
                if(f<90){
                    float w=128*(1-S(f,80,90));
                    Line(p-Vector2.right*w,p+Vector2.right*w,White,.92f);
                }
            }
            if(f>=90&&f<139){
                float t=f-104;
                if(t>=0){
                    Sparks(new Vector2(0,2),t,62,23,Ice,82);
                    for(int z=-1;z<=1;z+=2){
                        float r=106*(1-(1-Mathf.Min(1,t/23))*(1-Mathf.Min(1,t/23)));
                        Line(new Vector2(z*r*.45f,1),new Vector2(z*r,1),Ice,1-S(t,5,23),2);
                    }
                }
                for(int i=0;i<370;i++){
                    float u=(f-90-R(23*i)*25)/22;
                    if(u<0||u>1)continue;
                    float a=i*2.4f+u*3,r=(1-u)*(42+R(i+70)*31);
                    Vector2 b=new Vector2(Mathf.Cos(a)*r,u*78+Mathf.Sin(a)*r*.22f);
                    if(b.y>=0)D(b,i%6==0?Ice:Ink,Mathf.Sin(u*3.14159f)*.79f,i%3+1);
                }
            }
            if(f>=118&&f<136){
                var tip=transform.InverseTransformPoint(weapon.transform.TransformPoint(Pt(44,-15)));
                Star((Vector2)tip*P,12,Ice,Mathf.Sin((f-118)*Mathf.PI/18));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }
    }
}
