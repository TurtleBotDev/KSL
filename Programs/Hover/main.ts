import { autopilot, controls, terminal, time, ui, vessel, wait } from "ksl";

const altitude = 100; // Target height above terrain or water, in metres.

const clamp = (x: number, low: number, high: number) =>
    Math.max(low, Math.min(high, x));

export async function main() {
    if (!Number.isFinite(altitude) || altitude <= 0)
        throw Error("Set altitude to a positive number of metres.");

    if (vessel.landed) {
        if (altitude <= vessel.radarAltitude)
            throw Error("Set altitude above the rocket's current radar height.");
        let launch = false;
        terminal.print("Ready. Launch fires one stage. Use liquid engines with TWR > 1.");
        ui.label("Target", () => altitude + " m AGL");
        ui.button("Launch (one stage)", () => { launch = true; });
        await wait.until(() => launch || !vessel.landed || !vessel.active);
        if (!vessel.active) return;
        if (launch && vessel.landed) vessel.stage();
        ui.clear();
    }

    // Local vertical. Leave roll free and avoid competing with SAS.
    controls.sas = false;
    autopilot.holdHeading(0, 90);
    let cut = false;
    let trim = 0.5;
    ui.label("AGL", () => vessel.radarAltitude.toFixed(1) + " / " + altitude + " m");
    ui.label("V/S", () => vessel.verticalSpeed.toFixed(2) + " m/s  " +
        Math.round(100 * (controls.throttle ?? 0)) + "%");
    ui.button("Cut throttle", () => { cut = true; });
    terminal.print("Holding vertical. Target:", altitude, "m above terrain.");

    while (!cut) {
        // Slow the approach near the target. Limit descent more than ascent.
        const error = altitude - vessel.radarAltitude;
        const speed = clamp(0.45 * error, -3, 9);
        const speedError = speed - vessel.verticalSpeed;

        // Learn the throttle needed to support this rocket as its mass changes.
        // Stop integrating at saturation so a long climb cannot wind up the loop.
        const correction = 0.12 * speedError;
        const demand = trim + correction;
        if ((demand < 1 || speedError < 0) && (demand > 0 || speedError > 0))
            trim = clamp(trim + 0.045 * speedError * time.delta, 0, 1);
        controls.throttle = clamp(trim + correction, 0, 1);
        await wait.tick();
    }

    controls.throttle = 0;
    autopilot.disengage();
    terminal.print("Throttle cut. Pilot has control.");
}
