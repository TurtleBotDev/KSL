# KSL · Kerbal Scripting Language

Program your spacecraft in TypeScript. Attach a **KSL Flight Computer**, open the in-game editor, and run a `main.ts` that can read telemetry, steer the craft and draw its own instruments. You can also edit the same files in your usual IDE.

**Kerbal Space Program 1.12.5 · Windows x64**

[Download KSL](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-0.11.3-win64.zip) · [API guide](docs/API.md) · [Flight manual](docs/flight-manual.md) · [TypeScript declarations](Programs/ksl.d.ts)

## Watch Tiny Drone fly the KSC circuit

[![Tiny Drone races through the tunnel, backflips under the skybridge and reignites its engine to fly clear of the buildings. Open the full flight video.](docs/media/preview.gif)](https://raw.githubusercontent.com/TurtleBotDev/KSL/main/docs/media/overdrive.mp4)

**[Watch the uncut flight](https://raw.githubusercontent.com/TurtleBotDev/KSL/main/docs/media/overdrive.mp4)** · [Download the MP4](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-Overdrive.mp4) · [Read the autopilot](experiments/TinyDrone/overdrive/main.ts)

A single TypeScript program flies through the tracking dishes, clears the research tunnel twice, flips under the skybridge and lands back on the pad. The chase camera follows the direction of travel. The clip above shows two excerpts. The full recording runs at normal game speed with the KSL widget visible.

| Lap | Peak speed | Touchdown from pad center | Propellant remaining |
|---:|---:|---:|---:|
| 40.48 s | 710 km/h | 2.08 m | 9% |

[Fly the demo](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-Overdrive-0.11.3.zip) with the included craft, mod and program. Read the [setup instructions](experiments/TinyDrone/OVERDRIVE.md) first. **Play overdrive** ignites the engine after 0.6 seconds. Small differences in orientation or physics timing can turn a clean run into a collision.

## Starship returns to the VAB

![Starship fires its engines on descent and lands on the helipad next to the booster.](docs/media/helipad.gif)

The booster is already on the right helipad. Watch the upper stage turn upright, brake and touch down on the left. This flight shows what two KSL computers can do after [separation](docs/API.md#separation-and-radio). The downloadable demo is Tiny Drone.

## Install and run your first program

1. Close KSP. Extract **one** of the ZIPs above into the game folder. Check for `GameData/KSL/Plugins/KSL.dll`. Back up any existing programs before upgrading.
2. In the VAB or SPH, find **KSL Flight Computer** under **Control**. Attach it to a powered craft with a command source.
3. Open **KSL** on the toolbar. Choose **+ Program**, name it `dashboard` and replace its `main.ts` with the example below. Save with **Ctrl+S**.
4. Launch the craft, then choose **Play dashboard**. This example reads instruments on the pad without touching the controls. Select **Widget** for the small flight panel.

```ts
import { terminal, ui, vessel, wait } from "ksl";

export async function main() {
    terminal.print("Monitoring", vessel.name, "on", vessel.body);

    ui.section("FLIGHT");
    ui.metric("Speed", () => vessel.surfaceSpeed.toFixed(1) + " m/s");
    ui.metric("Altitude", () => vessel.altitude.toFixed(1) + " m");
    ui.metric("Fuel", () => vessel.liquidFuel.toFixed(1) + " units", "accent");

    while (true) {
        const charge = vessel.charge.toFixed(1);
        terminal.print("Power", charge, "EC");
        await wait.seconds(5);
    }
}
```

**F8** stops the program and releases control. The throttle stays at its last setting. Press **X** to cut throttle if needed. Closing the editor leaves the program running.

## Inside the IDE

![The KSL editor running the dashboard example, with live instruments and a terminal](docs/media/editor.png)

| Program library | Editor settings | Flight widget |
|:---:|:---:|:---:|
| [![Browse projects on disk or load them onto the current vessel](docs/media/library.png)](docs/media/library.png) | [![Change transparency, line numbers and syntax colors](docs/media/settings.png)](docs/media/settings.png) | [![Watch live instruments with the editor collapsed](docs/media/widget.png)](docs/media/widget.png) |

**Open folder** takes you to `GameData/KSL/PluginData/Programs`. Each program is a directory with a `main.ts`. Clean buffers refresh when you save externally. Restart a running program to pick up the changes. Use **Load** and **Unload** to choose which programs travel with a craft. The files stay on disk.

## What to try next

| Goal | Starting point |
|---|---|
| Write a control loop and keep it responsive | [API guide](docs/API.md) |
| Hold altitude or fly a powered landing | [Hover](Programs/Hover/main.ts) · [hoverslam](Programs/hoverslam/main.ts) |
| Predict a coast through the atmosphere | [Aerodynamics](docs/API.md#aerodynamics) · [Orbital return](Programs/orbitalSlam/main.ts) |
| Start a second flight computer at separation | [Separation](docs/API.md#separation-and-radio)
| Study the obstacle course | [Flight notes](experiments/TinyDrone/OVERDRIVE.md) · [Route generator](experiments/TinyDrone/overdrive.py) |

KSL includes its TypeScript compiler and QuickJS-NG runtime. Playing requires no Node.js installation. Run only scripts you trust. Robotics and propeller controls require Breaking Ground.

## Build from source

See [build prerequisites and tests](docs/flight-manual.md#building-from-source). From the repository root on Windows, point the build at your local game installation.

```powershell
.\build.ps1 -KspRoot (Read-Host 'KSP installation folder')
```

The build checks the scripts, compiles the plugin and native runtime, runs the standalone tests and writes packages under `dist/`. The game and its assemblies are not included. Third-party notices ship with the mod.
