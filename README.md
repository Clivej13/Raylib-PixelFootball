# Pixel Football

A .NET 9 and Raylib pixel American football prototype. The current playable scenario is a kickoff return with one- and two-returner formations. Control one Away returner at a time, field or recover the ball, and run until tackled, out of bounds, or into an end zone.

## What this branch adds

| Feature | Implemented behavior | Why it exists |
| --- | --- | --- |
| Two teams and kit colors | Home supplies the 11 coverage players and left sideline; Away supplies the 11 return-team players and right sideline. The Teams menu recolors jerseys with a palette swap and saves each choice. | Teams are visually distinct without maintaining a separate sheet for every kit. |
| Playable kickoff and ball | A kick travels toward the returner. The ball can be caught, deflected, bobbled, dropped, or recovered after a bounce. Possession has unsecured, securing, secured, loose, and dead states. The separate ball sprite is hidden while carried. | A return can develop from the ball's state instead of beginning with automatic possession. |
| Shared action resolution | Blocking, catching, tackling, and ball security use the same graded seven-outcome resolver, rated skills, independent dice rolls, and situational modifiers. Seeded random rolls support repeatable tests. Each mechanic interprets the result in its own handler. | One probability engine can be balanced without tying animation or physics to the dice calculation. |
| JSON gameplay tuning | [action_weights.json](action_weights.json) supplies action profiles, consequences, timing, and initial ratings. The game validates it at startup. | Balance changes can be made without editing C#; restart after changing the file. |
| JSON kickoff plays | Each playable kickoff formation has its own file in [Assets/Plays](Assets/Plays). The catalog lists the two return plays. Positions, assignments, and the primary returner are loaded and validated at startup; each card draws its play art from those JSON positions. | New formations can be defined without hardcoding their player layout. |
| Dynamic blocking and rush lanes | Nearby players form individual block engagements. Checks use elapsed simulation time; results shift both players smoothly, extend or shorten the hold, produce rush wins or pancakes, and prevent the same pair immediately re-engaging. Strength affects displacement separately from blocking technique. Defenders steer around standing blockers. | The return lane develops from player interactions rather than a fixed blocking animation or timer. |
| Tackle and break-tackle outcomes | Contact can miss, break, glance, start a wrap struggle, or complete a tackle. Baseline kickoff Tackling and BreakTackle are both 5, with a roughly 61% completion rate after contact and any resulting struggle. A dominant tackle makes a separate ball-security check. Carrier reactions are juke for a miss, truck for a broken tackle, stiff arm for a glance, and spin after escaping a wrap. | Contact has varied football outcomes while a rating change can later shift the odds. |
| Physical player space | Players have a circular footprint at their feet approximating shoulder width. Standing players do not overlap in normal movement; a fallen or committed tackle player stops blocking the lane. Failed contacts can be retried after a timed cooldown, and contact with an engaged defender can interrupt the block for a tackle. | Defenders can reach the carrier without players stacking or a missed tackler clogging the lane. |
| Fall, recovery, and post-play exit | A completed tackle ends the play unless a ball-security fumble keeps it live. At the carrier's fourth tackled frame, the tackler moves onto the carrier and plays their tackle animation. A pile queue lets the top player rise first; the player below waits until the upper player has stood and moved clear. Tackled carriers get up hurt, successful or missed tacklers get up fast, and block or pass-rush losers get up slowly. After the play, all 22 field players walk to their own sidelines and join their position groups because both next-play lineups are currently empty. | The result of contact remains visible and grounded players have an orderly way to leave the field. |
| Full rosters, coaches, and warmups | [home_roster.json](Assets/Teams/home_roster.json) and [away_roster.json](Assets/Teams/away_roster.json) each define 53 players, 48 game-day active players, depth order, starters, and an 11-player kickoff lineup. The other 42 players occupy position-group sideline areas, including inactive players, with small passing and kicking drills and periodic group actions. Ten coaches per team cover the head coach and nine position groups. The intro zoom shows Away warming up in the upper field half and Home in the lower half, with passes, catches, kicks, shuttles, and safe blocking pairs; a field pan follows before play selection. Coaches wear the selected team colours, call plays, and react to scored or failed returns. | The players seen warming up, playing, and returning to the sideline are the same objects, ready for later substitutions. |
| Sprites and diagnostics | The player catalog includes the four catch sheets, run-with-ball, tackle/tackled, lying/get-up, and juke/spin/truck/stiff-arm sheets, alongside idle, run, kick, engage, bull rush, and block-loss. Sheets use eight directions and eight frames per direction, except the six-frame kick. The ball animation sheet is loaded separately. F3 shows action results, skills, dice, modifiers, ball state, recovery, and control mappings. | Art reflects gameplay outcomes, and the debug overlay makes balancing observable. |

