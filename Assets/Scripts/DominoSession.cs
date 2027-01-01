using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using NativeWebSocket;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

[Serializable]
public class NudgeView
{
    public int seq;
    public string fromUserId, fromName, targetUserId, targetName, at;
    public bool canNudge, alreadyNudged;
    public int retryAfter;

    public static NudgeView FromToken(JToken token)
    {
        if (token == null || token.Type != JTokenType.Object) return null;
        return new NudgeView
        {
            seq = (int?)token["seq"] ?? 0,
            fromUserId = (string)token["fromUserId"],
            fromName = (string)token["fromName"],
            targetUserId = (string)token["targetUserId"],
            targetName = (string)token["targetName"],
            at = token["at"]?.Type == JTokenType.Date
                ? token["at"].ToObject<DateTime>().ToUniversalTime().ToString("o")
                : (string)token["at"],
            canNudge = (bool?)token["canNudge"] ?? false,
            alreadyNudged = (bool?)token["alreadyNudged"] ?? false,
            retryAfter = Math.Max(0, (int?)token["retryAfter"] ?? 0)
        };
    }
}

// The table is server-authoritative. Only one command may be in flight.
// A socket revision is a hint to fetch state, never a second move.
public sealed class DominoSession : IDisposable
{
    readonly HttpClient http;
    readonly string loginKey;
    string deviceToken;
    DateTime renewAt;
    Task renewal;

