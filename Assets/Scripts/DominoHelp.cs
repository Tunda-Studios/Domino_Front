using TMPro;
using UnityEngine;

public sealed partial class LocalDominoTable
{
    bool helpOpen;
    int helpPage;
    string activeModeTip;
    bool tipsResetNotice;
    static readonly string[] ModeTipKeys = { "solo", "draw", "quick", "blitz", "private" };
    static string ModeTipPref(string mode) => "Cutthroat.ModeTip.v1." + mode;
    bool ModeTipSeen(string mode) => PlayerPrefs.GetInt(ModeTipPref(mode), 0) != 0;

    void DismissModeTip()
    {
        if (activeModeTip == null) return;
        PlayerPrefs.SetInt(ModeTipPref(activeModeTip), 1);
        PlayerPrefs.Save();
        activeModeTip = null;
        Draw();
    }

    void ResetModeTips()
    {
        foreach (string mode in ModeTipKeys)
            PlayerPrefs.DeleteKey(ModeTipPref(mode));
        PlayerPrefs.Save();
        activeModeTip = null;
        tipsResetNotice = true;
        Draw();
    }

    string ResolveModeTip()
    {
        string candidate = null;
        if (waiting)
        {
            if (quickRoom && blitz) candidate = "blitz";
            else if (quickRoom) candidate = "quick";
            else candidate = "private";
        }
        else if (Game != null && !finishing && !dealing)
        {
            if (!multiplayer && !ModeTipSeen("solo")) candidate = "solo";
            else if (Game.Seats < 4 && !ModeTipSeen("draw")) candidate = "draw";
            else if (multiplayer && quickRoom && !blitz && !ModeTipSeen("quick")) candidate = "quick";
        }
        return candidate != null && !ModeTipSeen(candidate) ? candidate : null;
    }

    void MaybeShowModeTip()
    {
        if (helpOpen || inboxOpen || profileOpen || gameSettings || friendsOpen || chatPanel || finishing || showroom || placementShop || clothesShop || rubyShop || editing >= 0 || accountScreen || HasRecap || error != null)
        {
            activeModeTip = null;
            return;
        }
        activeModeTip = ResolveModeTip();
        if (activeModeTip != null) ModeTipOverlay(activeModeTip);
    }

    void ModeTipOverlay(string mode)
    {
        string title;
        string[] points;
        switch (mode)
        {
            case "solo":
                title = "Solo Practice — Cut-Throat";
                points = new[]
                {
                    "Match either open end — tap or drag a highlighted tile to play.",
                    "Empty your hand (or hold the lowest pips on a locked board) to win the round.",
                    "First to " + ruleTargetWins + " round wins takes the match and earns Coins automatically."
                };
                break;
            case "draw":
                title = "Draw Mode (2–3 Players)";
                points = new[]
                {
                    "Unused tiles stay in the Boneyard stock (14 in 2-player, 7 in 3-player).",
                    "When no tile in your hand matches, tap Draw until a tile fits or the stock runs out.",
                    "First player to reach " + ruleTargetWins + " round wins takes the match."
                };
                break;
            case "quick":
                title = "4-Player Quick Match";
                points = new[]
                {
                    "All 28 tiles are dealt — there is no Boneyard, so you Pass if blocked.",
                    "Live 4-player Cut-Throat with real opponents only (no bots) and " + FormatDuration(ruleQuickSeconds) + " per turn.",
                    "First to " + ruleTargetWins + " round wins takes the match — anyone with 0 wins gets sixed."
                };
                break;
            case "blitz":
                title = "Blitz — " + FormatDuration(ruleBlitzSeconds) + " Turns";
                points = new[]
                {
                    "Fast-paced 4-player Cut-Throat with only " + FormatDuration(ruleBlitzSeconds) + " per turn.",
                    "Watch the top countdown clock — running out of time forfeits the match.",
                    "All 28 tiles are dealt with zero bots; first to " + ruleTargetWins + " round wins takes it."
                };
                break;
            default:
                title = "Private Room with Friends";
                points = new[]
                {
                    "Tap Copy code or Invite friends to fill the open seats at your table.",
                    "Once every seat is filled, the host taps Start match to deal round 1.",
                    "Use the table Chat button anytime while waiting or during the match."
                };
                break;
        }

        counter = null;
        var shade = Box("Tip shade", 0, 0, w + 40, h + 40, new Color(0, 0, 0, .72f));
        shade.raycastTarget = true;
        counter = Node("Mode tip", 0, 0, 0, 0);
        counter.localScale = Vector3.one * Mathf.Min(1f, (w - 40f) / 820f, (h - 40f) / 560f);
        Box("Tip rim", 0, 0, 808, 528, Brass);
        Box("Tip panel", 0, 0, 800, 520, Dark);
        Label("FIRST-TIME TIP", 0, 224, 720, 18, Gold, true);
        var heading = Label(title, 0, 178, 740, 34, Paper, true);
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 20;
        heading.fontSizeMax = 34;
        float[] rowY = { 86f, -4f, -94f };
        for (int i = 0; i < points.Length && i < rowY.Length; i++)
        {
            Box("Tip row " + i, 0, rowY[i], 740, 78, Velvet);
            var text = Label(points[i], 0, rowY[i], 704, 21, Paper);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.rectTransform.sizeDelta = new Vector2(704, 70);
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = 21;
        }
        HomeButton("Full rules", -155, -202, 236, Velvet, Paper, () => { DismissModeTip(); OpenHelp(); });
        HomeButton("Got it", 155, -202, 260, Gold, Dark, DismissModeTip);
        counter = null;
    }

