using UnityEngine;
using Woodcutter.Core;
using Woodcutter.Player;
using Woodcutter.Data;
using System;
using System.Collections.Generic;
using Move = Woodcutter.Bosses.ShadowStoneMoves.Move;

namespace Woodcutter.Bosses
{
    // One encounter owns one stationary rig and one mobile rig. Use a flat arena at 32 PPU.
    [DefaultExecutionOrder(300), RequireComponent(typeof(Boss2PhaseShift))]
    public sealed class Boss2Battle : MonoBehaviour, IDamageable
    {
        public ShadowStoneMoves mobilePrefab;
        public CharacterContext target;
        [Tooltip("Boss2Stats: máu, nhịp nghỉ, nửa sau, lùi né, choáng, sóng rễ.")]
        public Boss2StatsSO stats;
        [Min(6)] public float arenaHalfWidth = 9;
        [Tooltip("Coil_0..Coil_12 trong SPR_Boss2_ThornCoil, từ thấp đến cao.")]
        public Sprite[] rootSpikeFrames;
        [Tooltip("MAT_Boss2Enrage cho 13 mảnh cơ thể khi máu còn 50%.")]
        public Material flashMaterial;
        [Header("Hiệu ứng nửa sau mỗi giai đoạn")]
        public Sprite fireballSprite;
        public Sprite spearSprite;
        public Sprite fireDropSprite;
        public Sprite shootSprite;
        public Sprite motherRootSprite;
        public Sprite floorGlowSprite;
        public int ShadowMaxHP => S.phase2Health;
        Boss2StatsSO S => stats ? stats : (fallbackStats ? fallbackStats : fallbackStats=ScriptableObject.CreateInstance<Boss2StatsSO>());
        Boss2StatsSO fallbackStats;
        public event Action Defeated;
        public event Action<int> HealthChanged;
        public Boss2PhaseShift Shift { get; private set; }
        public ShadowStoneMoves Shadow { get; private set; }
        public int HP { get; private set; }
        public bool Won { get; private set; }
        public int Parries { get; private set; }
        public float StruggleTime { get; private set; }
        public string ActionName { get; private set; } = "Idle";
        public int Tick { get; private set; }
        public float BodyX => pelvis ? pelvis.position.x : transform.position.x;
        public float RingX => transform.position.x;
        Boss2Struggle first;
        Animator animator;
        Boss2SpearAim aim;
        Boss2FireballLauncher launcher;
        PlayerHealth health;
        Collider2D playerBox;
        readonly List<Rigidbody2D> shots = new List<Rigidbody2D>();
        SpriteRenderer[] shadowParts;
        readonly List<SpriteRenderer> vines=new List<SpriteRenderer>();
        Transform rootWave;int rootSorting;
        SpriteRenderer palm;
        float impactX, vineHeight;
        bool spreading;
        float rootClock;
        bool rootsStarted;
        Transform pelvis;
        BoxCollider2D hurt;
        float wait=.65f, death, lastReaction=-10;
        int used, cycle, hitMask, previousFrame;
        bool busy, struggling, reacting;
        Move lastMove=Move.Idle;
        // Giai đoạn 1: 0 = ném cầu lửa, 1 = ném giáo, 2 = sóng rễ.
        // Dưới nửa máu thêm: 3 = mưa lửa, 4 = hai giáo, 5 = rễ mẹ. Chiêu i dùng animation Arts[i%3].
        static readonly string[] Arts={"FireRain","Throw","Slam"};
        const int SkyFire=3, TwinSpear=4, MotherRoot=5;
        int forcedArt=-1;
        Boss2Hazards hazards;
        float skyClock, lastDropX; int skyCount;
        int lastArt=-1, chained=-1, movesBeforeStruggle=3;
        bool doubleWave;
        float farTime, closeTime, airTime;

        // Đếm người chơi đứng xa / áp sát / nhảy bao lâu, giảm dần để chỉ nhớ vài giây gần nhất.
        void TrackPlayerStyle(float dt){
            float d=Mathf.Abs(target.transform.position.x-RingX);
            bool air=playerBox.bounds.min.y>transform.position.y+.3f;
            float decay=Mathf.Exp(-dt/4f);
            farTime=farTime*decay+(d>6?dt:0);
            closeTime=closeTime*decay+(d<3?dt:0);
            airTime=airTime*decay+(air?dt:0);
        }

        int PickArt(float distance){
            if(cycle==0&&used==0)return 0;
            var w=new float[3];
            w[0]=1+airTime*.8f;                                  // nhảy nhiều → tay đỏ
            w[1]=(distance>4.4f?1.6f:.6f)+farTime*.8f;           // đứng xa → tay vàng
            w[2]=(distance<4.4f?1.6f:.6f)+closeTime*.8f;         // áp sát → tay xanh
            if(lastArt>=0)w[lastArt%3]=0;                        // không ra 1 tay 2 lần liền
            float r=UnityEngine.Random.value*(w[0]+w[1]+w[2]);
            int arm=lastArt%3==2?0:2;
            for(int i=0;i<3;i++){if((r-=w[i])<0){arm=i;break;}}
            return WithUpgrade(arm);
        }

