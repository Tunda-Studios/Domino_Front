using UnityEngine;
using System.Collections;
using Image = UnityEngine.UI.Image;

public sealed partial class LocalDominoTable
{
    static readonly string[] FxNames = {"Gold Rush","Voltage","Meteor","Super Slam","Raise the Roof"};
    static readonly string[] FxSubtitles = {"Sky dive","Lightning strike","Comet drop","Table break","Raise the Roof"};
    static readonly string[] PlacementNames = {"Classic","Gold Spark","Voltage Arc","Meteor Pop"};
    static readonly string[] PlacementSubtitles = {"Clean wood clack","Golden burst","Electric crackle","Fiery flare"};
    // Player data selects an approved phrase by ID. Never render network text as a shout.
    static readonly string[] WordNames={"Dominos","Bumbaclot!","Rasssss!"};
    readonly int[] seatWords=new int[4];
    bool[] ownedWords={true,false,false};
    Newtonsoft.Json.Linq.JArray words;
    int equippedWord;
    bool wordShop;

    string WinningWord(int seat)
    {
        int id=multiplayer ? seatWords[seat] : seat==0 ? equippedWord : 0;
        return WordNames[ValidStyle(id,WordNames.Length)];
    }

    bool finishing, showroom, placementShop, capturingPlacement;
    int landingIndex, equipped, equippedPlacement, confirmPlacement=-1;
    int[] placementPrices=new int[PlacementNames.Length];
    bool[] ownedPlacements={true,false,false,false};
    readonly int[] seatPlacements=new int[4];
    Newtonsoft.Json.Linq.JArray placements;
    Image landingFace;

    // Keep the table's measured bends, orientation, actual faces and seat themes.
    readonly System.Collections.Generic.List<Image> chainFaces=new System.Collections.Generic.List<Image>();

    sealed class FinishLayout
    {
        public Vector2 end;
        public float angle, width;
        public RectTransform[] pieces;
        public Vector2[] offsets;
    }

    FinishLayout FrameChain(float centerY,float maxWidth,float maxHeight)
    {
        var bounds=new Bounds();
        for(int i=0;i<chainFaces.Count;i++){
            var rect=chainFaces[i].rectTransform;
            var size=rect.rect.size;
            if(Mathf.Abs(rect.right.y)>.5f)size=new Vector2(size.y,size.x);
            var box=new Bounds(rect.anchoredPosition,size);
            if(i==0)bounds=box;else bounds.Encapsulate(box);
        }
        var last=landingFace.rectTransform;
        float scale=Mathf.Min(86/last.rect.width,maxWidth/bounds.size.x,maxHeight/bounds.size.y);
        Vector2 Map(RectTransform face)=>(face.anchoredPosition-(Vector2)bounds.center)*scale+Vector2.up*centerY;
        var layout=new FinishLayout{
            end=Map(last),angle=Mathf.DeltaAngle(0,last.localEulerAngles.z),width=last.rect.width*scale,
            pieces=new RectTransform[chainFaces.Count-1],offsets=new Vector2[chainFaces.Count-1]
        };
        int index=0;
        foreach(var face in chainFaces){
            if(face==landingFace)continue;
            var pos=Map(face.rectTransform);
            var copy=Box("Chain "+index,pos.x,pos.y,layout.width,layout.width*2,Color.white,face.sprite).rectTransform;
            copy.localRotation=face.rectTransform.localRotation;
            layout.pieces[index]=copy;
            layout.offsets[index++]=pos-layout.end;
        }
        return layout;
    }

    static int ValidStyle(int value,int count) => value>=0 && value<count ? value : 0;

    static int ReadStyle(Newtonsoft.Json.Linq.JObject state,string inventory,string selection,int count,out bool[] ownership)
    {
        ownership=new bool[count];
        ownership[0]=true;
        if(state[inventory] is Newtonsoft.Json.Linq.JArray ids)
            foreach(var item in ids)
                if(item.Type==Newtonsoft.Json.Linq.JTokenType.Integer)
                    ownership[ValidStyle((int)item,count)]=true;
        int id=ValidStyle((int?)state[selection]??0,count);
        return ownership[id] ? id : 0;
    }

    void ResetStyles()
    {
        equipped=equippedPlacement=equippedWord=0;
        wordShop=false;
        words=null;
        ownedWords=new bool[WordNames.Length];
        ownedWords[0]=true;
        System.Array.Clear(seatWords,0,seatWords.Length);
        effects=placements=null;
        owned=new bool[FxNames.Length];
        ownedPlacements=new bool[PlacementNames.Length];
        owned[0]=ownedPlacements[0]=true;
        System.Array.Clear(seatEffects,0,seatEffects.Length);
        System.Array.Clear(seatPlacements,0,seatPlacements.Length);
    }

    // Winning tiles never fall through to a placement, even with finishers disabled.
    static (bool slam,bool burst) MoveEffects(bool winning,bool finishers,bool placements)
        => (winning && finishers,!winning && placements);

