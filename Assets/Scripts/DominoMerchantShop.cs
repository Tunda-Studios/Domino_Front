using UnityEngine;
using UnityEngine.UI;

public sealed partial class LocalDominoTable
{
    RectTransform counter;
    Texture2D merchantPortrait;
    static readonly Color Oak = new Color32(85,43,26,255);
    static readonly Color Brass = new Color32(198,136,62,255);
    static readonly Color Velvet = new Color32(15,52,53,255);
    static readonly Color Plum = new Color32(159,28,70,255);

    bool InCollection => home && profileOpen && (editing>=0 || clothesShop || placementShop || showroom);

    void OpenCollection(int tab)
    {
        if(!profileOpen || Session?.SignedIn!=true || savingLook)return;
        OpenShopTab(tab,true);
    }

    void CloseCollection()
    {
        if(savingLook || finishing)return;
        if(previewTheme>=0 && walletReady){Resume();return;}
        previewTheme=-1;
        editing=confirm=confirmPlacement=-1;
        showroom=placementShop=wordShop=clothesShop=checkout=appearanceTab=false;
        notice=outfitNote=null;
        Draw();
    }

    void Merchant()
    {
        // Keep the tall portrait beside the counter on wide screens and above it on phones.
        bool narrow = h>w*1.18f;
        float scale = narrow ? Mathf.Min(w/940,h/1250) : Mathf.Min(w/1460,h/805);
        counter=Node("Market",0,0,0,0);
        counter.localScale=Vector3.one*scale;
        float x=narrow ? 0 : -462;
        float y=narrow ? 380 : 0;
        float width=narrow ? 894 : 480;
        float height=narrow ? 426 : 720;
        Box("Portrait frame",x,y,width+16,height+16,Oak);
        Box("Brass trim",x,y,width+7,height+7,Gold);
        if(InCollection && !walletReady){
            Box("Collection",0,0,860,390,Dark);
            Label(loading?"Loading your collection...":"Could not load your collection.",0,64,800,30,Paper,true);
            ActionButton("Back",loading?0:-150,-64,CloseCollection);
            if(!loading)ActionButton("Retry",150,-64,()=>Wallet());
            return;
        }
        if(clothesShop || InCollection) ClothesPortrait(x,y,height,narrow);
        else {
            if (!merchantPortrait) merchantPortrait=Resources.Load<Texture2D>("DominoMerchant");
            var portrait=Node("Nia",x,y,width,height).gameObject.AddComponent<RawImage>();
            portrait.texture=merchantPortrait;
            portrait.raycastTarget=false;
            if (narrow) portrait.uvRect=new Rect(0,.49f,1,.318f);
            float sign=y-height/2+57;
            Box("Shop sign",x,sign,418,96,Brass);
            Box("Inlay",x,sign,410,88,Oak);
            Label("Nia's Domino Shop",x,sign+15,400,34,Paper,true);
            var sub=Label("TILES / PLACEMENTS / FINISHERS / WORDS / CLOTHES",x,sign-21,395,14,Gold,true);
            sub.enableAutoSizing=true;
            sub.fontSizeMin=9;

            RewardOffer(x,sign+94);
        }

        counter=Node("Merchant counter",narrow ? 0 : 246,narrow ? -227 : 0,0,0);
        Box("Carved counter",0,-5,926,741,Oak);
        Box("Rim",0,0,916,732,Brass);
        Box("Display",0,0,906,722,Dark);
        Box("Shelf edge",0,238,840,3,Brass);

        if (previewTheme>=0) Label(DominoArt.Titles[previewTheme],-232,298,390,42,Paper,true).enableAutoSizing=true;
        else if(InCollection){
            Tab("Character",-347,148,clothesShop && appearanceTab,6);
            Tab("Clothes",-204,122,clothesShop && !appearanceTab,3);
            Tab("Tiles",-82,104,editing>=0,0);
            Tab("Placements",59,162,placementShop,1);
            Tab("Finishers",219,140,showroom && !wordShop,2);
            Tab("Words",358,120,showroom && wordShop,5);
        }
        else
        {
#if DOMINO_RUBIES
            Tab("Tiles",-389,62,!placementShop && !showroom && !clothesShop && !rubyShop,0);
            Tab("Placements",-304,98,placementShop && !rubyShop,1);
            Tab("Finishers",-210,82,showroom && !wordShop && !rubyShop,2);
            Tab("Words",-132,66,showroom && wordShop && !rubyShop,5);
            Tab("Clothes",-58,74,clothesShop && !rubyShop,3);
            Tab("Rubies",19,70,rubyShop,4,new Color32(116,26,56,255));
#else
            Tab("Tiles",-369,102,!placementShop && !showroom && !clothesShop,0);
            Tab("Placements",-235,150,placementShop,1);
            Tab("Finishers",-84,138,showroom && !wordShop,2);
            Tab("Words",48,112,showroom && wordShop,5);
            Tab("Clothes",172,122,clothesShop,3);
#endif
        }
#if DOMINO_RUBIES
        if(!InCollection){Balance(false,147,coins);Balance(true,319,rubies);}
        if (rubyShop) RubyShop();
        else if (confirm>=0 || confirmPlacement>=0) PurchaseReview();
#else
        if(!InCollection)Balance(false,319,coins);
        if (confirm>=0 || confirmPlacement>=0) PurchaseReview();
#endif
        else if (placementShop) ShowPlacements();
        else if (showroom && wordShop) ShowWords();
        else if (showroom) ShowFx();
        else if (clothesShop) ShowClothes();
        else ThemeMenu();
    }