        // Dưới nửa máu, mỗi tay có upgradedArtChance (60%) ra đòn nâng cấp, còn lại ra đòn gốc.
        // Rễ mẹ còn sống thì tay xanh chỉ ra sóng rễ, vì mỗi lúc chỉ có một rễ mẹ.
        int WithUpgrade(int arm){
            if(!Enraged||UnityEngine.Random.value>=S.upgradedArtChance)return arm;
            return arm+3==MotherRoot&&hazards.Mother?arm:arm+3;
        }

        void Start(){
            Shift=GetComponent<Boss2PhaseShift>();
            first=Shift.first;
            first.Configure(S.phase1Health,S.coreOpenSeconds);
            animator=first.GetComponent<Animator>();
            aim=first.GetComponent<Boss2SpearAim>();
            launcher=first.GetComponent<Boss2FireballLauncher>();
            startingHealth=first.Health;
            first.HealthChanged+=OnFirstHealthChanged;
            PrepareRoots();
            hazards=new GameObject("Hazards").AddComponent<Boss2Hazards>();
            hazards.transform.SetParent(transform,false);
            hazards.dropSprite=fireDropSprite;hazards.shootSprite=shootSprite;
            hazards.flameSprite=fireballSprite;hazards.spearSprite=spearSprite;hazards.motherSprite=motherRootSprite;hazards.glowSprite=floorGlowSprite;
            hazards.material=rootMaterial;hazards.sortingLayer=rootSorting;
            hazards.Strike=HazardHit;
            aim.FloorY=transform.position.y;
            launcher.Launched+=Track;
            Shift.ShadowReady+=Awaken;
            HP=S.phase2Health;
            if(!target)target=FindAnyObjectByType<CharacterContext>();
            Bind();
        }

        void Bind(){
            if(!target)return;
            health=target.GetComponent<PlayerHealth>();
            playerBox=target.GetComponent<Collider2D>();
            aim.Target=target.transform;
            if(Shadow)Shadow.counterPlayer=target;
        }

        void Track(Rigidbody2D shot)=>shots.Add(shot);
        void OnDestroy(){
            if(fallbackStats)Destroy(fallbackStats);
            if(first)first.HealthChanged-=OnFirstHealthChanged;
            if(enrageMaterial)Destroy(enrageMaterial);
            if(launcher)launcher.Launched-=Track;
            if(Shift)Shift.ShadowReady-=Awaken;
        }

        /// <summary>Phòng tập: ép chiêu giai đoạn 1 kế tiếp (0–5, xem Arts), bất kể máu.</summary>
        public void ForceArt(int art)=>forcedArt=Mathf.Clamp(art,0,5);

        bool HazardHit(Vector2 source,DamageType type)=>health.TakeDamage(new DamageData(S.damage,type,source,
            ((Vector2)target.transform.position-source).normalized,3,gameObject));

        // Lửa con: cứ skyFireAimEvery ngọn thì 1 ngọn nhắm người chơi, còn lại rải khắp sân, không trùng chỗ ngọn trước.
        void RainFire(float dt){
            if(!launcher.Glowing)return;
            skyClock-=dt;
            if(skyClock>0)return;
            skyClock+=S.skyFireInterval;
            float reach=arenaHalfWidth-.4f, x;
            if(skyCount++%S.skyFireAimEvery==0)x=target.transform.position.x;
            else{
                x=RingX+UnityEngine.Random.Range(-reach,reach);
                if(Mathf.Abs(x-lastDropX)<2)x+=x>RingX?-3:3;
            }
            lastDropX=Mathf.Clamp(x,RingX-reach,RingX+reach);
            hazards.SpawnDrop(lastDropX,transform.position.y,S.skyFireWarn);
        }

        void Awaken(){
            hazards.Clear();
            Shift.enabled=false;
            Shift.second.gameObject.SetActive(false);
            Shadow=Instantiate(mobilePrefab,transform);
            Shadow.transform.localPosition=Vector3.zero;
            Shadow.previewLoop=false;
            Shadow.counterPlayer=target;
            Shadow.counterChance=S.counterChance;
            Shadow.counterCooldown=S.counterCooldown;
            Shadow.stunSeconds=S.stunSeconds;
            Shadow.counterGap=S.counterGap;
            Shadow.yellowChargeHold=S.yellowChargeHold;
            Shadow.DashCountered+=(cut,point)=>{ Parries++; wait=S.afterParryRest; };
            shadowParts=Shadow.GetComponentsInChildren<SpriteRenderer>(true);
            pelvis=Array.Find(shadowParts,r=>r.name=="Pelvis").transform;
            hurt=pelvis.gameObject.AddComponent<BoxCollider2D>();
            hurt.isTrigger=true;
            hurt.size=new Vector2(1.25f,2.1f);
            hurt.offset=Vector2.up*.15f;
            busy=false;used=0;hitMask=0;wait=.75f;Tick=0;ActionName="Idle";
        }

