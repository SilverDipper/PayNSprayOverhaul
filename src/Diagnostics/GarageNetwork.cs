using System;
using System.Collections.Generic;
using System.IO;
using GTA;
using GTA.Native;
namespace PayNSprayOverhaul {
    internal sealed class GarageNetwork {
        private readonly List<Type3Experiment> garages=new List<Type3Experiment>();
        private readonly Player player;
        private readonly GarageLayoutReader reader;
        private readonly DebugLogger log;
        private readonly string folder;
        private readonly bool automatic,serviceMode;
        private readonly ModSettings settings;
        private readonly EpisodeRefreshGate episode;
        private readonly WorkLightFrameBuffer workLights=new WorkLightFrameBuffer();
        private bool workLightsFailed;
        private readonly Action<float,float,float> drawLight;
        private float[][] previousPoints;
        private void DrawLight(float x,float y,float z){
            Function.Call("DRAW_LIGHT_WITH_RANGE",x,y,z,255,250,245,settings.ShopWorkLightRange,settings.ShopWorkLightIntensity);
        }
        public GarageNetwork(GarageLayoutReader reader,Player player,DebugLogger log,string folder,bool automatic,bool serviceMode,ModSettings settings) {
            drawLight=DrawLight;
            this.player=player;
            this.reader=reader;this.log=log;this.folder=folder;this.automatic=automatic;this.serviceMode=serviceMode;this.settings=settings;
            episode=new EpisodeRefreshGate((int)Game.CurrentEpisode);Initialize();
        }
        private void Initialize(){
            if(!EpisodePolicy.Supported(episode.Episode)){log.Write("EPISODE unsupported; services suspended");return;}
            if(serviceMode)EpisodeResourceContext.Prepare(folder,episode.Episode,log.Write);
            if(serviceMode)GarageSaveGuard.Prepare(log.Write);
            ServiceEffects.Recover(folder,log.Write);
            ServiceVisitBackend.RecoverControls(player,folder,log);
            var slot=new ServiceSlot();
            PaintPalette palette=serviceMode?PaintDataLoader.Load(Game.InstallFolder,settings.CarcolsPath,log.Write,episode.Episode,settings.TLADCarcolsPath,settings.TBOGTCarcolsPath):new PaintPalette();
            foreach(var site in GarageRegistry.Sites) {
                if(!site.Northwood && !(serviceMode && settings.EnableAdditionalGarages && site.ServiceCandidate))continue;
                garages.Add(new Type3Experiment(reader,player,log,folder,automatic,serviceMode,settings.ResprayPrice,site,slot,palette,settings,episode.Episode));
                log.Write("NETWORK registered service target="+site.Id+"; episode="+EpisodePolicy.Name(episode.Episode)+"; live episode behavior requires separate validation");
            }
        }
        public bool HasMenu {get{return garages.Exists(g=>g.HasMenu);}}
        public bool HasOverlay {get{return garages.Exists(g=>g.HasOverlay);}}
        public void Tick(){
            int current=(int)Game.CurrentEpisode;
            if(episode.Changed(current)){
                workLights.Clear();
                GarageSaveGuard.ClearAll();
                // Old world handles may already be reused. Never rollback old paint
                // or operate old doors/cameras against the newly loaded episode.
                garages.Clear();log.Write("EPISODE changed to "+EpisodePolicy.Name(current)+"; old actors detached");
            }
            if(episode.Waiting){
                var ped=player.Character;
                bool ready=EpisodePolicy.Supported(current) && Function.Call<bool>("IS_PLAYER_PLAYING",player) && !Game.Paused && ped!=null && ped.Exists() && !ped.isDead && !VehicleServicePolicy.MissionBlocked(serviceMode,player.isOnMission,false) && !Function.Call<bool>("IS_SCREEN_FADED_OUT") && !Function.Call<bool>("IS_SCREEN_FADING");
                if(episode.Ready(DateTime.UtcNow,ready))Initialize();
                return;
            }
            if(serviceMode && settings.Enabled && settings.EnableShopWorkLights && !workLightsFailed){
                try {
                    var ped=player.Character;
                    if(ped!=null && ped.Exists() && !ped.isDead){
                        // Each garage owns a fixed layout. Keep validating the live
                        // geometry on every poll, but publish only when the layout changes.
                        var points=GarageWorkLightLayout.Empty;
                        var position=ped.Position;
                        foreach(var garage in garages){
                            var lights=garage.WorkLightPoints(position);
                            if(lights.Length==0)continue;
                            if(points.Length==0)points=lights;
                            else {var merged=new List<float[]>(points);merged.AddRange(lights);points=merged.ToArray();}
                        }
                        if(points.Length==0)workLights.Clear();
                        else if(!workLights.HasPoints || previousPoints!=points){
                            workLights.Publish(current,points);previousPoints=points;
                        }
                    }else workLights.Clear();
                }catch(Exception ex){workLights.Clear();workLightsFailed=true;log.Write("WORKLIGHT disabled: "+ex.Message);}
            }
            // Transactions may take longer than a render frame; keep the last complete lighting frame.
            foreach(var garage in garages)garage.Tick();
            GarageSaveGuard.Poll();
        }
        public bool HasWorkLights {get{return workLights.HasPoints;}}
        public void DrawWorkLights(){
            if(workLightsFailed || !serviceMode || !settings.Enabled || !settings.EnableShopWorkLights || episode.Waiting || (int)Game.CurrentEpisode!=episode.Episode)return;
            try {
                if(!Function.Call<bool>("IS_PLAYER_PLAYING",player))return;
                var ped=player.Character;if(ped==null || !ped.Exists() || ped.isDead)return;
                var p=ped.Position;
                workLights.Draw(episode.Episode,p.X,p.Y,p.Z,drawLight);
            }catch(Exception ex){workLightsFailed=true;workLights.Clear();log.Write("WORKLIGHT drawing disabled: "+ex.Message);}
        }
        public void PollController(bool drawingFailed){foreach(var garage in garages)garage.PollController(drawingFailed);}
        public void Draw(WorkshopCanvas graphics){foreach(var garage in garages)if(garage.HasOverlay)garage.Draw(graphics);}
        public void Key(GTA.KeyEventArgs e) {
            if(e.Control && e.Shift && e.Key==System.Windows.Forms.Keys.F9){foreach(var garage in garages)garage.Key(e);return;}
            Type3Experiment target=garages.Find(g=>g.HasSession);
            if(target==null) {
                Ped ped=player.Character;if(ped==null || !ped.Exists())return;
                float distance=Single.MaxValue;
                foreach(var garage in garages){float d=garage.DistanceTo(ped.Position);if(d<distance){distance=d;target=garage;}}
            }
            if(target!=null)target.Key(e);
        }
    }
}
