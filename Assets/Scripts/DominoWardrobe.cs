using UnityEngine;
using Newtonsoft.Json.Linq;
using System;

public sealed partial class LocalDominoTable
{
    static string[] Features={"Skin tone","Hair","Hair color","Eyes","Facial hair","Glasses","Hat","Shirt","Pants","Shoes","Watch","Chain","Bangles","Player"};
    static string[] Nations={"Classic","Barbados","Jamaica","Anguilla","Antigua and Barbuda",
        "Aruba","Bahamas","Bonaire","British Virgin Islands","Cayman Islands",
        "Cuba","Curaçao","Dominica","Dominican Republic","Grenada",
        "Guadeloupe","Haiti","Martinique","Montserrat","Puerto Rico",
        "Saint Barthélemy","Saint Kitts and Nevis","Saint Lucia","Saint Martin","Saint Vincent and the Grenadines",
        "Sint Maarten","Trinidad and Tobago","Turks and Caicos Islands","US Virgin Islands","Belize",
        "Guyana","Suriname","Bermuda","Saba","Sint Eustatius"};
    static string[] HatChoices(){
        var hats=(string[])Nations.Clone();
        hats[0]="No hat";
        return hats;
    }
    static string[][] Choices={
        new[]{"Espresso","Walnut","Bronze","Honey","Sand","Peach"},
        new[]{"Bald","Short","Curls","Side part","Locs","Puffs"},
        new[]{"Black","Brown","Auburn","Blond","Silver"},
        new[]{"Brown","Hazel","Green","Blue"},
        new[]{"None","Mustache","Beard"},new[]{"None","Round","Shades"},
        HatChoices(),Nations,Nations,Nations,
        new[]{"None","Gold Watch","Ice Watch"},
        new[]{"None","Gold Chain","Diamond Chain"},
        new[]{"None","Gold Bangles","Ice Bangles"},new[]{"Male","Female"}
    };
    const int PlayerSlot=13;
    bool hasPlayerTypes;
    static bool IsFemaleLook(int[] look)=>look!=null && look.Length>PlayerSlot && look[PlayerSlot]==1;
    static string SlotGender(int slot)=>slot==4?"male":slot==12?"female":"neutral";
    static bool SlotVisibleFor(int slot,int[] look){
        string g=SlotGender(slot);
        return g=="neutral" || (IsFemaleLook(look)?g=="female":g=="male");
    }
    static void ClearIncompatibleGenderSlots(int[] look){
        if(look==null)return;
        if(IsFemaleLook(look)){
            if(look.Length>4)look[4]=0;
        }else{
            if(look.Length>12)look[12]=0;
        }
    }
    // Rollouts can temporarily pair this client with a 4- or 6-slot clothing catalog.
    int CatalogSize=>6+Math.Min(PlayerSlot-6,gearPrices?.Length??0);
    int LookSize=>hasPlayerTypes && CatalogSize==PlayerSlot ? PlayerSlot+1 : CatalogSize;
    int[] defaultLook={2,2,0,0,0,0,0,0,0,0,0,0,0};
    int[] character,clothing,gearPrices,draft;
    string gearCurrency="Coins";
    readonly int[][] seatLooks=new int[4][];
    bool wardrobeOpen,clothesTab,clothesShop,checkout,savingLook;
    float clothesScrollPos=1f;
    string outfitNote;
    int winningSeat;
    int[] WinnerLook=>showroom?character:multiplayer?seatLooks[winningSeat]:winningSeat==0?character:null;

    DominoCharacter Character(int[] look,float x,float y,float height,bool head=false)
    {
        if(look==null || look.Length<10)return null;
        var avatar=Node("Character",x,y,height,height).gameObject.AddComponent<DominoCharacter>();
        avatar.Configure(look,head);
        return avatar;
    }

