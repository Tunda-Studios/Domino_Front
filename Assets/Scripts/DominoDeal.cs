using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using Image=UnityEngine.UI.Image;

public sealed partial class LocalDominoTable
{
    bool dealing;
    float dealStart;
    CutthroatMatch lastLocalDeal;
    readonly Dictionary<string,int> dealtRounds=new Dictionary<string,int>();
    readonly Dictionary<string,int> revealedBlocks=new Dictionary<string,int>();
    CutthroatMatch lastLocalBlock;
    int lastOfflineBlockRound;

    // A draw is one server move. Only its presentation is staggered.
    const float StockInterval=.5f;
    CutthroatMatch stockMatch;
    int stockSeat, stockAmount, stockSound;
    float stockStart;
    bool DrawingStock => stockMatch!=null && stockMatch==Game && Animations &&
        Time.unscaledTime-stockStart<stockAmount*StockInterval;

    const float StockLane=124;
    Vector2 StockOrigin => new Vector2((StockLane-w)*.5f,50);
    bool CanDrawStock => Session!=null && Game!=null && !Game.Finished && Game.Stock>0 &&
        Game.Turn==0 && !dealing && !DrawingStock && !finishing && !Game.CanPlay(0);

    void RequestStock()
    {
        if(!CanDrawStock || Session.Busy || dragFace || gameSettings || HasRecap)return;
        if(!Animations)PlaySfx(DominoSfxKind.Draw);
        Session.Request("draw");
    }

    // This lane is outside the chain and its drop targets, even after a bend.
    System.Action<int> DrawStockPile(int count)
    {
        var origin=StockOrigin;
        bool ready=CanDrawStock;
        var panel=Box("Boneyard",origin.x,origin.y-14,100,158,ready?Gold:Dark);
        if(ready)Click(panel,RequestStock);
        var backs=new Image[3];
        for(int i=2;i>=0;i--)
            backs[i]=Box("Stock back",origin.x+i*4,origin.y+i*3,50,100,Color.white,art.Back(0));
        var caption=TableLine("",origin.x,origin.y-71,94,19,14,ready?Dark:Mint,true);
        void ShowCount(int left)
        {
            for(int i=0;i<backs.Length;i++)backs[i].enabled=i<left;
            caption.text=(ready?"Draw ":"Stock ")+left;
        }
        ShowCount(count);
        return ShowCount;
    }

    void PrepareStockDraw(CutthroatMatch before,int seat,int amount)
    {
        stockMatch=null;
        if(!Animations || before==null || before.Finished || before.Round!=Game.Round ||
           before.Seats!=Game.Seats || seat<0 || seat>=Game.Seats || before.Turn!=seat ||
           before.Board.Count!=Game.Board.Count || amount<1 || before.Stock-Game.Stock!=amount ||
           Game.Count(seat)-before.Count(seat)!=amount || (seat==0 && Game.Hands[0].Count!=Game.Count(0)))return;
        if(blitz && !Game.Finished && Game.Turn==0 && blitzEnd-Time.realtimeSinceStartupAsDouble<amount*StockInterval+3)return;
        stockMatch=Game;
        stockSeat=seat;
        stockAmount=amount;
        stockSound=-1;
        stockStart=Time.unscaledTime;
        if(!multiplayer && Game.Turn!=0)nextMove=stockStart+amount*StockInterval+.4f;
        if(knockedSeat>=0)knockedUntil+=amount*StockInterval;
    }

