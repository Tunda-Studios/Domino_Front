using UnityEngine;
using UnityEngine.UI;
using TMPro;

public sealed partial class LocalDominoTable
{
    bool profileOpen,gameSettings,deleteOpen,deletingAccount;
    bool blockedOpen,blockedLoading;
    int blockedRequest,blockedPage;
    string deleteError,blockedNote;
    Newtonsoft.Json.Linq.JArray blockedList;
    TMP_InputField deletePasswordInput;
    bool Highlights => Session?.HighlightMoves ?? PlayerPrefs.GetInt("Offline.highlightMoves",1)!=0;
    bool FinishersOn => Session?.ShowFinishers ?? PlayerPrefs.GetInt("Offline.finishers",1)!=0;
    bool PlacementsOn => Session?.ShowPlacements ?? PlayerPrefs.GetInt("Offline.placements",FinishersOn?1:0)!=0;
    bool Animations => Session?.ShowTableAnimations ?? PlayerPrefs.GetInt("Offline.tableAnimations",FinishersOn?1:0)!=0;

    void AnimationButton(string title,float x,float y,bool enabled,System.Action toggle)
    {
        var button=Box(title+" toggle",x,y,248,56,enabled?Mint:Velvet);
        Click(button,()=>{toggle();Draw();});
        Label(title+(enabled?" On":" Off"),x,y,240,21,enabled?Dark:Paper,true);
    }

    void GameplayRows(float y)
    {
        PreferenceRow("Highlight playable tiles",y,Highlights,()=>{
            if(Session!=null)Session.ToggleHighlights();
            else {PlayerPrefs.SetInt("Offline.highlightMoves",Highlights?0:1);PlayerPrefs.Save();}
        });
        AnimationButton("Placements",-256,y-62,PlacementsOn,()=>{
            if(Session!=null)Session.TogglePlacements();
            else {PlayerPrefs.SetInt("Offline.placements",PlacementsOn?0:1);PlayerPrefs.Save();}
        });
        AnimationButton("Finishers",0,y-62,FinishersOn,()=>{
            if(Session!=null)Session.ToggleFinishers();
            else {
                PlayerPrefs.SetInt("Offline.placements",PlacementsOn?1:0);
                PlayerPrefs.SetInt("Offline.tableAnimations",Animations?1:0);
                PlayerPrefs.SetInt("Offline.finishers",FinishersOn?0:1);
                PlayerPrefs.Save();
            }
        });
        AnimationButton("Deal & reveal",256,y-62,Animations,()=>{
            if(Session!=null)Session.ToggleTableAnimations();
            else {PlayerPrefs.SetInt("Offline.tableAnimations",Animations?0:1);PlayerPrefs.Save();}
        });
        PreferenceRow("Sound effects",y-124,SoundOn,()=>{
            if(Session!=null)Session.ToggleSound();
            else {PlayerPrefs.SetInt("Offline.sound",SoundOn?0:1);PlayerPrefs.Save();}
        });
    }

    void CloseGameSettings()
    {
        gameSettings=false;
        tipsResetNotice=false;
        Draw();
    }

    void GameSettingsScreen()
    {
        Box("Settings border",0,0,838,510,Brass);
        Box("Settings panel",0,0,830,502,Dark);
        Label("Gameplay settings",0,192,760,38,Gold,true);
        GameplayRows(110);
        Label(tipsResetNotice ? "Mode tips reset — they'll show again on each mode." : multiplayer ? "Live play continues while settings are open." : "Saved on this device",0,-88,780,22,Mint);
        HomeButton("How to play",-240,-172,216,Velvet,Paper,()=>{gameSettings=false;tipsResetNotice=false;OpenHelp();});
        HomeButton("Replay tips",0,-172,216,Velvet,Gold,ResetModeTips);
        HomeButton("Done",240,-172,216,Gold,Dark,()=>{tipsResetNotice=false;CloseGameSettings();});
    }
    Texture2D portraits;

    void Portrait(int index,float x,float y,float size,bool picker=false)
    {
        if(!picker && character?.Length>=10 && Session.SignedIn){
            Character(character,x,y,size,true);
            return;
        }
        if(!portraits) portraits=Resources.Load<Texture2D>("PlayerPortraits");
        var image=Node("Avatar "+index,x,y,size,size).gameObject.AddComponent<RawImage>();
        image.texture=portraits;
        image.uvRect=new Rect((index%2)*.5f+.012f,index<2?.512f:.012f,.476f,.476f);
        image.raycastTarget=false;
    }

