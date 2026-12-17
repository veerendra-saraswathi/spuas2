using System;
using System.IO;
using System.Globalization;
using UnityEditor;
using UnityEngine;

public sealed class SpuasRasterExplorer : EditorWindow
{
    [MenuItem("Tools/SPUAS/Raster explorer")]
    static void Open() => GetWindow<SpuasRasterExplorer>("Raster explorer").minSize=new Vector2(350,440);
    SpuasMapPanel panel;
    void OnEnable() => panel=new SpuasMapPanel(Repaint);
    void OnDisable() { panel?.Dispose(); panel=null; }
    void OnGUI() => panel?.Panel(position.height);
}

internal sealed class SpuasMapPanel
{
    readonly Action Repaint;
    float panelHeight;
    internal SpuasMapPanel(Action refresh) { Repaint=refresh; }
    bool initialized;
    internal void LoadLocal(string image)
    {
        initialized=true;
        DefaultGrid();
        if(grid==null || !sample || !string.IsNullOrEmpty(notice))
            throw new InvalidOperationException(notice ?? "Luxembourg grid unavailable");
        if(File.Exists(image)) ImportLayer(image);
        else Demo();
        if(!overlay) throw new InvalidOperationException(notice ?? "Overlay unavailable");
        threeD=true;
        comparison=0; opacity=70;
    }

    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    internal sealed class Grid
    {
        public int width,height,count;
        public double west,south,step,min=double.PositiveInfinity,max=double.NegativeInfinity;
        public double[] values;
        static double Number(string s)
        {
            if(!double.TryParse(s,NumberStyles.Float,Inv,out double n)||!double.IsFinite(n))
                throw new FormatException("Expected a finite decimal number.");
            return n;
        }
        static string[] Fields(string s) => (s??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        public static Grid Read(string path)
        {
            if(new FileInfo(path).Length>32*1024*1024) throw new FormatException("File exceeds 32 MiB.");
            using var input=new StreamReader(path);
            double Field(string key)
            {
                var pair=Fields(input.ReadLine());
                if(pair.Length!=2 || !key.Equals(pair[0],StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("Expected header field "+key);
                return Number(pair[1]);
            }
            int Size(string key)
            {
                var n=Field(key);
                if(n<1 || n>1024 || n!=(int)n) throw new FormatException("Dimensions must be 1 to 1024.");
                return (int)n;
            }
            var g=new Grid {width=Size("ncols"),height=Size("nrows"),west=Field("xllcorner"),
                south=Field("yllcorner"),step=Field("cellsize")};
            double missing=Field("NODATA_value");
            if(g.step<=0 || g.west< -180 || g.south< -90 || g.west+g.step*g.width>180.000000001 ||
               g.south+g.step*g.height>90.000000001) throw new FormatException("Expected a WGS84 grid in degrees.");
            g.values=new double[g.width*g.height];
            for(int r=0;r<g.height;r++)
            {
                var row=Fields(input.ReadLine());
                if(row.Length!=g.width) throw new FormatException("Wrong column count at row "+(r+1));
                for(int c=0;c<g.width;c++)
                {
                    double v=Number(row[c]);
                    g.values[r*g.width+c]=v==missing ? double.NaN : v;
                    if(v==missing) continue;
                    g.min=Math.Min(g.min,v); g.max=Math.Max(g.max,v); g.count++;
                }
            }
            if(g.count==0 || !string.IsNullOrWhiteSpace(input.ReadToEnd()))
                throw new FormatException("Empty grid or extra rows.");
            return g;
        }
        public int Find(string query)
        {
            string[] f=query.Split(',');
            if(f.Length!=2) throw new FormatException("Enter latitude, longitude.");
            double x=(Number(f[1])-west)/step, y=(Number(f[0])-south)/step;
            if(x<0 || y<0 || x>=width || y>=height) throw new FormatException("Outside the grid.");
            return (height-1-(int)y)*width+(int)x;
        }
        public string Centre(int i) => string.Format(Inv,"{0:F8}, {1:F8}",
            south+(height-i/width-0.5)*step,west+(i%width+0.5)*step);
    }

    Texture2D overlay;
    string layerName;
    bool showLayer;
    bool ActiveLayer => overlay && showLayer;

    static int CellAt(int px,int py,int scale,int cols,int rows)
        => (rows-1-py/scale)*cols + px/scale;
    static float U(int i,int cols) => (i%cols+0.5f)/cols;
    static float V(int i,int cols,int rows) => 1f-(i/cols+0.5f)/rows;
    static int ScaleFor(int width,int height,int cols,int rows)
    {
        int k=width/cols;
        if(k<1 || width>4096 || height>4096 || width!=k*cols || height!=k*rows)
            throw new FormatException($"Use {cols} × {rows} pixels or the same integer multiple on both axes (max 4096 per side).");
        return k;
    }
    void ClearLayer()
    {
        verified=null;
        if(upperMaterial) upperMaterial.mainTexture=null;
        if(overlay) UnityEngine.Object.DestroyImmediate(overlay);
        overlay=null; showLayer=false; layerName=null; lastRelief=-1;
    }
    void SetLayer(Texture2D next,string name)
    {
        ClearLayer();
        overlay=next; layerName=name; showLayer=true; notice=null;
        lastRelief=-1;
        Debug.Log($"SPUAS overlay | {name} | {next.width} × {next.height} | {fileName}");
        Repaint();
    }
    void Demo()
    {
        int k=Math.Min(8,2048/Math.Max(grid.width,grid.height));
        int w=k*grid.width,h=k*grid.height;
        var pixels=new Color32[w*h];
        var colors=new Color32[]{new Color32(24,98,106,255),new Color32(68,153,126,255),
            new Color32(173,202,125,255),new Color32(244,216,138,255),
            new Color32(216,144,90,255),new Color32(163,80,66,255)};
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            double value=grid.values[CellAt(x,y,k,grid.width,grid.height)];
            double t=grid.max>grid.min?(value-grid.min)/(grid.max-grid.min):0;
            pixels[y*w+x]=double.IsNaN(value)?new Color32(22,32,46,255):colors[Mathf.Clamp((int)(6*t),0,5)];
        }
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false)
            {hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        tex.SetPixels32(pixels); tex.Apply(false);
        SetLayer(tex,"Demo • Six elevation bands");
    }
    void ImportLayer()
    {
        string path=EditorUtility.OpenFilePanel("North-up PNG matching the current WGS84 grid","","png");
        if(!string.IsNullOrEmpty(path)) ImportLayer(path);
    }
    void ImportLayer(string path)
    {
        Texture2D next=null;
        try
        {
            if(new FileInfo(path).Length>33554432) throw new FormatException("PNG exceeds 32 MiB.");
            byte[] b=File.ReadAllBytes(path);
            if(b.Length<33 || BitConverter.ToString(b,0,8)!="89-50-4E-47-0D-0A-1A-0A" ||
               BitConverter.ToString(b,12,4)!="49-48-44-52") throw new FormatException("Invalid PNG header.");
            int Read32(int i) => (b[i]<<24)|(b[i+1]<<16)|(b[i+2]<<8)|b[i+3];
            int w=Read32(16),h=Read32(20);
            int k=ScaleFor(w,h,grid.width,grid.height);
            next=new Texture2D(2,2,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
            if(!ImageConversion.LoadImage(next,b,false)||next.width!=w||next.height!=h)
                throw new FormatException("Cannot decode the PNG at its original size.");
            var pixels=next.GetPixels32();
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int p=y*w+x;
                if(double.IsNaN(grid.values[CellAt(x,y,k,grid.width,grid.height)]))
                    pixels[p]=new Color32(22,32,46,255);
                else if(pixels[p].a!=255) throw new FormatException("Use opaque pixels over valid terrain.");
            }
            UnityEngine.Object.DestroyImmediate(next);
            next=new Texture2D(w,h,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
            next.SetPixels32(pixels); next.Apply(false);
            next.wrapMode=TextureWrapMode.Clamp; next.filterMode=FilterMode.Point;
            SetLayer(next,Path.GetFileName(path));
            next=null;
        }
        catch(Exception ex){notice=ex.Message;}
        finally {if(next) UnityEngine.Object.DestroyImmediate(next);}
    }
    int comparison, opacity=65, divider=50;
    string verified;
    PreviewRenderUtility upperPreview;
    Mesh upperSurface;
    Material upperMaterial;

    void VerifyPng()
    {
        Texture2D decoded=null;
        try
        {
            decoded=new Texture2D(2,2,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
            byte[] bytes=ImageConversion.EncodeToPNG(overlay);
            if(bytes==null || !ImageConversion.LoadImage(decoded,bytes,false) ||
                decoded.width!=overlay.width || decoded.height!=overlay.height)
                throw new InvalidDataException("PNG dimensions changed or decoding failed.");
            var before=overlay.GetPixels32();
            var after=decoded.GetPixels32();
            for(int i=0;i<before.Length;i++)
            {
                Color32 a=before[i], b=after[i];
                if(a.r!=b.r||a.g!=b.g||a.b!=b.b||a.a!=b.a)
                    throw new InvalidDataException("Changed pixel at index "+i);
            }
            verified=$"PASS • {before.Length:N0} pixels matched";
            Debug.Log("SPUAS PNG memory check | "+verified);
        }
        catch(Exception ex)
        {
            verified="FAIL • "+ex.Message;
            Debug.LogWarning("SPUAS PNG memory check | "+verified);
        }
        finally { if(decoded) UnityEngine.Object.DestroyImmediate(decoded); }
    }

    void Compare(Rect r,Texture lower,Texture upper)
    {
        GUI.DrawTexture(r,lower,ScaleMode.StretchToFill,false);
        if(!ActiveLayer || !upper) return;
        if(comparison==0)
        {
            Color old=GUI.color;
            try
            {
                GUI.color=new Color(old.r,old.g,old.b,old.a*opacity/100f);
                GUI.DrawTexture(r,upper,ScaleMode.StretchToFill,true);
            }
            finally { GUI.color=old; }
            return;
        }
        float t=divider/100f;
        if(t<1)
            GUI.DrawTextureWithTexCoords(new Rect(r.x+r.width*t,r.y,r.width*(1-t),r.height),
                upper,new Rect(t,0,1-t,1),false);
        if(t>0 && t<1 && Event.current.type==EventType.Repaint)
        {
            EditorGUI.DrawRect(new Rect(r.x+r.width*t-1.5f,r.y,3,r.height),Color.black);
            EditorGUI.DrawRect(new Rect(r.x+r.width*t-0.5f,r.y,1,r.height),Color.white);
        }
    }
    void LayerControls()
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Demo bands")) Demo();
            if(GUILayout.Button("Import PNG")) ImportLayer();
            using(new EditorGUI.DisabledScope(!overlay))
            {
                if(GUILayout.Button("Clear layer")) ClearLayer();
            }
        }
        if(!overlay)
        {
            EditorGUILayout.LabelField("PNG • North up, same extent and WGS84 grid",EditorStyles.miniLabel);
            return;
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            bool next=EditorGUILayout.ToggleLeft(layerName,showLayer);
            if(next!=showLayer){showLayer=next;lastRelief=-1;Repaint();}
            if(GUILayout.Button("Verify PNG",GUILayout.Width(86))) VerifyPng();
            if(GUILayout.Button("Save PNG",GUILayout.Width(78)))
            {
                var path=EditorUtility.SaveFilePanel("Save masked layer","","terrain-overlay","png");
                if(!string.IsNullOrEmpty(path))
                {
                    try {File.WriteAllBytes(path,ImageConversion.EncodeToPNG(overlay));}
                    catch(Exception ex){notice=ex.Message;}
                }
            }
        }
        if(!string.IsNullOrEmpty(verified)) EditorGUILayout.LabelField(verified,EditorStyles.miniBoldLabel);
        if(!showLayer) return;
        comparison=GUILayout.Toolbar(comparison,new[]{"Blend","Split view"});
        if(comparison==0) opacity=EditorGUILayout.IntSlider("Overlay opacity (%)",opacity,0,100);
        else divider=EditorGUILayout.IntSlider("Terrain on left (%)",divider,0,100);
    }
    Grid grid;
    Texture2D map;
    string fileName, notice, query="Central";
    int selected;
    bool sample;
    Vector2 scroll;

    void DefaultGrid() => Load(Path.Combine(Application.dataPath,"Editor","Luxembourg.asc.txt"),true);
    internal void Dispose()
    {
        ClearLayer();
        upperPreview?.Cleanup(); upperPreview=null;
        if(upperSurface) UnityEngine.Object.DestroyImmediate(upperSurface);
        if(upperMaterial) UnityEngine.Object.DestroyImmediate(upperMaterial);
        preview?.Cleanup(); preview=null;
        if(surface) UnityEngine.Object.DestroyImmediate(surface);
        if(material) UnityEngine.Object.DestroyImmediate(material);
        if(palette) UnityEngine.Object.DestroyImmediate(palette);
        if(map) UnityEngine.Object.DestroyImmediate(map);
        grid=null; built=null;
    }
    static Color Shade(float t)
    {
        Color a=new Color32(25,115,91,255),b=new Color32(240,208,98,255),c=new Color32(152,83,44,255);
        return t<0.4f?Color.Lerp(a,b,t/0.4f):t<0.76f?Color.Lerp(b,c,(t-0.4f)/0.36f):Color.Lerp(c,Color.white,(t-0.76f)/0.24f);
    }
    void Load(string path,bool demo)
    {
        try
        {
            var next=Grid.Read(path);
            var pixels=new Color32[next.values.Length];
            for(int i=0;i<pixels.Length;i++)
            {
                double h=next.values[i];
                int j=(next.height-1-i/next.width)*next.width+i%next.width;
                pixels[j]=double.IsNaN(h)?new Color32(22,32,46,255):
                    (Color32)Shade(next.max==next.min?0.5f:(float)((h-next.min)/(next.max-next.min)));
            }
            var tex=new Texture2D(next.width,next.height,TextureFormat.RGBA32,false)
                {filterMode=FilterMode.Point,hideFlags=HideFlags.HideAndDontSave};
            tex.SetPixels32(pixels); tex.Apply(false,true);
            if(map) UnityEngine.Object.DestroyImmediate(map);
            ClearLayer();
            map=tex; grid=next; sample=demo; fileName=Path.GetFileName(path);
            query=demo?"Central":grid.Centre(Array.FindIndex(grid.values,v=>!double.IsNaN(v)));
            if(demo) Search(); else Select(Array.FindIndex(grid.values,v=>!double.IsNaN(v)));
        }
        catch(Exception e){notice=e.Message;}
    }
    string Value => double.IsNaN(grid.values[selected])?"No data":grid.values[selected].ToString("0.##",Inv)+" m";
    void Select(int i)
    {
        selected=i; notice=null;
        Debug.Log($"SPUAS raster | {fileName} | {grid.count} valid | {grid.Centre(i)} | {Value}");
        Repaint();
    }
    void Search()
    {
        string q=query.Trim();
        if(sample) switch(q.ToLowerInvariant())
        {
            case "north": q="49.987500, 6.095833"; break;
            case "central": q="49.820833, 6.137500"; break;
            case "south": q="49.654167, 6.137500"; break;
        }
        try { Select(grid.Find(q)); }
        catch(FormatException e){notice=e.Message+" Previous selection retained.";}
    }
    bool threeD=true;
    float yaw=-28, pitch=42, relief=16, lastRelief;
    PreviewRenderUtility preview;
    Mesh surface;
    Material material;
    Texture2D palette;
    Grid built;
    int[] cells,indices,faces;
    Vector3[] nodes;
    float[] screenX,screenY,depth;
    Vector2 pressed;
    bool dragging;

    internal static int[] Topology(Grid g,out int[] cells,out int[] indices)
    {
        cells=new int[g.count];
        indices=new int[g.values.Length];
        int n=0;
        for(int i=0;i<indices.Length;i++)
        {
            if(double.IsNaN(g.values[i])) {indices[i]=-1;continue;}
            indices[i]=n;
            cells[n++]=i;
        }
        var tris=new System.Collections.Generic.List<int>();
        int w=g.width;
        for(int y=0;y<g.height-1;y++)
        for(int x=0;x<w-1;x++)
        {
            int i=y*w+x;
            int a=indices[i],b=indices[i+1],c=indices[i+w],d=indices[i+w+1];
            if(a>=0 && b>=0 && c>=0){tris.Add(a);tris.Add(b);tris.Add(c);}
            if(d>=0 && c>=0 && b>=0){tris.Add(d);tris.Add(c);tris.Add(b);}
        }
        return tris.ToArray();
    }
    void BuildSurface()
    {
        bool changed=built!=grid;
        if(!changed && lastRelief==relief) return;
        if(changed)
        {
            faces=Topology(grid,out cells,out indices);
            nodes=new Vector3[cells.Length];
            screenX=new float[cells.Length];screenY=new float[cells.Length];depth=new float[cells.Length];
        }
        if(!surface) surface=new Mesh {hideFlags=HideFlags.HideAndDontSave};
        int w=grid.width;
        double lat=grid.south+grid.height*grid.step/2;
        double dx=111320*grid.step*Math.Cos(lat*Math.PI/180),dz=111230*grid.step;
        double mid=(grid.min+grid.max)/2;
        double scale=1000/Math.Max(Math.Max(w*dx,grid.height*dz),Math.Max(0.001,(grid.max-grid.min)*relief));
        for(int i=0;i<cells.Length;i++)
        {
            int j=cells[i];
            nodes[i]=new Vector3((float)((j%w-(w-1)*0.5)*dx*scale),
                (float)((grid.values[j]-mid)*relief*scale),
                (float)(((grid.height-1)*0.5-j/w)*dz*scale));
        }
        surface.Clear();
        surface.indexFormat=nodes.Length>=65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
        surface.vertices=nodes;
        surface.triangles=faces;
        surface.RecalculateNormals();
        Vector3[] normals=surface.normals;
        var light=new Vector3(-0.6f,0.8f,0.45f).normalized;
        var uv=new Vector2[cells.Length];
        for(int i=0;i<cells.Length;i++)
            uv[i]=new Vector2(grid.max==grid.min?0.5f:(float)((grid.values[cells[i]]-grid.min)/(grid.max-grid.min)),
                Mathf.Clamp01(Vector3.Dot(normals[i],light)));
        surface.uv=uv;
        surface.RecalculateBounds();
        if(upperSurface) UnityEngine.Object.DestroyImmediate(upperSurface);
        if(ActiveLayer)
        {
            upperSurface=UnityEngine.Object.Instantiate(surface);
            upperSurface.hideFlags=HideFlags.HideAndDontSave;
            for(int i=0;i<cells.Length;i++)
                uv[i]=new Vector2(U(cells[i],w),V(cells[i],w,grid.height));
            upperSurface.uv=uv;
        }
        lastRelief=relief; built=grid;
        if(changed) Debug.Log($"SPUAS raster 3D | {fileName} | {cells.Length} vertices | {faces.Length/3} triangles");
    }
    // Orthographic projection preserves barycentric weights. Select the front face,
    // then snap the hit to the dominant triangle vertex in the source raster.
    static int Pick(float[] x,float[] y,float[] z,int[] indices,float px,float py)
    {
        float nearest=float.PositiveInfinity;
        int result=-1;
        for(int k=0;k<indices.Length;k+=3)
        {
            int a=indices[k], b=indices[k+1], c=indices[k+2];
            float bx=x[b]-x[a], by=y[b]-y[a], cx=x[c]-x[a], cy=y[c]-y[a];
            float determinant=bx*cy-by*cx;
            if(System.Math.Abs(determinant)<0.000000001f) continue;
            float u=((px-x[a])*cy-(py-y[a])*cx)/determinant;
            float v=(bx*(py-y[a])-by*(px-x[a]))/determinant;
            float w=1-u-v;
            if(u< -0.00001f || v< -0.00001f || w< -0.00001f) continue;
            float d=w*z[a]+u*z[b]+v*z[c];
            if(d>=nearest) continue;
            nearest=d;
            result=w>=u && w>=v?a:u>=v?b:c;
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
        int cell=indices[selected];
        if(cell<0) return;
        float x=r.x+screenX[cell]*r.width, y=r.y+screenY[cell]*r.height;
        Rect dot=new Rect(x-5,y-5,10,10);
        EditorGUI.DrawRect(dot,Color.cyan);
        EditorGUI.DrawRect(new Rect(x-3,y-3,6,6),Color.black);
        Rect label=new Rect(Mathf.Clamp(x+8,r.x,r.xMax-58),
            Mathf.Clamp(y-23,r.y,r.yMax-20),56,19);
        EditorGUI.DrawRect(label,new Color(0.04f,0.08f,0.12f,0.94f));
        GUI.Label(label,$"  {Value}",EditorStyles.whiteMiniLabel);
    }
    void DrawSurface()
    {
        relief=EditorGUILayout.Slider("Vertical scale (×)",relief,1,40);
        if(GUILayout.Button("Reset view")) { yaw=-28; pitch=42; relief=16; }
        Rect r=GUILayoutUtility.GetRect(1,Mathf.Clamp(panelHeight-430,220,720),GUILayout.ExpandWidth(true));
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
                    if(!dragging && r.Contains(e.mousePosition) && faces!=null && built==grid)
                    {
                        int hit=Pick(screenX,screenY,depth,faces,
                            (e.mousePosition.x-r.x)/r.width,(e.mousePosition.y-r.y)/r.height);
                        if(hit>=0) { Select(cells[hit]); query=grid.Centre(selected); GUI.FocusControl(null); }
                        else { notice="No surface here. Previous selection retained."; Repaint(); }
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
                var color=Shade(x/255f)*(0.59f+0.41f*y/31f);
                color.a=1;
                palette.SetPixel(x,y,color);
            }
            palette.Apply(false,true);
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave,mainTexture=palette};
        }
        BuildSurface();
        material.mainTexture=palette;
        if(faces.Length==0) { GUI.Label(r,"No complete triangles. Use the 2D map."); return; }
        preview ??= new PreviewRenderUtility();
        Texture lower=RenderLayer(r,preview,surface,material);
        Texture upper=null;
        if(ActiveLayer && upperSurface)
        {
            upperPreview ??= new PreviewRenderUtility();
            if(!upperMaterial) upperMaterial=new Material(material){hideFlags=HideFlags.HideAndDontSave};
            upperMaterial.mainTexture=overlay;
            upper=RenderLayer(r,upperPreview,upperSurface,upperMaterial);
        }
        Compare(r,lower,upper);
        Mark(r);
    }
    Texture RenderLayer(Rect r, PreviewRenderUtility renderer, Mesh mesh, Material paint)
    {
        renderer.BeginPreview(r,GUIStyle.none);
        Texture image;
        try
        {
            Camera cam=renderer.camera;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(0.055f,0.09f,0.13f);
            cam.orthographic=true;
            cam.aspect=r.width/r.height;
            cam.orthographicSize=surface.bounds.extents.magnitude*1.04f/Mathf.Min(1,cam.aspect);
            cam.nearClipPlane=1; cam.farClipPlane=5000;
            cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);
            cam.transform.position=surface.bounds.center-cam.transform.forward*2000;
            renderer.DrawMesh(mesh,Matrix4x4.identity,paint,0);
            cam.Render();
            if(mesh==surface) Project(cam);
        }
        finally { image=renderer.EndPreview(); }
        return image;
    }
    internal void Panel(float height)
    {
        panelHeight=height;
        if(!initialized){ initialized=true; DefaultGrid(); }
        using var panel=new EditorGUILayout.ScrollViewScope(scroll);
        scroll=panel.scrollPosition;
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Luxembourg")) DefaultGrid();
            if(GUILayout.Button("Import ASCII grid"))
            {
                var p=EditorUtility.OpenFilePanel("WGS84 ASCII elevation grid","","");
                if(p.Length>0) Load(p,false);
            }
        }
        if(grid==null && !string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice,MessageType.Warning);
        if(grid==null || !map) return;
        EditorGUILayout.LabelField($"{fileName}    {grid.width} × {grid.height}",EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"{grid.count:N0} elevations   ·   {grid.min:0.##} – {grid.max:0.##} m   ·   Navy = no data");
        EditorGUILayout.LabelField(sample?"North, Central, South or latitude, longitude":"Latitude, longitude in decimal degrees",EditorStyles.miniLabel);
        using(new EditorGUILayout.HorizontalScope())
        {
            query=EditorGUILayout.TextField(query);
            if(GUILayout.Button("Find",GUILayout.Width(58))) Search();
        }
        LayerControls();
        threeD=GUILayout.Toolbar(threeD?1:0,new[]{"2D map","3D terrain"})==1;
        if(threeD && grid.values.Length>65536)
            EditorGUILayout.HelpBox("3D preview supports up to 65,536 cells. Showing the 2D map.",MessageType.Info);
        bool render=threeD && grid.values.Length<=65536;
        if(render)
        {
            EditorGUILayout.LabelField("Drag to orbit • Click a sample • 1× for natural relief",EditorStyles.miniLabel);
            DrawSurface();
        }
        else
        {
            float ratio=(float)grid.width/grid.height;
            float size=Mathf.Clamp(panelHeight-355,210,850);
            Rect band=GUILayoutUtility.GetRect(1,size,GUILayout.ExpandWidth(true));
            float width=Mathf.Min(band.width,size*ratio);
            Rect r=new Rect(band.center.x-width/2,band.center.y-width/ratio/2,width,width/ratio);
            Compare(r,map,overlay);
            Event e=Event.current;
            if(e.type==EventType.MouseDown && e.button==0 && r.Contains(e.mousePosition))
            {
                int c=Mathf.Min(grid.width-1,(int)((e.mousePosition.x-r.x)*grid.width/r.width));
                int row=Mathf.Min(grid.height-1,(int)((e.mousePosition.y-r.y)*grid.height/r.height));
                Select(row*grid.width+c); query=grid.Centre(selected); GUI.FocusControl(null); e.Use();
            }
            float x=r.x+(selected%grid.width+0.5f)*r.width/grid.width;
            float y=r.y+(selected/grid.width+0.5f)*r.height/grid.height;
            if(e.type==EventType.Repaint)
            {
                EditorGUI.DrawRect(new Rect(x-7,y-1,14,2),Color.black);
                EditorGUI.DrawRect(new Rect(x-1,y-7,2,14),Color.black);
                EditorGUI.DrawRect(new Rect(x-5,y-0.5f,10,1),Color.cyan);
                EditorGUI.DrawRect(new Rect(x-0.5f,y-5,1,10),Color.cyan);
            }
        }
        if(!string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice,MessageType.Warning);
        EditorGUILayout.LabelField("Selected cell    "+Value,EditorStyles.boldLabel);
        EditorGUILayout.SelectableLabel(grid.Centre(selected),GUILayout.Height(19));
        if(GUILayout.Button("Copy cell coordinates")) EditorGUIUtility.systemCopyBuffer=grid.Centre(selected);
        EditorGUILayout.LabelField(render?"Approximate horizontal spacing • Heights in metres":"North up • Geographic grid • Heights in metres",EditorStyles.miniLabel);
    }
}
