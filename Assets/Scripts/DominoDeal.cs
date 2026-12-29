using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Image=UnityEngine.UI.Image;

public sealed partial class LocalDominoTable
{
    bool dealing;
    float dealStart;
    CutthroatMatch lastLocalDeal;
    readonly Dictionary<string,int> dealtRounds=new Dictionary<string,int>();

    void CheckDeal()
    {
        if(Game==null || Game.Finished || Game.Board.Count>0 || !Animations){
            dealing=false;
            return;
        }
        if(Session==null){
            if(lastLocalDeal==Game && lastOfflineRound==Game.Round)return;
            lastLocalDeal=Game;
            lastOfflineRound=Game.Round;
        }else{
            if(roomId==null || (dealtRounds.TryGetValue(roomId,out var round) && round>=Game.Round))return;
            dealtRounds[roomId]=Game.Round;
        }
        int total=Game.Stock;
        for(int seat=0;seat<Game.Seats;seat++)total+=Game.Count(seat);
        if(total!=28){dealing=false;return;}
        dealing=true;
        dealStart=Time.unscaledTime;
    }
    int lastOfflineRound;

    static readonly int[][] BotWalkLooks={
        new[]{2,5,0,0,0,2,1,1,1,1,2,2},
        new[]{0,4,0,1,2,0,2,2,2,2,1,1},
        new[]{3,2,1,2,1,1,0,1,2,0,1,2}
    };

    int[] WalkOnLook(int seat)
    {
        if(seat==0) return character?.Length>=10 ? character : defaultLook;
        if(multiplayer && seat<seatLooks.Length && seatLooks[seat]?.Length>=10) return seatLooks[seat];
        return BotWalkLooks[(seat-1)%BotWalkLooks.Length];
    }

