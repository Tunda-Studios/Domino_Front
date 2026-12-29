using System;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

public sealed partial class LocalDominoTable
{
    [Serializable]
    class RewardUnits
    {
        public bool production = false;
        public string android = "";
        public string ios = "";
        public string interstitialAndroid = "";
        public string interstitialIos = "";
    }

#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int DominoHasStoreReceipt();
#endif
    bool rewardBusy, privacyRequired;
    Task<bool> consentUpdate;
    string rewardMessage;
    DominoSession rewardOwner;
    InterstitialAd matchEndAd;
    bool matchEndAdLoading;
    string lastMatchAdKey;
    int matchAdSeq;
    static Task adsInitialization;
    static bool rewardUnitResolved, interstitialUnitResolved;
    static string cachedRewardUnit, cachedInterstitialUnit;

    bool InRewardShop(DominoSession owner) =>
        this && home && !multiplayer && !waiting && !finishing && !accountScreen &&
        (showroom || placementShop || clothesShop || editing>=0 || rubyShop) && !HasRecap &&
        owner!=null && owner==Session && owner.SignedIn && owner.Secure;

    static string RewardUnit(out bool preview)
    {
        bool ios=Application.platform==RuntimePlatform.IPhonePlayer;
        preview=Debug.isDebugBuild;
        if (preview) return ios?"ca-app-pub-3940256099942544/1712485313":"ca-app-pub-3940256099942544/5224354917";
        if (rewardUnitResolved) return cachedRewardUnit;
        rewardUnitResolved=true;
#if UNITY_IOS && !UNITY_EDITOR
        // A TestFlight or missing receipt must never enable live requests.
        if (DominoHasStoreReceipt()!=1) return cachedRewardUnit=null;
#endif
        var asset=Resources.Load<TextAsset>("RewardUnits");
        if (!asset) return cachedRewardUnit=null;
        RewardUnits config;
        try { config=JsonUtility.FromJson<RewardUnits>(asset.text); }
        catch (ArgumentException) { return cachedRewardUnit=null; }
        if (config==null || !config.production) return cachedRewardUnit=null;
        var unit=ios?config.ios:config.android;
        if (string.IsNullOrEmpty(unit) || unit.StartsWith("ca-app-pub-3940256099942544/")) return cachedRewardUnit=null;
        return cachedRewardUnit=System.Text.RegularExpressions.Regex.IsMatch(unit,@"^ca-app-pub-[0-9]{16}/[0-9]{10}$") ? unit : null;
    }

    static string InterstitialUnit(out bool preview)
    {
        bool ios=Application.platform==RuntimePlatform.IPhonePlayer;
        preview=Debug.isDebugBuild;
        if (preview) return ios?"ca-app-pub-3940256099942544/4411468910":"ca-app-pub-3940256099942544/1033173712";
        if (interstitialUnitResolved) return cachedInterstitialUnit;
        interstitialUnitResolved=true;
#if UNITY_IOS && !UNITY_EDITOR
        if (DominoHasStoreReceipt()!=1) return cachedInterstitialUnit=null;
#endif
        var asset=Resources.Load<TextAsset>("RewardUnits");
        if (!asset) return cachedInterstitialUnit=null;
        RewardUnits config;
        try { config=JsonUtility.FromJson<RewardUnits>(asset.text); }
        catch (ArgumentException) { return cachedInterstitialUnit=null; }
        if (config==null || !config.production) return cachedInterstitialUnit=null;
        var unit=ios?config.interstitialIos:config.interstitialAndroid;
        if (string.IsNullOrEmpty(unit) || unit.StartsWith("ca-app-pub-3940256099942544/")) return cachedInterstitialUnit=null;
        return cachedInterstitialUnit=System.Text.RegularExpressions.Regex.IsMatch(unit,@"^ca-app-pub-[0-9]{16}/[0-9]{10}$") ? unit : null;
    }

    async void PreloadMatchEndAd()
    {
        if (!this || !Application.isMobilePlatform || matchEndAdLoading || matchEndAd!=null) return;
        var unit=InterstitialUnit(out _);
        if (unit==null || !ConsentInformation.CanRequestAds()) return;
        matchEndAdLoading=true;
        try
        {
            if (adsInitialization==null || adsInitialization.IsFaulted) adsInitialization=InitializeRewardAds();
            await adsInitialization;
            if (!this || !ConsentInformation.CanRequestAds() || matchEndAd!=null) return;
            var loaded=new TaskCompletionSource<InterstitialAd>();
            InterstitialAd.Load(unit,new AdRequest(),(value,failure)=>{
                if (!loaded.TrySetResult(failure==null?value:null) || failure!=null) value?.Destroy();
            });
            InterstitialAd ad;
            try { ad=await AwaitAd(loaded.Task); }
            finally { loaded.TrySetCanceled(); }
            if (!this || matchEndAd!=null) { ad?.Destroy(); return; }
            matchEndAd=ad;
        }
        catch (Exception) { }
        finally { matchEndAdLoading=false; }
    }

