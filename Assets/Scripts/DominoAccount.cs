using UnityEngine;
using TMPro;

public sealed partial class LocalDominoTable
{
    bool accountScreen, registering, submitting, showPassword, restoringLogin, restoreFailed;
    string gameEndpoint, accountMessage, address="", alias="", verificationAddress;
    int emailRequest;
    TMP_InputField passwordInput, confirmPasswordInput;
    TextMeshProUGUI passwordToggleLabel, confirmToggleLabel;

    static void SetPasswordDisplay(TMP_InputField field,bool reveal)
    {
        if(!field)return;
        // Only change TMP's display. Validation and submission use the original field.text.
        field.asteriskChar='*';
        field.contentType=reveal ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
        field.pointSize=reveal ? 27 : 40;
        field.textComponent.fontStyle=reveal ? FontStyles.Normal : FontStyles.Bold;
        field.ForceLabelUpdate();
    }

    void TogglePasswordVisibility()
    {
        showPassword=!showPassword;
        SetPasswordDisplay(passwordInput,showPassword);
        SetPasswordDisplay(confirmPasswordInput,showPassword);
        var text=showPassword?"Hide":"Show";
        if(passwordToggleLabel) passwordToggleLabel.text=text;
        if(confirmToggleLabel) confirmToggleLabel.text=text;
    }

    TMP_InputField AccountField(string title,string initial,float y,bool secret=false,TMP_InputField.ContentType contentType=TMP_InputField.ContentType.Standard,System.Action<TextMeshProUGUI> onToggleLabel=null)
    {
        Label(title,0,y+50,620,21,Mint,true);
        var box=Box(title+" field",0,y,610,62,Paper);
        box.raycastTarget=true;
        var viewport=Node("Text area",0,0,secret?477:572,56);
        viewport.SetParent(box.rectTransform,false);
        viewport.anchorMin=Vector2.zero;
        viewport.anchorMax=Vector2.one;
        viewport.offsetMin=new Vector2(19,3);
        viewport.offsetMax=new Vector2(secret?-114:-19,-3);
        viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
        var text=Label("",0,0,secret?475:570,27,Dark);
        text.rectTransform.SetParent(viewport,false);
        text.rectTransform.anchorMin=Vector2.zero;
        text.rectTransform.anchorMax=Vector2.one;
        text.rectTransform.offsetMin=text.rectTransform.offsetMax=Vector2.zero;
        text.alignment=TextAlignmentOptions.MidlineLeft;
        text.richText=false;
        text.textWrappingMode=TextWrappingModes.NoWrap;
        // TMP wires caret, viewport mask and text callbacks during OnEnable.
        box.gameObject.SetActive(false);
        var field=box.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic=box;
        field.textViewport=viewport;
        field.textComponent=text;
        field.fontAsset=text.font;
        field.richText=false;
        field.shouldHideMobileInput=true;
        field.characterLimit=secret?72:254;
        bool reveal=secret && onToggleLabel!=null && showPassword;
        if(secret)SetPasswordDisplay(field,reveal);
        else if(contentType!=TMP_InputField.ContentType.Standard) field.contentType=contentType;
        field.text=initial;
        box.gameObject.SetActive(true);
        if(secret){
            var button=Box(title+" toggle",252,y,92,48,new Color32(18,65,67,255));
            var toggle=Label(reveal?"Hide":"Show",252,y,86,20,Gold,true);
            if(onToggleLabel!=null){
                onToggleLabel(toggle);
                Click(button,TogglePasswordVisibility);
            }else{
                // Account deletion has its own field, independent of the login form.
                Click(button,()=>{
                    reveal=!reveal;
                    SetPasswordDisplay(field,reveal);
                    toggle.text=reveal?"Hide":"Show";
                });
            }
        }
        return field;
    }

