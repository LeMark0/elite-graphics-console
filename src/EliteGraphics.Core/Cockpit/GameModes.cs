namespace EliteGraphics.Core.Cockpit;

/// <summary>The four lines of Elite's start file, in order.</summary>
public enum EliteSection { General, Ship, Srv, OnFoot }
/// <summary>Where Elite listens to an action. Always: everywhere. Unknown: an action this version does not know.</summary>
public enum GameMode { Always, Ship, Landing, FlightAssistOff, HeadLook, Menu, Map, FullSpectrumScan, SurfaceScan, MultiCrew, Srv, SrvTurret, OnFoot, OnFootWheel, Camera, Placement, Store, Unknown }
public enum Together { Yes, No, Unsure }

/// <summary>Whether one press can reach two actions. Learned from the presets Elite ships with: where several of them share an input between two modes, sharing it is normal.</summary>
public static class GameModes
{
    static readonly (GameMode Mode,EliteSection? Section,string Ids)[] lists=
    [
        (GameMode.Always,EliteSection.General,"GalnetAudio_Play_Pause GalnetAudio_SkipForward GalnetAudio_SkipBackward GalnetAudio_ClearQueue"),
        (GameMode.Always,EliteSection.Ship,"HMDReset MicrophoneMute Pause FriendsMenu"),
        (GameMode.Ship,EliteSection.General,"PhotoCameraToggle"),
        (GameMode.Ship,EliteSection.Ship,"""
            YawAxisRaw YawLeftButton YawRightButton YawToRollButton RollAxisRaw RollLeftButton RollRightButton PitchAxisRaw PitchUpButton PitchDownButton MouseReset LateralThrustRaw LeftThrustButton RightThrustButton VerticalThrustRaw
            UpThrustButton DownThrustButton AheadThrust ForwardThrustButton BackwardThrustButton UseAlternateFlightValuesToggle ThrottleAxis ToggleReverseThrottleInput ForwardKey BackwardKey SetSpeedMinus100 SetSpeedMinus75 SetSpeedMinus50
            SetSpeedMinus25 SetSpeedZero SetSpeed25 SetSpeed50 SetSpeed75 SetSpeed100 ToggleFlightAssist UseBoostJuice SelectTarget CycleNextTarget CyclePreviousTarget SelectHighestThreat CycleNextHostileTarget CyclePreviousHostileTarget
            TargetWingman0 TargetWingman1 TargetWingman2 SelectTargetsTarget WingNavLock TargetNextRouteSystem CycleNextSubsystem CyclePreviousSubsystem PrimaryFire SecondaryFire CycleFireGroupNext CycleFireGroupPrevious DeployHardpointToggle
            ToggleButtonUpInput DeployHeatSink ShipSpotLightToggle OrbitLinesToggle RadarRangeAxis RadarIncreaseRange RadarDecreaseRange IncreaseEnginesPower IncreaseWeaponsPower IncreaseSystemsPower ResetPowerDistribution ToggleCargoScoop
            EjectAllCargo LandingGearToggle UseShieldCell FireChaffLauncher HyperSuperCombination Supercruise Hyperspace DisableRotationCorrectToggle GalaxyMapOpen SystemMapOpen ShowPGScoreSummaryInput UIFocus HeadLookToggle FocusLeftPanel
            FocusRightPanel FocusRadarPanel FocusCommsPanel QuickCommsPanel WeaponColourToggle EngineColourToggle OrderRequestDock OrderDefensiveBehaviour OrderAggressiveBehaviour OrderFocusTarget OrderHoldFire OrderHoldPosition OrderFollow
            OpenOrders ChargeECM PlayerHUDModeToggle OpenCodexGoToDiscovery ExplorationFSSEnter BlockMouseDecay TriggerFieldNeutraliser NightVisionToggle TriggerColonisationModule
            """),
        (GameMode.Ship,null,"ToggleVanityCamera"),
        (GameMode.Landing,EliteSection.Ship,"""
            YawAxis_Landing YawLeftButton_Landing YawRightButton_Landing PitchAxis_Landing PitchUpButton_Landing PitchDownButton_Landing RollAxis_Landing RollLeftButton_Landing RollRightButton_Landing LateralThrust_Landing
            LeftThrustButton_Landing RightThrustButton_Landing VerticalThrust_Landing UpThrustButton_Landing DownThrustButton_Landing AheadThrust_Landing ForwardThrustButton_Landing BackwardThrustButton_Landing
            """),
        (GameMode.FlightAssistOff,EliteSection.Ship,"YawAxisAlternate RollAxisAlternate PitchAxisAlternate LateralThrustAlternate VerticalThrustAlternate"),
        (GameMode.HeadLook,EliteSection.Ship,"HeadLookReset HeadLookPitchUp HeadLookPitchDown HeadLookPitchAxisRaw HeadLookYawLeft HeadLookYawRight HeadLookYawAxis"),
        (GameMode.FullSpectrumScan,EliteSection.Ship,"""
            ExplorationFSSCameraPitch ExplorationFSSCameraYaw ExplorationFSSZoomIn ExplorationFSSZoomOut ExplorationFSSMiniZoomIn ExplorationFSSMiniZoomOut ExplorationFSSRadioTuningX_Raw ExplorationFSSDiscoveryScan ExplorationFSSQuit
            ExplorationFSSTarget ExplorationFSSShowHelp ExplorationFSSCameraPitchIncreaseButton ExplorationFSSCameraPitchDecreaseButton ExplorationFSSCameraYawIncreaseButton ExplorationFSSCameraYawDecreaseButton
            ExplorationFSSRadioTuningX_Increase ExplorationFSSRadioTuningX_Decrease ExplorationFSSRadioTuningAbsoluteX
            """),
        (GameMode.SurfaceScan,EliteSection.Ship,"""
            ExplorationSAAChangeScannedAreaViewToggle ExplorationSAAExitThirdPerson ExplorationSAANextGenus ExplorationSAAPreviousGenus SAAThirdPersonYawAxisRaw SAAThirdPersonYawLeftButton SAAThirdPersonYawRightButton
            SAAThirdPersonPitchAxisRaw SAAThirdPersonPitchUpButton SAAThirdPersonPitchDownButton SAAThirdPersonFovAxisRaw SAAThirdPersonFovOutButton SAAThirdPersonFovInButton
            """),
        (GameMode.MultiCrew,EliteSection.Ship,"""
            MultiCrewToggleMode MultiCrewThirdPersonYawAxisRaw MultiCrewThirdPersonYawLeftButton MultiCrewThirdPersonYawRightButton MultiCrewThirdPersonPitchAxisRaw MultiCrewThirdPersonPitchUpButton MultiCrewThirdPersonPitchDownButton
            MultiCrewThirdPersonFovAxisRaw MultiCrewThirdPersonFovOutButton MultiCrewThirdPersonFovInButton MultiCrewPrimaryFire MultiCrewSecondaryFire MultiCrewPrimaryUtilityFire MultiCrewSecondaryUtilityFire MultiCrewCockpitUICycleForward
            MultiCrewCockpitUICycleBackward
            """),
        (GameMode.Srv,EliteSection.General,"PhotoCameraToggle_Buggy"),
        (GameMode.Srv,EliteSection.Srv,"""
            ToggleDriveAssist SteeringAxis SteerLeftButton SteerRightButton BuggyRollAxisRaw BuggyRollLeftButton BuggyRollRightButton BuggyPitchAxis BuggyPitchUpButton BuggyPitchDownButton VerticalThrustersButton BuggyPrimaryFireButton
            BuggySecondaryFireButton AutoBreakBuggyButton HeadlightsBuggyButton ToggleBuggyTurretButton SelectTarget_Buggy DriveSpeedAxis BuggyToggleReverseThrottleInput IncreaseSpeedButtonMax DecreaseSpeedButtonMax IncreaseSpeedButtonPartial
            DecreaseSpeedButtonPartial IncreaseEnginesPower_Buggy IncreaseWeaponsPower_Buggy IncreaseSystemsPower_Buggy ResetPowerDistribution_Buggy ToggleCargoScoop_Buggy EjectAllCargo_Buggy UIFocus_Buggy FocusLeftPanel_Buggy
            FocusCommsPanel_Buggy QuickCommsPanel_Buggy FocusRadarPanel_Buggy FocusRightPanel_Buggy GalaxyMapOpen_Buggy SystemMapOpen_Buggy HeadLookToggle_Buggy RecallDismissShip BuggyCycleFireGroupNext BuggyCycleFireGroupPrevious
            OpenCodexGoToDiscovery_Buggy PlayerHUDModeToggle_Buggy
            """),
        (GameMode.Srv,null,"ToggleVanityCamera_Buggy"),
        (GameMode.SrvTurret,EliteSection.Srv,"BuggyTurretYawAxisRaw BuggyTurretYawLeftButton BuggyTurretYawRightButton BuggyTurretPitchAxisRaw BuggyTurretPitchUpButton BuggyTurretPitchDownButton"),
        (GameMode.OnFoot,EliteSection.General,"PhotoCameraToggle_Humanoid"),
        (GameMode.OnFoot,EliteSection.OnFoot,"""
            HumanoidForwardAxis HumanoidForwardButton HumanoidBackwardButton HumanoidStrafeAxis HumanoidStrafeLeftButton HumanoidStrafeRightButton HumanoidRotateAxis HumanoidPitchAxis HumanoidSprintButton HumanoidCrouchButton
            HumanoidJumpButton HumanoidPrimaryInteractButton HumanoidPrimaryFireButton HumanoidSelectPrimaryWeaponButton HumanoidSelectSecondaryWeaponButton HumanoidHideWeaponButton HumanoidZoomButton HumanoidReloadButton
            HumanoidToggleFlashlightButton HumanoidThrowGrenadeButton HumanoidMeleeButton HumanoidItemWheelButton HumanoidToggleShieldBoosterModuleButton HumanoidToggleJumpAssistModuleButton HumanoidToggleWeaponBoosterModuleButton
            HumanoidPulseScanButton QuickCommsPanel_Humanoid HumanoidOpenAccessPanelButton HumanoidConflictContextualUI HumanoidSecondaryInteractButton HumanoidToggleToolModeButton HumanoidToggleShieldsButton HumanoidSwitchToRechargeTool
            HumanoidSwitchToCompAnalyser HumanoidSwitchToSuitTool HumanoidConflictContextualUIButton HumanoidToggleMissionHelpPanelButton HumanoidWalkButton HumanoidSwitchWeapon HumanoidSelectNextGrenadeTypeButton HumanoidClearAuthorityLevel
            HumanoidHealthPack HumanoidBattery HumanoidSelectFragGrenade HumanoidSelectEMPGrenade HumanoidSelectShieldGrenade HumanoidSelectPreviousGrenadeTypeButton HumanoidToggleNightVisionButton HumanoidSelectNextWeaponButton
            HumanoidSelectPreviousWeaponButton HumanoidEmoteWheelButton HumanoidEmoteSlot1 HumanoidRotateLeftButton HumanoidRotateRightButton HumanoidPitchUpButton HumanoidPitchDownButton HumanoidSelectUtilityWeaponButton HumanoidPing
            GalaxyMapOpen_Humanoid SystemMapOpen_Humanoid FocusCommsPanel_Humanoid HumanoidEmoteSlot2 HumanoidEmoteSlot3 HumanoidEmoteSlot4 HumanoidEmoteSlot5 HumanoidEmoteSlot6 HumanoidEmoteSlot7 HumanoidEmoteSlot8
            HumanoidIncreaseSystemsPowerButton HumanoidIncreaseEnginesPowerButton HumanoidIncreaseWeaponsPowerButton HumanoidResetPowerDistributionButton HumanoidActivateSuitAbilityButton
            """),
        (GameMode.OnFootWheel,EliteSection.OnFoot,"HumanoidItemWheelButton_XAxis HumanoidItemWheelButton_XLeft HumanoidItemWheelButton_XRight HumanoidItemWheelButton_YAxis HumanoidItemWheelButton_YUp HumanoidItemWheelButton_YDown HumanoidUtilityWheelCycleMode"),
        (GameMode.Menu,EliteSection.General,"UI_Up UI_Down UI_Left UI_Right UI_Select UI_Back UI_Toggle CycleNextPanel CyclePreviousPanel CycleNextPage CyclePreviousPage"),
        (GameMode.Map,EliteSection.General,"""
            CamPitchAxis CamPitchUp CamPitchDown CamYawAxis CamYawLeft CamYawRight CamTranslateYAxis CamTranslateForward CamTranslateBackward CamTranslateXAxis CamTranslateLeft CamTranslateRight CamTranslateZAxis CamTranslateUp
            CamTranslateDown CamZoomAxis CamZoomIn CamZoomOut CamTranslateZHold GalaxyMapHome
            """),
        (GameMode.Camera,EliteSection.General,"""
            VanityCameraScrollLeft VanityCameraScrollRight VanityCameraOne VanityCameraTwo VanityCameraThree VanityCameraFour VanityCameraFive VanityCameraSix VanityCameraSeven VanityCameraEight VanityCameraNine ToggleFreeCam FreeCamToggleHUD
            FreeCamSpeedInc FreeCamSpeedDec FreeCamZoomIn FreeCamZoomOut MoveFreeCamY MoveFreeCamForward MoveFreeCamBackwards MoveFreeCamX MoveFreeCamRight MoveFreeCamLeft MoveFreeCamZ MoveFreeCamUp MoveFreeCamUpAxis MoveFreeCamDownAxis
            MoveFreeCamDown PitchCamera PitchCameraUp PitchCameraDown YawCamera YawCameraLeft YawCameraRight RollCamera RollCameraLeft RollCameraRight ToggleRotationLock FixCameraRelativeToggle FixCameraWorldToggle QuitCamera
            ToggleAdvanceMode FStopInc FStopDec FocusDistanceInc FocusDistanceDec VanityCameraTen ToggleReverseThrottleInputFreeCam
            """),
        (GameMode.Placement,EliteSection.General,"""
            PlaceSettlement ChangeConstructionOption RotateSettlement RotateSettlementLeft RotateSettlementRight ExitSettlementPlacementCamera MovePlacementCamY MovePlacementCamForward MovePlacementCamBackwards MovePlacementCamX
            MovePlacementCamRight MovePlacementCamLeft MovePlacementCamZ MovePlacementCamUp MovePlacementCamDown MovePlacementCamUpAxis MovePlacementCamDownAxis PitchPlacementCamera PitchPlacementCameraUp PitchPlacementCameraDown
            YawPlacementCamera YawPlacementCameraRight YawPlacementCameraLeft PlacementCamSpeedInc PlacementCamSpeedDec
            """),
        (GameMode.Store,EliteSection.General,"CommanderCreator_Undo CommanderCreator_Redo CommanderCreator_Rotation_MouseToggle CommanderCreator_Rotation StoreEnableRotation StorePitchCamera StoreYawCamera StoreCamZoomIn StoreCamZoomOut StoreToggle"),
    ];
    static readonly Dictionary<string,(GameMode Mode,EliteSection? Section)> known=lists.SelectMany(x=>x.Ids.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(id=>(id,x.Mode,x.Section))).ToDictionary(x=>x.id,x=>(x.Mode,x.Section));
    /// <summary>The section is null when nobody has shown which line of the start file gives this action.</summary>
    internal static (GameMode Mode,EliteSection? Section) Of(string actionId)=>known.TryGetValue(actionId,out var found)?found:(GameMode.Unknown,null);