The starter foundation also provides the skyline-to-stadium-to-field introduction, portrait field artwork, 22 field and 84 sideline roster players plus 20 coaches, camera framing for the airborne ball and selected returner, then carrier tracking, a tunable screen-edge buffer, scalable render/window resolutions, menu and controller input, and rotating logs. The 2D viewport and sprite code remain internal to this repository so they can be extracted into a shared library later.

## Run and controls

From the repository root:

```text
dotnet restore
dotnet run
```

Choose **Start** to watch the introduction; play selection appears afterward. Enter or controller A skips the intro. Use WASD or arrow keys to choose a one- or two-returner kickoff. Once play begins, move the selected Away returner with WASD, arrow keys, or the controller left stick. In the two-returner play, press **E** to switch control; the other returner moves under AI control. The cyan oval marks your selected player and the magenta oval marks the ball carrier. When you carry the ball, the magenta oval sits immediately inside the cyan oval at your feet. Before the kick, the camera follows the ball. While the ball is in flight or remains unpossessed after a bounce, it frames the ball and selected returner together, widening its view when needed. Once a player carries the ball, the camera follows the carrier. Press **K** after the play ends to choose the next kickoff play. Escape or controller Start pauses.

The Throw, Catch, Kick, Bull Rush, Engage, and Block Loss bindings can preview their player animations during a return. Catch & Run now uses **T** because **E** switches returners; Throw is not yet a playable pass. F3 toggles the debug overlay. The Controls menu supports session-only rebinding. Keyboard, controller, and mouse can navigate the menus.

```text
dotnet build
dotnet test tests/PixelFootball.Tests.csproj
dotnet run -- --check-config
```

The config check validates the startup files, including both 53-player rosters, without opening a window.

## Configuration and code layout

- [action_weights.json](action_weights.json): action odds, outcome consequences, contextual modifiers, and timing. Edit and restart to apply changes.
- [Assets/Teams/home_roster.json](Assets/Teams/home_roster.json) and [Assets/Teams/away_roster.json](Assets/Teams/away_roster.json): 53-player teams, game-day status, starter/depth order, and kickoff slot. The game checks that each roster has 48 active players, including at least eight offensive linemen.
- [Assets/Plays/catalog.json](Assets/Plays/catalog.json): the two selectable kick returns. [kick_return_single.json](Assets/Plays/kick_return_single.json) and [kick_return_double.json](Assets/Plays/kick_return_double.json) each define their 22 player positions, assignments, returners, and kicker. The selection cards draw the return-team layout from these JSON files. Edit and restart to apply changes.
- [config.json](config.json): window/render resolution, VSync, fullscreen, debug overlay, scroll buffer, and initial kit colors.
- [input.json](input.json) and [menu.json](menu.json): bindings and menus.
- [logging.json](logging.json): rotating log destination and limits.
- [ACTION_RESOLUTION.md](ACTION_RESOLUTION.md): resolver, possession, and first balance sample details.

Window options span 640×360 to 2560×1440 when the monitor supports them. Render options are 320×180, 640×360, and 1280×720; the field keeps the same 320×180 world composition. `ScrollEdgeBuffer` controls when the camera begins following near a screen edge. Display choices and kit colors are saved under `%LOCALAPPDATA%/RaylibPixelFootball/settings.json`.

`Game/` owns play rules, entities, AI, possession, and action handlers. `TwoD/` owns the viewport, sprite sheet slicing, and per-entity playback. The game uses the sibling RaylibGameFramework Logging project and the Configuration, Input, and Menus packages.

## Follow-on work — not implemented

- **Next snap and substitutions.** Kickoff play selection runs after the intro and on every replay. The 53-player roster and depth order are present, but the same kickoff 11 play each time; there is no automatic substitution or next snap yet.
- **A full offensive play.** There is no quarterback, pass protection pocket, route running, playable throw, interception, or offensive playbook. The Throw binding previews its animation only.
- **Dedicated fumble recovery profile.** All eligible players can recover a live kickoff ball, and a tackle fumble begins a fresh bounded recovery window. Recovery currently uses the catching profile rather than its own loose-ball rating.
- **Player-specific tackle ratings and jersey numbers.** The resolver supports individual ratings, but the kickoff uses equal baseline Tackling and BreakTackle values. Kits have colors, with no reliable number overlay yet.
- **Assisted tackles and chosen carrier moves.** A wrap is a one-defender struggle. Juke, spin, truck, and stiff arm are selected from resolved outcomes; the player cannot choose one as a separate move.
- **Additional sprite hooks.** The branch includes `football_idle_braced_7_8x.png` and `football_kick_left_7_8x.png`, but neither sheet is selected by the player animation catalog yet.
- **Visual and balance validation on target hardware.** Automated tests cover assets, state transitions, collision, timing, and sampled distributions. Tackle feel, blocking frequency, animation alignment, and frame pacing still need hands-on game checks.
- **Shared 2D library extraction.** The internal viewport and sprite code is separated from gameplay, but it has not been published as its own library.