    void FinishOrDraw(bool left,bool placed)
    {
        if(!placed || Game.Board.Count==0 || gameSettings || chatPanel || home || friendsOpen || error!=null){
            Draw();
            return;
        }
        landingIndex=left?0:Game.Board.Count-1;
        int seat=int.Parse(Game.Board[landingIndex].ownerId);
        winningSeat=seat;
        bool winning=Game.Finished && Game.Winner==seat && Game.Count(seat)==0;
        var move=MoveEffects(winning,FinishersOn,PlacementsOn);
        bool partnerHighlight=!move.slam && Game.IsTeams && seat==2;
        finishing=move.slam;
        capturingPlacement=move.burst || partnerHighlight;
        landingFace=null;
        Draw();
        capturingPlacement=false;
        if(!finishing || !landingFace){
            finishing=false;
            if(placed) PlaySfx(Game.Finished && (Game.Winner==0 || (Game.IsTeams && Game.Winner==2)) ? DominoSfxKind.Win : DominoSfxKind.Place);
            if(move.burst && landingFace!=null){
                int pStyle=multiplayer ? seatPlacements[seat] : seat==0 ? equippedPlacement : 0;
                if(pStyle>0) StartCoroutine(PlacementBurst(landingFace.rectTransform,pStyle-1));
            }
            if(partnerHighlight && placed && landingFace!=null && landingIndex>=0 && landingIndex<Game.Board.Count)
                StartCoroutine(PartnerPlayHighlight(landingFace.rectTransform,Game.Board[landingIndex]));
            landingFace=null;
            if(ShouldPlayBlockReveal()){
                MarkBlockRevealed();
                StartCoroutine(PlayBlockReveal());
            }
            return;
        }
        PlaySfx(seat==0 ? DominoSfxKind.Win : DominoSfxKind.Slam);
        int style=multiplayer ? seatEffects[seat] : seat==0 ? equipped : 0;
        StartCoroutine(Slam(style,WinningWord(seat)));
    }

    IEnumerator PartnerPlayHighlight(RectTransform tile,Domino played)
    {
        var stage=root;
        if(!stage || !tile || played==null) yield break;
        var pos=tile.anchoredPosition;
        float haloSize=Mathf.Max(tile.rect.width,tile.rect.height)*2.2f;
        var prevCounter=counter;
        counter=null;
        var halo=Box("PartnerHalo",pos.x,pos.y,haloSize,haloSize,new Color(Mint.r,Mint.g,Mint.b,0f),art.Glow);
        halo.transform.SetSiblingIndex(tile.GetSiblingIndex());
        float badgeY=h*.5f-246f;
        var callout=Node("PartnerCallout",0,badgeY,340,42);
        counter=callout;
        var rim=Box("PartnerCalloutRim",0,0,344,44,Gold);
        var bg=Box("PartnerCalloutBg",0,0,338,38,Dark);
        var txt=Label("PARTNER PLAYED "+played.left+" | "+played.right,0,0,324,20,Mint,true);
        txt.enableAutoSizing=true;
        txt.fontSizeMin=13;
        counter=prevCounter;
        const float dur=.95f;
        for(float clock=0;clock<dur;clock+=Time.deltaTime){
            if(!stage || stage!=root) yield break;
            float u=Mathf.Clamp01(clock/dur);
            float fadeIn=Mathf.Clamp01(clock/.12f);
            float fadeOut=Mathf.Clamp01((dur-clock)/.22f);
            float alpha=fadeIn*fadeOut;
            float pulse=.5f+.5f*Mathf.Sin(clock*13f);
            if(halo){
                var c=Color.Lerp(Mint,Gold,pulse);
                c.a=.72f*alpha;
                halo.color=c;
                halo.rectTransform.localScale=Vector3.one*(.92f+.22f*pulse);
            }
            if(tile){
                float pop=1f+.16f*Mathf.Sin(Mathf.Clamp01(clock/.26f)*Mathf.PI)+.04f*pulse*(1f-u);
                tile.localScale=Vector3.one*pop;
            }
            if(callout){
                callout.localScale=Vector3.one*(.94f+.06f*fadeIn);
                if(rim) rim.color=new Color(Gold.r,Gold.g,Gold.b,alpha);
                if(bg) bg.color=new Color(Dark.r,Dark.g,Dark.b,.92f*alpha);
                if(txt) txt.color=new Color(Mint.r,Mint.g,Mint.b,alpha);
            }
            yield return null;
        }
        if(tile) tile.localScale=Vector3.one;
        if(halo) Destroy(halo.gameObject);
        if(callout) Destroy(callout.gameObject);
    }

    IEnumerator PlacementBurst(RectTransform tile,int impactStyle)
    {
        var stage=root;
        if(!stage || !tile) yield break;
        var pos=tile.anchoredPosition;
        var prevCounter=counter;
        counter=null;
        var burst=Node("PlacementBurst",pos.x,pos.y,1100,820).gameObject.AddComponent<DominoImpact>();
        counter=prevCounter;
        burst.raycastTarget=false;
        burst.rectTransform.localScale=Vector3.one*.34f;
        for(float clock=0;clock<.45f;clock+=Time.deltaTime){
            if(!stage || stage!=root || !burst) yield break;
            burst.Sample(impactStyle,clock*1.45f);
            if(tile) tile.localScale=Vector3.one*(1f+.14f*Mathf.Sin(Mathf.Clamp01(clock/.16f)*Mathf.PI));
            yield return null;
        }
        if(tile) tile.localScale=Vector3.one;
        if(burst) Destroy(burst.gameObject);
    }