    void Balance(bool premium,float x,int value)
    {
        var pill=Box("Balance",x,298,160,58,Velvet);
#if DOMINO_RUBIES
        if (premium) Click(pill,()=>OpenShopTab(4));
        if (premium)
        {
            var gem=Box("Ruby",x-52,298,22,22,new Color32(236,38,92,255));
            gem.sprite=null;
            gem.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            var glint=Box("Facet",x-52,303,10,10,new Color32(255,162,174,255));
            glint.sprite=null;
            glint.rectTransform.localRotation=gem.rectTransform.localRotation;
        }
        else
#endif
        {
            Box("Coin",x-52,298,31,31,Brass);
            Box("Mint",x-52,300,24,24,Gold);
            Label("C",x-52,300,22,16,Oak,true);
        }
        var amount=Label(Session==null ? "Offline" : loading ? "..." : walletReady ?
#if DOMINO_RUBIES
            value+(premium ? " Rubies" : " Coins") : "Unavailable",x+18,298,116,20,Paper,true);
#else
            value+" Coins" : "Unavailable",x+18,298,116,20,Paper,true);
#endif
        amount.enableAutoSizing=true;
        amount.fontSizeMin=13;
    }

    void OpenShopTab(int tab,bool fromProfile=false)
    {
        if ((loading && !fromProfile && !InCollection) || savingLook) return;
        if(tab<0 || tab>(profileOpen?6:5) || (profileOpen && tab==4))return;
#if !DOMINO_RUBIES
        if(tab==4)return;
#endif
        if (editing>=0 && Session==null)
        {
            PlayerPrefs.SetString(ThemeKey,string.Join(",",themes));
            PlayerPrefs.Save();
        }
        placementShop=tab==1;
        wordShop=tab==5;
        showroom=tab==2 || wordShop;
        appearanceTab=tab==6;
        clothesShop=tab==3 || appearanceTab;
#if DOMINO_RUBIES
        rubyShop=tab==4;
#endif
        editing=tab==0 ? 0 : -1;
        previewTheme=confirm=confirmPlacement=-1;
        notice=null;
        if (clothesShop || InCollection)
        {
            InitClothesDraft();
            checkout=false;
            outfitNote=null;
            clothesSlot=(appearanceTab || (!InCollection && LookSize>PlayerSlot)) ? PlayerSlot : 6;
        }
        if(fromProfile && !loading)Wallet();
        else Draw();
    }

    readonly System.Collections.Generic.Dictionary<string,float> shelfOffsets=new System.Collections.Generic.Dictionary<string,float>();
    RectTransform activeShelf;

    void RememberShopScroll()
    {
        // Draw replaces the entire canvas, sometimes more than once during a preview.
        if(editing<0 && !placementShop && !showroom && !clothesShop && !rubyShop)
            shelfOffsets.Clear();
        else if(activeShelf)
            shelfOffsets[activeShelf.name]=activeShelf.anchoredPosition.y;
        activeShelf=null;
    }

    RectTransform ShopScroll(string name,float topY,float bottomY,float width,float contentHeight,float centerX=0f)
    {
        float viewportHeight=Mathf.Max(1f,topY-bottomY);
        var viewport=Node(name,centerX,(topY+bottomY)*.5f,width,viewportHeight);
        var hit=viewport.gameObject.AddComponent<Image>();
        hit.color=new Color(0,0,0,0);
        hit.raycastTarget=true;
        viewport.gameObject.AddComponent<RectMask2D>();

        var content=(RectTransform)new GameObject(name+" content",typeof(RectTransform)).transform;
        content.SetParent(viewport,false);
        content.anchorMin=new Vector2(.5f,1f);
        content.anchorMax=new Vector2(.5f,1f);
        content.pivot=new Vector2(.5f,1f);
        content.sizeDelta=new Vector2(width,Mathf.Max(viewportHeight,contentHeight));
        activeShelf=content;
        shelfOffsets.TryGetValue(content.name,out float offset);
        content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0f,content.sizeDelta.y-viewportHeight));

        var scroll=viewport.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal=false;
        scroll.vertical=true;
        scroll.movementType=ScrollRect.MovementType.Elastic;
        scroll.inertia=true;
        scroll.decelerationRate=.135f;
        scroll.scrollSensitivity=35f;
        scroll.viewport=viewport;
        scroll.content=content;
        return content;
    }

    void Tab(string title,float x,float width,bool active,int target,Color? inactiveFill=null)
    {
        var button=Box(title,x,298,width,58,active ? Gold : (inactiveFill ?? Velvet));
        var lbl=Label(title,x,298,width-8,20,active ? Dark : Paper,true);
        lbl.enableAutoSizing=true;
        lbl.fontSizeMin=11;
        if (active) return;
        Click(button,()=>OpenShopTab(target));
    }

    void PurchaseReview()
    {
        bool isPlacement=confirmPlacement>=0;
        int id=isPlacement ? confirmPlacement : confirm;
        bool theme=!isPlacement && editing>=0;
        bool isWord=showroom && wordShop && !isPlacement && !theme;
#if DOMINO_RUBIES
        bool premium=!isWord && (isPlacement ? PlacementCurrency(id) : theme ? (string)sets[id]["currency"] : Currency(id))=="Rubies";
        string currency=premium ? "Rubies" : "Coins";
#else
        const string currency="Coins";
#endif
        string item=isWord ? WordNames[id] : isPlacement ? PlacementNames[id] : theme ? DominoArt.Titles[id] : FxNames[id];
        int price=isWord ? (int)words[id]["price"] : isPlacement ? (id<placementPrices.Length ? placementPrices[id] : 0) :
            theme ? (id<themePrices.Length ? themePrices[id] : 0) :
            (id<prices.Length ? prices[id] : 0);
#if DOMINO_RUBIES
        int balance=premium ? rubies : coins;
#else
        int balance=coins;
#endif
        int remaining=balance-price;
        Label("Review purchase",0,179,800,38,Paper,true);
        Box("Item tray",-221,-26,356,306,Velvet);
        if (isWord)
        {
            Box("Winning word", -221, 14, 328, 96, Dark);
            var title=Label(item,-221,14,308,44,Gold,true);
            title.enableAutoSizing=true;
        }
        else if (theme)
        {
            for (int i=0;i<3;i++)
            {
                var sample=Box("Tile",-221+(i-1)*84,8,76,152,Color.white,art.Face(i+1,6-i,id));
                sample.rectTransform.localRotation=Quaternion.Euler(0,0,(1-i)*9);
            }
        }
        else if (isPlacement)
        {
            if (id>0)
            {
                var burst=Node("Effect",-221,14,1000,1000).gameObject.AddComponent<DominoImpact>();
                burst.raycastTarget=false;
                burst.rectTransform.localScale=Vector3.one*.24f;
                burst.Sample(id-1,.26f);
            }
            Box("Tile",-221,14,62,124,Color.white,art.Face(4,4,themes[0]));
        }
        else
        {
            var burst=Node("Effect",-221,14,1000,1000).gameObject.AddComponent<DominoImpact>();
            burst.raycastTarget=false;
            burst.rectTransform.localScale=Vector3.one*.33f;
            burst.Sample(id<SuperSlamId ? id : 0,.26f);
            if (id>=SuperSlamId)
            {
                Box("Emblem rim",-221,14,132,132,Brass);
                Box("Emblem core",-221,14,120,120,Dark);
            }
            var face=Box("Tile",-221,14,62,124,Color.white,art.Face(id>=SuperSlamId ? 6 : 4,id>=SuperSlamId ? 6 : 4,themes[0]));
            if (id>=SuperSlamId) face.rectTransform.localRotation=Quaternion.Euler(0,0,id==SuperSlamId ? -18 : 14);
        }
        if(!isWord) Label(item,-221,-103,350,30,Paper,true).enableAutoSizing=true;
        Label(isWord ? "Finisher word" : theme ? "Domino tile set" : isPlacement ? "Placement (regular moves)" : "Winning slam finisher",-221,-141,340,21,Mint);
        Box("Receipt",183,-26,413,306,Paper);
        Label("Your balance",183,86,390,23,Oak,true);
        Label(balance+" "+currency,183,47,388,31,Dark,true);
        Label("Price     "+price+" "+currency,183,-10,390,26,Oak);
        Box("Total line",183,-50,340,2,Brass);
        Label(remaining<0 ? "Need "+(-remaining)+" more "+currency : remaining+" "+currency+" left",
            183,-102,396,28,remaining<0 ? Plum : Dark,true);
        string message=remaining>=0 ? "Buy once and keep it in your collection." :
#if DOMINO_RUBIES
            premium ? "Rubies are sold on Google Play and the Apple App Store." :
#endif
            "Earn "+reward+" Coins each round and "+bonus+" extra for a win.";
        Label(notice ?? message,0,-217,848,22,Mint);
        ActionButton("Cancel",-150,-289,()=>{confirm=confirmPlacement=-1;notice=null;Draw();});
        if (remaining>=0)
            ActionButton("Confirm buy",150,-289,()=>{
                if (loading || !walletReady || Session==null) return;
                Wallet(isWord ? "buyWord" : isPlacement ? "buyPlacement" : theme ? "buyTheme" : "buy",id);
            });
#if DOMINO_RUBIES
        else if (premium)
            ActionButton("Buy Rubies",150,-289,BuyRubies);
#endif
        else
            ActionButton(home?"Back":"To table",150,-289,()=>{
                confirm=confirmPlacement=previewTheme=-1;
                showroom=placementShop=clothesShop=rubyShop=false;
                notice=null;
                Resume();
            });
    }

