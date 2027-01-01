using UnityEngine;
using Newtonsoft.Json.Linq;

public sealed partial class LocalDominoTable
{
    bool friendsOpen, addingFriend, fetchingFriends, inviteAfterHost, useFriendCode;
    readonly System.Collections.Generic.HashSet<string> selectedFriends = new System.Collections.Generic.HashSet<string>();
    readonly System.Collections.Generic.List<string> pendingInviteCodes = new System.Collections.Generic.List<string>();
    JObject directory;
    float nextFriends;
    int friendPage, alerts;
    string friendNote, enteredCode="", removing;

    void FriendsTick()
    {
        if(!Application.isFocused || Session?.SignedIn!=true || addingFriend || fetchingFriends || submitting || removing!=null ||
            Time.unscaledTime<nextFriends)return;
        if(friendsOpen || ((home || waiting) && !showroom && !placementShop && !clothesShop && editing<0)) FetchFriends();
    }

    async void FetchFriends(string action=null,string code=null,string room=null)
    {
        if(fetchingFriends || Session?.SignedIn!=true)return;
        var source=Session;
        fetchingFriends=true;
        try {
            bool byName=action=="request" && !useFriendCode;
            var result=await source.Friends(action,byName?null:code,room,byName?code:null);
            if(!this || source!=Session)return;
            bool changed=!JToken.DeepEquals(result,directory);
            if(changed)FriendNotice(directory,result);
            directory=result;
            alerts=0;
            foreach(var row in directory["entries"])
                if((bool?)row["invited"]==true || (string)row["status"]=="request")alerts++;
            if(action!=null){
                friendPage=0;
                friendNote=action=="request"?"Friend request sent":action=="accept"?"Friend added":
                    action=="invite"?"Group invite sent":action=="decline"?"Invitation declined":"List updated";
                enteredCode="";
                addingFriend=false;
            }
            if(!addingFriend && (changed || action!=null) && (friendsOpen || home || waiting))RefreshAfterBackgroundLoad();
        } catch(System.Exception ex){
            if(!this || source!=Session)return;
            friendNote=ex is System.InvalidOperationException?ex.Message:"Unable to update friends. Try Refresh.";
            if(friendsOpen)Draw();
        } finally {
            if(source==Session){fetchingFriends=false;nextFriends=Time.unscaledTime+(friendsOpen?6:15);}
        }
    }

    async void InvitePendingFriends(string[] codes,string targetRoom)
    {
        if(codes==null || codes.Length==0 || string.IsNullOrEmpty(targetRoom) || Session?.SignedIn!=true)return;
        var source=Session;
        int sent=0;
        JObject lastResult=null;
        for(int i=0;i<codes.Length;i++){
            string code=codes[i];
            if(string.IsNullOrEmpty(code))continue;
            try {
                var result=await source.Friends("invite",code,targetRoom);
                if(!this || source!=Session)return;
                lastResult=result;
                sent++;
            } catch(System.Exception){
                if(!this || source!=Session)return;
            }
        }
        if(lastResult!=null){
            directory=lastResult;
            alerts=0;
            if(directory["entries"] is JArray entries)
                foreach(var row in entries)
                    if((bool?)row["invited"]==true || (string)row["status"]=="request")alerts++;
        }
        if(roomId==targetRoom && waiting){
            roomHint=sent>0
                ? "Invited "+sent+(sent==1?" friend":" friends")+" — waiting in lobby."
                : "Could not send invites. Tap Invite friends to retry.";
            Draw();
        }
    }

    void OpenFriends()
    {
        if(Session==null || Session.Busy || loading)return;
        friendsOpen=true;
        friendNote=removing=null;
        selectedFriends.Clear();
        addingFriend=false;
        friendPage=0;
        Draw();
        FetchFriends();
    }

    void FriendButton(string label,float x,float y,float width,UnityEngine.Events.UnityAction action,bool primary=false)
    {
        HomeButton(label,x,y,width,primary?Gold:new Color32(28,83,83,255),primary?Dark:Paper,action);
    }

