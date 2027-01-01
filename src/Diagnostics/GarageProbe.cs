using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Native;

namespace PayNSprayOverhaul {
    public sealed class GarageProbe : Script {
        private readonly ModSettings settings;
        private readonly DebugLogger log;
        private readonly Dictionary<string,string> previous = new Dictionary<string,string>();
        private Vehicle observed;
        private DateTime heartbeat;
        private bool failed;
        private bool drawingFailed;
        private string context;
        private GarageLayoutReader layoutReader;
        private bool layoutAttempted;
        private DateTime layoutNext;
        private GarageNetwork experiment;
        private readonly StartupGate startup=new StartupGate(DateTime.UtcNow);
        private bool effectsRecovered;
        private readonly ScriptFramePump framePump=new ScriptFramePump();
        private readonly Action drawScriptFrame,pollScriptFrame;

        public GarageProbe() {
            string folder = Path.Combine(Game.InstallFolder, "scripts");
            settings = ModSettings.Load(Path.Combine(folder, "PayNSprayOverhaul.ini"));
            log = new DebugLogger(Path.Combine(folder, "GarageProbe.log"));
            // Submit native HUD and work lights every script frame.
            Interval = 0;
            drawScriptFrame=DrawScriptFrame;pollScriptFrame=PollScriptFrame;
            Tick += OnTick;
            KeyDown += OnDebugKey;

            log.Write("Started v1.4; compatibility=structure-v1; enabled=" + settings.Enabled + "; debugActions="+settings.EnableDebugActions + "; automaticApproach="+settings.EnableAutomaticApproach+"; serviceSessions="+settings.EnableServiceSessions+"; pollMs=" + settings.PollMilliseconds + "; SDK=" + typeof(Script).Assembly.FullName);
        }

        private void Change(string name, object value) {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            string old;
            if (!previous.TryGetValue(name, out old)) log.Write(name + ": " + text);
            else if (old != text) log.Write(name + " changed: " + old + " -> " + text);
            previous[name] = text;
        }

        private void OnTick(object sender, EventArgs e) {
            framePump.Tick(Environment.TickCount,settings.PollMilliseconds,drawScriptFrame,pollScriptFrame);
            DrawHud();
        }
        private void DrawScriptFrame(){
            if(startup.Opened && experiment!=null && settings.Enabled && !failed && experiment.HasWorkLights && !Game.Paused)experiment.DrawWorkLights();
        }
        private void PollScriptFrame() {
            try {
                MissionServiceSignal.Heartbeat();
                if(experiment==null && (!settings.Enabled || failed))return;
                if(!startup.Opened) {
                    DateTime now=DateTime.UtcNow;
                    if(!startup.CanSample(now))return;
                    // A same-process reload can leave our own screen black. Recover it
                    // before requiring a visible screen, otherwise readiness would deadlock.
                    if(!effectsRecovered && Function.Call<bool>("IS_PLAYER_PLAYING",Player)) {
                        if(settings.Enabled && settings.EnableDebugActions && settings.EnableServiceSessions)EpisodeResourceContext.Prepare(Path.Combine(Game.InstallFolder,"scripts"),(int)Game.CurrentEpisode,log.Write);
                        ServiceEffects.Recover(Path.Combine(Game.InstallFolder,"scripts"),log.Write);effectsRecovered=true;
                    }
                    bool ready=Function.Call<bool>("IS_PLAYER_PLAYING",Player) && !Game.Paused &&
                        !Function.Call<bool>("IS_SCREEN_FADED_OUT") && !Function.Call<bool>("IS_SCREEN_FADING");
                    if(ready){Ped initial=Player.Character;ready=initial!=null && initial.Exists() && !initial.isDead;}
                    if(!startup.Observe(now,ready))return;
                    log.Write("STARTUP ready: initial delay and 3s continuous gameplay passed; initializing garage control");
                }
                if(experiment!=null){experiment.Tick();experiment.PollController(drawingFailed);}
                if (!settings.Enabled || failed) return;
                // Keep the passive observer at 4 Hz or less even beside a shop.
                // Service, input, signal and lights have already run at their usual cadence.
                if(experiment!=null && settings.EnableServiceSessions && settings.EnableDebugActions &&
                    !framePump.ShouldObserve(Environment.TickCount))return;
                Ped ped = Player.Character;
                if (ped == null || !ped.Exists()) return;
                ReadGarageLayout();
                Change("Episode", Game.CurrentEpisode);
                Change("Player on mission", Player.isOnMission);
                Change("Player dead", ped.isDead);
                Change("Player control enabled", Player.CanControlCharacter);
                Change("Screen faded out", Function.Call<bool>("IS_SCREEN_FADED_OUT"));
                Change("Screen fading", Function.Call<bool>("IS_SCREEN_FADING"));
                Change("Player money", Player.Money);
                Change("Wanted level", Player.WantedLevel);
                Change("Wanted stars grey",Player.WantedLevel>0 && Function.Call<bool>("PLAYER_HAS_GREYED_OUT_STARS",Player));
                Change("PayNspray active (global)", Function.Call<bool>("IS_PAY_N_SPRAY_ACTIVE"));
                Vehicle current = ped.isInVehicle() ? ped.CurrentVehicle : null;
                if (current != null && current.Exists() && (observed == null || !observed.Exists() || current != observed)) {
                    if (observed != null) log.Write("Vehicle observation ended: switched vehicle; subsequent baselines belong to the new vehicle");
                    observed = current;
                    previous.Clear(); // vehicle baselines must not be compared across handles
                    log.Write("Observing vehicle=" + observed + "; model=" + observed.Model);
                }
                Change("Player in observed vehicle", observed != null && observed.Exists() && ped.isInVehicle(observed));
                if (observed == null || !observed.Exists()) {

                    if (observed != null) { log.Write("Observed vehicle no longer exists; area tracking ended"); observed = null; previous.Clear(); }
                    return;
                }
                Change("Vehicle health", observed.Health);
                Change("Engine health", observed.EngineHealth.ToString("F2", CultureInfo.InvariantCulture));
                Change("Colors [base,feature1,specular,feature2]", observed.Color.Index + "," + observed.FeatureColor1.Index + "," + observed.SpecularColor.Index + "," + observed.FeatureColor2.Index);
                Change("Vehicle mission-owned", observed.isRequiredForMission);
                bool nearby = false;
                var position=observed.Position;
                foreach (GarageSite site in GarageRegistry.Sites) {
                    bool inside = Function.Call<bool>("IS_CAR_IN_GARAGE_AREA", site.Id, observed);
                    Change(site.Id + " vehicle inside", inside);
                    Change(site.Id + " garage open", Function.Call<bool>("IS_GARAGE_OPEN", site.Id));
                    Change(site.Id + " garage closed", Function.Call<bool>("IS_GARAGE_CLOSED", site.Id));
                    if (inside || position.DistanceTo(site.Anchor) < 60f) nearby = true;
                }
                string next = nearby ? "NearGarage" : "ObservingVehicle";
                if (next != context) { context = next; log.Write("Probe state: " + context); }
                if (nearby && DateTime.UtcNow >= heartbeat) {
                    var p = observed.Position;
                    log.Write("Heartbeat position=" + p.X.ToString("F2", CultureInfo.InvariantCulture) + "," + p.Y.ToString("F2", CultureInfo.InvariantCulture) + "," + p.Z.ToString("F2", CultureInfo.InvariantCulture));
                    heartbeat = DateTime.UtcNow.AddSeconds(5);
                }

            } catch (Exception ex) {
                failed = true;
                try { log.Write("ERROR; probe disabled until reload: " + ex); } catch { }
            }
        }

