using System;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

public sealed partial class LocalDominoTable
{
    bool inboxOpen, inboxLoading, inboxFailed;
    int inboxRequest, inboxPage;
    JArray inboxGames;

    bool InboxCurrent(DominoSession source,int req) =>
        this && inboxOpen && source==Session && req==inboxRequest;

    async void OpenInbox()
    {
        if (Session == null || finishing || (inboxOpen && inboxLoading)) return;
        var source = Session;
        int req = ++inboxRequest;
        inboxOpen = true;
        inboxLoading = true;
        inboxFailed = false;
        inboxPage = 0;
        inboxGames = null;
        Draw();
        try
        {
            var list = await source.Inbox();
            if (!InboxCurrent(source,req)) return;
            var active = new JArray();
            foreach (var g in list)
            {
                string status = (string)g["status"];
                if (status == "in_progress" || status == "waiting")
                    active.Add(g);
            }
            inboxGames = active;
        }
        catch (Exception)
        {
            if (InboxCurrent(source,req)) inboxFailed = true;
        }
        finally
        {
            if (InboxCurrent(source,req))
            {
                inboxLoading = false;
                Draw();
            }
        }
    }

    void CloseInbox()
    {
        inboxOpen = inboxLoading = false;
        inboxRequest++;
        Draw();
    }

    async void OpenInboxRoom(string id)
    {
        var source=Session;
        if(!inboxOpen || inboxLoading || source==null)return;
        if(source.Queued && id!=source.Id){Notify("Stop Queue before opening another table.");return;}
        int req=++inboxRequest;
        if(source.Busy){
            inboxLoading=true;
            Draw();
            while(InboxCurrent(source,req) && source.Busy)await System.Threading.Tasks.Task.Yield();
            if(!InboxCurrent(source,req))return;
        }
        browsingLobby=inboxLoading=inboxOpen=home=rooms=false;
        if(!source.Queued){
            // Never show the previous match or its controls while the new room loads.
            Game=null;
            selected=null;
            waiting=expired=false;
            error=null;
            source.OpenRoom(id);
        }
        Draw();
    }

    const int MaxActiveGames = 5;

    void InboxScreen()
    {
        Box("Inbox rim", 0, 0, 868, 756, Brass);
        Box("Inbox panel", 0, 0, 860, 748, Dark);
        HomeButton("< Back", -340, 312, 152, Velvet, Paper, CloseInbox);
        int activeCount = inboxGames != null ? inboxGames.Count : 0;
        string header = inboxLoading ? "My tables" : "My tables  (" + activeCount + " / " + MaxActiveGames + ")";
        Label(header, -20, 312, 420, 34, Gold, true);
        HomeButton("Refresh", 322, 312, 152, Velvet, Paper, inboxLoading ? null : OpenInbox);
        // Subscription upsell (disabled for v1.0 — uncomment when subscriptions launch):
        // if (!inboxLoading && activeCount >= MaxActiveGames)
        //     HomeButton("Unlock more tables", 0, -330, 300, Gold, Dark, OpenSubscription);

        if (inboxLoading)
        {
            Label("Loading your active tables...", 0, 20, 760, 28, Mint);
            return;
        }
        if (inboxFailed)
        {
            Label("Could not load your active tables.", 0, 44, 760, 28, Paper);
            HomeButton("Retry", 0, -42, 220, Gold, Dark, OpenInbox);
            return;
        }
        if (inboxGames == null || inboxGames.Count == 0)
        {
            Label("No active or waiting tables.", 0, 48, 760, 28, Paper, true);
            Label("Start a Local Game, Quick Match, Blitz, or Private room from Lobby.", 0, -4, 760, 22, Mint);
            HomeButton("Open Lobby", 0, -92, 260, Gold, Dark, () =>
            {
                inboxOpen = false;
                home = false;
                rooms = true;
                browsingLobby = true;
                openDropdown = -1;
                Draw();
            });
            return;
        }

        const int perPage = 5;
        int totalPages = Mathf.Max(1, (inboxGames.Count + perPage - 1) / perPage);
        inboxPage = Mathf.Clamp(inboxPage, 0, totalPages - 1);
        int start = inboxPage * perPage;
        int end = Mathf.Min(inboxGames.Count, start + perPage);

        for (int i = start; i < end; i++)
        {
            var g = (JObject)inboxGames[i];
            int row = i - start;
            float y = 200 - row * 106;
            string id = (string)g["_id"];
            string status = (string)g["status"];
            bool myTurn = (bool?)g["myTurn"] ?? false;
            bool isQuick = (bool?)g["quick"] ?? false;
            bool isPractice = (bool?)g["practice"] ?? false;
            string rule = (string)g["matchRule"] ?? "first_to_6";
            string ruleLabel = rule == "teams" ? "2v2 Teams" : rule == "cutthroat" ? "Cut-Throat" : "First to " + ruleTargetWins;
            int seconds = (int?)g["turnSeconds"] ?? 86400;
            int round = (int?)g["roundNumber"] ?? 0;
            int count = (int?)g["playersCount"] ?? 1;
            int cap = (int?)g["maxPlayers"] ?? 4;
            var opps = g["opponentNames"]?.ToObject<string[]>() ?? Array.Empty<string>();
            string versus = isPractice
                ? (opps.Length > 0 ? "Local  vs " + string.Join(", ", opps) : "Local game (vs Bots)")
                : (opps.Length > 0 ? "vs " + string.Join(", ", opps) : "Waiting for opponents");
            string tag = isQuick ? (seconds == ruleBlitzSeconds ? "Blitz" : "Quick") : "Private";
            string detail = isPractice
                ? "Local (vs Bots)   /   " + ruleLabel + "   /   Round " + round
                : status == "waiting"
                    ? tag + "   /   " + count + " of " + cap + " seated"
                    : tag + "   /   " + ruleLabel + "   /   Round " + round;

            Box("Inbox row " + row, 0, y, 796, 92, Velvet);
            Color badgeFill = isPractice ? new Color32(28, 108, 104, 255) : myTurn ? Gold : status == "waiting" ? Mint : Dark;
            Color badgeInk = isPractice ? Paper : (myTurn || status == "waiting") ? Dark : Mint;
            string badgeText = isPractice ? "LOCAL" : myTurn ? "YOUR TURN" : status == "waiting" ? "WAITING" : "LIVE";
            Box("Badge " + row, -310, y, 148, 42, badgeFill);
            Label(badgeText, -310, y, 142, 18, badgeInk, true);

            var title = Label(versus, -12, y + 17, 420, 23, Paper, true);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.richText = false;
            title.overflowMode = TextOverflowModes.Ellipsis;

            var sub = Label(detail, -12, y - 18, 420, 19, Mint);
            sub.alignment = TextAlignmentOptions.MidlineLeft;

            HomeButton(id == Session.Id ? "Current" : "Open", 304, y, 152, myTurn ? Gold : Mint, Dark, () => OpenInboxRoom(id));
        }

        if (totalPages > 1)
        {
            HomeButton("< Prev", -220, -322, 160, Velvet, Paper, () => { inboxPage = Mathf.Max(0, inboxPage - 1); Draw(); });
            Label("Page " + (inboxPage + 1) + " of " + totalPages, 0, -322, 220, 21, Mint, true);
            HomeButton("Next >", 220, -322, 160, Velvet, Paper, () => { inboxPage = Mathf.Min(totalPages - 1, inboxPage + 1); Draw(); });
        }
        else
        {
            Label(inboxGames.Count + (inboxGames.Count == 1 ? " active room" : " active rooms"), 0, -322, 420, 20, Mint);
        }
    }
}
