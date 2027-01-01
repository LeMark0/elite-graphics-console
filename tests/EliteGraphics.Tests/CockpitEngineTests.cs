using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    /// <summary>Drives the engine with a hand-set clock and prints each step as text.</summary>
    sealed class Bench(string control,Assignment assignment)
    {
        public readonly SwitchEngine Engine=new(Control(control),assignment,TimeSpan.FromSeconds(5));
        public double Seconds;
        DateTimeOffset Wall=>DateTimeOffset.UnixEpoch.AddSeconds(100+Seconds+Moved);
        /// <summary>How far someone set the time of day.</summary>
        public double Moved;
        Instant Now=>new(TimeSpan.FromSeconds(100+Seconds),Wall);
        public void WallMoved()=>Engine.WallMoved(Now);
        /// <summary>Reports carry the next second unless a test says otherwise.</summary>
        ShipReading Ship(bool? value,long sequence,HeldReason reason,double written=1,double? saved=null)=>new(value,sequence,value==null&&reason==HeldReason.None?HeldReason.Unknown:reason,Wall.AddSeconds(written),saved is {} at?Wall.AddSeconds(at):null);
        public string Saved(bool? ship,long sequence,double saved,double written)=>Text(Engine.Observe(Ship(ship,sequence,HeldReason.None,written,saved),Now));
        public void Sent()=>Engine.Sent(Now);
        static string Text(Step x){True(x.Reason!=HeldReason.None==(x.Kind==StepKind.Held),"reason belongs to Held");return x.Kind==StepKind.Held?x.Reason.ToString():x.Kind.ToString();}
        public string Move(bool? up,bool? ship=null,long sequence=0,bool allowed=true,HeldReason reason=HeldReason.None,double written=1)=>Text(Engine.Move(up==null?Position.Unknown:up.Value?Position.On:Position.Off,Ship(ship,sequence,reason,written),allowed,Now));
        public string Observe(bool? ship,long sequence,double written=1)=>Text(Engine.Observe(Ship(ship,sequence,HeldReason.None,written),Now));
    }

    static void Engine(Action<string,Action> test)
    {
        test("Cockpit: when needed, each direction asks once and equal positions align silently",()=>
        {
            foreach(var up in new[]{true,false})
            {
                var bench=new Bench("COWL",Joy(scoop));Is(bench.Move(!up,!up,1),"Baseline");
                Is(bench.Engine.Move(up?Position.On:Position.Off,new(!up,1,HeldReason.None,default),true,new(default,DateTimeOffset.UnixEpoch)),new Step(StepKind.Press,HeldReason.None,up));
                True(bench.Engine.Waiting);
            }
            foreach(var up in new[]{true,false}){var bench=new Bench("COWL",Joy(scoop));bench.Move(!up,up,1);Is(bench.Move(up,up,1),"Aligned");True(!bench.Engine.Waiting);Is(bench.Move(!up,up,1),"Press");}
        });
        test("Cockpit: baseline never sends in any mode, and repeats are no change",()=>
        {
            foreach(var mode in Enum.GetValues<PressMode>())foreach(var up in new[]{true,false}){var bench=new Bench("COWL",Joy(scoop,mode));Is(bench.Move(up,!up,1),"Baseline");Is(bench.Move(up,!up,2),"NoChange");}
        });
        test("Cockpit: unknown, stale, older and blocked edges are dropped, not queued",()=>
        {
            var bench=new Bench("COWL",Joy(scoop));bench.Move(false,false,5);
            Is(bench.Move(true,null,6),"Unknown");Is(bench.Move(true,false,7),"NoChange","fresh report later");Is(bench.Observe(false,8),"None");
            Is(bench.Move(false,true,9,reason:HeldReason.Stale),"Stale");Is(bench.Move(true,false,3),"Stale","an older report");
            Is(bench.Move(false,true,10,allowed:false),"Blocked");Is(bench.Move(false,true,11),"NoChange");True(!bench.Engine.Waiting);
            Is(bench.Move(true,false,12),"Press");
        });
        test("Cockpit: a press waits for a newer matching report and holds edges until then",()=>
        {
            var bench=new Bench("COWL",Joy(scoop));bench.Move(false,false,1);Is(bench.Move(true,false,1),"Press");
            Is(bench.Observe(true,1),"None","not newer");True(bench.Engine.Waiting);Is(bench.Observe(false,2),"None","newer but unchanged");Is(bench.Move(false,false,2),"Waiting");
            Is(bench.Observe(true,3),"None","answered, but the switch went back");True(!bench.Engine.Waiting);Is(bench.Move(true,true,3),"Aligned");Is(bench.Move(false,true,3),"Press");Is(bench.Observe(false,4),"Aligned");
        });
        test("Cockpit: a late confirmation in the same poll as the timeout still counts",()=>
        {
            var bench=new Bench("COWL",Joy(scoop));bench.Move(false,false,1);bench.Move(true,false,1);bench.Seconds=6;Is(bench.Observe(true,2),"Aligned");
        });
        test("Cockpit: timeout never retries, and the next edge needs a newer report",()=>
        {
            var bench=new Bench("COWL",Joy(scoop));bench.Move(false,false,1);Is(bench.Move(true,false,1),"Press");
            bench.Seconds=4.9;Is(bench.Observe(false,2),"None");bench.Seconds=5;Is(bench.Observe(false,2),"TimedOut");Is(bench.Observe(false,2),"None");True(!bench.Engine.Waiting);
            Is(bench.Move(false,false,2),"TimedOut");Is(bench.Move(true,false,2),"TimedOut");
            Is(bench.Observe(true,3),"Aligned","late confirmation");Is(bench.Move(false,true,3),"Press");
            bench.Seconds=11;Is(bench.Move(false,true,3),"TimedOut","found by a poll");Is(bench.Observe(true,4),"None");Is(bench.Move(true,true,4),"Aligned");Is(bench.Move(false,true,4),"Press","a new edge after a newer report");
            bench.Seconds=12;bench.Moved=-500;Is(bench.Observe(true,4),"None","the time of day does not count");bench.Seconds=16;Is(bench.Observe(true,4),"TimedOut");
        });
        test("Cockpit: only a report written after the second of the press answers it",()=>
        {
            var bench=new Bench("COWL",Joy(scoop)){Seconds=0.4};bench.Move(false,false,1);Is(bench.Move(true,false,1),"Press");
            bench.Seconds=2;Is(bench.Observe(true,2,-1.6),"None","read later, written in the same second");Is(bench.Observe(true,3,-2.5),"None","written before the press");True(bench.Engine.Waiting);Is(bench.Observe(true,4,-1),"Aligned","the next second");
            bench=new Bench("COWL",Joy(scoop)){Seconds=0.4};bench.Move(false,false,1);bench.Move(true,false,1);bench.Seconds=5.5;Is(bench.Observe(true,2,-5.1),"TimedOut");Is(bench.Move(false,true,3),"Press","a later report settles it");
        });
        test("Cockpit: a report saved after the press answers it, even in the same second",()=>
        {
            Bench Pressed(){var x=new Bench("COWL",Joy(scoop)){Seconds=0.4};x.Move(false,false,1);Is(x.Move(true,false,1),"Press");x.Seconds=0.45;x.Sent();x.Seconds=0.7;return x;}
            Is(Pressed().Saved(true,2,-0.1,-0.7),"Aligned","saved at 0.6, same second");
            Is(Pressed().Saved(true,2,-0.25,-0.7),"None","saved at the very moment of the press");Is(Pressed().Saved(true,2,-0.28,-0.7),"None","saved between the decision and the press");
            Is(Pressed().Saved(true,1,-0.1,-0.7),"None","the reading the press was decided on");Is(Pressed().Saved(false,2,-0.1,-0.7),"None","another state");
            var late=Pressed();late.Seconds=2;Is(late.Saved(true,9,-1.7,0),"None","an older file read late, whatever its number and its own time");Is(late.Saved(true,10,-0.1,-1),"Aligned");
            var future=Pressed();Is(future.Saved(true,2,0.1,-0.7),"None","a time still to come says nothing");future.Seconds=1.5;Is(future.Saved(true,3,0.1,-0.5),"Aligned","the whole-second rule instead");
            Is(Pressed().Observe(true,2,-0.7),"None","no save time: the whole-second rule");
            var slow=Pressed();slow.Seconds=5.42;Is(slow.Saved(false,2,-0.1,-0.1),"None","five seconds from the press, not from the decision");slow.Seconds=5.45;Is(slow.Saved(false,3,-0.01,-0.1),"TimedOut");Is(slow.Saved(true,4,-0.001,-0.1),"Aligned");
        });
        test("Cockpit: when the time of day is set, a waiting press stays without an answer and a later report starts over",()=>
        {
            foreach(var moved in new[]{-50.0,50})
            {
                var bench=new Bench("COWL",Joy(scoop));bench.Move(false,false,1);bench.Move(true,false,1);bench.Seconds=1;bench.Moved=moved;bench.WallMoved();True(!bench.Engine.Waiting);
                Is(bench.Saved(true,2,-0.1,-1),"None","saved on the old time");Is(bench.Move(false,false,2,written:-1),"Unknown");bench.Seconds=2;Is(bench.Saved(false,3,-0.1,-1),"Aligned");Is(bench.Move(true,false,3),"Press");
            }
        });
        test("Cockpit: reset makes the next position a baseline and distrusts reports from before a press",()=>
        {
            var bench=new Bench("COWL",Joy(scoop));bench.Move(false,false,1);bench.Engine.Reset();Is(bench.Engine.Last,Position.Unknown);Is(bench.Move(true,false,1),"Baseline");Is(bench.Move(false,true,1),"Press");
            bench.Engine.Reset();True(!bench.Engine.Waiting);Is(bench.Move(false,true,1),"Baseline");Is(bench.Move(true,true,1),"Stale");Is(bench.Move(false,false,2),"Aligned");Is(bench.Move(true,false,2),"Press");
        });
        test("Cockpit: every flip presses once per edge and needs no report",()=>
        {
            var bench=new Bench("COWL",Joy(heat,PressMode.EveryFlip));bench.Move(false);Is(bench.Move(true),"Press");Is(bench.Move(true),"NoChange");Is(bench.Move(false),"Press");Is(bench.Move(true,allowed:false),"Blocked");Is(bench.Move(true),"NoChange");True(!bench.Engine.Waiting);
        });
        test("Cockpit: a detent acts on entering only and cannot follow a state",()=>
        {
            var bench=new Bench("IGNITION.L",Joy(vision,PressMode.EveryFlip));bench.Move(true);Is(bench.Move(false),"None");Is(bench.Move(true),"Press");Is(bench.Move(null),"NoChange");Is(bench.Move(true),"NoChange","between detents");Is(bench.Move(false,allowed:false),"None");
            Throws<ArgumentException>(()=>new Bench("IGNITION.L",Joy(vision)));
        });
        test("Cockpit: hold follows the switch and lets go on a lost gate or unknown position",()=>
        {
            var bench=new Bench("COWL",Joy(scoop,PressMode.Hold));Is(bench.Move(true),"Baseline");True(!bench.Engine.Holding);Is(bench.Move(false),"None");Is(bench.Move(true),"Down");True(bench.Engine.Holding);Is(bench.Move(true),"NoChange");Is(bench.Move(false,allowed:false),"Up","release is always allowed");
            Is(bench.Move(true),"Down");Is(bench.Move(true,allowed:false),"Up","lost gate");Is(bench.Move(true),"NoChange","needs off and then on");Is(bench.Move(false),"None");Is(bench.Move(true),"Down");
            Is(bench.Move(null),"Up","unknown position");Is(bench.Move(true),"NoChange");bench.Move(false);Is(bench.Move(true,allowed:false),"Blocked");Is(bench.Move(true),"NoChange");
            bench.Move(false);bench.Move(true);bench.Engine.Reset();True(!bench.Engine.Holding);Is(bench.Move(true),"Baseline");
        });
        test("Cockpit: an unknown first position is not a baseline",()=>
        {
            var bench=new Bench("GEAR",Joy(gear));Is(bench.Move(null,false,1),"Unknown");Is(bench.Move(true,false,1),"Baseline");
        });
        test("Cockpit: lever down asks for gear down, and flight assist up asks for a clear flag",()=>
        {
            var state=ActionCatalogue.Describe(gear).State!;var bench=new Bench("GEAR",Joy(gear));bench.Move(false,state.IsOn(0),1);
            Is(bench.Move(true,state.IsOn(0),1),"Press","lever down, gear up");Is(bench.Observe(state.IsOn(1L<<2),2),"Aligned");Is(bench.Move(false,state.IsOn(1L<<2),2),"Press","lever up, gear down");
            state=ActionCatalogue.Describe(assist).State!;bench=new Bench("BAT",Joy(assist));bench.Move(false,state.IsOn(0),1);
            Is(bench.Move(true,state.IsOn(0),1),"Aligned","assist already on");Is(bench.Move(false,state.IsOn(0),1),"Press");Is(bench.Observe(state.IsOn(1L<<5),2),"Aligned");
        });
        test("Cockpit: practice shows both ways, a change on the ship, a lost report and no answer",()=>
        {
            foreach(var on in new[]{false,true})
            {
                var ship=new PracticeShip(Control("COWL"),Joy(scoop),on);Is(ship.Ship,on);Is(ship.Switch,on?Position.On:Position.Off);
                Is(ship.Flip().Kind,StepKind.Press);Is(ship.Ship,!on);True(!ship.Waiting&&!ship.SawBoth);Is(ship.Flip().Kind,StepKind.Press);Is(ship.Ship,on);True(ship.SawBoth);Is(ship.Presses,2);
                ship.ChangeOnShip();Is(ship.Flip().Kind,StepKind.Aligned);Is(ship.Presses,2);
                ship.LoseReport();True(ship.Ship==null);Is(ship.Flip().Reason,HeldReason.Unknown);ship.ReportAgain();Is(ship.Flip().Kind,StepKind.Aligned);Is(ship.Presses,2);
                ship.Answers=false;Is(ship.Flip().Kind,StepKind.Press);True(ship.Waiting);Is(ship.Flip().Reason,HeldReason.Waiting);Is(ship.Wait().Reason,HeldReason.TimedOut);Is(ship.Flip().Reason,HeldReason.TimedOut);
                ship.Answers=true;ship.ReportAgain();Is(ship.Flip().Kind,StepKind.Aligned);Is(ship.Presses,3);
            }
        });
        test("Cockpit: practice shows no ship state the game does not report, and holds while on",()=>
        {
            var ship=new PracticeShip(Control("COWL"),Joy(heat,PressMode.EveryFlip));ship.Flip();ship.Flip();True(ship.Ship==null&&ship.SawBoth);Is(ship.Presses,2);
            ship=new(Control("COWL"),Joy(scoop,PressMode.Hold),true);Is(ship.Ship,false);Is(ship.Flip().Kind,StepKind.None);Is(ship.Flip().Kind,StepKind.Down);Is(ship.Ship,true);Is(ship.Flip().Kind,StepKind.Up);Is(ship.Ship,false);Is(ship.Presses,1);
            True(typeof(PracticeShip).GetConstructors().Single().GetParameters().All(x=>x.ParameterType==typeof(PanelControl)||x.ParameterType==typeof(Assignment)||x.ParameterType==typeof(bool)),"no port, store or path");
        });
    }
}
