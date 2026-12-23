# Overdrive | Tiny Drone

A timed KSL obstacle course for the stock, fully upgraded KSC on Kerbin. Use Sandbox, a clear launchpad, normal gravity, stock aerodynamics and 1× physics. The gaps are tight enough for changes to the buildings, the flight model or the starting attitude to matter.

[Download the demo ZIP](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-Overdrive-0.11.3.zip) · [Watch the uncut flight](https://raw.githubusercontent.com/TurtleBotDev/KSL/main/docs/media/overdrive.mp4) · [Download the MP4](https://github.com/TurtleBotDev/KSL/releases/download/v0.11.3/KSL-Overdrive.mp4) · [Read the autopilot](overdrive/main.ts)

The ZIP includes KSL, the craft and the TypeScript program. **Play overdrive ignites the engine after 0.6 seconds.** Use a sandbox save.

## Fly the lap

1. Extract the package into KSP 1.12.5. Use the included KSL 0.11.3 plugin to enable the camera. Back up any existing KSL folder before merging the update. KSL scripts are local files, so keep a copy of any edits.
2. In the VAB, load the stock craft **Tiny Drone - Overdrive**, then launch without changing its orientation. You can also copy the craft to the save's own Ships/VAB folder if stock craft are hidden.
3. With the drone still on the pad, select **overdrive** in KSL. Use the compact widget to see the clock and live telemetry. **Play** stages the engine automatically after 0.6 seconds. Leave the flight controls alone. The external view tracks your direction of travel through both flips. To use the camera manually, set `c.chaseCamera=false` in `main.ts` before starting.
4. Stop with F8. Revert to launch for another attempt.

This race copy carries 90 Liquid Fuel and 110 Oxidizer in each side tank. The small central tank still has 18 and 22. It uses the original engine, reaction wheel, probe core and geometry. The race controller is tuned to a launch mass of 9.41 t. Keep the resource amounts as supplied.

## Course

Accelerate southwest and backflip toward the tracking station. Thread the dishes, take the low R&D tunnel westbound, curl around the buildings, flip under the diagonal skybridge, hook back through the tunnel eastbound and sprint south of the VAB to the launchpad. No extra lap, runway leg, time warp or simulation speed change.

Measured gate centres, approximate for stock KSC

| Gate | Latitude | Longitude | Floor to ceiling |
| --- | ---: | ---: | ---: |
| Low R&D tunnel | -0.104952° | -74.637460° | 7.8 m |
| R&D skybridge | -0.112725° | -74.643655° | 15.3 m |

## Timed flight in KSP 1.12.5

**40.48 seconds** from ignition to touchdown. Top speed was **710 km/h**. All ten parts stayed attached, with a pad error of 2.08 m at touchdown and about 9% of starting propellant left. Both flips are performed while moving. The camera follows the ground track, with a small vertical adjustment for climbs and dives.

KSL measures from the staging command to the last physics tick before contact. Let the drone settle after touchdown. This is a single timed run. The course uses very small margins and slight variations in starting orientation and physics timing can cause collisions. The same ten parts and 9.41 t starting mass as the 47.46 s Afterburner lap are used here.

## Source

The [autopilot](overdrive/main.ts) contains the complete control loop and route. The route is a quintic spline using local east, north and altitude above sea level. Time on the spline is a guidance parameter. The opening sprint and the bridge and braking manoeuvres take over steering directly. To rebuild the embedded spline after editing [the waypoints](overdrive.py), run `python overdrive.py` with NumPy and SciPy installed. Python is unnecessary for flight.

The instrumented test game records telemetry and frames. Neither the test harness nor any external navigation mod is part of this package. KSL clearance estimates depend on the bounding boxes of the parts and the stock colliders. They do not measure the exact mesh-to-surface distance.
