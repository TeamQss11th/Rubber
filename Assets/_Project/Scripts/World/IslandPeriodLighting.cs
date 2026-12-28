using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rubber.World
{
    // All four bakes must have identical renderer-to-atlas bindings.
    [RequireComponent(typeof(IslandDayCycle))]
    public sealed class IslandPeriodLighting : MonoBehaviour
    {
        public BeachVillaDarkNight.BakedMap[] morning, evening;
        public Shader blendShader;
        public Renderer[] lenses = System.Array.Empty<Renderer>();
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock lensBlock;
        Color[] emission;
        int cursor;
        static readonly string[] Names = { "Night", "Morning", "Default", "Evening" };
        static readonly float[] Indoor = {1,.38f,.08f,.86f};
        static readonly float[] Outside = {1,.12f,0,.72f};
        readonly LightmapData[][] maps = new LightmapData[4][];
        LightmapData[] output;
        Material blend;
        int last = -1, step = -1;
        const int Steps = 96;
        public bool Ready {get;private set;}
        public float Outdoor {get;private set;}
        public float Interior {get;private set;}

        public void Initialize(BeachVillaDarkNight controller, LightmapData[] day)
        {
            if(Ready || !controller.sharedAtlasLayout || day.Length == 0) return;
            maps[2] = day;
            if(!Load(0, controller.nightMaps) || !Load(1,morning) || !Load(3,evening)) return;
            if(blendShader && blendShader.isSupported &&
               (SystemInfo.copyTextureSupport & CopyTextureSupport.RTToTexture)!=0 &&
               SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                blend = new Material(blendShader){hideFlags=HideFlags.DontSave};
            lensBlock=new MaterialPropertyBlock();
            emission=lenses.Select(x=>x ? x.sharedMaterial.GetColor(Emission) : Color.black).ToArray();
            Ready=true;
        }

        bool Load(int period, BeachVillaDarkNight.BakedMap[] source)
        {
            if(source==null || source.Length!=maps[2].Length) return false;
            var dest = maps[period] = new LightmapData[source.Length];
            for(int i=0;i<source.Length;i++)
            {
                var m=source[i];
                var day=maps[2][i];
                if(!m.color || !m.direction || !day.lightmapColor || !day.lightmapDir ||
                   m.color.width!=day.lightmapColor.width || m.color.height!=day.lightmapColor.height) return false;
                dest[i]=new LightmapData{lightmapColor=m.color,lightmapDir=m.direction};
            }
            return true;
        }

        public void Apply(float hour)
        {
            if(!Ready)return;
            hour=Mathf.Repeat(hour,24);
            // Hold steady around the four inspection times. Night wraps through midnight.
            int a=hour<7 ? 0 : hour<11 ? 1 : hour<17.3f ? 2 : 3;
            int b=(a+1)%4;
            float t=a switch {
                0=>Mathf.InverseLerp(5,7,hour), 1=>Mathf.InverseLerp(8,11,hour),
                2=>Mathf.InverseLerp(15,17.3f,hour), _=>Mathf.InverseLerp(17.6f,19.5f,hour)
            };
            t=Mathf.SmoothStep(0,1,t);
            Outdoor=Mathf.Lerp(Outside[a],Outside[b],t);
            Interior=Mathf.Lerp(Indoor[a],Indoor[b],t);
            int quant=blend ? Mathf.RoundToInt(t*Steps) : (t<.5f?0:Steps);
            if(quant==Steps){a=b;quant=0;}
            bool changed=last!=a || step!=quant;
            if(!changed && cursor==0)return;
            if(changed)
            {
                for(int i=0;i<lenses.Length;i++)
                {
                    var lens=lenses[i];
                    if(!lens)continue;
                    lens.GetPropertyBlock(lensBlock);
                    lensBlock.SetColor(Emission,emission[i]*Interior);
                    lens.SetPropertyBlock(lensBlock);
                }
            }
            float fraction=quant/(float)Steps;
            var probes=ProbeReferenceVolume.instance;
            if(changed && probes.currentBakingSet)
            {
                if(probes.lightingScenario!=Names[a]) probes.lightingScenario=Names[a];
                if(probes.currentBakingSet.lightingScenarios.Contains(Names[b]))
                    probes.BlendLightingScenario(quant>0?Names[b]:null,fraction);
            }
            if(quant==0)
            {
                cursor=0;
                LightmapSettings.lightmaps=maps[a];
            }
            else
            {
                bool assign=step<=0;
                output ??= new LightmapData[maps[a].Length];
                blend.SetFloat("_Weight",fraction);
                var previous=RenderTexture.active;
                try
                {
                    // Spread small clock increments across frames. Scrubbing updates immediately.
                    bool jump=assign || a!=last || Mathf.Abs(step-quant)>1;
                    if(jump)cursor=0;
                    int end=jump ? output.Length : Mathf.Min(cursor+2,output.Length);
                    for(int i=cursor;i<end;i++)
                    {
                        var x=maps[a][i];var y=maps[b][i];
                        var dst=output[i] ??= new LightmapData();
                        dst.lightmapColor=Mix(x.lightmapColor,y.lightmapColor,dst.lightmapColor,true);
                        dst.lightmapDir=Mix(x.lightmapDir,y.lightmapDir,dst.lightmapDir,false);
                    }
                    cursor=end==output.Length?0:end;
                }
                finally { RenderTexture.active=previous; }
                if(assign) LightmapSettings.lightmaps=output;
            }
            last=a;step=quant;
        }

        Texture2D Mix(Texture2D from,Texture2D to,Texture2D target,bool hdr)
        {
            if(!target)
            {
                target=new Texture2D(from.width,from.height,hdr?TextureFormat.RGBAHalf:TextureFormat.RGBA32,true,true)
                    {hideFlags=HideFlags.DontSave,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                target.Apply(false,true);
            }
            var descriptor=new RenderTextureDescriptor(from.width,from.height)
                {graphicsFormat=target.graphicsFormat,depthBufferBits=0,useMipMap=true,autoGenerateMips=false,mipCount=target.mipmapCount};
            var rt=RenderTexture.GetTemporary(descriptor);
            try
            {
                blend.SetTexture("_Next",to);
                Graphics.Blit(from,rt,blend);
                rt.GenerateMips();
                Graphics.CopyTexture(rt,target);
            }
            finally { RenderTexture.ReleaseTemporary(rt); }
            return target;
        }

        public void Restore()
        {
            if(!Ready)return;
            LightmapSettings.lightmaps=maps[2];
            var probes=ProbeReferenceVolume.instance;
            if(probes.currentBakingSet)
            {
                probes.BlendLightingScenario(null,0);
                probes.lightingScenario="Default";
            }
            if(output!=null)foreach(var m in output)if(m!=null){Destroy(m.lightmapColor);Destroy(m.lightmapDir);}
            for(int i=0;i<lenses.Length;i++)
            {
                if(!lenses[i])continue;
                lenses[i].GetPropertyBlock(lensBlock);
                lensBlock.SetColor(Emission,emission[i]);
                lenses[i].SetPropertyBlock(lensBlock);
            }
            if(blend)Destroy(blend);
            output=null;cursor=0;Ready=false;last=step=-1;
        }
    }
}
