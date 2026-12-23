# KSL TypeScript API

[Home](../README.md) · [Flight manual](flight-manual.md) · [All types and signatures](../Programs/ksl.d.ts) · [Example programs](../Programs)

KSL 0.11.3 runs one TypeScript program per vessel. Start with an instrument that leaves the controls alone, then add guidance one axis at a time.

[First program](#first-program) · [Timing](#timing) · [Instruments](#instruments) · [Telemetry](#telemetry) · [Controls](#controls) · [Fuel](#fuel) · [Aerodynamics](#aerodynamics) · [Warp](#warp) · [Separation and radio](#separation-and-radio) · [Robotics](#robotics) · [Troubleshooting](#troubleshooting)

## First program

1. On a powered craft with KSL, choose **KSL → + Program → instruments**.
2. Paste this into `main.ts`. Press **Ctrl+S**.
3. On the pad, choose **Play instruments**. You keep control.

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

Launch manually. **Climb** shows height above the starting point. **Finish** ends the program. [Dashboard source](../examples/dashboard/main.ts)

![Program library open beside the dashboard source](media/library.png)

**Open folder** opens `GameData/KSL/PluginData/Programs`. Keep `ksl.d.ts` and `tsconfig.json` for editor completions. Import local helpers with `import { steer } from "./guidance"`.

**Load** and **Unload** change the craft’s program list. Files stay on disk. Resolve conflicts with **Reload** (disk) or **Overwrite** (editor). Restart after edits.

KSL bundles TypeScript 5.9.3 and QuickJS-NG. Check types in your IDE. Use local modules only. No Node, npm, browser or CLR APIs. Run trusted scripts.

## Timing

KSL runs once per KSP physics tick. The IDE shows ticks per **simulated** second.

- At 1×, expect 20 ms per tick (50 Hz).
- At 4× physics warp, expect 80 ms (12.5 Hz).
- Use `time.delta` for the actual step. Real-time speed varies.

Save `const start = vessel.altitude` for a snapshot. The `vessel` object stays live.

| API | Meaning |
|---|---|
| `await wait.tick()` | Resume on the next physics step, normally about 50 steps per second. |
| `time.tick`, `time.delta` | Program tick count and current physics step in seconds. Use `delta` for integration. |
| `time.seconds`, `await wait.seconds(2)` | Elapsed simulation time while running and a two-second simulation delay. |
| `time.realSeconds`, `await wait.realSeconds(2)` | Elapsed wall time and a delay that resumes on a physics update. |
| `time.universal` | KSP universal time in seconds, useful for orbital events. |
| `await wait.until(() => vessel.landed)` | Test the predicate on subsequent ticks until true. |

Use the actual step to estimate distance over ten simulated seconds.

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

Always `await` in loops. A busy loop can trip the watchdog. Returning from `main` ends script control.

Computers on one vessel share one program and draw 0.001 EC/s while unpacked.

- Switching focus keeps loaded, unpacked vessels running.
- Packing pauses the program.
- Unloading, leaving the scene or losing power stops it. Press **Play** to restart.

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

`ui.metric` accepts a tone or a callback returning `normal`, `accent`, `info`, `warning` or `danger`. Include units. `ui.clear()` resets the panel. `terminal.input` reads the next line.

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

Use `vessel.orbit` for inertial data.

- Apsides use metres above sea level. Times use seconds.
- `state.r` and `state.v` use body-relative axes with Z north.
- `system` holds body data. `phase` gives relative longitude in degrees.
- Check `next?.body` before using the next sphere-of-influence transition.

## Controls

**F8** releases control but keeps the last throttle setting. **X** cuts throttle. Closing the editor leaves the program running. Test in Sandbox.

This example holds the nose direction for five seconds. Start in stable flight with SAS off. You control roll and throttle.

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

`vessel.liquidFuel` and `vessel.oxidizer` use KSP units. `fuel.deltaV(315)` estimates m/s for one stage at 315 s Isp with a 0.9:1.1 fuel mix.

```ts
import { fuel, terminal } from "ksl";

export async function main() {
    for (const tank of await fuel.read()) {
        terminal.print(tank.id, tank.name, tank.position.toFixed(2), "m",
            "LF", tank.liquidFuel?.amount ?? 0, "Ox", tank.oxidizer?.amount ?? 0);
    }
}
```

A positive tank position points toward the nose. Refresh IDs after staging or docking.

`await fuel.transfer(fromId, toId, "LiquidFuel", 1)` returns the amount moved. Await each transfer. Move `"Oxidizer"` separately. A zero result can mean blocked flow or no room.

## Aerodynamics

Read `vessel.aero` for density (kg/m³), pressure (kPa), sound speed (m/s) and forces (kN). `angleOfAttack` uses degrees and can be undefined at rest or in vacuum. `dragOffset` uses metres from the centre of mass.

For a forecast, call `await aero.prepare()` after any change in shape. Try this unpowered prediction above 1 km. It leaves controls alone.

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

`aero.coast` integrates gravity, body drag and lift for up to 1,500 steps. It assumes constant mass and angle of attack.

**Check terrain clearance separately.** The model omits thrust, bank, heating and wing forces. [See orbitalSlam](../Programs/orbitalSlam/main.ts).

## Warp

Use warp on a safe coast while active. Return to 1× for manoeuvres and atmospheric flight.

```ts
import { terminal, time, vessel, warp } from "ksl";

export async function main() {
    if (!vessel.active || vessel.body !== "Kerbin" || vessel.orbit.periapsis < 80000) return;
    const reached = await warp.forSeconds(30);
    terminal.print(reached ? "Coast complete" : "Warp interrupted", time.universal);
}
```

`await warp.to(ut)` targets a future universal time. Timed commands return false if stopped early.

`warp.setRate(multiplier)` requests a supported rate. `warp.cancel()` returns to 1×. Packed programs cannot poll for an exit.

## Separation and radio

Place a computer on each stage. Load both programs, including [dashboard](../examples/dashboard/main.ts). Use an upright stack rooted on the upper stage.

This example arms the aft terminal. **Stage manually** when ready.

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

For Breaking Ground hinges and rotators, call `robotics.servos()` to find IDs and limits.

Use `robotics.rotate(id, degrees, speed)` on an unlocked joint. Speed uses degrees/s. Command up to 16 servos per tick.

For electric propellers, use `controls.propeller(rpm, degrees, torquePercent)`. Limits are 0–460 RPM, ±60° and 0–100% torque. Read `vessel.propeller` for feedback.

Other C# plugins can register numbers with `KSL.Telemetry.Register`. Check `extra["mod.name"]` for `undefined` before use.

## Troubleshooting

| Symptom | Check |
|---|---|
| Program missing | Put `main.ts` directly in a program folder, open **Library** and select **Load**. |
| Old code still flies | Resolve editor conflicts, save, stop the current session and press **Play** again. |
| Panel disappears immediately | Keep `main` running with `await wait.until(...)` or a yielding loop. |
| Craft has no steering | Check EC, control authority, reference orientation, SAS and competing autopilots. |
| Background stage stops | Check that it still has a terminal, power, an active session and loaded physics. |
| Need a command or exact type | Enter `help` in the terminal or open [ksl.d.ts](../Programs/ksl.d.ts). |