    void ReadCharacter(JObject state)
    {
        hasPlayerTypes=state["characterTypes"] is JArray types && types.Count==2;
        var rawChar=state["character"]?.ToObject<int[]>();
        if(rawChar!=null && rawChar.Length>=10){
            character=new int[PlayerSlot+1];
            int copy=Math.Min(rawChar.Length,character.Length);
            for(int i=0;i<copy;i++) character[i]=rawChar[i];
        }else character=rawChar;
        clothing=state["clothing"]?.ToObject<int[]>()??Array.Empty<int>();
        gearPrices=state["clothingPrices"]?.ToObject<int[]>();
        gearCurrency=(string)state["clothingCurrency"]??"Coins";
        var w=state["catalog"]?["wardrobe"] as JObject;
        if(w!=null){
            var wPrices=w["prices"]?.ToObject<int[]>();
            if(wPrices!=null && (wPrices.Length==7 || wPrices.Length==6 || wPrices.Length==4)) gearPrices=wPrices;
            string wCur=(string)w["currency"];
            if(!string.IsNullOrWhiteSpace(wCur)) gearCurrency=wCur;
            var wFeatures=w["features"]?.ToObject<string[]>();
            if(wFeatures!=null && wFeatures.Length==CatalogSize) Array.Copy(wFeatures,Features,CatalogSize);
            var wNations=w["nations"]?.ToObject<string[]>();
            if(wNations!=null && wNations.Length>=2){
                Nations=wNations;
                Choices[6]=HatChoices();
                Choices[7]=Nations;
                Choices[8]=Nations;
                Choices[9]=Nations;
            }
            var wChoices=w["choices"]?.ToObject<string[][]>();
            if(wChoices!=null && wChoices.Length==CatalogSize){
                bool ok=true;
                for(int i=0;i<CatalogSize;i++) if(wChoices[i]==null || wChoices[i].Length==0){ ok=false; break; }
                if(ok) Array.Copy(wChoices,Choices,CatalogSize);
            }
            var wDefault=w["defaultLook"]?.ToObject<int[]>();
            if(wDefault!=null && wDefault.Length==CatalogSize) defaultLook=wDefault;
        }
    }

    int ClothingPrice(int index)=>ClothingPrice(index,draft[index]);

    int ClothingPrice(int index,int choice)
    {
        int slot=index-6;
        if(slot<0 || gearPrices==null || slot>=gearPrices.Length || choice==0)return 0;
        // IDs 1..8 predate expansion and must never change with the catalog size.
        int id=slot>=4 ? 100+(slot-4)*16+choice : choice<=2 ? slot*2+choice : 1000+slot*100+choice;
        if(Array.IndexOf(clothing,id)>=0)return 0;
        return gearPrices[slot];
    }

    int OutfitTotal()
    {
        if(draft==null)return 0;
        int sum=0,limit=Math.Min(CatalogSize,draft.Length);
        for(int i=6;i<limit;i++)if(SlotVisibleFor(i,draft))sum+=ClothingPrice(i);
        return sum;
    }

    void InitClothesDraft()
    {
        draft=new int[LookSize];
        for(int i=0;i<draft.Length;i++) draft[i]=i<defaultLook.Length?defaultLook[i]:0;
        if(character!=null && character.Length>=10){
            int copy=Math.Min(character.Length,draft.Length);
            for(int i=0;i<copy;i++) draft[i]=character[i];
        }
        for(int i=0;i<draft.Length;i++) draft[i]=Mathf.Clamp(draft[i],0,Choices[i].Length-1);
    }

    void OpenWardrobe()
    {
        if(loading || !Session.SignedIn)return;
        if(!walletReady || gearPrices==null || gearPrices.Length<4){Notify("Wardrobe unavailable. Refreshing shop.");Wallet();return;}
        InitClothesDraft();
        checkout=clothesTab=false;
        clothesScrollPos=1f;
        outfitNote=null;
        wardrobeOpen=true;
        Draw();
    }

    void ExitWardrobe(){
        if(savingLook)return;
        if(checkout)checkout=false;else wardrobeOpen=false;
        Draw();
    }

    async void SaveCharacter(int[] look,int price)
    {
        if(savingLook || loading || Session?.SignedIn!=true || (price>0 && !CanOffer(gearCurrency)))return;
        var source=Session;
        savingLook=true;
        outfitNote=null;
        Draw();
        try{
            var response=await source.Finishers("character",quote:new JObject{["price"]=price,["currency"]=gearCurrency},character:look);
            if(!this || Session!=source)return;
            ReadCharacter(response);
            coins=(int)response["coins"];
#if DOMINO_RUBIES
            rubies=(int)response["rubies"];
#endif
            checkout=wardrobeOpen=false;
            if(clothesShop){
                InitClothesDraft();
                outfitNote=price==0?"Outfit saved.":"Outfit equipped   /   "+price+" "+gearCurrency+" spent";
            }
            Notify(price==0?"Profile saved":"Outfit equipped   /   "+price+" "+gearCurrency+" spent");
        }catch(Exception){
            if(this && Session==source){
                checkout=false;
                outfitNote="Save unconfirmed. Refreshing your wardrobe.";
                Notify(outfitNote);
                Wallet();
            }
        }finally{
            savingLook=false;
            if(this && Session==source)Draw();
        }
    }