    // Renew before sending a command. Never replay a purchase or game move.
    sealed class AccountHandler : DelegatingHandler
    {
        readonly DominoSession owner;
        public AccountHandler(DominoSession owner,HttpMessageHandler handler):base(handler){this.owner=owner;}
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,System.Threading.CancellationToken ct)
        {
            if(owner.SignedIn && request.Headers.Authorization?.Scheme!="Device"){
                if(owner.deviceToken!=null && DateTime.UtcNow>=owner.renewAt){
                    if(owner.renewal==null || owner.renewal.IsCompleted)owner.renewal=owner.RenewAccess();
                    await owner.renewal;
                    ct.ThrowIfCancellationRequested();
                }
                request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",owner.authToken);
            }
            return await base.SendAsync(request,ct);
        }
    }
    public bool Secure => endpoint.StartsWith("https://",StringComparison.OrdinalIgnoreCase);
    public string LegalUrl(string path) => endpoint+path;
    readonly string endpoint;
    string key, user, authToken, lastStyles;
    public string User => user;
    public string DisplayName {get; private set;}
    public JArray Recaps {get; private set;}=new JArray();
    public int Avatar => Mathf.Clamp(PlayerPrefs.GetInt(key+".avatar"),0,3);
    public bool HighlightMoves => PlayerPrefs.GetInt(key+".highlightMoves",1)!=0;
    public void ToggleHighlights() => SavePreference(".highlightMoves",HighlightMoves?0:1);
    public bool ShowFinishers => PlayerPrefs.GetInt(key+".finishers",1)!=0;
    // Old clients had one animation switch. Snapshot it before the first independent change.
    public bool ShowPlacements => PlayerPrefs.GetInt(key+".placements",ShowFinishers?1:0)!=0;
    public bool ShowTableAnimations => PlayerPrefs.GetInt(key+".tableAnimations",ShowFinishers?1:0)!=0;
    public bool DailyReminders => PlayerPrefs.GetInt(key+".reminders",1)!=0;
    public bool SoundEnabled => PlayerPrefs.GetInt(key+".sound",1)!=0;

    void SavePreference(string suffix,int value)
    {
        PlayerPrefs.SetInt(key+suffix,value);
        PlayerPrefs.Save();
        if(SignedIn && !disposed) _ = PushPreferences();
    }

    void ApplyCloudPreferences(JObject prefs)
    {
        if(prefs==null)return;
        if(prefs["avatar"]!=null) PlayerPrefs.SetInt(key+".avatar",Mathf.Clamp((int)prefs["avatar"],0,3));
        if(prefs["highlightMoves"]!=null) PlayerPrefs.SetInt(key+".highlightMoves",(bool)prefs["highlightMoves"]?1:0);
        if(prefs["showFinishers"]!=null) PlayerPrefs.SetInt(key+".finishers",(bool)prefs["showFinishers"]?1:0);
        if(prefs["showPlacements"]!=null) PlayerPrefs.SetInt(key+".placements",(bool)prefs["showPlacements"]?1:0);
        if(prefs["dailyReminders"]!=null) PlayerPrefs.SetInt(key+".reminders",(bool)prefs["dailyReminders"]?1:0);
        if(prefs["soundEnabled"]!=null) PlayerPrefs.SetInt(key+".sound",(bool)prefs["soundEnabled"]?1:0);
        PlayerPrefs.Save();
    }

    bool savingPreferences, preferencesDirty;
    async Task PushPreferences()
    {
        // Coalesce rapid toggles so an older full snapshot cannot arrive last.
        if(savingPreferences){preferencesDirty=true;return;}
        savingPreferences=true;
        do {
            preferencesDirty=false;
            await PostPreferences();
        } while(preferencesDirty && !disposed);
        savingPreferences=false;
    }

    async Task PostPreferences()
    {
        try{
            var payload=new JObject{
                ["avatar"]=Avatar,
                ["highlightMoves"]=HighlightMoves,
                ["showFinishers"]=ShowFinishers,
                ["showPlacements"]=ShowPlacements,
                ["dailyReminders"]=DailyReminders,
                ["soundEnabled"]=SoundEnabled
            };
            using(var body=new StringContent(payload.ToString(Formatting.None),Encoding.UTF8,"application/json"))
            using(var _=await http.PostAsync(endpoint+"/api/auth/preferences",body)){}
        }catch(Exception){}
    }

    public void ChooseAvatar(int index) => SavePreference(".avatar",Mathf.Clamp(index,0,3));
    public void ToggleFinishers()
    {
        PlayerPrefs.SetInt(key+".placements",ShowPlacements?1:0);
        PlayerPrefs.SetInt(key+".tableAnimations",ShowTableAnimations?1:0);
        SavePreference(".finishers",ShowFinishers?0:1);
    }
    public void TogglePlacements() => SavePreference(".placements",ShowPlacements?0:1);
    public void ToggleTableAnimations()
    {
        PlayerPrefs.SetInt(key+".tableAnimations",ShowTableAnimations?0:1);
        PlayerPrefs.Save();
    }
    public void ToggleReminders() => SavePreference(".reminders",DailyReminders?0:1);
    public void ToggleSound() => SavePreference(".sound",SoundEnabled?0:1);

    bool checkedDaily;
    public bool ShouldShowDaily(long resetAt,bool claimed)
    {
        if(!SignedIn || checkedDaily)return false;
        checkedDaily=true;
        string pref=key+".dailyPopup";
        string period=resetAt.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if(!DailyReminders || claimed || PlayerPrefs.GetString(pref)==period)return false;
        PlayerPrefs.SetString(pref,period);
        PlayerPrefs.Save();
        return true;
    }

    public bool SignedIn => authToken!=null;
    public bool Expired {get;private set;}
    readonly Action<JObject> receive;
    readonly Action<string> failed;
    WebSocket socket;
    bool disposed, expired, isPractice;
    readonly StringBuilder styleBuilder = new StringBuilder(128);
    public bool Recovering {get;private set;}
    float reconnectAt, pollAt;
    int notified = -1, lastNudgeSeq;
    public int Revision { get; private set; } = -1;
    public string Id { get; private set; }
    public bool Busy { get; private set; }
    public bool Live { get; private set; }
    public string LastNudgeError { get; private set; }
    public int LastNudgeRetryAfter { get; private set; }
    public NudgeView CurrentNudge { get; private set; }

    public static string Option(string flag)
    {
        var args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,flag);
        return index>=0 && index+1<args.Length ? args[index+1] : "";
    }

    public DominoSession(string url, Action<JObject> receive, Action<string> failed)
    {
        endpoint=ApiClient.SessionUrl(url);
        string original=ApiClient.ProfileOrigin(endpoint);
        this.receive = receive;
        this.failed = failed;
        // Keep local guest progress when the development service changes ports.
        string profile=Option("-dominoProfile");
        string suffix=profile=="" ? "" : "."+profile;
        loginKey=DominoDeviceLogin.Scope(endpoint,profile);
        key = "Cutthroat."+original+suffix;
        // These two deployments share an identity store. Never migrate to a configurable third origin.
        if (original=="https://dominos-ca-btbbdgaxfuaugabe.canadacentral-01.azurewebsites.net" &&
            !PlayerPrefs.HasKey(key+".install"))
        {
            string previous="Cutthroat.https://dominos-fsejhubxc4dpawdr.westus3-01.azurewebsites.net"+suffix;
            if (PlayerPrefs.HasKey(previous+".install")) key=previous;
        }
        user = PlayerPrefs.GetString(key+".player","");
        if (string.IsNullOrEmpty(user))
        {
            user = "unity-"+Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(key+".player",user);
            PlayerPrefs.Save();
        }
        Id = PlayerPrefs.GetString(key+".game","");
        http = new HttpClient(new AccountHandler(this,new HttpClientHandler { AllowAutoRedirect=false, UseProxy = !new Uri(endpoint).IsLoopback }));
        http.Timeout = TimeSpan.FromSeconds(15);
        if (Secure)
        {
            var token=PlayerPrefs.GetString(key+".install","");
            if (string.IsNullOrEmpty(token))
            {
                var bytes=new byte[32];
                using (var rng=System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                token=BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
                PlayerPrefs.SetString(key+".install",token);
                PlayerPrefs.Save();
            }
            using (var hash=System.Security.Cryptography.SHA256.Create())
                user="mobile-"+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(token))).Replace("-","").ToLowerInvariant();
            http.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",token);
        }
        http.DefaultRequestHeaders.Add("X-User-Id",user);
    }

    public void Prewarm()
    {
        if (disposed) return;
        _ = PrewarmAsync();
    }

    async Task PrewarmAsync()
    {
        try
        {
            if (disposed) return;
            using (var _ = await http.GetAsync(endpoint + "/health")) { }
        }
        catch (Exception) { }
    }

    public bool VerificationSent {get;private set;}
    public bool VerificationEmailFailed {get;private set;}

    public async Task SignIn(bool register,string email,string password,string displayName)
    {
        VerificationSent=VerificationEmailFailed=false;
        if (!Secure && !new Uri(endpoint).IsLoopback) throw new InvalidOperationException("Sign-in requires HTTPS.");
        var route=register?"register":"login";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var target=new Uri(endpoint);
        Debug.Log($"[Domino Auth] POST {target.Scheme}://{target.Host}:{target.Port}/api/auth/{route}");
#endif
        var credentials=new JObject { ["email"]=email,["password"]=password,["displayName"]=displayName,["rememberDevice"]=!register && loginKey!=null };
        using(var form=new StringContent(credentials.ToString(Formatting.None),Encoding.UTF8,"application/json"))
        using(var res=await http.PostAsync(endpoint+"/api/auth/"+route,form))
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[Domino Auth] {route} HTTP {(int)res.StatusCode} ({res.StatusCode})");
#endif
            if(disposed) return;
            var result=JObject.Parse(await res.Content.ReadAsStringAsync());
            if(register && res.StatusCode==System.Net.HttpStatusCode.ServiceUnavailable && (bool?)result["verificationEmailFailed"]==true){
                VerificationEmailFailed=true;
                return;
            }
            if(!res.IsSuccessStatusCode) throw new InvalidOperationException((string)result["error"]??"Sign-in failed");
            if(disposed)return;
            if(register && res.StatusCode==System.Net.HttpStatusCode.Accepted){
                VerificationSent=true;
                return;
            }
            AcceptAccount(result);
            deviceToken=(string)result["deviceToken"];
            if(loginKey!=null && (!DominoDeviceLogin.Write(loginKey,deviceToken) || string.IsNullOrEmpty(deviceToken)))
                Debug.LogWarning("This device could not save sign-in.");
        }
    }

    void SetAccess(JObject result)
    {
        var token=(string)result["token"];
        if(string.IsNullOrEmpty(token))throw new InvalidOperationException("Sign in again.");
        authToken=token;
        renewAt=DateTime.UtcNow.AddDays(6);
    }

    void AcceptAccount(JObject result)
    {
        string id=(string)result["player"]["id"];
        if(string.IsNullOrEmpty(id))throw new InvalidOperationException("Missing player.");
        SetAccess(result);
        user=id;
        Recaps=result["recaps"] as JArray??new JArray();
        DisplayName=(string)result["player"]["displayName"];
        key+="."+user;
        ApplyCloudPreferences(result["player"]["preferences"] as JObject);
        Id=(string)result["gameId"]??"";
        string queuedRoom=PlayerPrefs.GetString(key+".queue");
        if(!string.IsNullOrEmpty(queuedRoom)){
            SetQueue(queuedRoom);
            Id=queuedRoom;
        }
        http.DefaultRequestHeaders.Remove("X-User-Id");
        http.DefaultRequestHeaders.Authorization=null;
    }

    public void ForgetDevice()
    {
        deviceToken=null;
        DominoDeviceLogin.Write(loginKey,null);
    }

    public async Task<bool> RestoreLogin()
    {
        deviceToken=DominoDeviceLogin.Read(loginKey);
        if(string.IsNullOrEmpty(deviceToken))return false;
        var result=await ResumeDevice();
        if(result==null || disposed)return false;
        AcceptAccount(result);
        return true;
    }

    async Task<JObject> ResumeDevice()
    {
        using(var request=new HttpRequestMessage(HttpMethod.Post,endpoint+"/api/auth/resume")){
            request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Device",deviceToken);
            using(var response=await http.SendAsync(request)){
                if(disposed)return null;
                if((int)response.StatusCode==401){ForgetDevice();return null;}
                response.EnsureSuccessStatusCode();
                return JObject.Parse(await response.Content.ReadAsStringAsync());
            }
        }
    }

    async Task RenewAccess()
    {
        var result=await ResumeDevice();
        if(disposed)throw new ObjectDisposedException(nameof(DominoSession));
        if(result==null || (string)result["player"]?["id"]!=user){
            Expired=true;
            throw new InvalidOperationException("Sign in again.");
        }
        SetAccess(result);
    }

    public async Task<string> RequestEmail(string address,bool reset)
    {
        if(!Secure && !new Uri(endpoint).IsLoopback) throw new InvalidOperationException("Email requests require HTTPS.");
        var data=new JObject {["email"]=address};
        var route=reset?"forgot-password":"resend-verification";
        using(var body=new StringContent(data.ToString(Formatting.None),Encoding.UTF8,"application/json"))
        using(var response=await http.PostAsync(endpoint+"/api/auth/"+route,body))
        {
            var result=JObject.Parse(await response.Content.ReadAsStringAsync());
            if(!response.IsSuccessStatusCode)throw new InvalidOperationException((string)result["error"]);
            return (string)result["message"];
        }
    }

    public async Task<bool> MarkSeen(JObject snapshot)
    {
        try{
            var data=new JObject{["through"]=(int)snapshot["through"]};
            using(var body=new StringContent(data.ToString(),Encoding.UTF8,"application/json"))
            using(var reply=await http.PostAsync(endpoint+"/api/games/"+(string)snapshot["gameId"]+"/seen",body))
                return reply.IsSuccessStatusCode;
        }
        catch(Exception){return false;}
    }

    public async Task<JObject> ProfileStats()
    {
        using(var response=await http.GetAsync(endpoint+"/api/stats")){
            response.EnsureSuccessStatusCode();
            return JObject.Parse(await response.Content.ReadAsStringAsync());
        }
    }

    public async Task<JObject> Friends(string action,string code,string room,string username=null)
    {
        if(!SignedIn)throw new InvalidOperationException("Sign in to use Friends.");
        using(var req=new HttpRequestMessage(action==null?HttpMethod.Get:HttpMethod.Post,endpoint+"/api/friends")){
            if(action!=null)req.Content=new StringContent(new JObject{
                ["action"]=action,["code"]=code,["room"]=room,["username"]=username
            }.ToString(Formatting.None),Encoding.UTF8,"application/json");
            using(var res=await http.SendAsync(req)){
                if((int)res.StatusCode==401)throw new InvalidOperationException("Sign in again to use Friends.");
                var state=JObject.Parse(await res.Content.ReadAsStringAsync());
                if(!res.IsSuccessStatusCode)throw new InvalidOperationException((string)state["error"]??"Unable to update friends.");
                return state;
            }
        }
    }

    public async Task Logout()
    {
        // Clear durable credentials before waiting for the network.
        DominoDeviceLogin.Write(loginKey,null);
        try{
            if(SignedIn && !Expired)
                using(var res=await http.PostAsync(endpoint+"/api/auth/logout",null))
                    if((int)res.StatusCode!=401)res.EnsureSuccessStatusCode();
        }finally{
            deviceToken=null;
        }
    }

    public void Tick()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        socket?.DispatchMessageQueue();
