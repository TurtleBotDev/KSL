import { aero, vessel } from "ksl";

export const pad = { lat: -0.09720777, lon: -74.5576754 };
export const rad = Math.PI / 180;
export const scale = 600000 * rad;
export const wrap = (angle: number) => (angle + 540) % 360 - 180;
export const limit = (n: number, lo: number, hi: number) => Math.max(lo, Math.min(n, hi));
export function offset(lat: number, lon: number) {
    return { x: wrap(lon-pad.lon)*scale, y: (lat-pad.lat)*scale };
}

export function ballistic(east = vessel.eastSpeed, north = vessel.northSpeed, mass = vessel.mass) {
    const path=aero.coast({ initial: { eastSpeed:east, northSpeed:north, mass },
        targetAltitude:82, duration:930, step:1, angleOfAttack:180 });
    return { ...offset(path.latitude,path.longitude), seconds:path.seconds, reached:path.reached };
}

// Estimate where a retrograde braking burn started now would finish.
// The coast prediction is spherical. This short terminal arc is local.
export function stoppingPoint(throttle: number) {
    const pos=offset(vessel.latitude,vessel.longitude);
    let h=vessel.altitude, e=vessel.eastSpeed, n=vessel.northSpeed;
    let v=vessel.verticalSpeed, mass=vessel.mass;
    const dt=0.14;
    for(let i=0;i<360 && h>82;i++) {
        const speed=Math.hypot(e,n,v);
        if(speed<55) break;
        const air=aero.sample(h,speed,180);
        const thrust=vessel.availableThrust*throttle;
        const slowing=(thrust+air.drag)/mass/speed;
        pos.x+=e*dt;
        pos.y+=n*dt;
        h+=v*dt;
        e-=e*slowing*dt;
        n-=n*slowing*dt;
        v-=(v*slowing+vessel.gravity-e*e/600000)*dt;
        mass-=dt*thrust/(9.81*(315-20*air.pressure/101.325));
    }
    return { ...pos,h,e,n,v };
}
