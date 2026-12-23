# KSL · Kerbal Scripting Language

**Write flight software in TypeScript.** Attach a computer, open the editor and press Play.

[Download for KSP 1.12.5 · Windows x64](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-0.11.3-win64.zip) · [Guide](https://turtlebotdev.github.io/KSL/) · [API reference](https://turtlebotdev.github.io/KSL/#reference)

## Try grassHopper

**Launchpad → VAB helipad → Launchpad**

[Play the simulation](https://turtlebotdev.github.io/KSL/#overview-grasshopper-round-trip) · [Get the one-trip program](https://turtlebotdev.github.io/KSL/#grasshopper) · [Read the looping version](Programs/grassHopper/main.ts)

## Install and run your first program

1. Back up your programs. Close KSP and extract the ZIP into the game folder.
2. In the VAB, attach **Control → KSL Flight Computer** to a powered craft.
3. Choose **KSL → + Program → altimeter**. Paste this into `main.ts` and save with **Ctrl+S**.
4. On the pad, click **Play altimeter**. Fly manually to see your height.

```ts
import { ui, vessel, wait } from "ksl";

export async function main() {
    const pad = vessel.altitude;
    ui.metric("Above pad", () => Math.round(vessel.altitude - pad) + " m");
    while (true) await wait.tick();
}
```

**F8** releases control. **X** cuts throttle. Closing the editor keeps the program running.

**Open folder** lets you edit in your own IDE. Restart the program after saving changes.

## Inside the IDE

![The KSL editor running the dashboard example, with live instruments and a terminal](docs/media/editor.png)

| Program library | Editor settings | Flight widget |
|:---:|:---:|:---:|
| [![Browse projects on disk or load them onto the current vessel](docs/media/library.png)](docs/media/library.png) | [![Change transparency, line numbers and syntax colors](docs/media/settings.png)](docs/media/settings.png) | [![Watch live instruments with the editor collapsed](docs/media/widget.png)](docs/media/widget.png) |

## KSL in flight

| [Tiny Drone · watch the full flight](https://turtlebotdev.github.io/KSL/media/overdrive.mp4) | Starship lands beside its booster |
|:---:|:---:|
| [![Tiny Drone flies through a tunnel, backflips under the bridge and powers away.](docs/media/preview.gif)](https://turtlebotdev.github.io/KSL/media/overdrive.mp4) | ![Starship lands on the second VAB helipad.](docs/media/helipad.gif) |

[Read the Tiny Drone autopilot](experiments/TinyDrone/overdrive/main.ts) · [Fly the demo](experiments/TinyDrone/OVERDRIVE.md)

[Build from source](docs/flight-manual.md#building-from-source) · [TypeScript definitions](Programs/ksl.d.ts)