    void BackToLogin()
    {
        // A pending resend may finish after the player returns to login.
        if(submitting && verificationAddress==null)return;
        emailRequest++;
        submitting=registering=showPassword=false;
        verificationAddress=accountMessage=null;
        Draw();
    }

    void LoginBackButton(float x,float y,float width)
    {
        Click(Box("Go back to log in",x,y,width,64,Gold),BackToLogin);
        float arrow=x-width/2+33;
        Box("Back arrow",arrow,y,26,4,Dark);
        for(int side=-1;side<=1;side+=2)
            Box("Arrow tip",arrow-6,y+side*6,18,4,Dark).rectTransform.localRotation=Quaternion.Euler(0,0,side*45);
        TableLine("Go back to log in",x+20,y,width-62,25,18,Dark,true);
    }

    void VerificationScreen()
    {
        Box("Verification border",0,0,788,590,Gold);
        Box("Verification panel",0,0,780,582,Dark);
        bool sent=Session.VerificationSent;
        Label(sent?"Check your email":"Verify your email",0,222,730,44,Gold,true);
        Label(sent?"We sent a verification link to":"We could not send the first verification link to",0,150,720,27,Paper);
        TableLine(verificationAddress,0,104,714,30,16,Mint,true);
        TableLine("Open the link to verify your account, then log in.",0,45,730,26,18,Paper);
        TableLine("If you do not see it, check your junk or spam folder.",0,-4,736,25,18,Gold,true);
        TableLine(accountMessage??"",0,-65,712,22,14,Mint);
        HomeButton(submitting?"Requesting...":"Resend verification",0,-132,382,Velvet,Paper,
            submitting?null:()=>RequestEmail(false));
        LoginBackButton(0,-222,382);
    }

    void AccountScreen()
    {
        passwordToggleLabel=confirmToggleLabel=null;
        if(restoringLogin || restoreFailed){
            Box("Saved sign-in",0,0,850,336,Dark);
            Label(restoringLogin?"Restoring your account...":"Could not reconnect to your account.",0,73,810,32,Paper,true);
            if(restoreFailed){
                ActionButton("Retry",-266,-52,()=>RestoreAccount(Session));
                ActionButton("Play offline",0,-52,()=>{accountScreen=restoreFailed=false;Offline();});
                ActionButton("Sign out",266,-52,()=>{Session.ForgetDevice();restoreFailed=false;Draw();});
            }
            return;
        }
        if(verificationAddress!=null){VerificationScreen();return;}
        float panelH=registering?820:780;
        Box("Border",0,0,740,panelH,Gold);
        Box("Account panel",0,0,734,panelH-6,Dark);
        Label(Application.productName,0,registering?378:336,640,registering?20:22,Gold,true);
        Label(registering?"Create account":"Sign in",0,registering?328:276,630,registering?38:44,Paper,true);
        if(registering) AccountField("Unique username  /  2-16 characters",alias,224).onValueChanged.AddListener(value=>alias=value);
        AccountField("Email",address,120,false,TMP_InputField.ContentType.EmailAddress).onValueChanged.AddListener(value=>address=value);
        passwordInput=AccountField(registering?"Password  /  12 or more characters":"Password","",registering?16:-1,true,onToggleLabel:l=>passwordToggleLabel=l);
        if(registering){
            confirmPasswordInput=AccountField("Confirm password","",-88,true,onToggleLabel:l=>confirmToggleLabel=l);
        }else{
            confirmPasswordInput=null;
            confirmToggleLabel=null;
            RecoveryLink("Forgot password?",-156,true);
            RecoveryLink("Resend verification",156,false);
        }
        var note=Label(accountMessage??(registering?"By registering, you agree to our Terms of Service & zero-tolerance chat rules.":"Guests save solo progress on this device. Create an account for live matches, friends & custom characters."),0,registering?-152:-138,700,19,Mint);
        note.rectTransform.sizeDelta=new Vector2(680,registering?44:48);
        note.textWrappingMode=TextWrappingModes.Normal;
        note.enableAutoSizing=true;
        note.fontSizeMin=15;
        ActionButton(submitting?"Please wait":registering?"Register":"Sign in",0,registering?-218:-200,()=>SubmitAccount());
        if(registering)LoginBackButton(-153,-300,304);
        else ActionButton("Register",-147,-290,()=>{
            if(submitting)return;
            registering=true;showPassword=false;accountMessage=null;Draw();
        });
        ActionButton("Play as Guest",registering?156:147,registering?-300:-290,()=>{if(!submitting) EnterTable();});
        if(Session!=null){
            float legalY=registering?-368:-354;
            var priv=Box("Privacy link",-96,legalY,170,34,Velvet);
            Click(priv,()=>Application.OpenURL(Session.LegalUrl("/privacy")));
            Label("Privacy Policy",-96,legalY,162,17,Mint,true);
            var terms=Box("Terms link",96,legalY,170,34,Velvet);
            Click(terms,()=>Application.OpenURL(Session.LegalUrl("/terms")));
            Label("Terms of Service",96,legalY,162,17,Mint,true);
        }
    }