        public bool TakeDamage(DamageData hit){
            if(!Shadow||HP<=0||Won||hit.Amount<=0||hit.Source==gameObject)return false;
            HP=Mathf.Max(0,HP-hit.Amount);
            HealthChanged?.Invoke(HP);
            if(HP>0&&flashMaterial&&(!flashing||flashPeak<1))
                StartEnrageFlash(ShadowBody(),true,S.hitFlashSeconds,S.hitFlashStrength);
            if(HP==0){
                EndEnrageFlash();
                hurt.enabled=false;
                hazards.Clear();
                Shadow.BeginDefeat();
                ActionName="Kneel";
            }
            return true;
        }

        void LateUpdate(){
            if(flashing)UpdateEnrageFlash();
            float dt=Time.deltaTime;
            if(Shadow&&HP==0&&!Won){
                death+=dt;
                Shadow.SampleDefeat(death);
                if(death>=ShadowStoneMoves.DefeatDuration){
                    Won=true;
                    ActionName="Defeated";
                    enabled=false;
                    Defeated?.Invoke();
                }
                return;
            }
            if(Won)return;
            if(!target){
                target=FindAnyObjectByType<CharacterContext>();
                Bind();
            }
            if(!target||!health||!playerBox||health.IsDead||dt<=0)return;
            if(Shadow)Second(dt);
            else if(Shift.Shifting){ActionName="Shift"; Tick=Shift.Frame; hazards.Clear();}
            else First(dt);
        }

        // Mỗi bit là một nhịp đòn, chỉ trúng 1 lần. Đòn bị né bằng i-frame thì chưa tính là đã trúng,
        // trừ khi dodgeCounts: né được một lần là qua cả nhịp đó (dùng cho sóng rễ).
        void Hurt(int bit,Vector2 source,DamageType type=DamageType.Normal,bool dodgeCounts=false){
            if((hitMask&bit)!=0)return;
            bool landed=health.TakeDamage(new DamageData(S.damage,type,source,((Vector2)target.transform.position-source).normalized,3,gameObject));
            if(landed||dodgeCounts)hitMask|=bit;
        }

        int startingHealth;
        public bool Enraged => first && first.Health>0 && first.Health*2<=startingHealth;
        void PrepareRoots(){
            var wave=first.transform.Find("RootWave");
            palm=first.transform.Find("Base/Chest/Slam").GetComponent<SpriteRenderer>();
            rootArt=first.transform.Find("Base/Root").GetComponent<SpriteRenderer>();
            elderArt=first.transform.Find("Base/Chest/Elder").GetComponent<SpriteRenderer>();
            var template=wave.Find("Left0").GetComponent<SpriteRenderer>();
            foreach(var r in wave.GetComponentsInChildren<SpriteRenderer>(true))r.forceRenderingOff=true;
            rootWave=wave;rootSorting=template.sortingLayerID;
            rootMaterial=template.sharedMaterial;
        }
        Material rootMaterial;

        SpriteRenderer RootAt(int index){
            while(vines.Count<=index){
                var v=new GameObject("Vine"+vines.Count).AddComponent<SpriteRenderer>();
                v.transform.SetParent(rootWave,false);
                v.sortingLayerID=rootSorting;
                v.sharedMaterial=rootMaterial;
                v.sortingOrder=46;
                v.enabled=false;
                vines.Add(v);
            }
            return vines[index];
        }

        // Each slice is cropped to the visible height with a bottom-centre pivot.
        // Read the same slices backwards to unwind without squashing the thorns.
        const float RootTravel=.27f, RootRise=.20f;
        // 1 đợt sóng = 54 khung (30 khung/s) ở tốc độ thường; đợt 2 bắt đầu sau RootWavePeriod đợt.
        const float RootWaveFrames=54f;
        float RootSpacing=>S.rootSpacing;
        float RootWavePeriod=>S.rootWavePeriod;
        void StartRoots(Bounds player){
            impactX=Mathf.Clamp(palm.bounds.center.x,RingX-arenaHalfWidth,RingX+arenaHalfWidth);
            vineHeight=player.size.y;
            spreading=true;
            rootClock=0;
        }

        // Hiệu ứng rễ sàn và đầu giữa sáng xanh: ghi lại từ animation Slam ở đợt 1,
        // rồi phát lại y hệt trước đợt 2 (lúc đó animation Slam đã gần hết).
        SpriteRenderer rootArt, elderArt;
        Sprite rootIdle, elderIdle;
        readonly List<Sprite> glowRoot=new List<Sprite>(), glowElder=new List<Sprite>();
        const int GlowStart=57, GlowLead=15;   // khung sáng bắt đầu; đợt 2 sáng trước rễ mọc 15 khung = 0,5 s (SRS 6.3)
        bool glowDone;

