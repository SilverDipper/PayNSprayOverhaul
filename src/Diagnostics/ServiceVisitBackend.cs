using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using GTA;
using GTA.Native;

namespace PayNSprayOverhaul {
    internal sealed class ServiceVisitBackend : IServiceSessionBackend,IRepairBackend,IResprayBackend {
        private readonly Vehicle car;
        private readonly Model model;
        private readonly bool motorcycle;
        private readonly Player player;
        private readonly DebugLogger logger;
        private readonly Func<bool> ownership;
        private readonly Action open,close;
        private readonly Func<int> doorState;
        private readonly string controlsPath;
        private readonly string paintPath;
        private readonly GarageSite site;
        private readonly ModSettings settings;
        private readonly VehicleSurfaceReader surfaceReader=new VehicleSurfaceReader();
        private bool damageWarning,freeWarning,freeLogged,previousFree;
        public bool FreeRespray {get{try{bool value=MissionRespraySettings.Free;if(!freeLogged || value!=previousFree){freeLogged=true;previousFree=value;try{Log("FREE native setting validated; enabled="+value);}catch{}}return value;}catch(Exception e){if(!freeWarning){freeWarning=true;try{Log("FREE setting unavailable; using displayed normal prices: "+e.Message);}catch{}}return false;}}}
        public void ConsumeFreeRespray(){MissionRespraySettings.Consume();}
        private T ReadDamage<T>(Func<T> read,T unknown){try{return read();}catch(Exception e){if(!damageWarning){damageWarning=true;try{Log("DAMAGE optional reading unavailable; not classified as damage: "+e.Message);}catch{}}return unknown;}}
        private float ReadDeformation(){float value=ReadDamage(BodyDeformation,Single.NaN);if(!DamageAssessment.Finite(value) && !damageWarning){damageWarning=true;try{Log("DAMAGE deformation unknown; not classified as damage");}catch{}}return value;}
        private bool KnownMechanicalDamage(){return DamageAssessment.KnownDamage(ReadDamage(()=> (float)car.Health,Single.NaN),ReadDamage(()=>car.EngineHealth,Single.NaN),motorcycle?1000f:ReadDamage(()=>car.PetrolTankHealth,Single.NaN),ReadDamage(Tyres,-1),ReadDamage(Doors,-1),ReadDeformation());}
        private bool surfaceWasKnown,surfaceWarning,surfaceValidated;
        private SurfaceSnapshot Surface() {
            var state=surfaceReader.Capture(car);surfaceWasKnown|=state.Known;
            if(!state.Known && !surfaceWarning){surfaceWarning=true;Log("SURFACE unavailable; no guessed cosmetic damage: "+state.Error);}
            if(state.Known && !surfaceValidated){surfaceValidated=true;Log("SURFACE validated; "+surfaceReader.ValidationInfo);}
            return state;
        }
        public readonly ServiceEffects Effects;
        public bool OwnsFade {get{return Effects!=null && Effects.OwnsFade;}}
        private DateTime? wantedCheckDeadline;
        private readonly GarageCamera camera;
        public bool OwnsCamera {get{return camera.Owned;}}
        public bool OwnsControls {get;private set;}
        public ServiceVisitBackend(Vehicle car,Player player,DebugLogger logger,Func<bool> ownership,Func<int> doorState,Action open,Action close,string folder,GarageSite site,Vector3 entryOutside,ModSettings settings) {
            this.site=site;
            this.settings=settings;
            this.car=car;model=car.Model;this.player=player;this.logger=logger;this.ownership=ownership;this.open=open;this.close=close;
            motorcycle=Function.Call<bool>("IS_THIS_MODEL_A_BIKE",model);
            controlsPath=Path.Combine(folder,"PayNSpray.service-controls");
            paintPath=Path.Combine(folder,"PayNSpray.service-paint");
            this.doorState=doorState;
            camera=new GarageCamera(car,folder,Log,site,entryOutside);
            Effects=new ServiceEffects(car,()=>Safe,folder,settings,Log);
        }
        private static string ProcessToken(){using(var p=Process.GetCurrentProcess())return p.Id+":"+p.StartTime.ToUniversalTime().Ticks;}
        public static void RecoverControls(Player player,string folder,DebugLogger log) {
            try {GarageCamera.Recover(folder,log.Write);RecoverPaint(player,folder,log);}
            finally {RecoverOwnedControls(player,folder,log);}
        }
        private static void RecoverOwnedControls(Player player,string folder,DebugLogger log) {
            string path=Path.Combine(folder,"PayNSpray.service-controls");
            if(!File.Exists(path))return;
            string[] record=File.ReadAllText(path).Trim().Split('|');
            if(record.Length!=3 || record[0]!="v1" || record[2]!="true")throw new InvalidOperationException("Unknown service control journal; service mode blocked");
            if(record[1]==ProcessToken()) {player.CanControlCharacter=true;log.Write("SESSION restored owned controls after same-process reload");}
            else log.Write("SESSION stale control journal from prior process; no player-control write");
            File.Delete(path);
        }
        public bool Safe {
            get {
                Ped p=player.Character;
                return ownership() && car!=null && car.Exists() && car.Model.Equals(model) &&
                    p!=null && p.Exists() && !p.isDead && p.isInVehicle(car) && car.GetPedOnSeat(VehicleSeat.Driver)==p &&
                    !VehicleServicePolicy.MissionBlocked(true,player.isOnMission,car.isRequiredForMission) && WantedPolicy.CanUse(player.WantedLevel,GreyStars) && !Game.Paused &&
                    !Function.Call<bool>("IS_PLAYER_BEING_ARRESTED") && (OwnsFade || (!Function.Call<bool>("IS_SCREEN_FADED_OUT") &&
                    !Function.Call<bool>("IS_SCREEN_FADING"))) && !MissionServiceSignal.NativeActive() &&
                    (OwnsControls || player.CanControlCharacter) && !OtherVehicleInside();
            }
        }
        private bool OtherVehicleInside() {
            Vector3 center=site.Anchor;
            foreach(Vehicle other in World.GetAllVehicles())
                if(other!=null && other.Exists() && other!=car && other.Position.DistanceTo(center)<25f &&
                    Function.Call<bool>("IS_CAR_IN_GARAGE_AREA",site.Id,other))return true;
            return false;
        }
        bool IRepairBackend.Safe {get{return Safe && OwnsControls && Inside && DoorState==0;}}
        bool IResprayBackend.Safe {get{return ((IRepairBackend)this).Safe;}}
        public bool TargetExists {get{return car!=null && car.Exists() && car.Model.Equals(model);}}
        public bool NeedsService {get{return !Healthy || SurfaceCondition.NeedsService(car.Dirtyness,Surface(),settings.RepairDirtThreshold);}}
        private float BodyDeformation() {
            if(motorcycle)return 0f; // Automobile deformation/door data is not a bike damage contract.
            Vector3 min=new Vector3(),max=new Vector3();model.GetDimensions(ref min,ref max);
            float largest=0;
            for(int x=0;x<3;x++)for(int y=0;y<5;y++)for(int z=0;z<2;z++) {
                using(var value=new Pointer(typeof(Vector3))) {
                    Function.Call("GET_CAR_DEFORMATION_AT_POS",car,min.X+(max.X-min.X)*x/2f,min.Y+(max.Y-min.Y)*y/4f,min.Z+(max.Z-min.Z)*(z==0?0.35f:0.7f),value);
                    var delta=(Vector3)value.Value;
                    if(Single.IsNaN(delta.X) || Single.IsNaN(delta.Y) || Single.IsNaN(delta.Z) || Single.IsInfinity(delta.X) || Single.IsInfinity(delta.Y) || Single.IsInfinity(delta.Z))return Single.NaN;
                    largest=Math.Max(largest,Math.Max(Math.Abs(delta.X),Math.Max(Math.Abs(delta.Y),Math.Abs(delta.Z))));
                }
            }
            return largest;
        }
        private static int CountParts(int mask){int count=0;for(int i=0;i<6;i++)if((mask&(1<<i))!=0)count++;return count;}
        public int RepairQuote() {
            if(FreeRespray)return 0; // Keep the original free full-service entitlement until a repaint succeeds.
            int maximum=Math.Max(1,Math.Min(1000,settings.MaxRepairPrice));
            int minimum=Math.Max(1,Math.Min(maximum,settings.MinRepairPrice));
            int fallback=Math.Max(minimum,Math.Min(maximum,settings.RepairPrice));
            if(!settings.DamageBasedRepairPricing)return fallback;
            try {
                float deformation=ReadDeformation();
                int quote=RepairPricing.Quote(ReadDamage(()=> (float)car.Health,Single.NaN),ReadDamage(()=>car.EngineHealth,Single.NaN),motorcycle?1000f:ReadDamage(()=>car.PetrolTankHealth,Single.NaN),ReadDamage(()=>CountParts(Tyres())*(motorcycle?3:1),-1),ReadDamage(()=>CountParts(Doors()),-1),DamageAssessment.Finite(deformation)?deformation:0f,fallback,maximum,minimum);
                bool healthy=Healthy;
                quote=SurfaceCondition.Quote(quote,healthy,SurfaceCondition.NeedsService(car.Dirtyness,Surface(),settings.RepairDirtThreshold),fallback,maximum);
                Log("REPAIR damage-based quote="+quote+"; minimum="+minimum+"; cap="+maximum+"; noKnownMechanicalDamage="+healthy+"; dirtThreshold="+settings.RepairDirtThreshold+"; "+DamageState());return quote;
            }catch(Exception ex){Log("REPAIR quote unavailable; fixed fallback="+fallback+"; "+ex.Message);return fallback;}
        }
        public bool Healthy {
            get {
                // Healthy here means no positively observed damage for service
                // eligibility; missing optional readings do not prove damage.
                return !KnownMechanicalDamage();
            }
        }
        public void ApplyPaint(int[] colors) {
            if(car==null || !car.Exists() || !car.Model.Equals(model))throw new InvalidOperationException("Paint target lost");
            Function.Call("CHANGE_CAR_COLOUR",car,colors[0],colors[1]);
            Function.Call("SET_EXTRA_CAR_COLOURS",car,colors[2],colors[3]);
        }
        public void Clean() {
            if(!TargetExists)throw new InvalidOperationException("Cleaning target lost");
            float before=car.Dirtyness;
            car.Dirtyness=0f;
            Function.Call("WASH_VEHICLE_TEXTURES",car,255);
            surfaceReader.Invalidate();
            var marks=Surface();
            if(marks.Known && marks.Marks>0){
                int expired=surfaceReader.RemoveMarks(car,()=>Safe && OwnsControls);
                Log("SERVICE surface lifetimes ended="+expired+"; "+DamageState());
            }else if(!marks.Known && surfaceWasKnown)throw new InvalidOperationException("Surface cleanup state unavailable");
            float after=car.Dirtyness;
            if(Single.IsNaN(after) || Math.Abs(after)>0.001f)throw new InvalidOperationException("Cleaning readback failed");
            Log("SERVICE washed vehicle; dirt="+before+" -> "+after);
        }
        private static int CurrentCarHandle(Player player) {
            using(var value=new Pointer(typeof(int))){Function.Call("GET_CAR_CHAR_IS_USING",player.Character,value);return Convert.ToInt32(value.Value);}
        }
        public void RememberPaint(int[] colors,bool pending) {
            string record="v1|"+ProcessToken()+"|"+CurrentCarHandle(player)+"|"+model.Hash+"|"+String.Join(",",colors)+"|"+pending;
            byte[] bytes=Encoding.ASCII.GetBytes(record);
            using(var f=new FileStream(paintPath,FileMode.Create,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
        }
        public void ForgetPaint(){if(File.Exists(paintPath))File.Delete(paintPath);}
        private static void RecoverPaint(Player player,string folder,DebugLogger log) {
            string path=Path.Combine(folder,"PayNSpray.service-paint");if(!File.Exists(path))return;
            string[] record=File.ReadAllText(path).Trim().Split('|');int handle,hash;bool pending;
            if(record.Length!=6 || record[0]!="v1" || !Int32.TryParse(record[2],out handle) || !Int32.TryParse(record[3],out hash) || !Boolean.TryParse(record[5],out pending))throw new InvalidOperationException("Unknown paint journal");
            if(record[1]!=ProcessToken()){File.Delete(path);log.Write("PAINT discarded prior-process journal without vehicle writes");return;}
            string[] parts=record[4].Split(',');int[] colors=new int[4];
            if(parts.Length!=4)throw new InvalidOperationException("Invalid paint journal colors");
            for(int i=0;i<4;i++)if(!Int32.TryParse(parts[i],out colors[i]) || colors[i]<0 || colors[i]>255)throw new InvalidOperationException("Invalid paint journal index");
            var ped=player.Character;var vehicle=ped!=null && ped.Exists() && ped.isInVehicle()?ped.CurrentVehicle:null;
            if(vehicle==null || !vehicle.Exists() || vehicle.Model.Hash!=hash || CurrentCarHandle(player)!=handle)
                throw new InvalidOperationException("Paint recovery target unavailable; journal retained, service blocked");
            Function.Call("CHANGE_CAR_COLOUR",vehicle,colors[0],colors[1]);Function.Call("SET_EXTRA_CAR_COLOURS",vehicle,colors[2],colors[3]);
            if(vehicle.Color.Index!=colors[0] || vehicle.FeatureColor1.Index!=colors[1] || vehicle.SpecularColor.Index!=colors[2] || vehicle.FeatureColor2.Index!=colors[3])throw new InvalidOperationException("Paint recovery readback failed");
            File.Delete(path);log.Write("PAINT reload restored journal colors; payment uncertainty="+pending);
        }
        public bool Inside {get{return car!=null && car.Exists() && Function.Call<bool>("IS_CAR_IN_GARAGE_AREA",site.Id,car);}}
        public int DoorState {get{return doorState();}}
        public void TakeControls() {
            if(!Safe || !player.CanControlCharacter)throw new InvalidOperationException("Cannot take controls");
            byte[] bytes=Encoding.ASCII.GetBytes("v1|"+ProcessToken()+"|true");
            using(var f=new FileStream(controlsPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
            OwnsControls=true;player.CanControlCharacter=false;
            if(player.CanControlCharacter)throw new InvalidOperationException("Control restriction readback failed");
            Log("SESSION controls acquired");
        }
        public void ReleaseControls() {
            if(!OwnsControls)return;
            player.CanControlCharacter=true;
            if(!player.CanControlCharacter)throw new InvalidOperationException("Control release readback failed");
            OwnsControls=false;
            if(File.Exists(controlsPath))File.Delete(controlsPath);
            Log("SESSION controls released");
        }
        public void CloseDoor(){close();}
        public void StartCamera(){if(!Safe || !Inside)throw new InvalidOperationException("Unsafe camera target");camera.Start();}
        public void StartExitCamera(){if(!Safe || !Inside)throw new InvalidOperationException("Unsafe exit camera target");camera.ShowExit();}
        public void StopCamera(){camera.Stop();}
        public bool CameraRestorePending {get{return camera.RestorePending;}}
        public void UpdateExitCamera(Vector3 position){camera.UpdateExit(position,ownership);}
        public void OpenDoor(){open();}
        public void Report(string message){if(settings.ShowDebugMessages)Game.DisplayText(message,7000);Log(message);}
        public void Log(string message){logger.Write("["+site.Id+"] "+message);}
        public int Money {get{return player.Money;}}
        public int Wanted {get{return player.WantedLevel;}}
        private bool GreyStars {get{return player.WantedLevel>0 && Function.Call<bool>("PLAYER_HAS_GREYED_OUT_STARS",player);}}
        public WantedClearStatus ClearWantedAfterRespray(int expected) {
            if(player.WantedLevel==0)return WantedClearStatus.Clear;
            if(!((IResprayBackend)this).Safe || !WantedPolicy.CanClearAfterPurchase(expected,player.WantedLevel,GreyStars)) {
                Log("WANTED retained: police sight/status changed after purchase");return WantedClearStatus.Retained;
            }
            Function.Call("CLEAR_WANTED_LEVEL",player);
            int current=player.WantedLevel;
            if(current==0){Log("WANTED respray purchase: "+expected+" -> 0; verified=True");return WantedClearStatus.Clear;}
            wantedCheckDeadline=DateTime.UtcNow.AddSeconds(2);
            Log("WANTED clear requested after purchase; previous="+expected+"; confirmation pending next ticks");
            return WantedClearStatus.Pending;
        }
        public WantedClearStatus? PollWantedClear() {
            if(!wantedCheckDeadline.HasValue)return null;
            if(player.WantedLevel==0){wantedCheckDeadline=null;Log("WANTED deferred confirmation: level=0; verified=True");return WantedClearStatus.Clear;}
            if(DateTime.UtcNow<wantedCheckDeadline.Value)return null;
            wantedCheckDeadline=null;Log("WANTED confirmation timed out; current="+player.WantedLevel+"; no repeated clear");return WantedClearStatus.Retained;
        }
        private int Output(string native) {
            using(var result=new Pointer(typeof(int))){Function.Call(native,car,result);return Convert.ToInt32(result.Value);}
        }
        public VehicleAppearance Capture() {
            if(car==null || !car.Exists() || !car.Model.Equals(model))throw new InvalidOperationException("Repair target changed");
            int[] colors={car.Color.Index,car.FeatureColor1.Index,car.SpecularColor.Index,car.FeatureColor2.Index};
            // CE getters/setters accept Extra IDs 1..9 (confirmed in the native bodies).
            bool[] extras=new bool[9];for(int i=0;i<extras.Length;i++)extras[i]=car.Extras(i+1).Enabled;
            int count=Output("GET_NUM_CAR_LIVERIES");
            if(count< -1 || count>127)throw new InvalidOperationException("Invalid livery count");
            int? livery=null;
            if(count>0){int index=Output("GET_CAR_LIVERY");if(index<0 || index>=count)throw new InvalidOperationException("Invalid current livery");livery=index;}
            return new VehicleAppearance(colors,extras,livery);
        }
        public void Fix() {
            if(!((IRepairBackend)this).Safe)throw new InvalidOperationException("Unsafe repair target");
            Log("REPAIR damage before: "+DamageState());
            Function.Call("FIX_CAR",car);
            if(car.Health<1000)car.Health=1000;
            if(car.EngineHealth<1000f)car.EngineHealth=1000f;
            if(!motorcycle && car.PetrolTankHealth<1000f)car.PetrolTankHealth=1000f;
            foreach(int i in EpisodePolicy.Wheels(motorcycle))if(Function.Call<bool>("IS_CAR_TYRE_BURST",car,i))Function.Call("FIX_CAR_TYRE",car,i);
            surfaceReader.Invalidate();
            Log("REPAIR damage after: "+DamageState());
        }
        public void Restore(VehicleAppearance a) {
            if(car==null || !car.Exists() || !car.Model.Equals(model))throw new InvalidOperationException("Appearance restore target lost");
            // Restore only changed channels/extras. These are preservation writes, not customization.
            if(car.Color.Index!=a.Colors[0] || car.FeatureColor1.Index!=a.Colors[1])Function.Call("CHANGE_CAR_COLOUR",car,a.Colors[0],a.Colors[1]);
            if(car.SpecularColor.Index!=a.Colors[2] || car.FeatureColor2.Index!=a.Colors[3])Function.Call("SET_EXTRA_CAR_COLOURS",car,a.Colors[2],a.Colors[3]);
            for(int i=0;i<a.Extras.Length;i++)if(car.Extras(i+1).Enabled!=a.Extras[i])car.Extras(i+1).Enabled=a.Extras[i];
            if(a.Livery.HasValue && Output("GET_CAR_LIVERY")!=a.Livery.Value)Function.Call("SET_CAR_LIVERY",car,a.Livery.Value);
        }
        private int Tyres(){int mask=0;foreach(int i in EpisodePolicy.Wheels(motorcycle))if(Function.Call<bool>("IS_CAR_TYRE_BURST",car,i))mask|=1<<i;return mask;}
        private int Doors(){if(motorcycle)return 0;int mask=0;for(int i=0;i<6;i++)if(Function.Call<bool>("IS_CAR_DOOR_DAMAGED",car,i))mask|=1<<i;return mask;}
        public string DamageState(){var s=Surface();return "health="+car.Health+"; engine="+car.EngineHealth+"; tank="+(motorcycle?"not sampled (bike)":car.PetrolTankHealth.ToString())+"; tyres="+Tyres()+"; doors="+Doors()+"; dirt="+car.Dirtyness+"; surfaceKnown="+s.Known+"; surfaceMarks="+s.Marks;}
        private bool MechanicalHealth(){return car.Exists() && car.Health>=999 && car.EngineHealth>=999f && (motorcycle || car.PetrolTankHealth>=999f) && Tyres()==0 && Doors()==0;}
        public bool MechanicalRepairVerified(){var s=Surface();return MechanicalHealth() && (!surfaceWasKnown || (s.Known && s.Marks==0));}
        public bool ChargeIfUnchanged(int expectedMoney,int price) {
            if(player.Money!=expectedMoney || expectedMoney<price)return false;
            if(price!=0)player.Money=expectedMoney-price;
            if(player.Money!=expectedMoney-price)throw new InvalidOperationException("Payment readback changed; do not retry");
            try{Log("SERVICE payment committed: "+price+"; money="+player.Money);}catch{}
            return true;
        }
    }
}