    public static Together Live(GameMode a,GameMode b)
    {
        bool Both(GameMode x,GameMode y)=>a==x&&b==y||a==y&&b==x;
        bool Any(GameMode x)=>a==x||b==x;
        if(Any(GameMode.Always))return Together.Yes;
        // These hold several screens each, and stock presets share inputs between them.
        if(a==b)return a is GameMode.Camera or GameMode.MultiCrew or GameMode.Store or GameMode.Unknown?Together.Unsure:Together.Yes;
        if(Any(GameMode.Unknown)||Any(GameMode.Placement)||Both(GameMode.Landing,GameMode.FlightAssistOff)||Both(GameMode.Srv,GameMode.SrvTurret))return Together.Unsure;
        if(Both(GameMode.Ship,GameMode.Landing)||Both(GameMode.Ship,GameMode.FlightAssistOff))return Together.Yes;
        return Any(GameMode.HeadLook)&&(Any(GameMode.SurfaceScan)||Any(GameMode.Srv)||Any(GameMode.OnFoot)||Any(GameMode.OnFootWheel))?Together.Unsure:Together.No;
    }

    /// <summary>Pairs inside one mode that stock presets put on one input all the same. No: in the air and on the ground. Unsure: what is in hand or in reach decides, or both may act.</summary>
    static readonly Dictionary<(string,string),Together> pairs=new()
    {
        [("BuggyRollAxisRaw","SteeringAxis")]=Together.No,[("BuggyRollLeftButton","SteerLeftButton")]=Together.No,[("BuggyRollRightButton","SteerRightButton")]=Together.No,
        [("BuggySecondaryFireButton","SelectTarget_Buggy")]=Together.Unsure
    };
    static readonly HashSet<string> inReach=[.."HumanoidPrimaryInteractButton HumanoidSecondaryInteractButton HumanoidConflictContextualUIButton HumanoidToggleMissionHelpPanelButton HumanoidReloadButton HumanoidToggleToolModeButton".Split(' ')];
    static readonly HashSet<string> flightAxes=[.."YawAxisRaw RollAxisRaw PitchAxisRaw LateralThrustRaw VerticalThrustRaw".Split(' ')];