    IEnumerator DealTiles(float span)
    {
        var stage=root;
        var match=Game;
        int seats=match.Seats;
        if(match.Round==1){
            var prevCounter=counter;
            var walkOverlay=Node("WalkOnOverlay",0,0,w,h);
            counter=walkOverlay;
            bool skipWalk=false;
            var backdrop=Box("Walk backdrop",0,0,w+40,h+40,new Color(.02f,.08f,.10f,.88f));
            backdrop.raycastTarget=true;
            var crowd=Node("Walk crowd",0,30,1150,900).gameObject.AddComponent<DominoCrowd>();
            crowd.raycastTarget=false;
            crowd.customWinner=false;
            crowd.rectTransform.localScale=Vector3.one*Mathf.Clamp(w/1150f,.42f,.82f);
            Box("Walk stage floor",0,-170,w+40,165,new Color(.02f,.09f,.11f,.74f));
            Box("Walk stage trim",0,-88,w+40,3,new Color(1f,.81f,.44f,.55f));
            float bannerY=h*.5f-104f;
            float bannerW=Mathf.Min(760f,w-48f);
            Box("Walk banner rim",0,bannerY,bannerW,96,Brass);
            Box("Walk banner",0,bannerY,bannerW-8,88,Dark);
            var walkTitle=Label("PLAYERS ENTERING THE TABLE!",0,bannerY+15,bannerW-36,31,Gold,true);
            walkTitle.enableAutoSizing=true;
            walkTitle.fontSizeMin=16;
            var walkSub=Label("Showing off their swag",0,bannerY-21,bannerW-36,20,Mint);
            walkSub.enableAutoSizing=true;
            walkSub.fontSizeMin=13;

            float spacing=Mathf.Min(215f,(w-120f)/seats);
            float charHeight=Mathf.Clamp(spacing*1.12f,156f,244f);
            float charY=-26f;
            float podiumY=charY-charHeight*.5f-6f;
            float plateY=podiumY-34f;
            float plateW=Mathf.Min(176f,spacing-14f);
            var targetX=new float[seats];
            var startX=new float[seats];
            var chars=new DominoCharacter[seats];
            for(int i=0;i<seats;i++){
                targetX[i]=(i-(seats-1)*.5f)*spacing;
                startX[i]=targetX[i]+(i<seats/2?-w*.65f:w*.65f);
                Box("Walk glow "+i,targetX[i],podiumY,spacing*.74f,24,new Color(1f,.81f,.44f,.30f));
                Box("Walk podium "+i,targetX[i],podiumY-2,spacing*.62f,14,Brass);
                Box("Walk plate rim "+i,targetX[i],plateY,plateW+4,38,i==0?Gold:Brass);
                Box("Walk plate "+i,targetX[i],plateY,plateW,34,Dark);
                string playerName=i==0?(string.IsNullOrWhiteSpace(Session?.DisplayName)?Names[0]:Session.DisplayName):(i<Names.Length?Names[i]:"Player "+(i+1));
                var nameLbl=Label(playerName,targetX[i],plateY,plateW-12,20,i==0?Gold:Paper,true);
                nameLbl.enableAutoSizing=true;
                nameLbl.fontSizeMin=12;
                chars[i]=Character(WalkOnLook(i),startX[i],charY,charHeight);
            }
            float skipX=w*.5f-98f, skipY=-h*.5f+56f;
            Box("Skip walk rim",skipX,skipY,156,52,Brass);
            var skipBtn=Box("Skip walk",skipX,skipY,152,48,Velvet);
            Click(skipBtn,()=>skipWalk=true);
            Label("Skip >>",skipX,skipY,140,21,Gold,true);
            counter=prevCounter;

            float walkStart=Time.unscaledTime;
            while(stage && root==stage && dealing && !skipWalk){
                float elapsed=Time.unscaledTime-walkStart;
                if(elapsed>=2.4f)break;
                crowd.Sample(elapsed);
                for(int i=0;i<seats;i++){
                    var c=chars[i];
                    if(!c)continue;
                    if(elapsed<1.15f){
                        float u=Mathf.Clamp01(elapsed/1.15f);
                        float inv=1f-u;
                        float eased=1f-inv*inv*inv;
                        c.rectTransform.anchoredPosition=new Vector2(Mathf.Lerp(startX[i],targetX[i],eased),charY);
                        c.Walk(elapsed*12f+i*1.4f);
                    }else{
                        c.rectTransform.anchoredPosition=new Vector2(targetX[i],charY);
                        c.Walk(0f);
                        c.Cheer(Mathf.Sin((elapsed-1.15f)*6f)*.5f+.5f);
                    }
                }
                yield return null;
            }
            if(walkOverlay) Destroy(walkOverlay.gameObject);
            if(!stage || stage!=root || !dealing) yield break;
            dealStart=Time.unscaledTime;
        }
        int dealt=28-match.Stock;
        var backs=new Image[28];
        var seatFor=new int[28];
        var slotFor=new int[28];
        var targets=new Vector2[28];
        var widths=new float[28];
        int n=0;
        for(int j=0;n<dealt;j++){
            for(int seat=0;seat<seats;seat++){
                int count=match.Count(seat);
                if(j>=count)continue;
                seatFor[n]=seat;
                slotFor[n]=j;
                float size=seat==0?Mathf.Min(74,(w-54)/count-6):Mathf.Min(34,(span-44)/Mathf.Max(7,count)-4);
                float step=seat==0?Mathf.Min(94,(w-54)/count):size+4;
                float x=seat==0?0:(seat-seats*.5f)*span;
                targets[n]=new Vector2(x+(j-(count-1)*.5f)*step,seat==0?-h/2+87:h/2-181);
                widths[n++]=size;
            }
        }
        for(int i=dealt;i<28;i++){
            targets[i]=new Vector2(-w*.5f+84+(i-dealt)*1.6f,22+(i-dealt)*1.4f);
            widths[i]=38;
        }
        for(int i=0;i<28;i++)backs[i]=Box("Deal "+i,0,0,36,72,Color.white,art.Back(0));
        var status=Label("Shuffling",0,-h/2+242,640,25,Gold,true);
        var guard=Box("Deal input",0,0,w,h,Color.clear);
        guard.raycastTarget=true;
        // Deck identities never leave the server. Only the viewer flips their rack.
        while(stage && root==stage && dealing){
            float time=Time.unscaledTime-dealStart;
            if(time>=2.9f)break;
            status.text=time<1.08f?"Shuffling":"Dealing";
            for(int i=0;i<28;i++){
                var image=backs[i];
                var rt=image.rectTransform;
                int slot=(i*11+match.Round)%28;
                var grid=new Vector2((slot%7-3)*52,16+(slot/7-1.5f)*78);
                float mix=Mathf.Clamp01(time/1.08f);
                float phase=i*2.4f+mix*(i%2==0?6:-6);
                var scatter=new Vector2(Mathf.Cos(phase)*195,Mathf.Sin(phase)*90);
                var center=Vector2.Lerp(grid,scatter,Mathf.Sin(mix*Mathf.PI)*.88f);
                float start=1.08f+(i<dealt?i:dealt)*.044f;
                float u=Mathf.Clamp01((time-start)/.36f);
                float eased=u*u*(3-2*u);
                rt.anchoredPosition=Vector2.Lerp(center,targets[i],eased)+Vector2.up*(Mathf.Sin(u*Mathf.PI)*45);
                rt.localRotation=Quaternion.Euler(0,0,(Mathf.Sin(mix*Mathf.PI)*130*Mathf.Cos(phase)+12*Mathf.Sin(slot))*(1-eased));
                float size=Mathf.Lerp(36,widths[i],eased);
                float flip=i<dealt && seatFor[i]==0?Mathf.Clamp01((time-start-.32f)/.15f):0;
                rt.sizeDelta=new Vector2(size*Mathf.Abs(1-2*flip),size*2);
                if(flip>.5f){
                    var tile=match.Hands[0][slotFor[i]];
                    var nextSprite=art.Face(tile.left,tile.right,themes[0]);
                    if(image.sprite!=nextSprite)image.sprite=nextSprite;
                }else if(u>.5f && i<dealt){
                    var nextSprite=art.Back(themes[seatFor[i]]);
                    if(image.sprite!=nextSprite)image.sprite=nextSprite;
                }
            }
            yield return null;
        }
        if(!stage || stage!=root || !dealing)yield break;
        dealing=false;
        nextMove=Time.unscaledTime+.4f;
        Draw();
    }
}
