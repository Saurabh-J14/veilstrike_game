# 05 – Google Play Store Checklist

## Account
- [ ] Google Play Console developer account (one-time US$25). Choose **Organization** if you have a registered business (D-U-N-S number): this skips the 12-tester rule.
- [ ] Identity verification done.
- [ ] **Personal accounts** created after Nov 2023: a closed test with **at least 12 testers opted in for 14 continuous days** is required before production.

## Build
- [ ] Android App Bundle (`.aab`), IL2CPP, **ARM64**.
- [ ] Target API level = the level Google currently requires (Unity: "Automatic (highest installed)").
- [ ] Package name final (`com.yourstudio.veilstrike`).
- [ ] Bundle Version Code incremented on **every** upload.
- [ ] Play App Signing ON; upload keystore backed up.
- [ ] Download size: AAB base under 200 MB. Use **Play Asset Delivery** (Unity Addressables + PAD) for big chapters.
- [ ] Tested on a low-end (3–4 GB RAM), mid-range and high-end phone.

## Store listing
- [ ] App name (≤30 chars), short description (≤80), full description (≤4000)
- [ ] Icon 512×512 PNG
- [ ] Feature graphic 1024×500
- [ ] 4–8 phone screenshots (landscape), optional 7"/10" tablet screenshots
- [ ] Optional YouTube trailer
- [ ] Category: Game > Action. Tags: Shooter, Stealth

## Policy & compliance
- [ ] **Privacy policy URL** (free hosting on GitHub Pages or Google Sites works)
- [ ] **Data safety** form (what data the app collects; include the SDKs: Unity Analytics, ads, UGS)
- [ ] **Content rating** questionnaire (IARC). Realistic gun violence usually rates Teen / PEGI 12–16.
- [ ] **Target audience**: 13+ or 18+. **Not** under 13, to avoid the Families policy requirements for a shooter.
- [ ] Ads declaration (yes/no)
- [ ] Government apps / news / health declarations: no
- [ ] Original IP: no trademarked game names, logos, maps, characters or music from other games. Real gun brand names also need licenses, so use fictional names.
- [ ] All assets licensed for commercial use. Meshy: check your plan allows commercial use; free-tier models may carry license limits. Keep a `Docs/Licenses.md` with every asset's source.

## Monetization (if used)
- [ ] Payments profile in the Play Console
- [ ] Unity IAP products created with matching IDs in the Play Console
- [ ] Rewarded ads: test ads only during development, never click your own live ads

## Quality bars (Android vitals)
- [ ] Crash rate < 1.09%, ANR rate < 0.47%
- [ ] Holds 30 FPS minimum on low-end devices; graphics quality setting available
- [ ] Handles the app going to the background (auto-save is already in `GameBootstrap`)
- [ ] Back button shows a pause menu instead of exiting instantly
