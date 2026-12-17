using System;
using UnityEditor;
using UnityEngine;

// Draw directly into the builder camera without adding scene objects.
internal sealed class SpuasPreviewDrone : IDisposable
{
    readonly Mesh cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
    readonly Mesh hub=Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
    readonly Material body=ColorMat(new Color(.11f,.17f,.25f));
    readonly Material arm=ColorMat(new Color(.88f,.94f,1));
    readonly Material active=ColorMat(new Color(1,.69f,.06f));
    readonly Material other=ColorMat(new Color(.02f,.86f,.96f));
    static Material ColorMat(Color color)=>new Material(Shader.Find("Unlit/Color")){
        hideFlags=HideFlags.HideAndDontSave,color=color
    };
    public void Draw(PreviewRenderUtility camera,Vector3 centre,Quaternion pose,float size,float seconds,bool selected)
    {
        var world=Matrix4x4.TRS(centre,pose,Vector3.one*size);
        var paint=selected?active:other;
        void Part(Vector3 offset,Vector3 dimensions,Material material,float heading=0,bool circular=false){
            var local=Matrix4x4.TRS(offset,Quaternion.Euler(0,heading,0),dimensions);
            camera.DrawMesh(circular?hub:cube,world*local,material,0);
        }
        Part(Vector3.zero,new Vector3(.48f,.2f,.62f),body);
        Part(Vector3.up*.12f,new Vector3(.4f,.08f,.55f),paint);
        Part(Vector3.forward*.32f,new Vector3(.27f,.1f,.04f),arm);
        for(int x=-1;x<=1;x+=2){
            Part(Vector3.zero,new Vector3(.105f,.08f,1.42f),arm,x*45);
            Part(new Vector3(.2f*x,-.16f,0),new Vector3(.06f,.12f,.52f),body);
            for(int z=-1;z<=1;z+=2){
                var p=new Vector3(.5f*x,.06f,.5f*z);
                Part(p,new Vector3(.24f,.09f,.24f),body,0,true);
                Part(p+Vector3.up*.11f,new Vector3(.78f,.035f,.11f),z>0?paint:arm,x*z*(35+seconds*640));
            }
        }
    }
    public void Dispose(){
        foreach(var m in new[]{body,arm,active,other})UnityEngine.Object.DestroyImmediate(m);
    }
}
