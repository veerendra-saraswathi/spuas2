using System;
using UnityEditor;
using UnityEngine;
using Grid=SpuasMapPanel.Grid;
using Vec=System.Numerics.Vector3;
using Spuas.Scenarios;
using Spuas.PhysicsSamples;

// A private preview camera keeps the open Unity scene unchanged.
internal sealed class SpuasScenarioView : IDisposable
{
    readonly PreviewRenderUtility renderer=new PreviewRenderUtility();
    readonly Mesh mesh;
    readonly Material paint;
    readonly Texture2D palette;
    readonly Vector2[] heightUV,photoUV;
    readonly string layerPath;
    readonly Grid terrain;
    Texture2D satellite,combined;
    int layer;
    string layerError;
    static readonly string[] modes={"Elevation","Satellite","Blend"};
    readonly Func<int,Vec> ground;
    readonly float mid,scale;
    float yaw=-24,pitch=50,relief=24;
    // Offset from the full-map centre in units of the unzoomed view height.
    Vector2 offset;
    float zoom=1;
    bool panning;
    void MoveTo(Vector2 target){
        float limit=.5f*(1-1/zoom);
        offset=new Vector2(Mathf.Clamp(target.x,-limit,limit),Mathf.Clamp(target.y,-limit,limit));
        refresh=true;
        GUI.changed=true;
    }
    void ZoomAt(float factor,Vector2 anchor){
        float before=zoom;
        zoom=Mathf.Clamp(zoom*factor,1,16);
        MoveTo(offset+anchor*(1/before-1/zoom));
    }
    bool refresh=true;
    Texture image;
    Vector2 size;
    Matrix4x4 projection;