    void Wardrobe()
    {
#if DOMINO_RUBIES
        bool premium=gearCurrency=="Rubies";
#endif
#if DOMINO_RUBIES
        int balance=premium?rubies:coins;
#else
        int balance=coins;
#endif
        Box("Wardrobe trim",0,0,895,766,Brass);
        Box("Wardrobe",0,0,887,758,Dark);
        Label(checkout?"Confirm outfit":"My character",-170,323,490,38,Paper,true);
        if (CanOffer(gearCurrency)) Label(balance+" "+gearCurrency,260,323,280,28,Gold,true);
        Box("Dressing room",-258,29,318,488,Velvet);
        Box("Podium",-258,-152,232,25,Dark);
        Character(draft,-258,32,408);
        Label("Preview",-258,228,275,22,Mint,true);
        if(draft==null || draft.Length!=LookSize)InitClothesDraft();
        int total=OutfitTotal();
        if(checkout){
            Label("New clothing",161,225,480,30,Paper,true);
            int line=0,limit=Math.Min(CatalogSize,draft.Length);
            for(int i=6;i<limit;i++)if(SlotVisibleFor(i,draft) && ClothingPrice(i)>0){
                string itemLabel=i>=10?Choices[i][draft[i]]:((draft[i]<Nations.Length?Nations[draft[i]]:Choices[i][draft[i]])+" "+Features[i]);
                Label(itemLabel+"    "+ClothingPrice(i)+" "+gearCurrency,161,155-43*line++,492,23,Mint).enableAutoSizing=true;
            }
            Label("Balance after purchase   "+(balance-total),161,-158,490,25,Gold,true);
        }else{
            HomeButton("Appearance",40,242,236,clothesTab?Velvet:Gold,clothesTab?Paper:Dark,()=>{if(!savingLook){clothesTab=false;Draw();}});
            HomeButton("Clothing",292,242,229,clothesTab?Gold:Velvet,clothesTab?Dark:Paper,()=>{if(!savingLook){clothesTab=true;clothesScrollPos=1f;Draw();}});
            if(clothesTab){
                var visibleClothes=new System.Collections.Generic.List<int>();
                int limit=Math.Min(CatalogSize,draft.Length);
                for(int i=6;i<limit;i++)if(SlotVisibleFor(i,draft))visibleClothes.Add(i);
                const float rowStep=82f;
                float contentH=visibleClothes.Count*rowStep+12f;
                var scrollContent=ShopScroll("Wardrobe clothes",200,-215,510,contentH,171);
                var scroll=scrollContent.parent.GetComponent<UnityEngine.UI.ScrollRect>();
                var prev=counter;
                counter=scrollContent;
                for(int rowIdx=0;rowIdx<visibleClothes.Count;rowIdx++){
                    int index=visibleClothes[rowIdx];
                    float y=contentH*.5f-47f-rowStep*rowIdx;
                    int price=ClothingPrice(index);
                    Label(Features[index],-155,y,180,22,Mint,true);
                    var choiceLbl=Label(Choices[index][draft[index]],78,y+10,168,22,Paper,true);
                    choiceLbl.enableAutoSizing=true;
                    choiceLbl.fontSizeMin=11;
                    choiceLbl.textWrappingMode=TMPro.TextWrappingModes.Normal;
                    choiceLbl.rectTransform.sizeDelta=new Vector2(168,38);
                    Label(price>0?price+" "+gearCurrency:draft[index]==0?"Free":"Owned",78,y-20,176,18,Gold);
                    for(int k=-1;k<=1;k+=2){
                        int dir=k;
                        HomeButton(dir<0?"<":">",78+dir*123,y,58,Velvet,Gold,()=>{
                            if(savingLook || loading)return;
                            int n=Choices[index].Length;
                            do { draft[index]=(draft[index]+n+dir)%n; }
                            while (!CanOffer(gearCurrency) && ClothingPrice(index)>0);
                            outfitNote=null;Draw();
                        });
                    }
                }
                counter=prev;
                scroll.verticalNormalizedPosition=clothesScrollPos;
                scroll.onValueChanged.AddListener(v=>clothesScrollPos=Mathf.Clamp01(v.y));
            }else{
                var slots=new System.Collections.Generic.List<int>(7);
                if(LookSize>PlayerSlot && draft.Length>PlayerSlot)slots.Add(PlayerSlot);
                for(int i=0;i<6;i++)if(SlotVisibleFor(i,draft))slots.Add(i);
                float rowStep=slots.Count>6?59f:66f;
                float startY=slots.Count>6?174f:162f;
                float btnH=slots.Count>6?52f:64f;
                for(int i=0;i<slots.Count;i++){
                    int index=slots[i];
                    float y=startY-rowStep*i;
                    Label(Features[index],16,y,200,23,Mint,true);
                    Label(Choices[index][draft[index]],250,y,170,24,Paper,true);
                    for(int k=-1;k<=1;k+=2){
                        int dir=k;
                        float bx=250+dir*123;
                        string arrow=dir<0?"<":">";
                        var btn=Box(arrow,bx,y,60,btnH,Velvet);
                        Click(btn,()=>{
                            if(savingLook || loading)return;
                            int n=Choices[index].Length;
                            draft[index]=(draft[index]+n+dir)%n;
                            if(index==PlayerSlot)ClearIncompatibleGenderSlots(draft);
                            outfitNote=null;Draw();
                        });
                        Label(arrow,bx,y,48,25,Gold,true);
                    }
                }
            }
        }
        Label(outfitNote??(!CanOffer(gearCurrency)?"Choose from your collection.":total>balance?"Not enough "+gearCurrency+". Choose another outfit.":"Only new clothing costs "+gearCurrency+"."),0,-243,820,22,Mint);
        HomeButton(checkout?"Back":"Cancel",-245,-318,245,Velvet,Paper,ExitWardrobe);
        HomeButton(savingLook?"Saving...":total==0?"Save character":(checkout?"Buy & wear   ":"Review   ")+total+" "+gearCurrency,
            154,-318,436,total>balance?Velvet:Gold,total>balance?Mint:Dark,()=>{
                if(total>balance || savingLook || loading || !walletReady)return;
                if(total>0 && !checkout){checkout=true;Draw();return;}
                SaveCharacter((int[])draft.Clone(),total);
            });
    }

