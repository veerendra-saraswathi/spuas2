using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using Spuas.Scenarios;
using Spuas.PhysicsSamples;
using Grid=SpuasMapPanel.Grid;
using Vec=System.Numerics.Vector3;

public sealed class SpuasScenarioWindow : EditorWindow
{
    Grid grid;
    SpuasScenarioView scene;
    bool threeD,showLog;
    readonly SpuasTelemetryPanel panel=new SpuasTelemetryPanel();
    void ExportLog(){
        string path=EditorUtility.SaveFilePanel("Export through current frame",Path.GetDirectoryName(Folder),
            "fleet-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),"csv");
        if(string.IsNullOrEmpty(path))return;
        using(var writer=new StreamWriter(path))flight.Log.Export(writer);
        EditorUtility.RevealInFinder(path);
    }
    ScenarioFlight flight;
    Texture2D map;
    Layout layout;
    SampleFleet preview;
    int selected=-1,probe=-1;
    Vector2 inspectorScroll;
    string place="",placeMessage;
    // Approximate city centres for offline map inspection only.
    static readonly (string name,string point)[] places={
        ("Hyderabad, India","17.385,78.487"),("Bengaluru","12.972,77.595"),
        ("New Delhi","28.614,77.209"),("Nagpur","21.146,79.088"),
        ("Pune","18.520,73.857"),("Jaipur","26.912,75.787"),
        ("Islamabad","33.684,73.048"),("Multan","30.198,71.469"),
        ("Quetta","30.180,66.975"),("Luxembourg City","49.612,6.132"),
        ("Ettelbruck","49.847,6.104")
    };
    void InspectCell(int cell,string label){
        pendingFocus=false;probe=-1;
        if(cell<0||cell>=grid.values.Length||double.IsNaN(grid.values[cell])){
            placeMessage="No elevation at this cell.";return;
        }
        probe=cell;
        placeMessage=label;
        Repaint();
    }
    int startCell=-1;
    bool pendingFocus;
    double DistanceKm(int a,int b){
        const double rad=Math.PI/180;
        double Lat(int cell)=>(grid.south+(grid.height-cell/grid.width-.5)*grid.step)*rad;
        double u=Lat(a),v=Lat(b);
        double dy=Math.Sin((v-u)/2);
        double dx=Math.Sin((b%grid.width-a%grid.width)*grid.step*rad/2);
        double h=dy*dy+Math.Cos(u)*Math.Cos(v)*dx*dx;
        return 12742.0*Math.Asin(Math.Sqrt(Math.Min(1,h)));
    }
    void PlaceSearch(){
        GUILayout.Label("Find a place",EditorStyles.boldLabel);
        place=EditorGUILayout.TextField(place,EditorStyles.toolbarSearchField);
        string term=place.Trim();
        int found=0;
        foreach(var item in places){
            if(item.name.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
            int cell;
            try{cell=grid.Find(item.point);}catch(FormatException){continue;}
            if(double.IsNaN(grid.values[cell]))continue;
            found++;
            if(GUILayout.Button(item.name,EditorStyles.miniButton)){
                InspectCell(cell,item.name);
                pendingFocus=true;Repaint();
            }
        }
        if(found==0)GUILayout.Label("No matching city on this grid.",EditorStyles.miniLabel);
        if(!threeD)GUILayout.Label("Right-click a cell to inspect it.",EditorStyles.miniLabel);
        if(placeMessage!=null){
            GUILayout.Label(placeMessage,EditorStyles.boldLabel);
            if(probe>=0){
                GUILayout.Label($"Elevation  {grid.values[probe]:F0} m  ·  grid sample");
                GUILayout.Label(grid.Centre(probe),EditorStyles.miniLabel);
            }
            if(probe>=0 && startCell<0 && GUILayout.Button("Measure from here"))startCell=probe;
            if(GUILayout.Button("Clear marker")){pendingFocus=false;probe=-1;placeMessage=null;}
        }
        if(startCell>=0){
            GUILayout.Label("Start (magenta)  "+grid.Centre(startCell),EditorStyles.miniLabel);
            if(probe<0||probe==startCell)
                GUILayout.Label("Choose another city or right-click in 2D.",EditorStyles.wordWrappedLabel);
            else GUILayout.Label($"Grid distance ≈ {DistanceKm(startCell,probe):0.##} km",EditorStyles.boldLabel);
            if(GUILayout.Button("End measurement"))startCell=-1;
        }
    }
    string source, error, saved, layerPath;
    bool dirty, running;
    double last, accumulator;
    static string Results => Path.Combine(Path.GetDirectoryName(Folder),"results");
    static string Pakistan => Path.Combine(Results,"Pakistan.asc");
    static string India => Path.Combine(Results,"India.asc");
    string RegionKey=>"SPUAS.Region."+Application.dataPath;
    void Regions(){
        var menu=new GenericMenu();
        void Add(string path){
            var name=Path.GetFileNameWithoutExtension(path);
            if(name.EndsWith(".asc",StringComparison.OrdinalIgnoreCase))name=Path.GetFileNameWithoutExtension(name);
            menu.AddItem(new GUIContent(name),path==EditorPrefs.GetString(RegionKey),()=>{
                Try(()=>Terrain(path));
                Repaint();
            });
        }
        Add(Demo);
        if(Directory.Exists(Results)){
            var files=Directory.GetFiles(Results,"*.asc");
            Array.Sort(files,StringComparer.OrdinalIgnoreCase);
            foreach(var file in files){
                if(file.EndsWith("-original.asc",StringComparison.OrdinalIgnoreCase))continue;
                Add(file);
            }
        }
        if(!File.Exists(India))menu.AddDisabledItem(new GUIContent("India (import required)"));
        menu.ShowAsContext();
    }
    static string Demo => Path.Combine(Application.dataPath,"Editor","Luxembourg.asc.txt");
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath,"../../scenarios"));