        void RecordGlow(int tick){
            for(int i=glowRoot.Count;i<=tick-GlowStart;i++){
                glowRoot.Add(rootArt.sprite);
                glowElder.Add(elderArt.sprite);
            }
        }

        void ReplayGlow(){
            if(glowDone)return;
            int i=Mathf.FloorToInt(rootClock-(RootWavePeriod*RootWaveFrames-GlowLead));
            if(i<0)return;
            if(i<glowRoot.Count){rootArt.sprite=glowRoot[i];elderArt.sprite=glowElder[i];return;}
            RestoreGlow();
        }

        void RestoreGlow(){
            if(glowDone)return;
            glowDone=true;
            rootArt.sprite=rootIdle;elderArt.sprite=elderIdle;
        }

        void StopRoots(){
            if(doubleWave)RestoreGlow();
            foreach(var v in vines)v.enabled=false;
            spreading=false;
        }

        // Chạy theo đồng hồ riêng, không theo animation, nên sóng luôn đi tốc độ thường
        // và đợt 2 vẫn chạy tiếp sau khi animation Slam đã xong.
        void SpreadRoots(Bounds player){
            if(rootSpikeFrames==null||rootSpikeFrames.Length==0)return;
            int last=rootSpikeFrames.Length-1;
            var full=rootSpikeFrames[last];
            if(!full)return;
            float scale=vineHeight*full.pixelsPerUnit/full.rect.height;
            int waves=doubleWave?2:1;
            if(doubleWave)ReplayGlow();
            float t=rootClock/RootWaveFrames;
            if(t>=(waves-1)*RootWavePeriod+.7f){StopRoots();return;}
            int wave=t>=RootWavePeriod&&waves>1?1:0;
            int used=0;
            for(int side=-1;side<=1;side+=2){
                float length=Mathf.Abs(RingX+side*arenaHalfWidth-impactX);
                if(length<=0)continue;
                int count=Mathf.CeilToInt(length/RootSpacing);
                float width=length/count;
                for(int k=0;k<count;k++){
                    var v=RootAt(used++);
                    float delay=RootTravel*k/Mathf.Max(1,count-1);
                    float age=t-wave*RootWavePeriod-delay;
                    float remaining=0.7f-RootTravel-age;
                    v.enabled=age>0&&remaining>0;
                    if(!v.enabled)continue;
                    float growth=Mathf.Clamp01(Mathf.Min(age,remaining)/RootRise);
                    var sprite=rootSpikeFrames[Mathf.RoundToInt(growth*last)];
                    v.sprite=sprite;
                    float x=impactX+side*(k+.5f)*width;
                    v.transform.position=new Vector3(x,transform.position.y,palm.transform.position.z);
                    v.transform.localScale=new Vector3(side*scale,scale,1);
                    // Cells meet at their edges, including at the palm and both walls.
                    float h=sprite.rect.height*scale/sprite.pixelsPerUnit;
                    var hit=new Bounds(new Vector3(x,transform.position.y+h*.5f,player.center.z),
                        new Vector3(width+.001f,h,1));
                    // Gai đứng lâu hơn một cú nhảy và phủ kín sàn, nên lăn/dash đúng lúc phải qua được cả đợt.
                    if(hit.Intersects(player))Hurt(wave==0?2:16,v.transform.position,DamageType.Normal,true);
                }
            }
            for(int j=used;j<vines.Count;j++)vines[j].enabled=false;
        }

        readonly List<AnimatorClipInfo> clipInfo=new List<AnimatorClipInfo>(2);
        static readonly int FlashAmount=Shader.PropertyToID("_Flash");
        bool enrageSignalled, flashing;
        float flashStart;
        Material enrageMaterial;
        SpriteRenderer[] flashParts;
        Material[] originalMaterials;

        void OnFirstHealthChanged(int hp){
            if(hp<=0){EndEnrageFlash();return;}
            if(!isActiveAndEnabled||!flashMaterial)return;
            if(!enrageSignalled&&hp*2<=startingHealth){
                enrageSignalled=true;
                StartEnrageFlash(first.BodyRenderers(),false,S.enrageFlashSeconds,1);
                return;
            }
            // Mỗi nhát trúng nháy ngắn và nhẹ hơn, không cắt ngang cú nháy lúc xuống nửa máu.
            if(!flashing||flashPeak<1)StartEnrageFlash(first.BodyRenderers(),false,S.hitFlashSeconds,S.hitFlashStrength);
        }

        // Dùng chung cho cả 2 giai đoạn: thay material của các mảnh thân bằng MAT_Boss2Enrage rồi tắt dần.
        bool flashingSecond;
        float flashSeconds, flashPeak;
        void StartEnrageFlash(SpriteRenderer[] parts,bool second,float seconds,float peak){
            EndEnrageFlash();
            flashSeconds=seconds;flashPeak=peak;
            flashingSecond=second;
            flashParts=parts;
            originalMaterials=new Material[flashParts.Length];
            if(!enrageMaterial)enrageMaterial=new Material(flashMaterial);
            enrageMaterial.SetFloat(FlashAmount,peak);
            for(int i=0;i<flashParts.Length;i++){
                originalMaterials[i]=flashParts[i].sharedMaterial;
                flashParts[i].sharedMaterial=enrageMaterial;
            }
            flashStart=Time.unscaledTime;
            flashing=true;
        }