    void RecoveryLink(string title,float x,bool reset)
    {
        Click(Box(title,x,-86,296,48,new Color32(18,65,67,255)),()=>RequestEmail(reset));
        Label(title,x,-86,288,21,Gold,true);
    }

    async void RequestEmail(bool reset)
    {
        if(submitting)return;
        if(string.IsNullOrWhiteSpace(address)){
            accountMessage="Enter your email above first.";
            Draw();
            return;
        }
        var session=Session;
        int request=++emailRequest;
        submitting=true;
        accountMessage="Requesting email...";
        Draw();
        try {
            string note=await session.RequestEmail(verificationAddress??address.Trim(),reset);
            if(this && Session==session && request==emailRequest)accountMessage=note;
        }
        catch(System.Exception ex) {
            if(this && Session==session && request==emailRequest)
                accountMessage=ex is System.InvalidOperationException ? ex.Message : "Could not contact the account service.";
        }
        finally {
            if(this && Session==session && request==emailRequest){
                submitting=false;
                if(accountScreen)Draw();
            }
        }
    }

    async void SubmitAccount()
    {
        if(submitting)return;
        submitting=true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log(registering ? "[Domino Auth] Register pressed" : "[Domino Auth] Sign in pressed");
#endif
        var password=passwordInput.text;
        var confirm=registering && confirmPasswordInput ? confirmPasswordInput.text : password;
        if(registering && password!=confirm){
            submitting=false;
            accountMessage="Passwords do not match.";
            Draw();
            return;
        }
        passwordInput.text="";
        if(confirmPasswordInput) confirmPasswordInput.text="";
        showPassword=false;
        var session=Session;
        try {
            string submittedAddress=address.Trim();
            var request=session.SignIn(registering,submittedAddress,password,alias.Trim());
            password="";
            Draw();
            await request;
            if(!this || Session!=session)return;
            if(session.SignedIn) {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log("[Domino Auth] Session received. Opening table.");
#endif
                EnterTable();
                RequestPushRegistration();
            }
            else if(session.VerificationSent || session.VerificationEmailFailed){
                registering=false;
                address=verificationAddress=submittedAddress;
                accountMessage=session.VerificationSent?null:"Tap Resend verification to try again.";
            }
        }
        catch(System.Exception ex) {
            if(!this || Session!=session)return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.LogWarning($"[Domino Auth] Failed: {ex.GetType().Name} ({ex.GetBaseException().GetType().Name})");
#endif
            accountMessage=ex is System.InvalidOperationException ? ex.Message : "Could not reach the sign-in service.";
        }
        finally { submitting=false; if(this && accountScreen) Draw(); }
    }

