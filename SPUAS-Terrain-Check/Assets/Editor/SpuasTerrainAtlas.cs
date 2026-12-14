using UnityEditor;
using UnityEngine;

// Three 9 x 9 windows from terra's Luxembourg elev.tif (see spuas-geotiff/SOURCE.txt).
// Coordinates refer to pixel centres. All panels share the same elevation scale.
public sealed class SpuasTerrainAtlas : EditorWindow
{
    static readonly string[] Names = {"North", "Central", "South"};
    static readonly int[] Col = {38,43,43}, Row = {20,40,60};
    static readonly int[][] Heights = {
        new int[]{
            433,444,464,493,498,484,463,427,346,
            465,468,484,496,491,464,426,392,354,
            428,481,504,512,486,453,418,383,349,
            495,490,502,511,500,489,447,406,437,
            474,497,498,512,514,500,500,469,469,
            502,494,469,514,506,496,520,516,474,
            466,445,448,500,480,486,502,495,460,
            421,425,456,479,454,476,490,465,448,
            371,410,460,464,438,479,473,437,459,
        },
        new int[]{
            247,200,212,221,200,266,349,278,290,
            212,250,259,267,304,346,339,312,293,
            265,324,347,346,350,351,342,324,312,
            251,297,320,329,329,346,336,318,315,
            308,335,337,328,329,314,319,317,325,
            244,261,292,293,290,294,284,280,300,
            281,242,236,239,257,261,249,261,270,
            268,261,232,236,242,252,253,270,268,
            281,254,252,289,305,288,285,308,307,
        },
        new int[]{
            356,315,256,224,231,290,373,397,371,
            364,373,268,228,236,338,390,389,365,
            348,305,237,228,234,296,387,386,390,
            266,253,233,229,244,324,392,405,416,
            332,274,246,231,260,354,392,407,410,
            371,355,295,235,264,364,376,368,376,
            356,335,331,278,254,308,329,347,356,
            306,301,295,282,280,333,344,342,338,
            304,314,324,291,311,325,322,321,328,
        },
    };
    int tile=1, cell=40;
    Vector2 scroll;
    [MenuItem("Tools/SPUAS/Terrain atlas")]
    static void Open()
    {
        var w=GetWindow<SpuasTerrainAtlas>("Terrain atlas");
        w.minSize=new Vector2(340,420);
        w.threeD=true; w.Select(1,40);
    }
    int pinTile=-1, pinCell;
    bool Pinned => pinTile>=0 && pinTile<Names.Length && pinCell>=0 && pinCell<81;
    static readonly Color PinColor=new Color32(255,143,42,255);
    static int Change(int t1,int i1,int t2,int i2) => Heights[t2][i2]-Heights[t1][i1];
    string Coordinates => Location(tile,cell);
    static string Location(int tile,int cell) => System.FormattableString.Invariant(
        $"{50.19166666666666-(Row[tile]+cell/9+0.5)/120:F6}, {5.741666666666666+(Col[tile]+cell%9+0.5)/120:F6}");
    void Select(int t,int i)
    {
        tile=t; cell=i; missed=false;
        Debug.Log($"SPUAS atlas | {Names[tile]} | {Coordinates} | {Heights[tile][cell]} m");
        if(Pinned) Debug.Log("SPUAS atlas comparison | "+Comparison());
        Repaint();
    }
    string Comparison()
    {
        int delta=Change(pinTile,pinCell,tile,cell);
        return $"A: {Names[pinTile]} ({Location(pinTile,pinCell)}) {Heights[pinTile][pinCell]} m | "+
               $"B: {Names[tile]} ({Coordinates}) {Heights[tile][cell]} m | B - A: {delta:+0;-0;0} m";
    }
    void ComparePanel()
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button(Pinned ? "Replace A with B" : "Pin as A"))
            {
                pinTile=tile; pinCell=cell;
                Debug.Log("SPUAS atlas comparison | "+Comparison());
                Repaint();
            }
            using(new EditorGUI.DisabledScope(!Pinned))
            {
                if(GUILayout.Button("Copy comparison")) EditorGUIUtility.systemCopyBuffer=Comparison();
                if(GUILayout.Button("Clear A",GUILayout.Width(65))) { pinTile=-1; Repaint(); }
            }
        }
        if(!Pinned) return;
        int delta=Change(pinTile,pinCell,tile,cell);
        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField($"B − A    {delta:+0;-0;0} m",EditorStyles.boldLabel);
            SampleBar("A",pinTile,pinCell,PinColor);
            SampleBar("B",tile,cell,Color.cyan);
            EditorGUILayout.LabelField("Original elevations  •  shared 200–520 m scale",EditorStyles.miniLabel);
        }
    }
    static void SampleBar(string tag,int t,int i,Color color)
    {
        int h=Heights[t][i];
        EditorGUILayout.LabelField($"{tag}   {Names[t]}   {h} m   ·   {Location(t,i)}",EditorStyles.miniLabel);
        Rect bar=GUILayoutUtility.GetRect(1,6,GUILayout.ExpandWidth(true));
        if(Event.current.type!=EventType.Repaint) return;
        EditorGUI.DrawRect(bar,new Color(0.16f,0.18f,0.21f));
        bar.width=Mathf.Max(2,bar.width*Mathf.InverseLerp(200,520,h));
        EditorGUI.DrawRect(bar,color);
    }
    static Color Shade(float metres)
    {
        Color green=new Color32(28,118,82,255), gold=new Color32(246,208,92,255);
        Color brown=new Color32(153,83,47,255);
        float x=Mathf.InverseLerp(200,520,metres)*3;
        return x<1 ? Color.Lerp(green,gold,x) : x<2 ? Color.Lerp(gold,brown,x-1) : Color.Lerp(brown,Color.white,x-2);
    }
    static void Border(Rect r,float thickness,Color c)
    {
        EditorGUI.DrawRect(new Rect(r.x,r.y,r.width,thickness),c);
        EditorGUI.DrawRect(new Rect(r.x,r.yMax-thickness,r.width,thickness),c);
        EditorGUI.DrawRect(new Rect(r.x,r.y,thickness,r.height),c);
        EditorGUI.DrawRect(new Rect(r.xMax-thickness,r.y,thickness,r.height),c);
    }
    bool threeD = true;
    float yaw = -28, pitch = 42, relief = 6;
    PreviewRenderUtility preview;
    Mesh surface;
    Material material;
    Texture2D palette;
    int lastTile = -1;
    float lastRelief;

    void OnDisable()
    {
        preview?.Cleanup();
        preview = null;
        if (surface) DestroyImmediate(surface);
        if (material) DestroyImmediate(material);
        if (palette) DestroyImmediate(palette);
        lastTile = -1;
    }
    void BuildSurface()
    {
        if (surface && lastTile == tile && lastRelief == relief) return;
        if (!surface) surface = new Mesh {name="Atlas preview",hideFlags=HideFlags.HideAndDontSave};
        var vertices = new Vector3[81];
        var triangles = new int[384];
        int n = 0;
        // Approximate local east and north distances in metres for each 1/120 degree pixel.
        double latitude = 50.19166666666666-(Row[tile]+4.5)/120;
        float dx = (float)(111320.0*System.Math.Cos(latitude*System.Math.PI/180)/120);
        float dz = 111230f/120;
        for(int i=0;i<81;i++)
        {
            int x=i%9, z=i/9;
            vertices[i]=new Vector3((x-4)*dx,(Heights[tile][i]-360)*relief,(4-z)*dz);
            if(x==8 || z==8) continue;
            triangles[n++]=i; triangles[n++]=i+1; triangles[n++]=i+9;
            triangles[n++]=i+10; triangles[n++]=i+9; triangles[n++]=i+1;
        }
        surface.Clear();
        surface.vertices=vertices;
        surface.triangles=triangles;
        surface.RecalculateNormals();
        var normals=surface.normals;
        var light=new Vector3(-0.6f,0.8f,0.45f).normalized;
        var uv=new Vector2[81];
        for(int i=0;i<81;i++)
            uv[i]=new Vector2((Heights[tile][i]-200)/320f,
                Mathf.Clamp01(Vector3.Dot(normals[i],light)));
        surface.uv=uv;
        surface.RecalculateBounds();
        nodes=vertices; faces=triangles;
        bool changed=lastTile!=tile;
        lastTile=tile;
        lastRelief=relief;
        if(changed) Debug.Log($"SPUAS atlas 3D | {Names[tile]} | 81 vertices | {n/3} triangles");
    }
    Vector2 pressed;
    bool dragging;
    readonly float[] screenX=new float[81], screenY=new float[81], depth=new float[81];
    int[] faces;
    Vector3[] nodes;
    bool missed;

    // Orthographic projection preserves barycentric weights. Select the front face,
    // then snap the hit to the closest row and column in the source raster.
    static int Pick(float[] x,float[] y,float[] z,int[] indices,float px,float py)
    {
        float nearest=float.PositiveInfinity;
        int result=-1;
        for(int k=0;k<indices.Length;k+=3)
        {
            int a=indices[k], b=indices[k+1], c=indices[k+2];
            float bx=x[b]-x[a], by=y[b]-y[a], cx=x[c]-x[a], cy=y[c]-y[a];
            float determinant=bx*cy-by*cx;
            if(System.Math.Abs(determinant)<0.00001f) continue;
            float u=((px-x[a])*cy-(py-y[a])*cx)/determinant;
            float v=(bx*(py-y[a])-by*(px-x[a]))/determinant;
            float w=1-u-v;
            if(u< -0.00001f || v< -0.00001f || w< -0.00001f) continue;
            float d=w*z[a]+u*z[b]+v*z[c];
            if(d>=nearest) continue;
            nearest=d;
            int col=(int)(0.5f+w*(a%9)+u*(b%9)+v*(c%9));
            int row=(int)(0.5f+w*(a/9)+u*(b/9)+v*(c/9));
            result=row*9+col;
        }
        return result;
    }
    void Project(Camera cam)
    {
        for(int i=0;i<nodes.Length;i++)
        {
            Vector3 p=cam.WorldToViewportPoint(nodes[i]);
            screenX[i]=p.x; screenY[i]=1-p.y; depth[i]=p.z;
        }
    }
    void Mark(Rect r)
    {
        float x=r.x+screenX[cell]*r.width, y=r.y+screenY[cell]*r.height;
        if(Pinned && tile==pinTile)
        {
            Rect pin=new Rect(r.x+screenX[pinCell]*r.width-8,r.y+screenY[pinCell]*r.height-8,16,16);
            Border(pin,3,Color.black);
            Border(pin,2,PinColor);
        }
        Rect dot=new Rect(x-5,y-5,10,10);
        EditorGUI.DrawRect(dot,Color.cyan);
        Border(dot,2,Color.black);
        Rect label=new Rect(Mathf.Clamp(x+8,r.x,r.xMax-58),
            Mathf.Clamp(y-23,r.y,r.yMax-20),56,19);
        EditorGUI.DrawRect(label,new Color(0.04f,0.08f,0.12f,0.94f));
        GUI.Label(label,$"  {Heights[tile][cell]} m",EditorStyles.whiteMiniLabel);
    }
    void DrawSurface()
    {
        relief=EditorGUILayout.Slider("Vertical scale (×)",relief,1,12);
        if(GUILayout.Button("Reset view")) { yaw=-28; pitch=42; relief=6; }
        Rect r=GUILayoutUtility.GetRect(1,Mathf.Clamp(position.height-(Pinned?425:315),220,720),GUILayout.ExpandWidth(true));
        EditorGUIUtility.AddCursorRect(r,MouseCursor.Orbit);
        int id=GUIUtility.GetControlID(FocusType.Passive,r);
        Event e=Event.current;
        if(e.type==EventType.MouseDown && e.button==0 && r.Contains(e.mousePosition))
        { pressed=e.mousePosition; dragging=false; GUIUtility.hotControl=id; e.Use(); }
        if(GUIUtility.hotControl==id)
        {
            if(e.type==EventType.MouseDrag)
            {
                dragging |= (e.mousePosition-pressed).sqrMagnitude>16;
                if(!dragging) { e.Use(); return; }
                yaw-=e.delta.x*0.55f;
                pitch=Mathf.Clamp(pitch+e.delta.y*0.45f,12,89);
                e.Use(); Repaint();
            }
            else if(e.type==EventType.MouseUp || e.type==EventType.Ignore)
            {
                GUIUtility.hotControl=0;
                if(e.type==EventType.MouseUp)
                {
                    if(!dragging && r.Contains(e.mousePosition) && faces!=null && lastTile==tile)
                    {
                        int hit=Pick(screenX,screenY,depth,faces,
                            (e.mousePosition.x-r.x)/r.width,(e.mousePosition.y-r.y)/r.height);
                        if(hit>=0) Select(tile,hit);
                        else { missed=true; Repaint(); }
                    }
                    e.Use();
                }
            }
        }
        if(e.type!=EventType.Repaint || r.width<8) return;
        if(!material)
        {
            var shader=Shader.Find("Unlit/Texture");
            if(!shader || !shader.isSupported) { GUI.Label(r,"Preview shader unavailable. Use 2D."); return; }
            palette=new Texture2D(256,32,TextureFormat.RGBA32,false) {
                hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp
            };
            for(int y=0;y<32;y++)
            for(int x=0;x<256;x++)
            {
                var color=Shade(200+320*x/255f)*(0.59f+0.41f*y/31f);
                color.a=1;
                palette.SetPixel(x,y,color);
            }
            palette.Apply(false,true);
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,mainTexture=palette};
        }
        BuildSurface();
        preview ??= new PreviewRenderUtility();
        preview.BeginPreview(r,GUIStyle.none);
        Texture image;
        try
        {
            Camera cam=preview.camera;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(0.055f,0.09f,0.13f);
            cam.orthographic=true;
            cam.aspect=r.width/r.height;
            cam.orthographicSize=surface.bounds.extents.magnitude*1.04f/Mathf.Min(1,cam.aspect);
            cam.nearClipPlane=1; cam.farClipPlane=35000;
            cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);
            cam.transform.position=surface.bounds.center-cam.transform.forward*15000;
            preview.DrawMesh(surface,Matrix4x4.identity,material,0);
            cam.Render();
            Project(cam);
        }
        finally { image=preview.EndPreview(); }
        GUI.DrawTexture(r,image,ScaleMode.StretchToFill,false);
        Mark(r);
    }
    void OnGUI()
    {
        using(var panel=new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll=panel.scrollPosition;
            EditorGUILayout.LabelField("Luxembourg   /   Elevation atlas",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("9 × 9 samples   ·   Pin A, then select B in any tile",EditorStyles.miniLabel);
            int next=GUILayout.Toolbar(tile,Names);
            if(next!=tile) Select(next,40);
            int[] data=Heights[tile];
            int lo=data[0],hi=lo;
            foreach(int z in data){lo=Mathf.Min(z,lo);hi=Mathf.Max(z,hi);}
            EditorGUILayout.LabelField($"Tile range   {lo} – {hi} m",EditorStyles.boldLabel);
            int mode=GUILayout.Toolbar(threeD?1:0,new[]{"2D grid","3D terrain"});
            threeD=mode==1;
            ComparePanel();
            if(threeD) DrawSurface();
            else
            {
                float size=Mathf.Clamp(Mathf.Floor((position.width-36)/9),28,54);
                Rect band=GUILayoutUtility.GetRect(1f,9*size,GUILayout.ExpandWidth(true));
                float left=band.center.x-4.5f*size;
                GUIStyle number=new GUIStyle(EditorStyles.miniBoldLabel){alignment=TextAnchor.MiddleCenter};
                for(int i=0;i<81;i++)
                {
                    Rect r=new Rect(left+(i%9)*size,band.y+(i/9)*size,size,size);
                    EditorGUIUtility.AddCursorRect(r,MouseCursor.Link);
                    Event e=Event.current;
                    if(e.type==EventType.MouseDown && e.button==0 && r.Contains(e.mousePosition))
                    {
                        Select(tile,i); e.Use();
                    }
                    if(e.type!=EventType.Repaint) continue;
                    Color ink=Shade(data[i]);
                    EditorGUI.DrawRect(r,ink);
                    number.normal.textColor=ink.grayscale>0.54f ? Color.black : Color.white;
                    GUI.Label(r,data[i].ToString(),number);
                    if(Pinned && pinTile==tile && i==pinCell)
                    {
                        Border(r,4,Color.black);
                        Border(r,2,PinColor);
                        r=new Rect(r.x+3,r.y+3,r.width-6,r.height-6);
                    }
                    if(i==cell)
                    {
                        Border(r,3,Color.black);
                        Border(r,1.5f,Color.cyan);
                    }
                }
            }
            Rect legend=GUILayoutUtility.GetRect(1f,14f,GUILayout.ExpandWidth(true));
            if(Event.current.type==EventType.Repaint)
                for(int i=0;i<128;i++)
                    EditorGUI.DrawRect(new Rect(legend.x+legend.width*i/128,legend.y+4,legend.width/128+0.6f,9),Shade(200+320*i/127f));
            using(new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("200 m",EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label("520 m",EditorStyles.miniLabel);
            }
            EditorGUILayout.LabelField($"Grid selection   ·   {data[cell]} m",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Latitude, longitude",Coordinates);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Centre sample")) Select(tile,40);
                if(GUILayout.Button("Copy coordinates")) EditorGUIUtility.systemCopyBuffer=Coordinates;
            }
            if(threeD && missed) EditorGUILayout.LabelField("Outside terrain. Previous sample retained.");
            EditorGUILayout.HelpBox(threeD ? "Click for the nearest grid sample. Drag to rotate. Scale changes the view only. Replay stays on Central." : "Click a cell for its original elevation. Central covers the replay mesh. Changing tiles only affects this window.",MessageType.Info);
        }
    }
}