    [MenuItem("Tools/SPUAS/Scenario builder")]
    static void Open(){
        var w=GetWindow<SpuasScenarioWindow>("Scenario builder");
        w.minSize=new Vector2(740,595);
        w.Show();
    }
    void OnEnable(){
        var previous=EditorPrefs.GetString(RegionKey);
        Try(()=>Terrain(File.Exists(previous)?previous:File.Exists(India)?India:File.Exists(Pakistan)?Pakistan:Demo));
    }
    void OnDisable(){StopFlight();scene?.Dispose();scene=null;if(map)DestroyImmediate(map);running=false;}
    void Try(Action action){
        try{error=null;action();}
        catch(Exception ex) when(ex is IOException || ex is FormatException || ex is ArgumentException || ex is UnauthorizedAccessException)
        {error=ex.Message;}
    }
    bool ReplaceOK()=>!dirty || EditorUtility.DisplayDialog("Unsaved layout","Discard changes to this layout?","Discard","Cancel");
    void Terrain(string path){
        if(string.IsNullOrEmpty(path)||!ReplaceOK())return;
        var g=Grid.Read(path);
        using var sha=SHA256.Create();
        string stamp=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","");
        var pixels=new Color32[g.values.Length];
        for(int i=0;i<pixels.Length;i++){
            float t=(float)((g.values[i]-g.min)/Math.Max(1,g.max-g.min));
            pixels[(g.height-1-i/g.width)*g.width+i%g.width]=double.IsNaN(g.values[i])?
                new Color(.045f,.09f,.14f):Color.Lerp(new Color(.05f,.30f,.34f),new Color(.8f,.87f,.56f),t);
        }
        scene?.Dispose();scene=null;
        if(map)DestroyImmediate(map);
        map=new Texture2D(g.width,g.height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        map.SetPixels32(pixels);map.Apply(false,true);
        pendingFocus=false;probe=-1;startCell=-1;placeMessage=null;place="";inspectorScroll=Vector2.zero;
        grid=g;source=Path.GetFileName(path);
        layerPath=Path.Combine(Results,"satellite",stamp.ToLowerInvariant()+".png");
        EditorPrefs.SetString(RegionKey,path);
        threeD=true;
        layout=new Layout(stamp,g.values);saved=null;selected=-1;Changed(false);
    }
    void Changed(bool modified=true){StopFlight();dirty=modified;preview=null;running=false;accumulator=0;Repaint();}
    void Save(){
        Directory.CreateDirectory(Folder);
        string dest=Path.Combine(Folder,"layout-"+Guid.NewGuid().ToString("N")+".csv");
        File.WriteAllText(dest,layout.Encode());
        if(layout.Decode(File.ReadAllText(dest)).Encode()!=layout.Encode())throw new IOException("Save verification failed");
        saved=dest;dirty=false;
        Debug.Log("SPUAS scenario | saved and verified | "+dest);
    }
    void Load(string file){
        if(string.IsNullOrEmpty(file)||!ReplaceOK())return;
        if(new FileInfo(file).Length>65536)throw new FormatException("Scenario exceeds 64 KiB.");
        var next=layout.Decode(File.ReadAllText(file));
        layout=next;saved=file;selected=layout.Count-1;Changed(false);
        Debug.Log($"SPUAS scenario | reloaded {layout.Count} objects | {file}");
    }
    Vec Ground(int cell)=>Layout.CellPosition(cell,grid.width,grid.height,grid.step,grid.south,grid.values[cell]);
    string runDir;
    readonly System.Text.StringBuilder draws=new System.Text.StringBuilder();
    double runStart;
    void StartBenchmark(){
        if(!ReplaceOK())return;
        dirty=false;
        Terrain(Demo);
        Load(Path.Combine(Folder,"luxembourg-profiles.csv"));
        threeD=true;
        string root=Path.GetDirectoryName(Folder);
        string dir=Path.Combine(Results,"fleet-runs",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        Directory.CreateDirectory(dir);
        var pid=System.Diagnostics.Process.GetCurrentProcess().Id;
        File.WriteAllLines(Path.Combine(dir,"environment.txt"),new[]{
            Application.unityVersion,SystemInfo.graphicsDeviceName,SystemInfo.processorType,source});
        using(var worker=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{
            FileName=Path.Combine(root,".venv-jsb/bin/python"),WorkingDirectory=root,
            Arguments="tools/fleet_run.py "+pid+" \""+dir+"\"",UseShellExecute=false
        })){}
        runStart=EditorApplication.timeSinceStartup;
        BeginFlight();
        if(flight==null){File.WriteAllText(Path.Combine(dir,"cancelled"),"Startup failed");return;}
        draws.Clear();
        draws.AppendLine("elapsed_s,frame,available,width_px,height_px");
        runDir=dir;
    }
    void CaptureDraw(Rect area){
        if(runDir==null||flight==null||Event.current.type!=EventType.Repaint)return;
        double elapsed=EditorApplication.timeSinceStartup-runStart;
        float dpi=EditorGUIUtility.pixelsPerPoint;
        draws.AppendLine(FormattableString.Invariant($"{elapsed:F7},{flight.Frame},{flight.Available},{Mathf.RoundToInt(area.width*dpi)},{Mathf.RoundToInt(area.height*dpi)}"));
        if(!flight.Ended||!flight.Complete)return;
        string dir=runDir;
        runDir=null;
        try{
            File.WriteAllText(Path.Combine(dir,"draws.csv"),draws.ToString());
            using(var writer=new StreamWriter(Path.Combine(dir,"telemetry.csv")))flight.Log.Export(writer);
            File.WriteAllText(Path.Combine(dir,"complete"),"29.50 s");
            Debug.Log("SPUAS benchmark saved in "+dir);
        }catch(Exception ex){error=ex.Message;}
        Repaint();
    }
    void StopFlight(){
        if(runDir!=null){
            string dir=runDir;runDir=null;
            try{File.WriteAllText(Path.Combine(dir,"cancelled"),"Interrupted");}
            catch(IOException ex){Debug.LogWarning(ex.Message);}
        }
        showLog=false;flight?.Dispose();flight=null;running=false;accumulator=0;
    }
    void BeginFlight(){
        StopFlight();error=null;
        try{
            flight=new ScenarioFlight(layout,Ground,grid.width,grid.height,grid.step,grid.south,grid.west);
            flight.Start(Path.GetFullPath(Path.Combine(Application.dataPath,"../../.venv-jsb/bin/python")));
            last=EditorApplication.timeSinceStartup;running=true;
        }catch(Exception ex){StopFlight();error=ex.Message;}
    }
    void Update(){
        if(runDir!=null&&EditorApplication.timeSinceStartup-runStart>110){
            StopFlight();error="Benchmark timed out. Keep the 3D preview visible.";Repaint();return;
        }
        if(threeD&&!showLog&&scene!=null&&scene.NeedsTimingRepaint)Repaint();
        if(flight!=null){
            try{
                if(!flight.Complete){
                    flight.Poll();
                    if(flight.Complete)Debug.Log($"SPUAS scenario | {layout.Count} JSBSim streams | {flight.Available} common frames");
                    Repaint();
                }
                if(running){
                    double time=EditorApplication.timeSinceStartup;
                    accumulator+=Math.Min(.25,time-last);last=time;
                    while(accumulator>=.02){
                        if(!flight.Step()){accumulator=0;break;}
                        accumulator-=.02;
                    }
                    if(flight.Ended)running=false;
                    Repaint();
                }
            }catch(Exception ex){StopFlight();error=ex.Message;Repaint();}
            return;
        }
        if(!running)return;
        double now=EditorApplication.timeSinceStartup;
        accumulator+=Math.Min(.25,now-last);last=now;
        while(accumulator>=SampleFleet.StepSeconds){preview.Step();accumulator-=SampleFleet.StepSeconds;}
        Repaint();
    }
    void OnGUI(){
        bool measuring=runDir!=null;
        if(measuring && GUILayout.Button("Cancel live benchmark")){StopFlight();return;}
        using(var locked=new EditorGUI.DisabledScope(measuring))DrawBuilder();
    }
    void DrawBuilder(){
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)){
            if(GUILayout.Button("Terrain…",EditorStyles.toolbarButton))Try(()=>Terrain(EditorUtility.OpenFilePanel("ASCII grid","","")));
            if(GUILayout.Button("Regions ▾",EditorStyles.toolbarButton))Try(Regions);
            if(layout!=null){
                if(GUILayout.Button("Lux demo",EditorStyles.toolbarButton))Try(()=>{
                    if(!ReplaceOK())return;
                    dirty=false;
                    Terrain(Demo);
                    Load(Path.Combine(Folder,"luxembourg-profiles.csv"));
                    threeD=true;
                });
                if(GUILayout.Button("Lux benchmark",EditorStyles.toolbarButton)){
                    try{StartBenchmark();}catch(Exception ex){StopFlight();error=ex.Message;}
                    GUIUtility.ExitGUI();
                }
                if(GUILayout.Button("Save copy",EditorStyles.toolbarButton))Try(Save);
                if(GUILayout.Button("Open…",EditorStyles.toolbarButton))Try(()=>Load(EditorUtility.OpenFilePanel("Open layout",Folder,"csv")));
                using(new EditorGUI.DisabledScope(saved==null))
                    if(GUILayout.Button("Reload",EditorStyles.toolbarButton))Try(()=>Load(saved));
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(dirty?"Unsaved":saved==null?"New layout":"Saved",EditorStyles.miniLabel);
        }
        if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);
        if(layout==null)return;
        using(new EditorGUILayout.HorizontalScope()){
            if(flight!=null){
                showLog=GUILayout.Toolbar(showLog?1:0,new[]{"3D preview","Telemetry"},GUILayout.Width(220))==1;
                using(new EditorGUI.DisabledScope(flight.Available==0))
                    if(GUILayout.Button("Export CSV",GUILayout.Width(95)))Try(ExportLog);
            }else threeD=GUILayout.Toolbar(threeD?1:0,new[]{"2D placement","3D preview"},GUILayout.Width(220))==1;
            if(!threeD&&flight!=null)StopFlight();
            GUILayout.Label($"{source}   /   {grid.width} × {grid.height}",EditorStyles.boldLabel);
        }
        using(new EditorGUILayout.HorizontalScope()){
            float side=Mathf.Min(position.width-275,position.height-115);
            var area=GUILayoutUtility.GetRect(side,side,GUILayout.Width(side),GUILayout.Height(side));
            if(showLog&&flight!=null){
                selected=panel.Draw(area,flight,layout,selected);
            }else if(threeD){
                scene??=new SpuasScenarioView(grid,Ground,layerPath);
                if(layout.Count>0)preview??=layout.Preview(Ground);
                if(pendingFocus&&probe>=0){scene.FocusCell(probe);pendingFocus=false;}
                int next=scene.Draw(area,layout,preview,selected,flight,probe:probe,startCell:startCell);
                CaptureDraw(area);
                if(next!=selected){selected=next;Repaint();}
            }else DrawMap(area);
            using(var scroll=new EditorGUILayout.ScrollViewScope(inspectorScroll,GUILayout.Width(266),GUILayout.Height(side))){
                inspectorScroll=scroll.scrollPosition;
                GUILayout.Label($"Vehicles   /   {layout.Count}",EditorStyles.boldLabel);
                if(showLog&&flight!=null){
                    GUILayout.Label("Select a row to highlight a vehicle. Export includes all vehicles through the displayed time.",EditorStyles.wordWrappedLabel);
                    if(flight.Available>0&&selected>=0){
                        var sample=flight.Log.Read(flight.Frame,selected);
                        if(sample.Peer>=0)GUILayout.Label($"Nearest: D{sample.Peer+1}   {sample.Nearest:F1} m");
                    }
                }else if(threeD){
                    GUILayout.Label("Scroll to zoom. Shift-drag to pan. Drag to orbit. Click a label to select.",EditorStyles.wordWrappedLabel);
                    scene.Controls(probe,source=="Hyderabad-Detail.asc");
                }else GUILayout.Label("Click terrain to add. Click a marker to select. Shift-click to move the selection. Drop an ASCII grid to change terrain.",EditorStyles.wordWrappedLabel);
                if(selected>=0)Inspector();
                if(!showLog){GUILayout.Space(6);PlaceSearch();}
            }
        }
        if(saved!=null && GUILayout.Button("Show saved layout in Finder"))EditorUtility.RevealInFinder(saved);
    }
    void Inspector(){
        var e=layout[selected];
        GUILayout.Space(8);
        GUILayout.Label($"D{selected+1}   /   {grid.Centre(e.Cell)}",EditorStyles.boldLabel);
        GUILayout.Label($"Ground   {grid.values[e.Cell]:F1} m");
        var profile=(FlightProfile)EditorGUILayout.EnumPopup("JSBSim profile",e.Profile);
        float h;
        using(new EditorGUI.DisabledScope(profile==FlightProfile.Takeoff))
            h=EditorGUILayout.Slider("Height above cell (m)",profile==FlightProfile.Takeoff?Layout.RestHeight:e.Height,0,1000);
        if(profile==FlightProfile.Takeoff)h=Layout.RestHeight;
        float b=EditorGUILayout.Slider("Charge (%)",e.Percent,0,100);
        if(h!=e.Height||b!=e.Percent||profile!=e.Profile){layout.Put(selected,new Layout.Entry(e.Cell,h,b,profile));Changed();}
        if(GUILayout.Button("Remove selected")){
            layout.Remove(selected);selected=Math.Min(selected,layout.Count-1);Changed();return;
        }
        GUILayout.Space(10);
        if(threeD){
            using(new EditorGUI.DisabledScope(layout.Count>ScenarioFlight.Limit)){
                if(GUILayout.Button(flight==null?"Live JSBSim F450 (1–4)":"Stop JSBSim / return to sample")){
                    if(flight==null)BeginFlight();else StopFlight();
                }
            }
        }
        if(flight!=null){
            GUILayout.Label($"{profile}   /   {flight.Available} of 1476 frames",EditorStyles.boldLabel);
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button(running?"Pause":flight.Ended?"Replay":"Start")){
                    if(flight.Ended)flight.Reset();
                    running=!running;last=EditorApplication.timeSinceStartup;
                }
                using(new EditorGUI.DisabledScope(running||flight.Frame+1>=flight.Available))
                    if(GUILayout.Button("Step"))flight.Step();
                if(GUILayout.Button("Reset")){running=false;flight.Reset();accumulator=0;}
            }
            var pos=flight.Position(selected);
            var pose=flight.Euler(selected);
            GUILayout.Label($"{flight.Seconds:F2} s   /   {pos.Y:F2} m elevation");
            GUILayout.Label($"{pos.Y-grid.values[e.Cell]:F2} m above cell   /   {(flight.Available==0?"Waiting":flight.Contact(selected)?"Contact":"Airborne")}");
            GUILayout.Label($"Climb {flight.Climb(selected):F2} m/s   /   Roll {-pose.Z:F1}°");
            GUILayout.Label($"Pitch {-pose.X:F1}°   /   Heading {pose.Y:F1}°");
            GUILayout.Label($"{flight.Latitude(selected):F7}°, {flight.Longitude(selected):F7}°");
            GUILayout.Label($"Est. charge {flight.EstimatedPercent(selected):F2}%  /  10 Wh ideal");
            GUILayout.Label("Pause holds playback. Charge does not limit thrust.",EditorStyles.wordWrappedLabel);
            return;
        }
        GUILayout.Label("Sample physics",EditorStyles.boldLabel);
        using(new EditorGUILayout.HorizontalScope()){
            if(GUILayout.Button(running?"Pause":"Start")){
                preview??=layout.Preview(Ground);last=EditorApplication.timeSinceStartup;running=!running;
            }
            using(new EditorGUI.DisabledScope(running))
                if(GUILayout.Button("Step")){preview??=layout.Preview(Ground);preview.Step();}
            if(GUILayout.Button("Reset"))Changed(dirty);
        }
        if(preview!=null){
            var r=preview[selected];
            GUILayout.Label($"{preview.TimeS:F2} s   /   {r.AltitudeM:F2} m elevation");
            GUILayout.Label($"{r.Next.VelocityMps.Length():F2} m/s   /   {r.Next.EnergyWh:F4} Wh");
            GUILayout.Label($"{r.AltitudeM-grid.values[e.Cell]:F2} m above cell   /   {r.Next.EnergyWh*100/SampleFleet.CapacityWh:F2}%");
        }
    }
    void DrawMap(Rect area){
        float scale=Mathf.Min(area.width/grid.width,area.height/grid.height);
        Rect r=new Rect(0,0,grid.width*scale,grid.height*scale){center=area.center};
        GUI.DrawTexture(r,map);
        if(startCell>=0)SpuasScenarioView.StartMark(new Vector2(r.x+(startCell%grid.width+.5f)*scale,r.y+(startCell/grid.width+.5f)*scale));
        if(probe>=0)SpuasScenarioView.Mark(new Vector2(r.x+(probe%grid.width+.5f)*scale,r.y+(probe/grid.width+.5f)*scale));
        var ev=Event.current;
        if(area.Contains(ev.mousePosition)&&(ev.type==EventType.DragUpdated||ev.type==EventType.DragPerform)&&DragAndDrop.paths.Length==1){
            DragAndDrop.visualMode=DragAndDropVisualMode.Copy;
            if(ev.type==EventType.DragPerform){var path=DragAndDrop.paths[0];DragAndDrop.AcceptDrag();Try(()=>Terrain(path));}
            ev.Use();return;
        }
        for(int i=0;i<layout.Count;i++){
            int cell=layout[i].Cell;
            float x=r.x+(cell%grid.width+.5f)*scale,y=r.y+(cell/grid.width+.5f)*scale;
            EditorGUI.DrawRect(new Rect(x-5,y-5,10,10),i==selected?Color.yellow:Color.cyan);
            GUI.Label(new Rect(x+6,y-10,45,22),"D"+(i+1),EditorStyles.whiteLabel);
            if(ev.type==EventType.MouseDown && ev.button==0 && !ev.shift && Mathf.Abs(x-ev.mousePosition.x)<=5 && Mathf.Abs(y-ev.mousePosition.y)<=5){
                selected=i;error=null;ev.Use();Repaint();
            }
        }
        if(ev.type!=EventType.MouseDown||!r.Contains(ev.mousePosition))return;
        if(ev.button==1){
            InspectCell((int)((ev.mousePosition.y-r.y)/scale)*grid.width+(int)((ev.mousePosition.x-r.x)/scale),"Terrain sample");
            ev.Use();Repaint();return;
        }
        if(ev.button!=0)return;
        int target=(int)((ev.mousePosition.y-r.y)/scale)*grid.width+(int)((ev.mousePosition.x-r.x)/scale);
        bool move=ev.shift && selected>=0;
        Try(()=>{
            int index=move?selected:layout.Count;
            var old=move?layout[selected]:new Layout.Entry(target,20,100);
            layout.Put(index,new Layout.Entry(target,old.Height,old.Percent,old.Profile));
            selected=index;Changed();
        });
        ev.Use();
    }
}