    public SpuasScenarioView(Grid grid,Func<int,Vec> cellPosition,string imagery=null)
    {
        ground=cellPosition;terrain=grid;layerPath=imagery;
        var faces=SpuasMapPanel.Topology(grid,out var cells,out _);
        mid=(float)((grid.min+grid.max)*.5);
        scale=1000f/Mathf.Max(1,(float)(grid.step*111195*Math.Max(grid.width,grid.height)));
        var vertices=new Vector3[cells.Length];
        var uv=new Vector2[cells.Length];
        for(int i=0;i<cells.Length;i++){
            var p=ground(cells[i]);
            vertices[i]=new Vector3(p.X,p.Y-mid,p.Z)*scale;
            uv[i]=new Vector2((float)((p.Y-grid.min)/Math.Max(1,grid.max-grid.min)),0);
        }
        mesh=new Mesh {hideFlags=HideFlags.HideAndDontSave,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        mesh.vertices=vertices;mesh.triangles=faces;
        mesh.RecalculateNormals();
        var normals=mesh.normals;
        var sun=new Vector3(-.5f,.85f,.25f).normalized;
        for(int i=0;i<uv.Length;i++){
            var n=normals[i];n.y/=16;
            uv[i].y=Mathf.Clamp01(Vector3.Dot(n.normalized,sun));
        }
        mesh.uv=heightUV=uv;
        photoUV=new Vector2[cells.Length];
        for(int i=0;i<cells.Length;i++)
            photoUV[i]=new Vector2((cells[i]%grid.width+.5f)/grid.width,1-(cells[i]/grid.width+.5f)/grid.height);
        palette=new Texture2D(128,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        for(int y=0;y<32;y++)for(int x=0;x<128;x++){
            var color=Color.Lerp(new Color(.04f,.36f,.38f),new Color(.9f,.91f,.55f),x/127f)*(.46f+.54f*y/31f);
            color.a=1;palette.SetPixel(x,y,color);
        }
        palette.Apply(false,true);
        paint=new Material(Shader.Find("Unlit/Texture")){hideFlags=HideFlags.HideAndDontSave,mainTexture=palette};
    }

    void SetLayer(int next){
        layerError=null;
        if(next!=0 && !satellite){
            if(!System.IO.File.Exists(layerPath)){
                layerError="Run python3 tools/overview_layers.py, then select Satellite again.";
                return;
            }
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){
                wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            try{
                if(!tex.LoadImage(System.IO.File.ReadAllBytes(layerPath)) ||
                   tex.width*terrain.height!=tex.height*terrain.width || tex.width>2048 || tex.height>2048)
                    throw new System.IO.IOException("Invalid overview image.");
                satellite=tex;
            }catch(Exception ex){
                UnityEngine.Object.DestroyImmediate(tex);
                layerError=ex.Message;return;
            }
        }
        if(next==2 && !combined){
            int w=satellite.width,h=satellite.height;
            var pixels=satellite.GetPixels32();
            for(int y=0;y<h;y++){
                int row=terrain.height-1-y*terrain.height/h;
                for(int x=0;x<w;x++){
                    double v=terrain.values[row*terrain.width+x*terrain.width/w];
                    if(double.IsNaN(v))continue;
                    float t=(float)((v-terrain.min)/Math.Max(1,terrain.max-terrain.min));
                    var tint=Color.Lerp(new Color(.04f,.36f,.38f),new Color(.9f,.91f,.55f),t);
                    pixels[y*w+x]=Color.Lerp(pixels[y*w+x],tint,.35f);
                }
            }
            combined=new Texture2D(w,h,TextureFormat.RGBA32,false){
                wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            combined.SetPixels32(pixels);combined.Apply(false,true);
        }
        samples=-1;
        layer=next;
        mesh.uv=layer==0?heightUV:photoUV;
        paint.mainTexture=layer==0?palette:layer==1?satellite:combined;
        refresh=true;GUI.changed=true;
    }

    float metresPerPoint;
    double renderMs;
    public void Recenter(){yaw=-24;pitch=50;zoom=1;MoveTo(Vector2.zero);}
    public void FocusCell(int cell,float magnification=5){
        var matrix=Matrix4x4.Scale(new Vector3(1,relief,1));
        float height=2.16f*Mathf.Max(1,matrix.MultiplyVector(mesh.bounds.extents).magnitude);
        var delta=World(ground(cell))-matrix.MultiplyPoint3x4(mesh.bounds.center);
        var local=Quaternion.Inverse(Quaternion.Euler(pitch,yaw,0))*delta;
        zoom=magnification;
        MoveTo(new Vector2(local.x,-local.y)/height);
    }
    void Compass(Rect r){
        var c=new Vector2(r.xMax-31,48);
        var north=Quaternion.Inverse(Quaternion.Euler(pitch,yaw,0))*Vector3.forward;
        var dir=new Vector2(north.x,-north.y).normalized;
        EditorGUI.DrawRect(new Rect(c.x-28,c.y-28,56,56),new Color(0,0,0,.6f));
        var old=Handles.color;
        Handles.color=Color.white;
        Handles.DrawLine(c-dir*12,c+dir*12,2f);
        Handles.color=Color.cyan;
        Handles.DrawLine(c,c+dir*12,3f);
        Handles.color=old;
        var n=c+dir*19;
        GUI.Label(new Rect(n.x-4,n.y-9,16,18),"N",EditorStyles.whiteMiniLabel);
    }
    public static void Mark(Vector2 point){
        EditorGUI.DrawRect(new Rect(point.x-6,point.y-6,12,12),Color.black);
        EditorGUI.DrawRect(new Rect(point.x-4,point.y-4,8,8),new Color(1,.52f,.10f));
    }
    public static void StartMark(Vector2 point){
        EditorGUI.DrawRect(new Rect(point.x-3,point.y-3,6,6),Color.magenta);
    }
    void ScaleBar(Rect r){
        if(metresPerPoint<=0)return;
        float span=metresPerPoint*100;
        float unit=Mathf.Pow(10,Mathf.Floor(Mathf.Log10(span)));
        float length=unit*(span>=5*unit?5:span>=2*unit?2:1);
        float x=r.xMax-120,y=r.yMax-12;
        EditorGUI.DrawRect(new Rect(x-5,y-23,116,32),new Color(0,0,0,.65f));
        EditorGUI.DrawRect(new Rect(x,y,length/metresPerPoint,2),Color.white);
        GUI.Label(new Rect(x,y-21,110,20),length>=1000?$"≈ {length/1000:0.###} km":$"≈ {length:G3} m",EditorStyles.whiteMiniLabel);
    }
    readonly double[] timings=new double[30];
    int samples=-1;
    readonly string[] medians=new string[modes.Length],tails=new string[modes.Length];
    bool timingRepaint;
    public bool NeedsTimingRepaint=>Sampling||timingRepaint;
    void TimingRow(string name,string median,string tail){
        using(new EditorGUILayout.HorizontalScope()){
            GUILayout.Label(name,EditorStyles.miniLabel,GUILayout.Width(82));
            GUILayout.Label(median??"—",EditorStyles.miniLabel,GUILayout.Width(72));
            GUILayout.Label(tail??"—",EditorStyles.miniLabel,GUILayout.Width(68));
        }
    }
    public bool Sampling=>samples>=0;
    void Orbit(float degrees,int probe){
        yaw=Mathf.Repeat(yaw+degrees,360);
        if(probe>=0 && zoom>1)FocusCell(probe,zoom);
        refresh=true;GUI.changed=true;
    }
    public void Controls(int probe=-1,bool hyderabad=false){
        if(layerPath!=null){
            int next=GUILayout.Toolbar(layer,modes);
            if(next!=layer)SetLayer(next);
            if(layerError!=null)EditorGUILayout.HelpBox(layerError,MessageType.Warning);
            if(layer!=0)GUILayout.Label(hyderabad?"NASA Terra MODIS · 15 Jan 2022":"NASA GIBS · historical imagery",EditorStyles.miniLabel);
        }
        using(new EditorGUILayout.HorizontalScope()){
            if(GUILayout.Button("Orbit −15°"))Orbit(-15,probe);
            if(GUILayout.Button("North up"))Orbit(-yaw,probe);
            if(GUILayout.Button("Orbit +15°"))Orbit(15,probe);
        }
        using(new EditorGUILayout.HorizontalScope()){
            if(GUILayout.Button("True scale")){relief=1;refresh=true;}
            if(GUILayout.Button("Relief ×24")){relief=24;refresh=true;}
            if(GUILayout.Button("Recenter"))Recenter();
        }
        using(new EditorGUILayout.HorizontalScope()){
            GUILayout.Label($"Relief ×{relief:0}",GUILayout.Width(80));
            float next=Mathf.Round(GUILayout.HorizontalSlider(relief,1,40));
            if(next!=relief){relief=next;refresh=true;}
        }
        using(new EditorGUI.DisabledScope(Sampling)){
            if(GUILayout.Button(Sampling?$"Sampling {samples}/30":"Time 30 preview renders")){
                samples=0;refresh=true;
            }
        }
        // Reserve the same rows during Layout and Repaint, including the final sample.
        TimingRow("Last 30","Median ms","P95 ms");
        for(int i=0;i<modes.Length;i++)TimingRow(modes[i],medians[i],tails[i]);
        GUILayout.Label($"Last Editor render: {renderMs:F1} ms   ·   {terrain.count:N0} cells",EditorStyles.miniLabel);
    }

    readonly SpuasPreviewDrone drone=new SpuasPreviewDrone();
    bool hadFlight;
    float modelSize;
    Vector3 World(Vec p)=>new Vector3(p.X,(p.Y-mid)*relief,p.Z)*scale;
    Vector3 Centre(Vec p)=>World(p)+Vector3.up*modelSize*.5f;
    void Render(Rect r,ScenarioFlight flight,int count,int selected){
        double started=EditorApplication.timeSinceStartup;
        renderer.BeginPreview(r,GUIStyle.none);
        try{
            var cam=renderer.camera;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.04f,.085f,.13f);
            cam.orthographic=true;
            cam.aspect=r.width/r.height;
            var matrix=Matrix4x4.Scale(new Vector3(1,relief,1));
            float radius=Mathf.Max(1,matrix.MultiplyVector(mesh.bounds.extents).magnitude);
            float fullHeight=2*radius*1.08f;
            cam.orthographicSize=fullHeight/(2*zoom);
            metresPerPoint=2*cam.orthographicSize/(scale*Mathf.Max(1,r.height));
            cam.nearClipPlane=.1f;cam.farClipPlane=radius*6;
            cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);
            cam.transform.position=matrix.MultiplyPoint3x4(mesh.bounds.center)-cam.transform.forward*(radius*3)
                +fullHeight*(offset.x*cam.transform.right-offset.y*cam.transform.up);
            projection=cam.projectionMatrix*cam.worldToCameraMatrix;
            renderer.DrawMesh(mesh,matrix,paint,0);
            if(flight!=null){
                modelSize=radius*.095f;
                for(int i=0;i<count;i++){
                    var a=flight.Euler(i);
                    drone.Draw(renderer,Centre(flight.Position(i)),Quaternion.Euler(a.X,a.Y,a.Z),
                               modelSize,flight.Seconds,i==selected);
                }
            }
            cam.Render();
        }finally{image=renderer.EndPreview();}
        renderMs=(EditorApplication.timeSinceStartup-started)*1000;
        size=r.size;refresh=false;
        if(Sampling){
            timings[samples++]=renderMs;
            if(samples==timings.Length){
                Array.Sort(timings);
                medians[layer]=((timings[14]+timings[15])/2).ToString("F2");
                tails[layer]=timings[28].ToString("F2");
                timingRepaint=true;
                samples=-1;
            }else refresh=true;
        }
    }

    Vector2 Project(Rect r,Vec p){
        var clip=projection.MultiplyPoint3x4(new Vector3(p.X,(p.Y-mid)*relief,p.Z)*scale);
        return r.center+new Vector2(clip.x*r.width*.5f,-clip.y*r.height*.5f);
    }

    public int Draw(Rect area,Layout layout,SampleFleet fleet,int selected,ScenarioFlight flight,Spuas.Import.RoutePreview route=null,float seconds=0,int probe=-1,int startCell=-1){
        int id=GUIUtility.GetControlID(FocusType.Passive,area);
        var ev=Event.current;
        if(ev.type==EventType.Repaint){
            timingRepaint=false;
            if(refresh||!image||size!=area.size||flight!=null||hadFlight)Render(area,flight,layout.Count,selected);
            hadFlight=flight!=null;
            GUI.DrawTexture(area,image);
        }
        GUI.BeginGroup(area);
        var r=new Rect(Vector2.zero,area.size);
        if(ev.type==EventType.Repaint){
            if(probe>=0)Mark(Project(r,ground(probe)));
            if(startCell>=0)StartMark(Project(r,ground(startCell)));
            ScaleBar(r);
            Compass(r);
        }
        if(route!=null && ev.type==EventType.Repaint){
            var old=Handles.color;
            Handles.color=new Color(.22f,.93f,1);
            var points=route.Positions;
            for(int i=1;i<points.Length;i++)
                Handles.DrawLine(Project(r,points[i-1]),Project(r,points[i]),3f);
            Handles.color=old;
            for(int i=0;i<points.Length;i++){
                var mark=Project(r,points[i]);
                EditorGUI.DrawRect(new Rect(mark.x-4,mark.y-4,8,8),Color.cyan);
                if(points.Length<=24 || i==selected)
                    GUI.Label(new Rect(mark.x+6,mark.y-20,65,20),"#"+i,EditorStyles.whiteLabel);
            }
            var cursor=Project(r,route.At(seconds));
            EditorGUI.DrawRect(new Rect(cursor.x-7,cursor.y-7,14,14),Color.black);
            EditorGUI.DrawRect(new Rect(cursor.x-5,cursor.y-5,10,10),Color.yellow);
        }
        GUI.Label(new Rect(9,5,r.width-18,23),$"Height ×{relief:0}    /    {(route!=null?"Waypoint overlay":flight==null?"Vehicle symbols enlarged":"F450 models enlarged and raised")}",EditorStyles.whiteLabel);
        for(int i=0;i<layout.Count;i++){
            if(flight!=null){
                var pos=flight.Position(i);
                var clip=projection.MultiplyPoint3x4(Centre(pos));
                var xy=r.center+new Vector2(clip.x*r.width*.5f,-clip.y*r.height*.5f);
                var pin=Project(r,pos);
                EditorGUI.DrawRect(new Rect(pin.x-2,pin.y-2,4,4),Color.white);
                if(GUI.Button(new Rect(xy.x-42,xy.y-38,84,19),$"D{i+1} · {layout[i].Profile}"))selected=i;
                continue;
            }
            var anchor=Project(r,ground(layout[i].Cell));
            var point=Project(r,fleet[i].Next.PositionM);
            var tint=i==selected?Color.yellow:Color.cyan;
            if(ev.type==EventType.Repaint){
                EditorGUI.DrawRect(new Rect(anchor.x-2,anchor.y-2,4,4),Color.white);
                EditorGUI.DrawRect(new Rect(point.x-1,point.y,2,Mathf.Max(0,anchor.y-point.y)),tint);
                EditorGUI.DrawRect(new Rect(point.x-5,point.y-4,10,8),tint);
                foreach(int sign in new[]{-1,1}){
                    EditorGUI.DrawRect(new Rect(point.x-10,point.y+sign*3,20,1),tint);
                    EditorGUI.DrawRect(new Rect(point.x+sign*10-2,point.y-5,4,10),tint);
                }
            }
            var box=new Rect(point.x-21,point.y-29,42,20);
            if(GUI.Button(box,"D"+(i+1)))selected=i;
        }
        if(GUI.Button(new Rect(8,r.height-30,28,23),"−"))ZoomAt(.5f,Vector2.zero);
        if(GUI.Button(new Rect(38,r.height-30,62,23),$"{zoom:0.#}×")){zoom=1;MoveTo(Vector2.zero);}
        if(GUI.Button(new Rect(102,r.height-30,28,23),"+"))ZoomAt(2,Vector2.zero);
        GUI.EndGroup();
        if(ev.type==EventType.ScrollWheel && area.Contains(ev.mousePosition)){
            ZoomAt(Mathf.Exp(-.10f*ev.delta.y),(ev.mousePosition-area.center)/Mathf.Max(1,area.height));
            ev.Use();
        }
        if(ev.type==EventType.MouseDown && ev.button==0 && area.Contains(ev.mousePosition)){
            panning=ev.shift;GUIUtility.hotControl=id;ev.Use();
        }
        if(GUIUtility.hotControl==id){
            if(ev.type==EventType.MouseDrag){
                if(panning)MoveTo(offset-ev.delta/(Mathf.Max(1,area.height)*zoom));
                else {yaw-=ev.delta.x*.5f;pitch=Mathf.Clamp(pitch+ev.delta.y*.5f,15,88);}
                refresh=true;ev.Use();GUI.changed=true;
            }else if(ev.type==EventType.MouseUp||ev.type==EventType.Ignore){
                GUIUtility.hotControl=0;ev.Use();
            }
        }
        return selected;
    }
    public void Dispose(){
        if(satellite)UnityEngine.Object.DestroyImmediate(satellite);
        if(combined)UnityEngine.Object.DestroyImmediate(combined);
        renderer.Cleanup();drone.Dispose();
        UnityEngine.Object.DestroyImmediate(mesh);
        UnityEngine.Object.DestroyImmediate(paint);
        UnityEngine.Object.DestroyImmediate(palette);
    }
}
