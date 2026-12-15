using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public sealed partial class NativeStageScene
    {
        NativeFilterStack layerEffects;
        readonly Dictionary<string,RenderTexture> layerInputs=new Dictionary<string,RenderTexture>();
        readonly Dictionary<string,MeshRenderer> layerOutputs=new Dictionary<string,MeshRenderer>();
        Mesh layerQuad;
        void HideFilteredLayers(){foreach(var renderer in layerOutputs.Values)renderer.enabled=false;}
        void DrawFilteredLayer(NativeSceneLayer layer)
        {
            layerEffects??=new NativeFilterStack(skin);
            if(!layerInputs.TryGetValue(layer.name,out var input))
            {input=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32){name="Native isolated layer "+layer.name,filterMode=FilterMode.Point};input.Create();layerInputs[layer.name]=input;}
            var old=RenderTexture.active;bool srgb=GL.sRGBWrite;GL.PushMatrix();
            try
            {Graphics.SetRenderTarget(input);GL.Clear(false,true,Color.clear);GL.LoadPixelMatrix(0,320,180,0);DrawLayer(layer,true);}
            finally{GL.PopMatrix();RenderTexture.active=old;GL.sRGBWrite=srgb;if(old!=null)GL.Viewport(new Rect(0,0,old.width,old.height));}
            var output=layerEffects.ApplyNativeLayer(input,layer.effect,timeline,mods,ms);
            DisplaySceneTexture(layer.name,output,layer.depth);
        }
        void DisplaySceneTexture(string key,Texture output,int depth)
        {
            if(!layerOutputs.TryGetValue(key,out var renderer))
            {
                if(layerQuad==null)
                {
                    layerQuad=new Mesh{name="Native background layer quad"};layerQuad.vertices=new[]{new Vector3(0,0,0),new Vector3(320,0,0),new Vector3(320,180,0),new Vector3(0,180,0)};
                    layerQuad.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};layerQuad.triangles=new[]{0,2,1,0,3,2};
                }
                var go=new GameObject("Native layer effect "+key);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=layerQuad;
                renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=new Material(Shader.Find("Unlit/Transparent"));renderer.sortingOrder=-depth;layerOutputs[key]=renderer;
            }
            renderer.sharedMaterial.mainTexture=output;renderer.enabled=true;
        }
        void DisposeLayerEffects()
        {
            layerEffects?.Dispose();foreach(var input in layerInputs.Values){input.Release();UnityEngine.Object.Destroy(input);}
            foreach(var renderer in layerOutputs.Values)UnityEngine.Object.Destroy(renderer.sharedMaterial);
            if(layerQuad!=null)UnityEngine.Object.Destroy(layerQuad);
        }
    }
}
