import { autopilot, controls, terminal, time, ui, vessel, wait, warp } from "ksl";

// The east H on the fully upgraded stock VAB. Heights are metres above sea level.
const launch = { name: "Launchpad", lat: -0.09720777, lon: -74.5576754, deck: 72.47 };
const roof = { name: "VAB east", lat: -0.09678772, lon: -74.6174221, deck: 175.55 };
const cruise = roof.deck + 46;
const radians = Math.PI / 180;
const clamp = (v: number, lo: number, hi: number) => Math.max(lo, Math.min(hi, v));

function to(target: typeof launch) {
    const scale = (600000 + vessel.altitude) * radians;
    const x = ((target.lon - vessel.longitude + 540) % 360 - 180)
        * scale * Math.cos(vessel.latitude * radians);
    const y = (target.lat - vessel.latitude) * scale;
    return { x, y, distance: Math.hypot(x, y) };
}

export async function main() {
    if (!Number.isFinite(vessel.liquidFuel)) {
        terminal.print("grassHopper requires KSL 0.2.2 steering. Restart KSP after updating.");
        return;
    }
    if (!vessel.active || !vessel.landed || vessel.body !== "Kerbin" ||
        to(launch).distance > 12 || Math.abs(vessel.altitude - launch.deck) > 40) {
        terminal.print("Start on the stock KSC launchpad with the level 3 VAB.");
        return;
    }
    warp.cancel();
    let target = roof, phase = "Ready", landings = 0, stop = false;
    ui.label("To", () => target.name + " " + to(target).distance.toFixed(1) + " m");
    ui.label("Leg", () => (phase === "Landed" ? landings : landings + 1) + " / " + phase);
    ui.button("Stop at landing", () => { stop = true; });
    terminal.print("grassHopper / Launchpad to VAB east and back. Stop at landing ends the loop.");
    terminal.print("Launching in 3 s. Fires one stage if engines are off. F8 releases control.");
    for (let i = 3; i > 0; i--) {
        phase = "Launch " + i;
        await wait.seconds(1);
        if (stop || !vessel.active || !vessel.landed) return;
    }
    // Calibrate on the pad. The radar can switch from ground to roof mid-flight.
    const support = vessel.altitude - launch.deck;
    controls.sas = false;
    controls.gear = true;
    autopilot.holdHeading(0, 90);
    controls.throttle = 0;
    if (vessel.availableThrust <= 0) {
        vessel.stage();
        await wait.until(() => vessel.availableThrust > 0 || time.seconds > 5);
    }

    while (!stop && vessel.active) {
        if (!(vessel.availableThrust > 1.18 * vessel.mass * vessel.gravity)) {
            terminal.print("Need active throttleable engines and TWR above 1.18.");
            break;
        }
        const start = time.seconds;
        const fuel = vessel.liquidFuel, oxidizer = vessel.oxidizer;
        let airborne = false, descending = false;
        let aligned = 0;
        let east = 0, north = 0;
        terminal.print("Departing for", target.name);
        while (true) {
            if (!vessel.landed) airborne = true;
            if (airborne && vessel.landed) break;
            if (!airborne && time.seconds - start > 4) {
                terminal.print("No liftoff. Check clamps, engines and throttle.");
                controls.throttle = 0;
                return;
            }
            const thrust = vessel.availableThrust / vessel.mass;
            if (!(thrust > 0)) {
                controls.throttle = 0;
                terminal.print("Thrust lost. Pilot has control.");
                return;
            }
            const { x, y, distance } = to(target);
            const vx = vessel.eastSpeed, vy = vessel.northSpeed;
            const speed = Math.hypot(vx, vy);
            const bottom = vessel.altitude - support;
            const above = bottom - target.deck;
            // Stay above the roof until aligned. On departure clear the H before tipping.
            const transfer = airborne && bottom > (target === roof ? launch.deck : roof.deck) + 14;
            aligned = distance < 1.8 && speed < 0.65 ? aligned + time.delta : 0;
            if (aligned > 0.8 && bottom > roof.deck + 20) descending = true;
            if (descending && above > 8 && (distance > 4 || speed > 3)) descending = false;
            phase = descending ? "Landing" : transfer ? "Transfer" : "Climb";

            const vz = descending
                ? -clamp(Math.min(0.7 * (above - 1), Math.sqrt(6 * Math.max(0, above - 3))), 0.85, 19)
                : clamp(0.46 * (cruise - bottom), -10, 24);
            const vertical = clamp(vessel.gravity + 1.18 * (vz - vessel.verticalSpeed),
                0.35 * vessel.gravity, thrust);
            // Follow a braking-speed envelope and cancel velocity in both horizontal axes.
            const gain = Math.min(0.19, 31 / Math.max(1, distance),
                Math.sqrt(3.6 / Math.max(1, distance)));
            const ax = 0.42 * (gain * x - vx), ay = 0.42 * (gain * y - vy);
            // Rate-limit the tilt vector, including reversals. Abruptly switching
            // between opposite headings can send a long, gimballed rocket tumbling.
            const cap = descending ? clamp((above - 1.5) * 1.8, 0, 10) : transfer ? 19 : 0;
            const factor = Math.min(1 / Math.max(vertical, vessel.gravity),
                Math.tan(cap * radians) / Math.max(0.001, Math.hypot(ax, ay)));
            const dx = ax * factor - east, dy = ay * factor - north;
            const blend = Math.min(1, time.delta * 0.17 / Math.max(0.0001, Math.hypot(dx, dy)));
            east += blend * dx;
            north += blend * dy;
            const bearing = (Math.atan2(east, north) / radians + 360) % 360;
            const tilt = Math.min(Math.atan(Math.hypot(east, north)),
                Math.acos(Math.min(1, vertical / thrust)));
            autopilot.holdHeading(bearing, 90 - tilt / radians);
            controls.throttle = clamp(vertical / (thrust * Math.cos(tilt)), 0, 1);
            await wait.tick();
        }

        controls.throttle = 0;
        autopilot.holdHeading(0, 90);
        phase = "Landed";
        const error = to(target).distance;
        if (!descending || error > 7 || Math.abs(vessel.altitude - support - target.deck) > 5) {
            terminal.print("Unexpected landing. Stopped.");
            break;
        }
        landings++;
        terminal.print("Landed", landings, target.name, error.toFixed(2), "m from centre.");
        await wait.seconds(3);
        // Don't depart on a partial tank if the last crossing cost more
        // than we can afford. Infinite fuel and unused resources cost zero.
        if (vessel.liquidFuel < 1.15 * (fuel - vessel.liquidFuel) ||
            vessel.oxidizer < 1.15 * (oxidizer - vessel.oxidizer)) {
            terminal.print("Low fuel for another hop. Staying here.");
            break;
        }
        if (!vessel.landed || vessel.surfaceSpeed > 0.5) {
            terminal.print("Unstable touchdown. Stopped.");
            break;
        }
        target = target === roof ? launch : roof;
    }
    controls.throttle = 0;
    autopilot.disengage();
    terminal.print("Stopped after", landings, "landings.");
}