    void PreviewPlacement(int id)
    {
        if(finishing) return;
        StartCoroutine(PlacementPreviewAnim(id));
    }

    IEnumerator PlacementPreviewAnim(int id)
    {
        finishing=true;
        Draw();
        var stage=root;
        Label("CARD PLACEMENT   /   "+PlacementNames[id]+"   ("+PlacementSubtitles[id]+")",0,h*.5f-60,860,28,Mint,true);
        for(int i=0;i<3;i++){
            var sample=Box("Sample chain",(i-1.5f)*178+21.5f,-42,86,172,Color.white,art.Face(i+1,i+2,themes[0]));
            sample.rectTransform.localRotation=Quaternion.Euler(0,0,90);
        }
        var end=new Vector2(245.5f,-42);
        var start=new Vector2(245.5f,-240);
        var tile=Box("Preview placement",start.x,start.y,86,172,Color.white,art.Face(4,4,themes[0])).rectTransform;
        for(float clock=0;clock<.18f;clock+=Time.deltaTime){
            if(!stage || stage!=root || !tile){finishing=false;yield break;}
            float u=Mathf.SmoothStep(0,1,clock/.18f);
            tile.anchoredPosition=Vector2.Lerp(start,end,u);
            tile.localScale=Vector3.one*(1.12f-.12f*u);
            yield return null;
        }
        if(!stage || stage!=root || !tile){finishing=false;yield break;}
        tile.anchoredPosition=end;
        tile.localScale=Vector3.one;
        PlaySfx(DominoSfxKind.Place);
        DominoImpact burst=null;
        if(id>0){
            burst=Node("PreviewBurst",end.x,end.y,1100,820).gameObject.AddComponent<DominoImpact>();
            burst.raycastTarget=false;
            burst.rectTransform.localScale=Vector3.one*.34f;
        }
        for(float clock=0;clock<.45f;clock+=Time.deltaTime){
            if(!stage || stage!=root){finishing=false;yield break;}
            if(burst) burst.Sample(id-1,clock*1.45f);
            if(tile) tile.localScale=Vector3.one*(1f+.14f*Mathf.Sin(Mathf.Clamp01(clock/.16f)*Mathf.PI));
            yield return null;
        }
        if(tile) tile.localScale=Vector3.one;
        if(burst) Destroy(burst.gameObject);
        yield return new WaitForSeconds(.35f);
        finishing=false;
        if(this && stage==root) Draw();
    }

    void Preview(int style,int word)
    {
        if(finishing)return;
        finishing=true;
        Draw();
        Label(FxNames[style]+"   /   "+FxSubtitles[style],0,h*.5f-60,800,33,Mint,true);
        for(int i=0;i<3;i++){
            var sample=Box("Sample chain",(i-1.5f)*178+21.5f,-72,86,172,Color.white,art.Face(i+1,i+2,themes[0]));
            chainFaces.Add(sample);
            sample.rectTransform.localRotation=Quaternion.Euler(0,0,90);
        }
        landingFace=Box("Preview tile",245.5f,-72,86,172,Color.white,art.Face(4,4,themes[0]));
        chainFaces.Add(landingFace);
        StartCoroutine(Slam(style,WordNames[ValidStyle(word,WordNames.Length)]));
    }