    void ProfileName(float x,float y,float width,float size)
    {
        var name=Label(Session.DisplayName??"Guest",x,y,width,size,Paper,true);
        name.richText=false;
        name.alignment=TextAlignmentOptions.MidlineLeft;
        name.enableAutoSizing=true;
        name.fontSizeMin=16;
        name.overflowMode=TextOverflowModes.Ellipsis;
    }

    void ProfileHeader()
    {
        Click(Box("Open profile",-368,335,400,80,Dark),OpenProfile);
        Box("Avatar frame",-524,335,74,74,Gold);
        Portrait(Session.Avatar,-524,335,66);
        ProfileName(-326,350,284,29);
        var link=Label("View profile  >",-326,318,284,19,Mint,true);
        link.alignment=TextAlignmentOptions.MidlineLeft;
    }

    void OpenProfile()
    {
        if(submitting || dailyPopup)return;
        profileOpen=true;
        Draw();
    }

    void CloseProfile()
    {
        if(deleteOpen){if(!deletingAccount){deleteOpen=false;deleteError=null;Draw();}return;}
        if(blockedOpen){blockedOpen=false;blockedRequest++;blockedNote=null;Draw();return;}
        if(statsOpen){statsOpen=false;statsRequest++;Draw();return;}
        if(InCollection){CloseCollection();return;}
        if(savingLook)return;
        profileOpen=false;
        Draw();
    }

    async void OpenBlocked()
    {
        if(loading || submitting || Session?.SignedIn!=true)return;
        var source=Session;
        int req=++blockedRequest;
        blockedOpen=true;
        blockedLoading=true;
        blockedNote=null;
        blockedPage=0;
        Draw();
        try{
            var list=await source.BlockedUsers();
            if(!this || req!=blockedRequest || source!=Session)return;
            blockedList=list;
        }catch(System.Exception){
            if(this && req==blockedRequest) blockedNote="Could not load blocked players.";
        }finally{
            if(this && req==blockedRequest){
                blockedLoading=false;
                Draw();
            }
        }
    }

    async void UnblockPlayer(string userId)
    {
        if(blockedLoading || Session?.SignedIn!=true || string.IsNullOrEmpty(userId))return;
        var source=Session;
        int req=++blockedRequest;
        blockedLoading=true;
        blockedNote=null;
        Draw();
        try{
            var list=await source.UnblockUser(userId);
            if(!this || req!=blockedRequest || source!=Session)return;
            blockedList=list;
            blockedNote="Player unblocked.";
        }catch(System.Exception ex){
            if(this && req==blockedRequest)
                blockedNote=ex is System.InvalidOperationException ? ex.Message : "Could not unblock player.";
        }finally{
            if(this && req==blockedRequest){
                blockedLoading=false;
                Draw();
            }
        }
    }

    void BlockedScreen()
    {
        Box("Blocked rim",0,0,846,766,Brass);
        Box("Blocked panel",0,0,838,758,Dark);
        Label("Blocked players",-160,316,460,36,Gold,true);
        HomeButton("Done",290,316,172,Mint,Dark,CloseProfile);
        if(blockedLoading && blockedList==null){
            Label("Loading blocked players...",0,30,740,26,Mint);
            return;
        }
        int count=blockedList?.Count??0;
        if(count==0){
            Label("No blocked players.",0,54,740,30,Paper,true);
            Label("Block someone in room chat to hide their messages across all rooms.",0,-6,740,21,Mint);
        }else{
            const int perPage=5;
            int totalPages=Mathf.Max(1,(count+perPage-1)/perPage);
            blockedPage=Mathf.Clamp(blockedPage,0,totalPages-1);
            int start=blockedPage*perPage;
            int end=Mathf.Min(count,start+perPage);
            for(int i=start;i<end;i++){
                var row=blockedList[i];
                int slot=i-start;
                float y=200-slot*98;
                string uid=(string)row["id"];
                string uname=(string)row["displayName"]??"Player";
                Box("Blocked row "+slot,0,y,760,82,Velvet);
                var lbl=Label(uname,-110,y,470,25,Paper,true);
                lbl.alignment=TextAlignmentOptions.MidlineLeft;
                lbl.richText=false;
                lbl.overflowMode=TextOverflowModes.Ellipsis;
                HomeButton("Unblock",262,y,184,Gold,Dark,blockedLoading?null:()=>UnblockPlayer(uid));
            }
            if(totalPages>1){
                HomeButton("< Prev",-220,-322,160,Velvet,Paper,()=>{blockedPage=Mathf.Max(0,blockedPage-1);Draw();});
                Label("Page "+(blockedPage+1)+" of "+totalPages,0,-322,220,21,Mint,true);
                HomeButton("Next >",220,-322,160,Velvet,Paper,()=>{blockedPage=Mathf.Min(totalPages-1,blockedPage+1);Draw();});
            }
        }
        if(blockedNote!=null) Label(blockedNote,0,-266,760,21,Gold);
    }

