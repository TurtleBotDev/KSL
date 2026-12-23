# KSL TypeScript API

[Home](../README.md) · [Flight manual](flight-manual.md) · [All types and signatures](../Programs/ksl.d.ts) · [Example programs](../Programs)

KSL 0.11.3 runs one TypeScript program per vessel. Start with an instrument that leaves the controls alone, then add guidance one axis at a time.

[First program](#first-program) · [Timing](#timing) · [Instruments](#instruments) · [Telemetry](#telemetry) · [Controls](#controls) · [Fuel](#fuel) · [Aerodynamics](#aerodynamics) · [Warp](#warp) · [Separation and radio](#separation-and-radio) · [Robotics](#robotics) · [Troubleshooting](#troubleshooting)

## First program

Attach a **KSL Flight Computer** to a powered craft with a command source. From the toolbar, open **KSL → + Program** and name the folder `instruments`. Replace `main.ts` with the example below. Save with **Ctrl+S**, go to the launchpad and select **Play instruments**.

```ts
import { terminal, ui, vessel, wait } from "ksl";

export async function main() {
    const start = vessel.altitude;
    let done = false;
    ui.metric("Climb", () => (vessel.altitude - start).toFixed(1) + " m");
    ui.button("Finish", () => { done = true; });
    await wait.until(() => done);
    terminal.print("Final height above start", vessel.altitude - start, "m");
}
```

On the pad, **Climb** should stay close to zero. Launch manually to see it change. **Finish** ends this example. For the instruments in the screenshots, copy [dashboard/main.ts](../examples/dashboard/main.ts) instead.

![Program library open beside the dashboard source](media/library.png)

**Open folder** opens `GameData/KSL/PluginData/Programs`. Each direct child folder with a `main.ts` is a program. Keep `ksl.d.ts` and `tsconfig.json` in the Programs root for editor completions. Split a project into files with relative imports such as `import { steer } from "./guidance"`. Imports stay inside the program folder.

**Library** shows projects on disk that the craft hasn't loaded. **Load** adds one to the craft. **Unload** keeps its files on disk. The editor detects external saves while open. If both editors changed the file, **Reload** takes the disk version and **Overwrite** takes the in-game buffer. Restart a running program to use new source.

KSL compiles with TypeScript 5.9.3 and runs JavaScript modules in QuickJS-NG. The in-game compiler reports syntax errors. Use your IDE for full type checking. The runtime provides `"ksl"`, local modules and standard JavaScript, with no Node.js, npm packages, browser APIs or CLR access. Only run code you trust.

## Timing

KSL follows KSP's physics updates. There is no separate 50 Hz timer. At normal speed the usual step is 0.02 simulated seconds. At 4× physics warp the step can grow to 0.08 seconds. The IDE displays the reciprocal of the current step, rounded to a whole number. That number describes simulation time. The number of updates you see per real second also depends on how fast KSP is running.

Read the values you need each tick. Save a number like `const start = vessel.altitude` to keep a past reading. Holding a reference to `vessel` keeps showing live data.

| API | Meaning |
|---|---|
| `await wait.tick()` | Resume on the next physics step, normally about 50 steps per second. |
| `time.tick`, `time.delta` | Program tick count and current physics step in seconds. Use `delta` for integration. |
| `time.seconds`, `await wait.seconds(2)` | Elapsed simulation time while running and a two-second simulation delay. |
| `time.realSeconds`, `await wait.realSeconds(2)` | Elapsed wall time and a delay that resumes on a physics update. |
| `time.universal` | KSP universal time in seconds, useful for orbital events. |
| `await wait.until(() => vessel.landed)` | Test the predicate on subsequent ticks until true. |

Use the actual step length when accumulating quantities. This read-only example estimates how far a moving vessel travels over ten simulated seconds by adding speed times elapsed time.

```ts
import { terminal, time, vessel, wait } from "ksl";

export async function main() {
    const end = time.seconds + 10;
    let distance = 0;
    while (time.seconds < end) {
        const dt = Math.min(time.delta, end - time.seconds);
        distance += vessel.surfaceSpeed * dt;
        await wait.tick();
    }
    terminal.print("Distance", Math.round(distance), "m");
}
```

Always `await` in a continuous loop. A busy loop can trip the watchdog before KSP can advance physics. Returning from `main` ends the session, including steering and callbacks.

Computers on one vessel share a program and draw 0.001 EC/s while unpacked, including at idle. Switching focus leaves a loaded, unpacked vessel running. Packing pauses it. Unloading the vessel, leaving the scene or losing power ends the session. Reloading a save restores the program selection, so press **Play** to start again.

## Instruments

Register widgets once, before the control loop. Value callbacks should be quick and free of side effects. Use **Widget** to watch them with the editor collapsed.

```ts
import { terminal, ui, vessel, wait } from "ksl";

export async function main() {
    const title = await terminal.input("Flight name?");
    ui.section(title || "FLIGHT");
    ui.metric("Heat", () => (100 * vessel.heat).toFixed(0) + "%",
        () => vessel.heat > 0.9 ? "danger" : "normal");
    ui.label("Body", () => vessel.body);
    ui.button("Log height", () => terminal.print(vessel.altitude, "m ASL"));
    while (true) await wait.tick();
}
```

`ui.metric` accepts a static tone or a callback returning `"normal"`, `"accent"`, `"info"`, `"warning"` or `"danger"`. Include units in the displayed value. Call `ui.clear()` before rebuilding a panel. `terminal.print` and `console.log` write to the terminal. A pending `terminal.input` consumes the next line.

![KSL flight widget displaying live dashboard metrics on the launchpad](media/widget.png)

## Telemetry

Import `vessel` from `"ksl"`. All fields in this table are relative to `vessel`.

| Fields | Units and interpretation |
|---|---|
| `name`, `body`, `active`, `landed` | Craft name, current body, whether the player has selected the craft, and ground state. |
| `latitude`, `longitude` | Degrees. North and east are positive. |
| `altitude`, `radarAltitude`, `clearance` | Metres above sea level, above terrain or water, and estimated gap under the lowest part collider. For a tall rocket, use `clearance` near touchdown. |
| `eastSpeed`, `northSpeed`, `verticalSpeed`, `surfaceSpeed` | Surface-frame m/s. Vertical speed is positive up. Surface speed is the magnitude. |
| `attitude.heading`, `attitude.pitch`, `attitude.bank` | Degrees clockwise from north, nose above horizon and right wing down. Heading and bank are ambiguous at vertical pitch. |
| `nose.east`, `nose.north`, `nose.up` | Components of the pointing unit vector, useful near vertical. |
| `mass`, `gravity`, `availableThrust` | Tonnes, m/s² and estimated kN from active throttleable engines. Compute thrust-to-weight as `vessel.availableThrust / (vessel.mass * vessel.gravity)`. |
| `charge`, `power.capacity`, `power.solar`, `power.sunElevation` | Available EC, EC capacity, panel EC/s and solar elevation in degrees. |
| `heat` | Highest part temperature divided by its own limit, including both skin and interior. |
| `crew.aboard`, `crew.capacity`, `sample` | Kerbals, seats, and the sample canister's `kg`, `subject` and `stored` fields. |

Use `vessel.orbit` for orbital data. `apoapsis` and `periapsis` are metres above sea level. `period`, `timeToApoapsis` and `timeToPeriapsis` are seconds. Orbital `eastSpeed` and `northSpeed` are inertial. `state.r` and `state.v` are body-relative position and velocity vectors with Z north. `system` holds body parameters and epoch states. `phase` gives relative longitudes in degrees. Check `next?.body` before reading a predicted sphere-of-influence transition.

## Controls

**Stop** or **F8** releases script control. The throttle stays at its last value. Press **X** to cut throttle on throttleable engines. Closing the KSL window keeps the script running. Test new controllers in a disposable sandbox flight.

This example holds the current nose direction for up to five seconds. Start in stable flight with SAS and other autopilots off. It leaves throttle and roll to the pilot and never stages.

```ts
import { autopilot, time, vessel, wait } from "ksl";

export async function main() {
    const { heading, pitch } = vessel.attitude;
    if (!vessel.active || vessel.landed || Math.abs(pitch) > 85) return;
    autopilot.holdHeading(heading, pitch);
    const end = time.seconds + 5;
    await wait.until(() => !vessel.active || vessel.landed || time.seconds >= end);
    autopilot.disengage();
}
```

| Command | Effect |
|---|---|
| `autopilot.holdHeading(90, 15)` | Point east, 15° above the horizon. Heading accepts 0–360°, pitch −90° to 90°. Roll stays free. |
| `controls.throttle = 0.4` | Command 40% throttle. The range is 0–1. Set `undefined` to release an axis. |
| `controls.pitch`, `controls.yaw`, `controls.roll` | Inputs from −1 to 1. Direct pitch or yaw cancels heading hold. A zero input still owns that axis. |
| `controls.sas`, `controls.rcs`, `controls.gear`, `controls.brakes` | Boolean commands. The properties report the script's requests. |
| `controls.actionGroup(1, true)` | Set a configured custom group from 1 to 10, even on an unfocused craft. Groups retain their state after exit. |
| `controls.chaseCamera = true` | Follow the active vessel's surface track in external view. Set false to release. |
| `vessel.stage()` | Activate the next stage on the active craft. Check your stage sequence first. |
| `vessel.decouplePort()` | Release the active vessel's single editor-attached port pair. Multiple pairs, in-flight docking and simultaneous staging are unsupported. |

See [Hover](../Programs/Hover/main.ts) for a throttle loop and [Overdrive](../experiments/TinyDrone/overdrive/main.ts) for direct control through a flip.

## Fuel

`vessel.liquidFuel` and `vessel.oxidizer` report connected stock resource units. `fuel.deltaV(315)` estimates m/s for a single stage at 315 seconds of specific impulse. It assumes 0.9 units of LiquidFuel per 1.1 units of Oxidizer and keeps excess propellant in the final mass.

```ts
import { fuel, terminal } from "ksl";

export async function main() {
    for (const tank of await fuel.read()) {
        terminal.print(tank.id, tank.name, tank.position.toFixed(2), "m",
            "LF", tank.liquidFuel?.amount ?? 0, "Ox", tank.oxidizer?.amount ?? 0);
    }
}
```

A positive tank position is toward the nose from the current centre of mass. Refresh IDs after staging or docking. `await fuel.transfer(fromId, toId, "LiquidFuel", 1)` requests one unit and returns how much actually moved. Await each transfer before the next. Move `"Oxidizer"` separately. If the result is zero, check supply, tank capacity, flow settings, crossfeed and career unlocks.

## Aerodynamics

Read `vessel.aero` for the current flight. Density is in kg/m³, pressure and dynamic pressure in kPa, sound speed in m/s and forces in kN. `angleOfAttack` is in degrees and can be undefined at rest or in vacuum. `dragOffset` estimates the axial centre of drag relative to the centre of mass, in metres.

For a forecast, sample the current configuration with `await aero.prepare()`. Repeat after staging, changing gear or exposing parts. The example compares nose-first and tail-first drag, then predicts a tail-first coast to 1 km above sea level. Run it above 1 km. It sends no control commands.

```ts
import { aero, terminal, vessel } from "ksl";

export async function main() {
    if (vessel.altitude <= 1000) return;
    await aero.prepare();
    if (aero.hasWings) terminal.print("Forecast omits wing forces");
    for (const angle of [0, 180]) {
        const sample = aero.sample(vessel.altitude, vessel.surfaceSpeed, angle);
        terminal.print(angle, "deg", sample.drag.toFixed(2), "kN");
    }
    const p = aero.coast({ angleOfAttack: 180, targetAltitude: 1000,
                           duration: 600, step: 0.5 });
    if (p.reached) terminal.print(p.seconds, "s", p.latitude, p.longitude);
    else terminal.print("No crossing during the forecast");
}
```

`aero.coast` integrates gravity, body drag and lift at constant mass and incidence, with up to 1,500 steps. Use `liftDirection: "down"` to reverse vertical-plane lift or `initial: { eastSpeed: 200 }` to test a hypothetical state. The target is an altitude surface. A crossing does not establish terrain clearance. The solver omits engine burns, steering, bank, temperatures and wing forces. Compare predictions with live telemetry before relying on them. [orbitalSlam](../Programs/orbitalSlam/main.ts) is a worked example.

## Warp

Use timed on-rails warp only during a safe coast on the active vessel. Allow time for braking and attitude changes. Keep 1× physics during manoeuvres and atmospheric flight. KSP can restrict or interrupt a request.

```ts
import { terminal, time, vessel, warp } from "ksl";

export async function main() {
    if (!vessel.active || vessel.body !== "Kerbin" || vessel.orbit.periapsis < 80000) return;
    const reached = await warp.forSeconds(30);
    terminal.print(reached ? "Coast complete" : "Warp interrupted", time.universal);
}
```

`await warp.to(ut)` takes a future universal time. Both timed methods resume on a physics update. `warp.setRate(multiplier)` requests a supported rate in the current mode. Check `warp.rate`, `warp.automatic` and `warp.physics`. `warp.cancel()` requests 1×. A packed program cannot poll for its own exit from manual on-rails warp.

## Separation and radio

Place one computer on each stage and load both programs before launch. `computers.list()` gives each terminal's flight ID and axial position. For a two-stage stack rooted on the upper stage, choose the aft terminal. Load [dashboard](../examples/dashboard/main.ts) on the stack first. This example arms the booster and waits for **manual staging**. It does not ignite an engine.

```ts
import { computers, terminal, vessel, wait } from "ksl";

export async function main() {
    const nodes = computers.list().sort((a, b) => a.position - b.position);
    if (!vessel.active || nodes.length !== 2) return;
    await computers.arm(nodes[0].id, "dashboard", { focus: false });
    terminal.print("Armed. Separate when ready.");
    await wait.until(() => !computers.armed);
    terminal.print("Handoff complete");
}
```

The dashboard starts after detachment. Stopping the caller early cancels the handoff. `focus: true` follows the detached stage if the parent is still selected.

For two already separate craft, run this transmitter on one computer.

```ts
import { radio, vessel, wait } from "ksl";

export async function main() {
    while (true) {
        radio.broadcast(42, { height: vessel.altitude });
        await wait.seconds(0.1);
    }
}
```

Run this receiver on the other. The first read subscribes. A missing or stale message displays **No signal**.

```ts
import { radio, ui, wait } from "ksl";

export async function main() {
    let value = "No signal";
    ui.metric("Remote altitude", () => value);
    while (true) {
        const packet = radio.read<{ height: number }>(42, 0.5);
        const h = packet?.data?.height;
        value = typeof h === "number" && Number.isFinite(h)
            ? h.toFixed(1) + " m" : "No signal";
        await wait.tick();
    }
}
```

- Radio is local to the game. Both vessels need power, running programs and unpacked physics at the same celestial body. Messages appear from the next tick.
- Ports range from 1 to 65,535. A payload can contain up to 512 JSON characters. Use up to eight outgoing ports per tick and eight receive subscriptions. The latest sample wins.
- `radio.read<T>(port, maxAge)` returns `{ from, age, data }` or `undefined`. Maximum age defaults to 0.25 seconds and can be set up to 2 seconds. Validate incoming values before using them to fly.
- `vessel.physicsRange(km)` can extend that craft's flight physics range up to 250 km. Large distances can introduce jitter. Zero or program stop restores the previous ranges. Use only one range manager at a time.

## Robotics

For Breaking Ground hinges and rotation servos, `robotics.servos()` reports IDs, angles, limits, speed, lock state and location relative to the centre of mass. Positive `axial` is toward the nose and positive `lateral` is to the right. Pass an unlocked servo's ID to `robotics.rotate(id, degrees, speed)`. Respect `min`, `max`, `minSpeed` and `maxSpeed`. Speed is in degrees per second. Command at most 16 distinct servos per tick.

For electric propellers, `controls.propeller(rpm, degrees, torquePercent)` sets a 0–460 RPM limit, blade pitch from −60° to 60° and torque from 0–100% (default 100%). Read `vessel.propeller` for rotor and blade counts, RPM, pitch, incidence and signed axial thrust in kN.

Other C# plugins can register numeric telemetry on the game thread with `KSL.Telemetry.Register("mod.name", vessel => ...)`. Read it with `extra["mod.name"]`, handle `undefined` when unavailable and unregister the provider on removal.

## Troubleshooting

| Symptom | Check |
|---|---|
| Program missing | Put `main.ts` directly in a program folder, open **Library** and select **Load**. |
| Old code still flies | Resolve editor conflicts, save, stop the current session and press **Play** again. |
| Panel disappears immediately | Keep `main` running with `await wait.until(...)` or a yielding loop. |
| Craft has no steering | Check EC, control authority, reference orientation, SAS and competing autopilots. |
| Background stage stops | Check that it still has a terminal, power, an active session and loaded physics. |
| Need a command or exact type | Enter `help` in the terminal or open [ksl.d.ts](../Programs/ksl.d.ts). |
