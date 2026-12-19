# Updates from inside the game

**Status: the user accepted all six recommendations in §7 on 2026-12-18. Steps 1 and 2 are built (§8, §9). Of step 3, the key and the first release, 0.1.0, are made (§10); the Deck's install and an update on it are the user's.**

## The problem

- **A tester's build goes stale.** The Deck and a friend's PC each run whatever build they were last given. Today a new build
  reaches the Deck by `Tools/Deck/export-linux.ps1 -DeckHost`, over SSH on the same network, and a friend gets one only by being
  sent a folder of about 170 MB.
- **Most of that folder never changes.** The engine (74 MB on Linux) and the .NET runtime (about 95 MB) change only when Godot
  or .NET is upgraded. A normal change to the game touches three files: `GolemFactory.pck` (2 MB), and the two game assemblies
  `GolemFactory.Godot.dll` and `GolemFactory.Core.dll`.
- **The game has no version number**, so neither a tester nor a bug report can say which build it was.

## The idea in one paragraph

Each build gets a version, shown on the title screen. A release script exports the Linux and Windows builds, writes a list of
their files with each one's size and checksum, signs that list, and puts it with the files on the repo's GitHub Releases page.
The game reads the latest list when the title screen opens. When a newer version is listed, the title says so, and one press
downloads only the files that differ, checks each against the signed list, and swaps them in. The player then quits and starts
the game again. On the Deck in Game Mode that's the same as quitting any game and launching it from the library again.

## 0. Invariants

1. **Nothing is run that the signed list doesn't vouch for.** Every downloaded file is checked against its checksum, and the list
   against the signature, before anything in the game's folder changes. A file that fails is thrown away, and the game is left
   as it was.
2. **An update is all or nothing.** The new files go to a staging folder first. They're swapped in only once every one is there
   and checked. If any step fails, the game folder holds the old version, whole.
3. **Saves are never touched.** An update changes only the game's own folder, never `user://`: the saves, the album, the
   settings and the playtest report. Saves are append-only, so a newer version loads every older save.
4. **The player is asked.** The game checks for a new version on its own, if the setting allows. It downloads nothing until the
   player chooses to, and it never restarts itself mid-game.
5. **Tests and scenarios never reach the network.** Every check runs against a folder on disk standing in for the Releases page.
   The editor and scenario runs never offer an update.
6. **No ids and no paths in player text**, as everywhere: "Version 0.4.1 is ready", not a URL or a file name.

## 1. Versions

- `project.godot` gets `application/config/version`, such as `0.4.1`. The title screen shows it small in a corner, and so do the
  playtest report and the Settings tab, so a bug report says which build it was.
- A version is three numbers, compared as numbers: 0.10.0 is newer than 0.9.3. Only the release script raises it.

## 2. A release

`Tools/Release/release.ps1 -Version 0.4.1` does the following:

1. It writes the version into `project.godot`.
2. It exports the Linux build, with the export script the Deck already uses, and the Windows build.
3. For each platform, it writes `manifest-linux.json` and `manifest-windows.json`. Each lists the version and every file in the
   build, with its path, size and SHA-256 checksum, and the release that holds it.
4. It signs each manifest with a key that lives only on your PC, outside the repo (decision 4).
5. It zips each full build, `GolemFactory-0.4.1-linux.zip` and `-windows.zip`, for a first install.
6. **Publishing is a separate switch:** `-Publish` puts the zips, the manifests, their signatures and each changed file on
   the repo's Releases as `v0.4.1`. Without it, the script stops with everything ready in `build/release/0.4.1/`.

A release uploads only the files that no earlier release holds. A file with the same bytes as in the last release keeps
that release's tag in the list, and the game downloads it from there. The list is still the whole build, so a tester several
versions behind downloads only what differs from what they have.

## 3. In the game

- **The check:** when the title screen opens, the game reads the latest release's manifest from GitHub, on a worker thread, in
  the background (decision 2). It's one small file, and the title is usable while it's read. Management's Settings tab has a
  **Check for updates** button that does the same at any time, and a setting turns the automatic check off.
- **What the player sees:** nothing while the version is current. When it isn't, a plate on the title reads "Version 0.4.2 is
  ready · 3 MB · Update", reached by mouse, keys and pad. During a game, the Settings tab says the same, and nothing else
  interrupts play.
