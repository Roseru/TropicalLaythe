using UnityEngine;
using Kopernicus.Configuration.ModLoader;
using Kopernicus.ConfigParser.Attributes;
using Kopernicus.ConfigParser.Enumerations;
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: KSPAssembly("TropicalLaythe",1,0)]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.0-rc.1")]
[assembly: KSPAssemblyDependency("Kopernicus",1,0)]

[RequireConfigType(ConfigType.Node)]
public class TropicalLittoral : ModLoader<PQSMod_TropicalLittoral> {}

// Runs after LandControl and before Parallax's subdivision hook.
// No OnVertexBuildHeight override. All coordinates and slope data stay stock.
public class PQSMod_TropicalLittoral : PQSMod {
    static readonly Color reef=new Color32(62,133,115,255), shelf=new Color32(136,169,132,255),
        sand=new Color32(231,191,133,255), dune=new Color32(162,164,84,255),
        meadow=new Color32(79,142,58,255), wet=new Color32(38,99,53,255),
        montane=new Color32(87,112,65,255), basalt=new Color32(77,70,62,255),
        dryGrass=new Color32(133,155,66,255), deepGreen=new Color32(30,94,58,255),
        tundra=new Color32(123,135,125,255), frost=new Color32(226,236,240,255);

    static float Fade(float lo,float hi,float h) {
        float t=Mathf.InverseLerp(lo,hi,h);
        return t*t*(3-2*t);
    }

    public override void OnVertexBuild(PQS.VertexBuildData v) {
        float h=(float)(v.vertHeight-sphere.radius);
        var d=v.directionFromCenter;
        float x=(float)d.x,y=(float)d.y,z=(float)d.z;
        float patch=Mathf.PerlinNoise((x+y*.5f)*183+443,(z-y*.7f)*183+762);
        Color c;
        if(h<0){
            float depth=h*(.84f+.32f*patch);
            c=depth< -12 ? Color.Lerp(reef,shelf,(depth+54)/42) : Color.Lerp(shelf,sand,(depth+12)/12);
        }else{
            // Sample the sphere directly. Broad regions and finer patches cross the
            // date line continuously and never affect height or the ocean boundary.
            float local=Mathf.PerlinNoise((x-.64f*z)*970+1613,(y+.39f*x)*970+1741);
            float moisture=Fade(.28f,.72f,.60f*patch+.40f*local);
            float level=h*(.93f+.14f*patch);
            float shore=level+(moisture-.5f)*12;
            c=Color.Lerp(sand,dune,Fade(7,33,shore));
            c=Color.Lerp(c,meadow,Fade(22,62,shore));
            c=Color.Lerp(c,wet,Fade(50,280,level));
            float lowland=Fade(20,65,shore)*(1-Fade(320,840,level));
            c=Color.Lerp(c,Color.Lerp(dryGrass,deepGreen,moisture),.64f*lowland);
            c=Color.Lerp(c,montane,Fade(280,1050,level));
            // Screw Pines reach 2420 m. Even at the maximum local multiplier
            // (1.07), their ground stays below the start of the basalt blend.
            Color forest=Color.Lerp(meadow,deepGreen,moisture);
            c=Color.Lerp(c,forest,.72f*Fade(840,1450,level));
            c=Color.Lerp(c,basalt,Fade(2620,3420,level));

            // Keep a light, broken frost cover even on flat ground at the poles.
            float polar=Fade(.85f,.995f,Mathf.Abs(y));
            float ice=Fade(.66f,1.30f,polar+.62f*(patch-.5f)+.40f*(local-.5f)+level/2900);
            Color rock=Color.Lerp(tundra,basalt,Fade(0,1750,level)*.68f);
            // Some Dunes extend to 77 degrees. Keep cool green on those
            // islands without changing frost on the low polar shelves.
            float belt=Fade(150,720,level)*(1-Fade(2620,3420,level));
            c=Color.Lerp(c,Color.Lerp(rock,frost,ice),polar*(1-.82f*belt));

            // Sample across the polar disk, not longitude. The same point always
            // has the same colour, including on shared edges and after reloading.
            float cap=Fade(.978f,.990f,Mathf.Abs(y));
            if(cap>0) {
                float u=x*1920+patch*1.7f, w=z*1920-local*1.4f;
                float basin=Mathf.PerlinNoise(u+76,w+21);
                float crust=Mathf.PerlinNoise(3.1f*u+1.6f*w+218,3.1f*w-1.6f*u+97);
                float cover=Fade(.32f,.64f,.52f*basin+.34f*crust+.14f*patch);
                Color stone=Color.Lerp(basalt,tundra,.28f+.47f*basin);
                c=Color.Lerp(c,Color.Lerp(stone,frost,cover),cap*Fade(0,5,h));
            }
        }
        c*=.84f+patch*.24f+v.vertColor.g*.07f;
        c.a=v.vertColor.a;
        v.vertColor=c;
    }
}

// Parallax installs its material after the vertex colour pass. Override only
// the polar renderer, never the material shared with equatorial beaches.
[RequireConfigType(ConfigType.Node)]
public class TropicalPolarDetail : ModLoader<PQSMod_TropicalPolarDetail> {}

public class PQSMod_TropicalPolarDetail : PQSMod {
    MaterialPropertyBlock detail;
    readonly System.Collections.Generic.HashSet<PQ> changed=new System.Collections.Generic.HashSet<PQ>();

    public override void OnQuadBuilt(PQ quad) {
        if(System.Math.Abs(quad.positionPlanetRelative.y)<.982) return;
        var renderer=quad.meshRenderer;
        if(!renderer || renderer.HasPropertyBlock()) return;
        var mat=renderer.sharedMaterial;
        if(!mat || !mat.HasProperty("_BumpMapHigh") || !mat.HasProperty("_BumpMapLow")) return;
        var stone=mat.GetTexture("_BumpMapHigh");
        if(!stone) return;
        if(detail==null) detail=new MaterialPropertyBlock();
        detail.SetTexture("_BumpMapLow",stone);
        detail.SetFloat("_BumpScale",.65f);
        renderer.SetPropertyBlock(detail);
        changed.Add(quad);
    }

    public override void OnQuadDestroy(PQ quad) {
        if(changed.Remove(quad) && quad.meshRenderer)
            quad.meshRenderer.SetPropertyBlock(null);
    }
}

