using UnityEngine;
using TMPro;
using Image = UnityEngine.UI.Image;
using Button = UnityEngine.UI.Button;

public sealed partial class LocalDominoTable : MonoBehaviour
{
    const string BotNamesKey = "Cutthroat.BotNames.v1";
    readonly string[] botNames = {"Maya","Leo","Jules"};
    readonly string[] Names = {"You","Maya","Leo","Jules"};
    int ruleTargetWins = 6;
    int ruleQuickSeconds = 300;
    int ruleBlitzSeconds = 60;
    int[] rulePrivateTimers = {86400, 36000, 3600, 300, 60};
    int ruleLeaderboardLimit = 5;
    int chatMaxLength = 160;

    void LoadBotNames()
    {
        string saved = PlayerPrefs.GetString(BotNamesKey, "");
        if (string.IsNullOrEmpty(saved)) return;
        string[] parts = saved.Split('\n');
        if (parts.Length != 3) return;
        for (int i = 0; i < 3; i++)
            if (!string.IsNullOrWhiteSpace(parts[i])) botNames[i] = parts[i].Trim();
    }

    void ApplyBotNames(string[] names)
    {
        if (names == null || names.Length != 3) return;
        for (int i = 0; i < 3; i++)
        {
            if (string.IsNullOrWhiteSpace(names[i])) return;
            botNames[i] = names[i].Trim();
        }
        PlayerPrefs.SetString(BotNamesKey, string.Join("\n", botNames));
        PlayerPrefs.Save();
        if (!multiplayer && (home || Game == null || Session == null))
            for (int i = 0; i < 3; i++) Names[i + 1] = botNames[i];
    }

    static string FormatDuration(int seconds)
    {
        if (seconds >= 86400 && seconds % 86400 == 0)
        {
            int days = seconds / 86400;
            return days == 1 ? "1 day" : days + " days";
        }
        if (seconds >= 3600 && seconds % 3600 == 0)
        {
            int hours = seconds / 3600;
            return hours == 1 ? "1 hour" : hours + " hours";
        }
        if (seconds >= 60 && seconds % 60 == 0)
            return (seconds / 60) + " min";
        return seconds + "s";
    }
    static readonly Color Dark = new Color32(8,36,41,255);
    static readonly Color Gold = new Color32(255,206,111,255);
    static readonly Color Paper = new Color32(254,248,227,255);
    static readonly Color Mint = new Color32(165,209,196,255);
    static readonly Color Shade = new Color(0,0,0,.28f);
    static readonly Color SixRed = new Color32(175,22,38,255);
    static readonly Color SixRedBright = new Color32(255,86,86,255);
    static readonly Color SixRedTint = new Color32(255,210,210,255);

    public CutthroatMatch Game { get; private set; }
    Canvas rootCanvas;
    RectTransform canvas, root, feltRect, keyboardTarget;
    DominoArt art;
    Domino selected;
    float nextMove, w, h;
    Vector2 lastSize, keyboardOffset;
    Rect lastSafeArea, lastScreenSafeArea;
    TMP_FontAsset uiFont;
    readonly Vector3[] fieldCorners = new Vector3[4];
    GameObject lastSelectedObj;
    TMP_InputField lastSelectedField;
    RectTransform lastSelectedRect;
#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject androidDecorView;
    AndroidJavaObject androidVisibleRect;
#endif

    // Convert safe pixels to centered canvas units even with a scaled camera canvas.
    Rect SafeCanvasRect()
    {
        if (!rootCanvas) rootCanvas = canvas.GetComponent<Canvas>();
        var pixels=rootCanvas.pixelRect;
        var safe=Screen.safeArea;
        var full=new Rect(-canvas.rect.size*.5f,canvas.rect.size);
        if (pixels.width<=0 || pixels.height<=0 || !safe.Overlaps(pixels)) return full;
        return Rect.MinMaxRect(
            Mathf.Lerp(full.xMin,full.xMax,Mathf.InverseLerp(pixels.xMin,pixels.xMax,safe.xMin)),
            Mathf.Lerp(full.yMin,full.yMax,Mathf.InverseLerp(pixels.yMin,pixels.yMax,safe.yMin)),
            Mathf.Lerp(full.xMin,full.xMax,Mathf.InverseLerp(pixels.xMin,pixels.xMax,safe.xMax)),
            Mathf.Lerp(full.yMin,full.yMax,Mathf.InverseLerp(pixels.yMin,pixels.yMax,safe.yMax)));
    }
    string recent = "";
    int knockedSeat = -1;
    float knockedUntil;
    bool inProgress, nudging, browsingLobby;
    NudgeView currentNudge;
    double nudgeCooldownEnd;
    int lastNudgeCountdown = -1, lastNudgeSeq;
    string lastNudgeGameId;
    TextMeshProUGUI nudgeLabel;
    Image nudgeBg;

    const string ThemeKey = "Cutthroat.SeatThemes.v1";
    readonly int[] themes = {0,1,2,3};
    int editing = -1, previewTheme = -1;
    int[] unlocked={0,1,2,3,4}, themePrices=new int[DominoArt.Titles.Length];
    readonly int[] seatEffects=new int[4], practiceSeats={0,1,2,3};
    int? roundPaid,winPaid;
    Newtonsoft.Json.Linq.JArray sets,effects;
    bool Visible(Newtonsoft.Json.Linq.JArray entries,int id)
    {
        if (Session==null) return true;
        if (entries==null || id>=entries.Count || !(bool)entries[id]["enabled"]) return false;
        if (CanOffer((string)entries[id]["currency"])) return true;
        // Keep owned cosmetic IDs stable even when a currency is unavailable.
        if (entries==sets) return Owns(id);
        if (entries==placements) return id<ownedPlacements.Length && ownedPlacements[id];
        return entries==effects && id<owned.Length && owned[id];
    }
    bool Owns(int id) => System.Array.IndexOf(unlocked,id)>=0;

    void LoadThemes()
    {
        string saved = PlayerPrefs.GetString(ThemeKey,"");
        if (string.IsNullOrEmpty(saved)) return;
        int[] parsed=new int[themes.Length];
        if (saved.Contains(","))
        {
            var parts=saved.Split(',');
            if (parts.Length!=themes.Length) return;
            for (int i=0;i<parts.Length;i++)
                if (!int.TryParse(parts[i],out parsed[i]) || parsed[i]<0 || parsed[i]>=DominoArt.Titles.Length || !Owns(parsed[i])) return;
        }
        else
        {
            if (saved.Length!=themes.Length) return;
            for (int i=0;i<saved.Length;i++)
                if (saved[i]<'0' || saved[i]>'9' || !Owns(saved[i]-'0') || saved.IndexOf(saved[i])!=i) return;
            for (int i=0;i<themes.Length;i++) parsed[i]=saved[i]-'0';
        }
        for (int i=0;i<themes.Length;i++) themes[i]=parsed[i];
    }

    void Assign(int theme)
    {
        if (!Owns(theme))
        {
            previewTheme=theme;
            notice=null;
            Draw();
            return;
        }
        themes[0]=theme;
        practiceSeats[0]=theme;
        for (int bot=1;bot<4;bot++)
        {
            if (practiceSeats[bot]!=theme) continue;
            for (int alt=0;alt<5;alt++)
            {
                if (System.Array.IndexOf(practiceSeats,alt)<0)
                {
                    practiceSeats[bot]=alt;
                    break;
                }
            }
        }
        if (!multiplayer)
            for (int bot=1;bot<4;bot++) themes[bot]=practiceSeats[bot];
        if (Session!=null) Wallet("themes");
        else
        {
            PlayerPrefs.SetString(ThemeKey,string.Join(",",themes));
            PlayerPrefs.Save();
        }
        Draw();
    }

    void Resume()
    {
        if (rubyShop) { rubyShop=false; notice=null; Draw(); return; }
        if (previewTheme>=0) { previewTheme=-1; confirm=confirmPlacement=-1; notice=null; Draw(); return; }
        if(InCollection){CloseCollection();return;}
        if(loading)return;
        if(Session==null){ PlayerPrefs.SetString(ThemeKey,string.Join(",",themes)); PlayerPrefs.Save(); }
        editing=-1;
        placementShop=clothesShop=false;
        checkout=false;
        outfitNote=null;
        confirm=confirmPlacement=-1;
        nextMove=Time.unscaledTime+1;
        Draw();
    }

    static readonly string[] TileGroups={"Original","A-C","D-G","H-L","M-O","P-R","S-T","U-Z"};
    int tileGroup;

    static int TileGroup(int id)
    {
        if(id<DominoArt.FirstFlag)return 0;
        char first=DominoArt.Titles[id][0];
        if(first=='Å')first='A';
        for(int i=1;i<TileGroups.Length;i++)
            if(first<=TileGroups[i][2])return i;
        return TileGroups.Length-1;
    }

    void ThemeMenu()
    {
        if (previewTheme>=0) { ThemePreview(); return; }
        bool flags=!InCollection && Session!=null && sets?.Count>DominoArt.FirstFlag;
        if(!flags)tileGroup=0;
        if(flags){
            for(int i=0;i<TileGroups.Length;i++){
                int group=i;
                float tx=(i-3.5f)*106;
                var tab=Box("Set group "+i,tx,205,101,48,i==tileGroup?Gold:Velvet);
                Label(TileGroups[i],tx,205,96,20,i==tileGroup?Dark:Paper,true);
                Click(tab,()=>{if(!loading){tileGroup=group;notice=null;Draw();}});
            }
        }else Label(InCollection?"My tiles   /   Tap a set to preview or equip":"Your dominoes   /   Tap any set to preview, buy, or equip",0,214,850,22,Mint);
        var visible=new System.Collections.Generic.List<int>();
        for (int theme=0;theme<DominoArt.Titles.Length;theme++)
            if ((InCollection || TileGroup(theme)==tileGroup) && ThemeShown(theme)) visible.Add(theme);
        const int cols=5;
        const float stepX=164f, cardW=154f, cardH=198f, stepY=212f, topPad=12f, bottomPad=14f;
        float scrollTop=flags?172f:192f;
        const float scrollBottom=-200f, scrollWidth=864f;
        int rows=visible.Count>0 ? (visible.Count+cols-1)/cols : 0;
        float contentH=rows>0 ? topPad+bottomPad+cardH+(rows-1)*stepY : scrollTop-scrollBottom;
        float totalH=Mathf.Max(scrollTop-scrollBottom,contentH);
        var prevCounter=counter;
        counter=ShopScroll("Tiles scroll "+tileGroup,scrollTop,scrollBottom,scrollWidth,contentH);
        for (int index=0;index<visible.Count;index++)
        {
            int id=visible[index];
            int row=index/cols, col=index%cols;
            int inRow=Mathf.Min(cols,visible.Count-row*cols);
            float x=(col-(inRow-1)*.5f)*stepX;
            float cy=totalH*.5f-topPad-cardH*.5f-row*stepY;
            bool equippedHere=themes[0]==id;
            if (equippedHere) Box("Selection",x,cy,cardW+6,cardH+6,Gold);
            Click(Box("Pick "+DominoArt.Titles[id],x,cy,cardW,cardH,new Color32(20,61,66,255)),
                ()=>{if(!loading && (Session==null || walletReady))OpenSample(id);});
            Box("Sample",x,cy+28,56,112,Color.white,art.Face(5,3,id));
            var title=Label(DominoArt.Titles[id],x,cy-46,cardW-12,19,Paper,true);
            title.enableAutoSizing=true;
            title.fontSizeMin=12;
            title.textWrappingMode=TMPro.TextWrappingModes.Normal;
            title.rectTransform.sizeDelta=new Vector2(cardW-12,42);
            title.overflowMode=TMPro.TextOverflowModes.Ellipsis;
            string caption=equippedHere ? "Equipped" : Owns(id) ? "Owned" : ThemeCost(id);
            var cap=Label(caption,x,cy-76,cardW-12,17,equippedHere || !Owns(id) ? Gold : Mint,equippedHere);
            cap.enableAutoSizing=true;
            cap.fontSizeMin=11;
        }
        counter=prevCounter;
        Label(notice ?? (flags?"Choose A-Z for country flags. Tap a set to preview.":"Tap a set to preview."),0,-224,840,21,Mint);
        ActionButton(home?"< Back":"To table",0,-289,Resume);
    }

