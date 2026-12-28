# Optional rewarded ads in Nia's Shop

Only signed-in mobile players using HTTPS can start an ad, from the home shop. No ad is preloaded on launch or shown at the table. Players can keep playing without watching.

## Build modes

- Development players use Google's sample rewarded units. The button says Preview test ad and does not grant Coins. Use a development build on a device for the preview.
- Release builds including internal store tracks hide the offer by default. Keep production false in Assets/Resources/RewardUnits.json until the full delivery path is ready. A missing platform unit disables the offer for that platform.
- Google Mobile Ads for Unity 11.8.0 is pinned in Packages as the official release tarball. It includes UMP. Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset contains the Android and iOS AdMob app IDs for this publisher. Development players still use Google sample ad units. RewardUnits.json takes each platform's full rewarded unit ID, not the app ID. The build checks the publisher against the app ID.

## Privacy and rollout

1. Configure Google Privacy & messaging for both apps. Review the public privacy policy and the Apple App Privacy and Google Play Data safety disclosures for the SDK, including ad identifiers, network information, interaction data and diagnostics. Review age and regional requirements for the actual audience before enabling ads.
2. UMP refreshes privacy status at launch without presenting a form or loading an ad. Required privacy options are available to guests and signed-in players in Profile. Consent forms appear only on request. A failed consent update or form, or a false CanRequestAds result, blocks ad requests. A required consent form never starts an ad on dismissal. The player must tap again. Ad privacy opens the UMP privacy options where required. Eligibility to request ads does not imply permission to personalize them.
3. Set the backend's allowed units and configure AdMob server-side verification for each real unit using the backend HTTPS origin and /api/webhooks/admob. Set the advertised reward to 15 Coins. Only the opaque ticket is sent as custom data. Never embed service credentials in a player.
4. Confirm the backend can verify callbacks, reconcile wallet balances and enforce five grants per UTC day. For pre-release validation with real unit IDs use Google-registered test devices, never live ad clicks. Verify completed, dismissed, no-fill, offline and duplicate callback scenarios. Test sign-out and leaving the shop during loading.
5. Leave production false in Git. For a verified store artifact, manually dispatch the individual Android or iOS workflow with store_ads_artifact checked and the upload checkbox cleared. Android also requires the production track. The temporary checkout enables ads only for that build. Never distribute this artifact to testers. Tags and the combined workflow leave ads disabled. TestFlight and devices missing a production receipt also suppress live iOS requests. Turning it off requires rebuilding the client. Disabling the backend unit allowlist also prevents new tickets and verification.

Google documentation for [Unity rewarded ads](https://developers.google.com/admob/unity/rewarded) and [UMP](https://developers.google.com/admob/unity/privacy).