    IEnumerator Slam(int style,string headline)
    {
        if(style==RoofId){
            yield return RaiseTheRoof(headline);
            yield break;
        }
        if(style==SuperSlamId){
            yield return SuperSlam(headline);
            yield break;
        }
        var stage=root;
        var tile=landingFace.rectTransform;
        var end=tile.anchoredPosition;
        float angle=Mathf.DeltaAngle(0,tile.localEulerAngles.z);
        float flight=style==0?1.95f:1.12f;
        float altitude=Mathf.Max(end.y+80,Mathf.Min(h*.5f-158,330));
        float direction=end.x<0?-1:1;
        float exitX=Mathf.Clamp(end.x-415,-w*.31f,w*.25f);
        var exit=new Vector2(exitX,altitude-54);
        var veil=Box("Focus",0,0,w+50,h+50,Shade);
        veil.raycastTarget=true;
        var burst=Node("Impact",end.x,end.y,w*2,h*2).gameObject.AddComponent<DominoImpact>();
        burst.raycastTarget=false;
        var drop=Node("Airborne",0,0,w,h).gameObject.AddComponent<DominoDrop>();
        drop.raycastTarget=false;
        var winner=Character(WinnerLook,0,0,168);
        drop.customJumper=winner!=null;
        tile.SetAsLastSibling();
        float titleY=showroom ? -253 : -h*.5f+265;
        var banner=Box("Winner",0,titleY,550,90,Dark);
        var title=Label(headline,0,titleY,530,54,DominoImpact.Accent(style),true);
        title.enableAutoSizing=true;
        for(float clock=0;clock<flight+1.45f;clock+=Time.deltaTime){
            if(!stage || stage!=root || !tile)break;
            float t=clock-flight;
            float u=Mathf.Clamp01((clock-(style==0?.8f:0))/(flight-(style==0?.8f:0)));
            float arc=Mathf.Sin(Mathf.PI*u);
            float punch=Mathf.Clamp01(1-t*5);
            float zoom=style==0?Mathf.SmoothStep(.32f,1,Mathf.Clamp01(u*2)):1;
            float speed=(w*.5f+exitX+210)/.8f;
            var plane=new Vector2(exitX+52+(clock-.8f)*speed,altitude);
            var origin=style==0?exit:new Vector2(style==1?end.x:-direction*w*.38f,h*.5f+130);
            var pos=Vector2.Lerp(origin,end,u*u);
            if(style==0)pos.x=Mathf.Lerp(origin.x,end.x,1-(1-u)*(1-u));
            tile.gameObject.SetActive(style!=0 || u>0);
            tile.anchoredPosition=pos;
            float scale=t<0 ? zoom*(1+arc*(style==0?.38f:1.3f)) : 1+.21f*punch*Mathf.Sin(44*t);
            tile.localScale=Vector3.one*scale;
            tile.localRotation=Quaternion.Euler(0,0,angle*u-arc*(style==2?160:12));
            float radius=tile.rect.height*.5f*scale;
            var grip=pos+(Vector2)(tile.localRotation*Vector3.up)*radius;
            drop.Sample(style,plane,style==0?grip:pos,end,u,t,zoom);
            if(winner){
                bool flying=style==0 && t<0;
                var player=winner.rectTransform;
                player.anchoredPosition=flying?grip+Vector2.up*68*zoom:new Vector2(-345,titleY+12+14*Mathf.Abs(Mathf.Sin(t*9)));
                player.localScale=Vector3.one*(flying?(u>0?zoom:0):Mathf.Clamp01(t*6));
                winner.Cheer(flying?.5f:Mathf.Abs(Mathf.Sin(t*6)));
            }
            veil.color=new Color(0,.025f,.06f,.52f*Mathf.Clamp01(Mathf.Min(clock*6,1-t*1.55f)));
            if(t>=0)stage.anchoredPosition=new Vector2(Mathf.Sin(t*109),Mathf.Cos(t*82))*punch*10;
            burst.Sample(style,t);
            float pop=Mathf.Clamp01(t*6)*Mathf.Clamp01((1.4f-t)*5);
            banner.rectTransform.localScale=title.rectTransform.localScale=Vector3.one*(pop*(1+.13f*Mathf.Sin(18*t)*Mathf.Exp(-4*t)));
            yield return null;
        }
        finishing=false;
        landingFace=null;
        Draw();
    }

    readonly int[] savedSeats={0,1,2,3};
    int coins, reward, bonus, confirm=-1, walletVersion;
    int[] prices=new int[FxNames.Length];
    bool[] owned={true,false,false,false,false};
    bool loading, walletReady;
    string notice;
    // Restore com.unity.purchasing 5.6.2 before enabling DOMINO_RUBIES.
    bool rubyShop;
#if DOMINO_RUBIES
    int rubies;
    bool CheckoutBusy => store?.Busy==true;
    void CloseCheckout() { store?.Dispose(); store=null; rubies=0; }
    RubyStore store;
    int packAmount=60;
    (string id,int amount)[] rubyPacks={
        ("domino_rubies_30",30),
        ("domino_rubies_60",60),
        ("domino_rubies_150",150),
        ("domino_rubies_350",350),
        ("domino_rubies_800",800),
        ("domino_rubies_2200",2200)
    };

    void ConfigureStore(Newtonsoft.Json.Linq.JObject state)
    {
        var loaded=new System.Collections.Generic.List<(string id,int amount)>();
        var list=state["packs"] as Newtonsoft.Json.Linq.JArray;
        if (list!=null)
        {
            foreach (var entry in list)
            {
                string id=(string)entry?["id"];
                int amount=(int?)entry?["amount"]??0;
                if (!string.IsNullOrWhiteSpace(id) && amount>0) loaded.Add((id,amount));
            }
        }
        if (loaded.Count==0)
        {
            string id=(string)state["pack"]?["id"];
            int amount=(int?)state["pack"]?["amount"]??60;
            if (!string.IsNullOrWhiteSpace(id) && amount>0) loaded.Add((id,amount));
        }
        if (loaded.Count>0) rubyPacks=loaded.ToArray();
        packAmount=rubyPacks[0].amount;
        if (!Session.SignedIn || !Session.Secure || store!=null || Application.isEditor) return;
        string platform=Application.platform==RuntimePlatform.Android ? "google" :
            Application.platform==RuntimePlatform.IPhonePlayer ? "apple" : null;
        if (platform==null || System.Array.IndexOf(state["stores"].ToObject<string[]>(),platform)<0) return;
        string[] productIds=new string[rubyPacks.Length];
        for (int i=0;i<rubyPacks.Length;i++) productIds[i]=rubyPacks[i].id;
        store=new RubyStore(Session,platform,(string)state["account"],productIds,
            (message,refresh)=>{
                if (refresh) { Wallet(); return; }
                notice=message;
                if ((showroom || placementShop || clothesShop || editing>=0 || rubyShop) && !finishing) Draw();
            });
        store.Connect();
    }

    void BuyRubies()
    {
        confirm=confirmPlacement=-1;
        previewTheme=-1;
        showroom=placementShop=clothesShop=false;
        editing=-1;
        notice=Session?.SignedIn!=true ? "Sign in to buy Rubies so purchases stay linked to your account." : null;
        rubyShop=true;
        Draw();
    }