    bool ThemeShown(int id) => Session==null ? Owns(id) : Visible(sets,id) && (!InCollection || Owns(id));

    string ThemeCost(int id) => themePrices[id]+" "+(string)sets[id]["currency"];

    void OpenSample(int id)
    {
        previewTheme=(id+DominoArt.Titles.Length)%DominoArt.Titles.Length;
        notice=null;
        confirm=-1;
        Draw();
    }

    void ThemePreview()
    {
        int id=previewTheme;
        Box("Sample felt",0,60,838,338,Color.white,art.Felt);
        Label("TABLE PREVIEW",0,199,460,19,Mint,true);
        int[] chain={6,2,4,1,5};
        for(int i=0;i<4;i++)
        {
            var face=Box("Board sample",(i-1.5f)*145,136,70,140,Color.white,art.Face(chain[i],chain[i+1],id));
            face.rectTransform.localRotation=Quaternion.Euler(0,0,90);
        }
        Label("YOUR HAND",-116,71,290,18,Mint,true);
        Label("OTHERS SEE",169,71,228,18,Mint,true);
        for(int i=0;i<3;i++) Box("Hand sample",-210+i*94,-21,75,150,Color.white,art.Face(i,6-i,id));
        for(int i=0;i<2;i++) Box("Back sample",125+i*88,-21,75,150,Color.white,art.Back(id));
        for(int step=-1;step<=1;step+=2)
        {
            int offset=step;
            Click(Box("Browse "+step,step*355,50,88,88,Dark),()=>{
                int next=id;
                do { next=(next+offset+DominoArt.Titles.Length)%DominoArt.Titles.Length; }
                while(!ThemeShown(next) && next!=id);
                OpenSample(next);
            });
            Label(step<0 ? "<" : ">",step*355,53,80,43,Paper,true);
        }
        bool equippedHere=themes[0]==id;
        bool available=Owns(id);
        string status=equippedHere ? "Equipped on your tiles" :
            available ? "In your collection — tap Equip to use" :
            "Unlock for your collection — "+ThemeCost(id);
        Label(notice ?? status,0,-153,850,23,Mint);
        ActionButton("Back",-152,-252,()=>{if (!loading) Resume();});
        if (available)
        {
            ActionButton(equippedHere ? "Equipped" : "Equip",152,-252,()=>{
                if(loading || equippedHere)return;
                previewTheme=-1;
                tileGroup=TileGroup(id);
                Assign(id);
            });
            return;
        }
        if(InCollection)return;
        ActionButton(Session==null ? "Offline" : loading ? "Loading..." : "Buy set",152,-252,()=>{
            if (Session==null || loading || !walletReady) return;
            notice=null;
            confirm=id;
            Draw();
        });
    }

    public DominoSession Session { get; private set; }
    string error;
    bool wasLive;

    bool rooms, multiplayer, waiting, expired, host, wasLobby, customTimer;
    int duration=86400, seated, lobbyMode, lobbySeats=4, openDropdown=-1, waitingPrevSeated, customTimeUnit=1;
    int lobbySection { set => openDropdown = value; }
    readonly System.Collections.Generic.List<string> waitingKnownNames = new System.Collections.Generic.List<string>();
    string roomId, deadline, roomHint, matchRule="cutthroat", enteredRoomCode="", customTimeText="10";

    int EffectivePrivateTimer()
    {
        if (!customTimer) return duration;
        if (int.TryParse((customTimeText ?? "").Trim(), out int val) && val > 0)
        {
            long unit = customTimeUnit == 0 ? 60L : customTimeUnit == 1 ? 3600L : 86400L;
            long total = (long)val * unit;
            if (total < 30L) return 30;
            if (total > 604800L) return 604800;
            return (int)total;
        }
        return duration;
    }
    int capacity=4;
    bool quickRoom, blitz;
    TextMeshProUGUI blitzLabel;
    double blitzEnd;
    int lastSecond;
    void UpdateBlitz()
    {
        if(!blitz || !blitzLabel || Game==null || Game.Finished || expired)return;
        int seconds=Mathf.Clamp(Mathf.CeilToInt((float)(blitzEnd-Time.realtimeSinceStartupAsDouble)),0,ruleBlitzSeconds);
        if(seconds!=lastSecond){
            lastSecond=seconds;
            blitzLabel.text="BLITZ   "+(seconds/60)+":"+(seconds%60).ToString("00");
            blitzLabel.color=seconds<=10 ? new Color32(255,112,88,255) : Gold;
        }
        if(seconds==0 && !Session.Busy && Time.unscaledTime>=checkExpiry){
            checkExpiry=Time.unscaledTime+2;
            Session.Request();
        }
    }
    float checkExpiry;
    TextMeshProUGUI queueStatus;
    int queueSecond=-1;
    bool stoppingQueue;

    void QueueBanner(float x,float y)
    {
        Box("Queue banner",x,y,714,86,Velvet);
        queueStatus=Label("",x-110,y,470,24,Mint,true);
        queueStatus.enableAutoSizing=true;
        queueStatus.fontSizeMin=15;
        queueSecond=-1;
        UpdateQueueStatus();
        HomeButton(stoppingQueue?"Stopping...":"Stop Queue",x+242,y,202,Gold,Dark,LeaveQueue);
    }

    void UpdateQueueStatus()
    {
        if(!queueStatus || Session?.Queued!=true || queueSecond==Session.QueueSeconds)return;
        queueSecond=Session.QueueSeconds;
        string mode=matchRule=="teams"?"2v2 Blitz":blitz?"Blitz":"Quick Match";
        string status=Session.Recovering?"Reconnecting":"Queued";
        queueStatus.text=status+"  /  "+mode+"  /  "+seated+" of "+capacity+"  /  "+
            (queueSecond/60).ToString("00")+":"+(queueSecond%60).ToString("00");
    }

    void TableRequestFailed(string message)
    {
        if(waiting && quickRoom && !Session.Expired){
            if(!Session.Queued && string.IsNullOrEmpty(Session.Id)){QueueClosed();return;}
            if(Session.Queued){
                queueSecond=-1;
                UpdateQueueStatus();
                if(!Session.Recovering)Notify(message);
                return;
            }
        }
        error=message;
        Draw();
    }

    void QueueClosed()
    {
        roomId=null;Game=null;
        knockedSeat=-1;
        waitingKnownNames.Clear();waitingPrevSeated=0;
        quickRoom=waiting=multiplayer=stoppingQueue=false;
        rooms=!home;openDropdown=-1;
        activeModeTip=null;
        CloseChat();
        Draw();
    }

    async void LeaveQueue()
    {
        var source=Session;
        if(source?.Queued!=true || stoppingQueue)return;
        stoppingQueue=true;
        Draw();
        while(this && Session==source && source.Busy && source.Queued)await System.Threading.Tasks.Task.Yield();
        if(!this || Session!=source || !source.Queued)return;
        bool left=await source.CancelQuick();
        if(!this || Session!=source)return;
        stoppingQueue=false;
        if(left){QueueClosed();return;}
        // The final seat may have filled before cancellation reached the server.
        source.Refresh();
        Draw();
    }

    async void LeavePrivateRoom()
    {
        var source=Session;
        if(source.Busy)return;
        bool left=await source.LeaveRoom();
        if(!this || Session!=source)return;
        if(!left){source.Refresh();return;}
        roomId=null;Game=null;
        knockedSeat=-1;
        waitingKnownNames.Clear();waitingPrevSeated=0;
        quickRoom=waiting=multiplayer=false;
        rooms=true;openDropdown=-1;Draw();
    }

    TextMeshProUGUI DropdownField(int id,string label,string value,float y,bool enabled=true)
    {
        bool open=openDropdown==id;
        var lbl=Label(label,-265,y,220,22,Mint,true);
        lbl.alignment=TextAlignmentOptions.MidlineLeft;
        lbl.enableAutoSizing=true;
        lbl.fontSizeMin=15;
        Box("Drop rim "+id,120,y,516,64,open?Gold:new Color32(28,88,92,255));
        var box=Box("Drop box "+id,120,y,510,58,Velvet);
        if(enabled) Click(box,()=>{openDropdown=openDropdown==id?-1:id;Draw();});
        var val=Label(value,98,y,436,23,Paper,true);
        val.alignment=TextAlignmentOptions.MidlineLeft;
        val.enableAutoSizing=true;
        val.fontSizeMin=14;
        Label(open?"^":"v",346,y,44,22,open?Gold:Mint,true);
        return val;
    }

    void DropdownMenu(float anchorY,string[] items,int selectedIdx,System.Action<int> onPick)
    {
        Click(Box("Dropdown dismiss",0,0,880,762,Color.clear),()=>{openDropdown=-1;Draw();});
        const float rowH=54f, pad=4f;
        float menuH=items.Length*rowH+pad*2f;
        float topY=anchorY-33f;
        if(topY-menuH<-366f) topY=-366f+menuH;
        float cy=topY-menuH*.5f;
        Box("Dropdown border",120,cy,516,menuH+6,Gold);
        Box("Dropdown bg",120,cy,510,menuH,Dark);
        for(int i=0;i<items.Length;i++)
        {
            int idx=i;
            bool sel=i==selectedIdx;
            float ry=topY-pad-rowH*.5f-i*rowH;
            var row=Box("Dropdown item "+i,120,ry,502,rowH-4,sel?Gold:Velvet);
            Click(row,()=>{openDropdown=-1;onPick(idx);Draw();});
            var lbl=Label(items[i],120,ry,470,22,sel?Dark:Paper,sel);
            lbl.alignment=TextAlignmentOptions.MidlineLeft;
            lbl.enableAutoSizing=true;
            lbl.fontSizeMin=14;
        }
    }

