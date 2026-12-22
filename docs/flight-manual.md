# KSL flight manual

[Home](../README.md) · [TypeScript API guide](API.md) · [All declarations](../Programs/ksl.d.ts)

KSL runs TypeScript programs in **Kerbal Space Program 1.12.5 on Windows x64**. The runtime ships with the mod.

## First flight

1. Close KSP. Extract the binary ZIP so you have `Kerbal Space Program/GameData/KSL/Plugins/KSL.dll`. Keep the whole KSL folder together. Back up your programs before replacing an existing installation.
2. Find **KSL Flight Computer** in Control, or search for KSL. Attach it to the stage you want to keep. The miniature desktop terminal uses an original KSL mesh. All terminals on one vessel share its computer, execution state, log and power draw. Supply charge, a command source and steering authority.
3. Click the mint **KSL** button on the stock application bar or right-click any terminal and select **Open KSL**. You can edit in the VAB or SPH. Run programs in flight. Select a project and click **Play** followed by the selected program name. KSL always starts that folder’s `main.ts` even while you edit another file.
4. **The bundled assent program ignites one stage after three simulation seconds.** Try it on a controllable liquid-fuel test rocket on Kerbin's pad. It commands full throttle, disables SAS, turns east with altitude and cuts throttle at 80 km apoapsis. It does not stage again, check fuel, circularize or guarantee orbit. Solid motors cannot be throttled down. Use a test save.
5. **Stop** or **F8** releases control, leaving the last throttle in place. Press the game's throttle-cut key (normally X) after stopping to shut down throttleable engines. The demo's **Cut throttle** button requests cutoff rather than merely stopping the script. Closing the window does not stop execution. The part's **Stop KSL** event also works.

## Tiny Drone

The optional [Overdrive package](../experiments/TinyDrone/OVERDRIVE.md) adds the Tiny Drone craft and race program. Use the stock, fully upgraded KSC in a sandbox save. **Play overdrive ignites the engine after 0.6 seconds.** The camera follows the flight automatically.

## Workbench

**Loaded** lists this craft's programs. **Library** lists the other project folders on disk. Use **Load** or **Unload** to change the craft's selection. The choice is stored on its parts when you save the craft or flight. A new computer starts with only `assent`. Only the running project is compiled. Unloading preserves files, and KSL blocks unloading a running program or an unsaved editor. The other included programs are available under Library.

Use **+ Program** to create a folder and main.ts. **+ File** creates another TypeScript file in the selected project. A project is a direct child of `GameData/KSL/PluginData/Programs` containing `main.ts`. Use **Open folder** to open the Programs root in your preferred IDE. Keep tsconfig.json and ksl.d.ts there for completions and static checks.

Save with Ctrl+S. The file tree and current buffer poll disk every 0.55 s while open. Clean files refresh automatically. When edits collide, **Reload** discards local changes and **Overwrite** keeps the buffer. Running sessions use the files read at launch. Stop and play again for new code. No unsaved changes are persisted across game scene changes.

Drag the KSL title to move. Drag the dotted lower-right corner to resize. Use **− / +**, Ctrl+wheel or the percentage reset for zoom. **Max** fills the screen. **Widget** keeps just the instruments and stop control. **Settings** controls transparency, line numbers and syntax colours. New and reset layouts start with 20% transparency. Your saved preferences take priority. The full editor shrinks to 560 × 340 at 100% zoom or 336 × 204 at 60%. On narrow windows, Open folder moves beside Programs and zoom moves to the footer. Preferences are saved in PluginData/layout.txt and fitted to the current display.

Terminal commands include `help`, `ls`, `load Hover`, `unload Hover`, `run`, `run assent`, `stop`, `status` and `clear`. When a program requests input the next line answers it.

## Starting a program at separation

The separation API includes `computers.list()` and `await computers.arm(id, program, options)`. The terminals on a joined stack share one live program. The second program compiles on the stack, then starts on the detached vessel. Load both programs first. Arm a terminal on the piece that will separate from the root, and keep a second terminal on the original vessel.

```ts
import { computers, vessel, wait } from "ksl";

// For a two-computer upright stack with the root on the upper ship.
// Load the dashboard example first.
const nodes = computers.list().sort((a,b) => a.position - b.position);
if (nodes.length !== 2) throw Error("Check computer placement");
await computers.arm(nodes[0].id, "dashboard", {focus:true});
// The calling program flies the stack and stages when ready.
```

The ID is the current part flight ID. Position is distance in metres from the centre of mass along the control axis. A positive number points toward the nose. The optional `focus` flag follows the new craft only if the pilot is still on the parent. It defaults to false. Keep the caller running until `computers.armed` clears after separation. A stop before separation discards the pending launch. Arming is temporary and must be repeated after reloading a save. The detached vessel needs power, steering authority and loaded physics. By default KSL uses KSP’s normal physics range.