    async void SwitchPlayer()
    {
        if(Session==null || submitting || Session.Busy || loading || CheckoutBusy)return;
        if(Session.Queued && !Session.Expired){Draw();Notify("Stop Queue before signing out.");return;}
        submitting=true;
        try { await Session.Logout(); }
        catch(System.Exception) { if(this)Notify("Signed out on this device. Server unavailable."); }
        finally { submitting=false; }
        if(!this)return;
        CloseCheckout();
        Session.Dispose();
        Game=null; roomId=null; selected=null; roomHint=null;
        walletVersion++; walletReady=loading=false;sets=null;ResetStyles();
        expired=waiting=rooms=multiplayer=showroom=placementShop=clothesShop=rubyShop=false;
        selectedFriends.Clear();pendingInviteCodes.Clear();
        waitingKnownNames.Clear();waitingPrevSeated=0;
        confirm=confirmPlacement=editing=previewTheme=openDropdown=-1;
        coins=0;
        for(int i=0;i<4;i++) themes[i]=i;
        address=alias="";
        registering=false;
        showPassword=false;
        BeginAccount();
    }

    void OpenCreateAccount(string prompt=null)
    {
        if(Session==null || submitting || Session.Busy || loading || CheckoutBusy)return;
        if(Session.SignedIn){SwitchPlayer();return;}
        CloseCheckout();
        Session.Dispose();
        Game=null; roomId=null; selected=null; roomHint=null;
        walletVersion++; walletReady=loading=false; sets=null;ResetStyles();
        expired=waiting=rooms=multiplayer=showroom=placementShop=clothesShop=rubyShop=profileOpen=friendsOpen=inboxOpen=helpOpen=deleteOpen=false;
        selectedFriends.Clear();pendingInviteCodes.Clear();
        waitingKnownNames.Clear();waitingPrevSeated=0;
        confirm=confirmPlacement=editing=previewTheme=openDropdown=-1;
        coins=0;
        for(int i=0;i<4;i++) themes[i]=i;
        BeginAccount();
        registering=true;
        showPassword=false;
        accountMessage=prompt??"Create a free account to play live matches, add friends, and customize your character.";
        Draw();
    }

    void BeginAccount()
    {
        friendsOpen=addingFriend=fetchingFriends=inviteAfterHost=false;
        helpOpen=inboxOpen=deleteOpen=blockedOpen=false;
        blockedList=null;blockedNote=null;
        enteredCode="";
        nextFriends=alerts=0;
        directory=null;
        home=claimed=false;
        schedule=null;
        resetTime=0;
        emailRequest++;
        verificationAddress=accountMessage=error=null;
        registeredPushUser=null;
        showPassword=false;
        stoppingQueue=false;
        Session=new DominoSession(gameEndpoint,ApplyServer,TableRequestFailed);
        accountScreen=true;
        RestoreAccount(Session);
    }

    async void RestoreAccount(DominoSession source)
    {
        if(restoringLogin || source==null)return;
        restoringLogin=true;
        restoreFailed=false;
        Draw();
        try{
            bool restored=await source.RestoreLogin();
            if(!this || source!=Session)return;
            if(restored){
                EnterTable();
                RequestPushRegistration();
            }else source.Prewarm();
        }catch(System.Exception){
            if(this && Session==source)restoreFailed=true;
        }finally{
            if(this && Session==source){
                restoringLogin=false;
                if(accountScreen)Draw();
            }
        }
    }

    void EnterTable()
    {
        accountScreen=false;
        Draw();
        string invite=DominoSession.Option("-dominoRoom");
        if(Session.Queued){waiting=quickRoom=multiplayer=true;roomId=Session.Id;seated=1;capacity=4;GoHome();Session.Refresh();}
        else if(Session.SignedIn && invite=="host")Session.Request("host");
        else if(Session.SignedIn && System.Text.RegularExpressions.Regex.IsMatch(invite,"^[a-f0-9]{24}$"))Session.Request("join",room:invite);
        else GoHome();
    }
}