    void Rooms()
    {
        Box("Lobby trim",0,0,888,770,Brass);
        Box("Lobby",0,0,880,762,Dark);
        Label(Application.productName,0,338,500,22,Gold,true);
        HomeButton("< Back",-346,330,152,Velvet,Paper,GoHome);
        if(waiting && !browsingLobby){
            ChatButton(325,330);
            Label(quickRoom?"Quick Match":"Private room",0,270,820,44,Paper,true);
            string ruleText=matchRule=="teams"?"2v2 Teams":matchRule=="cutthroat"?"Cut-Throat":"First to "+ruleTargetWins;
            Label(seated+" of "+capacity+" seated   /   "+(capacity==4?"Block":"Draw")+"   /   "+ruleText+(blitz?"   /   Blitz "+FormatDuration(ruleBlitzSeconds):""),0,209,810,23,Mint);
            for(int i=0;i<capacity;i++){
                float x=(i-(capacity-1)*.5f)*195;
                var seatBox=Box("Seat "+i,x,80,176,182,new Color32(19,65,69,255));
                if(i<seated){
                    Box("Player "+i,x,102,48,96,Color.white,art.Back(matchRule=="teams"?0:themes[i]));
                    TableLine(matchRule=="teams" && i==2 ? Names[i]+" (Partner)" : Names[i],x,21,169,22,10,matchRule=="teams" && i==2 ? Gold : Paper,true);
                } else {
                    if(!quickRoom) Click(seatBox,OpenFriends);
                    Label("+",x,102,154,48,quickRoom?Mint:Gold,true);
                    Label(quickRoom?"Waiting":"Tap to invite",x,21,169,quickRoom?22:19,Mint,true);
                }
            }
            if(quickRoom){
                Label("Starts automatically with four people. No bots.",0,-96,810,26,Paper);
                Label(blitz?"BLITZ   /   "+FormatDuration(ruleBlitzSeconds)+" per turn":FormatDuration(ruleQuickSeconds)+" per turn",0,-145,810,22,Mint);
                QueueBanner(0,-236);
                HomeButton("Browse while waiting",0,-331,370,Velvet,Paper,GoHome);
                MaybeShowModeTip();
                return;
            }
            Label(roomId,0,-64,815,24,Mint);
            HomeButton("Copy room code",-148,-135,256,Gold,Dark,()=>{GUIUtility.systemCopyBuffer=roomId;roomHint="Room code copied";Draw();});
            HomeButton("Invite friends",148,-135,256,Gold,Dark,OpenFriends);
            Label(roomHint??(host?"Start once every seat is filled.":"Waiting for the host."),0,-201,814,22,Mint);
            if(host && seated==capacity){
                ActionButton("Leave room",-143,-281,LeavePrivateRoom);
                ActionButton("Start match",143,-281,()=>Session.Request("start"));
            } else {
                HomeButton("Leave room",-143,-281,235,Velvet,Paper,LeavePrivateRoom);
                HomeButton("Lobby / Local",143,-281,235,Gold,Dark,()=>{browsingLobby=true;openDropdown=-1;Draw();});
            }
            MaybeShowModeTip();
            return;
        }
        bool signedIn=Session.SignedIn;
        bool isCutthroat=matchRule=="cutthroat";
        bool isTeams=matchRule=="teams";
        if(isTeams && lobbyMode==1) lobbyMode=0;
        if(!signedIn && lobbyMode>2) lobbyMode=2;
        lobbySeats=isTeams ? 4 : Mathf.Clamp(lobbySeats,2,4);
        const string livePrompt="Create a free account to play Quick Match, Blitz, and with friends.";

        Label("Game lobby",0,274,520,42,Paper,true);

        DropdownField(0,"Game mode",isTeams?"Teams — 2v2 Blitz (1 min)":isCutthroat?"Cut-Throat":"First to "+ruleTargetWins,178);
        Label(isTeams
            ?"2v2 partners across the table  /  First team to "+ruleTargetWins+" wins"
            :isCutthroat
            ?"Ends at "+ruleTargetWins+" wins or once everyone breaks out"
            :"First player to "+ruleTargetWins+" wins  /  0 wins = Six-Love",0,130,780,18,Mint);

        string modeValue=isTeams
            ?(lobbyMode==0?(signedIn?"Quick Match (2v2 Blitz)":"Quick Match (Account)")
                :lobbyMode==2?"Local Game — 2v2 Bots"
                :lobbyMode==3?"Private Room (2v2 Blitz)"
                :"Join by Room Code")
            :(lobbyMode==0?(signedIn?"Quick Match":"Quick Match (Account)")
                :lobbyMode==1?(signedIn?"Blitz":"Blitz (Account)")
                :lobbyMode==2?"Local Game (vs Bots)"
                :lobbyMode==3?"Private Room"
                :"Join by Room Code");
        DropdownField(1,"Match type",modeValue,76);

        if(lobbyMode==4)
        {
            var codeInput=AccountField("Room code",enteredRoomCode,-52);
            codeInput.characterLimit=24;
            codeInput.onValueChanged.AddListener(value=>enteredRoomCode=value);
            HomeButton("Paste",368,-52,110,new Color32(21,74,76,255),Paper,()=>{
                enteredRoomCode=(GUIUtility.systemCopyBuffer??"").Trim();
                roomHint=null;
                Draw();
            });
        }
        else if(isTeams)
        {
            Box("Lobby info pill",0,-8,750,52,new Color32(16,56,60,255));
            var info=Label("2v2 Teams  /  60s Blitz  /  Shuffled tile colors",0,-8,720,21,Mint,true);
            info.enableAutoSizing=true;
            info.fontSizeMin=14;
        }
        else if(lobbyMode==2 || lobbyMode==3)
        {
            string seatsText=lobbySeats==2?"2 Players (14 in stock)"
                :lobbySeats==3?"3 Players (7 in stock)"
                :"4 Players (Block)";
            DropdownField(2,"Players",seatsText,-8);
        }
        else if(lobbyMode==0 || lobbyMode==1)
        {
            Box("Lobby info pill",0,-8,750,52,new Color32(16,56,60,255));
            var info=Label("4 Players  /  "+FormatDuration(lobbyMode==1?ruleBlitzSeconds:ruleQuickSeconds)+" per turn  /  No bots",0,-8,720,21,Mint,true);
            info.enableAutoSizing=true;
            info.fontSizeMin=14;
        }

        bool showCustom=!isTeams && lobbyMode==3 && customTimer;
        TextMeshProUGUI timerDropVal=null;
        if(!isTeams && lobbyMode==3)
        {
            string timerVal=customTimer
                ?"Custom ("+FormatDuration(EffectivePrivateTimer())+")"
                :(duration==ruleBlitzSeconds?"Blitz "+FormatDuration(duration):FormatDuration(duration));
            timerDropVal=DropdownField(3,"Turn timer",timerVal,-92);
        }

        if(showCustom)
        {
            var cLbl=Label("Custom",-265,-150,220,22,Mint,true);
            cLbl.alignment=TextAlignmentOptions.MidlineLeft;
            cLbl.enableAutoSizing=true;
            cLbl.fontSizeMin=15;

            var inputBox=Box("Custom time field",-33,-150,210,50,Paper);
            inputBox.raycastTarget=true;
            var viewport=Node("Text area",0,0,182,44);
            viewport.SetParent(inputBox.rectTransform,false);
            viewport.anchorMin=Vector2.zero;
            viewport.anchorMax=Vector2.one;
            viewport.offsetMin=new Vector2(14,3);
            viewport.offsetMax=new Vector2(-14,-3);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var inputText=Label("",0,0,180,24,Dark,true);
            inputText.rectTransform.SetParent(viewport,false);
            inputText.rectTransform.anchorMin=Vector2.zero;
            inputText.rectTransform.anchorMax=Vector2.one;
            inputText.rectTransform.offsetMin=inputText.rectTransform.offsetMax=Vector2.zero;
            inputText.alignment=TextAlignmentOptions.MidlineLeft;
            inputText.richText=false;
            inputText.textWrappingMode=TextWrappingModes.NoWrap;
            var customInput=inputBox.gameObject.AddComponent<TMP_InputField>();
            customInput.targetGraphic=inputBox;
            customInput.textViewport=viewport;
            customInput.textComponent=inputText;
            customInput.fontAsset=inputText.font;
            customInput.richText=false;
            customInput.shouldHideMobileInput=true;
            customInput.contentType=TMP_InputField.ContentType.IntegerNumber;
            customInput.characterLimit=4;
            customInput.text=customTimeText;

            string unitText=customTimeUnit==0?"min":customTimeUnit==1?"hours":"days";
            Box("Unit rim",160,-150,164,54,new Color32(28,88,92,255));
            var unitBtn=Box("Unit btn",160,-150,160,50,Velvet);
            Click(unitBtn,()=>{customTimeUnit=(customTimeUnit+1)%3;Draw();});
            Label(unitText,160,-150,148,22,Paper,true);

            var previewLbl=Label(FormatDuration(EffectivePrivateTimer()),313,-150,130,20,Gold,true);
            previewLbl.alignment=TextAlignmentOptions.MidlineRight;
            previewLbl.enableAutoSizing=true;
            previewLbl.fontSizeMin=13;

            customInput.onValueChanged.AddListener(value=>{
                customTimeText=value;
                string formatted=FormatDuration(EffectivePrivateTimer());
                previewLbl.text=formatted;
                if(timerDropVal) timerDropVal.text="Custom ("+formatted+")";
            });
        }

        float ctaY=showCustom?-216f:-188f;
        float utilY=showCustom?-284f:-270f;
        float hintY=showCustom?-342f:-336f;

        if(lobbyMode==0)
            HomeButton(isTeams?"Find 2v2 Blitz Match":"Find Quick Match",0,ctaY,380,Gold,Dark,()=>{
                if(!signedIn){OpenCreateAccount(livePrompt);return;}
                browsingLobby=false;
                Session.Request("quick",seconds:isTeams?ruleBlitzSeconds:ruleQuickSeconds,seats:4,matchRule:matchRule);
            });
        else if(lobbyMode==1)
            HomeButton("Start Blitz",0,ctaY,380,Gold,Dark,()=>{
                if(!signedIn){OpenCreateAccount(livePrompt);return;}
                browsingLobby=false;
                Session.Request("quick",seconds:ruleBlitzSeconds,seats:4,matchRule:matchRule);
            });
        else if(lobbyMode==2)
            HomeButton(isTeams?"Start Local 2v2 Game":"Start Local Game",0,ctaY,380,Gold,Dark,()=>{
                browsingLobby=false;
                Session.Request("new",seconds:isTeams?ruleBlitzSeconds:ruleQuickSeconds,seats:isTeams?4:lobbySeats,matchRule:matchRule);
            });
        else if(lobbyMode==3)
            HomeButton(isTeams?"Create 2v2 Private Room":"Create Private Room",0,ctaY,380,Gold,Dark,()=>{
                browsingLobby=false;
                Session.Request("host",seconds:isTeams?ruleBlitzSeconds:EffectivePrivateTimer(),seats:isTeams?4:lobbySeats,matchRule:matchRule);
            });
        else
            HomeButton("Join Room",0,ctaY,380,Gold,Dark,()=>{
                string id=(enteredRoomCode??"").Trim();
                if(string.IsNullOrEmpty(id)) id=(GUIUtility.systemCopyBuffer??"").Trim();
                if(!System.Text.RegularExpressions.Regex.IsMatch(id,"^[0-9a-fA-F]{24}$")){
                    roomHint="Enter or paste a valid 24-character room code.";
                    Draw();
                    return;
                }
                enteredRoomCode=id;
                roomHint=null;
                browsingLobby=false;
                Session.Request("join",room:id.ToLowerInvariant());
            });

        if(signedIn)
        {
            HomeButton("My tables",-130,utilY,220,Velvet,Paper,OpenInbox);
            HomeButton("Friends",130,utilY,220,Velvet,Paper,OpenFriends);
        }
        else
        {
            HomeButton("Create account",-130,utilY,220,Gold,Dark,()=>OpenCreateAccount(livePrompt));
            HomeButton("Friends",130,utilY,220,Velvet,Paper,OpenFriends);
        }

        Label(roomHint??(expired?"Previous turn expired":lobbyMode==2?"Local Game  /  Play against bots anytime":"Choose your options above and tap Start."),0,hintY,810,20,roomHint!=null?Gold:Mint);

        if(openDropdown==0)
            DropdownMenu(178,new[]{"Cut-Throat (All Breakout)","First to "+ruleTargetWins,"Teams — 2v2 Blitz (1 min)"},isCutthroat?0:isTeams?2:1,i=>{
                matchRule=i==0?"cutthroat":i==2?"teams":"first_to_6";
                if(matchRule=="teams"){
                    lobbySeats=4;
                    customTimer=false;
                    if(lobbyMode==1) lobbyMode=0;
                }
            });
        else if(openDropdown==1)
        {
            if(isTeams)
            {
                if(signedIn)
                    DropdownMenu(76,new[]{"Quick Match (2v2 Blitz)","Local Game — 2v2 Bots","Private Room (2v2 Blitz)","Join by Room Code"},lobbyMode==0?0:lobbyMode==2?1:lobbyMode==3?2:3,i=>{lobbyMode=i==0?0:i==1?2:i==2?3:4;roomHint=null;});
                else
                    DropdownMenu(76,new[]{"Local Game — 2v2 Bots","Quick Match (Account)"},lobbyMode==2?0:1,i=>{lobbyMode=i==0?2:0;roomHint=null;});
            }
            else if(signedIn)
                DropdownMenu(76,new[]{"Quick Match","Blitz","Local Game (vs Bots)","Private Room","Join by Room Code"},lobbyMode,i=>{lobbyMode=i;roomHint=null;});
            else
                DropdownMenu(76,new[]{"Local Game (vs Bots)","Quick Match (Account)","Blitz (Account)"},lobbyMode==2?0:lobbyMode==0?1:2,i=>{lobbyMode=i==0?2:i==1?0:1;roomHint=null;});
        }
        else if(openDropdown==2 && !isTeams && (lobbyMode==2 || lobbyMode==3))
            DropdownMenu(-8,new[]{"2 Players (14 in stock)","3 Players (7 in stock)","4 Players (Block)"},lobbySeats-2,i=>{lobbySeats=i+2;});
        else if(openDropdown==3 && !isTeams && lobbyMode==3)
        {
            var timerLabels=new string[rulePrivateTimers.Length+1];
            int timerIdx=customTimer?rulePrivateTimers.Length:System.Array.IndexOf(rulePrivateTimers,duration);
            if(timerIdx<0) timerIdx=0;
            for(int i=0;i<rulePrivateTimers.Length;i++)
            {
                int sec=rulePrivateTimers[i];
                timerLabels[i]=sec==ruleBlitzSeconds?"Blitz "+FormatDuration(sec):FormatDuration(sec);
            }
            timerLabels[rulePrivateTimers.Length]="Custom time...";
            DropdownMenu(-92,timerLabels,timerIdx,i=>{
                if(i<rulePrivateTimers.Length)
                {
                    customTimer=false;
                    duration=rulePrivateTimers[i];
                }
                else
                {
                    customTimer=true;
                    if(!int.TryParse((customTimeText??"").Trim(),out int curVal) || curVal<=0)
                    {
                        if(duration>=86400 && duration%86400==0){customTimeUnit=2;customTimeText=(duration/86400).ToString();}
                        else if(duration>=3600 && duration%3600==0){customTimeUnit=1;customTimeText=(duration/3600).ToString();}
                        else{customTimeUnit=0;customTimeText=Mathf.Max(1,duration/60).ToString();}
                    }
                }
            });
        }
    }

