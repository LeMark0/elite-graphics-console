using System.Text.RegularExpressions;

namespace EliteGraphics.Core.Cockpit;

public enum ActionContext { Ship, General, Vehicle, OnFoot, Other }

/// <summary>A bit of Flags in Status.json, from Frontier's public Player Journal manual.</summary>
public sealed record ShipStateSource(int Flag,bool OnWhenSet,string OnWord,string OffWord)
{
    public bool IsOn(long flags)=>((flags>>Flag)&1)==1==OnWhenSet;
}

public sealed record GameAction
{
    public string Id{get;init;}="";
    public string Title{get;init;}="";
    public ActionContext Context{get;init;}=ActionContext.Other;
    public IReadOnlyList<string> Aliases{get;init=>field=ValueList<string>.Of(value);}=ValueList<string>.Of([]);
    /// <summary>Null when the game does not report this action. ToggleOn says nothing about it.</summary>
    public ShipStateSource? State{get;init;}
    public string? OnPhrase{get;init;}
    public string? OffPhrase{get;init;}
    public BindingSlot? Primary{get;init;}
    public BindingSlot? Secondary{get;init;}
    /// <summary>False: Elite wants the key held. Null: the preset has no such option for this action.</summary>
    public bool? ToggleOn{get;init;}
    public bool InBindings{get;init;}
    internal IEnumerable<BindingSlot> Slots=>new[]{Primary,Secondary}.OfType<BindingSlot>().Where(x=>!x.IsEmpty);
}

public static partial class ActionCatalogue
{
    sealed record Reported(ShipStateSource State,string On,string Off);
    static readonly Dictionary<string,Reported> reported=new()
    {
        ["LandingGearToggle"]=new(new(2,true,"Deployed","Retracted"),"lowers the landing gear","raises it"),
        ["ToggleFlightAssist"]=new(new(5,false,"On","Off"),"turns flight assist on","turns it off"),
        ["DeployHardpointToggle"]=new(new(6,true,"Deployed","Retracted"),"deploys the hardpoints","retracts them"),
        ["ShipSpotLightToggle"]=new(new(8,true,"On","Off"),"turns the ship lights on","turns them off"),
        ["ToggleCargoScoop"]=new(new(9,true,"Deployed","Retracted"),"deploys the cargo scoop","retracts it"),
        ["ToggleButtonUpInput"]=new(new(10,true,"On","Off"),"turns silent running on","turns it off"),
        ["PlayerHUDModeToggle"]=new(new(27,true,"Analysis","Combat"),"switches to analysis mode","switches to combat mode"),
        ["NightVisionToggle"]=new(new(28,true,"On","Off"),"turns night vision on","turns it off")
    };

    // ID | title | aliases
    const string ship="""
        LandingGearToggle|Landing gear|undercarriage, wheels, шасси
        ToggleCargoScoop|Cargo scoop|cargo hatch, collect, ковш, грузовой люк, сбор груза
        DeployHardpointToggle|Hardpoints|weapons out, guns, орудия, гнёзда, вооружение
        NightVisionToggle|Night vision|dark, ночное зрение, ночное видение
        ShipSpotLightToggle|Ship lights|headlights, spotlight, фары, свет, прожекторы
        ToggleFlightAssist|Flight assist|FA off, assist, помощь в полёте, ассистент полёта
        ToggleButtonUpInput|Silent running|stealth, heat vents, тихий ход, скрытность
        PlayerHUDModeToggle|Cockpit mode|analysis, combat, HUD, режим кабины, анализ, бой
        DeployHeatSink|Heat sink|heatsink, cool, теплоотвод, радиатор
        FireChaffLauncher|Chaff launcher|countermeasure, дипольные отражатели, помехи
        UseShieldCell|Shield cell|SCB, shield bank, щитонакопитель, батарея щита
        ChargeECM|Electronic countermeasure|ECM, РЭБ, противоракетная
        TriggerFieldNeutraliser|Field neutraliser|thargoid, нейтрализатор поля
        UseBoostJuice|Engine boost|afterburner, форсаж, ускорение
        HyperSuperCombination|Frame shift drive|FSD, jump, supercruise, прыжок, гиперпрыжок
        Hyperspace|Hyperspace jump|FSD, прыжок, гиперпространство
        Supercruise|Supercruise|FSD, суперкруиз
        SetSpeedZero|Zero throttle|stop, full stop, стоп, нулевая тяга
        SetSpeed25|25% throttle|quarter speed, тяга, скорость
        SetSpeed50|50% throttle|half speed, половина, тяга, скорость
        SetSpeed75|75% throttle|blue zone, синяя зона, тяга, скорость
        SetSpeed100|Full throttle|100%, full speed, полная тяга, скорость
        ToggleReverseThrottleInput|Reverse throttle|backwards, задний ход, реверс
        DisableRotationCorrectToggle|Rotational correction|station rotation, коррекция вращения
        OrbitLinesToggle|Orbit lines|orbits, planets, орбиты, линии орбит
        PrimaryFire|Primary fire|shoot, trigger, основной огонь, стрельба
        SecondaryFire|Secondary fire|shoot, trigger, вторичный огонь, стрельба
        CycleFireGroupNext|Next fire group|weapon group, следующая группа огня
        CycleFireGroupPrevious|Previous fire group|weapon group, предыдущая группа огня
        SelectTarget|Target ahead|lock target, захват цели, цель впереди
        CycleNextTarget|Next target|contacts, следующая цель
        CyclePreviousTarget|Previous target|contacts, предыдущая цель
        SelectHighestThreat|Highest threat|dangerous target, наибольшая угроза, опасная цель
        CycleNextHostileTarget|Next hostile target|enemy, следующий враг
        CyclePreviousHostileTarget|Previous hostile target|enemy, предыдущий враг
        CycleNextSubsystem|Next subsystem|module target, следующая подсистема
        CyclePreviousSubsystem|Previous subsystem|module target, предыдущая подсистема
        TargetNextRouteSystem|Next system in route|navigation, следующая система маршрута
        TargetWingman0|First team member|wingman, первый напарник, звено
        TargetWingman1|Second team member|wingman, второй напарник, звено
        TargetWingman2|Third team member|wingman, третий напарник, звено
        SelectTargetsTarget|Team member's target|assist wing, цель напарника
        WingNavLock|Team navigation lock|wing nav-lock, навигация звена
        IncreaseSystemsPower|Power to systems|pips, SYS, энергия, системы
        IncreaseEnginesPower|Power to engines|pips, ENG, энергия, двигатели
        IncreaseWeaponsPower|Power to weapons|pips, WEP, энергия, оружие
        ResetPowerDistribution|Balanced power|pips, reset, сброс энергии, баланс
        GalaxyMapOpen|Galaxy map|navigation, карта галактики
        SystemMapOpen|System map|navigation, карта системы
        FocusLeftPanel|Left panel|navigation, targets, external, левая панель, навигация
        FocusRightPanel|Right panel|systems, internal, modules, правая панель, системы
        FocusCommsPanel|Comms panel|chat, inbox, связь, чат
        FocusRadarPanel|Role panel|SRV, fighter, центральная панель, роль
        QuickCommsPanel|Quick comms|chat, быстрая связь, чат
        RadarIncreaseRange|Longer sensor range|radar zoom, радар, дальность
        RadarDecreaseRange|Shorter sensor range|radar zoom, радар, дальность
        ExplorationFSSEnter|Full spectrum scanner|FSS, discovery, сканер, исследование
        EjectAllCargo|All cargo jettison|dump, сброс груза
        RecallDismissShip|Ship recall|dismiss, вызов корабля
        """;

