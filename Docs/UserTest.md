# User Test

A short test that shows where new players get stuck. You need five people and about 25 minutes for each. Five are enough to find most of the big problems; it isn't a statistic.

**What we want to know**
1. Can a new player build a working network with the tutorial, without help?
2. Do players notice when something goes wrong, and do they find out what to do?
3. Which words, symbols or screens confuse them?

---

## Before the test

**Who:** five people who have never seen the game. A mix of people who do and don't know what a server is works best. Write down which is which.

**Prepare**
- [ ] The test build: `Builds/CloudOps-UserTest.zip` in the project folder. Unzip the whole folder on the test computer and start `CloudOps Simulator.exe`. It needs 64-bit Windows, but not Unity. Windows may warn about an unknown app, because the build isn't signed: choose **More info > Run anyway**. Use the same build for all five people. *(The `Builds` folder isn't on GitHub. To make a new one: in Unity, **File > Build Profiles**, choose **Windows**, press **Build** and pick an empty folder.)*
- [ ] Do the preparation of [task 4](#tasks) on the same computer.
- [ ] One computer with a mouse, sound on, the game in full screen.
- [ ] One printed [observation sheet](#observation-sheet) and [questionnaire](#questionnaire) per person.
- [ ] A timer and a pen. If the person agrees, record the screen too.
- [ ] Do one trial run with a friend. It doesn't count, but it shows whether your instructions are clear.
- [ ] **Reset the game before each person**, so everyone starts as a new player (see below).

**Resetting the game.** This deletes the stars, settings and keys on this computer, so make a backup of your own first. Close the game before each step.

Backup, once:

```powershell
reg export "HKCU\Software\DefaultCompany\CloudOps Simulator" "$HOME\Desktop\cloudops-backup.reg"
```

Reset, before each person:

```powershell
reg delete "HKCU\Software\DefaultCompany\CloudOps Simulator" /f
```

Restore your own progress afterwards:

```powershell
reg import "$HOME\Desktop\cloudops-backup.reg"
```

This is for the built game. If you test in the Unity Editor, use **Edit > Clear All PlayerPrefs** instead; it can't be undone.

---

## What you say at the start

> Thank you for helping. I'm testing the game, not you: if something is unclear, that is the game's fault, and it is exactly what I want to find out.
> Please say out loud what you are thinking, what you are looking for and what surprises you.
> I will mostly stay quiet. If you ask me something, I may ask back what you would try. You can stop at any time.
> I write down what happens, without your name. May I also record the screen?

**While they play**
- Don't explain, point or nod. Ask "What would you try?" or "What did you expect?"
- Help only after **two minutes** without progress, and write down that you did.
- Note what people **do**. What they say about it comes second.

---

## Tasks

Read each task out loud. Don't use the words on the buttons any more than they are used here.

| | Task | Done when | Time limit |
| :---: | :--- | :--- | :---: |
| 1 | "You just started the game. What do you think it is about? Then start the first level, with the tutorial." | The tutorial of level 1 is running | 3 min |
| 2 | "Finish the level." | The *Mission complete* screen is shown | 8 min |
| 3 | "Turn the music down, but leave the other sounds as they are." | The music slider is lower, the effects slider isn't | 2 min |
| 4 | Start **Sandbox** and let them load your prepared network (see below). Start the traffic and press **RANSOM**. "Something is about to go wrong. Deal with it." | No service has ransomware any more | 5 min |
| 5 | "Find out how you handled this incident, and what the game suggests doing better." | They have opened the incident report and read a suggestion | 3 min |

**Preparing task 4:** build this network once in Sandbox and save it, so that every person gets the same one: Traffic Generator → Firewall → Load Balancer → two Compute Nodes, each connected to a Database and a Storage. Saves aren't deleted by the reset.

**Watch for this**
- **Task 1:** what do they click first? Do they read the mission briefing?
- **Task 2:** do they find the gold frame and the marker on the grid? Do they drag cables in the right direction at the first try?
- **Task 3:** do they look in the pause menu? How do they get there?
- **Task 4:** how long until they notice? Do they use the list, the service itself or a key? Do they isolate before cleaning? Does the ransomware spread?
- **Task 5:** which screen do they open first?

---

## Observation sheet

Person: ____  Date: ________  Knows what a server is: yes / a little / no  Plays games: often / sometimes / never

| Task | Result | Time | Wrong clicks | Times helped | What happened, what they said |
| :---: | :---: | :---: | :---: | :---: | :--- |
| 1 | alone / with help / not done | | | | |
| 2 | alone / with help / not done | | | | |
| 3 | alone / with help / not done | | | | |
| 4 | alone / with help / not done | | | | |
| 5 | alone / with help / not done | | | | |

Only for task 4: seconds until noticed ____  Isolated first: yes / no  Services infected: ____

---

## Questionnaire

The person fills this in alone, right after playing. 1 = don't agree at all, 5 = agree completely.

| | Statement | 1 | 2 | 3 | 4 | 5 |
| :---: | :--- | :---: | :---: | :---: | :---: | :---: |
| 1 | I always knew what to do next. | | | | | |
| 2 | The tutorial explained things clearly. | | | | | |
| 3 | I noticed quickly when something went wrong. | | | | | |
| 4 | When something went wrong, I knew how to fix it. | | | | | |
| 5 | The texts and symbols were easy to read and understand. | | | | | |
| 6 | The sounds helped me. | | | | | |
| 7 | I learned something about how websites work. | | | | | |
| 8 | I would like to play on. | | | | | |

**Three questions to talk about**
1. What was the most confusing moment?
2. What does a Firewall do in this game? *(Checks whether they learned it. Don't correct them.)*
3. If you could change one thing, what would it be?

---

## Results

Fill this in after the last person.

**Tasks**

| Task | Alone | With help | Not done | Typical time (the middle one of five) |
| :---: | :---: | :---: | :---: | :---: |
| 1 | /5 | /5 | /5 | |
| 2 | /5 | /5 | /5 | |
| 3 | /5 | /5 | /5 | |
| 4 | /5 | /5 | /5 | |
| 5 | /5 | /5 | /5 | |

**Questionnaire:** write down the five answers to each statement, not only the average. With five people, one answer changes the average a lot.

**Problems found**

| Problem | How many people | How bad | Which HCI principle | What we changed |
| :--- | :---: | :---: | :--- | :--- |
| | /5 | | | |

**How bad:** 3 = couldn't go on without help, 2 = lost a lot of time, 1 = small annoyance. Fix the 3s first, then whatever happened to two or more people. The principles are described in [HCI.md](HCI.md).

**After changing something**, test again with two or three *new* people. Someone who has already played is no longer a new player.
