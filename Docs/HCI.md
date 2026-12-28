# HCI principles in CloudOps

This page shows which principles of human-computer interaction (HCI) the game follows and where to see each one. The first ten are Jakob Nielsen's usability heuristics. The other three cover speed of use, choice and accessibility.

## Overview

| # | Principle | Best place to see it |
| :---: | :--- | :--- |
| 1 | [Visibility of system status](#1-visibility-of-system-status) | Top bar, "Autosaved" notice, loading screen |
| 2 | [Match with the real world](#2-match-between-the-system-and-the-real-world) | Cables, packets, prices, service names |
| 3 | [User control and freedom](#3-user-control-and-freedom) | `Esc`, undo, "Keep this display setting?" |
| 4 | [Consistency and standards](#4-consistency-and-standards) | Same buttons, colours and question box everywhere |
| 5 | [Error prevention](#5-error-prevention) | Questions before losing something, green / red preview |
| 6 | [Recognition rather than recall](#6-recognition-rather-than-recall) | Keys shown on buttons, tooltips, legend |
| 7 | [Flexibility and efficiency](#7-flexibility-and-efficiency-of-use) | Hotkeys, your own keys, menus without a mouse |
| 8 | [Aesthetic and minimalist design](#8-aesthetic-and-minimalist-design) | Main menu, details only on demand |
| 9 | [Help users recover from errors](#9-help-users-recognise-understand-and-recover-from-errors) | "What to try" after a defeat |
| 10 | [Help and documentation](#10-help-and-documentation) | Tutorial, guide, briefings |
| 11 | [Fitts's law](#11-fittss-law-size-and-distance) | Large main buttons |
| 12 | [Hick's law](#12-hicks-law-number-of-choices) | Three modes, services unlocked per level |
| 13 | [Accessibility](#13-accessibility) | Settings > Accessibility |

## Five-minute demonstration

1. **Main menu:** press `↓`. A white frame shows where the keyboard is, and the keys are listed at the bottom right *(7, 6)*.
2. **Quit:** move to QUIT and press `Enter`. The question starts on the safe answer. Press `Esc` *(5, 3)*.
3. **Settings > Accessibility:** turn on the colour-blind friendly colours and watch the preview. Set the size to LARGE *(13, 1)*.
4. **Campaign > Level 1:** point out the loading screen and the briefing *(1, 10)*. Start the level without the tutorial.
5. **In the level:** place a Traffic Generator and a Storage, then try to connect the Traffic Generator straight to Storage. The game refuses and says why *(5, 9)*. Press `Ctrl` + `Z` to take back the last placement *(3)*.
6. **Pause menu (`Esc`):** the keys are printed on the buttons. Press RESTART and read what would be lost *(6, 5)*.
7. **Survival:** build a small network. After a minute, "Autosaved" appears under the game's name *(1)*.

---

## 1. Visibility of system status
*Always show what is going on.*

- The top bar shows money, traffic, success rate, reputation and speed at all times.
- Each service has a bar for how full its queue is. Cables change colour before a service fails.
- Changing scenes shows what is loading, so a click never seems to do nothing.
- "Autosaved" appears under the game's name after every autosave.
- The finances & metrics panel (`M`) shows how money and performance developed over the whole game.
- Saving, deleting and changing a key are confirmed in words on the same screen.
- Every action has a sound, and a refused action sounds different from one that worked.

![The game with status bar, traffic legend and node inspector](HCI/game.jpg)

## 2. Match between the system and the real world
*Use words and pictures people know.*

- Services are objects connected by cables, and requests visibly travel along them.
- Resources are money: prices, income and running costs.
- The service names are the ones used in real cloud systems, each explained in one plain sentence.

## 3. User control and freedom
*Offer a way out of every situation.*

- `Esc` cancels, closes or resumes. The bottom right corner of every menu says what it does there.
- `Ctrl` + `Z` undoes placing, wiring and upgrading.
- The game can be paused at any time, and building goes on while it is paused.
- A new display setting changes back after 12 seconds unless it is kept, in case the picture is unusable.
- The tutorial can be skipped at any step.

## 4. Consistency and standards
*The same thing looks and works the same everywhere.*

- Green moves forward, dark red leaves or destroys, blue marks what is selected.
- Every question uses the same box: safe answer on the left, action on the right, named after what it does.
- Each request type has the same shape and colour on the cables, in the legend, in the guide and in the menu.
- Settings and guide are the same screens in the main menu and in the game.

## 5. Error prevention
*Stop mistakes before they happen.*

- The game asks before anything is lost, and says what: restarting or leaving a level, overwriting, loading or deleting a save, starting over an autosave, resetting all keys.
- It does **not** ask when nothing is lost, for example when leaving a Survival game that has just saved itself. Too many questions teach people to click without reading.
- Early warnings say what will break and in how many seconds, with a button that prevents it.
- The placement preview is green where building is allowed and red where it is not.
- Services that a level does not allow are marked LOCKED, and locked levels say how to open them.

![The question before restarting a level](HCI/confirm-restart.jpg)
![The question before replacing an autosave](HCI/confirm-new-game.jpg)

## 6. Recognition rather than recall
*Show it instead of making people remember it.*

- Keys are shown on the build dock, in the pause menu, in tooltips and at the bottom right of every menu. They follow the player's own key choices.
- A legend explains the packet shapes during the game.
- Saved games list wave, time, money and size, so nobody has to remember which slot was which.

![The pause menu with keys on the buttons](HCI/pause-menu.jpg)

## 7. Flexibility and efficiency of use
*Easy for beginners, fast for experts.*

- Everything in the menus works with the mouse alone or the keyboard alone (arrow keys or `Tab`, `Enter`, `Esc`).
- Every service has a hotkey, and every key can be changed.
- The game runs at 0.5x to 3x speed.
- Sandbox has ready-made traffic mixes next to the detailed sliders.

![Choosing a level with the keyboard](HCI/levels.jpg)

## 8. Aesthetic and minimalist design
*Leave out what is not needed right now.*

- The main menu has three modes and three small buttons.
- Details of a service appear when it is clicked. The incident list and the attack counters appear only where they matter.
- Repeated messages are merged into one with a counter.

![The main menu](HCI/main-menu.jpg)

## 9. Help users recognise, understand and recover from errors
*Say what went wrong and what to do next, in plain words.*

- A refused cable explains the reason and suggests a service to put in between.
- The first attack of each kind that gets in names the service that stops it.
- After a defeat, "What to try" gives advice that fits the cause: too many attacks, no money, no time, or lost requests.

![The game over screen with advice](HCI/game-over.jpg)

## 10. Help and documentation
*Put help where it is needed.*

- All six levels have a tutorial that points at the next step in the running game.
- The guide (`H`) covers the basics, requests, attacks, all services and six networks to copy.
- Every level starts with a briefing: goals, budget and a tip.

![The mission briefing](HCI/briefing.jpg)
![The guide](HCI/guide.jpg)

## 11. Fitts's law (size and distance)
*Large, close targets are quicker to hit.*

- The most used buttons are the largest: the mode buttons in the main menu are three times as wide as GUIDE, SETTINGS and QUIT, and over 50% higher.
- Sliders react over their whole height, not only on the thin bar.
- The build dock lies along the bottom edge of the screen.

## 12. Hick's law (number of choices)
*Fewer choices are quicker to decide between.*

- Early levels offer only a few of the 17 services. Later levels add more.
- Settings, guide and sandbox controls are split into tabs.

## 13. Accessibility
*Usable for as many people as possible.* Found in Settings > Accessibility.

- **Interface size:** small, normal or large. It is limited to what fits the window.
- **Colour-blind friendly colours:** blue, yellow and dark orange instead of green, amber and red. Shapes and words carry the same information.
- **Reduce motion:** no blinking, pulsing, sparks or fades.
- **Contrast:** panel texts and button labels have at least 4.5:1 against their background, the usual minimum (WCAG AA). Locked and disabled items are dimmer on purpose.

![The accessibility settings](HCI/accessibility.jpg)
![Both colour sets, and how they look with green blindness](HCI/colour-blind.jpg)

---

## How it was checked

- **Automatic tests** in a built game went through the menus by keyboard, opened each question, cancelled and confirmed it, and checked that all text fits. They ran at 1920 x 1080 in normal and large size, and in a 1720 x 720 window.
- **Contrast** was calculated from the colours in the code. This found white labels on green buttons at only 3.1:1, so those buttons were made darker.
- **Colour blindness** was simulated. The table shows how different "good" and "bad" look (CIELAB distance, higher is better):

| Vision | Normal colours | Colour-blind friendly |
| :--- | :---: | :---: |
| Full colour vision | 119 | 118 |
| Red-blind | 24 | 99 |
| Green-blind | 32 | 111 |
| Blue-blind | 131 | 112 |

## Known limits

- It has not been tested with real users yet. The plan for a short test with five people is ready: [UserTest.md](UserTest.md).
- Building the network needs a mouse. Only the menus work entirely by keyboard.
- Selling a service can't be undone.
- Not every event has a sound of its own. Nothing is told by sound alone, though: everything heard is also shown.

## Where it is in the code

| Part | File |
| :--- | :--- |
| Question box | [ConfirmDialog.cs](../Assets/Scripts/ConfirmDialog.cs) |
| Menus by keyboard, key hints | [MenuNavigator.cs](../Assets/Scripts/MenuNavigator.cs) |
| Loading screen | [SceneLoader.cs](../Assets/Scripts/SceneLoader.cs) |
| Colours with a meaning, both sets | [GamePalette.cs](../Assets/Scripts/GamePalette.cs) |
| Interface size | [InterfaceScale.cs](../Assets/Scripts/InterfaceScale.cs) |
| Settings screen and values | [SettingsView.cs](../Assets/Scripts/SettingsView.cs), [GameSettings.cs](../Assets/Scripts/GameSettings.cs) |
| Advice after a defeat | `GetRecoveryAdvice` in [HUDManager.Overlays.cs](../Assets/Scripts/HUDManager.Overlays.cs) |
