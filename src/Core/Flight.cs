using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace KSL
{
    internal sealed class Frame
    {
        public double Altitude, Radar, Vertical, Speed, Apoapsis, Periapsis, TimeToAp, Mass, Delta, Sim, Real, Latitude, Longitude, Charge;
        public double Gravity, Available, Clearance, East, North, UT, Rate=1;
        public double TimeToPe, Period, OrbitEast, OrbitNorth, Transition, NextPe, NextAp;
        public string NextBody,State,Ephemeris,SampleSubject;
        public double SampleKg;
        public bool StoredSample;
        public readonly Dictionary<string,double> Bearings=new Dictionary<string,double>();
        public double LiquidFuel, Oxidizer;
        public double NoseEast, NoseNorth, NoseUp, Q, Density, Pressure, Mach, Sound, Drag, Lift, DragOffset, Heat;
        public double HeadingDeg, PitchDeg, BankDeg;
        public int Aboard,Seats,Rotors,Blades;
        public double RotorRPM, BladePitch, BladeAoA, PropThrust, Solar, SunHeight, Capacity;
        public string AeroTable, TankData, Computers, Packets, Servos;
        public bool Armed;
        public double Pumped;
        public bool Active, Landed, PhysicsWarp, AutoWarp;
        public string Body;
        public string Name;
        public readonly Dictionary<string, double> Extra = new Dictionary<string,double>();
        static string N(double x) => double.IsInfinity(x) || double.IsNaN(x) ? "NaN" : x.ToString("R",CultureInfo.InvariantCulture);
        public string Serialize()
        {
            var b = new StringBuilder("{name:").Append(Engine.Quote(Name ?? ""));
            b.Append(",active:").Append(Active ? "true" : "false").Append(",landed:").Append(Landed ? "true" : "false");
            b.Append(",altitude:").Append(N(Altitude)).Append(",radarAltitude:").Append(N(Radar));
            b.Append(",verticalSpeed:").Append(N(Vertical)).Append(",surfaceSpeed:").Append(N(Speed));
            b.Append(",body:").Append(Engine.Quote(Body ?? "")).Append(",gravity:").Append(N(Gravity));
            b.Append(",availableThrust:").Append(N(Available)).Append(",clearance:").Append(N(Clearance));
            b.Append(",eastSpeed:").Append(N(East)).Append(",northSpeed:").Append(N(North));
            b.Append(",mass:").Append(N(Mass)).Append(",charge:").Append(N(Charge));
            b.Append(",sample:{kg:").Append(N(SampleKg)).Append(",subject:").Append(Engine.Quote(SampleSubject??""))
                .Append(",stored:").Append(StoredSample?"true":"false").Append('}');
            b.Append(",nose:{east:").Append(N(NoseEast)).Append(",north:").Append(N(NoseNorth)).Append(",up:").Append(N(NoseUp)).Append("}");
            b.Append(",attitude:{heading:").Append(N(HeadingDeg)).Append(",pitch:").Append(N(PitchDeg)).Append(",bank:").Append(N(BankDeg)).Append("}");
            b.Append(",crew:{aboard:").Append(Aboard).Append(",capacity:").Append(Seats).Append("}");
            b.Append(",power:{solar:").Append(N(Solar)).Append(",capacity:").Append(N(Capacity)).Append(",sunElevation:").Append(N(SunHeight)).Append("}");
            b.Append(",propeller:{rotors:").Append(Rotors).Append(",blades:").Append(Blades).Append(",rpm:").Append(N(RotorRPM))
                .Append(",pitch:").Append(N(BladePitch)).Append(",angleOfAttack:").Append(N(BladeAoA)).Append(",thrust:").Append(N(PropThrust)).Append("}");
            b.Append(",heat:").Append(N(Heat));
            b.Append(",aero:{dynamicPressure:").Append(N(Q)).Append(",airDensity:").Append(N(Density));
            b.Append(",pressure:").Append(N(Pressure)).Append(",mach:").Append(N(Mach)).Append(",speedOfSound:").Append(N(Sound));
            b.Append(",dragOffset:").Append(N(DragOffset));
            b.Append(",drag:").Append(N(Drag)).Append(",lift:").Append(N(Lift)).Append("}");
            if(Packets!=null)b.Append(",packets:").Append(Packets);
            if(Servos!=null)b.Append(",servos:").Append(Servos);
            if(Computers!=null)b.Append(",computers:").Append(Computers);
            b.Append(",armed:").Append(Armed?"true":"false");
            if(TankData!=null) b.Append(",tankData:").Append(TankData);
            b.Append(",pumped:").Append(N(Pumped));
            if(AeroTable!=null) b.Append(",aeroTable:").Append(AeroTable);
            b.Append(",liquidFuel:").Append(N(LiquidFuel)).Append(",oxidizer:").Append(N(Oxidizer));
            b.Append(",latitude:").Append(N(Latitude)).Append(",longitude:").Append(N(Longitude));
            b.Append(",orbit:{apoapsis:").Append(N(Apoapsis)).Append(",periapsis:").Append(N(Periapsis));
            b.Append(",timeToApoapsis:").Append(N(TimeToAp)).Append(",timeToPeriapsis:").Append(N(TimeToPe));
            b.Append(",period:").Append(N(Period)).Append(",eastSpeed:").Append(N(OrbitEast)).Append(",northSpeed:").Append(N(OrbitNorth));
            if(State!=null)b.Append(",state:").Append(State);
            if(Ephemeris!=null)b.Append(",system:").Append(Ephemeris);
            b.Append(",phase:{");
            foreach(var kv in Bearings)b.Append(Engine.Quote(kv.Key)).Append(':').Append(N(kv.Value)).Append(',');
            b.Append("},next:");
            if(NextBody==null)b.Append("undefined");
            else b.Append("{body:").Append(Engine.Quote(NextBody)).Append(",seconds:").Append(N(Transition))
                .Append(",periapsis:").Append(N(NextPe)).Append(",apoapsis:").Append(N(NextAp)).Append('}');
            b.Append("},time:{seconds:").Append(N(Sim));
            b.Append(",universal:").Append(N(UT)).Append(",rate:").Append(N(Rate));
            b.Append(",physics:").Append(PhysicsWarp?"true":"false").Append(",autoWarp:").Append(AutoWarp?"true":"false");
            b.Append(",realSeconds:").Append(N(Real)).Append(",delta:").Append(N(Delta)).Append("},extra:{");
            foreach (var kv in Extra) b.Append(Engine.Quote(kv.Key)).Append(':').Append(N(kv.Value)).Append(',');
            return b.Append("}}").ToString();
        }
    }

    internal sealed class Instrument
    {
        public readonly bool IsButton, IsSection;
        public readonly string Title, Reading, Tone, Value;
        public Instrument(string kind, string data)
        {
            IsButton=kind=="button";
            IsSection=kind=="section";
            if(kind=="metric")
            {
                var fields=data.Split(new[]{'\t'},3);
                if(fields.Length!=3) throw new FormatException("Invalid instrument");
                Tone=fields[0]; Title=fields[1]; Reading=fields[2];
                Value=Title+"   "+Reading;
            }
            else Value=data;
        }
    }

    internal sealed class Output
    {
        internal readonly List<ushort> Listeners=new List<ushort>();
        internal readonly Dictionary<ushort,string> Sends=new Dictionary<ushort,string>();
        internal readonly Dictionary<uint,float[]> ServoMoves=new Dictionary<uint,float[]>();
        static ushort Port(string value)
        {
            if(!ushort.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var port)||port==0)
                throw new Exception("Invalid port");
            return port;
        }
        public bool Done, Stage, DecouplePort, Input, SampleAero, ReadTanks, ChaseCamera;
        public uint SourceTank, TargetTank;
        public string Propellant, ArmProgram;
        public uint ArmId;
        public bool ArmFocus;
        public double Units;
        public double? WarpTo;
        public float? Rate, RangeKm;
        public float? PropRPM, BladePitch, MotorLimit;
        public float? Throttle, Pitch, Yaw, Roll, Heading, Elevation;
        public readonly List<Instrument> Widgets = new List<Instrument>();
        public readonly Dictionary<string,bool> Groups = new Dictionary<string,bool>();
        public readonly List<string> Lines = new List<string>();

        static float Number(string s, float min = -1, float max = 1)
        {
            float value = float.Parse(s, CultureInfo.InvariantCulture);
            if (!(value >= min && value <= max)) throw new Exception("Invalid control value");
            return value;
        }

        public Output(string data)
        {
            foreach (string line in data.Split('\n'))
            {
                int pos = line.IndexOf(' ');
                if (pos < 1) continue;
                string key = line.Substring(0,pos), value = Uri.UnescapeDataString(line.Substring(pos+1));
                switch (key)
                {
                    case "done": Done = true; break;
                    case "sampleAero": SampleAero = true; break;
                    case "readTanks": ReadTanks=true;break;
                    case "listen":
                        if(Listeners.Count>=8)throw new Exception("Too many receive ports");
                        Listeners.Add(Port(value));break;
                    case "send":
                        int tab=value.IndexOf('\t');
                        if(tab<=0 || tab+1==value.Length || value.Length-tab-1>512 || Sends.Count>=8)throw new Exception("Invalid radio message");
                        Sends.Add(Port(value.Substring(0,tab)),value.Substring(tab+1));break;
                    case "servo":
                        var move=value.Split(',');
                        if(move.Length!=3 || !uint.TryParse(move[0],out var part) || part==0 || ServoMoves.Count>=16)
                            throw new Exception("Invalid servo command");
                        ServoMoves.Add(part,new[]{Number(move[1],-180,180),Number(move[2],0,180)});break;
                    case "arm":
                        var arm=value.Split('\t');
                        if(ArmProgram!=null || arm.Length!=3 || !uint.TryParse(arm[0],out ArmId) || ArmId==0 ||
                           (arm[1]!="0" && arm[1]!="1") || string.IsNullOrWhiteSpace(arm[2]))
                            throw new Exception("Invalid computer handoff");
                        ArmFocus=arm[1]=="1"; ArmProgram=arm[2];
                        break;
                    case "pump":
                        var args=value.Split(',');
                        if(Propellant!=null || args.Length!=4 ||
                           !uint.TryParse(args[0],out SourceTank) || !uint.TryParse(args[1],out TargetTank) ||
                           SourceTank==TargetTank || SourceTank==0 || TargetTank==0 ||
                           (args[2]!="LiquidFuel" && args[2]!="Oxidizer") ||
                           !double.TryParse(args[3],NumberStyles.Float,CultureInfo.InvariantCulture,out Units) ||
                           !(Units>0) || double.IsInfinity(Units)) throw new Exception("Invalid fuel transfer");
                        Propellant=args[2];
                        break;
                    case "rate": Rate=Number(value,1,float.MaxValue); break;
                    case "warpTo": WarpTo=double.Parse(value,CultureInfo.InvariantCulture); break;
                    case "range": RangeKm=Number(value,0,250); break;
                    case "custom01": case "custom02": case "custom03": case "custom04": case "custom05":
                    case "custom06": case "custom07": case "custom08": case "custom09": case "custom10":
                        Groups[key]=bool.Parse(value);break;
                    case "decouplePort": DecouplePort=true; break;
                    case "stage": Stage = true; break;
                    case "chaseCamera": ChaseCamera = bool.Parse(value); break;
                    case "input": Input = true; break;
                    case "log": Lines.Add(value); break;
                    case "button": case "label": case "section": case "metric":
                        Widgets.Add(new Instrument(key,value)); break;
                    case "propRPM": PropRPM = Number(value,0,460); break;
                    case "bladePitch": BladePitch = Number(value,-60,60); break;
                    case "motorLimit": MotorLimit = Number(value,0,100); break;
                    case "throttle": Throttle = Number(value,0); break;
                    case "pitch": Pitch = Number(value); break;
                    case "yaw": Yaw = Number(value); break;
                    case "roll": Roll = Number(value); break;
                    case "heading": Heading = Number(value,0,360); break;
                    case "elevation": Elevation = Number(value,-90,90); break;
                    case "sas": case "rcs": case "brakes": case "gear": Groups[key] = bool.Parse(value); break;
                }
            }
        }
    }

    internal sealed class Flight : IDisposable
    {
        readonly Engine vm = new Engine();
        public Flight(string code)
        {
            try
            {
                vm.Eval(Engine.Resource("aero.js"),1000);
                vm.Eval(Engine.Resource("flight.js"),1000);
                vm.Eval(code,1000);
            }
            catch { vm.Dispose(); throw; }
        }
        public Output Step(Frame frame, int click = -1, string input = null)
        {
            vm.Eval("advance("+frame.Serialize()+","+click+","+(input==null ? "null" : Engine.Quote(input))+")");
            return new Output(vm.Eval("collect()"));
        }
        public void Dispose() => vm.Dispose();
    }
}