        private void DrawHud() {
            if(drawingFailed || !startup.Opened || experiment==null || !experiment.HasOverlay)return;
            try {
                if(Game.Paused || !InputFocus.HasFocus())return;
                var size=Game.Resolution;
                if(size.Width>0 && size.Height>0)experiment.Draw(new WorkshopCanvas(size));
            }catch(Exception ex){drawingFailed=true;log.Write("PAINT drawing disabled: "+ex.Message);}
        }
        private void OnDebugKey(object sender,GTA.KeyEventArgs e) {
            if(experiment==null)return;
            if(e.Control && e.Shift && e.Key==Keys.F9){experiment.Key(e);return;}
            if(!settings.Enabled || !settings.EnableDebugActions || failed)return;
            experiment.Key(e);
        }

        private void ReadGarageLayout() {
            // Optional diagnostic failure must not disable the established native-only probe.
            try {
                if(!layoutAttempted) {
                    layoutAttempted=true;
                    layoutReader=new GarageLayoutReader(Path.Combine(Game.InstallFolder,"GTAIV.exe"));
                    log.Write("Layout reader signatures validated; debug keys="+settings.EnableDebugActions+"; automatic approach="+settings.EnableAutomaticApproach+"; "+layoutReader.ResolutionInfo);
                    bool optIn=settings.Enabled && settings.EnableDebugActions;
                    experiment=new GarageNetwork(layoutReader,Player,log,Path.Combine(Game.InstallFolder,"scripts"),optIn && settings.EnableAutomaticApproach,optIn && settings.EnableServiceSessions,settings);
                }
                if(layoutReader==null || DateTime.UtcNow<layoutNext) return;
                layoutNext=DateTime.UtcNow.AddMilliseconds(250);
                foreach(GarageSite site in GarageRegistry.Sites) Change(site.Id+" internal layout",layoutReader.Snapshot(site.Id));
            } catch(Exception ex) {
                layoutReader=null;
                log.Write("Layout reader disabled; native-only logging continues: "+ex.Message);
            }
        }

    }
}