    int clothesSlot=6;

    void ClothesPortrait(float x,float y,float height,bool narrow)
    {
        if(draft==null || draft.Length!=LookSize)InitClothesDraft();
        Box("Fitting room",x,y,narrow?894:480,height,Velvet);
        float size=narrow?372:460;
        float center=y+(narrow?0:60);
        float playerX=narrow?x-210:x;
        float captionX=narrow?x+202:x;
        Box("Podium",playerX,center-size*.45f,size*.75f,18,Dark);
        Character(draft.Length>=10?draft:defaultLook,playerX,center,size);
        Label("Live preview",captionX,narrow?y+48:y-height*.5f+115,420,26,Mint,true);
        RewardOffer(captionX,narrow?y-48:y-height*.5f+54);
    }

    void TryClothes(int slot,int choice,bool commit)
    {
        if(savingLook || loading || !walletReady)return;
        // Every card starts with the saved look, so other previews cannot enter the order.
        InitClothesDraft();
        if(draft==null || slot<0 || slot>=draft.Length)return;
        draft[slot]=choice;
        if(slot==PlayerSlot)ClearIncompatibleGenderSlots(draft);
        outfitNote=null;
        if(commit && Session?.SignedIn==true){
            int price=ClothingPrice(slot);
            if(OutfitTotal()!=price){outfitNote="Refresh your wardrobe before equipping this item.";Draw();return;}
            if(price==0){SaveCharacter((int[])draft.Clone(),0);return;}
            checkout=true;
        }
        Draw();
    }