- **The download:** Update shows a bar with the megabytes left. It downloads only the files whose checksum differs from the file
  on disk, checks each one, and stages them. Cancel or a lost connection leaves the game as it was. The next try reuses the
  files that were already staged and checked.
- **The swap:** each old file is renamed into `previous/` beside the game, and each new one is moved into its place. On Linux,
  that works while the game is running, and on Windows too: measured in step 2, a running game's pack, executable, game
  assemblies and .NET runtime all rename, so no script has to finish the swap after the game quits (§9). The plate then reads "Version 0.4.2 is installed · Quit and start again
  to play it". The version running doesn't change until then (decision 3).
- **Going back:** `previous/` keeps the last version's files. If the new one misbehaves, the Settings tab offers "Go back to
  0.4.1" until the next update, which swaps them back the same way. A save made in the newer version might not load in the
  older one, and the button says so.
- **When it can't:** a game folder the player can't write to (on Windows, `Program Files`), no connection, or a GitHub that's
  slow or refuses. The plate says, in a line, that the update couldn't be installed here and that the new version is on the
  game's Releases page. The game plays on.

## 4. Testers

- **First install, on the Deck:** in Desktop Mode, download the Linux zip from the Releases page and unzip it into
  `~/Games/GolemFactory`. Then add `GolemFactory.x86_64` to Steam as a non-Steam game. From then on, Game Mode updates
  from the title screen.
- **First install, on Windows:** download the Windows zip and unzip it anywhere outside `Program Files`. The executable isn't code
  signed, so SmartScreen warns about it on the first launch ("More info", then "Run anyway"). That's once per new executable,
  and an update that keeps the engine keeps the executable.
- `docs/testers.md` says both in a page, for sending to friends.

## 5. How it's built

- **Core's `Updates/`:** the version and its comparison, the manifest and its signature check (.NET's own ECDSA, no new
  package), the plan of which files differ, and the staging and swap, all on plain files. A source interface reads a manifest
  and a file. The real source reads GitHub over HTTPS with `HttpClient`; a test source reads a folder. Tests cover a current
  game, a newer one, one several versions behind, a corrupt file, a bad signature, a lost connection mid-download, a folder that
  can't be written, the swap and going back, all in temp folders.
- **The nodes:** a title plate and a Settings row, each by mouse, keys and pad, over Core's state.
- **The `updates` scenario:** runs the title against a fake release in a folder and checks the plate, the bar, the swap of a
  copy of a game folder, and going back. An exported Windows build is updated from 0.0.1 to 0.0.2 end to end from a folder
  release, the same way, before anything is published.

## 6. Steps

Each one is shown to you before it's committed.

1. **Versions and the release script** (§1, §2). It ends with a release folder ready on disk and nothing published.
2. **The check, the download and the swap in the game** (§3), and the testers' page (§4).
3. **The first real release, and an update on the Deck.** You run `-Publish` and do the Deck's install, since the Deck and the
   GitHub account are yours. Then a second, small release, updated from the Deck's title screen in Game Mode.

**What isn't in it:** updating during play, patches smaller than a file, a store's updater (there's no store release,
`steam-deck-design.md` §9), and code-signing the Windows executable, which needs a paid certificate.

## 7. Decisions (the user's, all six recommendations accepted 2026-12-18)

| # | Question | Recommendation | The other way |
|---|---|---|---|
| 1 | Where do builds live? | **The repo's GitHub Releases.** The repo is public already, so this needs no server and no account for testers, and its page is where they get the first install. | Somewhere private, such as itch.io with a restricted page and its `butler` tool, or a shared folder. |
| 2 | When does the game check? | **When the title opens, and by the Settings button,** with a setting to turn the first off. | Only when the player presses the button. |
| 3 | What happens after the swap? | **"Quit and start again."** In Game Mode, a game that starts itself again might run outside Steam's control, so the player relaunches it from the library, as after any quit. | The game restarts itself (desktop only, with Game Mode still asking the player to quit and start it). |
| 4 | Are releases signed? | **Yes:** each manifest is signed with a key kept on your PC, and the game holds the public half. A stolen GitHub login then can't push code to your testers. The cost is one key to keep safe. If it's lost, testers reinstall once from a zip made with a new key. | Checksums over HTTPS only. That catches a broken download, but trusts whoever can publish to the repo. |
| 5 | Which builds? | **Linux for the Deck and Windows,** both from one release script. | Linux only. |
| 6 | Release channels? | **One,** and every release is for testers. | A "testing" channel beside a "stable" one, chosen in Settings. |