    void ApplyServer(Newtonsoft.Json.Linq.JObject state)
    {
        bool wasQueued=waiting && quickRoom;
        bool sameTurn=roomId==(string)state["_id"] && Session.Revision==(int)state["__v"];
        int previousCount=Game?.Board.Count??0;
        bool playing = !sameTurn && Game!=null && !Game.Finished && roomId==(string)state["_id"];
        bool changed=roomId!=(string)state["_id"] || waiting && (string)state["status"]!="waiting";
        roomId=(string)state["_id"];
        multiplayer=!(bool)state["practice"];
        waiting=(string)state["status"]=="waiting";
        expired=(string)state["status"]=="expired";
        inProgress=(string)state["status"]=="in_progress";
        quickRoom=(bool?)state["quick"]??false;
        if(wasQueued && !waiting){
            stoppingQueue=false;
            home=rooms=profileOpen=deleteOpen=blockedOpen=statsOpen=false;
            friendsOpen=addingFriend=helpOpen=inboxOpen=dailyPopup=false;
            inboxRequest++;
            showroom=wordShop=placementShop=clothesShop=rubyShop=checkout=finishing=false;
            editing=previewTheme=confirm=confirmPlacement=openDropdown=-1;
            activeModeTip=null;
            CloseChat();
            if(inProgress)Notify("Match found!");
        }
        if (state["matchRule"]!=null)
        {
            string rawRule=(string)state["matchRule"];
            matchRule=rawRule=="teams"?"teams":rawRule=="cutthroat"?"cutthroat":"first_to_6";
        }
        if (changed) {
            knockedSeat=-1;
            rooms=false;openDropdown=-1;roomHint=null;
            if (waiting && !quickRoom && pendingInviteCodes.Count>0) {
                var codes=pendingInviteCodes.ToArray();
                pendingInviteCodes.Clear();
                inviteAfterHost=false;
                friendsOpen=false;
                roomHint="Inviting "+codes.Length+(codes.Length==1?" friend...":" friends...");
                InvitePendingFriends(codes,roomId);
            } else {
                pendingInviteCodes.Clear();
                friendsOpen=inviteAfterHost && waiting;
                inviteAfterHost=false;
                if(friendsOpen){friendNote=null;nextFriends=0;}
            }
        }
        var players=(Newtonsoft.Json.Linq.JArray)state["players"];
        int local=(int?)state["viewerIndex"]??0;
        seated=players.Count;
        capacity=(int?)state["maxPlayers"]??4;
        blitz=(int?)state["turnSeconds"]==ruleBlitzSeconds;
        if(blitz && state["turnDeadline"]?.Type==Newtonsoft.Json.Linq.JTokenType.Date){
            var end=state["turnDeadline"].ToObject<System.DateTime>().ToUniversalTime();
            var now=System.DateTimeOffset.FromUnixTimeMilliseconds((long?)state["serverNow"]??System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            blitzEnd=Time.realtimeSinceStartupAsDouble+(end-now.UtcDateTime).TotalSeconds;
        }
        host=local==0;
        for(int i=0;i<seated;i++){
            string name=(string)players[(local+i)%seated]["displayName"]??"Player";
            Names[i]=i==0?"You":name.Replace("<","");
            seatLooks[i]=multiplayer?players[(local+i)%seated]["character"]?.ToObject<int[]>():null;
            if(multiplayer){
                themes[i]=Mathf.Clamp((int?)players[(local+i)%seated]["theme"]??0,0,DominoArt.Titles.Length-1);
                seatWords[i]=ValidStyle((int?)players[(local+i)%seated]["word"]??0,WordNames.Length);
                seatEffects[i]=ValidStyle((int?)players[(local+i)%seated]["effect"]??0,FxNames.Length);
                seatPlacements[i]=ValidStyle((int?)players[(local+i)%seated]["placement"]??0,PlacementNames.Length);
            }
        }
        if (waiting) {
            if (!changed && waitingPrevSeated>0) {
                for (int i=1;i<seated;i++) {
                    string joinedName=Names[i];
                    if (!waitingKnownNames.Contains(joinedName)) {
                        ShowToast(joinedName+" joined the lobby",false);
                        PlaySfx(DominoSfxKind.Turn);
                        roomHint=joinedName+" joined the lobby!";
                    }
                }
                if (waitingPrevSeated<capacity && seated>=capacity) {
                    ShowToast("Lobby is ready to start!",true);
                    PlaySfx(DominoSfxKind.Win);
                    roomHint=host?"All players joined — Lobby is ready to start!":"Lobby is full — Waiting for host to start.";
                }
            }
            waitingKnownNames.Clear();
            for (int i=1;i<seated;i++) waitingKnownNames.Add(Names[i]);
            waitingPrevSeated=seated;
        } else {
            waitingKnownNames.Clear();
            waitingPrevSeated=0;
        }
        error=null;
        string myUserId = (players != null && local >= 0 && local < players.Count) ? (string)players[local]["userId"] : null;
        NudgeView incomingNudge = multiplayer ? NudgeView.FromToken(state["nudge"]) : null;
        if (roomId != lastNudgeGameId)
        {
            lastNudgeGameId = roomId;
            lastNudgeSeq = incomingNudge?.seq ?? 0;
        }
        else if (incomingNudge != null && incomingNudge.seq > lastNudgeSeq)
        {
            lastNudgeSeq = incomingNudge.seq;
            string fromName = string.IsNullOrWhiteSpace(incomingNudge.fromName) ? "Someone" : incomingNudge.fromName;
            string targetName = string.IsNullOrWhiteSpace(incomingNudge.targetName) ? "a player" : incomingNudge.targetName;
            if (!string.IsNullOrEmpty(myUserId) && incomingNudge.targetUserId == myUserId)
            {
                ShowToast("Nudge from " + fromName + " — your turn!", false, true);
                PlaySfx(DominoSfxKind.Pass);
            }
            else if (!string.IsNullOrEmpty(myUserId) && incomingNudge.fromUserId != myUserId)
                ShowToast(fromName + " nudged " + targetName, false);
            else
                ShowToast("Nudged " + targetName + "!", false);
        }
        currentNudge = (multiplayer && inProgress) ? incomingNudge : null;
        if (currentNudge != null && currentNudge.alreadyNudged) nudging = false;
        nudgeCooldownEnd = (currentNudge != null && !currentNudge.canNudge && !currentNudge.alreadyNudged && currentNudge.retryAfter > 0)
            ? Time.realtimeSinceStartupAsDouble + currentNudge.retryAfter
            : 0;
        lastNudgeCountdown = -1;
        if(!sameTurn && multiplayer)CheckMoves(state,changed || Session.Revision<0);
        if(wasQueued && waiting && quickRoom && home){
            // Do not tear down the active shop, keyboard or preview on a seat update.
            queueSecond=-1;
            UpdateQueueStatus();
            return;
        }
        if(waiting || expired){Game=null;knockedSeat=-1;currentNudge=null;nudgeCooldownEnd=0;nudging=false;Draw();return;}
        deadline=state["turnDeadline"]==null?"":state["turnDeadline"].ToObject<System.DateTime>().ToLocalTime().ToString("MMM d HH:mm");
        if(sameTurn && Game!=null) { if(!finishing) Draw();return; }
        var previousMatch=Game;
        Game = new CutthroatMatch(state);
        roundPaid=(int?)state["lastReward"];
        winPaid=(int?)state["lastBonus"];
        if (changed || !walletReady || Game.Finished) Wallet();
        error = null;
        selected = null;
        recent = "";
        var last = state["lastMove"];
        int lastSeat = -1;
        bool lastPlacedTile = false;
        if (last!=null && (int)last["roundNumber"]==Game.Round)
        {
            var t = last["tile"] as Newtonsoft.Json.Linq.JObject;
            lastSeat = ((int)last["turnIndex"]+seated-local)%seated;
            bool knocked = last["drawn"]==null && t?["left"]==null;
            lastPlacedTile = !knocked && last["drawn"]==null && t?["left"]!=null;
            recent = Names[lastSeat] + (last["drawn"]!=null ? " drew "+last["drawn"] : knocked ? " knocked" :
                " played "+t["left"]+" : "+t["right"]);
            if (knocked)
            {
                knockedSeat = lastSeat;
                knockedUntil = Time.unscaledTime + 2.8f;
                if (playing && !HasRecap && !rooms && lastSeat != 0) PlaySfx(DominoSfxKind.Pass);
            }
            else knockedSeat = -1;
        }
        else knockedSeat = -1;
        nextMove = Time.unscaledTime + (Game.IsTeams && lastSeat == 2 && lastPlacedTile ? 1.25f : .65f);
        // Empty stock may append one or more automatic passes after the draw.
        if(playing && !changed && Session.Revision>=0 && previousMatch.Stock>Game.Stock && !home && !rooms &&
           !HasRecap && !gameSettings && !helpOpen && !friendsOpen && !inboxOpen && !finishing)
            PrepareStockDraw(previousMatch,previousMatch.Turn,previousMatch.Stock-Game.Stock);
        // Keep incoming moves during a shop preview. Its completion redraws the current game.
        if(finishing && (showroom || placementShop)) return;
        if (playing && !HasRecap && !rooms && last!=null && editing<0 && !showroom && !placementShop && !clothesShop && !rubyShop) FinishOrDraw((string)last["side"]=="left",Game.Board.Count==previousCount+1 && last["tile"]?["left"]!=null);
        else Draw();
    }

    bool confirmOfflineEnd;

    void EndOfflineGame()
    {
        if(Session!=null || !confirmOfflineEnd)return;
        confirmOfflineEnd=false;
        Game=lastLocalDeal=lastLocalBlock=null;
        selected=null;
        knockedSeat=-1;
        recent="";
        Draw();
    }

    void OfflineMenu()
    {
        Box("Offline menu",0,0,690,290,Dark);
        Label(confirmOfflineEnd?"End this offline game?":"Offline game ended",0,70,640,36,Gold,true);
        if(confirmOfflineEnd){
            Label("Your progress in this match will be lost.",0,10,640,23,Paper);
            ActionButton("Keep playing",-135,-75,()=>{confirmOfflineEnd=false;Draw();});
            HomeButton("End game",135,-75,235,Velvet,Paper,EndOfflineGame);
        }else{
            ActionButton("New game",gameEndpoint==null?0:-135,-65,Offline);
            if(gameEndpoint!=null)ActionButton("Sign in",135,-65,BeginAccount);
        }
    }

    void Offline()
    {
        CloseCheckout();
        Session?.Dispose();
        Session=null;
        character=null;
        ResetStyles();
        unlocked=new[]{0,1,2,3,4};
        for (int i=0;i<4;i++) themes[i]=i;
        LoadThemes();
        loading=walletReady=false;
        walletVersion++;
        error=null;
        selected=null;
        recent="";
        knockedSeat=-1;
        inProgress=nudging=browsingLobby=false;
        currentNudge=null;nudgeCooldownEnd=0;lastNudgeCountdown=-1;lastNudgeGameId=null;lastNudgeSeq=0;
        home=rooms=multiplayer=waiting=expired=showroom=placementShop=clothesShop=rubyShop=false;
        selectedFriends.Clear();pendingInviteCodes.Clear();
        waitingKnownNames.Clear();waitingPrevSeated=0;
        confirm=confirmPlacement=openDropdown=-1;
        activeModeTip=null;
        LoadBotNames();
        for (int i=0;i<3;i++) Names[i+1]=botNames[i];
        matchAdSeq++;
        Game=new CutthroatMatch(targetWins: ruleTargetWins, matchRule: matchRule);
        nextMove=Time.unscaledTime+1;
        Draw();
    }

    public void Open(RectTransform parent, string endpoint=null)
    {
        canvas = parent;
        rootCanvas = parent ? parent.GetComponent<Canvas>() : null;
        LoadBotNames();
        for (int i=0;i<3;i++) Names[i+1]=botNames[i];
        // Keep the old testing controls out of keyboard and pointer navigation.
        foreach (var button in canvas.GetComponentsInChildren<Button>())
            if (button.name == "TestButton" || button.name == "TestLeftButton" || button.name == "TestRightButton")
                button.gameObject.SetActive(false);
        art = new DominoArt();
        if (endpoint==null) { Offline(); return; }
#if UNITY_STANDALONE
        Application.runInBackground=true;
#endif
        gameEndpoint=endpoint;
        BeginAccount();
        RestoreAdPrivacy();
    }

    void OnDestroy()
    {
        ClearToast();
        CloseChat();
        CloseCheckout();
        DisposeMatchEndAd();
        Session?.Dispose();
        art?.Dispose();
        if (sfxClips != null)
        {
            for (int i = 0; i < sfxClips.Length; i++)
                if (sfxClips[i]) Destroy(sfxClips[i]);
            sfxClips = null;
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        androidVisibleRect?.Dispose();
        androidVisibleRect = null;
        androidDecorView?.Dispose();
        androidDecorView = null;
#endif
    }

    TMP_InputField ActiveInputField()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (!es) return null;
        var selectedObj = es.currentSelectedGameObject;
        if (!selectedObj) return null;
        if (selectedObj != lastSelectedObj)
        {
            lastSelectedObj = selectedObj;
            lastSelectedField = selectedObj.GetComponent<TMP_InputField>();
            lastSelectedRect = lastSelectedField ? lastSelectedField.GetComponent<RectTransform>() : null;
        }
        return lastSelectedField && lastSelectedField.isFocused ? lastSelectedField : null;
    }

    void ApplyKeyboardOffset(RectTransform container, Vector2 offset)
    {
        if (!container) return;
        container.anchoredPosition = lastSafeArea.center + offset;
        if (container == root && feltRect && root.localScale.x > 0f)
            feltRect.anchoredPosition = -root.anchoredPosition / root.localScale.x;
    }

    float AndroidKeyboardHeight()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (androidDecorView == null)
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var window = activity?.Call<AndroidJavaObject>("getWindow"))
                    androidDecorView = window?.Call<AndroidJavaObject>("getDecorView");
            }
            if (androidDecorView == null) return 0f;
            if (androidVisibleRect == null)
                androidVisibleRect = new AndroidJavaObject("android.graphics.Rect");
            androidDecorView.Call("getWindowVisibleDisplayFrame", androidVisibleRect);
            float kbHeight = Screen.height - androidVisibleRect.Get<int>("bottom");
            return kbHeight > Screen.height * 0.12f ? kbHeight : 0f;
        }
        catch
        {
            return 0f;
        }
