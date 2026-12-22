import { autopilot, controls, terminal, vessel, wait, ui } from "ksl";

// Kerbin demo. Use a controllable single-stage liquid rocket on the pad.
// Pressing Play starts the countdown and activates ONE stage.
export async function main() {
    if (!vessel.active || !vessel.landed) {
        terminal.print("Select a rocket on the launch pad.");
        return;
    }

    const target = 80_000;
    let abort = false;
    ui.label("Altitude", () => Math.round(vessel.altitude) + " m");
    ui.label("Apoapsis", () => Math.round(vessel.orbit.apoapsis) + " m");
    ui.button("Cut throttle", () => { abort = true; });

    terminal.print("assent  /  One stage • target Ap 80 km");
    for (let i = 3; i > 0; i--) {
        terminal.print("Ignition in " + i);
        await wait.seconds(1);
        if (abort || !vessel.active || !vessel.landed) return;
    }

    controls.sas = false;
    controls.throttle = 1;
    autopilot.holdHeading(90, 90);
    vessel.stage();
    terminal.print("Liftoff");
    await wait.tick();

    while (!abort && vessel.orbit.apoapsis < target) {
        // Turn east, lowering pitch gradually with height above terrain.
        const turn = Math.max(0, Math.min(1, (vessel.radarAltitude - 1000) / 39000));
        autopilot.holdHeading(90, 90 - turn * 75);
        await wait.tick();
    }

    controls.throttle = 0;
    autopilot.disengage();
    terminal.print(abort ? "Cutoff requested" : "Coasting. Circularize manually.");
}