## 8. Step 1 as built

- **The version** is `application/config/version` in `project.godot`, 0.1.0 to start. `Scripts/BuildInfo` reads it, and the
  title's bottom right corner shows it, outlined so that it reads over the drifting workshop: "Version 0.1.0", with " · from
  the project" when it runs from the project rather than an export. The playtest report's first line carries the same. The
  Settings tab's line waits for step 2, with the button beside it.
- **Core's `Updates/`:** `GameVersion` (three numbers, a tag's leading "v"), `UpdateManifest` and `ManifestFile` (the list,
  read strictly: a path that leaves the game's folder, a checksum not in 64 lowercase hex digits, or a path twice refuses the
  whole list), `ReleaseSigning` (ECDSA P-256 with SHA-256, .NET's own), `ReleaseKey` (the game's public half, empty until
  `keygen`) and `ReleaseBuilder` (describe a build, pick and copy the new files, zip it). A file is uploaded under a name made
  from its checksum, `<sha256>-GolemFactory.pck`, so two folders, or Linux and Windows, with the same bytes share one upload.
- **`Tools/Release/ReleaseTool`** is a console program on Core's code, so what it signs is what the game will check:
  `keygen`, `describe`, `sign` (refused unless the key is the game's), `assets`, `zip` and `verify`. The zip keeps the Linux
  binary's executable mode for unzipping on the Deck. .NET on Windows marks a zip's entries as made on Windows, and libarchive
  (the Deck's file manager) and unzip then ignore the Unix mode: the binary came out `-rw-rw-r--` and wouldn't start. The tool
  marks every entry as made on Unix, and Windows' own `tar`, which is libarchive, lists it as `-rwxr-xr-x`.
- **`Tools/Release/release.ps1 -Version x`** writes the version, exports both builds, describes them against the last release
  made in `build/release/`, or the repo's latest release through `gh`, signs, zips and stops with the upload in
  `build/release/x/upload/`. Only `-Publish` runs `gh release create`.
- **Measured** with a scratch key, nothing published: a first release is 194 files a platform, 174 MB for Linux and 206 MB
  for Windows, zipped to 73 MB and 83 MB, and 392 uploads with both zips (GitHub takes up to 1,000 a release). A second release
  with no change to the game but its version uploads one file a platform, the 2.9 MB pack, and that pack is the same for both:
  the two game DLLs build to the same bytes each time.
- **The key isn't made yet.** You make it once, on your PC, with
  `dotnet run --project Tools/Release/ReleaseTool -- keygen --key <path>` (the script looks in `~/.golem-factory/`), and the
  public half it writes into `ReleaseKey.cs` is committed. Losing the private half means testers reinstall once from a zip.
- **Windowed scenarios start with the real cursor off the game's window** (`ScenarioRunner`). A scenario's clicks on the world
  warp the cursor, and where one run left it sat over the next run's window, where a pointer event sent to a control lit
  nothing: `title` failed or passed by what ran before it.

## 9. Step 2 as built

- **Core's `GameUpdater`** checks, plans, downloads, swaps and goes back, on worker threads; a node reads its state each frame and
  redraws when its `Version` changes. `IReleaseSource` is where releases come from: `GitHubReleases` over HTTPS, with the
  generic User-Agent `GolemFactory-Updater` and a 30 second stall limit on each read, or `FolderReleases` for tests and the
  scenario. `UpdateText` is every word the player sees.
- **Checking:** the signature first, then the manifest, then the platform, then the version. A newer one is planned by comparing
  each listed file's size and checksum with the game's folder, so only what differs downloads, from the release that holds
  it. A folder that can't be written is found before anything downloads (`CanInstall`), and says where the new version is.
- **Downloading:** into `update-staging/<version>/`, each file checked against its size and checksum, and refused the moment
  more arrives than it should be. A file already staged and whole is kept, so a try after a stop or a lost connection
  downloads only the rest. A file the manifest lists but the release lacks is damage, not "no release".
- **The swap:** `previous/` holds what each new file replaced, the files the update added (`added.txt`) and the version it
  replaced (`version.txt`). The version before last's `previous/` waits beside the staging until the swap is done, so a swap
  that fails halfway undoes every move and puts it back. Measured on Windows with the game running: the pack, executable, game
  assemblies and runtime all rename, so the swap happens at once. On Linux, the executable gets its mode back after the move.
- **Going back** puts `previous/` back, takes away what the update added, and offers the newer version again on the next
  check.
- **The title** (`TitleScreen.Updates`) shows a plate over the version: "Version 0.2.0 is ready · 1.4 MB · [U] Update", with
  [Y] while the pad is in use, a bar while it downloads, and "Quit and start again to play it" once installed. U, the pad's Y
  and a click update, or stop a download. While it offers something to do, the plate is also a stop on the title's menu,
  after Quit (Core's `TitleMenu.OfferUpdate`): Up and Down reach it by pad or arrows, it lights as an entry does, and A or
  Enter acts. On the Deck that needs no button learned first (asked 2026-12-19, after 0.2.0). The look at the start says nothing on the title when it fails for want of a
  connection; a look asked for in Settings says why.
- **Settings** has an Updates section in the left column: its buttons on the heading's row, as Keys' reset is, then one line
  saying the version and where things are (with the note that a newer save might not load in the older version, beside
  "Go back to 0.1.0"), then "Look for updates when the game starts" (`check_updates` in the settings file, on by default).
  The whole column still shows at once at the default scale.
- **`GameUpdates`** keeps the one updater for the run, past the reload that starts a game. It's made only in an exported build
  with a release key, on Linux or Windows, and never under a scenario or a demo.
- **Found on the way, and fixed:** the device the player is using was noted in an early node's `_Input`, and later nodes get
  `_Input` first. The title and every screen mark the pad's events handled there, so a pad picked up on the title, as the
  Deck's always is at the start, or while a screen was open, was never seen, and the screen ignored it. `InputDeviceNode` now
  listens to the window, which hears every event before any node.
- **Checked end to end on Windows:** releases 0.1.0 and 0.1.1 made with a scratch key (0.1.1 with one game DLL changed), 0.1.0
  installed from its zip, and the installed copy updated itself under the `updates` scenario's exported mode
  (`--update-release-folder=`): 7.9 MB, the pack and the DLL swapped while it ran. Started again, the copy's title read
  "Version 0.1.1" and its DLL was 0.1.1's. Linux waits for the Deck (step 3).
- `docs/testers.md` is the page for testers: the first install on the Deck and on Windows, updating, and what to report.

## 10. The first release (2026-12-18)

- **The key** was made with `keygen` on the release PC at the user's word. The private half is in `~/.golem-factory/`,
  outside the repo; the public half is in `ReleaseKey.cs`.
- **0.1.0** is on the repo's Releases, tagged at the merge of the polish work into `main`: 392 files, 534 MB, both platforms.
  Before it went public its files were compared with `upload/` by name and size, and its manifests, downloaded, were verified
  against the game's key. The address the game reads, `releases/latest/download/`, serves them.
- **Found on the way, and fixed:**
  - Windows PowerShell 5.1 has no `$PSScriptRoot` while it binds a script's parameters, so the public key's default path was
    empty. It's set in the script's body now.
  - 392 file names don't fit on one Windows command line, so `gh release create` with every file never ran. `-Publish` now
    makes a draft tagged at the commit that was built, uploads the files a hundred at a time, checks the count, and only then
    makes it public: testers never see half a release. 0.1.0 was published that way by hand; the script's own run waits for
    0.1.1.
  - The `updates` scenario expected " · from the project" in Settings' line, so it couldn't pass in an export, and the exported
    run was never reached. It expects the line the build shows now, and passes both ways.
- **Still to check:** a build updating its own install with the real key, which needs 0.1.1. Make 0.1.1 without `-Publish`
  first and run the `updates` scenario's exported mode on 0.1.0's zip against it, as §9 did with a scratch key.