For an upper stage that needs to keep flying after handing off focus, call `vessel.physicsRange(200)` on the upper stage after separation. This raises its flying, suborbital and orbital load and physics distances in kilometres. It does not change terrain loading. Use `vessel.physicsRange(0)` once the upper stage is stable and can coast on rails. Stopping the program also restores its prior settings. Values above 250 km are rejected. Extended distances can cause numerical jitter. When using Physics Range Extender, let that mod manage the ranges and omit these calls. Packed vessels pause. When KSP destroys a vessel’s loaded instance, its running program is lost. The running program does not survive saving and reloading the game.

Use `controls.actionGroup(1, true)` for a stock numbered action group on the script's own ship. It works without camera focus. The number must be 1 through 10 and the state must be a boolean. The VM continues to command that state until changed. Configure the groups in the VAB first. Standard staging and time warp still require the active vessel.

The active craft can call `vessel.decouplePort()` to release its only pre-attached docking port pair. This is for payloads assembled in the vehicle editor. The command refuses multiple candidate pairs, an inactive vessel, a simultaneous stage request or an in-flight docking connection.

## Flight instruments

In flight, click **Widget** to keep just the moving readouts and **Stop F8**. The widget expands to fit the rows, scrolls on smaller displays and uses your chosen zoom. Programs using metrics leave a **Final** snapshot on successful completion. **Dismiss** clears it. The editor also shows live values under **Instruments**.

```ts
ui.section("DELTA-V");
ui.metric("Available", () => Math.round(fuel.deltaV(315)) + " m/s", "info");
ui.metric("Heat", () => Math.round(vessel.heat * 100) + "%",
    () => vessel.heat > .9 ? "danger" : "normal");
```

`ui.metric` accepts normal, accent, info, warning or danger as a string or returning from a callback. Existing `ui.label` and `ui.button` controls still work. `fuel.deltaV(ispSeconds)` uses the rocket equation and the limiting resource in connected stock LiquidFuel and Oxidizer. It assumes a single stage, a 0.9 to 1.1 mixture by units and the supplied specific impulse in seconds. Excess propellant remains in the final mass. It cannot predict staging or the fuel used by other engines.

## Landing programs

Use a disposable test flight at normal time with a controllable upright liquid rocket, fuel, steering authority and enough thrust to climb. Disable other autopilots. Neither program compensates for a missing engine, extreme tilt, delayed engine ignition or high-speed atmospheric entry.

- **Hover** targets the radar altitude in its first constant. Play on the ground arms a Launch button which stages once. In flight it takes control without staging.
- **hoverslam** (formerly ReturnToPad) targets the stock Kerbin KSC pad. Start airborne nearby, engines already active. It cancels warp, releases SAS, deploys gear below 250 m, predicts the braking point and coasts at zero throttle until it needs to burn. Significant sideways drift can require an earlier burn. It regulates thrust for a descending touchdown, then cuts on contact. It never stages. Clearance uses part collider bounds. Available thrust is an estimate for throttleable engines and can differ from actual thrust. Landing accuracy depends on the rocket and trajectory. The controller estimates sideways stopping time and allows extra braking time when drifting away. It cannot recover every trajectory.
- **grassHopper** flies between the stock KSC launchpad and the east H on the **level 3 VAB**. Start on the pad, with fuel for a complete hop, stable landing supports, throttleable engines, good gimbal authority and a sea-level TWR above 1.18. **Play starts a three-second countdown and fires one stage if no throttleable engines are active.** For first tests use a single stage with no clamps, an intact VAB, clear pads and 1× time. The program calibrates its height on the launchpad, climbs above the roof, brakes, aligns, lands, and cuts throttle for three seconds. It repeats until stopped. Use **Stop at landing** to finish the current leg, or F8 for immediate manual control. The program checks connected LiquidFuel and Oxidizer before departing again, reserving 115% of the last leg’s cost. This is an estimate and cannot protect against fuel starvation on the first leg, blocked fuel lines or unusual propellants.
- Both programs use stock KSP telemetry. No Trajectories installation is needed. For an existing installation, back up the old ReturnToPad folder outside Programs before removing it. Saved craft selections migrate when the old folder is absent. Restart KSP for the new steering controller.

## Tank balance and atmospheric flight

When a script holds heading and commands zero throttle, KSL temporarily locks gimbals on idle throttleable engines. It releases those locks before thrust, manual steering, a stop or a loss of power. Pilot locks already set on the engines are preserved.

Use `await fuel.read()` for an array of the loaded craft’s liquid-fuel or oxidizer tanks. The ID is a flight part ID. Read it again after staging or docking. Each tank has a name, its distance along the control axis from the current centre of mass in metres (positive toward the nose), and optional liquidFuel and oxidizer records. Those records give amount, capacity and whether flow is enabled, in game units.

