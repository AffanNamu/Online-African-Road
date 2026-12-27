# The phone apps: Android and iPhone

Asked for by the owner on 2026-12-26: "we should build the Android version and iOS version, all of them in GitHub Actions", the way EleagueHub3 does it. It is the same game and the same C# as the web page.

## How it works
`.github/workflows/phones.yml` (branch `work/phone-apps`):

| Step | Where | What comes out |
|---|---|---|
| models, vehicles, road pictures, icon | Linux | the content both apps need, made from the code |
| **Android app (Unity)** | Linux, one Unity licence shared with every other build | `African-Roads-Online-TEST-<number>.apk`, one file a phone opens without unzipping; with the owner's key also the `.aab` for Google Play |
| the app on a pretend Android phone | Linux | pictures and checks: it installs, opens, shows the sign-in, drives with a thumb, comes back after leaving |
| **iPhone project (Unity)** | Linux, the same licence | an Xcode project (Unity on Linux makes the project; only a Mac makes the app) |
| iPhone app | GitHub's Mac | the app without a signature; with the owner's Apple files a signed `.ipa` |
| the app on a pretend iPhone | GitHub's Mac | pictures and checks |

Pictures and sizes are published on the branch `ci-phones`. Marks in a commit message: `[android only]`, `[iphone only]`, `[testflight]`.

* **Settings** are code: `Assets/_Project/Scripts/Editor/PhoneBuild.cs`. Landscape, Android 8 or newer, iOS 15 or newer, 64-bit, OpenGL ES 3 (Vulkan later, once a real phone has shown it draws the same), made for Android 16 (API 36, which Google Play asks for since 31 August 2026).
* **Only in the apps**: `Game/PhoneApp.cs`. The screen stays on while driving. A TEST app shows one small line (number, how long it took to open, pictures a second); an app whose ID does not end in `.test` has no such line.
* **Test addresses** (`aro-test://`) exist only in the app for the pretend phones, never in the one people install.

## What comes from EleagueHub3
The same way of working: built, signed and numbered by GitHub; the run number is the app's number, so it always goes up; keys only as GitHub secrets, with the same names; the check for Android's 16 KB pages; a macOS 26 machine with Xcode 26, because Apple refuses older ones. Different here: Unity makes the apps, so there is no Flutter, CocoaPods or Gradle file to keep; and nothing goes to TestFlight by itself. **EleagueHub3's keys and app ID are not used.**

## What only the owner can add
GitHub: repository settings, Secrets and variables, Actions. Never in a message.

| Name | Kind | For |
|---|---|---|
| `PHONE_APP_ID` | variable | the app's lasting ID, for example `com.africanroadsonline.game`. It can never change after the first upload to a store. Until then the TEST ID `com.africanroadsonline.test` is used |
| `KEYSTORE_B64`, `STORE_PASSWORD`, `KEY_ALIAS`, `KEY_PASSWORD` | secrets | the Android signing key |
| `IOS_DIST_CERT_P12_B64`, `IOS_DIST_CERT_PASSWORD`, `IOS_PROVISION_PROFILE_B64` | secrets | Apple signing; the team and the profile's name are read out of the profile |
| `ASC_API_KEY_ID`, `ASC_API_ISSUER_ID`, `ASC_API_KEY_P8_B64` | secrets | sending to TestFlight |

And the accounts: an app entry in the Google Play Console, an app ID and an app entry at Apple.

## Measured (build 3, 2026-12-27)
Android: 149 MB to download. iPhone: 145 MB, 356 MB on the phone. On the pretend Android phone the app opens in 3 to 5 seconds and uses about 480 MB of memory while driving; eight first starts after installing and ten more starts in a row all worked. Three earlier first starts, made while the pretend phone itself was still starting, ended at once; the cause is not proven. The pretend phones say nothing about speed on a real one.
Pictures are stored as ASTC 6 x 6: 126 MB in memory form instead of 219 MB, though the download grew by 10 MB.
Known: on a very slow phone the default Lagos start (a bridge) can be released before its deck is built, and the car falls into the lagoon (`no ground after 10s`).

## Costs
GitHub's standard machines, Macs included, are free for a public repository. Unity Personal covers Android and iOS (up to 200,000 US dollars of income and funding in twelve months). The stores ask their own fees.

## Not there yet
* Sign-in with Google or Apple inside the app (it works on the web page only; email and password work). It needs a return address allowed in the live sign-in service: the owner's yes.
* Music on the car's screen: the player is made for a browser (`CarMusic`), an app needs its own.
* Paying inside the app must go through Google's and Apple's own payment, whatever the web page uses.
* Real speed, heat, battery and tilting: only a real phone shows them.