    /// <summary>Other ship actions. They live in the ship context, so their keys can clash, but keep humanised titles.</summary>
    static readonly HashSet<string> otherShip=[..("YawLeftButton YawRightButton YawToRollButton RollLeftButton RollRightButton PitchUpButton PitchDownButton LeftThrustButton RightThrustButton UpThrustButton DownThrustButton "+
        "ForwardThrustButton BackwardThrustButton UseAlternateFlightValuesToggle VerticalThrustersButton ForwardKey BackwardKey SetSpeedMinus25 SetSpeedMinus50 SetSpeedMinus75 SetSpeedMinus100 "+
        "EngineColourToggle WeaponColourToggle OpenOrders UIFocus TriggerColonisationModule OrderRequestDock OrderDefensiveBehaviour OrderAggressiveBehaviour OrderFocusTarget OrderHoldFire OrderHoldPosition OrderFollow").Split(' ')];

    static readonly Dictionary<string,GameAction> written=ship.Split('\n').Select(line=>line.Trim().Split('|')).ToDictionary(x=>x[0],x=>
    {
        var known=reported.GetValueOrDefault(x[0]);
        return new GameAction{Id=x[0],Title=x[1],Context=ActionContext.Ship,Aliases=x[2].Split(", "),State=known?.State,OnPhrase=known?.On,OffPhrase=known?.Off};
    });

    /// <summary>Common ship actions, for editing while Elite's own bindings cannot be read.</summary>
    public static IReadOnlyList<GameAction> Offline{get;}=ValueList<GameAction>.Of(written.Values);

    public static GameAction Describe(string id)=>written.TryGetValue(id,out var action)?action:new(){Id=id,Title=Humanise(id),Context=ContextOf(id)};

    static ActionContext ContextOf(string id)=>
        id.StartsWith("Humanoid",StringComparison.Ordinal)||id.EndsWith("_Humanoid",StringComparison.Ordinal)?ActionContext.OnFoot:
        id.Contains("Buggy",StringComparison.Ordinal)||id is "ToggleDriveAssist" or "SteerLeftButton" or "SteerRightButton"?ActionContext.Vehicle:
        otherShip.Contains(id)?ActionContext.Ship:
        General().IsMatch(id)?ActionContext.General:ActionContext.Other;

    [GeneratedRegex(@"\A(UI_|HeadLook|GalnetAudio_|Cycle(Next|Previous)(Panel|Page)\z|(Pause|FriendsMenu|MicrophoneMute|HMDReset|MouseReset|OpenCodexGoToDiscovery)\z)",RegexOptions.CultureInvariant)]
    private static partial Regex General();
    [GeneratedRegex(@"_+|(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?<=[A-Za-z])(?=[0-9])",RegexOptions.CultureInvariant)]
    private static partial Regex WordBreak();

    static string Humanise(string id)
    {
        var words=WordBreak().Split(id).Where(x=>x.Length>0).Select(x=>x.Length>1&&x.All(char.IsUpper)?x:x.ToLowerInvariant());
        var text=string.Join(" ",words);
        return text.Length==0?id:char.ToUpperInvariant(text[0])+text[1..];
    }

    /// <summary>Every typed word must appear in the title, an alias or the raw ID. Ship actions come first.</summary>
    public static IReadOnlyList<GameAction> Search(IEnumerable<GameAction> actions,string text)
    {
        static string Plain(string value)=>value.ToLowerInvariant().Replace('ё','е');
        var words=Plain(text).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        return actions.Where(action=>{var all=Plain(string.Join('\n',action.Aliases.Prepend(action.Id).Prepend(action.Title)));return words.All(x=>all.Contains(x,StringComparison.Ordinal));})
            .OrderBy(x=>x.Context).ThenBy(x=>x.Title,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Id,StringComparer.Ordinal).ToArray();
    }
}
