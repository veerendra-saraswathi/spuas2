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
    readonly Func<int,Vec> ground;
    readonly float mid,scale;
    float yaw=-24,pitch=50,relief=24;
    bool refresh=true;
    Texture image;
    Vector2 size;
    Matrix4x4 projection;

    public SpuasScenarioView(Grid grid,Func<int,Vec> cellPosition)
    {
        ground=cellPosition;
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
        mesh.uv=uv;
        palette=new Texture2D(128,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        for(int y=0;y<32;y++)for(int x=0;x<128;x++){
            var color=Color.Lerp(new Color(.04f,.36f,.38f),new Color(.9f,.91f,.55f),x/127f)*(.46f+.54f*y/31f);
            color.a=1;palette.SetPixel(x,y,color);
        }
        palette.Apply(false,true);
        paint=new Material(Shader.Find("Unlit/Texture")){hideFlags=HideFlags.HideAndDontSave,mainTexture=palette};
    }

    public void Controls(){
        using(new EditorGUILayout.HorizontalScope()){
            if(GUILayout.Button("True scale")){relief=1;refresh=true;}
            if(GUILayout.Button("Relief ×24")){relief=24;refresh=true;}
            if(GUILayout.Button("Recenter")){yaw=-24;pitch=50;refresh=true;}
        }
    }

    void Render(Rect r){
        renderer.BeginPreview(r,GUIStyle.none);
        try{
            var cam=renderer.camera;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.04f,.085f,.13f);
            cam.orthographic=true;
            cam.aspect=r.width/r.height;
            var matrix=Matrix4x4.Scale(new Vector3(1,relief,1));
            float radius=Mathf.Max(1,matrix.MultiplyVector(mesh.bounds.extents).magnitude);
            cam.orthographicSize=radius*1.08f;
            cam.nearClipPlane=.1f;cam.farClipPlane=radius*6;
            cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);
            cam.transform.position=matrix.MultiplyPoint3x4(mesh.bounds.center)-cam.transform.forward*(radius*3);
            projection=cam.projectionMatrix*cam.worldToCameraMatrix;
            renderer.DrawMesh(mesh,matrix,paint,0);
            cam.Render();
        }finally{image=renderer.EndPreview();}
        size=r.size;refresh=false;
    }

    Vector2 Project(Rect r,Vec p){
        var clip=projection.MultiplyPoint3x4(new Vector3(p.X,(p.Y-mid)*relief,p.Z)*scale);
        return r.center+new Vector2(clip.x*r.width*.5f,-clip.y*r.height*.5f);
    }

    public int Draw(Rect area,Layout layout,SampleFleet fleet,int selected){
        int id=GUIUtility.GetControlID(FocusType.Passive,area);
        var ev=Event.current;
        if(ev.type==EventType.Repaint){
            if(refresh||!image||size!=area.size)Render(area);
            GUI.DrawTexture(area,image);
        }
        GUI.BeginGroup(area);
        var r=new Rect(Vector2.zero,area.size);
        GUI.Label(new Rect(9,5,r.width-18,23),$"Height ×{relief:0}    /    Vehicle symbols enlarged",EditorStyles.whiteLabel);
        for(int i=0;i<layout.Count;i++){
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
        GUI.EndGroup();
        if(ev.type==EventType.MouseDown && ev.button==0 && area.Contains(ev.mousePosition)){
            GUIUtility.hotControl=id;ev.Use();
        }
        if(GUIUtility.hotControl==id){
            if(ev.type==EventType.MouseDrag){
                yaw-=ev.delta.x*.5f;pitch=Mathf.Clamp(pitch+ev.delta.y*.5f,15,88);
                refresh=true;ev.Use();GUI.changed=true;
            }else if(ev.type==EventType.MouseUp||ev.type==EventType.Ignore){
                GUIUtility.hotControl=0;ev.Use();
            }
        }
        return selected;
    }
    public void Dispose(){
        renderer.Cleanup();
        UnityEngine.Object.DestroyImmediate(mesh);
        UnityEngine.Object.DestroyImmediate(paint);
        UnityEngine.Object.DestroyImmediate(palette);
    }
}