    void BuyRubyPack(string productId)
    {
        if (Session?.SignedIn!=true)
            notice="Sign in to buy Rubies so purchases stay linked to your account.";
        else if (store==null || store.PriceFor(productId)==null)
            notice="Mobile checkout requires a connected Google Play or Apple storefront.";
        else if (!store.Busy)
            store.Buy(productId);
        Draw();
    }

#else
    bool CheckoutBusy => false;
    void CloseCheckout() {}
#endif

    static bool CanOffer(string currency)
    {
#if DOMINO_RUBIES
        if (currency=="Rubies") return true;
#endif
        return currency=="Coins" || currency=="free";
    }

    string Currency(int id) => effects!=null && id>=0 && id<effects.Count ? (string)effects[id]["currency"] : "Coins";
#if DOMINO_RUBIES
    string PlacementCurrency(int id) => placements!=null && id>=0 && id<placements.Count ? (string)placements[id]["currency"] : id==0 ? "free" : id==3 ? "Rubies" : "Coins";
#else
    string PlacementCurrency(int id) => placements!=null && id>=0 && id<placements.Count ? (string)placements[id]["currency"] : "Coins";
#endif

    void PlacementAction(int id)
    {
        if (loading || Session==null || !walletReady || equippedPlacement==id) return;
        if (ownedPlacements[id]) { Wallet("equipPlacement",id); return; }
        notice=null;
        confirm=-1;
        confirmPlacement=id;
        Draw();
    }