        void UpdateEnrageFlash(){
            float t=(Time.unscaledTime-flashStart)/Mathf.Max(.05f,flashSeconds);
            if(t>=1||(!flashingSecond&&(!first||Shift.Shifting))){EndEnrageFlash();return;}
            enrageMaterial.SetFloat(FlashAmount,flashPeak*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,1,t))));
        }

        void OnDisable()=>EndEnrageFlash();

        void EndEnrageFlash(){
            if(!flashing)return;
            flashing=false;
            for(int i=0;i<flashParts.Length;i++)
                if(flashParts[i]&&flashParts[i].sharedMaterial==enrageMaterial)
                    flashParts[i].sharedMaterial=originalMaterials[i];
        }

        void First(float dt){
            TrackPlayerStyle(dt);
            var bounds=playerBox.bounds;
            for(int i=shots.Count-1;i>=0;i--){
                var b=shots[i];
                if(!b){shots.RemoveAt(i);continue;}
                if(bounds.SqrDistance(b.transform.position)<.17f){
                    Hurt(8,b.position,DamageType.Fire);
                    shots.RemoveAt(i);Destroy(b.gameObject);
                }
            }
            RainFire(dt);
            hazards.Tick(dt,bounds,target.transform.position.x,new Boss2MotherSettings{interval=S.shootInterval,warn=S.shootWarn,
                hold=S.shootHold,spacing=S.shootSpacing,count=S.shootCount,halfWidth=arenaHalfWidth});
            if(spreading){
                rootClock+=dt*30f;
                SpreadRoots(bounds);
            }
            if(first.IsRallying){RunTrio(dt);return;}
            if(first.IsStruggling){
                StruggleTime+=dt;struggling=true;ActionName=first.CoreOpen?"Core":"Struggle";
                Tick=Mathf.FloorToInt(StruggleTime*30);return;
            }
            if(struggling){struggling=false;sinceTrio++;StruggleTime=0;cycle++;used=0;chained=-1;movesBeforeStruggle=UnityEngine.Random.Range(S.minMovesBeforeStruggle,Mathf.Max(S.minMovesBeforeStruggle,S.maxMovesBeforeStruggle)+1);wait=Enraged ? S.afterStruggleRest.y:S.afterStruggleRest.x;busy=false;}
            var state=animator.GetCurrentAnimatorStateInfo(0);
            if(!state.IsName("Idle")){
                // Tính theo khung của clip (state.length đã chia cho animator.speed).
                animator.GetCurrentAnimatorClipInfo(0,clipInfo);
                float clipLength=clipInfo.Count>0?clipInfo[0].clip.length:state.length;
                Tick=(int)(state.normalizedTime*clipLength*30);
                if(state.IsName("Throw") && Tick>=99 && Tick<=102){
                    var b=bounds;b.Expand(.38f);
                    Vector3 dir=aim.ImpactPoint-aim.CastOrigin;
                    if(b.IntersectRay(new Ray(aim.CastOrigin,dir),out float dist)&&dist<=dir.magnitude+.1f)
                        Hurt(aim.ThrowIndex==0?1:32,aim.LockedTarget);
                }
                if(state.IsName("Slam") && doubleWave && Tick>=GlowStart && rootClock<RootWavePeriod*RootWaveFrames-GlowLead)RecordGlow(Tick);
                if(state.IsName("Slam") && Tick>=67 && !rootsStarted){
                    rootsStarted=true;
                    if(lastArt==MotherRoot){
                        // Mọc ở phía xa người chơi để phải băng qua sân mới chém được.
                        float side=target.transform.position.x>RingX?-1:1;
                        hazards.SpawnMother(RingX+side*Mathf.Min(S.motherRootOffset,arenaHalfWidth-1.5f),transform.position.y,S.motherRootWarn,.35f);
                    }
                    else StartRoots(bounds);
                }
                return;
            }
            if(busy){
                busy=false;ActionName="Idle";Tick=0;
                // Nhịp nghỉ ngẫu nhiên để người chơi không bấm theo nhịp thuộc lòng.
                wait=chained>=0?S.chainRest:Enraged?UnityEngine.Random.Range(S.enragedRestRange.x,S.enragedRestRange.y):UnityEngine.Random.Range(S.restRange.x,S.restRange.y);
            }
            // Chờ sóng rễ và lửa con hết rồi mới ra chiêu tiếp (rễ mẹ thì vẫn đứng đó).
            if(spreading||hazards.Raining||first.StruggleQueued)return;
            if((wait-=dt)>0 || animator.IsInTransition(0))return;
            if(skipFirst){skipFirst=false;first.SkipPhase();return;}
            if(TrioDue()){BeginTrio();return;}
            if(forcedArt<0&&used>=movesBeforeStruggle){first.QueueStruggle();return;}
            int choice=chained>=0?chained:PickArt(Mathf.Abs(target.transform.position.x-RingX));
            chained=-1;
            if(forcedArt>=0){choice=forcedArt;forcedArt=-1;if(choice==MotherRoot&&hazards.Mother)choice=2;}
            // Dưới nửa máu: ném giáo xong nối luôn tay đỏ.
            if(Enraged && choice==1 && used+1<movesBeforeStruggle)chained=WithUpgrade(0);
            lastArt=choice;used++;
            doubleWave=Enraged && S.enragedDoubleWave && choice==2;
            rootClock=0;
            if(doubleWave){
                glowRoot.Clear();glowElder.Clear();glowDone=false;
                rootIdle=rootArt.sprite;elderIdle=elderArt.sprite;
            }
            ActionName=Arts[choice%3];busy=true;hitMask=0;Tick=0;rootsStarted=false;
            // Sóng rễ luôn ở tốc độ thường, kể cả khi dưới nửa máu.
            animator.speed=Enraged && choice%3!=2 ? S.enragedAnimSpeed:1f;
            aim.BeginThrow(choice==TwinSpear,UnityEngine.Random.Range(S.minSpearSwaps,Mathf.Max(S.minSpearSwaps,S.maxSpearSwaps)+1),S.secondSpearPassChance);
            if(choice==SkyFire){skyClock=0;skyCount=0;lastDropX=RingX;launcher.BeginSkyCast(S.skyFireSeconds,transform.position.y);}
            if(choice==0)launcher.BeginCast(target.transform,arenaHalfWidth,transform.position.y);
            animator.Play(ActionName,0,0);
        }

        // ---- Đòn đặc biệt giai đoạn 1: ba đầu cùng đánh ----
        // Gai bịt hai mép sân → lửa so le từng đợt → hai giáo → kiệt sức, lõi mở.
        static readonly Color[] StoneFlare={new Color(1f,.4f,.3f),new Color(1f,.85f,.35f),new Color(.35f,1f,.55f)};
        bool trioDone, forcedTrio; int sinceTrio, trioStep; float trioClock;
        public void ForceTrio()=>forcedTrio=true;
        bool TrioDue()=>forcedTrio||Enraged&&(!trioDone||sinceTrio>=S.trioEveryStruggles);

        void BeginTrio(){
            forcedTrio=false;trioDone=true;sinceTrio=0;trioStep=0;trioClock=0;
            chained=-1;hitMask=0;
            hazards.WitherMother();
            first.BeginRally();
        }

        void RunTrio(float dt){
            trioClock+=dt;ActionName="Trio";Tick=Mathf.FloorToInt(trioClock*30);
            float floor=transform.position.y, inner=arenaHalfWidth-S.trioWallWidth;
            float fire=S.trioCharge+.5f, spears=fire+S.trioFireWaves*S.trioFireInterval+.35f;
            float end=spears+S.trioSpearGap+S.trioSpearWarn+.55f;
            // Ba đầu lóe sáng lần lượt trong lúc nạp.
            if(trioStep<3){
                if(trioClock>=.3f+.22f*trioStep){hazards.SpawnFlare(first.HeadPosition(trioStep),StoneFlare[trioStep],.5f,.8f);trioStep++;}
            }else if(trioStep==3){
                if(trioClock>=S.trioCharge){
                    for(float x=arenaHalfWidth-.4f;x>inner;x-=1.1f){
                        hazards.SpawnWall(RingX+x,floor,.8f);hazards.SpawnWall(RingX-x,floor,.8f);
                    }
                    trioStep++;
                }
            }else if(trioStep<4+S.trioFireWaves){
                int wave=trioStep-4;
                if(trioClock>=fire+wave*S.trioFireInterval){
                    // Cột lửa so le: đợt sau rơi đúng chỗ đứng an toàn của đợt trước.
                    const float gap=2.1f;
                    int half=Mathf.FloorToInt(inner/gap);
                    for(int k=-half;k<=half;k++)
                        if(((k+wave)&1)==0)hazards.SpawnDrop(RingX+k*gap,floor,S.skyFireWarn);
                    trioStep++;
                }
            }else if(trioStep==4+S.trioFireWaves){
                if(trioClock>=spears-.9f){
                    bool left=target.transform.position.x>RingX;   // giáo đầu từ phía xa người chơi
                    for(int i=0;i<2;i++){
                        var hand=first.HandPosition(i==0?left:!left);
                        hazards.SpawnSpear(new Vector2(hand.x,hand.y+.9f),.9f+i*S.trioSpearGap,S.trioSpearWarn);
                    }
                    trioStep++;
                }
            }else if(trioClock>=end){
                hazards.SinkWalls();
                first.EndRally();
                first.QueueExhaustion(S.trioRewardSeconds,2);
            }
        }

        // Nửa sau giai đoạn 2 (bóng tiều phu còn ≤ nửa máu).
        public bool ShadowEnraged => Shadow && HP>0 && HP*2<=S.phase2Health;
        bool shadowEnrageSignalled, chainRed;

        // Các mảnh thân bóng tiều phu, không tính vệt chém và tia lửa đỡ đòn.
        SpriteRenderer[] ShadowBody()=>Array.FindAll(shadowParts,r=>r&&r.name!="Trail"&&r.name!="Strike"&&!r.name.StartsWith("Dash spark"));

        void CheckShadowEnrage(){
            if(shadowEnrageSignalled||!ShadowEnraged)return;
            shadowEnrageSignalled=true;
            Shadow.counterChance=S.enragedCounterChance;
            Shadow.counterCooldown=S.enragedCounterCooldown;
            if(flashMaterial)
                StartEnrageFlash(ShadowBody(),true,S.enrageFlashSeconds,1);
        }

        void Second(float dt){
            CheckShadowEnrage();
            hazards.Tick(dt,playerBox.bounds,target.transform.position.x,default);
            if(Shadow.IsStunned){
                ActionName="Stun";busy=false;Tick=0;return;
            }
            var move=Shadow.Current;
            if(move!=Move.Idle){
                Tick=Shadow.Frame;ActionName=move.ToString();
                Cast(move,Tick);
                AttackArea(move,Tick);
                previousFrame=Tick;
                return;
            }
            if(busy){
                busy=false;
                // Nửa sau: lướt vàng xong (không bị đỡ) thì có lúc nối ngay một đòn đỏ.
                chainRed=ShadowEnraged&&lastMove==Move.Yellow&&UnityEngine.Random.value<S.chainRedChance;
                wait=chainRed?S.chainRedRest:ShadowEnraged?S.enragedPhase2Rest:S.phase2Rest;
            }
            Tick=0;ActionName="Idle";
            float dx=target.transform.position.x-BodyX;
            float dir=dx<0?-1:1;
            float distance=Mathf.Abs(dx);
            var tr=Shadow.transform;
            tr.localScale=new Vector3(-dir,1,1);
            bool incoming=target.StateMachine.CurrentState==target.AttackState && distance<2.7f;
            bool react=incoming&&!reacting && Time.time-lastReaction>=Shadow.counterCooldown && lastMove!=Move.Green;
            reacting=incoming;
            bool canRetreat=Mathf.Abs(BodyX-dir*3.22f-RingX)<arenaHalfWidth;
            bool canRush=Mathf.Abs(BodyX+dir*5.625f-RingX)<arenaHalfWidth;
            if(react&&canRetreat&&Shadow.TryCounter()){
                BeginMove(Move.Green);return;
            }
            if((wait-=dt)>0)return;
            // Chờ dây leo và lửa của chiêu trước tan hết.
            if(hazards.Attacking)return;
            bool canGreen=distance<=3.3f&&canRetreat&&Time.time-lastReaction>=Shadow.counterCooldown;
            Move next;
            if(forcedMove!=Move.Idle){next=forcedMove;forcedMove=Move.Idle;}
            else if(ShadowEnraged&&distance>S.vineDistance){chainRed=false;next=Move.Vines;}
            else if(chainRed){chainRed=false;next=UnityEngine.Random.value<S.phase2UpgradedChance?Move.Flames:Move.Red;}
            else if(lastMove==Move.Idle)next=Move.Red;
            else if(distance>7.5f&&(!canRush||lastMove==Move.Yellow)){
                // Nửa đầu chưa có đòn tầm xa: đi về giữa sân rồi lướt tới.
                tr.position=Vector3.MoveTowards(tr.position,new Vector3(RingX,tr.position.y,tr.position.z),dt*3);
                if(Mathf.Abs(BodyX-RingX)>.2f)return;
                next=Move.Yellow;
            }
            else next=distance>7.5f?Move.Yellow:PickMove(canRush,canGreen);
            if(Shadow.TryMove(next))BeginMove(next);
            else if(Shadow.TryMove(Move.Red))BeginMove(Move.Red);
        }

        // Ngẫu nhiên có trọng số. Màu vừa ra ít gặp lại hơn, và không bao giờ ra ba lần liền. Còn ≤ nửa máu thì đỏ và xanh có thêm biến thể.
        Move PickMove(bool canRush,bool canGreen){
            bool upgraded=ShadowEnraged&&UnityEngine.Random.value<S.phase2UpgradedChance;
            bool wasRed=lastMove==Move.Red||lastMove==Move.Flames, wasGreen=lastMove==Move.Green||lastMove==Move.Vines;
            float again=repeats>=2?0:S.repeatWeight;
            float red=wasRed?again:1, yellow=!canRush?0:lastMove==Move.Yellow?again:1;
            float green=(wasGreen?again:1)*(canGreen?1.2f:ShadowEnraged?1:0);
            if(red+yellow+green<=0)red=1;
            float r=UnityEngine.Random.value*(red+yellow+green);
            if((r-=yellow)<0)return Move.Yellow;
            if((r-=green)<0)return upgraded||!canGreen?Move.Vines:Move.Green;
            return upgraded?Move.Flames:Move.Red;
        }

        int repeats;   // số lần liền nhau ra cùng một màu
        static int Colour(Move m)=>m==Move.Flames?(int)Move.Red:m==Move.Vines?(int)Move.Green:(int)m;

        Move forcedMove=Move.Idle;
        bool skipFirst;
        /// <summary>Phòng tập: ép chiêu giai đoạn 2 kế tiếp, bất kể máu.</summary>
        public void ForceMove(Move move)=>forcedMove=move;
        /// <summary>Phòng tập: bỏ qua giai đoạn 1 ở lượt nghỉ kế tiếp.</summary>
        public void SkipFirstPhase()=>skipFirst=true;

        // Phần tấn công rời khỏi thân của Vines và Flames, thả ra đúng khung animation.
        void Cast(Move move,int frame){
            var tr=Shadow.transform;
            // Rìu lóe sáng báo cú bổ kết thúc đòn gọi lửa.
            if(move==Move.Flames&&!slamWarned&&frame>=ShadowStoneMoves.FlamesSlamWarn){
                slamWarned=true;
                hazards.SpawnFlare(tr.TransformPoint(new Vector3(1.2f,3.2f,0)),StoneFlare[0],.4f,.75f);
            }
            bool slam=move==Move.Vines;
            if(casted||frame<(slam?ShadowStoneMoves.VinesImpact:ShadowStoneMoves.FlamesRelease))return;
            if(!slam&&move!=Move.Flames)return;
            casted=true;
            float floor=transform.position.y;
            if(slam){
                var vines=new Boss2VineSettings{warn=S.vineWarn,hold=S.vineHold,spacing=S.vineSpacing,speed=S.vineSpeed,halfWidth=arenaHalfWidth};
                float facing=-Mathf.Sign(tr.localScale.x), x=tr.TransformPoint(Vector3.left*2.6f).x;
                hazards.SpawnVines(x,floor,facing,vines);
            }
            else
                hazards.SpawnFlames(tr.TransformPoint(new Vector3(-.5f,3.1f,0)),BodyX,floor,new Boss2FlameSettings{
                    height=S.flameHeight,warn=S.flameWarn,gap=S.flameGap});
        }
        bool casted, slamWarned;

        void BeginMove(Move move){
            casted=slamWarned=false;
            repeats=Colour(move)==Colour(lastMove)?repeats+1:1;
            lastMove=move;ActionName=move.ToString();previousFrame=0;hitMask=0;busy=true;
            if(move==Move.Green)lastReaction=Time.time;
        }

        // Animation-space distances in pixels, mirrored by the rig transform.
        void AttackArea(Move m,int frame){
            var tr=Shadow.transform;
            var b=playerBox.bounds;
            float x=tr.InverseTransformPoint(b.center).x*32;
            float feet=(b.min.y-tr.position.y)*32;
            float half=b.extents.x*32;
            if(feet < -55)return;
            for(int f=previousFrame;f<=frame;f++){
                // Flames kết thúc bằng đúng cú bổ rìu của Red.
                int r=m==Move.Flames?f-ShadowStoneMoves.FlamesSlamOffset:f;
                if((m==Move.Red||m==Move.Flames) && r>=28&&r<=77){
                    float range=Mathf.Abs(x+68);
                    if((r<=31&&range<half+15&&feet<55)||
                       (Mathf.Abs(range-(4+(r-28)*5.35f))<half+11&&feet<32))
                        Hurt(1,tr.TransformPoint(Vector3.left*2.125f),DamageType.Fire);
                }
                // Nhát nện của Vines trúng cả người đứng ngay dưới lưỡi rìu.
                if(m==Move.Vines&&f>=ShadowStoneMoves.VinesImpact&&f<=ShadowStoneMoves.VinesImpact+3&&Mathf.Abs(x+68)<half+15&&feet<55)
                    Hurt(1,tr.TransformPoint(Vector3.left*2.125f));
                if(m==Move.Green){
                    for(int j=0;j<5;j++){
                        int age=f-(21+3*j);
                        if(age<0||age>20)continue;
                        float height=(j%2==0?60:72)*Mathf.Clamp01((age+1)/6f)*Mathf.Clamp01((22-age)/8f);
                        if(feet<height&&Mathf.Abs(x-(20*j-9))<half+9)
                            Hurt(1,tr.TransformPoint(Vector3.right*((20*j-9)/32f)));
                    }
                }
                if(m==Move.Yellow&&feet<48){
                    bool back=f>=34&&f<=38;
                    if(!back&&(f<16||f>21))continue;
                    float offset=-180*(Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,20,f))-
                                       Mathf.SmoothStep(0,1,Mathf.InverseLerp(30,37,f)));
                    float reach=(x-offset)*(back?1:-1);
                    if(reach>=-half-6&&reach<=half+75)Hurt(back?2:1,pelvis.position);
                }
            }
        }
    }
}
