# Pixel Football

A .NET 9 and Raylib pixel American football prototype. Choose Kick or Receive for the kickoff, then play the next scrimmage down. The shared team playbook currently has an Ace 12 personnel A-gap run and a 4-3 Cover 2 Man defense.

## What this branch adds

| Feature | Implemented behavior | Why it exists |
| --- | --- | --- |
| Two teams and kit colors | Home supplies the 11 coverage players and left sideline; Away supplies the 11 return-team players and right sideline. The Teams menu recolors jerseys with a palette swap and saves each choice. | Teams are visually distinct without maintaining a separate sheet for every kit. |
| Playable kickoff and ball | After the coin flip, choose Kick or Receive using the highlighted role icons. Kick uses a direction arrow and timed power meter, followed by the run-up and player-controlled coverage; E selects the coverage player nearest to the ball. Receive restores player-controlled returns, with E switching assigned returners only before anyone has possession. The ball can be caught, deflected, bobbled, dropped, or recovered after a bounce. | Both sides of the kickoff can be tested from the same play flow. |
| Shared action resolution | Blocking, catching, tackling, and ball security use the same graded seven-outcome resolver, rated skills, independent dice rolls, and situational modifiers. Seeded random rolls support repeatable tests. Each mechanic interprets the result in its own handler. | One probability engine can be balanced without tying animation or physics to the dice calculation. |
| JSON gameplay tuning | [action_weights.json](action_weights.json) supplies action profiles, consequences, timing, and initial ratings. The game validates it at startup. | Balance changes can be made without editing C#; restart after changing the file. |
| JSON kickoff plays | Each playable kickoff formation has its own file in [Assets/Plays](Assets/Plays). The kickoff play file defines the 11 coverage positions and its kicker; the catalog lists two return plays. All formations load and validate at startup, and each selection card draws its play art from those JSON positions. | New formations can be defined without hardcoding their player layout. |
| Shared scrimmage playbooks | Each team loads [shared.json](Assets/Playbooks/shared.json) as its own playbook. Ace uses one back, two tight ends, two receivers, and five linemen; 4-3 uses four linemen, three linebackers, two corners, and two safeties. Plays and assignments are configured under their formations. After a completed kickoff, the referee's spot starts an A-gap run against Cover 2 Man. | Formations, personnel, and assignments can grow without encoding them in the game loop. |
| Dynamic blocking and rush lanes | Nearby players form individual block engagements. Checks use elapsed simulation time; results shift both players smoothly, extend or shorten the hold, produce rush wins or pancakes, and prevent the same pair immediately re-engaging. Strength affects displacement separately from blocking technique. Defenders steer around standing blockers. | The return lane develops from player interactions rather than a fixed blocking animation or timer. |
| Tackle and break-tackle outcomes | Contact can miss, break, glance, start a wrap struggle, or complete a tackle. Baseline kickoff Tackling and BreakTackle are both 5, with a roughly 61% completion rate after contact and any resulting struggle. A dominant tackle makes a separate ball-security check. Carrier reactions are juke for a miss, truck for a broken tackle, stiff arm for a glance, and spin after escaping a wrap. | Contact has varied football outcomes while a rating change can later shift the odds. |
| Physical player space | Players have a circular footprint at their feet approximating shoulder width. Standing players do not overlap in normal movement; a fallen or committed tackle player stops blocking the lane. Failed contacts can be retried after a timed cooldown, and contact with an engaged defender can interrupt the block for a tackle. | Defenders can reach the carrier without players stacking or a missed tackler clogging the lane. |
| Fall, recovery, and post-play exit | A completed tackle ends the play unless a ball-security fumble keeps it live. At the carrier's fourth tackled frame, the tackler moves onto the carrier and plays their tackle animation. A pile queue lets the top player rise first; the player below waits until the upper player has stood and moved clear. Tackled carriers get up hurt, successful or missed tacklers get up fast, and block or pass-rush losers get up slowly. After the play, all 22 field players walk to their own sidelines and join their position groups because both next-play lineups are currently empty. | The result of contact remains visible and grounded players have an orderly way to leave the field. |
| Full rosters, coaches, and warmups | [home_roster.json](Assets/Teams/home_roster.json) and [away_roster.json](Assets/Teams/away_roster.json) each define 53 players, 48 game-day active players, depth order, starters, and an 11-player kickoff lineup. The other 42 players occupy position-group sideline areas, including inactive players, with small passing and kicking drills and periodic group actions. Ten coaches per team cover the head coach and nine position groups. The intro zoom shows Away warming up in the upper field half and Home in the lower half, with passes, catches, kicks, shuttles, and safe blocking pairs; a field pan follows before play selection. Coaches wear the selected team colours, call plays, and react to scored or failed returns. | The players seen warming up, playing, and returning to the sideline are the same objects, ready for later substitutions. |
| Sprites and diagnostics | The player catalog includes catch, run-with-ball, tackle, recovery, and carrier moves. Directional sheets use eight frames per direction, except the six-frame kick. The 16-frame QB and running back sheets animate the handoff. The linemen blocking stance shows before the snap, the center uses the timed snap sheet, and contact uses the existing Engage animation. The kick-slide sheet is loaded for a future passing play. Those three sheets have the north and south headings needed at the line. F3 shows action results, skills, dice, modifiers, ball state, recovery, and active control mappings. | Art reflects gameplay outcomes, and the debug overlay makes balancing observable. |

The starter foundation also provides the skyline-to-stadium-to-field introduction, portrait field artwork, 22 field and 84 sideline roster players plus 20 coaches, camera framing for the airborne ball and primary returner, then carrier tracking, a tunable screen-edge buffer, scalable render/window resolutions, menu and controller input, and rotating logs. The 2D viewport, sprite, collision, and steering code comes from the sibling RaylibGameFramework.TwoD library.