    async void ConfirmDeleteAccount()
    {
        if(deletingAccount || Session?.SignedIn!=true)return;
        string pwd=deletePasswordInput?deletePasswordInput.text:"";
        if(deletePasswordInput)deletePasswordInput.text="";
        if(string.IsNullOrEmpty(pwd)){deleteError="Enter your password to confirm.";Draw();return;}
        deletingAccount=true;
        deleteError=null;
        Draw();
        try{
            await Session.DeleteAccount(pwd);
            if(!this)return;
            deleteOpen=blockedOpen=profileOpen=false;
            blockedList=null;blockedNote=null;
            CloseCheckout();
            Session.Dispose();
            Game=null;roomId=null;selected=null;roomHint=null;
            walletVersion++;walletReady=loading=false;sets=null;ResetStyles();
            expired=waiting=rooms=multiplayer=showroom=placementShop=clothesShop=rubyShop=false;
            selectedFriends.Clear();pendingInviteCodes.Clear();
            waitingKnownNames.Clear();waitingPrevSeated=0;
            confirm=confirmPlacement=editing=previewTheme=openDropdown=-1;
            coins=0;
            for(int i=0;i<4;i++)themes[i]=i;
            address=alias="";
            registering=false;
            BeginAccount();
            accountMessage="Your account has been permanently deleted.";
            Draw();
        }catch(System.Exception ex){
            if(this){
                deleteError=ex is System.InvalidOperationException?ex.Message:"Could not delete account. Try again.";
                Draw();
            }
        }finally{
            deletingAccount=false;
        }
    }

    void DeleteAccountScreen()
    {
        Box("Delete rim",0,0,760,540,Plum);
        Box("Delete panel",0,0,752,532,Dark);
        Label("Delete account",0,202,680,38,Gold,true);
        var warn=Label("This permanently removes your account, friends, wallet, and wardrobe. This cannot be undone.",0,124,660,22,Paper);
        warn.textWrappingMode=TextWrappingModes.Normal;
        warn.rectTransform.sizeDelta=new Vector2(660,64);
        deletePasswordInput=AccountField("Confirm password","",20,true);
        Label(deleteError??"Enter your current password to continue.",0,-84,680,21,deleteError!=null?Gold:Mint);
        HomeButton("Cancel",-165,-184,230,Velvet,Paper,deletingAccount?null:()=>{deleteOpen=false;deleteError=null;Draw();});
        HomeButton(deletingAccount?"Deleting...":"Permanently delete",145,-184,310,Plum,Paper,deletingAccount?null:ConfirmDeleteAccount);
    }

    void PreferenceRow(string title,float y,bool enabled,System.Action toggle)
    {
        Box(title,0,y,760,56,Velvet);
        Label(title,-90,y,520,24,Paper,true).alignment=TextAlignmentOptions.MidlineLeft;
        var btn=Box(title+" toggle",276,y,156,46,enabled?Mint:Dark);
        Click(btn,()=>{toggle();Draw();});
        Label(enabled?"On":"Off",276,y,148,22,enabled?Dark:Paper,true);
    }