    async void ShowMatchEndAdThen(Action after)
    {
        if (rewardBusy) return;
        if (matchEndAd!=null && !matchEndAd.CanShowAd()) DisposeMatchEndAd();
        string key=(roomId??("offline-"+matchAdSeq))+":"+(Game?.Round??0);
        if (!Application.isMobilePlatform || Game?.MatchOver!=true || key==lastMatchAdKey ||
            matchEndAd==null || !matchEndAd.CanShowAd() || !ConsentInformation.CanRequestAds())
        {
            PreloadMatchEndAd();
            after?.Invoke();
            return;
        }
        var ad=matchEndAd;
        matchEndAd=null;
        lastMatchAdKey=key;
        rewardBusy=true;
        try
        {
            var closed=new TaskCompletionSource<bool>();
            ad.OnAdFullScreenContentClosed+=()=>closed.TrySetResult(true);
            ad.OnAdFullScreenContentFailed+=_=>closed.TrySetResult(false);
            ad.Show();
            await AwaitAd(closed.Task,120);
        }
        catch (Exception) { }
        finally
        {
            ad.Destroy();
            rewardBusy=false;
            if (this)
            {
                PreloadMatchEndAd();
                after?.Invoke();
            }
        }
    }

    void DisposeMatchEndAd()
    {
        matchEndAd?.Destroy();
        matchEndAd=null;
    }

    void RewardOffer(float x,float y)
    {
        if (!Application.isMobilePlatform || !InRewardShop(Session)) return;
        if (rewardOwner!=Session) { rewardOwner=Session; rewardMessage=null; }
        if (RewardUnit(out bool preview)==null) return;
        float width=privacyRequired?282:414;
        float left=privacyRequired?x-66:x;
        var button=Box("Optional reward",left,y,width,68,rewardBusy?Brass:Gold);
        if (!rewardBusy) Click(button,WatchReward);
        Label(rewardBusy?"Please wait…":preview?"Preview test ad":"Watch ad • +15 Coins",left,y+11,width-10,23,Dark,true);
        var caption=Label(rewardMessage??(preview?"Test only • no Coins":"5 per day • resets 00:00 UTC"),left,y-15,width-10,17,Dark,true);
        caption.enableAutoSizing=true;
        caption.fontSizeMin=12;
        if (privacyRequired)
        {
            var privacy=Box("Ad privacy",x+144,y,126,68,Velvet);
            Label("Ad privacy",x+144,y,122,19,Paper,true);
            if (!rewardBusy) Click(privacy,OpenAdPrivacy);
        }
    }

    static async Task<T> AwaitAd<T>(Task<T> task,int seconds=45)
    {
        if (await Task.WhenAny(task,Task.Delay(seconds*1000))!=task) throw new TimeoutException();
        return await task;
    }

    async void RestoreAdPrivacy()
    {
        if (!Application.isMobilePlatform || (RewardUnit(out _)==null && InterstitialUnit(out _)==null)) return;
        consentUpdate=RefreshAdPrivacy();
        await consentUpdate;
        if (!this) return;
        PreloadMatchEndAd();
        if (profileOpen || InRewardShop(Session)) Draw();
    }

    async Task<bool> RefreshAdPrivacy()
    {
        try
        {
            var updated=new TaskCompletionSource<FormError>();
            ConsentInformation.Update(new ConsentRequestParameters(),e=>updated.TrySetResult(e));
            var error=await AwaitAd(updated.Task);
            privacyRequired=ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
            return error==null;
        }
        catch (Exception) { return false; }
    }

    async void OpenAdPrivacy()
    {
        if (rewardBusy || !privacyRequired || !(profileOpen || InRewardShop(Session))) return;
        rewardBusy=true;
        try
        {
            var closed=new TaskCompletionSource<FormError>();
            ConsentForm.ShowPrivacyOptionsForm(e=>closed.TrySetResult(e));
            if (await AwaitAd(closed.Task,180)!=null) throw new InvalidOperationException();
            privacyRequired=ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
        }
        catch (Exception) { if (this) Notify("Privacy options unavailable. Please try again."); }
        finally
        {
            rewardBusy=false;
            if (this && (profileOpen || InRewardShop(Session))) Draw();
        }
    }

