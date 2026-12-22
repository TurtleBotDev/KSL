import { autopilot, controls, terminal, time, ui, vessel, wait, warp } from "ksl";

// Stock KSC launchpad centre measured at the spawn point. Engage airborne.
// No staging. Aim during the coast, then make one continuous landing burn.
function padOffset() {
    const metres = (600_000 + vessel.altitude) * Math.PI / 180;
    return {
        east: ((vessel.longitude + 74.5576754 + 540) % 360 - 180)
            * metres * Math.cos(vessel.latitude * Math.PI / 180),
        north: (vessel.latitude + 0.09720777) * metres
    };
}

export async function main() {
    if (!Number.isFinite(vessel.clearance)) {
        terminal.print("hoverslam needs KSL 0.2 or later.");
        return;
    }
    const start = padOffset();
    if (!vessel.active || vessel.landed || vessel.body !== "Kerbin" ||
        Math.hypot(start.east, start.north) > 5000) {
        terminal.print("Start in flight on the active craft within 5 km of KSC.");
        return;
    }
    if (!(vessel.availableThrust > vessel.mass * vessel.gravity)) {
        terminal.print("Activate throttleable engines with TWR above 1 first.");
        return;
    }

    warp.cancel();
    controls.sas = false;
    let burning = false, distance = 0, ignition = 0;
    ui.label("Pad", () => distance.toFixed(1) + " m");
    ui.label("V/S", () => vessel.verticalSpeed.toFixed(1) + " m/s");
    ui.label("Burn", () => burning ? Math.round((controls.throttle ?? 0)*100) + "%" :
        "at " + Math.round(ignition) + " m");
    terminal.print("Hoverslam armed. F8 releases control at the current throttle.");

    while (!vessel.landed) {
        const { east, north } = padOffset();
        distance = Math.hypot(east, north);
        const g = vessel.gravity;
        const thrust = vessel.availableThrust / vessel.mass;
        const height = vessel.clearance;
        const down = -vessel.verticalSpeed;
        const vx = vessel.eastSpeed, vy = vessel.northSpeed;
        if (height < 250) controls.gear = true;

        // Leave thrust in reserve for steering, engine response and physics ticks.
        const net = Math.max(0.1, (thrust - g) * 0.78);
        const delay = 0.13 + 2 * time.delta;
        ignition = Math.max(0, down + g*delay) ** 2 / (2*net)
            + Math.max(0, down)*delay + 1.5;

        // Predict sideways miss at the end of an unpowered coast. Start the
        // burn earlier when correcting drift needs more time than braking alone.
        const burnSpeed = Math.sqrt((down*down + 2*g*height) * net / (net+g));
        const coast = Math.max(0, (burnSpeed - down) / g);
        const burnTime = Math.max(1, burnSpeed / net);
        const miss = Math.hypot(east + vx*(coast + burnTime/2), north + vy*(coast + burnTime/2));
        const drift = Math.hypot(vx, vy);
        const steerEarly = miss > 0.52*burnTime*burnTime || drift > 2.2*burnTime;
        if (!burning && down >= 0 && (height <= ignition || steerEarly || thrust <= g)) {
            burning = true;
            terminal.print("Landing burn at", height.toFixed(1), "m clearance.");
        }

        // Continuously recompute the remaining burn. Aim at a slow, nonzero
        // touchdown speed instead of holding an altitude above the pad.
        const away = Math.max(0, (east*vx + north*vy) / Math.max(distance, 1));
        const alignTime = away/3 + 2*Math.sqrt((distance + away*away/6)/3);
        // A sideways correction can start at apogee, where a braking-only
        // controller would support the rocket indefinitely at near-zero speed.
        const descent = Math.min(22, Math.sqrt(1.6*height), height / (alignTime + 1));
        const t = Math.max(3.8, burning ? 1.45*height / (Math.max(descent, down)+1) : burnTime);
        const lead = burning ? 0 : coast;
        const ax = -6*(east + vx*lead)/(t*t) - 4*vx/t;
        const ay = -6*(north + vy*lead)/(t*t) - 4*vy/t;
        const heading = (Math.atan2(ax, ay)*180/Math.PI+360)%360;
        const room = Math.max(0.25, height - 0.55 - Math.max(0,down)*0.055);
        const decel = (down*down - 1)/(2*room);
        // If we're still moving away, budget for cancelling that motion AND
        // flying back. Spend more of the same continuous burn braking early.
        const remaining = 2*room / Math.max(1, down + 1);
        const reserve = Math.min(1, Math.max(0, (alignTime + 1 - remaining) / 3));
        const brake = decel * (1 + (height > 6 ? 0.65 * reserve : 0));
        const vertical = height < 1.8 ? g + 2.5*(down-1) :
            height > 8 && down < descent ? Math.max(g*0.55, g + (down - descent)) : g + brake;
        const maxTilt = Math.min(22, Math.max(0,(height-3)*1.6),
            Math.acos(Math.min(1,Math.max(0,vertical)/Math.max(0.1,thrust))) * 180/Math.PI);
        const tilt = Math.min(maxTilt, Math.atan2(Math.hypot(ax,ay),Math.max(1,vertical))*180/Math.PI);
        autopilot.holdHeading(heading, 90-tilt);
        controls.throttle = !burning ? 0 : thrust <= g ? 1 :
            Math.max(0,Math.min(1, vertical / (thrust*Math.cos(tilt*Math.PI/180))));
        await wait.tick();
    }
    controls.throttle = 0;
    autopilot.disengage();
    terminal.print("Contact. Throttle cut. Pad error:", distance.toFixed(1), "m");
}
