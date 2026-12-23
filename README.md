# KSL · Kerbal Scripting Language

**Program your spacecraft in TypeScript.** Read live telemetry, write your own autopilot and build flight instruments with the `ksl` module. Edit in Kerbal Space Program or use your usual IDE. The compiler and runtime ship with the mod.

**Kerbal Space Program 1.12.5 · Windows x64**

[Download KSL](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-0.11.3-win64.zip) · [Documentation](https://turtlebotdev.github.io/KSL/) · [API reference](https://turtlebotdev.github.io/KSL/#reference) · [Flight manual](docs/flight-manual.md) · [TypeScript declarations](Programs/ksl.d.ts)

## Your first flight program

This `main.ts` waits for liftoff, tracks your height above the launchpad and prints the peak at touchdown. You fly the craft.

```ts
import { terminal, ui, vessel, wait } from "ksl";

const metres = (value: number) => Math.round(value) + " m";

export async function main() {
    const pad = vessel.altitude;
    let peak = 0;

    ui.metric("Above pad", () => metres(vessel.altitude - pad));
    ui.metric("Peak", () => metres(peak), "accent");

    await wait.until(() => !vessel.landed);
    while (!vessel.landed) {
        peak = Math.max(peak, vessel.altitude - pad);
        await wait.tick();
    }
    terminal.print("Touchdown! Peak height", metres(peak));
}
```

KSL runs one program per vessel. `ui.metric` reads its value from a callback, so you register each instrument once. `await wait.tick()` resumes on KSP’s next physics step. At 1× that is usually every 20 ms of simulated time. Use `time.delta` in calculations.

## Install and run your first program

1. Close KSP. Back up any existing programs and extract the [KSL ZIP](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-0.11.3-win64.zip) into the game folder. Check for `GameData/KSL/Plugins/KSL.dll`.
2. In the VAB or SPH, attach a **KSL Flight Computer** from **Control** to a powered craft with a command source.
3. Open **KSL → + Program**, name it `altimeter`, paste the example into `main.ts` and save with **Ctrl+S**.
4. On the pad, select **Play altimeter** and switch to **Widget**. Both readings should start near zero. Launch manually and watch the peak hold as you descend.

**F8** stops a program and releases control. The last throttle setting stays in effect. Press **X** to cut throttle if needed. Closing the editor leaves the program running.

## Writing TypeScript in KSL

Use **Open folder** to edit `GameData/KSL/PluginData/Programs` in your IDE. Each program has a folder and a `main.ts` entry point. Add helper files with **+ File** and import them with relative paths such as `import { steer } from "./guidance"`.

The in-game editor refreshes unmodified files when you save elsewhere. Restart a running program to pick up changes. The bundled [type declarations](Programs/ksl.d.ts) and [tsconfig.json](Programs/tsconfig.json) provide completions and type checking in an external TypeScript editor. KSL reports syntax errors in game.

| What you want to do | API | Example |
|---|---|---|
| Display live flight data | [`vessel`, `ui`, `terminal`](docs/API.md#instruments) | [Dashboard](examples/dashboard/main.ts) |
| Steer and regulate thrust | [`controls`, `autopilot`](docs/API.md#controls) | [Hover](Programs/Hover/main.ts) |
| Time a landing burn | [`time`, `wait`](docs/API.md#timing) | [hoverslam](Programs/hoverslam/main.ts) |
| Predict an atmospheric coast | [`aero`](docs/API.md#aerodynamics) | [orbitalSlam](Programs/orbitalSlam/main.ts) |
| Coordinate two vessels | [`computers`, `radio`](docs/API.md#separation-and-radio) | [Transmitter and receiver](docs/API.md#separation-and-radio) |

## Inside the IDE

![The KSL editor running the dashboard example, with live instruments and a terminal](docs/media/editor.png)

| Program library | Editor settings | Flight widget |
|:---:|:---:|:---:|
| [![Browse projects on disk or load them onto the current vessel](docs/media/library.png)](docs/media/library.png) | [![Change transparency, line numbers and syntax colors](docs/media/settings.png)](docs/media/settings.png) | [![Watch live instruments with the editor collapsed](docs/media/widget.png)](docs/media/widget.png) |

## KSL in flight

| [Tiny Drone · watch the full flight](https://raw.githubusercontent.com/TurtleBotDev/KSL/main/docs/media/overdrive.mp4) | Starship lands beside its booster |
|:---:|:---:|
| [![Tiny Drone flies through a tunnel, backflips under the bridge and powers away.](docs/media/preview.gif)](https://raw.githubusercontent.com/TurtleBotDev/KSL/main/docs/media/overdrive.mp4) | ![Starship lands on the second VAB helipad.](docs/media/helipad.gif) |

[Read the Tiny Drone autopilot](experiments/TinyDrone/overdrive/main.ts) · [Fly the demo](experiments/TinyDrone/OVERDRIVE.md)

## Build from source

See [build prerequisites and tests](docs/flight-manual.md#building-from-source). From the repository root on Windows, point the build at your local game installation.

```powershell
.\build.ps1 -KspRoot (Read-Host 'KSP installation folder')
```

The build checks the scripts, compiles the plugin and native runtime, runs the standalone tests and writes packages under `dist/`. The game and its assemblies are not included. Third-party notices ship with the mod.
