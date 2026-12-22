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