    void ShowClothes()
    {
        if(!walletReady || gearPrices==null || gearPrices.Length<4){
            if(Session?.SignedIn!=true){
                Label("Create a free account to customize your character.",0,20,800,24,Mint,true);
                ActionButton(home?"< Back":"To table",-150,-289,Resume);
                ActionButton("Create account",130,-289,()=>OpenCreateAccount("Create a free account to customize your character and buy clothes."));
                return;
            }
            Label(loading?"Loading clothes...":"Clothes unavailable. Reopen shop to retry.",0,20,800,26,Mint,true);
            ActionButton(home?"< Back":"To table",0,-289,Resume);
            return;
        }
        if(draft==null || draft.Length!=LookSize)InitClothesDraft();
        var tabs=new System.Collections.Generic.List<int>();
        if(LookSize>PlayerSlot && draft.Length>PlayerSlot)tabs.Add(PlayerSlot);
        int tabLimit=Math.Min(CatalogSize,draft.Length);
        for(int i=6;i<tabLimit;i++)if(SlotVisibleFor(i,draft))tabs.Add(i);
        if(tabs.Count==0)return;
        if(!tabs.Contains(clothesSlot))clothesSlot=tabs.Contains(6)?6:tabs[0];
        int slot=clothesSlot;
        int selectedChoice=draft[slot];
        bool signedIn=Session?.SignedIn==true;
        if(checkout){
            int price=ClothingPrice(slot);
            int balance=coins;
#if DOMINO_RUBIES
            if(gearCurrency=="Rubies")balance=rubies;
#endif
            bool canBuy=signedIn && price>0 && OutfitTotal()==price && balance>=price && CanOffer(gearCurrency);
            Label("Buy and equip?",0,148,800,34,Gold,true);
            Label(Features[slot]+"  /  "+Choices[slot][selectedChoice],0,70,790,30,Paper,true).enableAutoSizing=true;
            Label(price+" "+gearCurrency,0,0,760,28,Mint,true);
            Label(balance<price?"Not enough "+gearCurrency:"Balance after purchase   "+(balance-price)+" "+gearCurrency,0,-78,780,23,Paper);
            HomeButton("Cancel",-170,-200,240,Velvet,Paper,()=>{if(!savingLook){checkout=false;Draw();}});
            HomeButton(savingLook?"Saving...":"Buy & equip",150,-200,300,canBuy?Gold:Velvet,canBuy?Dark:Mint,()=>{
                if(canBuy && !loading && !savingLook)SaveCharacter((int[])draft.Clone(),price);
            });
            return;
        }
        int count=tabs.Count;
        float tabStep=840f/count;
        for(int i=0;i<count;i++){
            int index=tabs[i];
            float x=(i-(count-1)*.5f)*tabStep;
            var tab=Box("Clothes "+i,x,197,tabStep-6,54,index==slot?Gold:Velvet);
            Click(tab,()=>{
                if(savingLook || loading || clothesSlot==index)return;
                clothesSlot=index;
                InitClothesDraft();
                outfitNote=null;
                Draw();
            });
            Label(Features[index],x,197,tabStep-12,21,index==slot?Dark:Paper,true).enableAutoSizing=true;
        }

        var visible=new System.Collections.Generic.List<int>();
        for(int i=0;i<Choices[slot].Length;i++)
            if(CanOffer(gearCurrency) || ClothingPrice(slot,i)==0)visible.Add(i);
        int equippedChoice=character!=null && character.Length>slot?character[slot]:0;
        if(slot==PlayerSlot && (character==null || character.Length<10))equippedChoice=-1;
        const float step=318f;
        float height=((visible.Count+2)/3)*step+12;
        var prev=counter;
        counter=ShopScroll("Clothes "+slot,158,-195,864,height);
        for(int i=0;i<visible.Count;i++){
            int choice=visible[i];
            int price=ClothingPrice(slot,choice);
            bool equipped=choice==equippedChoice;
            bool preview=choice==selectedChoice;
            int cols=Mathf.Min(3,visible.Count-i/3*3);
            float x=(i%3-(cols-1)*.5f)*280;
            float y=Mathf.Max(353,height)*.5f-165-i/3*step;
            Box("Item rim "+choice,x,y,268,306,preview?Gold:Brass);
            Box("Item "+choice,x,y,262,300,Velvet);
            var title=Label(Choices[slot][choice],x,y+127,246,23,Paper,true);
            title.enableAutoSizing=true;
            title.fontSizeMin=12;
            var look=(int[])draft.Clone();
            look[slot]=choice;
            if(slot==PlayerSlot)ClearIncompatibleGenderSlots(look);
            Character(look,x,y+46,118);
            HomeButton("Preview",x,y-51,222,Mint,Dark,()=>TryClothes(slot,choice,false));
            bool canAct=signedIn && !equipped && !loading && !savingLook;
            if(canAct)Click(Box("Wear "+choice,x,y-117,222,52,price==0?Mint:Gold),()=>TryClothes(slot,choice,true));
            string caption=!signedIn?"Preview only":equipped?"Equipped":price==0?"Equip":"Buy  "+price+" "+gearCurrency;
            Label(caption,x,y-117,212,21,canAct?Dark:Mint,true).enableAutoSizing=true;
        }
        counter=prev;
        Label(outfitNote??(savingLook?"Saving...":!signedIn?"Sign in to buy or equip clothing.":slot==PlayerSlot?"Choose a player for free. Your outfit stays the same.":"Preview changes only this item."),0,-222,840,20,Mint);
        HomeButton(home?"< Back":"To table",signedIn?0:-155,-289,240,Velvet,Paper,()=>{if(!savingLook)Resume();});
        if(!signedIn)ActionButton("Create account",145,-289,()=>OpenCreateAccount("Create a free account to customize your character and buy clothes."));
    }
}
