using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rubber.EditorTools
{
    public static class VillaPoolSurfaceSettings
    {
        [MenuItem("Rubber/Pool/Apply Refined Surface Settings")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Apply water material settings in Edit mode.");
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/PoolPrototype/PoolWater.mat");
            if(!material)throw new InvalidOperationException("Shared pool water material is missing.");
            Undo.RecordObject(material,"Refine water ripples depth and refraction");
            material.SetColor("_DeepColor",new Color(.008f,.085f,.13f,1));
            material.SetFloat("_DepthDistance", 2.4f);
            material.SetFloat("_Density", 0.53f);
            material.SetFloat("_WaveStrength", 0.063f);
            material.SetFloat("_WaveSpeed", 0.59f);
            material.SetFloat("_RefractionPixels", 5.5f);
            material.SetFloat("_ReflectionRoughness", 0.062f);
            material.SetFloat("_CausticStrength", 0.49f);
            material.SetFloat("_SunGlintStrength", 1.35f);
            material.SetFloat("_SSRStrength", 1f);
            material.SetFloat("_SSRMaxDistance", 12f);
            material.SetFloat("_SSRThickness", .16f);
            EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);
            ShaderUtil.CompilePass(material,0,true);
            var lines=new System.Collections.Generic.List<string>{"Shared material saved: "+AssetDatabase.GetAssetPath(material),"Three drifting ripple scales, cellular caustics and depth-dependent absorption.","Pool SSR uses up to 28 depth steps, a 12m range, and environment reflections on misses.","Shader errors="+ShaderUtil.ShaderHasError(material.shader),"Play mode and performance tests were not run."};
            foreach(var message in ShaderUtil.GetShaderMessages(material.shader))lines.Add(message.severity+": "+message.message);
            Directory.CreateDirectory("Docs/VillaPool");File.WriteAllLines("Docs/VillaPool/surface-settings.txt",lines);
        }
    }
}
