using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using GTA;
using GTA.Native;

namespace PayNSprayOverhaul {
    internal sealed class Type3Experiment : IGarageTakeoverBackend, IGarageIdentityReader {
        private readonly GarageSite site;
        private string Id {get{return site.Id;}}
        private readonly ServiceSlot serviceSlot;
        private readonly ModSettings settings;
        private string notice;
        private DateTime noticeUntil;
        private readonly GarageLayoutReader reader;
        private readonly Player player;
        private readonly DebugLogger log;
        private readonly GarageTakeoverSession session;
        private readonly string journalPath;
        private readonly string processToken;
        private readonly Vector3 anchor;
        private readonly float[][] lightPoints;
        private Vector3? lastOutside;
        private DateTime nextTick,nextError;
        private DateTime nextPoliceNotice;
        private Vehicle testCar;
        private readonly bool automatic;
        private readonly bool serviceMode;
        private readonly int episode;
        private readonly int resprayPrice;
        private readonly PaintPalette palette;
        private readonly string folder;
        private ServiceSession visit;
        private readonly ResprayMist mist=new ResprayMist();
        private ServiceVisitBackend visitBackend;
        private readonly XInputReader controller=new XInputReader();
        private readonly ControllerEdges controllerEdges=new ControllerEdges();
        private readonly ControllerEdges keyboardEdges=new ControllerEdges();
        private int controllerIndex=-1;
        private readonly AutomaticGarageApproach approach=new AutomaticGarageApproach();
        public Type3Experiment(GarageLayoutReader reader,Player player,DebugLogger log,string folder,bool automatic,bool serviceMode,int resprayPrice,GarageSite site,ServiceSlot slot,PaintPalette data,ModSettings settings,int episode) {
            this.reader=reader;this.player=player;this.log=log;
            this.site=site;anchor=site.Anchor;serviceSlot=slot;
            lightPoints=GarageWorkLightLayout.Points(Id,site.Bounds,site.Bounds.X,site.Bounds.Y,site.Bounds.Floor+1.5f);
            this.settings=settings;
            this.episode=episode;
            this.automatic=automatic;
            this.serviceMode=serviceMode;this.folder=folder;
            this.resprayPrice=resprayPrice;
            palette=data;
            journalPath=Path.Combine(folder,site.Northwood?"GarageProbe.type3-lease":"GarageProbe."+Id+".type3-lease");
            using(var p=Process.GetCurrentProcess())processToken=p.Id+":"+p.StartTime.ToUniversalTime().Ticks;
            session=new GarageTakeoverSession(this);
            if(!File.Exists(journalPath)){
                // Older uninstall attempts may have deleted the journal but left
                // the verified stock shop saved as type3. Integrate migration into
                // the product; wait for an empty doorway before live restoration.
                RegisterLegacyGarage();
                return;
            }
            string[] saved=File.ReadAllText(journalPath).Trim().Split('|');
            if(saved.Length!=4 || saved[0]!="v1" || saved[1]!=Id || (saved[2]!="2" && !(serviceMode && saved[2]=="3"))) {Report("Unknown recovery journal; experiment blocked.");return;}
            var live=reader.Capture(Id);
            if(live==null || !live.Matches(site.Bounds) || !EpisodeActive){Report("Garage geometry/episode not verified; lease retained.");return;}
            if(live!=null && live.Type==2){if(serviceMode)Function.Call("SET_GARAGE_LEAVE_CAMERA_ALONE",Id,false);ClearJournal();}
            else if((saved[3]==processToken || serviceMode) && live!=null && live.Type==3){
                if(serviceMode && GarageSaveGuard.Prepare(log.Write))GarageSaveGuard.Protect(Id,live);
                session.Resume(serviceMode?2:Int32.Parse(saved[2],CultureInfo.InvariantCulture));
            }
            else Report("Unresolved journal from another process/type; no automatic overwrite.");
        }
        public GarageControlSnapshot ReadIdentity() {
            var live=reader.Capture(Id);
            return new GarageControlSnapshot {
                LayoutVerified=live!=null,TargetVerified=live!=null && live.Matches(site.Bounds) && EpisodeActive,
                Type=live==null ? -1 : live.Type
            };
        }
        public GarageControlSnapshot Read(){return ReadControl(true);}
        private GarageControlSnapshot ReadControl(bool checkOccupancy) {
            var live=reader.Capture(Id);
            Ped ped=player.Character;
            bool available=ped!=null && ped.Exists() && !ped.isDead,inside=false;
            if(checkOccupancy)foreach(Vehicle car in World.GetAllVehicles()) {
                if(car!=null && car.Exists() && car.Position.DistanceTo(anchor)<25f && Function.Call<bool>("IS_CAR_IN_GARAGE_AREA",Id,car)){inside=true;break;}
            }
            return new GarageControlSnapshot {
                LayoutVerified=live!=null,TargetVerified=live!=null && live.Matches(site.Bounds) && EpisodeActive,
                Type=live==null ? -1 : live.Type,State=live==null ? -1 : live.State,
                Mission=VehicleServicePolicy.MissionBlocked(serviceMode,player.isOnMission,testCar!=null && testCar.Exists() && testCar.isRequiredForMission),VehicleInside=inside,ServiceActive=MissionServiceSignal.NativeActive(),
                ScreenTransition=(Function.Call<bool>("IS_SCREEN_FADED_OUT") || Function.Call<bool>("IS_SCREEN_FADING")) && !(visitBackend!=null && visitBackend.OwnsFade),
                PlayerHasControl=available && (player.CanControlCharacter || (visitBackend!=null && visitBackend.OwnsControls)) && !Game.Paused
            };
        }
        public void ChangeType(int type) {
            var s=Read();
            if(type==3) {if(!GarageTakeoverPolicy.CanAcquire(s))throw new InvalidOperationException("Acquire boundary changed");}
            else if(type==2) {if(GarageTakeoverPolicy.Recovery(s,session.Owned,2)!=GarageRecoveryDecision.RestoreCapturedType)throw new InvalidOperationException("Unsafe restore boundary");}
            else throw new InvalidOperationException("Unsupported type");
            if(serviceMode && type==3 && (!GarageSaveGuard.Prepare(log.Write) || !GarageSaveGuard.Protect(Id,reader.Capture(Id))))throw new InvalidOperationException("Save protection unavailable; vanilla type retained");
            log.Write("TYPE3 CHANGE requested: "+Id+" "+s.Type+" -> "+type+"; state="+s.State);
            Function.Call("CHANGE_GARAGE_TYPE",Id,type);
            if(serviceMode && type==2 && reader.Capture(Id).Type==2){
                Function.Call("SET_GARAGE_LEAVE_CAMERA_ALONE",Id,GarageSaveGuard.OriginalCamera(Id));GarageSaveGuard.Clear(Id);
            }
        }
        private bool SafeDoor(GarageControlSnapshot s) {
            return session.Owned && s.LayoutVerified && s.TargetVerified && s.Type==3 && !s.Mission && !s.ScreenTransition && !s.ServiceActive && s.PlayerHasControl;
        }
        public void Open() {
            var s=ReadControl(false);if(!SafeDoor(s))throw new InvalidOperationException("Open refused without safe manual ownership");
            if(s.State!=0 && s.State!=2)return;
            log.Write("TYPE3 ["+Id+"] OPEN requested");Function.Call("OPEN_GARAGE",Id);
        }
        public void Close() {
            var s=ReadControl(false);if(!SafeDoor(s) || s.State!=1)throw new InvalidOperationException("Close refused without safe manual ownership");
            log.Write("TYPE3 ["+Id+"] CLOSE requested");Function.Call("CLOSE_GARAGE",Id);
        }
        public void Journal(int originalType) {
            if(originalType!=2 && !(serviceMode && originalType==3))throw new InvalidOperationException("Unsupported captured type");
            byte[] data=Encoding.ASCII.GetBytes("v1|"+Id+"|"+originalType+"|"+processToken);
            using(var f=new FileStream(journalPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length);f.Flush(true);}
            log.Write("TYPE3 ["+Id+"] original captured: type="+originalType+"; state=1; durable journal");
        }
        public void ClearJournal(){if(File.Exists(journalPath))File.Delete(journalPath);}
        public float[][] WorkLightPoints(Vector3 position){
            if(!GarageWorkLightLayout.InRange(Id,site.Bounds,position.X,position.Y,position.Z) || !EpisodeActive)return GarageWorkLightLayout.Empty;
            var live=reader.Capture(Id);
            return live!=null && live.Matches(site.Bounds)?lightPoints:GarageWorkLightLayout.Empty;
        }
        public void Report(string text){
            if(serviceMode && text.StartsWith("TYPE 3 READY"))text="PAY 'N' SPRAY ready. Drive in and stop.";
            else if(automatic && text.StartsWith("TYPE 3 READY"))text="AUTO TYPE 3 READY. Nearby re-entry stays protected; drive in and stop.";
            log.Write("TYPE3 ["+Id+"] "+text);if(settings.ShowDebugMessages)Game.DisplayText(text,6000);
        }
        private string CarState() {
            if(testCar==null || !testCar.Exists())return "vehicle unavailable";
            return "model="+testCar.Model+"; health="+testCar.Health+"; engine="+testCar.EngineHealth.ToString("F2",CultureInfo.InvariantCulture)+"; colors="+testCar.Color.Index+","+testCar.FeatureColor1.Index+","+testCar.SpecularColor.Index+","+testCar.FeatureColor2.Index+"; money="+player.Money;
        }
        public void Key(GTA.KeyEventArgs e) {
            if(serviceMode && visit!=null && visit.Active) {
                // Menu input is polled below, so SDK KeyDown/OS repeat cannot
                // dispatch a second color move or a repeated purchase.
                if(e.Key==Keys.Up || e.Key==Keys.Down || e.Key==Keys.Left || e.Key==Keys.Right || e.Key==Keys.Enter || e.Key==Keys.Back)return;
            }
            if(!e.Control || !e.Shift)return;
            if(e.Key!=Keys.F6 && e.Key!=Keys.F7 && e.Key!=Keys.F8 && e.Key!=Keys.F9)return;
            try {
                if(e.Key==Keys.F9){mist.Stop(log.Write);approach.BlockUntilAway();if(visit!=null && visit.Active)visit.Abort();session.Release();session.Tick(DateTime.UtcNow,false,serviceMode);return;}
                if(e.Key==Keys.F7){if(visit!=null && visit.Active)visit.RequestExit();else session.Open();return;}
                if(e.Key==Keys.F8){if(serviceMode){Report("Service mode: R Repair, Backspace Exit.");return;}if(session.Close(DateTime.UtcNow))approach.MarkDoorHandled();else Report("Close refused: no open owned manual garage.");return;}
                if(automatic){Report("Automatic mode: approach slowly from outside. F9 cancels.");return;}
                if(session.Owned){session.Release();return;}
                if(File.Exists(journalPath)){Report("Unresolved recovery journal; new experiment blocked.");return;}
                Ped ped=player.Character;
                if(ped==null || !ped.Exists() || ped.isDead || !ped.isInVehicle() || !PoliceAllowsService() || ped.Position.DistanceTo(anchor)>40f){Report("Approach as driver after losing police sight.");return;}
                Vehicle car=ped.CurrentVehicle;
                if(car==null || !car.Exists() || VehicleServicePolicy.MissionBlocked(serviceMode,player.isOnMission,car.isRequiredForMission) || car.GetPedOnSeat(VehicleSeat.Driver)!=ped){Report("Driver/eligible vehicle required.");return;}
                testCar=car;log.Write("TYPE3 before acquisition: "+CarState());session.Acquire(DateTime.UtcNow);
            } catch(Exception ex){session.Release();Report("Experiment error; recovery pending: "+ex.Message);}
        }
        public void Tick() {
            if(Game.Paused)return;
            if(mist.Active)mist.Tick(DateTime.UtcNow,KeepMist,log.Write);
            if((!session.Owned && !automatic) || DateTime.UtcNow<nextTick)return;
            nextTick=DateTime.UtcNow.AddMilliseconds(automatic ? 100 : 250);
            try {
                if(visit!=null) {
                    visitBackend.Effects.Tick();
                    var confirmation=visitBackend.PollWantedClear();
                    if(confirmation.HasValue && visit.Paint!=null && visit.Paint.CompleteWantedCheck(confirmation.Value==WantedClearStatus.Clear) && HasMenu)
                        visitBackend.Report(visit.Paint.Status);
                    bool visitWasActive=visit.Active;
                    var before=visit.State;
                    bool wasFadingIn=visit.PaintFadingIn;
                    visit.Tick(DateTime.UtcNow);
                    // Give the stock smoke time to develop as the picture returns.
                    if(!wasFadingIn && visit.PaintFadingIn && settings.EnableResprayParticles)
                        mist.Start(testCar,site.Bounds.Floor,visit.Paint.Selected.Colors[0],palette,DateTime.UtcNow,log.Write);
                    PlayServiceResult(before);
                    if(mist.Active && !KeepMist)mist.Stop(log.Write);
                    if(!visit.Active) {
                        if(visitBackend.OwnsFade || visitBackend.Effects.OwnsSound)visitBackend.Effects.Cancel();
                        try {if(visit.Paint!=null && visit.Paint.Active)visit.Paint.Cancel();}
                        finally {try {if(visitBackend.OwnsCamera)visitBackend.StopCamera();}
                        finally {if(visitBackend.OwnsControls)visitBackend.ReleaseControls();}
                        }
                        if(!HasSession)serviceSlot.Release(Id);
                    }
                    if(visitWasActive && visit.State==ServiceSessionState.Aborted)session.Release();
                }
                bool wasOwned=session.Owned;
                if(!(serviceMode && visit!=null && visit.Active && session.Releasing))session.Tick(DateTime.UtcNow,automatic,serviceMode);
                if(wasOwned && !session.Owned){GarageSaveGuard.Clear(Id);log.Write("TYPE3 after session: "+CarState());}
                if(automatic)AutomaticTick();
            } catch(Exception ex){
                if(mist.Active)mist.Stop(log.Write);
                if(visit!=null){try{visit.Abort();}catch(Exception cleanup){log.Write("SESSION cleanup pending: "+cleanup.Message);}}
                approach.BlockUntilAway();
                session.Release();
                if(DateTime.UtcNow>=nextError){nextError=DateTime.UtcNow.AddSeconds(5);log.Write("TYPE3 recovery deferred: "+ex.Message);}
            }
        }
        private void AutomaticTick() {
            // Loading another save in the same episode does not reconstruct this
            // object. Register an old saved type3 even if a vehicle is still inside.
            bool stock=RegisterLegacyGarage();
            Ped ped=player.Character;
            bool exists=ped!=null && ped.Exists();
            Vehicle car=exists && ped.isInVehicle() ? ped.CurrentVehicle : null;
            if(session.Owned && exists && visitBackend!=null && visitBackend.CameraRestorePending)
                visitBackend.UpdateExitCamera(car!=null && car.Exists()?car.Position:ped.Position);
            // No cross-tick cache. A same-episode load can bring back a saved type3 at any distance.
            if(stock && exists){
                float distance=ped.Position.DistanceTo(anchor);
                if(GarageLifetimePolicy.RemoteStock(stock,HasSession,distance,
                    car!=null && car.Exists()?car.Position.DistanceTo(anchor):distance)){
                    if(approach.Blocked)approach.Update(new AutomaticGarageInput{FarAway=true},DateTime.UtcNow);
                    return;
                }
            }
            bool eligible=exists && !ped.isDead && car!=null && car.Exists() && !VehicleServicePolicy.MissionBlocked(serviceMode,player.isOnMission,car.isRequiredForMission) &&
                car.GetPedOnSeat(VehicleSeat.Driver)==ped && EpisodeActive && PoliceAllowsService() &&
                (player.CanControlCharacter || (visitBackend!=null && visitBackend.OwnsControls)) && !Game.Paused;
            if(serviceMode && eligible && !ServiceVehicle(car))eligible=false;
            if(serviceMode && exists && player.WantedLevel>0 && !PoliceAllowsService() && ped.Position.DistanceTo(anchor)<25f && DateTime.UtcNow>=nextPoliceNotice) {
                nextPoliceNotice=DateTime.UtcNow.AddSeconds(6);notice="Lose police sight before using Pay 'N' Spray.";noticeUntil=DateTime.UtcNow.AddSeconds(5);log.Write(notice);
            }
            if(serviceMode && (visit==null || !visit.Active) && eligible)testCar=car;
            // Own an empty shop only in the near area; keep hysteresis for smooth re-entry.
            // The legacy narrow/slow corridor is only for the opt-in door experiment.
            // Acquire performs the initial full scan. ChangeType checks occupancy
            // again after journaling, immediately before changing the live type.
            bool triedNear=serviceMode && !session.Owned && exists &&
                GarageLifetimePolicy.Near(ped.Position.DistanceTo(anchor)) && !File.Exists(journalPath) &&
                GarageSaveGuard.Prepare(log.Write);
            if(triedNear && session.Acquire(DateTime.UtcNow,true))
                log.Write("REPLACEMENT pre-acquired safe empty "+Id+"; independent of approach speed/direction/vehicle");
            if(serviceMode && !stock && !session.Owned && !File.Exists(journalPath) &&
                exists && GarageSaveGuard.Prepare(log.Write) &&
                GarageTakeoverPolicy.CanAdoptReplacement(Read(),true,false,false)) {
                log.Write("REPLACEMENT ["+Id+"] adopting verified empty manual garage; no type change");
                GarageSaveGuard.Protect(Id,reader.Capture(Id));
                session.AdoptReplacement(DateTime.UtcNow,true,false);
                if(GarageLifetimePolicy.Away(ped.Position.DistanceTo(anchor)))session.Release();
            }
            if(session.Owned && car!=testCar)eligible=false;
            bool zone=false,inside=false,parked=false,safe=false,clearExit=false;
            if(eligible) {
                Vector3 p=car.Position;
                float dx=p.X-anchor.X,dy=p.Y-anchor.Y,dz=p.Z-anchor.Z;
                float speed=car.Speed;
                zone=AutomaticGarageApproach.InFrontApproach(dx,dy,dz,speed);
                inside=p.DistanceTo(anchor)<40f && Function.Call<bool>("IS_CAR_IN_GARAGE_AREA",Id,car);
                if(!inside && p.DistanceTo(anchor)<40f)lastOutside=p;
                clearExit=!inside && (site.Northwood?dy>=10f:site.Bounds.ClearOutside(p.X,p.Y));
                parked=AutomaticGarageApproach.ParkedNearCenter(dx,dy,dz,speed);
                if(!triedNear && !session.Owned && zone && !inside && !File.Exists(journalPath)) {
                    testCar=car;
                    safe=GarageTakeoverPolicy.CanAcquire(Read());
                }
            }
            bool wasBlocked=approach.Blocked;
            bool visitWasReady=approach.VisitReady;
            var action=approach.Update(new AutomaticGarageInput {
                DriverEligible=eligible,InApproachZone=zone,FarAway=exists && GarageLifetimePolicy.Away(ped.Position.DistanceTo(anchor)),
                AcquisitionSafe=safe,VehicleInside=inside,ParkedAtCenter=parked,OutsideClear=clearExit,
                Owned=session.Owned,Releasing=session.Releasing,JournalExists=File.Exists(journalPath)
            },DateTime.UtcNow);
            if(wasBlocked!=approach.Blocked)log.Write("AUTO new-lease latch blocked="+approach.Blocked+"; owned type 3 may serve multiple visits");
            if(!visitWasReady && approach.VisitReady && session.Owned)
                Report(serviceMode ? "PAY 'N' SPRAY ready." : "AUTO RE-ENTRY READY; type 3 retained nearby. Leave 55m to restore vanilla.");
            if(action==AutomaticGarageAction.Acquire) {
                log.Write("AUTO approach acquisition: "+CarState());
                session.Acquire(DateTime.UtcNow);
            } else if(action==AutomaticGarageAction.Release) {
                if(serviceMode){
                    if(visit!=null && visit.Active)visit.RequestExit();
                    if(!exists || ped.isDead || GarageLifetimePolicy.Away(ped.Position.DistanceTo(anchor)))session.Release();
                }
                else session.Release();
            }
            else if(action==AutomaticGarageAction.Close) {
                if(serviceMode){BeginServiceVisit();return;}
                log.Write("AUTO parked in garage for 750ms; requesting door demonstration");
                session.Close(DateTime.UtcNow);
            }
        }
        private bool RegisterLegacyGarage(){
            if(!serviceMode || session.Owned || File.Exists(journalPath) || !EpisodeActive)return false;
            var legacy=reader.Capture(Id);
            if(legacy!=null && legacy.Type==2 && legacy.Matches(site.Bounds))return true;
            if(legacy==null || legacy.Type!=3 || !legacy.Matches(site.Bounds) || !GarageSaveGuard.Prepare(log.Write) || !GarageSaveGuard.Protect(Id,legacy))return false;
            Journal(2);session.Resume(2);
            log.Write("LIFETIME legacy saved type3 registered for stock recovery: "+Id);
            return false;
        }
        private bool EpisodeActive {get{return EpisodePolicy.Same(episode,(int)Game.CurrentEpisode);}}
        private static bool ServiceVehicle(Vehicle car){return Function.Call<bool>("IS_THIS_MODEL_A_CAR",car.Model) || Function.Call<bool>("IS_THIS_MODEL_A_BIKE",car.Model);}
        private bool ServiceOwned(){var live=reader.Capture(Id);return session.Owned && EpisodeActive && live!=null && live.Matches(site.Bounds) && live.Type==3;}
        private bool PoliceAllowsService(){int level=player.WantedLevel;return WantedPolicy.CanUse(level,level>0 && Function.Call<bool>("PLAYER_HAS_GREYED_OUT_STARS",player));}
        private void BeginServiceVisit() {
            if(HasSession || testCar==null || !testCar.Exists() || !ServiceVehicle(testCar))return;
            if(!serviceSlot.TryEnter(Id))return;
            noticeUntil=DateTime.MinValue;
            try {
            visitBackend=new ServiceVisitBackend(testCar,player,log,ServiceOwned,()=>{var live=reader.Capture(Id);return live==null?-1:live.State;},Open,Close,folder,site,lastOutside ?? testCar.GetOffsetPosition(new Vector3(0,-10,0)),settings);
            var presets=PaintDataLoader.Find(palette,testCar.Model);
            log.Write("PAINT site="+Id+"; vehicle="+testCar.Model+"; factory presets="+presets.Count);
            int quote=visitBackend.RepairQuote();
            visit=new ServiceSession(visitBackend,new RepairService(visitBackend,quote,visitBackend.RepairQuote),quote,new ResprayService(visitBackend,presets,resprayPrice,palette,settings.CustomResprayPrice),new ServiceTransition(visitBackend.Effects,MissionServiceSignal.Get(log.Write)));
            visit.Begin(DateTime.UtcNow);
            }finally {if(!HasSession)serviceSlot.Release(Id);}
        }
        public bool HasSession {get{return (visit!=null && (visit.Active || (visit.Paint!=null && visit.Paint.Active))) || (visitBackend!=null && (visitBackend.OwnsControls || visitBackend.OwnsCamera || visitBackend.OwnsFade || visitBackend.Effects.OwnsSound));}}
        public float DistanceTo(Vector3 position){return position.DistanceTo(anchor);}
        public void Draw(WorkshopCanvas graphics) {
            if(visit!=null && visit.State==ServiceSessionState.Ready)ServiceMenu.Draw(graphics,visit,settings.ShowControlHints);
            if(visit!=null && visit.State==ServiceSessionState.PaintSelection)ResprayMenu.Draw(graphics,visit.Paint,palette,settings.ShowControlHints);
            if(!HasMenu && DateTime.UtcNow<noticeUntil)ShopStyle.DrawNotice(graphics,notice);
        }
        private bool KeepMist {get{return visit!=null && (visit.PaintFadingIn || (HasMenu && !visit.ServiceInterrupted));}}
        public bool HasMenu {get{return visit!=null && (visit.State==ServiceSessionState.Ready || visit.State==ServiceSessionState.PaintSelection);}}
        public bool HasOverlay {get{return HasMenu || DateTime.UtcNow<noticeUntil;}}
        public void PollController(bool drawingFailed) {
            if(!serviceMode || !HasMenu || Game.Paused || !InputFocus.HasFocus()){ResetMenuInput();return;}
            try {
                // Never accept a purchase when the native menu could not be drawn.
                if(drawingFailed){ResetMenuInput();visit.Abort();return;}
                DateTime now=DateTime.UtcNow;bool repeat=visit.State==ServiceSessionState.PaintSelection;
                MenuButtons keys=MenuButtons.None;
                if(Game.isKeyPressed(Keys.Up))keys|=MenuButtons.Up;
                if(Game.isKeyPressed(Keys.Down))keys|=MenuButtons.Down;
                if(Game.isKeyPressed(Keys.Left))keys|=MenuButtons.Left;
                if(Game.isKeyPressed(Keys.Right))keys|=MenuButtons.Right;
                if(Game.isKeyPressed(Keys.Enter))keys|=MenuButtons.Accept;
                if(Game.isKeyPressed(Keys.Back))keys|=MenuButtons.Back;
                MenuButtons buttons=keyboardEdges.Update(keys,now,repeat);
                int index;MenuButtons held;
                if(controller.Read(out index,out held)) {
                    if(index!=controllerIndex){controllerEdges.Reset();controllerIndex=index;}
                    buttons|=controllerEdges.Update(held,now,repeat);
                } else {controllerEdges.Reset();controllerIndex=-1;}
                var before=visit.State;
                DispatchMenu(buttons,now);
                if(visit.State!=before)ResetMenuInput();
            }catch(Exception ex){ResetMenuInput();log.Write("SESSION input error: "+ex);visit.Abort();}
        }
        private void ResetMenuInput(){keyboardEdges.Reset();controllerEdges.Reset();controllerIndex=-1;}
        private void PlayServiceResult(ServiceSessionState before) {
            if(before==ServiceSessionState.RepairProcessing && visit.State==ServiceSessionState.Ready)
                MenuSound.Play(settings,!visit.ServiceInterrupted && visit.RepairCompleted?MenuSound.Select:MenuSound.Error);
            else if(before==ServiceSessionState.PaintProcessing && visit.State==ServiceSessionState.PaintSelection)
            {
                bool revealed=visit.PaintRevealed(before);
                MenuSound.Play(settings,revealed?MenuSound.Select:MenuSound.Error);
            }
        }
        private void DispatchMenu(MenuButtons buttons,DateTime now) {
            if(buttons==MenuButtons.None)return;
            // B wins over A to prevent a simultaneous cancel/confirm from buying anything.
            if((buttons&MenuButtons.Back)!=0) {
                visit.Back();
                MenuSound.Play(settings,MenuSound.Back);
                return;
            }
            var before=visit.State;
            if((buttons&MenuButtons.Accept)!=0) {
                if(before==ServiceSessionState.Ready) {
                    visit.ActivateMenu(now);
                    if(visit.MenuIndex==3) {
                        MenuSound.Play(settings,MenuSound.Back);
                        return;
                    }
                } else {
                    visit.PurchasePaint();
                    if(visit.State==ServiceSessionState.PaintProcessing)mist.Stop(log.Write);
                }
                if(visit.State!=ServiceSessionState.RepairProcessing && visit.State!=ServiceSessionState.PaintProcessing)
                    MenuSound.Play(settings,visit.State!=before?MenuSound.Select:MenuSound.Error);
                return;
            }
            if(before==ServiceSessionState.Ready) {
                int previous=visit.MenuIndex;
                if((buttons&MenuButtons.Up)!=0)visit.MoveMenu(-1);
                else if((buttons&MenuButtons.Down)!=0)visit.MoveMenu(1);
                if(visit.MenuIndex!=previous)MenuSound.Play(settings,MenuSound.Move);
                return;
            }

            var paint=visit.Paint;
            int previousChannel=paint.Channel;
            int previousPreset=paint.Index;
            int previousColor=paint.IsCustom?paint.Selected.Colors[previousChannel]:0;
            if((buttons&MenuButtons.Up)!=0)paint.MoveChannel(-1);
            else if((buttons&MenuButtons.Down)!=0)paint.MoveChannel(1);
            else if((buttons&(MenuButtons.Left|MenuButtons.Right))==MenuButtons.Left)paint.Move(-1);
            else if((buttons&(MenuButtons.Left|MenuButtons.Right))==MenuButtons.Right)paint.Move(1);
            if(paint.Channel!=previousChannel || paint.Index!=previousPreset || (paint.IsCustom && paint.Selected.Colors[previousChannel]!=previousColor))
                MenuSound.Play(settings,MenuSound.Move);
        }
    }
}