```ts
import { fuel, terminal } from "ksl";
export async function main() {
    const tanks = [...await fuel.read()].sort((a,b) => b.position-a.position);
    for (const t of tanks) terminal.print(t.name, t.position, t.liquidFuel?.amount);
    if (tanks.length < 2) return;
    const moved = await fuel.transfer(tanks[tanks.length-1].id, tanks[0].id, "LiquidFuel", 1);
    terminal.print("Transferred", moved, "units");
}
```

Each transfer requests one move on a physics tick. Await the receipt before the next move. Tank capacity, remaining supply, enabled flow, crossfeed connectivity and career unlocks limit the amount. A blocked request returns zero. Oxidizer moves separately. The example above moves only LiquidFuel.

`vessel.aero.dragOffset` estimates the drag-weighted axial position of parts relative to the centre of mass. It returns zero in vacuum. Lift, surface deflection, torque and sideways offsets can all change attitude. This estimate alone cannot establish stability. In `aero.coast`, use `liftDirection: "down"` to reverse the model's vertical-plane lift component. The default is `"up"`. Neither predicts temperatures.

## Time warp

```ts
import { warp, time, terminal } from "ksl";

export async function main() {
    const reached = await warp.forSeconds(120);
    terminal.print(reached ? "Arrived" : "Warp interrupted", time.universal);
}
```

Use `warp.to(ut)` for an absolute universal time, `warp.setRate(2)` to request a supported multiplier in the current KSP mode, and `warp.cancel()` to return to 1×. Read `warp.rate` and `warp.physics`. The active craft alone can issue commands. KSP applies scene, altitude and speed restrictions. Use the awaited timed commands for on-rails jumps because the program does not tick while packed. Manual on-rails warp may require the pilot to lower the rate. Stopping a warp-owning program requests normal time.

## Scripts

```ts
import { vessel, wait, terminal, ui } from "ksl";

export async function main() {
    ui.label("Height", () => vessel.radarAltitude.toFixed(0) + " m");
    const name = await terminal.input("Mission name?");
    while (true) {
        terminal.print(name, vessel.altitude.toFixed(1), "m ASL");
        await wait.seconds(1);
    }
}
```

Write a synchronous or async main function. Exporting it is recommended. Use relative imports such as `./guidance` or `./systems/index`. The host compiles the project's TypeScript sources to CommonJS using TypeScript 5.9.3 and runs JavaScript in QuickJS-NG. The game reports syntax errors. Use an external IDE for semantic type checking. No Node, npm modules, browser DOM or CLR bindings are exposed. Only run trusted code. The embedded interpreter is not a security boundary for hostile scripts.

- See [Programs/ksl.d.ts](../Programs/ksl.d.ts) in the source. The same file lives in `GameData/KSL/PluginData/Programs` after installation.
- Each computer draws 0.001 EC per simulated second when unpacked, including idle. No boot timer, storage quota or emulated CPU speed. Loss of charge stops execution. When charge returns, press Play again.
- One running program per craft. Execution follows KSP physics, normally 50 Hz. A loaded craft continues when another craft is selected. Packed craft pause. Unloading or changing scenes discards the VM. Only the active craft may stage.
- `wait.tick()` yields to the next physics step. `wait.seconds(n)` uses simulation time. `wait.realSeconds(n)` uses elapsed wall time, resuming on a physics step. Always yield inside long loops. A watchdog and memory ceiling protect the game against many runaway programs.
- Set `controls.chaseCamera = true` to follow the active vessel's horizontal surface velocity in external view. The camera stays level during rolls and flips, and holds the last direction below 6 m/s. Set it to `false` or stop the program to restore the previous view. See [Tiny Drone Overdrive](../experiments/TinyDrone/OVERDRIVE.md).
- Commands persist while main runs. Leave a control undefined to release it. On exit or error the computer disengages. Action groups retain their last states. Steering leaves roll free. Pitch and yaw use measured nose motion for damping and scale with the estimated torque of active gimbals and reaction wheels divided by the corresponding moment of inertia. The estimate excludes aerodynamic control surfaces and RCS. Disable conflicting SAS/autopilots. Response depends on vessel design. Keep main running with an await for continuous steering and panel callbacks.
- Other C# mods can reference KSL.dll and call `KSL.Telemetry.Register("mod.name", vessel => ...)` on the game thread to supply numeric values to `extra["mod.name"]`. Call Unregister on removal.

## Experimental orbital return

Load **deorbit** in flight. It is tuned for a wingless, four-engine stock Kerbin booster, with the engines already activated, throttle zero, ample gimbal authority and a working reaction wheel. Use a disposable save. Start near a circular, eastbound equatorial **150 km** orbit with a full tank. The flight test begins in orbit. A vehicle that launched itself can be too short of propellant. No automatic staging, orbit insertion or refuelling occurs in the program.