## Run and controls

From the repository root:

```text
dotnet restore
dotnet run
```

Choose **Start** to watch the introduction. Enter or controller A skips it. After the coin flip, press **A** or **D** to switch between the highlighted **Kick** and **Receive** icons, then press Enter to confirm. Left/right arrows and the controller also work. If you chose **Kick**, select the single **Standard Coverage** play and the CPU chooses a return formation. If you chose **Receive**, select a one- or two-returner formation and the CPU chooses the kicking play.

In **Kick**, use A/D, left/right arrows, or the controller left stick to aim. The direction arrow shows the lane and the power meter sweeps back and forth. Press **K** or controller RT to set power and start the run-up. After the kick, move the selected coverage player with WASD, arrows, or the left stick. Press **E** to select the coverage teammate nearest to the ball. Tackles happen automatically on contact; **B** or controller LB plays Bull Rush.

In **Receive**, move the selected returner with WASD, arrows, or the left stick. On the two-returner formation, **E** switches between the assigned returners before a catch. Switching stops once anyone has the ball; control follows the carrier. The cyan oval marks your controlled player, and the magenta oval marks the ball carrier. After the kickoff is spotted and the field clears, the game opens the next scrimmage play automatically. Press **K** after a scoring kickoff to choose the next kickoff. Escape or controller Start pauses.

On the scrimmage play card, press Enter to select the only current play. On offense, press **K** or controller RT to snap, then move the running back with WASD, arrows, or the left stick after the handoff. On defense, move the selected defender and press **E** to select the teammate nearest to the ball; **B** plays Bull Rush. The QB and running back handoff sheets animate the exchange.

F3 toggles the debug overlay. The Controls menu supports session-only rebinding. Keyboard, controller, and mouse can navigate the menus.

```text
dotnet build
dotnet test tests/PixelFootball.Tests.csproj
dotnet run -- --check-config
```

The config check validates the startup files, including both 53-player rosters, without opening a window.

## Configuration and code layout

- [action_weights.json](action_weights.json): action odds, outcome consequences, contextual modifiers, and timing. Edit and restart to apply changes.
- [Assets/Teams/home_roster.json](Assets/Teams/home_roster.json) and [Assets/Teams/away_roster.json](Assets/Teams/away_roster.json): 53-player teams, game-day status, starter/depth order, and kickoff slot. The game checks that each roster has 48 active players, including at least eight offensive linemen.
- [Assets/Plays/kick_coverage_standard.json](Assets/Plays/kick_coverage_standard.json): the sole kicking formation, including its 11 coverage positions and kicker. [catalog.json](Assets/Plays/catalog.json) lists the two return formations. [kick_return_single.json](Assets/Plays/kick_return_single.json) and [kick_return_double.json](Assets/Plays/kick_return_double.json) define the receiving side. The chosen kicking and return formations are paired for the lineup. Edit and restart to apply changes.
- [Assets/Playbooks/shared.json](Assets/Playbooks/shared.json): the shared Ace and 4-3 formations with their A-gap run and Cover 2 Man assignments. Both teams load this file and validate its slots against their active rosters.
- [config.json](config.json): window/render resolution, VSync, fullscreen, debug overlay, scroll buffer, and initial kit colors.
- [input.json](input.json) and [menu.json](menu.json): bindings and menus.
- [logging.json](logging.json): rotating log destination and limits.
- [ACTION_RESOLUTION.md](ACTION_RESOLUTION.md): resolver, possession, and first balance sample details.

Window options span 640×360 to 2560×1440 when the monitor supports them. Render options are 320×180, 640×360, and 1280×720; the field keeps the same 320×180 world composition. `ScrollEdgeBuffer` controls when the camera begins following near a screen edge. Display choices and kit colors are saved under `%LOCALAPPDATA%/RaylibPixelFootball/settings.json`.

`Game/` owns play rules, entities, AI, possession, and action handlers. The sibling `RaylibGameFramework.TwoD` project supplies the pixel viewport, sprite sheets, per-entity playback, circular collision, and waypoint steering. Football keeps its own player spacing, blocker filtering, and field rules in `Game/`. The game also uses the sibling RaylibGameFramework Logging project and the Configuration, Input, and Menus packages.

## Follow-on work — not implemented

- **Down, distance, and substitutions.** The first scrimmage run can be replayed after its ball is spotted, but down and distance, score-driven possession changes, and automatic substitutions are not yet tracked.
- **Passing offense.** The shared playbook currently has one run and one defense. There is no pass protection pocket, route running, playable throw, or interception yet.
- **Dedicated fumble recovery profile.** All eligible players can recover a live kickoff ball, and a tackle fumble stays live until a player recovers it or it leaves the field. Recovery currently uses the catching profile rather than its own loose-ball rating.
- **Player-specific tackle ratings and jersey numbers.** The resolver supports individual ratings, but the kickoff uses equal baseline Tackling and BreakTackle values. Kits have colors, with no reliable number overlay yet.
- **Assisted tackles and chosen carrier moves.** A wrap is a one-defender struggle. Juke, spin, truck, and stiff arm are selected from resolved outcomes; the player cannot choose one as a separate move.
- **Additional sprite hooks.** The branch includes `football_idle_braced_7_8x.png` and `football_kick_left_7_8x.png`, but neither sheet is selected by the player animation catalog yet.
- **Visual and balance validation on target hardware.** Automated tests cover assets, state transitions, collision, timing, and sampled distributions. Tackle feel, blocking frequency, animation alignment, and frame pacing still need hands-on game checks.
- **Shared 2D library extraction.** The internal viewport and sprite code is separated from gameplay, but it has not been published as its own library.