    async void Wallet(string action=null,int id=0)
    {
        if (Session==null || loading || (InCollection && action!=null && action.StartsWith("buy"))) return;
        var source=Session;
        long priorDay=schedule==null?0:dailyResetAt;
        var previous=(int[])savedSeats.Clone();
        int request=++walletVersion;
        loading=true;
        notice=null;
        confirm=confirmPlacement=-1;
        if ((home || showroom || placementShop || clothesShop || editing>=0 || rubyShop) && !finishing && !inboxOpen) Draw();
        try
        {
            var quote=action=="buyWord"?words?[id]:action=="buyPlacement"?placements?[id]:action=="buyTheme"?sets[id]:action=="buy"?effects[id]:null;
            if ((action=="buyWord" || action=="buyPlacement" || action=="buyTheme" || action=="buy") &&
                !CanOffer((string)quote?["currency"])) throw new System.InvalidOperationException();
            var state=await source.Finishers(action,id,action=="themes"?practiceSeats:null,quote as Newtonsoft.Json.Linq.JObject);
            if (!this || source!=Session || request!=walletVersion) return;
            ReadCharacter(state);
            if(InCollection)InitClothesDraft();
            themePrices=state["themePrices"].ToObject<int[]>();
            unlocked=state["themes"].ToObject<int[]>();
            sets=(Newtonsoft.Json.Linq.JArray)state["catalog"]["themes"];
            effects=(Newtonsoft.Json.Linq.JArray)state["catalog"]["effects"];
            placements=state["catalog"]?["placements"] as Newtonsoft.Json.Linq.JArray;
            for(int i=0;i<sets.Count && i<DominoArt.Titles.Length;i++) DominoArt.Titles[i]=(string)sets[i]["name"];
            for(int i=0;i<effects.Count && i<FxNames.Length;i++) {
                string fxName=(string)effects[i]["name"];
                if(!string.IsNullOrWhiteSpace(fxName)) FxNames[i]=fxName;
                string fxSub=(string)effects[i]["subtitle"];
                if(!string.IsNullOrWhiteSpace(fxSub)) FxSubtitles[i]=fxSub;
            }
            if(placements!=null) {
                for(int i=0;i<placements.Count && i<PlacementNames.Length;i++) {
                    string pName=(string)placements[i]["name"];
                    if(!string.IsNullOrWhiteSpace(pName)) PlacementNames[i]=pName;
                    string pSub=(string)placements[i]["subtitle"];
                    if(!string.IsNullOrWhiteSpace(pSub)) PlacementSubtitles[i]=pSub;
                }
            }
            var catalog=state["catalog"] as Newtonsoft.Json.Linq.JObject;
            if(catalog!=null) {
                var bots=catalog["bots"]?.ToObject<string[]>();
                if(bots!=null && bots.Length==3) ApplyBotNames(bots);
                var rules=catalog["rules"] as Newtonsoft.Json.Linq.JObject;
                if(rules!=null) {
                    int tw=(int?)rules["targetWins"]??ruleTargetWins;
                    if(tw>=1) ruleTargetWins=tw;
                    int qs=(int?)rules["quickSeconds"]??ruleQuickSeconds;
                    if(qs>=10) ruleQuickSeconds=qs;
                    int bs=(int?)rules["blitzSeconds"]??ruleBlitzSeconds;
                    if(bs>=10) ruleBlitzSeconds=bs;
                    int ll=(int?)rules["leaderboardLimit"]??ruleLeaderboardLimit;
                    if(ll>=1) ruleLeaderboardLimit=ll;
                    var pt=rules["privateTimers"]?.ToObject<int[]>();
                    if(pt!=null && pt.Length>0) {
                        bool validTimers=true;
                        foreach(int t in pt) if(t<10) { validTimers=false; break; }
                        if(validTimers) {
                            rulePrivateTimers=pt;
                            if(System.Array.IndexOf(rulePrivateTimers,duration)<0) duration=rulePrivateTimers[0];
                        }
                    }
                }
                var mod=catalog["moderation"] as Newtonsoft.Json.Linq.JObject;
                if(mod!=null) {
                    int maxLen=(int?)mod["maxMessageLength"]??chatMaxLength;
                    if(maxLen>=20 && maxLen<=2000) {
                        chatMaxLength=maxLen;
                        if(chatInput) chatInput.characterLimit=chatMaxLength;
                    }
                }
            }
            var saved=state["seatThemes"]?.ToObject<int[]>();
            for(int i=0;i<4;i++) {
                int slot=saved!=null && saved.Length==4 ? saved[i] : i;
                practiceSeats[i]=Owns(slot) && Visible(sets,slot) ? slot : 0;
                if(i==0 || !multiplayer)themes[i]=practiceSeats[i];
            }
            practiceSeats.CopyTo(savedSeats,0);
            schedule=state["catalog"]["dailyCoins"].ToObject<int[]>();
            var daily=state["daily"];
            day=(int)daily["index"];
            claimed=(bool)daily["claimed"];
            claimValue=(int)daily["amount"];
            dailyResetAt=(long)daily["resetAt"];
            if(claimed) dailyPopup=false;
            resetTime=Time.realtimeSinceStartupAsDouble+System.Math.Max(1,((long)daily["resetAt"]-(long)daily["serverTime"])/1000.0);
            coins=(int)state["coins"];
#if DOMINO_RUBIES
            rubies=(int)state["rubies"];
#endif
            prices=state["prices"].ToObject<int[]>();
            reward=(int)state["roundReward"];
            bonus=(int)state["winBonus"];
            equipped=ReadStyle(state,"owned","equipped",FxNames.Length,out owned);
            var pPrices=state["placementPrices"]?.ToObject<int[]>();
            if (pPrices!=null && pPrices.Length>0) placementPrices=pPrices;
            else if (placements!=null) {
                placementPrices=new int[PlacementNames.Length];
                for(int i=0;i<placements.Count && i<placementPrices.Length;i++) placementPrices[i]=(int?)placements[i]["price"]??0;
            }
            equippedPlacement=ReadStyle(state,"ownedPlacements","equippedPlacement",PlacementNames.Length,out ownedPlacements);
            words=catalog?["words"] as Newtonsoft.Json.Linq.JArray;
            if(words!=null)for(int i=0;i<words.Count && i<WordNames.Length;i++){
                string name=(string)words[i]["name"];
                if(!string.IsNullOrWhiteSpace(name))WordNames[i]=name;
            }
            equippedWord=ReadStyle(state,"ownedWords","equippedWord",WordNames.Length,out ownedWords);
            walletReady=true;
#if DOMINO_RUBIES
            ConfigureStore(state);
#endif
            DailyNotice(action,priorDay);
            if (action=="buyTheme")
            {
                notice=DominoArt.Titles[id]+" unlocked! Tap Equip to use it.";
                previewTheme=id;
            }
            else if(action=="themes") notice="Tiles saved to your profile.";
            else if(action=="daily") notice=null;
            else if(action=="buyWord" || action=="equipWord")
                notice=equippedWord==id ? WordNames[id]+" equipped" : "Word not equipped. Refresh the shop.";
            else if(action=="buyPlacement" || action=="equipPlacement") notice=PlacementNames[id]+" placement equipped";
            else if(action!=null) notice=FxNames[id]+" finisher equipped";
        }
        catch (System.Exception)
        {
            walletReady=false;
            if(action=="daily" && !dailyPopup)ShowToast("Reward unconfirmed   /   Retry on Home",false);
            if(action=="themes") {
                previous.CopyTo(practiceSeats,0);
                for(int i=0;i<(multiplayer?1:4);i++)themes[i]=previous[i];
            }
            notice="Could not refresh inventory. Reopen FX to retry.";
        }
        finally
        {
            if (this && request==walletVersion)
            {
                loading=false;
                RefreshAfterBackgroundLoad();
            }
        }
    }

    void ShopAction(int id)
    {
        if (loading || Session==null || !walletReady || equipped==id) return;
        if (owned[id]) { Wallet("equip",id); return; }
        notice=null;
        confirmPlacement=-1;
        confirm=id;
        Draw();
    }

    void WordAction(int id)
    {
        if(loading || Session==null || !walletReady || id==equippedWord || !WordAvailable(id)) return;
        if(ownedWords[id]) { Wallet("equipWord",id);return; }
        notice=null;
        confirmPlacement=-1;
        confirm=id;
        Draw();
    }

    bool WordAvailable(int id)
    {
        if(words==null || id<0 || id>=WordNames.Length || id>=words.Count) return false;
        var item=words[id] as Newtonsoft.Json.Linq.JObject;
        return (bool?)item?["enabled"]==true && (string)item["name"]==WordNames[id] &&
            (ownedWords[id] || ((string)item["currency"]=="Coins" && (int?)item["price"]>0));
    }