The script commands zero throttle and turns the rocket. It can wait most of an orbit for the next ignition window. It uses a powered descent, scheduling the horizontal braking ahead of the densest air. It estimates fuel use and peak dynamic pressure over candidate descent times and adjusts the burn from live position, velocity and drag. The last segment uses a bundled copy of hoverslam. The estimates assume the test booster’s stock LiquidFuel/Oxidizer mixture and Vector engine performance. They are not a flight guarantee. Keep 1× physics for guidance, leave the vessel active, and disable other autopilots.

For a fuel-saving alternative, **orbitalSlam** deliberately targets a long impact. Its short deorbit burn is followed by a coast, then an entry burn starting near 36.5 km. This limits the speed of the unshielded engines in dense air. The initial 74 km overshoot reserves room for that burn. A second coast uses atmospheric drag. It trims excessive downrange error with small retrograde pulses. It predicts the stopping point before the main retrograde burn and reassesses throttle as it brakes. A short lateral correction then aims across the pad. During **Free fall** the script commands zero throttle until the predicted stopping height or the time needed to cancel sideways motion calls for the last burn. The **Hoverslam** phase ends on contact. It uses the same full-tank test vehicle and an even narrower starting orbit. Leave it pointing retrograde under script control. It is experimental. An unexpectedly short approach, thermal damage, slow rotation, and crossrange error can defeat this strategy.

### Aerodynamics in TypeScript

```ts
import { aero, terminal, vessel } from "ksl";

export async function main() {
    await aero.prepare();
    const air = aero.sample(10_000, 450, 175);
    terminal.print("Predicted drag (kN)", air.drag);
    terminal.print("Current dynamic pressure (kPa)", vessel.aero.dynamicPressure);
    const path = aero.coast({ angleOfAttack: 180, targetAltitude: 72.47 });
    if (path.reached) terminal.print("Coast to deck altitude", path.latitude, path.longitude);
}
```

- `vessel.heat` is the highest ratio of part temperature to its limit, checking both the skin and interior of every part. A reading of `0.9` means that one part has reached 90% of its limit.
- `vessel.aero` reads stock density, static pressure, dynamic pressure, speed of sound, Mach, part drag and lift each physics tick. Angle of attack is undefined when stationary or outside the atmosphere. `vessel.nose` is a local unit vector.
- `await aero.prepare()` samples the current configuration. Sample again after staging, changing gear or opening cargo bays. `aero.sample(altitude, speed, angleOfAttack)` uses metres ASL, m/s relative to the air and degrees from nose first (0) to tail first (180). It interpolates the stock body’s pressure and temperature profile and the craft’s unshielded drag cubes in the pitch plane across 37 angles and 16 Mach values, with stock drag multipliers. Forces use kN. Lift is signed in the pitch plane.
- `aero.coast()` integrates a fixed-mass, unpowered trajectory in a rotating frame with gravity, drag and body lift. Pass a target altitude, duration and step in seconds, up to 1500 steps. Override fields such as `initial.eastSpeed` to test a hypothetical manoeuvre without modifying vessel state. Check `reached` to distinguish a crossing from the forecast time limit. The target is an altitude surface. The solver has no terrain map, thrust, bank manoeuvres, heating or attitude dynamics.
- The model is intended for stock rockets. Wings, control-surface lift, unusual part drag models, roll asymmetry, weather and replacement aerodynamic systems may produce large errors. Check `aero.hasWings` after preparation. The measured flight values include stock wing contributions.

## Building from source

Use Windows x64, .NET SDK, .NET Framework 4.7.2 targeting pack, Visual Studio 2022 C++ and LLVM/Clang tools, Node and npm. Run PowerShell from the repository root.

```powershell
.\build.ps1 -KspRoot (Read-Host 'KSP installation folder')
```

The script regenerates the part mesh and palette with model.cjs, downloads pinned QuickJS-NG and TypeScript sources, compiles, type-checks, runs the standalone checks and writes ZIPs under dist. The game files remain local. The normal build runs the standalone checks without launching the game.

## Implementation references

[KSP PartModule lifecycle](https://kspmoddinglibs.github.io/KSPDocsSite/class_part_module.html), [Vessel control callbacks](https://kspmoddinglibs.github.io/KSPDocsSite/class_vessel.html), [resource API](https://kspmoddinglibs.github.io/KSPDocsSite/class_part.html), [TypeScript transpileModule](https://github.com/microsoft/TypeScript/wiki/Using-the-Compiler-API) and [QuickJS-NG](https://github.com/quickjs-ng/quickjs). Third-party notices ship in the binary package. No KSP binaries or stock models are redistributed.
