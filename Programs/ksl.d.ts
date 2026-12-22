declare const console: {
    log(...args: unknown[]): void;
    warn(...args: unknown[]): void;
    error(...args: unknown[]): void;
};

declare module "ksl" {
    export interface OrbitState {
        /** Inertial position (m) and velocity (m/s) about the parent. Z points north. */
        r: readonly [number,number,number];
        v: readonly [number,number,number];
    }
    interface Atmosphere {
        /** kg/m³, kPa, m/s, Mach and kPa respectively. */
        airDensity: number;
        pressure: number;
        speedOfSound: number;
        mach: number;
        dynamicPressure: number;
        /** Forces in kN. Predicted lift is signed in the pitch plane. */
        drag: number;
        lift: number;
    }
    export interface Tank {
        readonly id: number;
        readonly name: string;
        /** Axial position in metres from the current centre of mass, positive toward the nose. */
        readonly position: number;
        readonly liquidFuel?: Readonly<{amount:number; capacity:number; enabled:boolean}>;
        readonly oxidizer?: Readonly<{amount:number; capacity:number; enabled:boolean}>;
    }
    export const fuel: {
        /** Ideal m/s from connected stock LF/Ox at 0.9:1.1, using the supplied Isp in seconds. Single stage. */
        deltaV(ispSeconds: number): number;
        /** Snapshot from the next physics tick. Units are KSP resource units. */
        read(): Promise<readonly Tank[]>;
        /** Moves up to the requested units once. Resolves to the actual amount moved, zero when blocked. */
        transfer(from: number, to: number, resource: "LiquidFuel"|"Oxidizer", units: number): Promise<number>;
    };
    export const aero: {
        /** Resample stock drag cubes after changing staging, gear or configuration. */
        prepare(): Promise<void>;
        /** True when wings are present. Predictions model body forces only. */
        readonly hasWings: boolean | undefined;
        /** Metres ASL, m/s, degrees from nose first (0) to tail first (180). */
        sample(altitude: number, speed: number, angleOfAttack: number): Atmosphere & { dragArea: number };
        /** Unpowered fixed-incidence forecast in seconds. Up to 1500 midpoint steps. */
        coast(options?: { angleOfAttack?: number; liftDirection?: "up"|"down"; targetAltitude?: number; duration?: number; step?: number;
            initial?: Partial<{ altitude: number; latitude: number; longitude: number; eastSpeed: number;
                northSpeed: number; verticalSpeed: number; mass: number }> }): {
            seconds: number; altitude: number; latitude: number; longitude: number;
            eastSpeed: number; northSpeed: number; verticalSpeed: number; reached: boolean;
        };
    };
    export const radio: {
        /** Local in-game broadcast on port 1..65535, up to 512 JSON characters. */
        broadcast(port:number, data:unknown):void;
        /** Subscribes on first call. Latest sample from another loaded vessel, available from next tick. Age in seconds, default .25, max 2. */
        read<T=unknown>(port:number, maxAge?:number):{from:number;age:number;data:T}|undefined;
    };
    export const robotics: {
        /** Breaking Ground rotators and hinges. Angles in degrees, rates in degrees/s. Axial and lateral positions in metres from CoM, positive toward nose and right. */
        servos():Readonly<{id:number;kind:'rotation'|'hinge';axial:number;lateral:number;position:number;target:number;min:number;max:number;speed:number;minSpeed:number;maxSpeed:number;locked:boolean}>[];
        rotate(id:number,degrees:number,speed?:number):void;
    };
    export const computers: {
        /** Physical terminals on this vessel. Axial distance from CoM in metres, positive towards the nose. */
        list(): {id:number; position:number; altitude:number; latitude:number; longitude:number; rightEast:number; rightNorth:number}[];
        /** Prepare a loaded program on one terminal. Keep the caller running until the vessels separate.
         * Optional focus follows the detached vessel if the original craft is still selected. */
        arm(id:number, program:string, options?:{focus?:boolean}): Promise<void>;
        readonly armed:boolean;
    };
    export const vessel: Readonly<{
        name: string;
        /** Unit pointing vector relative to local east, north and up. */
        nose: Readonly<{east: number; north: number; up: number}>;
        /** Degrees in the surface frame. Heading clockwise from north, pitch up,
         * bank right wing down. Heading and bank are singular at vertical pitch. */
        attitude: Readonly<{heading:number; pitch:number; bank:number}>;
        /** Kerbals aboard, including passengers, and the combined seat capacity of this vessel. */
        crew: Readonly<{aboard:number; capacity:number}>;
        aero: Readonly<Atmosphere & {angleOfAttack?: number; /** Drag-weighted axial position relative to CoM, in metres. Zero in vacuum. */ dragOffset:number}>;
        /** Highest fraction of any part’s skin or internal temperature limit. */
        heat: number;
        body: string;
        /** Sealed mass, KSP subject ID and presence of the matching science record. */
        sample: Readonly<{kg:number;subject:string;stored:boolean}>;
        /** Local gravity in m/s², and estimated available thrust in kN from active throttleable engines. */
        gravity: number;
        availableThrust: number;
        /** Estimated ground clearance below the lowest part collider, metres. */
        clearance: number;
        eastSpeed: number;
        northSpeed: number;
        active: boolean;
        landed: boolean;
        /** Metres above sea level. */
        altitude: number;
        /** Height in metres over terrain or water. */
        radarAltitude: number;
        /** Metres per second, positive up. */
        verticalSpeed: number;
        surfaceSpeed: number;
        /** Tonnes. */
        mass: number;
        /** Panel output in EC/s, EC capacity and sun elevation in degrees. */
        power: Readonly<{solar:number;capacity:number;sunElevation:number}>;
        /** Mean magnitudes across stock electric propellers. Axial force in kN is signed. */
        propeller: Readonly<{rotors:number;blades:number;rpm:number;pitch:number;angleOfAttack:number;thrust:number}>;
        /** Available ElectricCharge in EC. */
        charge: number;
        /** Connected stock resources in KSP units. */
        liquidFuel: number;
        oxidizer: number;
        latitude: number;
        longitude: number;
        orbit: Readonly<{
            apoapsis: number; periapsis: number; timeToApoapsis: number;
            timeToPeriapsis: number; period: number;
            /** Inertial horizontal components in the local frame, m/s. */
            eastSpeed: number; northSpeed: number;
            /** Equatorial longitude differences in degrees east, keyed by parent or moon name. */
            phase: Readonly<Record<string,number|undefined>>;
            state: OrbitState;
            /** Initial osculating states at UT zero. The central star has no parent. */
            system: Readonly<Record<string,{mu:number;radius:number;parent?:string;soi?:number;epoch?:OrbitState}>>;
            /** KSP's next sphere-of-influence crossing, when available. Apsides in metres ASL. */
            next?: Readonly<{body:string; seconds:number; periapsis:number; apoapsis:number}>;
        }>;
        /** Activates the next stage. Only available on the active craft. */
        stage(): void;
        /** Release the sole pair of pre-attached docking ports on the active vessel. */
        decouplePort(): void;
        /** Increase this vessel's in-flight physics radius in km (0–250). Zero or program stop restores the prior settings. */
        physicsRange(km: number): void;
    }>;
    /** Set any axis to undefined to relinquish it. */
    export const controls: {
        /** Coordinated electric rotor speed limit (0..460 rpm), deployed blade pitch (-60..60 degrees), torque limit (0..100%). */
        propeller(rpm:number, degrees:number, torquePercent?:number):void;
        /** 0 through 1. */
        throttle?: number;
        /** -1 through 1. Direct pitch or yaw cancels holdHeading. */
        pitch?: number;
        yaw?: number;
        roll?: number;
        sas?: boolean;
        rcs?: boolean;
        gear?: boolean;
        brakes?: boolean;
        /** Follow surface travel in external view. Set false to release the camera. */
        chaseCamera?: boolean;
        /** Command a numbered KSP action group (1–10) on this vessel, including during background flight. */
        actionGroup(number: number, on: boolean): void;
    };
    export const autopilot: {
        /** Heading clockwise from north, pitch above horizon, both in degrees. Leaves roll free. */
        holdHeading(heading: number, pitch: number): void;
        disengage(): void;
    };
    export const time: Readonly<{universal: number; tick: number; seconds: number; realSeconds: number; delta: number}>;
    /** Active craft only. Rates are multipliers supported by KSP in the current mode. */
    export const warp: {
        readonly rate: number;
        readonly physics: boolean;
        readonly automatic: boolean;
        setRate(multiplier: number): void;
        cancel(): void;
        /** Resume at next physics update. False if stopped short. */
        to(universalTime: number): Promise<boolean>;
        forSeconds(seconds: number): Promise<boolean>;
    };
    export const wait: {
        tick(): Promise<void>;
        seconds(duration: number): Promise<void>;
        realSeconds(duration: number): Promise<void>;
        until(predicate: () => boolean): Promise<void>;
    };
    export const terminal: {
        print(...args: unknown[]): void;
        input(prompt?: string): Promise<string>;
    };
    export type MetricTone = "normal" | "accent" | "info" | "warning" | "danger";
    export const ui: {
        /** Compact group header in the flight widget and editor instruments. */
        section(title: string): void;
        /** Two-column instrument. The script supplies the units and optional tone. */
        metric(title: string, value: () => unknown, tone?: MetricTone | (() => MetricTone)): void;
        label(title: string, value?: () => unknown): void;
        button(title: string, clicked: () => void): void;
        clear(): void;
    };
    /** Named numeric telemetry provided by other KSP plugins. */
    export const extra: Readonly<Record<string, number | undefined>>;
}