    void ShowWords()
    {
        Label("Choose the words shown when you play your winning tile.",0,207,840,21,Mint);
        int shown=0;
        for(int i=0;i<WordNames.Length;i++)if(!InCollection || (ownedWords[i] && WordAvailable(i)))shown++;
        int index=0;
        for(int i=0;i<WordNames.Length;i++)
        {
            int id=i;
            if(InCollection && (!ownedWords[id] || !WordAvailable(id)))continue;
            float x=(index++-(shown-1)*.5f)*276;
            bool available=WordAvailable(id);
            if(id!=0 && Session!=null && walletReady && !available) continue;
            bool active=id==equippedWord;
            Box("Word card "+id,x,0,260,290,Velvet);
            var title=Label(WordNames[id],x,89,246,35,Gold,true);
            title.enableAutoSizing=true;
            title.fontSizeMin=20;
            Label(id==0 ? "Free" : ownedWords[id] ? "Owned" : "Finisher word",x,42,230,19,Mint);
            HomeButton("Preview",x,-17,222,Mint,Dark,()=>Preview(equipped,id));
            bool canAct=available && !active && Session!=null && walletReady && !loading;
            string caption=active ? "Equipped" : Session==null ? "Preview only" :
                !walletReady || loading ? "..." : ownedWords[id] ? "Equip" : "Buy  "+words[id]["price"]+" Coins";
            var button=Box("Select word "+id,x,-94,222,58,canAct ? Gold : Dark);
            if(canAct) Click(button,()=>WordAction(id));
            var label=Label(caption,x,-94,210,22,canAct ? Dark : Mint,true);
            label.enableAutoSizing=true;
        }
        Label(notice??"Your animation and placement stay the same.",0,-203,820,20,Mint);
        ActionButton(home?"< Back":"To table",0,-289,()=>{
            showroom=wordShop=false;
            confirm=confirmPlacement=-1;
            notice=null;
            nextMove=Time.unscaledTime+.7f;
            Draw();
        });
    }

    void ShowPlacements()
    {
        Label("Plays on regular moves. Winning tiles use your finisher.",0,214,840,21,Mint);
        var offers=new System.Collections.Generic.List<int>();
        for(int i=0;i<PlacementNames.Length;i++)
            if (Visible(placements,i) && (!InCollection || ownedPlacements[i])) offers.Add(i);
        const int cols=4;
        const float stepX=210f, cardW=196f, cardH=340f, stepY=356f, topPad=14f, bottomPad=14f;
        const float scrollTop=192f, scrollBottom=-200f, scrollWidth=864f;
        int rows=offers.Count>0 ? (offers.Count+cols-1)/cols : 0;
        float contentH=rows>0 ? topPad+bottomPad+cardH+(rows-1)*stepY : scrollTop-scrollBottom;
        float totalH=Mathf.Max(scrollTop-scrollBottom,contentH);
        var prevCounter=counter;
        counter=ShopScroll("Placements scroll",scrollTop,scrollBottom,scrollWidth,contentH);
        for(int slot=0;slot<offers.Count;slot++)
        {
            int i=offers[slot], id=i;
            int row=slot/cols, col=slot%cols;
            int inRow=Mathf.Min(cols,offers.Count-row*cols);
            float x=(col-(inRow-1)*.5f)*stepX;
            float cy=totalH*.5f-topPad-cardH*.5f-row*stepY;
            var color=i==0 ? Mint : DominoImpact.Accent(i-1);
            Box("Placement "+i,x,cy,cardW,cardH,new Color32(21,64,68,255));
            var nameLbl=Label(PlacementNames[i],x,cy+138,184,24,color,true);
            nameLbl.enableAutoSizing=true;
            nameLbl.fontSizeMin=16;
            var subLbl=Label(PlacementSubtitles[i],x,cy+110,184,16,Mint);
            subLbl.enableAutoSizing=true;
            subLbl.fontSizeMin=12;
            if(i>0){
                var sample=Node("Placement sample "+i,x,cy+40,1100,820).gameObject.AddComponent<DominoImpact>();
                sample.raycastTarget=false;
                sample.rectTransform.localScale=Vector3.one*.15f;
                sample.Sample(i-1,i==1 ? .46f : i==2 ? .21f : .33f);
            }
            var face=Box("Placement face "+i,x,cy+40,36,72,Color.white,art.Face(4,4,themes[0]));
            face.rectTransform.localRotation=Quaternion.Euler(0,0,-15);
            HomeButton("Preview",x,cy-52,168,color,Dark,()=>PreviewPlacement(id));
            bool canAct=Session!=null && walletReady && !loading && equippedPlacement!=i;
            int pPrice=i<placementPrices.Length ? placementPrices[i] : 0;
            string text=i==equippedPlacement ? "Equipped" : Session==null ? "Preview only" :
                !walletReady ? "..." : ownedPlacements[i] ? "Equip" : "Buy  "+pPrice+" "+PlacementCurrency(i);
            if (canAct) Click(Box("Unlock placement "+id,x,cy-122,170,54,ownedPlacements[i] ? Mint : Gold),()=>PlacementAction(id));
            var actLbl=Label(text,x,cy-122,164,20,canAct ? Dark : Mint,true);
            actLbl.enableAutoSizing=true;
            actLbl.fontSizeMin=13;
        }
        counter=prevCounter;
        if(notice!=null) Label(notice,0,-224,840,20,Mint);
        if(InCollection){ActionButton("< Back",0,-289,CloseCollection);return;}
#if DOMINO_RUBIES
        Click(Box("Buy Rubies",156,-289,364,64,new Color32(167,29,75,255)),BuyRubies);
        Label(store?.Busy==true ? "Pending..." : "Buy Rubies",156,-289,352,24,Paper,true);
        const int backX=-189;
#else
        const int backX=0;
#endif
        ActionButton(home?"< Back":"To table",backX,-289,()=>{showroom=placementShop=clothesShop=rubyShop=false; confirm=confirmPlacement=-1; nextMove=Time.unscaledTime+.7f; Draw();});
    }