#if DOMINO_RUBIES
    static string RubyPackTag(string id,int amount)
    {
        if (id=="domino_rubies_2200" || amount>=2200) return "Best value";
        if (id=="domino_rubies_800" || amount>=800) return "+33% bonus";
        if (id=="domino_rubies_350" || amount>=350) return "+16% bonus";
        if (id=="domino_rubies_150" || amount>=150) return "Popular";
        return null;
    }

    static string RubyFallbackPrice(string id,int amount)
    {
        if (id=="domino_rubies_30" || amount<=30) return "$0.99";
        if (id=="domino_rubies_60" || amount<=60) return "$1.99";
        if (id=="domino_rubies_150" || amount<=150) return "$4.99";
        if (id=="domino_rubies_350" || amount<=350) return "$9.99";
        if (id=="domino_rubies_800" || amount<=800) return "$19.99";
        return "$49.99";
    }

    void RubyShop()
    {
        (string id, int amount)[] packs=rubyPacks!=null && rubyPacks.Length>0 ? rubyPacks : new (string id, int amount)[]{("domino_rubies_60",60)};
        int count=packs.Length;
        bool grid=count>4;
        Label("Choose a Ruby pack",0,grid ? 214 : 200,820,grid ? 22 : 28,Paper,true);
        int cols=grid ? (count+1)/2 : count;
        float stepX=grid ? Mathf.Min(282f,846f/cols) : Mathf.Min(208f,836f/Mathf.Max(1,count));
        float cardW=grid ? Mathf.Min(264f,stepX-18f) : Mathf.Min(194f,stepX-14f);
        float cardH=grid ? 182f : 324f;
        for (int i=0;i<count;i++)
        {
            var pack=packs[i];
            int row=grid ? i/cols : 0;
            int col=grid ? i%cols : i;
            int inRow=grid ? (row==0 ? cols : count-cols) : count;
            float x=(col-(inRow-1)*.5f)*stepX;
            float cy=grid ? (row==0 ? 95f : -103f) : 12f;
            string tag=RubyPackTag(pack.id,pack.amount);
            if (tag=="Best value" || tag=="Popular")
                Box("Pack frame "+i,x,cy,cardW+6,cardH+6,tag=="Best value" ? Gold : Brass);
            Box("Pack "+i,x,cy,cardW,cardH,Velvet);
            if (tag!=null)
            {
                Color badgeBg=tag=="Best value" ? Gold : tag=="Popular" ? Mint : Brass;
                Box("Pack tag "+i,x,cy+(grid ? 68 : 136),cardW-24,grid ? 28 : 32,badgeBg);
                Label(tag,x,cy+(grid ? 68 : 136),cardW-28,grid ? 16 : 17,Dark,true);
            }
            float gemX=grid ? x-cardW*.25f : x;
            float gemY=cy+(grid ? 16 : 72);
            float gemSize=grid ? 28 : 38;
            var gem=Box("Pack gem "+i,gemX,gemY,gemSize,gemSize,new Color32(236,38,92,255));
            gem.sprite=null;
            gem.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            var glint=Box("Pack facet "+i,gemX,gemY+(grid ? 6 : 8),gemSize*.47f,gemSize*.47f,new Color32(255,162,174,255));
            glint.sprite=null;
            glint.rectTransform.localRotation=gem.rectTransform.localRotation;
            if (grid)
            {
                var qty=Label(pack.amount.ToString(),x+22,cy+28,cardW-104,34,Paper,true);
                qty.enableAutoSizing=true;
                qty.fontSizeMin=20;
                Label("Rubies",x+22,cy-4,cardW-104,18,Mint,true);
            }
            else
            {
                var qty=Label(pack.amount.ToString(),x,cy+6,cardW-16,40,Paper,true);
                qty.enableAutoSizing=true;
                qty.fontSizeMin=22;
                Label("Rubies",x,cy-34,cardW-16,21,Mint,true);
            }
            string livePrice=store?.PriceFor(pack.id);
            string buttonText=store?.Busy==true ? "Pending..." : livePrice ?? RubyFallbackPrice(pack.id,pack.amount);
            float btnY=cy-(grid ? 52 : 108);
            float btnH=grid ? 48 : 56;
            string productId=pack.id;
            Click(Box("Buy pack "+i,x,btnY,cardW-24,btnH,livePrice!=null ? Plum : new Color32(74,40,56,255)),
                ()=>BuyRubyPack(productId));
            var priceLabel=Label(buttonText,x,btnY,cardW-30,grid ? 22 : 24,Paper,true);
            priceLabel.enableAutoSizing=true;
            priceLabel.fontSizeMin=15;
        }
        string info=notice ?? (store?.Price==null
            ? "Prices shown are typical USD tiers. Purchases are processed on Google Play or Apple App Store."
            : "Purchases are billed securely through your mobile app store.");
        var noteLabel=Label(info,0,grid ? -224 : -205,840,grid ? 19 : 20,Mint);
        noteLabel.enableAutoSizing=true;
        noteLabel.fontSizeMin=13;
        ActionButton(home ? "< Back" : "To table",0,grid ? -296 : -284,()=>{rubyShop=false;showroom=false;placementShop=false;clothesShop=false;editing=-1;confirm=confirmPlacement=-1;notice=null;Resume();});
    }
#endif
}
