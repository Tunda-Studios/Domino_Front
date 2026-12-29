using UnityEngine;
using Newtonsoft.Json.Linq;
using System;

public sealed partial class LocalDominoTable
{
    static string[] Features={"Skin tone","Hair","Hair color","Eyes","Facial hair","Glasses","Hat","Shirt","Pants","Shoes","Watch","Chain"};
    static string[] Nations={"Classic","Barbados","Jamaica"};
    static string[][] Choices={
        new[]{"Espresso","Walnut","Bronze","Honey","Sand","Peach"},
        new[]{"Bald","Short","Curls","Side part","Locs","Puffs"},
        new[]{"Black","Brown","Auburn","Blond","Silver"},
        new[]{"Brown","Hazel","Green","Blue"},
        new[]{"None","Mustache","Beard"},new[]{"None","Round","Shades"},
        new[]{"No hat","Barbados","Jamaica"},Nations,Nations,Nations,
        new[]{"None","Gold Watch","Ice Watch"},
        new[]{"None","Gold Chain","Diamond Chain"}
    };
    int[] defaultLook={2,2,0,0,0,0,0,0,0,0,0,0};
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
        var rawChar=state["character"]?.ToObject<int[]>();
        if(rawChar!=null && rawChar.Length>=10){
            character=new int[12];
            int copy=Math.Min(rawChar.Length,12);
            for(int i=0;i<copy;i++) character[i]=rawChar[i];
        }else character=rawChar;
        clothing=state["clothing"]?.ToObject<int[]>()??Array.Empty<int>();
        gearPrices=state["clothingPrices"]?.ToObject<int[]>();
        gearCurrency=(string)state["clothingCurrency"]??"Coins";
        var w=state["catalog"]?["wardrobe"] as JObject;
        if(w!=null){
            var wPrices=w["prices"]?.ToObject<int[]>();
            if(wPrices!=null && (wPrices.Length==6 || wPrices.Length==4)) gearPrices=wPrices;
            string wCur=(string)w["currency"];
            if(!string.IsNullOrWhiteSpace(wCur)) gearCurrency=wCur;
            var wFeatures=w["features"]?.ToObject<string[]>();
            if(wFeatures!=null && wFeatures.Length==12) Features=wFeatures;
            var wNations=w["nations"]?.ToObject<string[]>();
            if(wNations!=null && wNations.Length>=2){
                Nations=wNations;
                Choices[7]=Nations;
                Choices[8]=Nations;
                Choices[9]=Nations;
            }
            var wChoices=w["choices"]?.ToObject<string[][]>();
            if(wChoices!=null && wChoices.Length==12){
                bool ok=true;
                for(int i=0;i<12;i++) if(wChoices[i]==null || wChoices[i].Length==0){ ok=false; break; }
                if(ok) Choices=wChoices;
            }
            var wDefault=w["defaultLook"]?.ToObject<int[]>();
            if(wDefault!=null && wDefault.Length==12) defaultLook=wDefault;
        }
    }

    int ClothingPrice(int index)
    {
        int slot=index-6;
        if(slot<0 || gearPrices==null || slot>=gearPrices.Length || draft[index]==0)return 0;
        int paidNations=Math.Max(1,Nations.Length-1);
        int id=slot<4?slot*paidNations+draft[index]:100+(slot-4)*16+draft[index];
        if(Array.IndexOf(clothing,id)>=0)return 0;
        return gearPrices[slot];
    }

    int OutfitTotal()
    {
        int sum=0;
        for(int i=6;i<12;i++)sum+=ClothingPrice(i);
        return sum;
    }

    void InitClothesDraft()
    {
        draft=new int[12];
        for(int i=0;i<12;i++) draft[i]=i<defaultLook.Length?defaultLook[i]:0;
        if(character!=null && character.Length>=10){
            int copy=Math.Min(character.Length,12);
            for(int i=0;i<copy;i++) draft[i]=character[i];
        }
        for(int i=0;i<12;i++) draft[i]=Mathf.Clamp(draft[i],0,Choices[i].Length-1);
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
        int total=OutfitTotal();
        if(checkout){
            Label("New clothing",161,225,480,30,Paper,true);
            int line=0;
            for(int i=6;i<12;i++)if(ClothingPrice(i)>0){
                string itemLabel=i>=10?Choices[i][draft[i]]:((draft[i]<Nations.Length?Nations[draft[i]]:Choices[i][draft[i]])+" "+Features[i]);
                Label(itemLabel+"    "+ClothingPrice(i)+" "+gearCurrency,161,155-48*line++,492,23,Mint);
            }
            Label("Balance after purchase   "+(balance-total),161,-158,490,25,Gold,true);
        }else{
            HomeButton("Appearance",40,242,236,clothesTab?Velvet:Gold,clothesTab?Paper:Dark,()=>{if(!savingLook){clothesTab=false;Draw();}});
            HomeButton("Clothing",292,242,229,clothesTab?Gold:Velvet,clothesTab?Dark:Paper,()=>{if(!savingLook){clothesTab=true;clothesScrollPos=1f;Draw();}});
            if(clothesTab){
                const float rowStep=82f, contentH=6*rowStep+12f;
                var scrollContent=ShopScroll("Wardrobe clothes",200,-215,510,contentH,171);
                var scroll=scrollContent.parent.GetComponent<UnityEngine.UI.ScrollRect>();
                var prev=counter;
                counter=scrollContent;
                for(int i=6;i<12;i++){
                    int index=i;
                    float y=contentH*.5f-47f-rowStep*(i-6);
                    int price=ClothingPrice(i);
                    Label(Features[i],-155,y,180,22,Mint,true);
                    var choiceLbl=Label(Choices[i][draft[i]],78,y+10,168,22,Paper,true);
                    choiceLbl.enableAutoSizing=true;
                    choiceLbl.fontSizeMin=14;
                    Label(price>0?price+" "+gearCurrency:draft[i]==0?"Free":"Owned",78,y-20,176,18,Gold);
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
                for(int i=0;i<6;i++){
                    int index=i;
                    float y=162-66*i;
                    Label(Features[i],16,y,200,23,Mint,true);
                    Label(Choices[i][draft[i]],250,y,170,24,Paper,true);
                    for(int k=-1;k<=1;k+=2){
                        int dir=k;
                        HomeButton(dir<0?"<":">",250+dir*123,y,60,Velvet,Gold,()=>{
                            if(savingLook || loading)return;
                            int n=Choices[index].Length;
                            draft[index]=(draft[index]+n+dir)%n;
                            outfitNote=null;Draw();
                        });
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

    void ShowClothes()
    {
        if(Session?.SignedIn!=true){
            var msg=Label("Create a free account to customize your character and buy clothes.",0,30,780,26,Paper,true);
            msg.textWrappingMode=TMPro.TextWrappingModes.Normal;
            msg.rectTransform.sizeDelta=new Vector2(780,84);
            ActionButton(home?"< Back":"To table",-150,-289,Resume);
            ActionButton("Create account",120,-289,()=>OpenCreateAccount("Create a free account to customize your character and buy clothes."));
            return;
        }
        if(!walletReady || gearPrices==null || gearPrices.Length<4){
            Label(loading?"Loading clothes...":"Clothes unavailable. Reopen shop to retry.",0,20,800,26,Mint,true);
            ActionButton(home?"< Back":"To table",0,-289,Resume);
            return;
        }
        if(draft==null || draft.Length<12) InitClothesDraft();
#if DOMINO_RUBIES
        bool premium=gearCurrency=="Rubies";
        int balance=premium?rubies:coins;
#else
        int balance=coins;
#endif
        Box("Dressing room",-265,6,304,420,Velvet);
        Box("Podium",-265,-158,220,22,Dark);
        Character(draft,-265,2,344);
        Label("Live preview",-265,194,260,20,Mint,true);
        int total=OutfitTotal();
        if(checkout){
            Label("Confirm outfit",145,186,480,30,Paper,true);
            int line=0;
            for(int i=6;i<12;i++){
                int price=ClothingPrice(i);
                if(price>0){
                    string itemLabel=i>=10?Choices[i][draft[i]]:((draft[i]<Nations.Length?Nations[draft[i]]:Choices[i][draft[i]])+" "+Features[i]);
                    Label(itemLabel+"   "+price+" "+gearCurrency,145,126-44*line++,480,22,Mint);
                }
            }
            Label("Balance after purchase   "+(balance-total),145,-150,480,24,Gold,true);
        }else{
            Label("Try on clothes — preview updates live",160,204,500,20,Mint);
            const float rowStep=80f, contentH=6*rowStep+12f;
            var scrollContent=ShopScroll("Shop clothes",180,-202,520,contentH,160);
            var scroll=scrollContent.parent.GetComponent<UnityEngine.UI.ScrollRect>();
            var prev=counter;
            counter=scrollContent;
            for(int i=6;i<12;i++){
                int index=i;
                float y=contentH*.5f-46f-rowStep*(i-6);
                int price=ClothingPrice(i);
                Label(Features[i],-165,y,160,22,Mint,true);
                var choiceLbl=Label(Choices[i][draft[i]],68,y+10,168,22,Paper,true);
                choiceLbl.enableAutoSizing=true;
                choiceLbl.fontSizeMin=14;
                Label(price>0?price+" "+gearCurrency:draft[i]==0?"Free":"Owned",68,y-20,176,18,Gold);
                for(int k=-1;k<=1;k+=2){
                    int dir=k;
                    HomeButton(dir<0?"<":">",68+dir*122,y,58,Velvet,Gold,()=>{
                        if(savingLook || loading)return;
                        int n=Choices[index].Length;
                        do { draft[index]=(draft[index]+n+dir)%n; }
                        while (!CanOffer(gearCurrency) && ClothingPrice(index)>0);
                        outfitNote=null;
                        Draw();
                    });
                }
            }
            counter=prev;
            scroll.verticalNormalizedPosition=clothesScrollPos;
            scroll.onValueChanged.AddListener(v=>clothesScrollPos=Mathf.Clamp01(v.y));
        }
        Label(outfitNote??(!CanOffer(gearCurrency)?"Choose from your collection.":total>balance?"Not enough "+gearCurrency+". Choose another outfit.":"Only new clothing costs "+gearCurrency+"."),0,-224,840,21,Mint);
        HomeButton(checkout?"Cancel":(home?"< Back":"To table"),-235,-289,230,Velvet,Paper,()=>{
            if(savingLook)return;
            if(checkout){checkout=false;Draw();}
            else Resume();
        });
        HomeButton(savingLook?"Saving...":total==0?"Save outfit":(checkout?"Buy & wear   ":"Review   ")+total+" "+gearCurrency,
            135,-289,430,total>balance?Velvet:Gold,total>balance?Mint:Dark,()=>{
                if(total>balance || savingLook || loading || !walletReady)return;
                if(total>0 && !checkout){checkout=true;Draw();return;}
                SaveCharacter((int[])draft.Clone(),total);
            });
    }
}