    void ShowFx()
    {
        Label("Winning slam animations   /   Plays on your round-winning domino",0,214,840,20,Mint);
        var offers=new System.Collections.Generic.List<int>();
        for(int i=0;i<FxNames.Length;i++)
            if (Visible(effects,i) && (!InCollection || owned[i])) offers.Add(i);
        const int cols=3;
        const float stepX=274f, cardW=256f, cardH=334f, stepY=350f, topPad=12f, bottomPad=14f;
        const float scrollTop=192f, scrollBottom=-200f, scrollWidth=864f;
        int rows=offers.Count>0 ? (offers.Count+cols-1)/cols : 0;
        float contentH=rows>0 ? topPad+bottomPad+cardH+(rows-1)*stepY : scrollTop-scrollBottom;
        float totalH=Mathf.Max(scrollTop-scrollBottom,contentH);
        var prevCounter=counter;
        counter=ShopScroll("Finishers scroll",scrollTop,scrollBottom,scrollWidth,contentH);
        for(int slot=0;slot<offers.Count;slot++)
        {
            int i=offers[slot], id=i;
            int row=slot/cols, col=slot%cols;
            int inRow=Mathf.Min(cols,offers.Count-row*cols);
            float x=(col-(inRow-1)*.5f)*stepX;
            float cy=totalH*.5f-topPad-cardH*.5f-row*stepY;
            var color=i<SuperSlamId ? DominoImpact.Accent(i) : Gold;
            Box("Finish "+i,x,cy,cardW,cardH,new Color32(21,64,68,255));
            var nameLbl=Label(FxNames[i],x,cy+134,cardW-16,28,color,true);
            nameLbl.enableAutoSizing=true;
            nameLbl.fontSizeMin=18;
            var subLbl=Label(FxSubtitles[i],x,cy+104,cardW-16,16,i>=SuperSlamId ? Gold : Mint,i>=SuperSlamId);
            subLbl.enableAutoSizing=true;
            subLbl.fontSizeMin=12;
            if (i<SuperSlamId)
            {
                var sample=Node("Effect sample "+i,x,cy+36,1100,820).gameObject.AddComponent<DominoImpact>();
                sample.raycastTarget=false;
                sample.rectTransform.localScale=Vector3.one*.175f;
                sample.Sample(i,i==0 ? .46f : i==1 ? .21f : .33f);
                var face=Box("Preview face "+i,x,cy+36,36,72,Color.white,art.Face(4,4,themes[0]));
                face.rectTransform.localRotation=Quaternion.Euler(0,0,-15);
            }
            else
            {
                var halo=Node("Effect sample "+i,x,cy+36,1100,820).gameObject.AddComponent<DominoImpact>();
                halo.raycastTarget=false;
                halo.rectTransform.localScale=Vector3.one*.155f;
                halo.Sample(0,i==SuperSlamId ? .22f : .42f);
                Box("Emblem rim "+i,x,cy+36,96,96,Brass);
                Box("Emblem core "+i,x,cy+36,88,88,Velvet);
                var face=Box("Preview face "+i,x,cy+36,38,76,Color.white,art.Face(6,6,themes[0]));
                face.rectTransform.localRotation=Quaternion.Euler(0,0,i==SuperSlamId ? -22 : 18);
            }
            HomeButton("Preview",x,cy-52,220,color,Dark,()=>Preview(id,equippedWord));
            bool canAct=Session!=null && walletReady && !loading && equipped!=i;
            int price=i<prices.Length ? prices[i] : 0;
            string text=i==equipped ? "Equipped" : Session==null ? "Preview only" :
                !walletReady ? "..." : owned[i] ? "Equip" : price>0 ? "Buy  "+price+" "+Currency(i) : "Free";
            if (canAct) Click(Box("Unlock "+id,x,cy-120,222,54,owned[i] ? Mint : Gold),()=>ShopAction(id));
            var actLbl=Label(text,x,cy-120,214,21,canAct ? Dark : Mint,true);
            actLbl.enableAutoSizing=true;
            actLbl.fontSizeMin=13;
        }
        counter=prevCounter;
        if(notice!=null) Label(notice,0,-224,840,20,Mint);
        if(InCollection){ActionButton("< Back",0,-289,CloseCollection);return;}
#if DOMINO_RUBIES
        Click(Box("Buy Rubies",156,-289,364,64,new Color32(167,29,75,255)),BuyRubies);
        Label(store?.Busy==true ? "Pending..." : "Buy Rubies",
            156,-289,352,24,Paper,true);
        const int backX=-189;
#else
        const int backX=0;
#endif
        ActionButton(home?"< Back":"To table",backX,-289,()=>{showroom=placementShop=clothesShop=rubyShop=false; confirm=confirmPlacement=-1; nextMove=Time.unscaledTime+.7f; Draw();});
    }
}