#endif
        if (disposed || Busy) return;
        if (Recovering) { if(Time.unscaledTime>=pollAt) Refresh(); return; }
        if (Revision<0 || isPractice) return;
        if (socket==null && Time.unscaledTime>=reconnectAt) Connect();
        if (notified>Revision || Time.unscaledTime>=pollAt) Request();
    }

    async void Connect()
    {
        var uri = ApiClient.SocketUri(endpoint);
        uri.Query = "gameId="+Id+"&userId="+Uri.EscapeDataString(user);
        var current = socket = new WebSocket(uri.ToString(),SignedIn ?
            new System.Collections.Generic.Dictionary<string,string>{{"Authorization","Bearer "+authToken}} : null);
        current.OnMessage += bytes => {
            if (current!=socket || disposed) return;
            var notice = JObject.Parse(Encoding.UTF8.GetString(bytes));
            if ((string)notice["gameId"]!=Id) return;
            notified = Math.Max(notified,(int)notice["revision"]);
            Live = true;
        };
        try { await current.Connect(); }
        catch (Exception) { /* HTTP polling continues until the next connection. */ }
        finally
        {
            if (current==socket && !disposed)
            {
                socket = null;
                Live = false;
                reconnectAt = Time.unscaledTime+5;
            }
        }
    }

    public bool Queued { get; private set; }
    double queueStart;
    public int QueueSeconds=>Math.Max(0,(int)(Time.realtimeSinceStartupAsDouble-queueStart));

    void SetQueue(string id)
    {
        if(!SignedIn)return;
        if(string.IsNullOrEmpty(id)){
            Queued=false;
            if(!PlayerPrefs.HasKey(key+".queue"))return;
            PlayerPrefs.DeleteKey(key+".queue");
            PlayerPrefs.DeleteKey(key+".queuedAt");
        }else{
            if(Queued && id==Id)return;
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(PlayerPrefs.GetString(key+".queue")!=id ||
               !long.TryParse(PlayerPrefs.GetString(key+".queuedAt"),out var since) || since<=0 || since>now)
                since=now;
            queueStart=Time.realtimeSinceStartupAsDouble-(now-since);
            Queued=true;
            PlayerPrefs.SetString(key+".queue",id);
            PlayerPrefs.SetString(key+".queuedAt",since.ToString());
        }
        PlayerPrefs.Save();
    }

    public async Task<bool> CancelQuick()
    {
        if(Busy || disposed || !Queued)return false;
        Busy=true;
        try{
            using(var reply=await http.PostAsync(endpoint+"/api/games/"+Id+"/cancel-quick",null)){
                if(!reply.IsSuccessStatusCode || disposed)return false;
                SetQueue(null);
                Recovering=false;
                Disconnect();
                isPractice=false;
                notified=Revision=-1;
                lastNudgeSeq=0;
                Id="";
                PlayerPrefs.DeleteKey(key+".game");
                PlayerPrefs.Save();
                return true;
            }
        }catch(HttpRequestException){return false;}
        catch(TaskCanceledException){return false;}
        finally{Busy=false;}
    }

    public async void Request(string action=null, Domino tile=null, bool left=false, string room=null, int seconds=86400, int seats=4, string matchRule=null)
    {
        if (disposed || Busy || (Queued && action!=null)) return;
        Busy = true;
        Recovering=false;
        try
        {
            bool host=action=="host", join=action=="join", start=action=="start";
            bool create = action=="quick" || host || join || action=="new" || string.IsNullOrEmpty(Id);
            string path = action=="quick"?"quick":host ? "games" : join ? "games/"+room+"/join" : start ? "games/"+Id+"/start" : create ? "practice" : "games/"+Id+(action==null ? "" : "/move");
            var data = new JObject { ["mode"]="cutthroat",["maxPlayers"]=seats,["turnSeconds"]=seconds,["displayName"]=DisplayName??"P"+user.Substring(user.Length-5),["revision"]=Revision, ["action"]=action,
                ["tile"]=tile==null ? JValue.CreateNull() : (JToken)new JArray(tile.left,tile.right),
                ["end"]=left ? "left" : "right" };
            if (!string.IsNullOrEmpty(matchRule) && (action=="new" || host || action=="quick"))
                data["matchRule"] = matchRule;
            using (var req = new HttpRequestMessage(create || action!=null ? HttpMethod.Post : HttpMethod.Get,
                endpoint+"/api/"+path))
            {
                if (req.Method==HttpMethod.Post)
                    req.Content = new StringContent(data.ToString(Formatting.None),Encoding.UTF8,"application/json");
                using (var response = await http.SendAsync(req))
                {
                    if (disposed) return;
                    if ((int)response.StatusCode==401 && SignedIn) {
                        Expired=true;
                        throw new InvalidOperationException("Sign in again.");
                    }
                    if ((int)response.StatusCode==401 && !SignedIn) {
                        string msg="Create an account to play live matches and with friends.";
                        try {
                            var body=JObject.Parse(await response.Content.ReadAsStringAsync());
                            if (!string.IsNullOrEmpty((string)body["error"])) msg=(string)body["error"];
                        } catch (Exception) {}
                        throw new InvalidOperationException(msg);
                    }
                    if ((int)response.StatusCode==404 && !create && action==null)
                    {
                        Disconnect();
                        notified=Revision=-1;
                        SetQueue(null);
                        Id = "";
                        PlayerPrefs.DeleteKey(key+".game");
                        PlayerPrefs.Save();
                        throw new InvalidOperationException("Saved table missing. Retry to start a new one.");
                    }
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException(join ? "Check your room code. The room may already be full or started." :
                            start ? "The host can start once all seats are filled." : "Refresh to check the latest turn.");
                    var state = JObject.Parse(await response.Content.ReadAsStringAsync());
                    if (disposed) return;
                    int revision = (int)state["__v"];
                    isPractice = (bool?)state["practice"] == true;
                    if (isPractice) Disconnect();
                    styleBuilder.Clear();
                    foreach(var player in state["players"])
                        styleBuilder.Append(player["theme"]).Append('/').Append(player["effect"]).Append('/').Append(player["placement"]).Append('/').Append(player["word"]).Append('/').Append(player["character"]).Append(';');
                    string styles = styleBuilder.ToString();
                    bool styleChange=styles!=lastStyles;
                    lastStyles=styles;
                    var parsedNudge = NudgeView.FromToken(state["nudge"]);
                    int nudgeSeq = parsedNudge?.seq ?? 0;
                    bool nudgeChange = !create && nudgeSeq != lastNudgeSeq;
                    lastNudgeSeq = nudgeSeq;
                    CurrentNudge = parsedNudge;
                    if (create || Revision!=revision || styleChange || nudgeChange || (string)state["status"]=="expired" && !expired)
                    {
                        expired=(string)state["status"]=="expired";
                        SetQueue((bool?)state["quick"]==true && (string)state["status"]=="waiting" ? (string)state["_id"] : null);
                        receive(state);
                        Id = (string)state["_id"];
                        Revision = revision;
                        if (create)
                        {
                            Disconnect();
                            notified = -1;
                            PlayerPrefs.SetString(key+".game",Id);
                            PlayerPrefs.Save();
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (!disposed)
            {
                Recovering=ex is HttpRequestException || ex is TaskCanceledException || (Queued && !Expired);
                if(Recovering) {Disconnect();notified=-1;}
                Debug.LogWarning("Table request: "+ex.GetBaseException().Message);
                failed(ex is InvalidOperationException ? ex.Message : "Cannot reach the game server.");
            }
        }
        finally
        {
            Busy = false;
            if (!disposed) pollAt = Time.unscaledTime+(Live ? 15 : 5);
        }
    }

    public async Task<JObject> Finishers(string action=null,int id=0,int[] seats=null,JObject quote=null,int[] character=null)
    {
        using (var req=new HttpRequestMessage(action==null ? HttpMethod.Get : HttpMethod.Post,
            // The server uses packs=5 to include all five finisher effects.
            endpoint+"/api/finishers?packs=5"))
        {
            if (action!=null)
                req.Content=new StringContent(new JObject {["action"]=action,["id"]=id,["seatThemes"]=seats==null?null:new JArray(seats),["quote"]=quote,["character"]=character==null?null:new JArray(character)}.ToString(),
                    Encoding.UTF8,"application/json");
            using (var response=await http.SendAsync(req))
            {
                response.EnsureSuccessStatusCode();
                return JObject.Parse(await response.Content.ReadAsStringAsync());
            }
        }
    }

    public async Task<JObject> AdReward(bool start, string ticket=null)
    {
        if (!Secure || !SignedIn || disposed) throw new InvalidOperationException();
        string url=endpoint+"/api/finishers/rewarded";
        if (!start && ticket!=null) url+="?ticket="+Uri.EscapeDataString(ticket);
        using (var request=new HttpRequestMessage(start ? HttpMethod.Post : HttpMethod.Get,url))
        using (var result=await http.SendAsync(request))
        {
            if ((int)result.StatusCode==429) return new JObject {["remaining"]=0};
            result.EnsureSuccessStatusCode();
            return JObject.Parse(await result.Content.ReadAsStringAsync());
        }
    }

#if DOMINO_RUBIES
    public async Task<bool> Redeem(string store,string proof,string productId=null)
    {
        if (!Secure || disposed) return false;
        var payload=new JObject {["store"]=store,["proof"]=proof};
        if (!string.IsNullOrEmpty(productId)) payload["productId"]=productId;
        using (var data=new StringContent(payload.ToString(),
            Encoding.UTF8,"application/json"))
        using (var response=await http.PostAsync(endpoint+"/api/finishers/redeem",data))
        {
            response.EnsureSuccessStatusCode();
            return (bool)JObject.Parse(await response.Content.ReadAsStringAsync())["verified"];
        }
    }

#endif
    public async Task<bool> LeaveRoom()
    {
        if(Busy || disposed || string.IsNullOrEmpty(Id))return false;
        Busy=true;
        try{
            using(var reply=await http.PostAsync(endpoint+"/api/games/"+Id+"/leave",null)){
                if(!reply.IsSuccessStatusCode || disposed)return false;
                Disconnect();
                isPractice=false;
                notified=Revision=-1;
                lastNudgeSeq=0;
                Id="";
                PlayerPrefs.DeleteKey(key+".game");
                PlayerPrefs.Save();
                return true;
            }
        }catch(HttpRequestException){return false;}
        catch(TaskCanceledException){return false;}
        finally{Busy=false;}
    }

    public void OpenRoom(string room)
    {
        if(disposed || Busy || Queued || string.IsNullOrEmpty(room))return;
        Disconnect();
        isPractice=false;
        notified=Revision=-1;
        lastNudgeSeq=0;
        Id=room;
        PlayerPrefs.SetString(key+".game",Id);
        PlayerPrefs.Save();
        Request();
    }

    public async Task<bool> Nudge()
    {
        LastNudgeError = null;
        LastNudgeRetryAfter = 0;
        if (disposed || isPractice || string.IsNullOrEmpty(Id)) return false;
        try
        {
            using (var response = await http.PostAsync(endpoint + "/api/games/" + Id + "/nudge", null))
            {
                if (disposed) return false;
                string text = await response.Content.ReadAsStringAsync();
                JObject data = null;
                try { if (!string.IsNullOrEmpty(text)) data = JObject.Parse(text); } catch (Exception) { }
                if (response.IsSuccessStatusCode)
                {
                    if (data != null && (string)data["_id"] == Id)
                    {
                        if (data["__v"] != null) Revision = (int)data["__v"];
                        CurrentNudge = NudgeView.FromToken(data["nudge"]);
                        lastNudgeSeq = CurrentNudge?.seq ?? lastNudgeSeq;
                        receive(data);
                    }
                    return true;
                }
                if ((int)response.StatusCode == 429)
                {
                    LastNudgeRetryAfter = Math.Max(0, (int?)data?["retryAfter"] ?? 0);
                    LastNudgeError = (string)data?["error"] ??
                        (LastNudgeRetryAfter > 0 ? "Wait " + LastNudgeRetryAfter + "s before nudging again." : "Nudge cooldown active.");
                    return false;
                }
                LastNudgeError = (string)data?["error"] ?? "Could not nudge right now.";
                return false;
            }
        }
        catch (HttpRequestException)
        {
            LastNudgeError = "Cannot reach the game server.";
            return false;
        }
        catch (TaskCanceledException)
        {
            LastNudgeError = "Cannot reach the game server.";
            return false;
        }
    }

    public async Task<JArray> Inbox()
    {
        using(var response=await http.GetAsync(endpoint+"/api/games-inbox")){
            response.EnsureSuccessStatusCode();
            var data=JObject.Parse(await response.Content.ReadAsStringAsync());
            return data["games"] as JArray ?? new JArray();
        }
    }

    public async Task<bool> ReportChat(string room,string reason)
    {
        if(disposed || string.IsNullOrEmpty(room))return false;
        using(var body=new StringContent(JsonConvert.SerializeObject(new {reason}),Encoding.UTF8,"application/json"))
        using(var response=await http.PostAsync(endpoint+"/api/games/"+room+"/chat/report",body))
            return response.IsSuccessStatusCode;
    }

    public async Task<JObject> BlockChatPlayer(string room,int? seat=null)
    {
        if(!SignedIn)throw new InvalidOperationException("Sign in to block players.");
        if(disposed || string.IsNullOrEmpty(room))throw new InvalidOperationException("No active room.");
        var payload=new JObject();
        if(seat.HasValue)payload["seat"]=seat.Value;
        using(var body=new StringContent(payload.ToString(Formatting.None),Encoding.UTF8,"application/json"))
        using(var response=await http.PostAsync(endpoint+"/api/games/"+room+"/chat/block",body)){
            var text=await response.Content.ReadAsStringAsync();
            JObject data=null;
            try{ data=JObject.Parse(text); }catch(Exception){}
            if(!response.IsSuccessStatusCode)
                throw new InvalidOperationException((string)data?["error"]??"Could not block player.");
            return data??new JObject();
        }
    }

    public async Task<JArray> BlockedUsers()
    {
        if(!SignedIn)throw new InvalidOperationException("Sign in to manage blocked players.");
        using(var response=await http.GetAsync(endpoint+"/api/auth/blocked")){
            response.EnsureSuccessStatusCode();
            var data=JObject.Parse(await response.Content.ReadAsStringAsync());
            return data["blocked"] as JArray ?? new JArray();
        }
    }

    public async Task<JArray> UnblockUser(string userId)
    {
        if(!SignedIn)throw new InvalidOperationException("Sign in to manage blocked players.");
        using(var body=new StringContent(new JObject{["userId"]=userId}.ToString(Formatting.None),Encoding.UTF8,"application/json"))
        using(var response=await http.PostAsync(endpoint+"/api/auth/unblock",body)){
            var text=await response.Content.ReadAsStringAsync();
            JObject data=null;
            try{ data=JObject.Parse(text); }catch(Exception){}
            if(!response.IsSuccessStatusCode)
                throw new InvalidOperationException((string)data?["error"]??"Could not unblock player.");
            return data?["blocked"] as JArray ?? new JArray();
        }
    }

    public async Task DeleteAccount(string password)
    {
        if(!SignedIn)throw new InvalidOperationException("Sign in first.");
        using(var body=new StringContent(new JObject{["password"]=password}.ToString(Formatting.None),Encoding.UTF8,"application/json"))
        using(var response=await http.PostAsync(endpoint+"/api/auth/delete-account",body)){
            if(response.IsSuccessStatusCode){ForgetDevice();return;}
            var text=await response.Content.ReadAsStringAsync();
            string msg="Could not delete account.";
            try{ msg=(string)JObject.Parse(text)["error"]??msg; }catch(Exception){}
            throw new InvalidOperationException(msg);
        }
    }

    public async Task<bool> RegisterPushToken(string token,string platform)
    {
        if(!SignedIn || disposed || string.IsNullOrEmpty(token))return false;
        try{
            using(var body=new StringContent(new JObject{["token"]=token,["platform"]=platform}.ToString(Formatting.None),Encoding.UTF8,"application/json"))
            using(var response=await http.PostAsync(endpoint+"/api/auth/push-token",body))
                return response.IsSuccessStatusCode;
        }catch(Exception){return false;}
    }

    public async Task<JArray> RoomChat(string room,string text=null)
    {
        string url=endpoint+"/api/games/"+room+"/chat";
        using(var body=text==null?null:new StringContent(JsonConvert.SerializeObject(new {text}),Encoding.UTF8,"application/json"))
        using(var response=body==null?await http.GetAsync(url):await http.PostAsync(url,body)){
            response.EnsureSuccessStatusCode();
            return JArray.Parse(await response.Content.ReadAsStringAsync());
        }
    }

    public void Refresh() { Revision = -1; Request(); }

    void Disconnect()
    {
        var old = socket;
        socket = null;
        Live = false;
        if (old==null) return;
        if (old.State==WebSocketState.Open) _ = old.Close();
        else if (old.State==WebSocketState.Connecting) old.CancelConnection();
    }

    public void Dispose()
    {
        disposed = true;
        Disconnect();
        http.Dispose();
    }
}