    void FriendsScreen()
    {
        Box("Friends frame",0,0,890,772,Brass);
        Box("Friends panel",0,0,882,764,Dark);
        HomeButton("< Back",-346,330,152,Velvet,Paper,()=>{friendsOpen=addingFriend=false;removing=null;Draw();});
        Label("Friends",-102,330,260,44,Paper,true);
        if(!Session.SignedIn){
            Label("Create an account to add friends and play together.",0,58,820,28,Mint);
            ActionButton("Create account",-147,-55,()=>{
                friendsOpen=false;
                OpenCreateAccount("Create a free account to add friends and play together.");
            });
            ActionButton("Sign in",147,-55,SwitchPlayer);
            return;
        }
        var myCode=(string)directory?["code"];
        if(myCode!=null)FriendButton("Copy  "+myCode,244,330,356,()=>{
            GUIUtility.systemCopyBuffer=myCode;friendNote="Your friend code was copied";Draw();
        });
        if(addingFriend){
            void SelectLookup(bool byCode){
                if(fetchingFriends || useFriendCode==byCode)return;
                useFriendCode=byCode;
                enteredCode="";
                friendNote=null;
                Draw();
            }
            FriendButton("Username",-155,235,286,()=>SelectLookup(false),!useFriendCode);
            FriendButton("Friend code",155,235,286,()=>SelectLookup(true),useFriendCode);
            var input=AccountField(useFriendCode?"Friend code":"Username (any capitalization)",enteredCode,95);
            input.onValueChanged.AddListener(value=>enteredCode=value);
            FriendButton("Paste",-219,-5,175,()=>{enteredCode=(GUIUtility.systemCopyBuffer??"").Trim();Draw();});
            FriendButton("Send request",118,-5,350,()=>FetchFriends("request",enteredCode),true);
            FriendButton("Cancel",0,-125,200,()=>{addingFriend=false;friendNote=null;Draw();});
        } else {
            FriendButton("Add friend",-295,227,231,()=>{addingFriend=true;useFriendCode=false;enteredCode="";friendNote=null;Draw();},true);
            FriendButton("Refresh",-66,227,178,()=>{friendNote=null;FetchFriends();Draw();});
            var group=(string)directory?["group"];
            if(waiting || group!=null)FriendButton(waiting?"To room   "+seated+"/"+capacity:"Return to group",225,227,348,()=>{
                if(Session.Busy)return;
                friendsOpen=home=false;
                if(waiting)Session.Refresh();else Session.Request("join",room:group);
                Draw();
            },true);
            else if(selectedFriends.Count>0)FriendButton("Create lobby ("+(selectedFriends.Count+1)+"p)",225,227,348,()=>{
                if(Session.Busy || loading || directory==null)return;
                pendingInviteCodes.Clear();
                foreach(var code in selectedFriends)pendingInviteCodes.Add(code);
                selectedFriends.Clear();
                inviteAfterHost=false;
                friendsOpen=home=false;
                Session.Request("host",seconds:duration,seats:pendingInviteCodes.Count+1,matchRule:matchRule);
                Draw();
            },true);
            else FriendButton("Start group",225,227,348,()=>{
                if(Session.Busy || loading || fetchingFriends || directory==null)return;
                inviteAfterHost=true;
                friendsOpen=home=false;
                Session.Request("host",seconds:duration,matchRule:matchRule);
                Draw();
            },true);
            var rows=directory?["entries"] as JArray;
            int count=rows?.Count??0;
            friendPage=Mathf.Clamp(friendPage,0,Mathf.Max(0,(count-1)/4));
            if(count==0){
                Label(directory==null?"Loading friends...":"Play with your friends",0,5,810,34,Paper,true);
                Label("Share your code or add a friend using theirs.",0,-55,820,25,Mint);
            }
            for(int i=0;i<4 && i+friendPage*4<count;i++)FriendRow(rows[i+friendPage*4],133-i*92);
            if(friendPage>0)FriendButton("Previous",-295,-305,198,()=>{friendPage--;Draw();});
            if((friendPage+1)*4<count)FriendButton("Next",295,-305,198,()=>{friendPage++;Draw();});
            if(count>4)Label("Page "+(friendPage+1)+" / "+((count+3)/4),0,-305,280,21,Mint);
        }
        Label(friendNote??(addingFriend?(useFriendCode?"Enter the 12-character code.":"Enter the complete username. Capitalization does not matter."):waiting?"Invite friends, then return to the room to start.":"Join a friend’s open table or start a four-player group."),
            0,-222,854,21,Gold);
    }

    void FriendRow(JToken row,float y)
    {
        string code=(string)row["code"],name=(string)row["name"],status=(string)row["status"],room=(string)row["room"];
        bool invite=(bool?)row["invited"]==true;
        Box("Friend "+code,0,y,826,84,new Color32(13,54,58,255));
        Label(name,-235,y+14,344,25,Paper,true);
        string info=status=="request"?"Friend request":status=="sent"?"Request sent":
            room!=null?(invite?"Group invite":"Open table")+"   "+row["seats"]+"/"+row["capacity"]+"   "+
                FormatDuration((int?)row["seconds"]??ruleQuickSeconds):code;
        Label(info,-235,y-18,344,19,invite?Gold:Mint);
        if(removing==code){
            FriendButton("Remove?",89,y,202,()=>{removing=null;selectedFriends.Remove(code);FetchFriends("remove",code);},true);
            FriendButton("Cancel",303,y,188,()=>{removing=null;Draw();});
            return;
        }
        if(status!="friend"){
            if(status=="request")FriendButton("Accept",89,y,202,()=>FetchFriends("accept",code),true);
            FriendButton(status=="sent"?"Cancel":"Decline",303,y,188,()=>FetchFriends("cancel",code));
            return;
        }
        bool inGroup=false;
        if(waiting && row["shared"] is JArray shared)
            foreach(var id in shared)if((string)id==roomId)inGroup=true;
        if(room!=null)FriendButton("Join",19,y,140,()=>{
            if(Session.Busy)return;
            if(Session.Queued){Notify("Stop Queue before joining another table.");return;}
            friendsOpen=home=false;
            Session.Request("join",room:room);
            Draw();
        },true);
        if(invite)FriendButton("Decline",200,y,178,()=>FetchFriends("decline",code,room));
        else if(inGroup)Label("In group",198,y,163,22,Mint,true);
        else if(waiting && !quickRoom && seated<capacity){
            if((string)row["sentRoom"]==roomId)Label("Invited",200,y,160,22,Mint,true);
            else FriendButton("Invite",195,y,169,()=>FetchFriends("invite",code,roomId),true);
        }
        else if(!waiting && !inGroup && room==null){
            if(selectedFriends.Contains(code))
                FriendButton("Selected",195,y,169,()=>{selectedFriends.Remove(code);friendNote=null;Draw();},true);
            else
                FriendButton("Select",195,y,169,()=>{
                    if(selectedFriends.Count>=3){
                        friendNote="Select up to 3 friends (4 players max).";
                        Draw();
                        return;
                    }
                    selectedFriends.Add(code);
                    friendNote=selectedFriends.Count+" selected — press Create lobby.";
                    Draw();
                });
        }
        FriendButton("-",354,y,80,()=>{removing=code;Draw();});
    }
}
