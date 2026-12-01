# Microsoft Store listing: Pigpen v1.0

**Status:** v1.0.0 submitted 1 December 2026, awaiting certification.

Paste-ready text for Partner Center (English, United States/United Kingdom). Limits noted in brackets.

Wording rules from the brief:
- Say "copy text from anything you can see".
- Never say bypass, unlock, or "get around" any protection.
- Don't mention handwriting until v1.1 ships.

---

## Product name

Pigpen: Copy Text from Screen

## Short description
[Shown above the fold on some surfaces. Keep under ~270 characters.]

Copy text from anything you can see. Press a hotkey or click the taskbar icon, drag a box over any text on screen, and it's on your clipboard, tidied up and ready to paste. Free, private and fully offline.

## Description
[Up to 10,000 characters.]

Copy text from anything you can see: screenshots, scanned documents, images, photos, videos, slides, error messages, and apps that show text you can't select.

Just yoink it. Press Win+Shift+Q or click Pigpen on your taskbar, drag a box over the text, and it's on your clipboard. There's no window to manage and nothing to save. Paste it wherever you need it.

TIDIED UP, NOT JUST COPIED
Text from a screen usually arrives in a mess: sentences broken across lines, hyphenated words split in two, stray spaces everywhere. Pigpen fixes all of that for you. It rejoins broken lines, mends hyphenated words, collapses extra spaces, and keeps real paragraph breaks and bullet points, so what you paste looks like what you saw.

ONE CLICK AWAY
Pin Pigpen to your taskbar and a single click starts a grab. No menus, no windows. Prefer the keyboard? Press Win+Shift+Q, or choose your own shortcut in Settings.

PRIVATE BY DESIGN
Everything happens on your PC, using the text recognition built into Windows. Pigpen makes no network connections, has no account and no telemetry, and collects nothing. By default your grabs stay out of Windows clipboard history and cloud clipboard sync.

HISTORY, ONLY IF YOU WANT IT
Turn on history to find and re-copy earlier grabs. It's off until you choose it, encrypted on your PC, and deleted automatically after 7 days (or 1 day, 30 days, or never: your choice). Pause it from the tray menu whenever you like.

SMALL AND SIMPLE
A tiny download that lives quietly in your system tray. Light and dark themes follow your Windows setting. And if you like, an optional little oink lets you know each grab worked.

Good to know:
- Pigpen needs Windows 11.
- Pigpen reads English text. It uses the Windows English text recognition pack, which most English versions of Windows already have. If it's missing, Pigpen shows you how to add it.
- Some apps hide their content from screenshots (it shows up black). Pigpen can't read text from those.

## Product features
[Up to 20 items, 200 characters each.]

1. Copy text from anything you can see: images, screenshots, scans, videos, slides and apps
2. One click on the pinned taskbar icon starts a grab
3. Global hotkey (Win+Shift+Q by default), customisable in Settings
4. Smart clean-up: rejoins broken lines, fixes hyphenated words, keeps paragraphs and bullets
5. "Copied 42 words" confirmation that never gets in your way
6. Works across multiple monitors, including different display scaling
7. Fully offline: no network connections, no account, no telemetry
8. Grabs kept out of Windows clipboard history and cloud sync by default
9. Optional, encrypted history with search, one-click re-copy and auto-delete
10. Light and dark themes that follow Windows
11. Optional oink sound on each grab
12. Starts with Windows if you want it to

## Search terms
[Up to 7 terms, 30 characters each, 21 words in total.]

1. copy text from screen
2. OCR
3. image to text
4. screenshot to text
5. text extractor
6. extract text from image
7. screen OCR

## Category

Productivity (subcategory: none)

## Privacy policy URL

https://gist.github.com/tee-uk1/684d1ac674f8771a31916009fed31e77

A public gist of `docs/privacy.md`. If the policy changes, update the gist too.

## Copyright and trademark info

© 2026 10xT

## Developed by

10xT (the "Published by" line comes from the Partner Center account: 10xTrav)

## Additional license terms

(Leave blank to use the standard Microsoft Store terms.)

## Screenshots
[1366×768 or larger, PNG. Up to 10. Captions up to 200 characters.]

Ready-made in `art/store-screenshots/` (2560×1440 PNG). Upload them in this order and paste each caption:

1. `1-drag-a-box.png`: "Drag a box over any text you can see."
2. `2-copied.png`: "Tidied up and on your clipboard, ready to paste."
3. `3-history.png`: "Optional, encrypted history. Click any grab to copy it again."
4. `4-settings-dark.png`: "Your hotkey, your theme, your privacy choices."
5. `5-welcome.png`: "Try it in seconds, no account needed."

To regenerate them (after UI changes), build Debug and run `Pigpen.exe --store-screenshots <folder>`. It takes over the primary monitor for about 15 seconds, uses made-up sample text and a throwaway data folder, and exits. The code is in `src/Pigpen/Debugging/StoreScreenshots.cs` and is left out of Release builds.

## Store logos

In `art/store-logos/`, rendered from `art/Pigpen.svg`. All are optional; without them the Store uses the package icons.

- **2:3 Poster art:** `poster-art-1440x2160.png`
- **1:1 Box art:** `box-art-2160x2160.png`
- **1:1 App tile icon:** `app-tile-icon-300x300.png`

## Age rating questionnaire

No user-generated content shared with others, no communication features, no purchases, no location, no data collection. This should come out as 3+ / Everyone.

## Restricted capabilities (Submission options)

Partner Center asks why the package declares `runFullTrust`. Text used for v1.0:

> Pigpen is a WPF desktop app (.NET) packaged as MSIX. runFullTrust is required for all packaged desktop (Win32) apps. It lets Pigpen run as a normal desktop process so it can show its tray icon, register the user's chosen global hotkey, capture the screen when the user drags a box, and copy the recognised text to the clipboard. Pigpen makes no network connections and collects no data.