    void ProfileScreen()
    {
        if(deleteOpen){DeleteAccountScreen();return;}
        if(blockedOpen){BlockedScreen();return;}
        if(statsOpen){StatsScreen();return;}
        Box("Profile rim",0,0,846,766,Brass);
        Box("Profile panel",0,0,838,758,Dark);
        if(Session.SignedIn){
            Label("Profile & settings",-210,316,360,34,Gold,true);
            HomeButton("Stats",66,316,124,Gold,Dark,OpenStats);
            HomeButton("Blocked",198,316,128,Velvet,Paper,OpenBlocked);
            HomeButton("Done",336,316,134,Mint,Dark,CloseProfile);
        }else{
            Label("Profile & settings",-178,316,425,38,Gold,true);
            HomeButton("Stats",100,316,158,Gold,Dark,OpenStats);
            HomeButton("Done",290,316,172,Mint,Dark,CloseProfile);
        }
        if(Session.SignedIn)Click(Box("Edit character",-313,194,124,124,Velvet),()=>OpenCollection(6));
        Portrait(Session.Avatar,-313,194,112);
        ProfileName(68,217,580,36);
        Label(Session.SignedIn?"Signed in":"Guest account",68,169,580,23,Mint).alignment=TextAlignmentOptions.MidlineLeft;
        if(Session.SignedIn){
            HomeButton("My character",-104,105,236,Gold,Dark,()=>OpenCollection(6));
            HomeButton("Clothes",155,105,234,Velvet,Paper,()=>OpenCollection(3));
            Label("My stuff",-315,9,154,24,Gold,true);
            HomeButton("Tiles",-164,9,120,Velvet,Paper,()=>OpenCollection(0));
            HomeButton("Placements",-5,9,180,Velvet,Paper,()=>OpenCollection(1));
            HomeButton("Finishers",165,9,144,Velvet,Paper,()=>OpenCollection(2));
            HomeButton("Words",311,9,128,Velvet,Paper,()=>OpenCollection(5));
        }
        else{
            var gate=Label("Account required for custom look",-212,114,340,19,Mint);
            gate.enableAutoSizing=true;
            gate.fontSizeMin=14;
            HomeButton("Customize character",165,118,363,Velvet,Gold,()=>{
                if(loading || submitting)return;
                profileOpen=false;
                OpenCreateAccount("Create a free account to customize your character and wardrobe.");
            });
        }
        if(!Session.SignedIn)for(int i=0;i<4;i++){
            int choice=i;
            float x=(i-1.5f)*167;
            Click(Box("Choose avatar "+i,x,18,116,116,i==Session.Avatar?Gold:Velvet),()=>{
                if(savingLook || loading)return;
                Session.ChooseAvatar(choice);
                Draw();
            });
            Portrait(i,x,18,100,true);
        }
        GameplayRows(-76);
        if(Session.SignedIn) PreferenceRow("Daily reward popup",-262,Session.DailyReminders,Session.ToggleReminders);
        if(Session.SignedIn)
            HomeButton("Delete account",-252,-336,232,Plum,Paper,()=>{
                if(loading || submitting || savingLook)return;
                if(Session.Queued){Notify("Stop Queue before deleting your account.");return;}
                deleteOpen=true;deleteError=null;Draw();
            });
        else
            Label("Solo saves here",-266,-336,204,21,Mint);
        float privacyX=privacyRequired ? -86 : -54;
        float termsX=privacyRequired ? -8 : 64;
        if (privacyRequired)
        {
            Click(Box("Ad privacy",85,-336,98,50,Velvet),OpenAdPrivacy);
            Label("Ad privacy",85,-336,96,17,Mint,true);
        }
        var priv=Box("Profile privacy",privacyX,-336,privacyRequired?76:112,50,Velvet);
        Click(priv,()=>Application.OpenURL(Session.LegalUrl("/privacy")));
        Label("Privacy",privacyX,-336,74,privacyRequired?17:20,Mint,true);
        var terms=Box("Profile terms",termsX,-336,privacyRequired?72:112,50,Velvet);
        Click(terms,()=>Application.OpenURL(Session.LegalUrl("/terms")));
        Label("Terms",termsX,-336,70,privacyRequired?17:20,Mint,true);
        HomeButton(Session.SignedIn?"Sign out":"Sign in",254,-336,222,Gold,Dark,()=>{
            if(loading || submitting)return;
            if(savingLook)return;
            profileOpen=false;
            SwitchPlayer();
        });
    }
}