    async Task<bool> ConsentForReward(DominoSession owner)
    {
        if (consentUpdate==null || (consentUpdate.IsCompleted && !consentUpdate.Result))
            consentUpdate=RefreshAdPrivacy();
        if (!await consentUpdate || !InRewardShop(owner)) return false;
        bool asked=ConsentInformation.ConsentStatus==ConsentStatus.Required;
        var result=new TaskCompletionSource<FormError>();
        ConsentForm.LoadAndShowConsentFormIfRequired(e=>result.TrySetResult(e));
        var error=await AwaitAd(result.Task,180);
        privacyRequired=ConsentInformation.PrivacyOptionsRequirementStatus==PrivacyOptionsRequirementStatus.Required;
        // Never start an ad as a side effect of closing a consent or privacy form.
        if (error!=null || !ConsentInformation.CanRequestAds()) return false;
        if (asked) { rewardMessage="Tap again to watch"; return false; }
        return true;
    }

    static async Task InitializeRewardAds()
    {
        var initialized=new TaskCompletionSource<bool>();
        MobileAds.Initialize(status=>initialized.TrySetResult(status!=null));
        if (!await AwaitAd(initialized.Task)) throw new InvalidOperationException();
    }

    async void WatchReward()
    {
        var owner=Session;
        if (rewardBusy || !InRewardShop(owner)) return;
        rewardBusy=true;
        rewardMessage=null;
        Draw();
        RewardedAd ad=null;
        try
        {
            if (!await ConsentForReward(owner)) { rewardMessage??="Ads unavailable"; return; }
            if (!InRewardShop(owner)) return;
            var unit=RewardUnit(out bool preview);
            if (unit==null) return;
            string ticket=null;
            if (!preview)
            {
                var grant=await owner.AdReward(true);
                if ((int?)grant["remaining"]==0) { rewardMessage="Daily limit • resets 00:00 UTC"; return; }
                ticket=(string)grant["ticket"];
                if (string.IsNullOrEmpty(ticket) || (int?)grant["amount"]!=15) throw new InvalidOperationException();
            }
            if (!InRewardShop(owner)) return;
            if (adsInitialization==null || adsInitialization.IsFaulted) adsInitialization=InitializeRewardAds();
            await adsInitialization;
            if (!InRewardShop(owner) || !ConsentInformation.CanRequestAds()) return;
            var loaded=new TaskCompletionSource<RewardedAd>();
            RewardedAd.Load(unit,new AdRequest(),(value,failure)=>{
                if (!loaded.TrySetResult(failure==null?value:null) || failure!=null) value?.Destroy();
            });
            try { ad=await AwaitAd(loaded.Task); }
            finally { loaded.TrySetCanceled(); }
            if (ad==null || !ad.CanShowAd()) throw new InvalidOperationException();
            if (!InRewardShop(owner) || !ConsentInformation.CanRequestAds()) return;
            if (!preview) ad.SetServerSideVerificationOptions(new ServerSideVerificationOptions{CustomData=ticket});
            var closed=new TaskCompletionSource<bool>();
            ad.OnAdFullScreenContentClosed+=()=>closed.TrySetResult(true);
            ad.OnAdFullScreenContentFailed+=_=>closed.TrySetResult(false);
            // Only a signed server callback can credit the wallet.
            ad.Show(_=>{});
            if (!await AwaitAd(closed.Task,300)) throw new InvalidOperationException();
            if (preview) { rewardMessage="Test only • no Coins"; return; }
            rewardMessage="Awaiting verification";
            for (int i=0;i<6 && this && Session==owner;i++)
            {
                await Task.Delay(1500);
                if (!this || Session!=owner) return;
                var status=await owner.AdReward(false,ticket);
                if (!this || Session!=owner) return;
                if ((bool?)status["credited"]==true)
                {
                    rewardMessage="+15 Coins • "+(int)status["remaining"]+" left today";
                    if (!loading && InRewardShop(owner)) Wallet();
                    return;
                }
                if ((bool?)status["expired"]==true) break;
            }
            rewardMessage="Reward not verified yet";
        }
        catch (Exception) { rewardMessage="Unavailable • try again later"; }
        finally
        {
            ad?.Destroy();
            rewardBusy=false;
            if (InRewardShop(owner)) Draw();
        }
    }
}