    /// <summary>The same for two actions. An override takes the place of its own base action, and of no other. Bound: an action has an input in the preset as a whole.</summary>
    internal static Together Live(MapAction a,MapAction b,Func<string,bool> bound)
    {
        if(pairs.TryGetValue(string.CompareOrdinal(a.Id,b.Id)<0?(a.Id,b.Id):(b.Id,a.Id),out var pair))return pair;
        if(inReach.Contains(a.Id)&&inReach.Contains(b.Id))return Together.Unsure;
        var (plain,over)=a.Mode==GameMode.Ship?(a,b):(b,a);
        if(plain.Mode!=GameMode.Ship||over.Mode is not(GameMode.Landing or GameMode.FlightAssistOff))return Live(a.Mode,b.Mode);
        var own=(plain.Id.EndsWith("Raw",StringComparison.Ordinal)?plain.Id[..^3]:plain.Id)+(over.Mode==GameMode.Landing?"_Landing":"Alternate");
        if(own==over.Id||bound(own))return Together.No;
        // Stock presets count on this without giving the base axis an alternate of its own, and fire with the landing thrusters' buttons.
        return over.Mode==GameMode.FlightAssistOff&&flightAxes.Contains(plain.Id)||over.Mode==GameMode.Landing&&plain.Id is "PrimaryFire" or "SecondaryFire"?Together.Unsure:Together.Yes;
    }
}