    IEnumerator AnimateStockDraw(Image[] tiles,TextMeshProUGUI seatInfo,System.Action<int> showCount)
    {
        var stage=root;
        var match=Game;
        var status=TableLine("",0,-h/2+263,w-60,27,16,Gold,true);
        var origin=StockOrigin;
        var targets=new Vector2[tiles.Length];
        for(int i=0;i<tiles.Length;i++){
            targets[i]=tiles[i].rectTransform.anchoredPosition;
            tiles[i].rectTransform.SetAsLastSibling();
            tiles[i].enabled=false;
        }
        // A redraw (e.g. rotation) resumes the same clock on a fresh canvas.
        int current=-1;
        while(stage && stage==root && Game==match && DrawingStock){
            float progress=(Time.unscaledTime-stockStart)/StockInterval;
            int index=Mathf.Min(tiles.Length-1,(int)progress);
            if(current!=index){
                for(int i=current+1;i<=index;i++)tiles[i].enabled=true;
                for(int i=Mathf.Max(current,0);i<index;i++)tiles[i].rectTransform.anchoredPosition=targets[i];
                current=index;
                int remaining=tiles.Length-index-1;
                showCount(match.Stock+remaining);
                status.text=(stockSeat==0?"Drawing":Names[stockSeat]+" draws")+"  "+(index+1)+" / "+tiles.Length;
                if(seatInfo)seatInfo.text=Score(stockSeat)+"   /   "+(match.Count(stockSeat)-remaining)+" tiles";
                if(stockSound<index){
                    stockSound=index;
                    PlaySfx(DominoSfxKind.Draw);
                }
            }
            float u=Mathf.SmoothStep(0,1,(progress-index)/.8f);
            tiles[index].rectTransform.anchoredPosition=Vector2.Lerp(origin,targets[index],u)+Vector2.up*(32*Mathf.Sin(u*Mathf.PI));
            yield return null;
        }
        if(stage && stage==root && Game==match){
            stockMatch=null;
            Draw();
        }
    }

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
            nameLbl.overflowMode=TextOverflowModes.Ellipsis;
                chars[i]=Character(WalkOnLook(i),startX[i],charY,charHeight);
            }
            float skipX=w*.5f-98f, skipY=-h*.5f+56f;
            Box("Skip walk rim",skipX,skipY,156,52,Brass);
            var skipBtn=Box("Skip walk",skipX,skipY,152,48,Velvet);
            Click(skipBtn,()=>skipWalk=true);
            Label("Skip >>",skipX,skipY,140,21,Gold,true);
            counter=prevCounter;

            const float walkSeconds=2.5f, cheerSeconds=2.5f;
            float walkStart=Time.unscaledTime;
            while(stage && root==stage && dealing && !skipWalk){
                float elapsed=Time.unscaledTime-walkStart;
                if(elapsed>=walkSeconds+cheerSeconds)break;
                crowd.Sample(elapsed);
                for(int i=0;i<seats;i++){
                    var c=chars[i];
                    if(!c)continue;
                    if(elapsed<walkSeconds){
                        float u=Mathf.Clamp01(elapsed/walkSeconds);
                        float inv=1f-u;
                        float eased=1f-inv*inv*inv;
                        c.rectTransform.anchoredPosition=new Vector2(Mathf.Lerp(startX[i],targetX[i],eased),charY);
                        c.Walk(elapsed*12f+i*1.4f);
                    }else{
                        c.rectTransform.anchoredPosition=new Vector2(targetX[i],charY);
                        c.Walk(0f);
                        c.Cheer(Mathf.Sin((elapsed-walkSeconds)*6f)*.5f+.5f);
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
            int layer=Mathf.Min(2,27-i);
            targets[i]=StockOrigin+new Vector2(layer*4,layer*3);
            widths[i]=50;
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
                    int tileTheme=match.IsTeams && tile.skin>=0 && tile.skin<themes.Length ? themes[tile.skin] : themes[0];
                    var nextSprite=art.Face(tile.left,tile.right,tileTheme);
                    if(image.sprite!=nextSprite)image.sprite=nextSprite;
                }else if(u>.5f && i<dealt){
                    var nextSprite=art.Back(match.IsTeams ? 0 : themes[seatFor[i]]);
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

    bool ShouldPlayBlockReveal()
    {
        if(Game==null || !Game.IsBlocked || !Animations || finishing || dealing || home || rooms || waiting || expired || accountScreen || HasRecap || gameSettings || friendsOpen || helpOpen || inboxOpen || editing>=0 || showroom || placementShop || clothesShop || rubyShop || error!=null)
            return false;
        if(Session==null)
            return !(lastLocalBlock==Game && lastOfflineBlockRound==Game.Round);
        if(roomId==null) return false;
        return !(revealedBlocks.TryGetValue(roomId,out var round) && round==Game.Round);
    }

    void MarkBlockRevealed()
    {
        if(Game==null) return;
        if(Session==null){
            lastLocalBlock=Game;
            lastOfflineBlockRound=Game.Round;
        }else if(roomId!=null){
            revealedBlocks[roomId]=Game.Round;
        }
    }

    IEnumerator PlayBlockReveal()
    {
        var stage=root;
        var match=Game;
        if(!stage || match==null){ finishing=false; yield break; }
        finishing=true;
        int seats=match.Seats;

        var prevCounter=counter;
        counter=null;

        // Group existing live table elements (except full-bleed felt) so the table zooms out smoothly.
        var tableZoom=Node("BlockTableZoom",0,0,w,h);
        var existing=new List<Transform>();
        for(int c=0;c<stage.childCount;c++){
            var ch=stage.GetChild(c);
            if(ch==tableZoom || (feltRect && ch==feltRect)) continue;
            existing.Add(ch);
        }
        foreach(var ch in existing) ch.SetParent(tableZoom,false);

        var revealOverlay=Node("BlockRevealOverlay",0,0,w,h);
        counter=revealOverlay;
        bool skipReveal=false;

        var backdrop=Box("Block backdrop",0,0,w+60,h+60,new Color(.02f,.07f,.09f,0f));
        backdrop.raycastTarget=true;

        // Top banner
        float bannerY=h*.5f-84f;
        float bannerW=Mathf.Min(780f,w-44f);
        var bannerNode=Node("BlockBanner",0,bannerY,bannerW,98);
        counter=bannerNode;
        var bannerRim=Box("Block banner rim",0,0,bannerW,98,Gold);
        Box("Block banner body",0,0,bannerW-8,90,Dark);
        var bannerTitle=Label("GAME BLOCKED!",0,16,bannerW-32,34,Gold,true);
        bannerTitle.enableAutoSizing=true;
        bannerTitle.fontSizeMin=18;
        var bannerSub=Label("Flipping hands to count pips...",0,-22,bannerW-32,20,Mint);
        bannerSub.enableAutoSizing=true;
        bannerSub.fontSizeMin=13;
        bannerNode.localScale=Vector3.one*.82f;

        counter=revealOverlay;

        // Horizontal lineup of all seated players
        float availW=w-44f;
        float gap=22f;
        float cardW=Mathf.Min(215f,(availW-gap*(seats-1))/seats);
        float cardH=Mathf.Min(430f,h-244f);
        float stepX=cardW+gap;
        float cardY=-28f;

        var cardNodes=new RectTransform[seats];
        int maxHand=0;
        for(int i=0;i<seats;i++)
            maxHand=Mathf.Max(maxHand,match.Hands[i]?.Count??0,match.Count(i));
        int rows=maxHand<=4 ? 1 : maxHand<=14 ? 2 : 3;
        int cols=Mathf.Max(1,Mathf.CeilToInt((float)maxHand/rows));
        var cardRims=new Image[seats];
        var cardGlows=new Image[seats];
        var cardBodies=new Image[seats];
        var winBadges=new RectTransform[seats];
        var chars=new DominoCharacter[seats];
        var pipLabels=new TextMeshProUGUI[seats];
        var pipBadges=new Image[seats];
        var seatTiles=new List<Image>[seats];
        var seatFlipped=new bool[seats];
        var seatTileFlipped=new bool[seats][];

        for(int i=0;i<seats;i++){
            counter=revealOverlay;
            float cx=(i-(seats-1)*.5f)*stepX;
            var card=Node("BlockCard "+i,cx,cardY-36f,cardW,cardH);
            cardNodes[i]=card;
            counter=card;

            var glow=Box("CardGlow "+i,0,0,cardW+22,cardH+22,new Color(1f,.81f,.44f,.38f));
            glow.gameObject.SetActive(false);
            cardGlows[i]=glow;

            cardRims[i]=Box("CardRim "+i,0,0,cardW+6,cardH+6,Brass);
            cardBodies[i]=Box("CardBody "+i,0,0,cardW,cardH,Velvet);

            // Winner badge (hidden until Phase 3)
            var wb=Node("WinBadge "+i,0,cardH*.5f-2,Mathf.Min(148f,cardW-16f),34);
            counter=wb;
            Box("WinBadgeRim "+i,0,0,Mathf.Min(148f,cardW-16f),34,Paper);
            Box("WinBadgeFill "+i,0,0,Mathf.Min(144f,cardW-20f),30,Gold);
            var wbLbl=Label("WINNER!",0,0,Mathf.Min(138f,cardW-26f),19,Dark,true);
            wbLbl.enableAutoSizing=true;
            wbLbl.fontSizeMin=12;
            wb.gameObject.SetActive(false);
            winBadges[i]=wb;
            counter=card;

            // Character
            float charH=Mathf.Clamp(cardH*.35f,108f,162f);
            float charY=cardH*.5f-charH*.5f-22f;
            chars[i]=Character(WalkOnLook(i),0,charY,charH);

            // Nameplate
            float nameY=charY-charH*.5f-18f;
            Box("NamePlate "+i,0,nameY,cardW-16f,30,Dark);
            string playerName=i==0?(string.IsNullOrWhiteSpace(Session?.DisplayName)?Names[0]:Session.DisplayName):(i<Names.Length?Names[i]:"Player "+(i+1));
            var nameLbl=Label(playerName,0,nameY,cardW-24f,19,i==0?Gold:Paper,true);
            nameLbl.enableAutoSizing=true;
            nameLbl.fontSizeMin=12;
            nameLbl.overflowMode=TextOverflowModes.Ellipsis;

            // Remaining dominoes (start face-down)
            var hand=match.Hands[i];
            int tileCount=hand!=null && hand.Count>0 ? hand.Count : match.Count(i);
            seatTiles[i]=new List<Image>(tileCount);
            seatTileFlipped[i]=new bool[tileCount];
            float tileTop=nameY-24f;
            float pipY=-cardH*.5f+28f;
            float tileBottom=pipY+24f;
            float tileAreaH=Mathf.Max(44f,tileTop-tileBottom);
            float tileCenterY=(tileTop+tileBottom)*.5f;
            float maxTw=(cardW-22f-(cols-1)*5f)/cols;
            float maxTh=(tileAreaH-(rows-1)*6f)/rows;
            float tw=Mathf.Min(maxTw,maxTh*.5f,38f);
            float th=tw*2f;
            for(int j=0;j<tileCount;j++){
                int r=j/cols;
                int c=j%cols;
                int inRow=Mathf.Min(cols,tileCount-r*cols);
                float tx=(c-(inRow-1)*.5f)*(tw+5f);
                float ty=tileCenterY+((rows-1)*.5f-r)*(th+6f);
                var img=Box("RevealTile "+i+"_"+j,tx,ty,tw,th,Color.white,art.Back(match.IsTeams ? 0 : themes[i]));
                seatTiles[i].Add(img);
            }

            // Pip total badge (populated once flipped)
            pipBadges[i]=Box("PipBadge "+i,0,pipY,cardW-20f,34,Dark);
            pipLabels[i]=Label("",0,pipY,cardW-28f,21,Gold,true);
            pipLabels[i].enableAutoSizing=true;
            pipLabels[i].fontSizeMin=12;

            card.localScale=Vector3.zero;
        }

        counter=revealOverlay;
        float skipX=w*.5f-98f, skipY=-h*.5f+44f;
        Box("Skip block rim",skipX,skipY,156,48,Brass);
        var skipBtn=Box("Skip block",skipX,skipY,152,44,Velvet);
        Click(skipBtn,()=>skipReveal=true);
        Label("Skip >>",skipX,skipY,140,20,Gold,true);
        counter=prevCounter;

        bool announcedWinner=false;
        float startTime=Time.unscaledTime;
        while(stage && root==stage && finishing && !skipReveal){
            float elapsed=Time.unscaledTime-startTime;
            if(elapsed>=3.6f) break;

            // Phase 1 (0.0s - 0.65s): Zoom out live table & fade in backdrop + header
            float p1=Mathf.Clamp01(elapsed/.65f);
            float p1Ease=1f-(1f-p1)*(1f-p1)*(1f-p1);
            if(tableZoom) tableZoom.localScale=Vector3.one*Mathf.Lerp(1f,.78f,p1Ease);
            backdrop.color=new Color(.02f,.07f,.09f,.82f*p1Ease);
            bannerNode.localScale=Vector3.one*Mathf.Lerp(.82f,1f,p1Ease);

            // Phase 2 (0.65s - 2.0s): Characters step up & flip hands
            if(elapsed>=.48f){
                for(int i=0;i<seats;i++){
                    float cardStart=.50f+i*.07f;
                    float cu=Mathf.Clamp01((elapsed-cardStart)/.28f);
                    float cEase=1f-(1f-cu)*(1f-cu)*(1f-cu);
                    cardNodes[i].localScale=Vector3.one*cEase;
                    cardNodes[i].anchoredPosition=new Vector2(cardNodes[i].anchoredPosition.x,Mathf.Lerp(cardY-36f,cardY,cEase));

                    float flipStart=.88f+i*.22f;
                    float flipDur=.32f;
                    if(elapsed>=flipStart){
                        float fu=Mathf.Clamp01((elapsed-flipStart)/flipDur);
                        float sx=Mathf.Max(.02f,Mathf.Abs(1f-2f*fu));
                        var hand=match.Hands[i];
                        var tiles=seatTiles[i];
                        for(int j=0;j<tiles.Count;j++){
                            tiles[j].rectTransform.localScale=new Vector3(sx,1f,1f);
                            if(fu>=.5f && !seatTileFlipped[i][j]){
                                seatTileFlipped[i][j]=true;
                                if(hand!=null && j<hand.Count){
                                    int tileTheme=match.IsTeams && hand[j].skin>=0 && hand[j].skin<themes.Length ? themes[hand[j].skin] : themes[i];
                                    tiles[j].sprite=art.Face(hand[j].left,hand[j].right,tileTheme);
                                }
                            }
                        }
                        if(fu>=.5f && !seatFlipped[i]){
                            seatFlipped[i]=true;
                            PlaySfx(DominoSfxKind.Place);
                            int pips=match.PipTotal(i);
                            int tc=tiles.Count;
                            pipLabels[i].text=pips>=0
                                ? (pips==1 ? "1 pip" : pips+" pips")
                                : (tc+(tc==1 ? " tile" : " tiles"));
                        }
                    }
                }
            }

            // Phase 3 (2.0s - 3.6s): Winner announcement & cheer
            if(elapsed>=2.0f){
                if(!announcedWinner){
                    announcedWinner=true;
                    if(match.Winner>=0 && match.Winner<seats){
                        int ws=match.Winner;
                        cardGlows[ws].gameObject.SetActive(true);
                        cardRims[ws].color=Gold;
                        cardBodies[ws].color=new Color32(24,78,74,255);
                        pipBadges[ws].color=Gold;
                        pipLabels[ws].color=Dark;
                        winBadges[ws].gameObject.SetActive(true);
                        bannerRim.color=Gold;
                        bannerTitle.color=Gold;
                        string winName=ws<Names.Length && !string.IsNullOrWhiteSpace(Names[ws]) ? Names[ws] : "Player "+(ws+1);
                        bannerTitle.text=ws==0 ? "YOU WIN THE BLOCK!" : winName.ToUpperInvariant()+" WINS THE BLOCK!";
                        int winPips=match.PipTotal(ws);
                        bannerSub.text=winPips>=0 ? "Lowest pip count ("+winPips+(winPips==1 ? " pip)" : " pips)") : "Lowest pip count";
                        bannerSub.color=Mint;
                        PlaySfx(DominoSfxKind.Win);
                    }else{
                        bannerRim.color=SixRedBright;
                        bannerTitle.color=SixRedBright;
                        bannerTitle.text="BLOCKED — NO POINT";
                        bannerSub.text="Lowest hand has 0 wins (Cut-Throat rule)";
                        bannerSub.color=Paper;
                    }
                }
                if(match.Winner>=0 && match.Winner<seats && chars[match.Winner]){
                    float pulse=Mathf.Sin((elapsed-2.0f)*8f)*.5f+.5f;
                    chars[match.Winner].Cheer(pulse);
                    cardGlows[match.Winner].color=new Color(1f,.81f,.44f,.28f+.22f*pulse);
                }
            }

            yield return null;
        }

        if(revealOverlay) Destroy(revealOverlay.gameObject);
        finishing=false;
        if(this) Draw();
    }
}