    void OpenHelp()
    {
        if (loading || finishing) return;
        helpOpen = true;
        helpPage = 0;
        Draw();
    }

    void CloseHelp()
    {
        helpOpen = false;
        Draw();
    }

    void HelpScreen()
    {
        Box("Help rim", 0, 0, 868, 748, Brass);
        Box("Help panel", 0, 0, 860, 740, Dark);
        Label("How to play   /   Cut-Throat", -90, 308, 620, 34, Gold, true);
        HomeButton("Done", 318, 308, 160, Mint, Dark, CloseHelp);

        HomeButton("Rules", -155, 228, 280, helpPage == 0 ? Gold : Velvet, helpPage == 0 ? Dark : Paper, () => { helpPage = 0; Draw(); });
        HomeButton("Modes & Shop", 155, 228, 280, helpPage == 1 ? Gold : Velvet, helpPage == 1 ? Dark : Paper, () => { helpPage = 1; Draw(); });

        int minTimer = rulePrivateTimers[0], maxTimer = rulePrivateTimers[0];
        foreach (int t in rulePrivateTimers) { if (t < minTimer) minTimer = t; if (t > maxTimer) maxTimer = t; }
        string[] lines = helpPage == 0
            ? new[]
            {
                "GOAL: First player to reach " + ruleTargetWins + " round wins takes the match." + (ruleTargetWins == 6 ? " Anyone finishing with 0 wins gets 'sixed'." : ""),
                "OPENING: On round 1, the highest double opens (Double-6 in 4-player games). Round winners open the next round with any tile.",
                "PLAYING: Match either open end of the board. Tap or drag a highlighted tile to place it.",
                "4-PLAYER BLOCK vs DRAW: 4-player rooms deal all 28 tiles (pass if blocked). 2-3 player rooms draw from stock until a tile fits.",
                "LOCKED BOARD: If no one can play, the lowest pip total wins ONLY if they already have 1+ win; with 0 wins the round is void."
            }
            : new[]
            {
                "QUICK MATCH & BLITZ: Public 4-player block rooms with zero bots. Quick Match gives " + FormatDuration(ruleQuickSeconds) + "/turn; Blitz gives " + FormatDuration(ruleBlitzSeconds) + "/turn.",
                "PRIVATE ROOMS & FRIENDS: Host 2, 3, or 4 player rooms with custom turn timers (" + FormatDuration(minTimer) + " up to " + FormatDuration(maxTimer) + "), copy the room code, or invite friends.",
                "MY TABLES: Switch between all your active or waiting live rooms anytime from Home or Lobby.",
#if DOMINO_RUBIES
                "COINS & RUBIES: Earn Coins from completed rounds (+bonus for wins) and Daily Sign-in. Unlock themes, outfits, and finishers in Shop.",
#else
                "COINS: Earn Coins from completed rounds (+bonus for wins) and Daily Sign-in. Unlock tile sets, placements, outfits, and finishers in Shop.",
#endif
                "CUSTOM AVATAR: Signed-in players can customize skin, hair, and outfits in Profile -> Character & clothes; finishers feature your look."
            };

        for (int i = 0; i < lines.Length; i++)
        {
            float y = 130 - i * 98;
            Box("Rule row " + i, 0, y, 790, 84, Velvet);
            var text = Label(lines[i], 0, y, 756, 21, Paper);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.rectTransform.sizeDelta = new Vector2(756, 76);
            text.enableAutoSizing = true;
            text.fontSizeMin = 15;
            text.fontSizeMax = 21;
        }
        Label("Press Esc or Done to return", 0, -326, 760, 20, Mint);
    }
}