#else
        return 0f;
#endif
    }

    void UpdateKeyboardLayout(TMP_InputField field)
    {
        if (!canvas || !root) return;
        bool keyboardOpen = TouchScreenKeyboard.visible ||
            (field && field.touchScreenKeyboard != null && field.touchScreenKeyboard.active);
        Vector2 targetOffset = Vector2.zero;
        if (field && keyboardOpen)
        {
            RectTransform activeContainer = (chatPanel && field.transform.IsChildOf(chatPanel)) ? chatPanel : root;
            if (keyboardTarget && keyboardTarget != activeContainer)
            {
                ApplyKeyboardOffset(keyboardTarget, Vector2.zero);
                keyboardOffset = Vector2.zero;
            }
            keyboardTarget = activeContainer;

            var kbArea = TouchScreenKeyboard.area;
            bool isFloating = kbArea.width > 0f && kbArea.height > 0f && kbArea.width < Screen.width * 0.85f;

            var pixels = rootCanvas ? rootCanvas.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            var full = new Rect(-canvas.rect.size * .5f, canvas.rect.size);

            var fieldRect = (field == lastSelectedField && lastSelectedRect) ? lastSelectedRect : field.GetComponent<RectTransform>();
            fieldRect.GetWorldCorners(fieldCorners);
            float leftX = float.PositiveInfinity, rightX = float.NegativeInfinity;
            float bottomY = float.PositiveInfinity, topY = float.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                Vector3 pt = canvas.InverseTransformPoint(fieldCorners[i]);
                if (pt.x < leftX) leftX = pt.x;
                if (pt.x > rightX) rightX = pt.x;
                if (pt.y < bottomY) bottomY = pt.y;
                if (pt.y > topY) topY = pt.y;
            }

            Vector2 appliedOffset = keyboardTarget.anchoredPosition - lastSafeArea.center;
            float unshiftedLeftX = leftX - appliedOffset.x;
            float unshiftedRightX = rightX - appliedOffset.x;
            float unshiftedBottomY = bottomY - appliedOffset.y;
            float unshiftedTopY = topY - appliedOffset.y;
            float maxLift = Mathf.Max(0f, (lastSafeArea.yMax - 56f) - unshiftedTopY);

            if (isFloating)
            {
                float kbMinX = pixels.width > 0f
                    ? Mathf.Lerp(full.xMin, full.xMax, Mathf.InverseLerp(pixels.xMin, pixels.xMax, kbArea.xMin))
                    : full.xMin;
                float kbMaxX = pixels.width > 0f
                    ? Mathf.Lerp(full.xMin, full.xMax, Mathf.InverseLerp(pixels.xMin, pixels.xMax, kbArea.xMax))
                    : full.xMax;
                float kbMinY = pixels.height > 0f
                    ? Mathf.Lerp(full.yMin, full.yMax, Mathf.InverseLerp(pixels.yMin, pixels.yMax, kbArea.yMin))
                    : full.yMin;
                float kbMaxY = pixels.height > 0f
                    ? Mathf.Lerp(full.yMin, full.yMax, Mathf.InverseLerp(pixels.yMin, pixels.yMax, kbArea.yMax))
                    : full.yMax;

                bool overlapsX = unshiftedRightX > (kbMinX - 20f) && unshiftedLeftX < (kbMaxX + 20f);
                bool overlapsY = unshiftedTopY > (kbMinY - 24f) && unshiftedBottomY < (kbMaxY + 36f);
                if (overlapsX && overlapsY)
                {
                    float offsetX;
                    if ((kbMinX + kbMaxX) * 0.5f <= 0f)
                    {
                        float neededX = (kbMaxX + 24f) - unshiftedLeftX;
                        float maxRight = Mathf.Max(0f, (lastSafeArea.xMax - 20f) - unshiftedRightX);
                        offsetX = Mathf.Clamp(neededX, 0f, maxRight);
                    }
                    else
                    {
                        float neededX = (kbMinX - 24f) - unshiftedRightX;
                        float minLeft = Mathf.Min(0f, (lastSafeArea.xMin + 20f) - unshiftedLeftX);
                        offsetX = Mathf.Clamp(neededX, minLeft, 0f);
                    }

                    float shiftedLeftX = unshiftedLeftX + offsetX;
                    float shiftedRightX = unshiftedRightX + offsetX;
                    bool stillOverlapsX = shiftedRightX > (kbMinX - 20f) && shiftedLeftX < (kbMaxX + 20f);
                    float offsetY = 0f;
                    if (stillOverlapsX)
                    {
                        float neededY = (kbMaxY + 36f) - unshiftedBottomY;
                        offsetY = Mathf.Clamp(neededY, 0f, maxLift);
                    }
                    targetOffset = new Vector2(offsetX, offsetY);
                }
            }
            else
            {
                float keyboardHeight = Mathf.Max(kbArea.height, AndroidKeyboardHeight());
                if (keyboardHeight <= 0f)
                    keyboardHeight = Screen.height * (Screen.width > Screen.height ? 0.60f : 0.42f);

                float keyboardTopY = pixels.height > 0f
                    ? Mathf.Lerp(full.yMin, full.yMax, Mathf.InverseLerp(pixels.yMin, pixels.yMax, pixels.yMin + keyboardHeight))
                    : full.yMin;

                float needed = (keyboardTopY + 36f) - unshiftedBottomY;
                targetOffset = new Vector2(0f, Mathf.Clamp(needed, 0f, maxLift));
            }
        }

        if (!keyboardTarget)
        {
            keyboardOffset = Vector2.zero;
            return;
        }

        float speed = Mathf.Max(800f, canvas.rect.height * 3.5f);
        keyboardOffset = Vector2.MoveTowards(keyboardOffset, targetOffset, speed * Time.unscaledDeltaTime);
        if (Vector2.Distance(keyboardOffset, targetOffset) < 0.5f) keyboardOffset = targetOffset;
        ApplyKeyboardOffset(keyboardTarget, keyboardOffset);
        if (keyboardOffset == Vector2.zero && (!field || !keyboardOpen))
            keyboardTarget = null;
    }

    void Update()
    {
        if (!canvas) return;
        if(Session?.Queued==true && !Session.Expired){
            Session.Tick();
            UpdateQueueStatus();
        }
        if(accountScreen && (registering || verificationAddress!=null) && Input.GetKeyDown(KeyCode.Escape)){BackToLogin();return;}
        if(confirmOfflineEnd && Input.GetKeyDown(KeyCode.Escape)){confirmOfflineEnd=false;Draw();return;}
        if(chatPanel && Input.GetKeyDown(KeyCode.Escape)){CloseChat();return;}
        if(helpOpen && Input.GetKeyDown(KeyCode.Escape)){CloseHelp();return;}
        if(inboxOpen && Input.GetKeyDown(KeyCode.Escape)){CloseInbox();return;}
        if(dailyPopup && Input.GetKeyDown(KeyCode.Escape)){DismissDaily();return;}
        if(profileOpen && Input.GetKeyDown(KeyCode.Escape)){CloseProfile();return;}
        if(gameSettings && Input.GetKeyDown(KeyCode.Escape)){CloseGameSettings();return;}
        if(activeModeTip!=null && Input.GetKeyDown(KeyCode.Escape)){DismissModeTip();return;}
        if(rubyShop && Input.GetKeyDown(KeyCode.Escape)){rubyShop=false;notice=null;Draw();return;}
        TickChat();
#if UNITY_STANDALONE && !UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.Escape)) { if (confirm>=0 || confirmPlacement>=0) { confirm=confirmPlacement=-1;notice=null;Draw(); } else if (clothesShop && checkout) { if(!savingLook) {checkout=false;Draw();} } else if (showroom || placementShop || clothesShop) { if(!finishing && !savingLook) {showroom=placementShop=clothesShop=false;checkout=false;outfitNote=null;confirm=confirmPlacement=-1;Draw();} } else if (editing>=0) Resume(); else Application.Quit(); }
#endif
        if (finishing) return;
        var activeField = ActiveInputField();
        if (activeField == null && !TouchScreenKeyboard.visible)
        {
            var currentSafe = Screen.safeArea;
            if (lastSize != canvas.rect.size)
                Draw();
            else if (currentSafe != lastScreenSafeArea)
            {
                lastScreenSafeArea = currentSafe;
                if (lastSafeArea != SafeCanvasRect()) Draw();
            }
        }
        UpdateKeyboardLayout(activeField);
        if (knockedSeat >= 0 && Time.unscaledTime >= knockedUntil)
        {
            knockedSeat = -1;
            if (!home && !rooms && !waiting && !expired && !accountScreen && !submitting && !HasRecap && error == null && !finishing && !dealing && !dragFace && Game != null && editing < 0 && !showroom && !placementShop && !clothesShop && !rubyShop && !gameSettings && !friendsOpen && !helpOpen && !inboxOpen)
                Draw();
        }
        if(accountScreen || submitting || HasRecap || confirmOfflineEnd || (Session==null && Game==null))return;
        FriendsTick();
        PollPushToken();
        if(home){
            if(!loading && !showroom && !placementShop && !clothesShop && !rubyShop && editing<0 && resetTime>0 && Time.realtimeSinceStartupAsDouble>=resetTime){
                resetTime=0;Wallet();
            }
            return;
        }
        if (error!=null) { if(Session?.Recovering==true) Session.Tick(); return; }
        if (Session!=null)
        {
            if(!Session.Queued)Session.Tick();
            UpdateBlitz();
            UpdateNudgeCountdown();
            if (Session.Live!=wasLive) { wasLive=Session.Live; Draw(); }
            if (Session.Busy || Game==null) return;
        }
        if (dealing || activeModeTip!=null || editing>=0 || showroom || placementShop || clothesShop || rubyShop || multiplayer || rooms) return;
        if (!Game.Finished && Game.Turn != 0 && Time.unscaledTime >= nextMove)
        {
            if (Session!=null) { Session.Request("bot"); return; }
            var t = Game.Pick();
            Play(t, Game.Fits(t,true));
        }
    }

    void UpdateNudgeCountdown()
    {
        if (!nudgeLabel || currentNudge == null || nudging || currentNudge.alreadyNudged || currentNudge.canNudge || nudgeCooldownEnd <= 0)
            return;
        int remaining = Mathf.Max(0, Mathf.CeilToInt((float)(nudgeCooldownEnd - Time.realtimeSinceStartupAsDouble)));
        if (remaining == lastNudgeCountdown) return;
        lastNudgeCountdown = remaining;
        if (remaining > 0)
            nudgeLabel.text = "Nudge (" + remaining + "s)";
        else
        {
            currentNudge.canNudge = true;
            currentNudge.retryAfter = 0;
            nudgeCooldownEnd = 0;
            if (!finishing && !dealing && !dragFace) Draw();
        }
    }

    async void SendNudge()
    {
        if (nudging || Session == null || !multiplayer || !inProgress || Game == null || Game.Finished || Game.Turn == 0 || waiting || expired)
            return;
        nudging = true;
        if (nudgeLabel) nudgeLabel.text = "Nudging...";
        if (nudgeBg) nudgeBg.color = new Color32(28, 66, 71, 255);
        bool ok = false;
        try
        {
            ok = await Session.Nudge();
        }
        finally
        {
            nudging = false;
        }
        if (!this) return;
        if (!ok)
        {
            if (Session != null && Session.LastNudgeRetryAfter > 0)
            {
                if (currentNudge == null) currentNudge = new NudgeView();
                currentNudge.canNudge = false;
                currentNudge.retryAfter = Session.LastNudgeRetryAfter;
                nudgeCooldownEnd = Time.realtimeSinceStartupAsDouble + Session.LastNudgeRetryAfter;
                lastNudgeCountdown = -1;
            }
            string msg = Session?.LastNudgeError;
            if (!string.IsNullOrEmpty(msg)) ShowToast(msg, false);
            if (!finishing && !dealing && !dragFace) Draw();
        }
        else if (nudgeLabel && nudgeLabel.text == "Nudging..." && !finishing && !dealing && !dragFace)
        {
            Draw();
        }
    }

    void Play(Domino tile, bool left)
    {
        if (Session!=null) { Session.Request("play",tile,left); return; }
        int seat = Game.Turn;
        if (!Game.Move(tile,left)) return;
        recent = Names[seat] + (tile == null ? " knocked" : " played " + tile.left + " : " + tile.right);
        if (tile == null)
        {
            knockedSeat = seat;
            knockedUntil = Time.unscaledTime + 2.8f;
            if (seat != 0) PlaySfx(DominoSfxKind.Pass);
        }
        else knockedSeat = -1;
        selected = null;
        nextMove = Time.unscaledTime + (Game.IsTeams && seat == 2 && tile != null ? 1.25f : 1.05f);
        FinishOrDraw(left,tile!=null);
    }

    void Continue()
    {
        if (Game == null || !Game.Finished) return;
        if (Game.MatchOver) { PlayAgain(); return; }
        knockedSeat = -1;
        if (Session != null) { Session.Request("deal", seats: Game.Seats); return; }
        Game.Deal();
        recent = "";
        nextMove = Time.unscaledTime + 1;
        Draw();
    }

    void PlayAgain()
    {
        if (Game == null || !Game.Finished) return;
        knockedSeat = -1;
        string rule = Game.MatchRule ?? matchRule;
        if (Session == null)
        {
            matchAdSeq++;
            Game = new CutthroatMatch(targetWins: ruleTargetWins, matchRule: rule);
            recent = "";
            nextMove = Time.unscaledTime + 1;
            Draw();
            return;
        }
        if (Session.Busy) return;
        if (!multiplayer) Session.Request("new", seconds: rule == "teams" ? ruleBlitzSeconds : ruleQuickSeconds, seats: rule == "teams" ? 4 : Game.Seats, matchRule: rule);
        else if (quickRoom) Session.Request("quick", seconds: (blitz || rule == "teams") ? ruleBlitzSeconds : ruleQuickSeconds, seats: 4, matchRule: rule);
        else Session.Request("host", seconds: rule == "teams" ? ruleBlitzSeconds : EffectivePrivateTimer(), seats: rule == "teams" ? 4 : Game.Seats, matchRule: rule);
    }

    void GoToLobby()
    {
        knockedSeat = -1;
        if (Session == null) { if (gameEndpoint != null) BeginAccount(); return; }
        rooms = true; openDropdown = -1; roomHint = null; Draw();
    }

    RectTransform Node(string id,float x,float y,float width,float height)
    {
        var rt = (RectTransform)new GameObject(id,typeof(RectTransform)).transform;
        rt.SetParent(counter ? counter : root,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.sizeDelta = new Vector2(width,height);
        rt.anchoredPosition = new Vector2(x,y);
        return rt;
    }

    Image Box(string id,float x,float y,float width,float height,Color color,Sprite sprite=null)
    {
        var img = Node(id,x,y,width,height).gameObject.AddComponent<Image>();
        img.sprite = sprite ? sprite : art.Panel;
        if (!sprite) img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    TextMeshProUGUI Label(string text,float x,float y,float width,float size,Color color,bool bold=false)
    {
        var label = Node(text,x,y,width,size*1.6f).gameObject.AddComponent<TextMeshProUGUI>();
        if (!uiFont) uiFont=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        label.font=uiFont ? uiFont : TMP_Settings.defaultFontAsset;
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.color = color;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    TextMeshProUGUI TableLine(string text,float x,float y,float width,float size,float minSize,Color color,bool bold=false)
    {
        var line=Label(text,x,y,width,size,color,bold);
        line.richText=false;
        line.fontSizeMax=size;
        line.fontSizeMin=minSize;
        line.enableAutoSizing=true;
        line.overflowMode=TextOverflowModes.Ellipsis;
        return line;
    }

    void Click(Image img,UnityEngine.Events.UnityAction action)
    {
        img.raycastTarget = true;
        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        button.onClick.AddListener(action);
    }

    void ActionButton(string title,float x,float y,UnityEngine.Events.UnityAction action)
    {
        Click(Box(title,x,y,235,64,Gold),action);
        Label(title,x,y,230,28,Dark,true);
    }

    string Score(int seat) => Game.Wins[seat] + (Game.Wins[seat]==1 ? " win" : " wins");

    void Draw()
    {
        if(dragFace && !movingToDragLayer){ dragFace=null; selected=null; }
        chainFaces.Clear();
        destinations.Clear();
        counter=null;
        nudgeLabel=null;
        nudgeBg=null;
        lastSize = canvas.rect.size;
        if (lastSize.x<=0 || lastSize.y<=0) return;
        queueStatus=null;
        RememberShopScroll();
        if (root) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
        root = (RectTransform)new GameObject("Cutthroat",typeof(RectTransform)).transform;
        root.SetParent(canvas,false);
        lastScreenSafeArea=Screen.safeArea;
        lastSafeArea=SafeCanvasRect();
        root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
        root.anchoredPosition=lastSafeArea.center;
        float scale = Mathf.Min(lastSafeArea.width/920,lastSafeArea.height/820);
        root.localScale = Vector3.one*scale;
        w = lastSafeArea.width/scale;
        h = lastSafeArea.height/scale;
        root.sizeDelta = new Vector2(w,h);
        if (keyboardTarget != chatPanel)
        {
            keyboardOffset = Vector2.zero;
            keyboardTarget = null;
        }
        if (chatPanel)
        {
            chatPanel.localScale=root.localScale;
            chatPanel.anchoredPosition=lastSafeArea.center+(keyboardTarget==chatPanel?keyboardOffset:Vector2.zero);
        }
        if (toast) toast.transform.SetAsLastSibling();
        // Only the background extends under cutouts and system gestures.
        var offset=-root.anchoredPosition/scale;
        var felt = Box("Felt",offset.x,offset.y,lastSize.x/scale,lastSize.y/scale,Color.white,art.Felt);
        felt.raycastTarget = true;
        feltRect = felt.rectTransform;
        if(home || rooms || waiting || expired || error!=null || finishing || accountScreen)gameSettings=false;
        if(home || rooms || waiting || expired || accountScreen || error!=null || HasRecap)dealing=false;
        if(home || accountScreen || HasRecap || error!=null || friendsOpen || helpOpen || inboxOpen || gameSettings || showroom || placementShop || clothesShop || rubyShop || editing>=0)activeModeTip=null;
        bool inLobby = !accountScreen && !HasRecap && !helpOpen && !inboxOpen && error==null && !friendsOpen && !home && (rooms || expired) && !waiting;
        if (inLobby && !wasLobby) { openDropdown = -1; if (Session != null && !Session.SignedIn) lobbyMode = 2; }
        else if (!inLobby) openDropdown = -1;
        wasLobby = inLobby;
        if(accountScreen){character=null;helpOpen=inboxOpen=false;AccountScreen();return;}
        if(HasRecap){DrawRecap();return;}
        if(helpOpen){HelpScreen();return;}
        if(inboxOpen){InboxScreen();return;}
        if (error!=null)
        {
            Label(Session?.Recovering==true ? "Reconnecting to server..." : error,0,65,w-60,30,Paper,true);
            if(Session.Expired) ActionButton("Sign in",-135,-25,SwitchPlayer);
            else ActionButton("Retry",-135,-25,()=>{if(Session.Busy)return;error=null; Game=null; Draw(); Session.Refresh();});
            ActionButton("Play offline",135,-25,Offline);
            return;
        }
        if(friendsOpen){FriendsScreen();return;}
        if(home){
            if(!finishing){
                if(showroom || placementShop || clothesShop || editing>=0 || rubyShop) Merchant(); else HomeScreen();
            }
            return;
        }
        if (rooms || waiting || expired) { Rooms(); return; }
        if(Session==null && (confirmOfflineEnd || Game==null)){OfflineMenu();return;}
        if (Game==null) { Label("Connecting to server...",0,0,w-40,34,Paper,true); return; }
        if (!finishing && (showroom || placementShop || clothesShop || editing>=0 || rubyShop)) { Merchant(); return; }
        if (showroom || placementShop || clothesShop || rubyShop) return;
        bool drawingStock=DrawingStock;
        Image[] stockTiles=drawingStock ? new Image[stockAmount] : null;
        TextMeshProUGUI drawingSeatInfo=null;
        float top = h/2;
        Box("Header",0,top-38,w+60,76,Dark);
        Box("Emblem",50-w/2,top-38,25,50,Color.white,art.Face(2,3,themes[0])).rectTransform.localRotation = Quaternion.Euler(0,0,15);
        if(Session!=null) Click(Box("Home",203-w/2,top-38,242,68,Dark),GoHome);
        else Click(Box("End offline game",203-w/2,top-38,242,68,Dark),()=>{
            if(finishing || dealing || dragFace || gameSettings)return;
            confirmOfflineEnd=true;
            Draw();
        });
        Label(Session==null?"End game":"< BACK",203-w/2,top-26,270,Session==null?22:30,Paper,true);
        blitzLabel=Label(Session==null ? "OFFLINE" : multiplayer ? (Session.Live ? "LIVE" : "SYNC")+"  "+deadline : "PRACTICE",
            203-w/2,top-57,270,18,Mint,true);
        lastSecond=-1;
        UpdateBlitz();
        Box("Trim",0,top-77,w+60,2,Gold);
        if(multiplayer) ChatButton(78,top-38);
        if (Game.IsTeams)
        {
            float hx = multiplayer ? -67 : 24;
            float hw = multiplayer ? 165 : 360;
            var teamHead = Label("2v2 Teams  /  Blitz", hx, top - 25, hw, multiplayer ? 15 : 21, Gold, true);
            teamHead.enableAutoSizing = true;
            teamHead.fontSizeMin = 10;
            var teamSub = Label("Your Team " + Game.Wins[0] + " - " + Game.Wins[1] + " Opponents", hx, top - 52, hw, multiplayer ? 14 : 18, Mint, true);
            teamSub.enableAutoSizing = true;
            teamSub.fontSizeMin = 10;
        }
        else
        {
            string activeRule = Game.MatchRule == "cutthroat" ? "Cut-Throat" : "First to " + Game.TargetWins;
            var headerRule = Label(multiplayer ? "R" + Game.Round + " / " + activeRule : Game.Seats < 4 && !drawingStock ? "R" + Game.Round + " / Stock " + Game.Stock + " / " + activeRule : "Round " + Game.Round + "  /  " + activeRule, multiplayer ? -67 : 24, top - 38, multiplayer ? 140 : 340, multiplayer ? 16 : 22, Mint);
            headerRule.enableAutoSizing = true;
            headerRule.fontSizeMin = 12;
        }
        HomeButton("Settings",w/2-139,top-38,220,Gold,Dark,()=>{
            if(finishing || dragFace)return;
            gameSettings=!gameSettings;
            Draw();
        });
        if(gameSettings){GameSettingsScreen();return;}
        CheckDeal();
        bool showSix = !drawingStock && Game.Finished && Game.MatchOver && Game.SixedSeats.Count > 0 && !finishing;
        bool localSixed = showSix && Game.IsSixed(0);
        float span = Mathf.Min(460,(w-64)/(Game.Seats-1));
        for (int i=1;i<Game.Seats;i++)
        {
            float x = (i-Game.Seats*.5f)*span;
            bool active = !Game.Finished && Game.Turn == i;
            bool isPartner = Game.IsTeams && i == 2;
            int count=Game.Count(i);
            if (isPartner && !active) Box("Partner Rim "+i,x,top-155,span-8,142,Mint);
            Box("Seat "+i,x,top-155,span-14,136,active ? Gold : Dark);
            float textX=x+(multiplayer?25:0);
            float textW=span-(multiplayer?76:26);
            string seatTitle = isPartner
                ? Names[i]+"  (PARTNER)"
                : Game.IsTeams ? Names[i] : Names[i]+"  /  "+DominoArt.Titles[themes[i]];
            TableLine(seatTitle,textX,top-106,textW,22,12,active ? Dark : (isPartner ? Gold : Paper),true);
            bool revealBlocked = !drawingStock && Game.IsBlocked && Game.Hands[i]!=null && Game.Hands[i].Count>0;
            int pipTotal = revealBlocked ? Game.PipTotal(i) : -1;
            string subInfo = pipTotal>=0
                ? Score(i)+"   /   "+pipTotal+(pipTotal==1 ? " pip" : " pips")
                : Score(i)+"   /   "+count+(count==1 ? " tile" : " tiles");
            if(revealBlocked && showSix && Game.IsSixed(i))subInfo="GOT SIX!  /  "+subInfo;
            var seatInfo=TableLine(subInfo,textX,top-132,textW,19,12,active ? Dark : (revealBlocked && Game.Winner==i ? Gold : Mint),revealBlocked && Game.Winner==i);
            if(drawingStock && stockSeat==i)drawingSeatInfo=seatInfo;
            if(multiplayer)Character(seatLooks[i],x-span*.5f+36,top-119,44,true);
            if(dealing)continue;
            int tileCount = revealBlocked ? Game.Hands[i].Count : count;
            float width=Mathf.Min(34,(span-44)/Mathf.Max(7,tileCount)-4);
            for(int j=0;j<tileCount;j++)
            {
                float tileX=x+(j-(tileCount-1)*.5f)*(width+4);
                Sprite tileSprite;
                if (revealBlocked)
                {
                    var rt = Game.Hands[i][j];
                    int rTheme = Game.IsTeams && rt.skin >= 0 && rt.skin < themes.Length ? themes[rt.skin] : themes[i];
                    tileSprite = art.Face(rt.left,rt.right,rTheme);
                }
                else
                {
                    tileSprite = art.Back(Game.IsTeams ? 0 : themes[i]);
                }
                var seatTile=Box("Seat "+i+(revealBlocked ? " face " : " back ")+j,tileX,top-181,width,width*2,Color.white,tileSprite);
                if(drawingStock && stockSeat==i && j>=tileCount-stockAmount)stockTiles[j-(tileCount-stockAmount)]=seatTile;
            }
            if(!revealBlocked && showSix && Game.IsSixed(i))
            {
                float badgeW=Mathf.Min(180,span-36);
                Box("Sixed Rim "+i,x,top-181,badgeW+4,44,localSixed ? SixRedBright : Brass);
                Box("Sixed "+i,x,top-181,badgeW,38,localSixed ? SixRed : Gold);
                var sLabel=Label("GOT SIX!",x,top-181,badgeW-12,22,localSixed ? Paper : Dark,true);
                sLabel.enableAutoSizing=true;
                sLabel.fontSizeMin=13;
            }
            else if(!drawingStock && !Game.Finished && i==knockedSeat && Time.unscaledTime<knockedUntil)
            {
                float badgeW=Mathf.Min(180,span-36);
                Box("Knocked "+i,x,top-181,badgeW,40,Plum);
                var kLabel=Label("KNOCKED!",x,top-181,badgeW-12,22,Gold,true);
                kLabel.enableAutoSizing=true;
                kLabel.fontSizeMin=13;
            }
        }

        bool showBreakout=!drawingStock && Game.Finished && Game.MatchOver && Game.EveryoneBrokeOut && Game.SixedSeats.Count==0 && !finishing;
        float bannerSpace=showSix || showBreakout ? 132f : 0f;
        bool showStock=!dealing && (drawingStock || (!Game.Finished && Game.Stock>0));
        if(!dealing)DrawBoard(36+bannerSpace*.5f,h-556-bannerSpace,showStock ? StockLane : 0);
        var updateStock=showStock ? DrawStockPile(Game.Stock+(drawingStock ? stockAmount : 0)) : null;
        float bottom = -top;
        Box("Rack",0,bottom+108,w+60,216,Dark);
        Box("Rail",0,bottom+216,w+60,3,localSixed ? SixRedBright : Gold);
        float rackTitleW = Mathf.Min(800,w-(localSixed && Session!=null ? 512 : 452));
        string localPipText = !drawingStock && Game.IsBlocked && Game.PipTotal(0)>=0 ? "    /    "+Game.PipTotal(0)+(Game.PipTotal(0)==1 ? " pip" : " pips") : "";
        TableLine((Session?.DisplayName??"YOU")+"    /    "+DominoArt.Titles[themes[0]]+"    /    "+Score(0)+localPipText,0,bottom+197,rackTitleW,22,12,localSixed ? SixRedBright : Gold,true);
        if(localSixed)
        {
            float badgeX = Session!=null ? -w/2+159 : w/2-115;
            float badgeW = Session!=null ? 166 : 190;
            Box("Sixed Rim 0",badgeX,bottom+195,badgeW+4,38,SixRedBright);
            Box("Sixed 0",badgeX,bottom+195,badgeW,32,SixRed);
            var sLabel=Label("YOU GOT SIX!",badgeX,bottom+195,badgeW-10,18,Paper,true);
            sLabel.enableAutoSizing=true;
            sLabel.fontSizeMin=11;
        }
        else if(!drawingStock && !Game.Finished && knockedSeat==0 && Time.unscaledTime<knockedUntil)
        {
            Box("Knocked 0",w/2-115,bottom+195,190,34,Plum);
            var kLabel=Label("YOU KNOCKED!",w/2-115,bottom+195,178,19,Gold,true);
            kLabel.enableAutoSizing=true;
            kLabel.fontSizeMin=12;
        }
        Character(character,-w/2+42,bottom+183,52,true);
        if(dealing){StartCoroutine(DealTiles(span));return;}
        float step=Mathf.Min(94,(w-54)/Mathf.Max(1,Game.Hands[0].Count));
        float unit=Mathf.Min(74,step-6);
        bool hints=Highlights;
        var hand = Game.Hands[0];
        for (int i=0;i<hand.Count;i++)
        {
            Domino t = hand[i];
            bool legal = !drawingStock && !Game.Finished && Game.Turn == 0 && (Game.Fits(t,true) || Game.Fits(t,false));
            float x = (i-(hand.Count-1)*.5f)*step;
            float y = bottom+87+(t==selected ? 10 : legal && hints ? 7 : 0);
            if (t==selected && movingToDragLayer){
                Box("Empty slot",x,y,unit,unit*2,Shade);
                continue;
            }
            if (legal && (hints || t==selected)) Box("Legal move",x,y,Mathf.Min(step-2,unit+12),unit*2+12,t==selected ? Mint : Gold);
            int tileTheme = Game.IsTeams && t.skin >= 0 && t.skin < themes.Length ? themes[t.skin] : themes[0];
            var face = Box("Hand "+t,x,y,unit,unit*2,drawingStock || !hints || legal || Game.Turn!=0 ? Color.white : new Color(.72f,.72f,.72f,1),art.Face(t.left,t.right,tileTheme));
            if(drawingStock && stockSeat==0 && i>=hand.Count-stockAmount)stockTiles[i-(hand.Count-stockAmount)]=face;
            if (legal)
            {
                if(hints) Box("Move marker",x,bottom+7,Mathf.Min(42,unit),7,t==selected ? Mint : Gold);
                BindHand(face,t);
            }
        }

        if(drawingStock){
            StartCoroutine(AnimateStockDraw(stockTiles,drawingSeatInfo,updateStock));
            return;
        }
        float bar = bottom+263;
        if (finishing) return;
        if (Game.Finished)
        {
            if (!capturingPlacement && ShouldPlayBlockReveal())
            {
                MarkBlockRevealed();
                StartCoroutine(PlayBlockReveal());
                return;
            }
            if (showSix)
            {
                var sixedNames = new System.Collections.Generic.List<string>();
                var otherNames = new System.Collections.Generic.List<string>();
                for (int i = 0; i < Game.SixedSeats.Count; i++)
                {
                    int seat = Game.SixedSeats[i];
                    if (seat < 0 || seat >= Game.Seats || seat >= Names.Length) continue;
                    sixedNames.Add(Names[seat]);
                    if (seat != 0) otherNames.Add(Names[seat]);
                }
                if (localSixed || sixedNames.Count > 0)
                {
                    string headline = localSixed
                        ? (otherNames.Count == 0 ? "YOU GOT SIX!" : "YOU & " + string.Join(" & ", otherNames) + " GOT SIX!")
                        : string.Join(" & ", sixedNames) + " GOT SIX!";
                    string subtitle = localSixed ? "0 wins — Six-Love!" : "Six-Love!";
                    float bannerW = Mathf.Min(760, w - 60);
                    float bannerH = 112;
                    float bannerY = bottom+374;
                    Box("SixLove shadow", 0, bannerY - 4, bannerW + 12, bannerH + 12, new Color(0, 0, 0, .5f));
                    Box("SixLove border", 0, bannerY, bannerW + 10, bannerH + 10, localSixed ? SixRedBright : Gold);
                    if (!localSixed) Box("SixLove trim", 0, bannerY, bannerW + 2, bannerH + 2, Oak);
                    Box("SixLove panel", 0, bannerY, localSixed ? bannerW : bannerW - 6, localSixed ? bannerH : bannerH - 6, localSixed ? SixRed : Gold);
                    TableLine(headline,0,bannerY+18,bannerW-36,40,12,localSixed ? Paper : Dark,true);
                    var sixSub = Label(subtitle, 0, bannerY - 26, bannerW - 36, 22, localSixed ? SixRedTint : Oak, true);
                    sixSub.enableAutoSizing = true;
                    sixSub.fontSizeMin = 14;
                }
            }
            else if (showBreakout)
            {
                float bannerW = Mathf.Min(760, w - 60);
                float bannerH = 112;
                float bannerY = bottom+374;
                Box("Breakout shadow", 0, bannerY - 4, bannerW + 12, bannerH + 12, new Color(0, 0, 0, .5f));
                Box("Breakout border", 0, bannerY, bannerW + 10, bannerH + 10, Gold);
                Box("Breakout trim", 0, bannerY, bannerW + 2, bannerH + 2, Mint);
                Box("Breakout panel", 0, bannerY, bannerW - 6, bannerH - 6, Dark);
                var bHead = Label("EVERYONE BROKE OUT!", 0, bannerY + 18, bannerW - 36, 40, Gold, true);
                bHead.enableAutoSizing = true;
                bHead.fontSizeMin = 20;
                var bSub = Label("Match over — No Six-Love!", 0, bannerY - 26, bannerW - 36, 22, Mint, true);
                bSub.enableAutoSizing = true;
                bSub.fontSizeMin = 14;
            }
            string result = Game.Winner<0 ? "Blocked  /  No point" :
                Game.IsTeams
                    ? ((Game.Winner==0 || Game.Winner==2 ? "Your team wins" : "Opponents win")+(Game.MatchOver ? " the match!" : " the round!"))
                    : ((Game.Winner==0 ? "You win" : Names[Game.Winner]+" wins")+(Game.MatchOver ? " the match!" : " the round!"));
            // Keep the full button group outside the winner and phrase column.
            bool twoButtons=Game.MatchOver && (Session!=null || gameEndpoint!=null);
            float buttonsW=twoButtons ? 190+24+156 : 235;
            float rowW=Mathf.Min(1100,w-48);
            float buttonLeft=rowW/2-buttonsW;
            float resW=rowW-buttonsW-28;
            float resX=(resW-rowW)/2;
            TableLine(result,resX,bar+10,resW,32,14,Paper,true);
            if (Game.Winner>=0 && Game.Count(Game.Winner)>0)
                TableLine("Blocked  /  Lowest pip total",resX,bar-24,resW,22,14,Mint);
            else if (Game.Winner>=0)
                TableLine(WinningWord(Game.Winner),resX,bar-24,resW,22,14,Gold,true);
            if (Session!=null)
                Label("+"+((roundPaid??reward)+((Game.Winner==0 || (Game.IsTeams && Game.Winner==2)) ? (winPaid??bonus) : 0))+" Coins",w/2-109,bottom+195,206,22,Gold,true);
            if (Game.MatchOver)
            {
                if (twoButtons)
                {
                    HomeButton("Play again",buttonLeft+95,bar,190,Gold,Dark,()=>ShowMatchEndAdThen(PlayAgain));
                    HomeButton(Session != null ? "Lobby" : "Sign in",rowW/2-78,bar,156,Velvet,Paper,()=>ShowMatchEndAdThen(GoToLobby));
                }
                else
                {
                    HomeButton("Play again",buttonLeft+buttonsW/2,bar,235,Gold,Dark,()=>ShowMatchEndAdThen(PlayAgain));
                }
            }
            else ActionButton("Next round",buttonLeft+buttonsW/2,bar,Continue);
        }
        else if (selected!=null)
        {
            Label(Game.Board.Count==0 ? "Place the tile in the glowing center" :
                destinations.Count==1 ? "Place on the glowing end" : "Choose a glowing end",
                0,bar,w-40,29,Mint,true);
        }
        else if (Game.Turn == 0 && !Game.CanPlay(0))
        {
            Label("No matching tile",-135,bar,360,30,Paper);
            if(Game.Stock>0)ActionButton("Draw",145,bar,RequestStock);
            else ActionButton("Knock",145,bar,()=>{knockedSeat=0;knockedUntil=Time.unscaledTime+2.8f;PlaySfx(DominoSfxKind.Pass);Play(null,false);});
        }
        else
        {
            string hint = Game.Turn == 0 ? (hints?"Your turn  /  Tap or drag a highlighted tile":"Your turn  /  Tap or drag a tile") : Names[Game.Turn]+(multiplayer ? " to play" : " is thinking...");
            bool showNudge = Session != null && multiplayer && inProgress && !Game.Finished && Game.Turn != 0;
            if (showNudge)
            {
                int nudgeRemaining = (!nudging && currentNudge != null && !currentNudge.canNudge && !currentNudge.alreadyNudged && nudgeCooldownEnd > 0)
                    ? Mathf.Max(0, Mathf.CeilToInt((float)(nudgeCooldownEnd - Time.realtimeSinceStartupAsDouble)))
                    : 0;
                bool cooldownExpired = currentNudge != null && !currentNudge.canNudge && !currentNudge.alreadyNudged && nudgeCooldownEnd > 0 && nudgeRemaining <= 0;
                bool nudgeClickable = !nudging && (currentNudge == null || currentNudge.canNudge || cooldownExpired);
                string nudgeText = nudging ? "Nudging..."
                    : currentNudge != null && currentNudge.alreadyNudged ? "Nudged"
                    : !nudgeClickable && nudgeRemaining > 0 ? "Nudge (" + nudgeRemaining + "s)"
                    : "Nudge";
                float hintX = -110;
                float hintW = Mathf.Min(480, w - 320);
                TableLine(hint,hintX,bar+9,hintW,28,16,Paper,true);
                TableLine(recent,hintX,bar-24,hintW,21,13,Mint);
                float nudgeX = Mathf.Min(260, w / 2 - 118);
                nudgeBg = Box("Nudge", nudgeX, bar, 196, 54, nudgeClickable ? Gold : new Color32(28, 66, 71, 255));
                if (nudgeClickable) Click(nudgeBg, SendNudge);
                nudgeLabel = Label(nudgeText, nudgeX, bar, 184, 24, nudgeClickable ? Dark : Mint, true);
                nudgeLabel.enableAutoSizing = true;
                nudgeLabel.fontSizeMin = 14;
                lastNudgeCountdown = nudgeRemaining;
            }
            else
            {
                TableLine(hint,0,bar+9,w-40,30,16,Paper,true);
                TableLine(recent,0,bar-24,w-40,22,13,Mint);
            }
        }
        MaybeShowModeTip();
    }

    void DrawBoard(float center,float height,float leftLane)
    {
        int n = Game.Board.Count;
        if (n==0)
        {
            if(selected!=null) Target(leftLane*.5f,center,true,Vector2.zero,0,true);
            else TableLine(Game.Winner<0 ? Game.OpeningLeft+" | "+Game.OpeningRight+" opens" : Names[Game.Turn]+" to open",leftLane*.5f,center,w-leftLane-50,44,18,Paper,true);
            return;
        }
        // Measure in tile widths. Each bend connects the outer pips of two rows.
        // A double on the bend itself stays upright as the connector.
        var points = new Vector2[n];
        var best = new Vector2[n];
        float s=0;
        int columns=n;
        float HalfWidth(int i) => Game.Board[i].left==Game.Board[i].right ? .5f : 1f;
        float HalfHeight(int i) => 1.5f-HalfWidth(i);
        for (int c=n;c>=1;c--)
        {
            float x=0,y=0,minX=0,maxX=0,minY=0,maxY=0;
            for(int i=0;i<n;i++)
            {
                int col=i%(c+1);
                int direction=i/(c+1)%2==0 ? 1 : -1;
                bool connector=col==c;
                float dx=connector ? .5f : HalfWidth(i);
                float dy=connector ? 1f : HalfHeight(i);
                if(connector)
                {
                    x+=direction*(HalfWidth(i-1)-.5f);
                    y-=HalfHeight(i-1)+1.08f;
                }
                else if(i>0 && col==0)
                {
                    x+=direction*(dx-.5f);
                    y-=dy+1.08f;
                }
                else if(i>0) x+=direction*(HalfWidth(i-1)+.08f+dx);
                points[i]=new Vector2(x,y);
                minX=Mathf.Min(minX,x-dx);
                maxX=Mathf.Max(maxX,x+dx);
                minY=Mathf.Min(minY,y-dy-(i==n-1 && connector ? .9f : 0f));
                maxY=Mathf.Max(maxY,y+dy);
            }
            float candidate=Mathf.Min(94,(w-leftLane-180)/(maxX-minX),height/(maxY-minY));
            if(candidate<=s) continue;
            s=candidate;
            columns=c;
            var middle=new Vector2(minX+maxX,minY+maxY)*.5f;
            for(int i=0;i<n;i++) best[i]=points[i]-middle;
        }
        for(int i=0;i<n;i++)
        {
            bool reverse=i/(columns+1)%2==1, bend=i%(columns+1)==columns;
            float x=leftLane*.5f+best[i].x*s, y=center+best[i].y*s;
            var t=Game.Board[i];
            float reach=(bend ? .5f : HalfWidth(i))*s;
            int tileTheme = Game.IsTeams && t.skin >= 0 && t.skin < themes.Length ? themes[t.skin] : themes[int.Parse(t.ownerId)];
            var sprite = art.Face(t.left,t.right,tileTheme);
            float angle = bend || t.left==t.right ? 0 : reverse ? -90 : 90;
            var shadow = Box("Shadow",x,y-4,s,s*2,Shade,sprite);
            var face = Box("Board "+t,x,y,s,s*2,Color.white,sprite);
            chainFaces.Add(face);
            shadow.rectTransform.localRotation = face.rectTransform.localRotation = Quaternion.Euler(0,0,angle);
            if ((finishing || capturingPlacement) && i==landingIndex)
            {
                landingFace=face;
                if (finishing) shadow.enabled=false;
            }
            if (Game.Finished) continue;
            if (i==0) Target(x-reach-39,y,true,Vector2.left,n==1?reach:Mathf.Min(reach,s));
            if (i==n-1)
            {
                if (bend) Target(x,y-s-39,false,Vector2.down,s);
                else Target(x+(reverse ? -1 : 1)*(reach+39),y,false,reverse?Vector2.left:Vector2.right,n==1?reach:Mathf.Min(reach,s));
            }
        }
    }

}
